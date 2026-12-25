using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// The monsters that are hard to see by nature (NaturalHidingRules), whom the AI may pick as a target at all (AiTargetFilter) and
/// a fear whose source is neither seen nor heard (FlightRules.IsFearAtRest): batch 17 step 6b (MM p.55, p.161, p.207, p.222; PHB
/// p.212, p.229, p.236, p.245; DMG p.294, p.301; readings R18, DR14, DR27, DR28, DR37). The monsters are spawned from their
/// entries; whole turns are in the scenarios rules/fs-phantom-fungus, fs-hellcat-*, fs-shadow-mastiff-*, fs-swarm-*, fs-confused-*
/// and fs-fear-*. Play mode only: CharacterController.Init, the spawn and the zones need Awake (TST-009).
/// </summary>
public static class NaturalHidingTests
{
    private const string Seen = "seen 0/0", Unseen = "unseen 50/50";

    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();
    private static readonly Vector2Int Here = new Vector2Int(-260, -260);

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== NATURAL HIDING TESTS ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        NPCDatabase.Init();
        LightField.Clear();
        try
        {
            TestAlwaysInvisible();
            TestNothingEndsIt();
            TestSlotReuse();
            TestHellcatInLight();
            TestHellcatInDark();
            TestHellcatInMagicalDarkness();
            TestShadowBlend();
            TestShadowBlendInDaylight();
            TestSpotted();
            TestWhoHides();
            TestNotices();
            TestMayAttack();
            TestSummonTarget();
            TestFearAtRest();
        }
        finally
        {
            LightField.Clear();
            TestHelpers.DestroyCharacters(_created.ToArray());
            _created.Clear();
        }
        Debug.Log($"====== Natural Hiding Results: {_passed} passed, {_failed} failed ======");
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

    private static void Expect(string what, object got, object want) => Assert(Equals(got, want), what + ": " + (want ?? "none"), "got " + (got ?? "none"));

    // ── Fixtures ─────────────────────────────────────────────────────────────────────────────────────────────────

    private static CharacterController Create(string name, CharacterTeam team, int east, string race = "Human", string cls = "Fighter")
    {
        CharacterController c = TestHelpers.CreateCharacter("NH_" + name, cls, level: 5, dex: 16, gridPosition: Here + new Vector2Int(east, 0));
        c.Stats.Race = RaceDatabase.GetRace(race);
        c.SetTeam(team);
        c.GridPosition = Here + new Vector2Int(east, 0);
        StatusEffectManager effects = c.StatusEffectManager ?? c.gameObject.AddComponent<StatusEffectManager>();
        effects.Init(c.Stats);
        _created.Add(c);
        return c;
    }

    private static CharacterController Hero(int east = 0, string race = "Human") => Create("Hero", CharacterTeam.Player, east, race);

    private static CharacterController Spawn(string id, int east)
    {
        CharacterController c = new GameObject("NH_" + id).AddComponent<CharacterController>();
        _created.Add(c);
        Respawn(c, id, east);
        return c;
    }

    private static void Respawn(CharacterController c, string id, int east)
    {
        GameManager.Instance.InitializeNPCFromDefinition(c, NPCDatabase.Get(id), Here + new Vector2Int(east, 0), null, null);
        c.SetTeam(CharacterTeam.Enemy);
        c.GridPosition = Here + new Vector2Int(east, 0);
    }

    private static string View(CharacterController viewer, CharacterController subject)
        => (viewer.CanVisuallyPerceive(subject) ? "seen " : "unseen ") + subject.GetConcealmentMissChance(viewer, false) + "/" + subject.GetConcealmentMissChance(viewer, true);

    private static ActiveSpellEffect Spell(CharacterController c, string id)
    {
        StatusEffectManager effects = c.StatusEffectManager;
        if (effects == null)
        {
            effects = c.gameObject.AddComponent<StatusEffectManager>();
            effects.Init(c.Stats);
        }
        return effects.AddEffect(SpellDatabase.GetSpell(id).Clone(), c.Stats.CharacterName, 10);
    }

    private static void SeeInvisible(CharacterController c)
    {
        Spell(c, SpellNames.SEE_INVISIBLE);
        c.ApplySeeInvisibilityEffect(10, c);
    }

    private static void SeeTruly(CharacterController c) => Spell(c, SpellNames.TRUE_SEEING);

    private static void Dust(CharacterController c)
    {
        Spell(c, SpellNames.GLITTERDUST);
        c.ApplyGlitterdustEffect(10, c, blindedByFailedSave: false);
    }

    private static void InPurge(CharacterController center, System.Action body)
    {
        EffectService.RegisterEmanation(InvisibilityPurgeEffect.Create(center, SpellDatabase.GetSpell(SpellNames.INVISIBILITY_PURGE), 50, 10));
        try { body(); }
        finally { EffectService.UnregisterEmanation(center); }
    }

    private static List<CharacterController> All(params CharacterController[] all) => all.ToList();

    // ── The fungus and the stalker ───────────────────────────────────────────────────────────────────────────────

    private static void TestAlwaysInvisible()
    {
        foreach (string id in new[] { "phantom_fungus", "invisible_stalker" })
        {
            CharacterController hero = Hero(), monster = Spawn(id, 3);
            Expect(id + " in a bright room", View(hero, monster), Unseen);
            Assert(hero.CanVisuallyPerceive(hero) && monster.CanVisuallyPerceive(hero), id + ": it sees its foe");
            Assert(!SightRules.IsClearField(All(hero, monster)), id + ": the field is not clear");
            Expect(id + ": +2 to hit (PHB p.151)", monster.GetInvisibleAttackerBonus(hero), 2);
            Assert(monster.ShouldDenyTargetDexToAC(hero), id + ": its target loses its Dexterity bonus");
            Assert(!monster.AttackEndsInvisibility, id + ": its attacks do not end it");
            InPurge(hero, () => Expect(id + " in an Invisibility Purge", View(hero, monster), Unseen));

            CharacterController seer = Hero();
            SeeInvisible(seer);
            Expect(id + " to See Invisibility", View(seer, monster), Seen);
            CharacterController truth = Hero();
            SeeTruly(truth);
            Expect(id + " to True Seeing", View(truth, monster), Seen);
            Dust(monster);
            Expect(id + " under Glitterdust", View(hero, monster), Seen);

            CharacterController outlined = Spawn(id, 3);
            Spell(outlined, SpellNames.FAERIE_FIRE);
            Expect(id + " outlined by Faerie Fire", View(hero, outlined), Seen);
            TestHelpers.InLight(LightLevel.Dark, () =>
            {
                CharacterController dwarf = Hero(0, "Dwarf");
                Expect(id + " in the dark, to darkvision", View(dwarf, Spawn(id, 3)), Unseen);
            });
        }
    }

    private static void TestNothingEndsIt()
    {
        CharacterController hero = Hero(), fungus = Spawn("phantom_fungus", 3);
        fungus.ForceEndInvisibility("test");
        Expect("Ended by force", View(hero, fungus), Unseen);
        fungus.ClearInvisibilityEffect();
        Expect("Every spell of invisibility cleared", View(hero, fungus), Unseen);
        Expect("One record, no more", fungus.InvisibilityRecords.Count, 1);

        // A spell of its own on top: an attack ends that, and the fungus is as invisible as before.
        Spell(fungus, SpellNames.INVISIBILITY);
        fungus.ApplyInvisibilityEffect(10, fungus, isMoving: false);
        Assert(fungus.InvisibilityRecords.Count == 2 && fungus.AttackEndsInvisibility, "A spell of invisibility on it would end by an attack");
        fungus.ForceEndInvisibility("test");
        Expect("The spell ended", fungus.InvisibilityRecords.Count + " " + View(hero, fungus), "1 " + Unseen);
        CharacterController goblin = Spawn("goblin", 3);
        Expect("A goblin has none", goblin.InvisibilityRecords.Count + " " + View(hero, goblin), "0 " + Seen);
    }

    private static void TestSlotReuse()
    {
        CharacterController hero = Hero(), slot = Spawn("phantom_fungus", 3);
        string Next(string id)
        {
            Respawn(slot, id, 3);
            return slot.InvisibilityRecords.Count + " " + View(hero, slot);
        }
        Expect("A goblin in the fungus's slot (CRE-046)", Next("goblin"), "0 " + Seen);
        Expect("The stalker in it", Next("invisible_stalker"), "1 " + Unseen);
        Expect("The mastiff in it", Next("shadow_mastiff"), "0 " + Unseen);
        Expect("The goblin again", Next("goblin"), "0 " + Seen);
    }

    // ── The hellcat ──────────────────────────────────────────────────────────────────────────────────────────────

    private static void TestHellcatInLight()
    {
        CharacterController hero = Hero(), cat = Spawn("hellcat", 3);
        Expect("In a bright room", View(hero, cat), Unseen);
        Assert(!cat.AttackEndsInvisibility, "Its attacks do not end it");
        InPurge(hero, () => Expect("An Invisibility Purge shows it: the MM spares only the other two", View(hero, cat), Seen));
        SeeInvisible(hero);
        Expect("See Invisibility shows it", View(hero, cat), Seen);
        TestHelpers.InLight(LightLevel.Shadowy, () => Expect("In dim light a human sees by", View(Hero(), cat), Unseen));
    }

    private static void TestHellcatInDark()
    {
        CharacterController near = Spawn("hellcat", 6), far = Spawn("hellcat", 7), distant = Spawn("hellcat", 13);
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Expect("30 ft. off in the dark: an outline, plain to a human (DR27)", View(Hero(), near), Seen);
            Expect("35 ft. off", View(Hero(), far), Unseen);
            Expect("35 ft. off, to low-light vision", View(Hero(0, "Elf"), far), Seen);
            Expect("65 ft. off, to low-light vision", View(Hero(0, "Elf"), distant), Unseen);
            Expect("35 ft. off, to a dwarf's darkvision", View(Hero(0, "Dwarf"), far), Unseen);
            Expect("30 ft. off, no +2 for it", near.GetInvisibleAttackerBonus(Hero()), 0);
        });
        TestHelpers.InLight(LightLevel.Dark, () => Expect("Lit by a torch it vanishes", View(Hero(), near), Unseen), new LightSource("Torch", 20, 40).LyingAt(Here + new Vector2Int(6, 0)));
        TestHelpers.InLight(LightLevel.Dark, () => Expect("Lit in part only, it is an outline still", View(Hero(), near), Seen),
            new LightSource("Candle", 0, 5).LyingAt(Here + new Vector2Int(6, -1)));
    }

    private static void TestHellcatInMagicalDarkness()
    {
        CharacterController cat = Spawn("hellcat", 3);
        void InDarkness(LightLevel room) => TestHelpers.InLight(room, () => TestHelpers.InZone<DarknessAreaEffect>(Here.x + 2, Here.x + 6, Here.y - 2, Here.y + 2,
            () => Assert(!Hero().CanVisuallyPerceive(cat), "In a Darkness of a " + room + " room it is unseen (MM p.55)", View(Hero(), cat))));
        InDarkness(LightLevel.Bright);
        InDarkness(LightLevel.Dark);
    }

    // ── The shadow mastiff ───────────────────────────────────────────────────────────────────────────────────────

    private static void TestShadowBlend()
    {
        CharacterController hero = Hero(), mastiff = Spawn("shadow_mastiff", 3);
        Expect("In a bright room", View(hero, mastiff), Unseen);
        Assert(mastiff.InvisibilityRecords.Count == 0 && !mastiff.HasActiveInvisibilityEffect && !SightRules.IsInvisibleTo(hero, mastiff), "It is not invisible (DR14)");
        Expect("No +2 for it (DR13)", mastiff.GetInvisibleAttackerBonus(hero), 0);
        Assert(mastiff.ShouldDenyTargetDexToAC(hero), "Its target cannot see it, so it loses its Dexterity bonus");
        Assert(!SightRules.IsClearField(All(hero, mastiff)), "The field is not clear");
        SeeInvisible(hero);
        Expect("To See Invisibility", View(hero, mastiff), Unseen);
        CharacterController truth = Hero();
        SeeTruly(truth);
        Expect("To True Seeing", View(truth, mastiff), Unseen);
        InPurge(hero, () => Expect("In an Invisibility Purge", View(hero, mastiff), Unseen));
        Dust(mastiff);
        Expect("Under Glitterdust, which shows the invisible", View(Hero(), mastiff), Unseen);
        CharacterController outlined = Spawn("shadow_mastiff", 3);
        Spell(outlined, SpellNames.FAERIE_FIRE);
        Expect("Outlined by Faerie Fire (PHB p.229)", View(Hero(), outlined), Seen);
        TestHelpers.InLight(LightLevel.Dark, () => Expect("In the dark, to darkvision", View(Hero(0, "Dwarf"), mastiff), Unseen));
        TestHelpers.InLight(LightLevel.Dark, () => Expect("By a torch", View(Hero(), mastiff), Unseen), new LightSource("Torch", 20, 40).LyingAt(Here));
        Assert(mastiff.CanVisuallyPerceive(hero), "It sees its foe");
    }

    private static void TestShadowBlendInDaylight()
    {
        CharacterController mastiff = Spawn("shadow_mastiff", 3);
        foreach (LightLevel room in new[] { LightLevel.Bright, LightLevel.Dark })
            TestHelpers.InLight(room, () => TestHelpers.InZone<DaylightAreaEffect>(Here.x + 2, Here.x + 6, Here.y - 2, Here.y + 2, () =>
            {
                Expect("In a Daylight of a " + room + " room (MM p.222)", View(Hero(), mastiff), Seen);
                TestHelpers.InZone<DarknessAreaEffect>(Here.x + 2, Here.x + 6, Here.y - 2, Here.y + 2,
                    () => Expect("Where a Darkness cancels the Daylight of a " + room + " room", Hero(2).CanVisuallyPerceive(mastiff), false));
            }));
        TestHelpers.InZone<DaylightAreaEffect>(Here.x - 6, Here.x - 2, Here.y - 2, Here.y + 2, () => Expect("Beside a Daylight", View(Hero(), mastiff), Unseen));
    }

    // ── Spot checks ──────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>With eyes of +60 the check after a move finds them; before it there is nothing to spot (R10, DR14).</summary>
    private static void TestSpotted()
    {
        foreach (string id in new[] { "phantom_fungus", "hellcat", "shadow_mastiff" })
        {
            CharacterController hero = Hero(), monster = Spawn(id, 4);
            hero.ApplyCondition(CombatConditionType.Deafened, 10, "NaturalHidingTests");
            hero.Stats.Bonuses.Set("test_Spot", BonusTarget.Skill, BonusType.Circumstance, 60, "Test fixture", "Spot");
            LastKnownPositionTracker knows = LastKnownPositionTracker.Ensure(hero);
            void Turn()
            {
                knows.BeginTurn();
                PerceptionRules.ProcessTurnStart(hero, All(hero, monster));
            }
            Turn();
            Assert(!knows.IsPinpointedThisRound(monster) && !AiTargetFilter.Notices(hero, monster), id + ": nothing to spot while it is still");
            NoticeRules.Moved(monster, MovePace.Full);
            Turn();
            Assert(knows.IsPinpointedThisRound(monster) && AiTargetFilter.Notices(hero, monster), id + ": spotted after a move, still unseen", View(hero, monster));
            Expect(id + " spotted", View(hero, monster), Unseen);
        }
    }

    private static void TestWhoHides()
    {
        CharacterController cat = Spawn("hellcat", 3), fungus = Spawn("phantom_fungus", 3);
        Assert(NaturalHidingRules.Of(cat) == NaturalHiding.InvisibleInLight && NaturalHidingRules.Of(fungus) == NaturalHiding.Invisible
            && NaturalHidingRules.Of(Spawn("shadow_mastiff", 3)) == NaturalHiding.ShadowBlend && NaturalHidingRules.Of(Hero()) == NaturalHiding.None
            && NaturalHidingRules.Of(null) == NaturalHiding.None, "Who hides how");
    }

    // ── Whom the AI may pick ─────────────────────────────────────────────────────────────────────────────────────

    private static void TestNotices()
    {
        CharacterController orc = Spawn("orc_warrior", 0), hero = Hero(3);
        Assert(AiTargetFilter.MayTarget(orc, hero), "A foe in plain view");
        Spell(hero, SpellNames.INVISIBILITY);
        hero.ApplyInvisibilityEffect(10, hero, isMoving: false);
        Assert(AiTargetFilter.MayAttack(orc, hero) && !AiTargetFilter.Notices(orc, hero) && !AiTargetFilter.MayTarget(orc, hero), "An invisible one it has not noticed");
        LastKnownPositionTracker.Ensure(orc).UpdateLastKnownPosition(hero);
        Assert(AiTargetFilter.Notices(orc, hero) && AiTargetFilter.MayTarget(orc, hero), "One whose square it remembers");

        CharacterController friend = Spawn("orc_warrior", 2);
        Spell(friend, SpellNames.INVISIBILITY);
        friend.ApplyInvisibilityEffect(10, friend, isMoving: false);
        Assert(!AiTargetFilter.Notices(orc, friend) && AiTargetFilter.Notices(friend, orc), "An invisible friend goes unnoticed (a confused creature's nearest)");
        Assert(AiTargetFilter.Notices(orc, orc) && !AiTargetFilter.Notices(null, hero) && !AiTargetFilter.Notices(orc, null) && !AiTargetFilter.MayTarget(orc, orc), "Itself, and nobody");
        hero = Hero(3);
        hero.Stats.CurrentHP = -10;
        hero.SyncHPStateFromCurrentHP();
        Assert(!AiTargetFilter.Notices(orc, hero) && !AiTargetFilter.MayTarget(orc, hero), "A dead one");
    }

    private static void TestMayAttack()
    {
        GameManager gm = GameManager.Instance;
        CharacterController orc = Spawn("orc_warrior", 0), hero = Hero(3), other = Hero(4);
        gm.ApplyCondition(orc, CombatConditionType.Frightened, 3, hero, sourceCategory: "NaturalHidingTests");
        Assert(!AiTargetFilter.MayAttack(orc, hero) && AiTargetFilter.Notices(orc, hero) && AiTargetFilter.MayTarget(orc, other), "The source of its fear, and another foe");

        // Sanctuary: only a save it is known to have failed keeps it off, whatever it notices.
        CharacterController dog = Spawn("orc_warrior", 1), priest = Hero(3);
        priest.Stats.SanctuaryActive = true;
        priest.Stats.SanctuaryDC = 200;
        priest.Stats.ActiveSanctuaryEffect = Spell(priest, SpellNames.SANCTUARY);
        Assert(AiTargetFilter.MayTarget(dog, priest), "A warded foe before the save");
        bool failed = false;
        for (int i = 0; i < 40 && !failed; i++) // a natural 20 saves; the DC is out of reach
        {
            WardSaveLedger.ForgetSanctuarySave(dog, priest);
            WardSaveLedger.Commit(dog, priest);
            failed = WardSaveLedger.HasKnownFailure(dog, priest);
        }
        Assert(failed && !AiTargetFilter.MayAttack(dog, priest) && !AiTargetFilter.MayTarget(dog, priest) && AiTargetFilter.Notices(dog, priest),
            "After a failed save it is noticed (a confused creature's nearest, a swarm's prey) and no target");
        WardSaveLedger.ForgetAttacker(dog);
    }

    private static void TestSummonTarget()
    {
        CharacterController wolf = Spawn("wolf", 0), near = Hero(2), far = Hero(5);
        Assert(AIService.SelectSummonTarget(wolf, null, SummonCommandType.AttackNearest, All(wolf, near, far)) == near, "A summon goes for the nearest foe");
        Spell(near, SpellNames.INVISIBILITY);
        near.ApplyInvisibilityEffect(10, near, isMoving: false);
        Assert(AIService.SelectSummonTarget(wolf, null, SummonCommandType.AttackNearest, All(wolf, near, far)) == far, "or past one it has not noticed (AI-050)");
        Assert(AIService.SelectSummonTarget(wolf, null, SummonCommandType.AttackNearest, All(wolf, near)) == null, "and for nobody with no other");

        // It remembers the vanished one beside itself: a foe in plain view comes first, and two it only remembers count from
        // where it believes them, whatever they have done since.
        LastKnownPositionTracker.Ensure(wolf).UpdateLastKnownPosition(near);
        Assert(AIService.SelectSummonTarget(wolf, null, SummonCommandType.AttackNearest, All(wolf, near, far)) == far, "One it sees before a nearer one it remembers");
        CharacterController second = Hero(4), caster = Create("Caster", CharacterTeam.Enemy, 9);
        Spell(second, SpellNames.INVISIBILITY);
        second.ApplyInvisibilityEffect(10, second, isMoving: false);
        LastKnownPositionTracker.Ensure(wolf).UpdateLastKnownPosition(second);
        near.GridPosition = Here + new Vector2Int(8, 0);
        second.GridPosition = Here + new Vector2Int(1, 0);
        Assert(AIService.SelectSummonTarget(wolf, null, SummonCommandType.AttackNearest, All(wolf, near, second)) == near, "Of two it remembers, the one remembered nearer (now farther)");
        Assert(AIService.SelectSummonTarget(wolf, caster, SummonCommandType.ProtectCaster, All(wolf, near, second)) == second, "Guarding its caster, the one remembered nearer to the caster");
    }

    // ── Fear ─────────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Runs <paramref name="body"/> while a Listen check of <paramref name="c"/> comes to <paramref name="total"/>.</summary>
    private static void ListenTotal(CharacterController c, int total, System.Action body)
    {
        ScenarioHooks.RollFilter = (sides, ctx, natural) => ctx == NoticeRules.ListenDiceContext ? 10 : natural;
        try
        {
            c.Stats.Bonuses.Set("test_Listen", BonusTarget.Skill, BonusType.Circumstance, 0, "Test fixture", "Listen");
            int plain = c.Stats.RollSkillCheck("Listen", NoticeRules.ListenDiceContext);
            c.Stats.Bonuses.Set("test_Listen", BonusTarget.Skill, BonusType.Circumstance, total - plain, "Test fixture", "Listen");
            body();
        }
        finally { ScenarioHooks.RollFilter = null; }
    }

    private static void TestFearAtRest()
    {
        GameManager gm = GameManager.Instance;
        CharacterController hero = Hero(), foe = Create("Foe", CharacterTeam.Enemy, 4);
        gm.ApplyCondition(hero, CombatConditionType.Frightened, 5, foe, sourceCategory: "NaturalHidingTests");
        LastKnownPositionTracker knows = LastKnownPositionTracker.Ensure(hero);
        Assert(!FlightRules.IsFearAtRest(hero, foe), "It sees the source: it flees");
        Spell(foe, SpellNames.INVISIBILITY);
        foe.ApplyInvisibilityEffect(10, foe, isMoving: false);
        Assert(FlightRules.IsFearAtRest(hero, foe), "Neither seen nor heard: it may act as it wants (DMG p.294)");
        knows.UpdateLastKnownPosition(foe);
        Assert(FlightRules.IsFearAtRest(hero, foe), "A square it only remembers is no sight of it");
        void NextTurn(CharacterController who)
        {
            LastKnownPositionTracker.Ensure(who).BeginTurn();
            PerceptionRules.ProcessTurnStart(who, All(who, foe));
        }
        hero.Stats.Bonuses.Set("test_Listen", BonusTarget.Skill, BonusType.Circumstance, 60, "Test fixture", "Listen");
        NoticeRules.Moved(foe, MovePace.Full);
        NextTurn(hero);
        Assert(!hero.CanVisuallyPerceive(foe) && !FlightRules.IsFearAtRest(hero, foe), "Heard but not seen: it flees (both must be lost)");
        NextTurn(hero);
        Assert(FlightRules.IsFearAtRest(hero, foe), "Silent since: what it heard a turn ago does not bind it (its square)");
        ListenTotal(hero, 10, () =>
        {
            NoticeRules.FoughtOrSpoke(foe);
            NextTurn(hero);
        });
        Assert(knows.TryGetPresence(foe, out _) && !FlightRules.IsFearAtRest(hero, foe), "It hears something there, without its square: it flees");
        NextTurn(hero);
        Assert(knows.TryGetPresence(foe, out _) && FlightRules.IsFearAtRest(hero, foe), "nor does that a turn later");

        // A deaf creature that the unseen source struck since its last turn: a blow or a shot is neither sight nor hearing.
        foreach (bool ranged in new[] { false, true })
        {
            CharacterController deaf = Hero(3);
            deaf.ApplyCondition(CombatConditionType.Deafened, 10, "NaturalHidingTests");
            gm.ApplyCondition(deaf, CombatConditionType.Frightened, 5, foe, sourceCategory: "NaturalHidingTests");
            deaf.Stats.Bonuses.Set("test_Spot", BonusTarget.Skill, BonusType.Circumstance, -60, "Test fixture", "Spot");
            NextTurn(deaf);
            NoticeRules.OnStruck(deaf, foe, ranged, null);
            NextTurn(deaf);
            Assert(FlightRules.IsFearAtRest(deaf, foe), ranged ? "Shot by it: at rest all the same" : "Struck by it: at rest all the same");
        }

        // Smell and tremors are neither sight nor hearing, but they do not keep a creature from listening for what it fears.
        foreach (string id in new[] { "wolf", "monstrous_spider_medium" })
        {
            foreach (int east in new[] { 0, 3 }) // 20 ft. and 5 ft. off
            {
                CharacterController beast = Spawn(id, east);
                beast.SetTeam(CharacterTeam.Player);
                gm.ApplyCondition(beast, CombatConditionType.Frightened, 5, foe, sourceCategory: "NaturalHidingTests");
                beast.Stats.Bonuses.Set("test_Spot", BonusTarget.Skill, BonusType.Circumstance, -60, "Test fixture", "Spot");
                string where = id + " at " + (4 - east) * 5 + " ft.";
                LastKnownPositionTracker its = LastKnownPositionTracker.Ensure(beast);
                ListenTotal(beast, -5, () => { NoticeRules.FoughtOrSpoke(foe); NextTurn(beast); });
                Assert((its.IsPinpointedThisRound(foe) || its.TryGetPresence(foe, out _)) && !beast.CanVisuallyPerceive(foe) && FlightRules.IsFearAtRest(beast, foe),
                    where + " feels or smells the source, does not hear it: at rest");
                ListenTotal(beast, 10, () => { NoticeRules.FoughtOrSpoke(foe); NextTurn(beast); });
                Assert(!FlightRules.IsFearAtRest(beast, foe), where + " hears it too: it flees");
                beast.ApplyCondition(CombatConditionType.Deafened, 10, "NaturalHidingTests");
                ListenTotal(beast, 10, () => { NoticeRules.FoughtOrSpoke(foe); NextTurn(beast); });
                Assert((its.IsPinpointedThisRound(foe) || its.TryGetPresence(foe, out _)) && FlightRules.IsFearAtRest(beast, foe), where + ", deaf: at rest");
            }
        }

        CharacterController panicked = Hero(1);
        gm.ApplyCondition(panicked, CombatConditionType.Panicked, 5, foe, sourceCategory: "NaturalHidingTests");
        Assert(!FlightRules.IsFearAtRest(panicked, foe), "A panicked creature flees on (DMG p.301)");
        Assert(!FlightRules.IsFearAtRest(hero, null) && !FlightRules.IsFearAtRest(null, foe), "No source, no creature");
    }
}
}
