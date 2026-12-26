using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DND35.AI;
using DND35.AI.Knowledge;
using DND35.AI.Personality;
using DND35.AI.Valuation;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.AI
{
/// <summary>
/// Net 3 of batch 17 (docs/designs/fair_sight_batch17.md "Nets"; step 15b): two boards that differ only in something the observer cannot
/// know must give it the same answers, facts, numbers, considerations and maneuver scores alike. Each twin has its control: under open
/// information the same change must show, or the twin would prove nothing. Step 17 added the choices that take a list of creatures, step 17b whom a spell may be aimed at; step 18 where it is taken to be; steps 19 to 19b add the choices they convert as rows
/// of <see cref="ReadAll"/> and the hidden facts they concern as twins. Play mode only.
/// </summary>
public static class FairTwinTests
{
    private static int _passed;
    private static int _failed;

    private static readonly SpecialAttackType[] Maneuvers = { SpecialAttackType.Trip, SpecialAttackType.Disarm, SpecialAttackType.Grapple, SpecialAttackType.Sunder };
    private static readonly string[] Spells = { SpellNames.HOLD_PERSON, SpellNames.CHARM_PERSON, SpellNames.FIREBALL, SpellNames.CURE_LIGHT_WOUNDS };

    /// <summary>Sounds of 30 ft. that everybody hears, fail to move the mindless, or spare an evil outsider.</summary>
    private static readonly AuraAbilityDefinition[] Howls =
    {
        new AuraAbilityDefinition { Name = "Howl", RangeFeet = 30, IsSonic = true, OwnKindImmune = false },
        new AuraAbilityDefinition { Name = "Moan", RangeFeet = 30, IsSonic = true, IsMindAffecting = true, OwnKindImmune = false, HdCap = 8 },
        new AuraAbilityDefinition { Name = "Bay", RangeFeet = 30, IsSonic = true, ExemptEvilOutsiders = true, OwnKindImmune = false }
    };

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== FAIR TWIN TESTS (batch 17 step 15b) ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        TestFoeInView();
        TestUnnoticedFoe();
        TestFoeOutOfSight();
        TestOwnSideAgainstTheFoe();
        TestChoicesOfTheGameManager();
        TestReachOfALargeCaster();
        TestSpellThatFails();
        TestWordsKnownToFail();
        TestControls();
        Debug.Log($"====== Fair Twin Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = null)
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

    // ── What the observer is told ──

    /// <summary>Every answer about <paramref name="foe"/>, one a line, and what the AI makes of them.</summary>
    private static List<string> ReadAll(CharacterController watcher, CharacterController foe)
    {
        var lines = new List<string>();
        void Add(string what, object value) => lines.Add(what + " = " + FrameCheck.Text(value));
        Add("Known", KnowledgeService.KnownTo(watcher).Count);
        Add("RulesRoster", KnowledgeService.RulesRoster(watcher).Count);
        Add("Where", KnowledgeService.Where(watcher, foe));
        ITargetView view = KnowledgeService.ViewOf(watcher, foe);
        foreach (FactKey key in Enum.GetValues(typeof(FactKey)))
            Add("Fact " + key, view.Get(key));
        foreach (CombatConditionType condition in Enum.GetValues(typeof(CombatConditionType)))
            Add("Condition " + condition, view.Has(FactKey.Condition, condition.ToString()));

        SubjectNumbers n = KnowledgeService.Numbers(watcher, foe);
        lines.AddRange(FrameCheck.Describe(n).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        foreach (string save in new[] { "Fortitude negates", "Reflex half", "Will negates" })
            Add(save, n.SaveBonusAgainst(save));
        foreach (DamageType type in Enum.GetValues(typeof(DamageType)))
            Add("Resistance " + type, n.EnergyResistance(type));
        foreach (string id in Spells)
        {
            SpellData spell = SpellDatabase.GetSpell(id);
            Add(id, n.HarmedBy(spell) + " " + n.HealedBy(spell) + " " + n.SwarmImmuneTo(spell) + " " + n.LanguageProblem(spell, watcher));
        }
        Add("Armor gain", n.ArmorClassGain(4, 4, 2, 2));
        Add("Miss chances", n.MissChanceFrom(watcher, false) + " " + n.MissChanceFrom(watcher, true) + " " + n.MissChanceIfOutlinedFrom(watcher, true));
        Add("Sword hit", n.HitAfterMitigation(watcher, 1, 8, 3, watcher.GetEquippedMainWeapon(), false));
        Add("Touch", n.TouchAttackModifierOf(watcher, null) + " " + n.TouchArmorClassAgainst(watcher) + " " + n.TouchNotConcealedChance(watcher, false));
        Add("Counter trip", n.CanCounterTrip(watcher));
        Add("Too large to hold", n.GrappleHoldFailsBySize(watcher));
        Add("Blow", n.MeleeModifierAgainst(watcher) + " " + n.AoOHitChance(watcher) + " " + n.ExpectedAoODamage(watcher) + " " + n.RerollsConcealment(watcher));
        Add("Round", AttackValue.ExpectedRoundDamage(foe, 15, watcher, watcher));
        Add("Main hit", n.MainHitDice(out int count, out int sides, out int bonus) + " " + count + "d" + sides + "+" + bonus);
        foreach (NaturalAttackDefinition natural in n.NaturalAttacks)
        {
            n.NaturalHitDice(natural, out count, out sides, out bonus);
            Add("Natural attack " + natural.Name, count + "d" + sides + "+" + bonus);
        }
        // Whom the choices of step 17 take in.
        List<CharacterController> known = KnowledgeService.KnownTo(watcher);
        Add("Shooting provokes for", ThreatSystem.CalculateExpectedAoODamageForRangedAttack(watcher));
        Add("Drinking provokes for", AiConsumableChooser.ProvocationCost(watcher, known));
        Add("A foe in reach", AIProfile.HasOtherEnemyInReach(watcher, null, known));
        Add("Nearest foe", AIService.FindClosestAliveEnemy(watcher, known) != null);
        Add("Escape square", AIProfile.DefaultChooseGrappleEscapeSquare(watcher, new List<Vector2Int> { new Vector2Int(61, 61), new Vector2Int(59, 59) }, null, known));

        // Where the choices of step 18 take it to be.
        Add("Steps to it", KnownPlace.Distance(watcher, foe) + " " + KnownPlace.Distance(watcher, foe, chebyshev: false) + " " + KnownPlace.AnchorDistance(watcher, foe)
            + " " + KnownPlace.DistanceFrom(watcher, new Vector2Int(62, 62), 10, foe, chebyshev: true) + " " + KnownPlace.CastDistance(watcher, foe));
        Add("In reach", KnownPlace.InWeaponRange(watcher, foe) + " " + AiHeightChoice.CanEverReachInMelee(watcher, foe));
        Add("Place to go", AIService.PlaceToGo(watcher, foe));
        var heights = new AiHeightChoice(watcher, foe, known, hasRangedOption: false, budgetSquares: 6);
        Add("Heights", heights.OutOfReachFeet + " " + heights.AttackReachesFrom(watcher.GridPosition, 5) + " " + AiHeightChoice.Describe(heights.Options(watcher.GridPosition, null)));

        // Whom a spell may be aimed at (step 17b): the same answers as its score's, above.
        foreach (string id in new[] { SpellNames.MAGIC_MISSILE, SpellNames.COMMAND, SpellNames.SUGGESTION })
        {
            SpellData spell = SpellDatabase.GetSpell(id);
            Add("Wasted " + id, AISpellcastingStrategist.IsWastedOnSwarm(watcher, spell, foe) + " " + AISpellcastingStrategist.IsRefusedLanguageOrSuggestionTarget(spell, watcher, foe));
        }

        // The observer's own numbers, where a question takes in the foe as well.
        SubjectNumbers own = KnowledgeService.Numbers(watcher, watcher);
        Add("Its hit on the watcher", TurnOptionValue.AverageHitOn(watcher, foe, watcher));
        Add("The watcher's opportunity attack", own.AoOHitChance(foe) + " " + own.ExpectedAoODamage(foe));
        foreach (AuraAbilityDefinition howl in Howls)
            Add("Reached by " + howl.Name, own.SonicAttackSubjects(howl, null, new List<CharacterController> { watcher, foe }, null));

        foreach (ConsiderationId id in Enum.GetValues(typeof(ConsiderationId)))
            Add("Consideration " + id, Considerations.Evaluate(id, view));
        foreach (SpecialAttackType type in Maneuvers)
        {
            ManeuverScoreInputs inputs = AiManeuverChooser.Gather(watcher, foe, type);
            ManeuverScore score = AiManeuverChooser.Score(inputs);
            Add("Maneuver " + type, string.Format(CultureInfo.InvariantCulture, "{0} {1:R} {2:R} {3:R} {4:R} {5:R} {6:R} {7}", score.Wins, inputs.SuccessChance,
                inputs.CounterChance, inputs.ExpectedAoODamage, inputs.AttackValue, inputs.TargetThreat, score.Net, inputs.AlliesThreatening));
        }
        return lines;
    }

    private static string Difference(List<string> a, List<string> b)
    {
        var text = new StringBuilder();
        for (int i = 0; i < Math.Max(a.Count, b.Count); i++)
        {
            string x = i < a.Count ? a[i] : "-", y = i < b.Count ? b[i] : "-";
            if (x != y)
                text.Append(text.Length > 0 ? "; " : "").Append(x).Append(" -> ").Append(y);
        }
        return text.ToString();
    }

    /// <summary>One twin: the board, then the same board with <paramref name="hidden"/> done to the foe behind the observer's back.</summary>
    private static void Twin(string what, Action<CharacterController> hidden, Action<CharacterController, CharacterController> before = null, bool shownWhenOpen = true)
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe(61);
        board.Add("Friend", CharacterTeam.Player, 60, 62);
        FairBoard.Wear(watcher, ItemID.WeaponLongsword, EquipSlot.RightHand);
        FairBoard.Wear(foe, ItemID.ArmorPlate, EquipSlot.Armor);
        FairBoard.Wear(foe, ItemID.WeaponLongsword, EquipSlot.RightHand);
        foe.Stats.CurrentHP = foe.Stats.TotalMaxHP - 5;
        before?.Invoke(watcher, foe);
        var open = new OmniscientKnowledgeProvider(() => new List<CharacterController>(board.Creatures));
        List<string> Under(IKnowledgeProvider provider)
        {
            KnowledgeService.Provider = provider;
            return ReadAll(watcher, foe);
        }
        List<string> fairOne = Under(board.Provider), openOne = Under(open);
        hidden(foe);
        List<string> fairTwo = Under(board.Provider), openTwo = Under(open);
        string leaked = Difference(fairOne, fairTwo);
        Assert(leaked.Length == 0, "Not told: " + what, leaked);
        if (shownWhenOpen)
            Assert(Difference(openOne, openTwo).Length > 0, "And open information tells: " + what);
    }

    // ── The twins ──

    private static void TestFoeInView()
    {
        Twin("how many hit points a hurt foe has left", f => f.Stats.CurrentHP = 3);
        Twin("a foe's armor class (a natural armor bonus)", f => f.Stats.NaturalArmorBonus += 6);
        Twin("that its plate is magic", f => FairBoard.Wear(f, ItemID.ArmorPlatePlus1, EquipSlot.Armor));
        Twin("a deflection bonus", f => f.Stats.DeflectionBonus += 3);
        Twin("its base attack bonus", f => f.Stats.BaseAttackBonusOverride = 14);
        Twin("its Strength", f => f.Stats.STR += 10);
        Twin("its Dexterity", f => f.Stats.DEX += 8);
        Twin("its Constitution", f => f.Stats.CON += 6);
        Twin("its Wisdom", f => f.Stats.WIS += 10);
        Twin("a feat for trips", f => f.Stats.AddFeat("Improved Trip"), shownWhenOpen: false);
        Twin("a feat for grapples", f => f.Stats.AddFeat("Improved Grapple"));
        Twin("spell resistance", f => f.Stats.SpellResistance = 25);
        Twin("fire resistance", f => f.Stats.DamageResistances.Add(new DamageResistanceEntry { Type = DamageType.Fire, Amount = 10 }));
        Twin("immunity to cold", f => f.Stats.DamageImmunities.Add(DamageType.Cold));
        Twin("damage reduction", f => f.Stats.DamageReductions.Add(new DamageReductionEntry { Amount = 10, BypassAnyTag = DamageBypassTag.Silver }));
        Twin("that it feels sick", f => f.ApplyCondition(CombatConditionType.Sickened, 5, "Test"));
        Twin("that it is shaken", f => f.ApplyCondition(CombatConditionType.Shaken, 5, "Test"));
        Twin("a cat's grace nobody saw cast", f =>
        {
            f.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.CATS_GRACE).Clone(), f.Stats.CharacterName, 5);
        });
        Twin("a mindless humanoid", f => f.Stats.IsMindless = true);
        Twin("that it understands no language", f => f.Stats.INT = 2);
        Twin("that a foe that withstood a suggestion has gone deaf since", f => f.ApplyCondition(CombatConditionType.Deafened, 5, "Test"),
            (watcher, foe) => watcher.Memory.Open(foe).NoteOwnSpellFailed(SpellNames.SUGGESTION));
        Twin("that it stands in a Silence since", f => Silence(f, f),
            (watcher, foe) => watcher.Memory.Open(foe).NoteOwnSpellFailed(SpellNames.SUGGESTION));
        Twin("that a dying foe has become stable", f => f.Stats.CurrentHP = -4, (watcher, foe) => foe.Stats.CurrentHP = -5);
    }

    private static void TestUnnoticedFoe()
    {
        void Hide(CharacterController watcher, CharacterController foe) => FairBoard.Vanish(foe);
        Twin("where an unnoticed foe is", f => TestHelpers.SetGridPosition(f, 75, 71), Hide);
        Twin("that an unnoticed foe has flown up", f => f.SetElevation(20, "twin"), Hide);
        Twin("that an unnoticed foe is as good as dead", f => f.Stats.CurrentHP = 1, Hide);
        Twin("what an unnoticed foe holds", f => FairBoard.Wear(f, ItemID.WeaponLongbow, EquipSlot.RightHand), Hide);
        Twin("that an unnoticed foe lies on the ground", f => f.ApplyCondition(CombatConditionType.Prone, 5, "Test"), Hide);
    }

    private static void TestFoeOutOfSight()
    {
        void Lose(CharacterController watcher, CharacterController foe)
        {
            FairBoard.Saw(watcher, foe);
            FairBoard.Vanish(foe);
        }
        Twin("that a foe out of sight has left its square", f => TestHelpers.SetGridPosition(f, 75, 71), Lose);
        Twin("that it has flown up", f => f.SetElevation(20, "twin"), Lose);
        Twin("that it is healed", f => f.Stats.CurrentHP = f.Stats.TotalMaxHP, Lose);
        Twin("that it lies on the ground", f => f.ApplyCondition(CombatConditionType.Prone, 5, "Test"), Lose);
        Twin("that it has taken its armor off", f =>
        {
            global::Inventory inventory = f.GetComponent<InventoryComponent>().CharacterInventory;
            inventory.ArmorRobeSlot = null;
            inventory.RecalculateStats();
        }, Lose);
        Twin("that it has fallen", f => f.Stats.CurrentHP = -3, Lose);
        Twin("that it has grown, sword in hand", f => f.Stats.TryShiftCurrentSize(1), Lose);
        Twin("that it has shrunk", f => f.Stats.TryShiftCurrentSize(-1), Lose);
        void ChangeShape(CharacterController f)
        {
            f.Stats.CreatureType = "Undead";
            f.Stats.SetNaturalAttacks(new[] { Claw(8) });
        }
        Twin("that it has taken another shape", ChangeShape, Lose);
        void LoseClawed(CharacterController watcher, CharacterController foe)
        {
            FairBoard.Wear(foe, ItemID.None, EquipSlot.RightHand);
            foe.Stats.SetNaturalAttacks(new[] { Claw(6) });
            Lose(watcher, foe);
        }
        Twin("that a clawed foe has grown", f => f.Stats.TryShiftCurrentSize(1), LoseClawed);
        Twin("that a clawed foe has other claws", ChangeShape, LoseClawed);
    }

    private static NaturalAttackDefinition Claw(int dice)
        => new NaturalAttackDefinition { Name = "Claw", DamageDice = dice, Count = 2, PhysicalDamageTypes = DamageBypassTag.Slashing };

    /// <summary>The numbers of its own side are true, but a foe that they take in keeps its secrets.</summary>
    private static void TestOwnSideAgainstTheFoe()
    {
        void Warded(CharacterController watcher, CharacterController foe)
            => watcher.Stats.DamageReductions.Add(new DamageReductionEntry { Amount = 5, BypassAnyTag = DamageBypassTag.Magic });
        Twin("that a foe's sword is magic, to a watcher whom only magic hurts", f => FairBoard.Wear(f, ItemID.WeaponLongswordPlus1, EquipSlot.RightHand), Warded);
        Twin("that a foe is immune to a moan", f => f.Stats.Immunities.immuneToMindAffecting = true);
        Twin("that an outsider is evil, which a bay spares", f => f.Stats.CharacterAlignment = Alignment.LawfulEvil, (watcher, foe) =>
        {
            foe.Stats.CreatureType = "Outsider";
            foe.Stats.CharacterAlignment = Alignment.TrueNeutral;
        });
        Twin("that an unnoticed foe has left the reach of a howl", f => TestHelpers.SetGridPosition(f, 75, 71), (watcher, foe) => FairBoard.Vanish(foe));
    }

    /// <summary>Two choices that a GameManager makes for its own creatures: a coup de grace, and where a Dimension Door leads.</summary>
    private static void TestChoicesOfTheGameManager()
    {
        using var board = new FairBoard();
        // On squares that the scene's grid (20 by 20) has.
        CharacterController watcher = board.Add("Watcher", CharacterTeam.Player, 10, 10), foe = board.Add("Foe", CharacterTeam.Enemy, 13, 10);
        var gmObject = new GameObject("FairTwinTests_GameManager");
        GameObject gridObject = null;
        try
        {
            GameManager gm = gmObject.AddComponent<GameManager>();
            SquareGrid grid = SquareGrid.Instance;
            if (grid == null)
            {
                gridObject = new GameObject("FairTwinTests_Grid");
                grid = gridObject.AddComponent<SquareGrid>();
                grid.Width = grid.Height = 20;
                grid.GenerateGrid();
            }
            gm.Grid = grid;
            gm.PCs.Clear();
            gm.NPCs.Clear();
            gm.PCs.Add(watcher);
            gm.NPCs.Add(foe);
            var open = new OmniscientKnowledgeProvider(() => new List<CharacterController>(board.Creatures));
            SpellData door = SpellDatabase.GetSpell(SpellNames.DIMENSION_DOOR);
            Vector2Int? Escape(IKnowledgeProvider provider)
            {
                KnowledgeService.Provider = provider;
                Vector2Int? to = gm.ChooseDimensionDoorDestination(watcher, door);
                KnowledgeService.Provider = board.Provider;
                return to;
            }

            FairBoard.Saw(watcher, foe);
            FairBoard.Vanish(foe);
            Vector2Int? fairOne = Escape(board.Provider), openOne = Escape(open);
            TestHelpers.SetGridPosition(foe, 7, 7);
            Vector2Int? fairTwo = Escape(board.Provider), openTwo = Escape(open);
            Assert(fairOne.HasValue && fairOne == fairTwo, "Not told: where a remembered foe has gone, by the place a Dimension Door leads to", fairOne + " -> " + fairTwo);
            Assert(openOne.HasValue && openOne != openTwo, "And open information tells: where a Dimension Door leads to", openOne + " -> " + openTwo);

            // Where to walk (step 18): an unseen foe beside the way, or far from it.
            AIService ai = GameManager.Instance != null ? GameManager.Instance.GetComponent<AIService>() : null;
            Vector2Int? Walk(IKnowledgeProvider provider, Vector2Int foeAt)
            {
                TestHelpers.SetGridPosition(foe, foeAt.x, foeAt.y);
                KnowledgeService.Provider = provider;
                SquareCell to = ai?.EvaluateMovementOptions(watcher, new Vector2Int(18, 10), retreat: false, rejectProvokingPaths: true);
                KnowledgeService.Provider = board.Provider;
                return to != null ? to.Coords : (Vector2Int?)null;
            }
            FairBoard.Wear(foe, ItemID.WeaponLongsword, EquipSlot.RightHand); // it threatens the squares about it
            Vector2Int beside = new Vector2Int(13, 8), away = new Vector2Int(2, 2);
            Vector2Int? fairBeside = Walk(board.Provider, beside), fairAway = Walk(board.Provider, away);
            Assert(ai != null && fairBeside.HasValue && fairBeside == fairAway, "Not told: that an unseen foe threatens the way it goes", fairBeside + " -> " + fairAway);
            Vector2Int? openBeside = Walk(open, beside), openAway = Walk(open, away);
            Assert(openAway.HasValue && openBeside != openAway, "And open information tells: that a foe threatens the way", openBeside + " -> " + openAway);

            CharacterController mark = board.Add("Mark", CharacterTeam.Enemy, 10, 13);
            gm.NPCs.Add(mark);
            // A confused creature in the dark, and a foe it has no square for: it strikes blindly at best, and walks nowhere.
            TestHelpers.InLight(LightLevel.Dark, () =>
            {
                Vector2Int? Stumble(IKnowledgeProvider provider, Vector2Int markAt)
                {
                    TestHelpers.SetGridPosition(mark, markAt.x, markAt.y);
                    KnowledgeService.Provider = provider;
                    SquareCell to = ConfusedBehaviorController.ApproachCell(gm, watcher, mark);
                    KnowledgeService.Provider = board.Provider;
                    return to != null ? to.Coords : (Vector2Int?)null;
                }
                Vector2Int north = new Vector2Int(10, 17), east = new Vector2Int(17, 10);
                Assert(AiTargetFilter.Notices(watcher, mark) && AIService.PlaceToGo(watcher, mark) == null, "In the dark a foe may be struck at, though nobody knows its square");
                Assert(Stumble(board.Provider, north) == null && Stumble(board.Provider, east) == null, "Not told: where a foe in the dark is, by the way a confused creature walks");
                Vector2Int? openNorth = Stumble(open, north), openEast = Stumble(open, east);
                Assert(openNorth.HasValue && openNorth != openEast, "And open information tells: where a confused creature walks", openNorth + " -> " + openEast);
                Assert(ai != null && ai.EvaluateMovementOptions(watcher, AIService.PlaceToGo(watcher, mark), retreat: false) == null
                    && ai.EvaluateMovementOptions(watcher, KnownPlace.SquareOf(watcher, mark), retreat: true) == null
                    && ai.EvaluateWithdrawRetreatDestination(watcher, KnownPlace.SquareOf(watcher, mark)) == null,
                    "Without a square for the foe there is no move toward it, away from it or to withdraw to");
            });
            gm.NPCs.Remove(mark);

            TestHelpers.SetGridPosition(foe, 11, 10);
            foe.Stats.CurrentHP = -3;
            Assert(gm.GetAdjacentHelplessEnemiesForCoupDeGrace(watcher).Contains(foe) && KnowledgeService.KnownTo(watcher).Contains(foe),
                "An unseen foe lies helpless beside the watcher, who remembers it elsewhere");
            Assert(!gm.CoupDeGraceTargetsForAI(watcher).Contains(foe), "Not told: that a coup de grace is there to take");
            KnowledgeService.Provider = open;
            Assert(gm.CoupDeGraceTargetsForAI(watcher).Contains(foe), "And open information tells: that a coup de grace is there to take");
            KnowledgeService.Provider = board.Provider;
            foe.ForceEndInvisibility("test");
            Assert(gm.CoupDeGraceTargetsForAI(watcher).Contains(foe), "Told: that a helpless foe in view can be given a coup de grace");
        }
        finally
        {
            if (gridObject != null)
                UnityEngine.Object.DestroyImmediate(gridObject);
            UnityEngine.Object.DestroyImmediate(gmObject);
        }
    }

    /// <summary>A spell's range counts from one square of the caster (CasterLevelRules.DistanceToTarget), whether it sees its target or remembers it.</summary>
    private static void TestReachOfALargeCaster()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe(65);
        watcher.Stats.TryShiftCurrentSize(1);
        Assert(watcher.GetOccupiedSquares().Count == 4, "Fixture: a Large caster");
        int seen = KnownPlace.CastDistance(watcher, foe), seenFrom = KnownPlace.CastDistanceFrom(watcher, new Vector2Int(61, 63), foe);
        FairBoard.Saw(watcher, foe);
        FairBoard.Vanish(foe);
        int believed = KnownPlace.CastDistance(watcher, foe), believedFrom = KnownPlace.CastDistanceFrom(watcher, new Vector2Int(61, 63), foe);
        Assert(!KnownPlace.IsSeen(watcher, foe) && seen == 5 && believed == seen && believedFrom == seenFrom, "A Large caster is as far from a foe it remembers as from one it sees",
            seen + "/" + seenFrom + " -> " + believed + "/" + believedFrom);
    }

    /// <summary>
    /// The score of a spell and the choice of its target must agree (step 17b): a wizard that thought its spells worth casting at a
    /// swarm and could aim none of them did nothing, round after round. It tries each once and has learned (R22).
    /// </summary>
    private static void TestSpellThatFails()
    {
        void Fails(string what, string spellId, Action<CharacterController> immune, string wordsFailed = null)
        {
            using var board = new FairBoard();
            CharacterController watcher = board.Add("Watcher", CharacterTeam.Player, 60, cls: "Wizard", intelligence: 16), foe = board.Foe(62);
            immune(foe);
            SpellData spell = SpellDatabase.GetSpell(spellId);
            CharacterController Aim() => AISpellcastingStrategist.SelectBestSpellTarget(watcher, spell, foe, KnowledgeService.KnownTo(watcher), null);
            Assert(Aim() == foe && AISpellcastingStrategist.IsWorthwhileSpellTarget(watcher, spell, foe, null), "Not told before it tries: " + what);
            watcher.Memory.Open(foe).NoteOwnSpellFailed(spellId);
            if (wordsFailed != null)
            {
                Assert(Aim() == foe, "A failure for another reason, a save, does not tell " + what);
                watcher.Memory.Open(foe).NoteOwnWordsFailed(spellId, wordsFailed);
            }
            Assert(Aim() == null && !AISpellcastingStrategist.IsWorthwhileSpellTarget(watcher, spell, foe, null), "Told once its spell has failed: " + what);
            watcher.Memory.Clear();
            KnowledgeService.Provider = new OmniscientKnowledgeProvider(() => new List<CharacterController>(board.Creatures));
            Assert(Aim() == null, "And open information tells: " + what);
            KnowledgeService.Provider = board.Provider;
        }
        Fails("that a swarm is immune to a magic missile", SpellNames.MAGIC_MISSILE, f => f.Stats.IsSwarm = true);
        Fails("that a foe cannot understand a command", SpellNames.COMMAND, f => f.Stats.INT = 2, LanguageDependentRules.ReasonNoLanguage);
    }

    private static void Silence(CharacterController on, CharacterController by)
        => EffectService.ApplySilence(on, SpellDatabase.GetSpell(SpellNames.SILENCE).Clone(), by.Stats.CharacterName, 5, 10);

    /// <summary>
    /// A caster knows without trying that its words do not carry when it is silenced itself, or when it made or saw the cause of the
    /// foe's deafness or silence (DC10; step 17b). Of the same causes made behind its back it is told nothing.
    /// </summary>
    private static void TestWordsKnownToFail()
    {
        void Known(string what, Action<CharacterController, CharacterController> cause, bool told)
        {
            using var board = new FairBoard();
            CharacterController watcher = board.Add("Watcher", CharacterTeam.Player, 60, cls: "Wizard", intelligence: 16), foe = board.Foe(62);
            SpellData suggestion = SpellDatabase.GetSpell(SpellNames.SUGGESTION);
            bool before = AISpellcastingStrategist.IsRefusedLanguageOrSuggestionTarget(suggestion, watcher, foe);
            cause(watcher, foe);
            Assert(LanguageDependentRules.SpellProblem(suggestion, watcher, foe) != null, "Control: no words reach the foe: " + what);
            Assert(!before && AISpellcastingStrategist.IsRefusedLanguageOrSuggestionTarget(suggestion, watcher, foe) == told, (told ? "Told without a try: " : "Not told: ") + what);
        }
        void SawCast(CharacterController watcher, CharacterController at, string spellId)
            => watcher.Memory.Open(at).NoteSpell(new SpellSeen(spellId, 2, CastSourceKind.PreparedSlot, false, false, 1, new[] { at.EncounterEntityId }));
        Known("that the caster stands in a Silence itself", (w, f) => Silence(w, f), told: true);
        Known("that the foe is under the caster's own Silence", (w, f) => Silence(f, w), told: true);
        Known("that the foe is under a Silence the caster saw cast", (w, f) => { Silence(f, f); SawCast(w, f, SpellNames.SILENCE); }, told: true);
        Known("that the foe is under a Silence nobody saw cast", (w, f) => Silence(f, f), told: false);
        Known("that the foe is deaf", (w, f) => f.ApplyCondition(CombatConditionType.Deafened, 5, "Test"), told: false);
    }

    /// <summary>What does show must show, or the twins above would pass on a provider that says nothing.</summary>
    private static void TestControls()
    {
        void Shown(string what, Action<CharacterController> change)
        {
            using var board = new FairBoard();
            CharacterController watcher = board.Watcher(), foe = board.Foe(61);
            FairBoard.Wear(watcher, ItemID.WeaponLongsword, EquipSlot.RightHand);
            FairBoard.Wear(foe, ItemID.WeaponLongsword, EquipSlot.RightHand);
            List<string> one = ReadAll(watcher, foe);
            change(foe);
            Assert(Difference(one, ReadAll(watcher, foe)).Length > 0, "Told: " + what);
        }
        Shown("that a foe in view is wounded", f => f.Stats.CurrentHP -= 5);
        Shown("that it falls", f => f.Stats.CurrentHP = -3);
        Shown("that it lies on the ground", f => f.ApplyCondition(CombatConditionType.Prone, 5, "Test"));
        Shown("that it wears plate", f => FairBoard.Wear(f, ItemID.ArmorPlate, EquipSlot.Armor));
        Shown("that it has moved", f => TestHelpers.SetGridPosition(f, 64, 60));
        Shown("that it vanishes", FairBoard.Vanish);
        Shown("that a blow misses it", f => FairBoard.Attack(f, 19, hit: false));
    }
}
}
