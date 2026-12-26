using System;
using System.Collections.Generic;
using DND35.AI.Knowledge;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.AI
{
/// <summary>
/// What creatures learn by watching (CreatureMemory) and who writes it (OutcomeRecorder), batch 17 step 14 (readings R21 and
/// R22, choices DC3, DC7 and DC12): the bounds of an armor class, damage and what defenses were seen to stop, spell resistance,
/// evasion, spells seen and own spells that failed (PHB p.177), who is no witness, and that a question writes nothing. The
/// slot resets are in NpcSlotReuseTests. Play mode only: CharacterController.Init needs Awake (TST-009) and the casts the
/// scene's GameManager.
/// </summary>
public static class CreatureMemoryTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== CREATURE MEMORY TESTS ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        Func<int, string, int, int> filter = ScenarioHooks.RollFilter;
        try
        {
            Run(TestArmorClassBounds);
            Run(TestRollsThatTellNothing);
            Run(TestDamage);
            Run(TestDamageReduction);
            Run(TestImmunity);
            Run(TestSpellResistance);
            Run(TestEvasion);
            Run(TestOnlookers);
            Run(TestQuestionsWriteNothing);
            Run(TestHurtBy);
            Run(TestCasts);
            Run(TestWhatNeverArrived);
            Run(TestSavedAndUnaffected);
            Run(TestHeldChargeAtSquare);
            Run(TestCastFromOutOfSight);
            Run(TestCountered);
            Run(TestNoFight);
        }
        finally
        {
            ScenarioHooks.RollFilter = filter;
        }
        Debug.Log($"====== Creature Memory Results: {_passed} passed, {_failed} failed ======");
    }

    /// <summary>Each test has its own creatures and field.</summary>
    private static void Run(Action test)
    {
        OutcomeRecorder.TestField = _created;
        try
        {
            test();
        }
        finally
        {
            OutcomeRecorder.TestField = null;
            ScenarioHooks.RollFilter = null;
            TestHelpers.DestroyCharacters(_created.ToArray());
            _created.Clear();
        }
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

    private static CharacterController Create(string name, CharacterTeam team, int x, int y = 2, string cls = "Fighter", int level = 5, int intelligence = 10)
    {
        var at = new Vector2Int(x, y);
        CharacterController c = TestHelpers.CreateCharacter("CM_" + name, cls, level: level, con: 30, intelligence: intelligence, gridPosition: at);
        c.SetTeam(team);
        c.GridPosition = at;
        StatusEffectManager effects = c.StatusEffectManager ?? c.gameObject.AddComponent<StatusEffectManager>();
        effects.Init(c.Stats);
        c.Stats.AdjustMaxHP(300);
        c.Stats.CurrentHP += 300;
        _created.Add(c);
        return c;
    }

    private static CharacterController Watcher() => Create("Watcher", CharacterTeam.Player, 3);
    private static CharacterController Foe(string cls = "Fighter", int level = 5) => Create("Foe", CharacterTeam.Enemy, 5, cls: cls, level: level);

    private static void Vanish(CharacterController c)
    {
        c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.INVISIBILITY).Clone(), c.Stats.CharacterName, 10);
        c.ApplyInvisibilityEffect(10, c, isMoving: false);
    }

    private static CombatResult Roll(int total, bool hit) => new CombatResult { DieRoll = 10, TotalRoll = total, Hit = hit };

    private static void Attack(CharacterController target, CombatResult roll) => OutcomeRecorder.OnAttacks(target, new List<CombatResult> { roll });

    private static DamageResolutionResult Damage(CharacterController target, int amount, AttackSource source, DamageBypassTag tags, params DamageType[] types)
        => target.Stats.ApplyIncomingDamage(amount, new DamagePacket { RawDamage = amount, Types = new HashSet<DamageType>(types), AttackTags = tags, Source = source });

    private static void ForceD20(int roll, int percentile = 100)
        => ScenarioHooks.RollFilter = (sides, label, natural) => sides == 20 ? roll : sides == 100 ? percentile : natural;

    // ── Attacks and damage ───────────────────────────────────────────────────────────────────────────────────────

    private static void TestArmorClassBounds()
    {
        CharacterController watcher = Watcher(), foe = Foe();
        Attack(foe, Roll(21, true));
        Attack(foe, Roll(12, false));
        Attack(foe, Roll(24, true));
        Attack(foe, Roll(9, false));
        SubjectMemory m = watcher.Memory.About(foe);
        Expect("Hits at 21 and 24: the armor class is at most", m?.ArmorClassAtMost, 21);
        Expect("Misses at 12 and 9: it is at least", m?.ArmorClassAtLeast, 13);

        CombatResult covered = Roll(20, false);
        covered.CoverBonusToAc = 4;
        Attack(foe, covered);
        Expect("A miss at 20 against cover (+4): at least", m?.ArmorClassAtLeast, 17);

        Attack(foe, Roll(15, true));
        Expect("A hit at 15 (its shield is gone): at most", m?.ArmorClassAtMost, 15);
        Expect("The older lower bound no longer holds", m?.ArmorClassAtLeast, null);
        Attack(foe, Roll(18, false));
        Expect("A miss at 18 after that: at least", m?.ArmorClassAtLeast, 19);
        Expect("And the upper bound is gone", m?.ArmorClassAtMost, null);
    }

    private static void TestRollsThatTellNothing()
    {
        CharacterController watcher = Watcher(), foe = Foe();
        var silent = new Dictionary<string, Action<CombatResult>>
        {
            { "a natural 1", r => r.NaturalOne = true },
            { "a natural 20", r => { r.NaturalTwenty = true; r.Hit = true; } },
            { "a miss by concealment", r => r.MissedDueToConcealment = true },
            { "a mirror image", r => r.MirrorImageFigure = true },
            { "a blow at a square", r => r.AtUnseenSquare = true },
            { "an empty square", r => r.StruckEmptySquare = true },
            { "an attack that was not made", r => r.NotMade = true },
            { "a deflected arrow", r => r.ArrowDeflected = true },
            { "a barred summoned creature", r => r.ProtectionSummonedBarrierBlocked = true },
            { "no roll", r => r.DieRoll = 0 },
            { "a brilliant energy weapon that hits", r => { r.Hit = true; r.ArmorIgnoredByBrilliantEnergy = 5; } },
        };
        foreach (KeyValuePair<string, Action<CombatResult>> s in silent)
        {
            CombatResult roll = Roll(14, false);
            s.Value(roll);
            Attack(foe, roll);
            Assert(watcher.Memory.About(foe) == null, "Nothing is learned of an armor class from " + s.Key);
        }
        CombatResult brilliant = Roll(14, false);
        brilliant.ArmorIgnoredByBrilliantEnergy = 5;
        Attack(foe, brilliant);
        Expect("A brilliant energy weapon that misses still tells a lower bound", watcher.Memory.About(foe)?.ArmorClassAtLeast, 15);
    }

    private static void TestDamage()
    {
        CharacterController watcher = Watcher(), foe = Foe();
        foe.Stats.DamageResistances.Add(new DamageResistanceEntry { Type = DamageType.Fire, Amount = 10 });
        Damage(foe, 7, AttackSource.Weapon, DamageBypassTag.Slashing, DamageType.Slashing);
        SubjectMemory m = watcher.Memory.About(foe);
        Expect("A 7-point blow: damage seen", m?.DamageSeen, 7);

        Damage(foe, 6, AttackSource.Spell, DamageBypassTag.None, DamageType.Fire);
        Expect("6 fire stopped whole: resistance to fire is at least", m?.ReductionSeenAgainst(DamageType.Fire), 6);
        Damage(foe, 25, AttackSource.Spell, DamageBypassTag.None, DamageType.Fire);
        Expect("25 fire, 15 get through: resistance", m?.ReductionSeenAgainst(DamageType.Fire), 10);
        Damage(foe, 3, AttackSource.Spell, DamageBypassTag.None, DamageType.Fire);
        Expect("3 fire stopped whole takes nothing back", m?.ReductionSeenAgainst(DamageType.Fire), 10);
        Expect("Damage seen in all", m?.DamageSeen, 22);
        Expect("Of cold nothing was seen", m?.ReductionSeenAgainst(DamageType.Cold), 0);

        foe.Stats.DamageResistances.Clear();
        Damage(foe, 5, AttackSource.Spell, DamageBypassTag.None, DamageType.Fire);
        Expect("5 fire in full after that: no resistance any more", m?.ReductionSeenAgainst(DamageType.Fire), 0);
        Expect("The victim has no memory of itself", foe.Memory.Count, 0);
    }

    private static void TestDamageReduction()
    {
        CharacterController watcher = Watcher(), foe = Foe();
        foe.Stats.DamageReductions.Add(new DamageReductionEntry { Amount = 5, BypassAnyTag = DamageBypassTag.Silver });
        DamageBypassTag steel = DamageBypassTag.Slashing, silver = DamageBypassTag.Slashing | DamageBypassTag.Silver;
        Damage(foe, 12, AttackSource.Weapon, steel, DamageType.Slashing);
        SubjectMemory m = watcher.Memory.About(foe);
        Expect("DR 5/silver against steel: seen", m?.DamageReductionSeenAgainst(steel), 5);
        Expect("Damage reduction is no resistance to slashing", m?.ReductionSeenAgainst(DamageType.Slashing), 0);
        Damage(foe, 12, AttackSource.Weapon, silver, DamageType.Slashing);
        Expect("Against silver: seen", m?.DamageReductionSeenAgainst(silver), 0);
        Expect("The steel is remembered", m?.DamageReductionSeenAgainst(steel), 5);
        Damage(foe, 12, AttackSource.Spell, DamageBypassTag.None, DamageType.Force);
        Expect("A spell says nothing of damage reduction", m?.DamageReductionSeenAgainst(DamageBypassTag.None), 0);
        Expect("Damage seen", m?.DamageSeen, 7 + 12 + 12);
    }

    private static void TestImmunity()
    {
        CharacterController watcher = Watcher(), foe = Foe();
        foe.Stats.DamageImmunities.Add(DamageType.Cold);
        Damage(foe, 9, AttackSource.Spell, DamageBypassTag.None, DamageType.Cold);
        SubjectMemory m = watcher.Memory.About(foe);
        Assert(m != null && m.ImmuneTo(DamageType.Cold) && !m.ImmuneTo(DamageType.Fire) && !m.ImmuneToWeapons, "Cold does nothing: immune to cold, and to nothing else that was seen");
        foe.Stats.DamageImmunities.Clear();
        Damage(foe, 9, AttackSource.Spell, DamageBypassTag.None, DamageType.Cold);
        Assert(m != null && !m.ImmuneTo(DamageType.Cold), "Cold hurts it later: no longer immune");

        if (foe.Stats.Immunities == null)
            foe.Stats.Immunities = new CreatureImmunities();
        foe.Stats.Immunities.immuneToWeaponDamage = true;
        Damage(foe, 9, AttackSource.Weapon, DamageBypassTag.Slashing, DamageType.Slashing);
        Assert(m != null && m.ImmuneToWeapons && !m.ImmuneTo(DamageType.Slashing), "Weapons do nothing to a swarm: immune to weapons, whatever their type");
        Expect("Damage seen", m?.DamageSeen, 9);
    }

    // ── Spell resistance and evasion ─────────────────────────────────────────────────────────────────────────────

    private static void TestSpellResistance()
    {
        CharacterController watcher = Watcher(), foe = Foe();
        SpellSaveResolver.RollSpellResistance(watcher, foe, 5);
        Assert(watcher.Memory.About(foe) == null, "No spell resistance, no check, nothing learned");
        foe.Stats.SpellResistance = 18;
        ForceD20(15);
        SpellSaveResolver.RollSpellResistance(watcher, foe, 5);
        Expect("A check of 20 overcomes it: spell resistance seen", watcher.Memory.About(foe)?.SpellResistanceAtLeast, null);
        ForceD20(9);
        SpellSaveResolver.RollSpellResistance(watcher, foe, 5);
        ForceD20(4);
        SpellSaveResolver.RollSpellResistance(watcher, foe, 5);
        Expect("Checks of 14 and 9 fail: spell resistance at least", watcher.Memory.About(foe)?.SpellResistanceAtLeast, 15);
        foe.Stats.SpellResistance = 10;
        ForceD20(6);
        SpellSaveResolver.RollSpellResistance(watcher, foe, 5);
        Expect("A check of 11 overcomes it now: spell resistance seen", watcher.Memory.About(foe)?.SpellResistanceAtLeast, null);
    }

    private static void TestEvasion()
    {
        CharacterController watcher = Watcher(), foe = Foe("Monk", 9), plain = Create("Plain", CharacterTeam.Enemy, 7);
        SpellSaveResolver.ApplyEvasion(10, plain.Stats, true, out _);
        Assert(watcher.Memory.About(plain) == null, "Half damage on a save is no evasion");
        SpellSaveResolver.ApplyEvasion(10, foe.Stats, true, out _);
        SubjectMemory m = watcher.Memory.About(foe);
        Assert(m != null && m.EvasionSeen && !m.ImprovedEvasionSeen, "No damage on a save: evasion seen");
        SpellSaveResolver.ApplyEvasion(20, foe.Stats, false, out _);
        Assert(m != null && m.ImprovedEvasionSeen, "Half damage on a failed save: improved evasion seen");
    }

    // ── Who learns, and who asks ─────────────────────────────────────────────────────────────────────────────────

    private static void TestOnlookers()
    {
        CharacterController watcher = Watcher(), foe = Foe(), friend = Create("FoesFriend", CharacterTeam.Enemy, 6),
            dead = Create("Dead", CharacterTeam.Player, 7), asleep = Create("Asleep", CharacterTeam.Player, 8), blind = Create("Blind", CharacterTeam.Player, 9);
        dead.Stats.CurrentHP = -20;
        asleep.ApplyCondition(CombatConditionType.Asleep, 10, "Test");
        blind.ApplyCondition(CombatConditionType.Blinded, 10, "Test");
        Attack(foe, Roll(14, false));
        Assert(watcher.Memory.About(foe) != null && friend.Memory.About(foe) != null, "A foe and an ally of the target see the same");
        Assert(dead.Memory.Count == 0 && asleep.Memory.Count == 0 && blind.Memory.Count == 0, "The dead, the sleeping and the blind see nothing",
            dead.Memory.Count + ", " + asleep.Memory.Count + ", " + blind.Memory.Count);

        CharacterController hidden = Create("Hidden", CharacterTeam.Enemy, 10);
        Vanish(hidden);
        Attack(hidden, Roll(14, false));
        Damage(hidden, 5, AttackSource.Spell, DamageBypassTag.None, DamageType.Fire);
        Assert(watcher.Memory.About(hidden) == null, "Nobody learns about a creature that they do not see");
    }

    private static void TestQuestionsWriteNothing()
    {
        CharacterController watcher = Watcher(), foe = Foe();
        Assert(watcher.Memory.About(foe) == null && watcher.Memory.About(null) == null && !watcher.Memory.SawSpellAt(foe, SpellNames.FIREBALL)
               && watcher.Memory.HurtBy(foe) == 0 && watcher.Memory.Count == 0, "Asking about a stranger writes nothing");
        Attack(foe, Roll(14, false));
        SubjectMemory m = watcher.Memory.About(foe);
        Assert(m != null && m.TimesOwnSpellFailed(SpellNames.FIREBALL) == 0 && !m.ImmuneTo(DamageType.Acid) && m.SpellsSeen.Count == 0 && watcher.Memory.Count == 1,
            "Nor does asking what was not seen");
        watcher.Memory.Forget(foe);
        Assert(watcher.Memory.About(foe) == null && watcher.Memory.Count == 0, "A forgotten creature is a stranger");
        Assert(foe.EncounterEntityId != watcher.EncounterEntityId && foe.EncounterEntityId > 0, "Two creatures have two numbers");
    }

    private static void TestHurtBy()
    {
        CharacterController watcher = Watcher(), foe = Foe();
        watcher.DamageMemory.Record(watcher, foe, 6);
        Expect("Who hurt it is read from its damage memory", watcher.Memory.HurtBy(foe), 6);
        Expect("And not kept twice", watcher.Memory.Count, 0);
        CharacterController hidden = Create("Hidden", CharacterTeam.Enemy, 4);
        Vanish(hidden);
        watcher.DamageMemory.Record(watcher, hidden, 4);
        Assert(watcher.Memory.HurtBy(hidden) == 4 && watcher.Memory.About(hidden) == null, "It names an unseen attacker too: the reader asks first whether that one is known");
    }

    /// <summary>With no fight running the recorder notes nothing; a save outside a casting teaches its caster nothing.</summary>
    private static void TestNoFight()
    {
        CharacterController watcher = Watcher(), foe = Foe();
        SpellData hold = SpellDatabase.GetSpell(SpellNames.HOLD_PERSON).Clone();
        ForceD20(20);
        SaveRollRules.Roll(foe.Stats, SavingThrowType.Will, 15, SaveContext.ForSpellCast(hold, watcher), "test save");
        Assert(watcher.Memory.About(foe) == null, "A later save against a spell that holds a creature tells its caster nothing here");

        GameManager gm = GameManager.Instance;
        if (gm != null && gm.TurnOrder != null && gm.TurnOrder.IsCombatActive)
        {
            Debug.Log("  SKIP: the scene is in a fight");
            return;
        }
        OutcomeRecorder.TestField = null;
        Attack(foe, Roll(14, false));
        Damage(foe, 5, AttackSource.Weapon, DamageBypassTag.Slashing, DamageType.Slashing);
        Assert(watcher.Memory.Count == 0, "Outside a fight nothing is noted");
    }

    // ── Casts through the cast core ──────────────────────────────────────────────────────────────────────────────

    private static SpellSlot _slot;

    private static SpellCastRequest Prepare(CharacterController caster, Func<SpellData, SpellCastRequest> build, string spellId)
    {
        SpellcastingComponent sc = caster.gameObject.GetComponent<SpellcastingComponent>();
        if (sc == null)
        {
            sc = caster.gameObject.AddComponent<SpellcastingComponent>();
            sc.Init(caster.Stats);
        }
        SpellData template = SpellDatabase.GetSpell(spellId);
        sc.SpellSlots.Clear();
        _slot = new SpellSlot(template.SpellLevel, template.Clone(), false, "Wizard");
        sc.SpellSlots.Add(_slot);
        caster.Actions.Reset();
        SpellCastRequest req = build(template);
        req.Spell.HasMaterialComponent = false; // the test wizard carries no pouch
        req.Spell.HasFocusComponent = false;
        return req;
    }

    private static void Cast(GameManager gm, CharacterController caster, CharacterController target, string spellId) => Cast(gm, caster, target, spellId, out _);

    private static void Cast(GameManager gm, CharacterController caster, CharacterController target, string spellId, out CastOutcome o)
    {
        bool cast = gm.RunCastSync(Prepare(caster, t => SpellCastRequest.ForAI(caster, target, t), spellId), out o);
        Assert(cast && _slot.IsUsed, "Control: " + spellId + " is cast", "" + o);
    }

    private static void CastArea(GameManager gm, CharacterController caster, CharacterController target, string spellId)
    {
        Vector2Int at = target.GridPosition;
        bool cast = gm.RunCastSync(Prepare(caster, t => SpellCastRequest.ForAIArea(caster, t, new HashSet<Vector2Int> { at },
            new List<CharacterController> { target }, new GridIntersection(at.x + 1, at.y + 1)), spellId), out CastOutcome o);
        Assert(cast && _slot.IsUsed, "Control: " + spellId + " is cast at an area", "" + o);
    }

    private static bool CanCast(out GameManager gm)
    {
        gm = GameManager.Instance;
        if (gm == null || gm.Harness_OpenCastCount != 0)
        {
            Debug.Log("  SKIP: the casts (no scene GameManager, or a cast is open)");
            return false;
        }
        // Each cast runs the combat-end check, which would end a fight of this Play session (CORE-039).
        CombatEndRules.SideCounts sides = gm.GetCombatEndSides();
        if (sides.PlayersOut || sides.EnemiesOut)
        {
            Debug.Log("  SKIP: the casts (a side is out of the fight in this Play session)");
            return false;
        }
        return true;
    }

    private static void TestCasts()
    {
        if (!CanCast(out GameManager gm))
            return;
        CharacterController caster = Create("Wizard", CharacterTeam.Player, 2, cls: "Wizard", level: 9, intelligence: 20);
        CharacterController foe = Create("Foe", CharacterTeam.Enemy, 8, 6);
        CharacterController watcher = Create("Watcher", CharacterTeam.Enemy, 9, 9);

        // R22: the caster of a spell at one creature knows that it saved; nobody else is told.
        ForceD20(20);
        Cast(gm, caster, foe, SpellNames.HOLD_PERSON);
        Expect("A save against Hold Person: its caster knows of failures", caster.Memory.About(foe)?.TimesOwnSpellFailed(SpellNames.HOLD_PERSON), 1);
        Assert(watcher.Memory.About(foe) == null, "The onlooker does not learn that the target saved");
        SpellSeen seen = watcher.Memory.About(caster)?.SpellsSeen.Count == 1 ? watcher.Memory.About(caster).SpellsSeen[0] : null;
        Assert(seen != null && seen.SpellId == SpellNames.HOLD_PERSON && seen.SpellLevel == SpellDatabase.GetSpell(SpellNames.HOLD_PERSON).SpellLevel && seen.WasAt(foe) && !seen.WasAt(caster) && !seen.Healed && !seen.Countered
               && seen.Source == CastSourceKind.PreparedSlot, "It saw Hold Person cast at the target", seen?.SpellId + " level " + seen?.SpellLevel + " by " + seen?.Source);
        Assert(watcher.Memory.SawSpellAt(foe, SpellNames.HOLD_PERSON) && !watcher.Memory.SawSpellAt(foe, SpellNames.FIREBALL), "And remembers it as a spell at that creature");
        Assert(foe.Memory.About(caster)?.SpellsSeen.Count == 1 && foe.Memory.About(caster).SpellsSeen[0].WasAt(foe), "So does the target");
        Assert(caster.Memory.About(caster) == null, "The caster has no memory of itself");

        // A failed save is no failure.
        ForceD20(1);
        Cast(gm, caster, foe, SpellNames.HOLD_PERSON);
        Expect("A failed save adds none", caster.Memory.About(foe)?.TimesOwnSpellFailed(SpellNames.HOLD_PERSON), 1);

        // A language-dependent spell (PHB p.174; batch 17 step 17b): why the words failed is remembered, a save is no such reason.
        ForceD20(20);
        Cast(gm, caster, foe, SpellNames.COMMAND, out CastOutcome understood);
        Assert(understood?.Result != null && understood.Result.SaveSucceeded && caster.Memory.About(foe).TimesOwnSpellFailed(SpellNames.COMMAND) == 1
               && !caster.Memory.About(foe).OwnWordsFailed(SpellNames.COMMAND, LanguageDependentRules.ReasonNoLanguage), "A foe that saves against a Command understood it");
        int wits = foe.Stats.INT;
        foe.Stats.INT = 2;
        Cast(gm, caster, foe, SpellNames.COMMAND, out CastOutcome lostOnIt);
        Assert(lostOnIt?.Result != null && lostOnIt.Result.LanguageNotUnderstood && caster.Memory.About(foe).TimesOwnSpellFailed(SpellNames.COMMAND) == 2
               && caster.Memory.About(foe).OwnWordsFailed(SpellNames.COMMAND, LanguageDependentRules.ReasonNoLanguage)
               && !caster.Memory.About(foe).OwnWordsFailed(SpellNames.COMMAND, LanguageDependentRules.ReasonDeafened), "Its caster learns that a foe has no language", lostOnIt?.Result?.NoEffectReason);
        Assert(!caster.Memory.About(foe).MindImmunitySeen, "Neither a save nor words that are lost on it tell of a mind that no spell touches");
        foe.Stats.IsMindless = true;
        Cast(gm, caster, foe, SpellNames.SUGGESTION, out CastOutcome onMindless);
        Assert(onMindless?.Result != null && onMindless.Result.MindAffectingImmunityBlocked && caster.Memory.About(foe).OwnWordsFailed(SpellNames.SUGGESTION, LanguageDependentRules.ReasonNoLanguage),
            "And that a mindless one has none, though its immunity stops the spell first", onMindless?.Result?.NoEffectReason);
        Assert(caster.Memory.About(foe).MindImmunitySeen && watcher.Memory.About(foe)?.MindImmunitySeen != true, "Its caster learns that no spell touches its mind, the onlooker does not");
        foe.Stats.IsMindless = false;
        foe.Stats.INT = wits;

        // An area: the caster does not learn who saved (PHB p.177), but it sees the damage.
        ForceD20(20);
        CastArea(gm, caster, foe, SpellNames.FIREBALL);
        SubjectMemory m = caster.Memory.About(foe);
        Expect("A save against a Fireball: its caster knows of failures", m?.TimesOwnSpellFailed(SpellNames.FIREBALL), 0);
        Assert(m != null && m.DamageSeen > 0 && m.DamageSeen == watcher.Memory.About(foe)?.DamageSeen, "The caster and the onlooker see the damage",
            m?.DamageSeen + " and " + watcher.Memory.About(foe)?.DamageSeen);
        Assert(watcher.Memory.SawSpellAt(foe, SpellNames.FIREBALL), "The onlooker saw the creature in the Fireball");

        // Spell resistance: the caster sees that nothing came of it.
        foe.Stats.SpellResistance = 40;
        ForceD20(5);
        Cast(gm, caster, foe, SpellNames.HOLD_PERSON);
        Expect("Stopped by spell resistance: failures known", m?.TimesOwnSpellFailed(SpellNames.HOLD_PERSON), 2);
        Expect("The onlooker saw the resistance, at least", watcher.Memory.About(foe)?.SpellResistanceAtLeast, 15);
        foe.Stats.SpellResistance = 0;

        // The casting that hides its caster was still seen; what it casts then is not.
        int before = watcher.Memory.About(caster).SpellsSeen.Count;
        Cast(gm, caster, caster, SpellNames.INVISIBILITY);
        Assert(!SightRules.Sees(watcher, caster), "Control: the caster has vanished");
        Expect("The onlooker saw the Invisibility cast: spells seen", watcher.Memory.About(caster).SpellsSeen.Count, before + 1);
        Cast(gm, caster, caster, SpellNames.SHIELD);
        Expect("But not the Shield of a caster it does not see", watcher.Memory.About(caster).SpellsSeen.Count, before + 1);
    }

    private static SpellResult Missed(string why) => new SpellResult { RequiredAttackRoll = true, AttackHit = false, NoEffectReason = why };

    /// <summary>A spell that never reached its target did not fail against it.</summary>
    private static void TestWhatNeverArrived()
    {
        CharacterController caster = Create("Wizard", CharacterTeam.Player, 2, cls: "Wizard", level: 9, intelligence: 20), foe = Create("Foe", CharacterTeam.Enemy, 8);
        SpellCastRequest touch = SpellCastRequest.ForAI(caster, foe, SpellDatabase.GetSpell(SpellNames.GHOUL_TOUCH));
        void Finish(SpellResult result) => OutcomeRecorder.OnCastFinished(new CastContext(touch) { Result = result }, new CastOutcome(CastOutcomeKind.Resolved, CastStage.CombatEnd, "", result));
        Finish(Missed("is not a living creature"));
        Finish(new SpellResult { SummonedContactBlockedByProtection = true, NoEffectReason = "the barrier" });
        Assert(caster.Memory.About(foe) == null, "A missed Ghoul Touch and one that a ward keeps off are no failures of the spell, whatever the result says");
        Finish(new SpellResult { RequiredAttackRoll = true, AttackHit = true, NoEffectReason = "is not a living creature" });
        Expect("One that lands and does nothing is: failures known", caster.Memory.About(foe)?.TimesOwnSpellFailed(SpellNames.GHOUL_TOUCH), 1);

        if (!CanCast(out GameManager gm))
            return;
        foe.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.BLUR).Clone(), foe.Stats.CharacterName, 10);
        foe.Stats.SpellResistance = 40;
        ForceD20(19, percentile: 1);
        Cast(gm, caster, foe, SpellNames.RAY_OF_ENFEEBLEMENT, out CastOutcome lost);
        Assert(SightRules.Sees(caster, foe) && lost?.Result != null && !lost.Result.AttackHit && !string.IsNullOrEmpty(lost.Result.NoEffectReason), "Control: the ray hits and is lost in the Blur of a foe in sight", lost?.Result?.NoEffectReason);
        Expect("Failures known", caster.Memory.About(foe)?.TimesOwnSpellFailed(SpellNames.RAY_OF_ENFEEBLEMENT), 0);
        ForceD20(19);
        Cast(gm, caster, foe, SpellNames.RAY_OF_ENFEEBLEMENT);
        Expect("The ray that lands and meets spell resistance: failures known", caster.Memory.About(foe)?.TimesOwnSpellFailed(SpellNames.RAY_OF_ENFEEBLEMENT), 1);
    }

    /// <summary>One cast is one failure, though the target both saves and is of a kind that the spell cannot affect.</summary>
    private static void TestSavedAndUnaffected()
    {
        if (!CanCast(out GameManager gm))
            return;
        CharacterController caster = Create("Wizard", CharacterTeam.Player, 2, cls: "Wizard", level: 9, intelligence: 20), foe = Create("Foe", CharacterTeam.Enemy, 5, level: 6);
        ForceD20(20);
        Cast(gm, caster, foe, SpellNames.CAUSE_FEAR, out CastOutcome o);
        Assert(o?.Result != null && o.Result.SaveSucceeded && !string.IsNullOrEmpty(o.Result.NoEffectReason), "Control: a foe of 6 Hit Dice saves against Cause Fear, and is too powerful for it", o?.Result?.NoEffectReason);
        Expect("Failures known of that one cast", caster.Memory.About(foe)?.TimesOwnSpellFailed(SpellNames.CAUSE_FEAR), 1);
        Cast(gm, caster, foe, SpellNames.CAUSE_FEAR);
        Expect("And after another", caster.Memory.About(foe)?.TimesOwnSpellFailed(SpellNames.CAUSE_FEAR), 2);
    }

    /// <summary>A held charge's touch at the square of an unseen foe does not tell whom it met (batch 17 step 9).</summary>
    private static void TestHeldChargeAtSquare()
    {
        if (!CanCast(out GameManager gm))
            return;
        CharacterController caster = Create("Wizard", CharacterTeam.Player, 4, cls: "Wizard", level: 9, intelligence: 20), foe = Foe();
        ForceD20(20);
        Deliver(gm, caster, foe, atSquare: false);
        Expect("A foe in sight saves against a held Ghoul Touch: failures known", caster.Memory.About(foe)?.TimesOwnSpellFailed(SpellNames.GHOUL_TOUCH), 1);

        caster.Memory.Clear();
        Vanish(foe);
        Assert(!SightRules.Sees(caster, foe), "Control: the foe is out of sight");
        SpellResult saved = Deliver(gm, caster, foe, atSquare: true);
        Assert(saved != null && saved.AttackHit && saved.SaveSucceeded, "Control: the touch finds it and it saves");
        Assert(caster.Memory.About(foe) == null, "The caster is not told whom its touch met");
        foe.Stats.SpellResistance = 40;
        ForceD20(19);
        SpellResult resisted = Deliver(gm, caster, foe, atSquare: true);
        Assert(resisted != null && resisted.AttackHit && resisted.SpellResistanceChecked && !resisted.SpellResistancePassed, "Control: spell resistance stops the next one");
        Assert(caster.Memory.About(foe) == null, "Nor then");
    }

    /// <summary>The delivery as the paid attack step makes it (GameManager.DeliverHeldChargeThroughAttackStep).</summary>
    private static SpellResult Deliver(GameManager gm, CharacterController caster, CharacterController target, bool atSquare)
    {
        Prepare(caster, t => SpellCastRequest.ForAI(caster, target, t), SpellNames.GHOUL_TOUCH);
        SpellcastingComponent sc = caster.gameObject.GetComponent<SpellcastingComponent>();
        SpellData held = SpellDatabase.GetSpell(SpellNames.GHOUL_TOUCH).Clone();
        held.HasMaterialComponent = false;
        held.HasFocusComponent = false;
        sc.SetHeldTouchCharge(held, null);
        SpellCastRequest delivery = SpellCastRequest.ForAIHeldChargeDelivery(caster, target);
        delivery.DeliveryStepCommitted = true;
        delivery.DeliveryAtSquare = atSquare;
        bool made = gm.RunCastSync(delivery, out CastOutcome o);
        Assert(made, "Control: the held charge is delivered", "" + o);
        sc.ClearHeldTouchCharge("CreatureMemoryTests");
        return o?.Result;
    }

    /// <summary>A caster out of sight was seen casting when its attack spell gave it away, but not when it only comes into view after.</summary>
    private static void TestCastFromOutOfSight()
    {
        if (!CanCast(out GameManager gm))
            return;
        CharacterController caster = Create("Wizard", CharacterTeam.Player, 2, cls: "Wizard", level: 9, intelligence: 20), foe = Create("Foe", CharacterTeam.Enemy, 8),
            watcher = Create("Watcher", CharacterTeam.Enemy, 9, 9);
        Vanish(caster);
        ForceD20(1);
        Assert(!SightRules.Sees(watcher, caster), "Control: the caster is invisible");
        Cast(gm, caster, foe, SpellNames.RAY_OF_ENFEEBLEMENT);
        Assert(SightRules.Sees(watcher, caster), "Control: its ray ends the invisibility");
        Expect("The onlooker saw it cast the ray: spells seen", watcher.Memory.About(caster)?.SpellsSeen.Count, 1);

        watcher.Memory.Clear();
        FogCloudAreaEffect fog = new GameObject("CreatureMemoryTests_Fog").AddComponent<FogCloudAreaEffect>();
        try
        {
            fog.CasterLevel = 5;
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    fog.AffectedCells.Add(caster.GridPosition + new Vector2Int(x, y));
            AreaEffectManager.Instance.RegisterAreaEffect(fog);
            DarknessAreaEffect.InvalidateVisionCache();
            Assert(!SightRules.Sees(watcher, caster), "Control: the caster stands in fog");
            Vector2Int from = caster.GridPosition;
            Cast(gm, caster, caster, SpellNames.DIMENSION_DOOR);
            Assert(caster.GridPosition != from && SightRules.Sees(watcher, caster), "Control: Dimension Door takes it into the open", from + " to " + caster.GridPosition);
            Assert(watcher.Memory.About(caster) == null, "The onlooker that sees it arrive did not see it cast");
        }
        finally
        {
            AreaEffectManager.Instance.UnregisterAreaEffect(fog);
            UnityEngine.Object.DestroyImmediate(fog.gameObject);
            DarknessAreaEffect.InvalidateVisionCache();
        }
    }

    private static void TestCountered()
    {
        CharacterController caster = Create("Wizard", CharacterTeam.Player, 2, cls: "Wizard"), foe = Foe(), watcher = Create("Watcher", CharacterTeam.Enemy, 6);
        SpellCastRequest req = SpellCastRequest.ForAI(caster, foe, SpellDatabase.GetSpell(SpellNames.HOLD_PERSON));

        var lost = new CastContext(req);
        OutcomeRecorder.OnCastFinished(lost, new CastOutcome(CastOutcomeKind.Failed, CastStage.Distraction, "distracted"));
        Assert(watcher.Memory.About(caster) == null, "A spell lost before it went off was not seen cast");

        var countered = new CastContext(req);
        OutcomeRecorder.OnSpellCast(countered);
        OutcomeRecorder.OnCastFinished(countered, new CastOutcome(CastOutcomeKind.Failed, CastStage.Counterspell, "countered"));
        SubjectMemory m = watcher.Memory.About(caster);
        Assert(m != null && m.SpellsSeen.Count == 1 && m.SpellsSeen[0].Countered && !m.SpellsSeen[0].WasAt(foe), "A countered spell shows a caster, and reached nobody");
        Expect("Its caster is not told that it failed against the target", caster.Memory.About(foe)?.TimesOwnSpellFailed(SpellNames.HOLD_PERSON), null);

        var ringed = new CastContext(req);
        OutcomeRecorder.OnSpellCast(ringed);
        OutcomeRecorder.OnCastFinished(ringed, new CastOutcome(CastOutcomeKind.Failed, CastStage.RingCounterspell, "ring"));
        Assert(m != null && m.SpellsSeen.Count == 2 && m.SpellsSeen[1].Countered && !m.SpellsSeen[1].WasAt(foe) && !watcher.Memory.SawSpellAt(foe, SpellNames.HOLD_PERSON),
            "So does one that a Ring of Counterspells stops");
        Expect("And its caster is told no more", caster.Memory.About(foe)?.TimesOwnSpellFailed(SpellNames.HOLD_PERSON), null);
    }
}
}
