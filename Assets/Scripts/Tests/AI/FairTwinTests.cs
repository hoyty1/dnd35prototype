using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DND35.AI;
using DND35.AI.Knowledge;
using DND35.AI.Personality;
using DND35.AI.Profiles;
using DND35.AI.Valuation;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.AI
{
/// <summary>
/// Net 3 of batch 17 (docs/designs/fair_sight_batch17.md "Nets"; step 15b): two boards that differ only in something the observer cannot
/// know must give it the same answers, facts, numbers, considerations and maneuver scores alike. Each twin has its control: under open
/// information the same change must show, or the twin would prove nothing. Step 17 added the choices that take a list of creatures, step 17b whom a spell may be aimed at; step 18 where it is taken to be; step 19 whom to fight (<see cref="TestWhomToFight"/>);
/// step 20 which spell; step 20b maneuvers, breaths and gazes (<see cref="TestManeuversAndGazes"/>); step 21 where to aim
/// (<see cref="TestWhereToAim"/>, <see cref="TestAimsOnTheGrid"/>; the directed sphere is in DirectSpellEffectTests). Play mode only.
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
        TestImmunityOnceSeen();
        TestGlobeAroundAFoeOutOfSight();
        TestWhomToFight();
        TestWhatShowsWhomToFight();
        TestManeuversAndGazes();
        TestWhereToAim();
        TestAimsOnTheGrid();
        TestKindsShowTheirImmunities();
        TestEyesInTheDark();
        TestGazerThatVanished();
        TestImmunityForTheDay();
        TestQuestionEndsNoHold();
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

        // Whom to fight (step 19): every score of a target, and what a foe is taken for.
        foreach (Type profile in Profiles)
        {
            var role = AIProfile.CreateRuntime(profile);
            Add("Score of " + profile.Name, role.ScoreTarget(foe, watcher));
            Add("Grapple by " + profile.Name, role.ShouldInitiateGrapple(watcher, foe));
            UnityEngine.Object.DestroyImmediate(role);
        }
        foreach (string cls in new[] { "Wizard", "Cleric", "Rogue", "Sorcerer", "Druid", "Fighter" })
            Add(cls, n.HasClass(cls));
        foreach (SmiteSource smite in Enum.GetValues(typeof(SmiteSource)))
            Add("Smitten by " + smite, n.SmittenBy(smite));
        Add("Ward", AttackLegality.WardTargetScoreAdjustment(watcher, foe));
        Add("Prey of a swarm", n.HarmedBySwarm(watcher));
        // Which spell (step 20): each score and what goes into it.
        foreach (string id in new[] { SpellNames.HOLD_PERSON, SpellNames.CHARM_PERSON, SpellNames.FIREBALL, SpellNames.MAGIC_MISSILE, SpellNames.SCORCHING_RAY, SpellNames.DISPEL_MAGIC,
            SpellNames.SUGGESTION, SpellNames.BLUR, SpellNames.INVISIBILITY, SpellNames.INFLICT_LIGHT_WOUNDS })
        {
            SpellData spell = SpellDatabase.GetSpell(id);
            Add("Spell score of " + id, AISpellcastingStrategist.ScoreSpellComprehensive(spell, watcher, foe, known, null));
            Add("Target score for " + id, AISpellcastingStrategist.ScoreEnemyTarget(watcher, foe, spell, null));
            Add("In its area " + id, AreaAimSearch.WouldAffect(spell, foe, watcher));
            Add("Withstood " + id, n.Withstood(spell));
            Add("On it " + id, n.HasSpellEffect(id));
        }
        foreach (string cls in new[] { "Spellcaster", "Lich" })
        {
            SpellcasterAIProfile role = cls == "Lich" ? AIProfile.CreateRuntime<LichAIProfile>() : AIProfile.CreateRuntime<SpellcasterAIProfile>();
            role.SpellSelection.CounterEnemySpells = true;
            foreach (string id in new[] { SpellNames.DISPEL_MAGIC, SpellNames.HOLD_PERSON, SpellNames.FIREBALL })
                Add(cls + "'s score of " + id, role.ScoreSpell(SpellDatabase.GetSpell(id), watcher, foe, known, null));
            UnityEngine.Object.DestroyImmediate(role);
        }
        foreach (DamageType type in Enum.GetValues(typeof(DamageType)))
            Add("Listed resistance " + type, n.ListedResistance(type));
        List<SpellData> expected = n.SpellsToExpect();
        Add("Spells to expect", expected == null ? "none" : string.Join(",", expected.ConvertAll(s => s.SpellId + " " + FrameCheck.Text(n.WorthOfItsSpell(s, known)))));
        Add("Caster level", n.CasterLevel());
        Add("Kind", n.OfCreatureType("Undead") + " " + n.OfCreatureType("Animal"));
        Add("Energy attacks", string.Join(",", n.EnergyAttacks()));
        Add("Energy to guard against", AiCastChoiceHeuristics.ChooseProtectionEnergy(watcher, watcher, known));

        // Maneuvers, breaths and the reach of a foe (step 20b).
        Add("Grab", AIProfile.DefaultShouldSkipImprovedGrab(watcher, foe, known) + " " + n.GrappleModifier);
        Add("Item to take", AIProfile.DefaultChooseManeuverItem(watcher, foe, SpecialAttackType.Sunder) + " " + AIProfile.DefaultChooseManeuverItem(watcher, foe, SpecialAttackType.Disarm)
            + " " + n.EnhancementOf(watcher.GetEquippedMainWeapon()));
        foreach (BreathEffect effect in Breaths)
            Add("Breath of " + effect.Name, n.ImmuneToBreathEffect(effect, WillBreath, watcher, energyHarmedIt: true));
        var reach = new TurnOptionValue.FoeReach(watcher, foe);
        Add("Its reach", reach.CanAttack + " " + reach.CanChargeNextRound + " " + reach.ReachOf(watcher) + " " + reach.DamageOn(watcher, 15) + " "
            + reach.ThreatensSquare(new Vector2Int(62, 61)) + " " + reach.CouldThreatenNextTurn(new Vector2Int(68, 60)));

        Add("Riders", NaturalAttackChoice.CountRidersThatMatter(watcher, foe, PoisonousClaw));

        // The observer's own numbers, where a question takes in the foe as well.
        SubjectNumbers own = KnowledgeService.Numbers(watcher, watcher);
        Add("Its hit on the watcher", TurnOptionValue.AverageHitOn(watcher, foe, watcher));
        Add("The watcher's cover from it", own.MissChanceFrom(foe, false) + " " + own.MissChanceFrom(foe, true) + " " + own.MissChanceIfOutlinedFrom(foe, true) + " " + own.MissChanceWithoutMagicalDarknessFrom(foe, true));
        Add("The watcher's blow at it", own.MeleeModifierAgainst(foe));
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

    private static readonly Type[] Profiles =
    {
        typeof(AIProfile), typeof(DragonAIProfile), typeof(SpellcasterAIProfile), typeof(LichAIProfile), typeof(VampireAIProfile), typeof(UndeadBruteAIProfile),
        typeof(UndeadIncorporealAIProfile), typeof(UndeadTacticalAIProfile), typeof(UndeadMindlessAIProfile), typeof(AnimalAIProfile), typeof(DND35.AI.Custom.CustomAIExample)
    };

    private static readonly BreathWeaponDefinition WillBreath = new BreathWeaponDefinition { SaveType = SavingThrowType.Will };

    private static readonly BreathEffect[] Breaths =
    {
        BreathEffect.Petrification(), BreathEffect.ConditionFor(CombatConditionType.Asleep, "sleep", 1, 6, 0), BreathEffect.ConditionFor(CombatConditionType.Paralyzed, "paralysis", 1, 6, 0),
        BreathEffect.Slow("slowness", 1, 6, 0), BreathEffect.Weakening("weakness", AbilityType.STR, 2), BreathEffect.Repulsion("repulsion", 1, 6, 0), BreathEffect.Torment("torment", false)
    };

    private static readonly NaturalAttackDefinition PoisonousClaw = new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, Count = 1, PoisonOnHitId = "any", HasDiseaseOnHit = true };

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
        Twin("its class", f =>
        {
            f.Stats.ClassLevels.Clear();
            f.Stats.ClassLevels.Add(new ClassLevelEntry("Wizard", 5));
            f.Stats.InvalidateClassLevelCache();
        });
        Twin("its alignment", f => f.Stats.CharacterAlignment = Alignment.LawfulEvil, (watcher, foe) => foe.Stats.CharacterAlignment = Alignment.TrueNeutral);
        Twin("a Sanctuary nobody has tried", Sanctify);
        Twin("what a drain has taken from it", f => f.ApplyAbilityDrain(AbilityType.STR, 2, "Test"));
        Twin("that it is immune to poison", f => f.Stats.Immunities.immuneToPoison = true);
        Twin("that a charm holds it", f => f.ApplyCondition(CombatConditionType.Charmed, 5, "Test"));
        Twin("that it understands no language", f => f.Stats.INT = 2);
        Twin("that a foe that withstood a suggestion has gone deaf since", f => f.ApplyCondition(CombatConditionType.Deafened, 5, "Test"),
            (watcher, foe) => watcher.Memory.Open(foe).NoteOwnSpellFailed(SpellNames.SUGGESTION));
        Twin("that it stands in a Silence since", f => Silence(f, f),
            (watcher, foe) => watcher.Memory.Open(foe).NoteOwnSpellFailed(SpellNames.SUGGESTION));
        // Which spell (step 20).
        Twin("a bonus on its Will saves", f => f.Stats.AddFeat("Iron Will"));
        Twin("that fire does not harm it", f => f.Stats.DamageImmunities.Add(DamageType.Fire));
        Twin("that no spell touches its mind", f => f.Stats.Immunities.immuneToMindAffecting = true);
        Twin("its class, level and spells", f =>
        {
            f.Stats.ClassLevels.Clear();
            f.Stats.ClassLevels.Add(new ClassLevelEntry("Wizard", 9));
            f.Stats.InvalidateClassLevelCache();
            f.Stats.INT = 18;
        }, (watcher, foe) => watcher.Memory.Open(foe).NoteSpell(new SpellSeen(SpellNames.FIREBALL, 3, CastSourceKind.PreparedSlot, false, false, 1, new[] { watcher.EncounterEntityId })));
        Twin("that its claws burn", f => f.Stats.SetNaturalAttacks(new[] { new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, Count = 2, PhysicalDamageTypes = DamageBypassTag.Slashing,
            BonusElementalDamageCount = 1, BonusElementalDamageDice = 6, BonusElementalDamageType = DamageType.Cold } }), (watcher, foe) => foe.Stats.SetNaturalAttacks(new[] { Claw(4) }));
        Twin("a ring of evasion", f => f.Stats.RingGrantsEvasion = true); // step 20b
        Twin("a freedom of movement nobody saw cast", f => f.Stats.FreedomOfMovementActive = true);
        void Hidden(CharacterController watcher, CharacterController foe) => FairBoard.Vanish(watcher);
        void SeesTheUnseen(CharacterController f) => f.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.SEE_INVISIBILITY).Clone(), f.Stats.CharacterName, 10);
        Twin("that a foe sees its invisible attacker", SeesTheUnseen, Hidden);
        Twin("that a foe under True Seeing sees through a blur", f => f.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.TRUE_SEEING).Clone(), f.Stats.CharacterName, 10),
            (watcher, foe) => watcher.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.BLUR).Clone(), watcher.Stats.CharacterName, 10));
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
            // Whom to fight (step 19): a foe in view, by its armor and its class.
            float Priority(IKnowledgeProvider provider)
            {
                KnowledgeService.Provider = provider;
                float score = ai != null ? ai.GetTargetPriority(watcher, foe) : 0f;
                KnowledgeService.Provider = board.Provider;
                return score;
            }
            CharacterController seenFoe = board.Add("Seen Foe", CharacterTeam.Enemy, 12, 10), unseenFoe = foe;
            foe = seenFoe;
            float fairSoft = Priority(board.Provider), openSoft = Priority(open);
            foe.Stats.NaturalArmorBonus += 15;
            foe.Stats.ClassLevels.Clear();
            foe.Stats.ClassLevels.Add(new ClassLevelEntry("Cleric", 9));
            foe.Stats.InvalidateClassLevelCache();
            Assert(fairSoft != 0f && Priority(board.Provider) == fairSoft, "Not told: how hard a foe is to hit and what it is, by its priority as a target", fairSoft + " -> " + Priority(board.Provider));
            Assert(Priority(open) != openSoft, "And open information tells: its priority as a target");
            foe = unseenFoe;
            board.Creatures.Remove(seenFoe);
            TestHelpers.DestroyCharacters(seenFoe);

            // The same for a foe that it tracks and does not see: whether it went between the watcher and its partner.
            CharacterController partner = board.Add("Partner", CharacterTeam.Player, 12, 10);
            FairBoard.Wear(partner, ItemID.WeaponLongsword, EquipSlot.RightHand);
            FairBoard.Wear(watcher, ItemID.WeaponLongsword, EquipSlot.RightHand);
            float PriorityAt(IKnowledgeProvider provider, int x, int y)
            {
                TestHelpers.SetGridPosition(foe, x, y);
                return Priority(provider);
            }
            Assert(!KnownPlace.IsSeen(watcher, foe) && KnownPlace.Of(watcher, foe).HasSquare, "Fixture: a foe out of sight whose square the watcher remembers");
            float fairAside = PriorityAt(board.Provider, 10, 11), fairBetween = PriorityAt(board.Provider, 11, 10);
            Assert(fairAside == fairBetween, "Not told: that an unseen foe stands between it and its partner, by its priority as a target", fairAside + " -> " + fairBetween);
            float openAside = PriorityAt(open, 10, 11), openBetween = PriorityAt(open, 11, 10);
            Assert(openBetween == openAside + 2.5f, "And open information tells: that a foe is flanked", openAside + " -> " + openBetween);
            board.Creatures.Remove(partner);
            TestHelpers.DestroyCharacters(partner);

            // Turning (step 19): by where the undead is believed to be, not by where it went.
            CharacterController priest = board.Add("Priest", CharacterTeam.Player, 10, 11, cls: "Cleric"), wight = board.Add("Wight", CharacterTeam.Enemy, 14, 11);
            GameManager live = GameManager.Instance != null ? GameManager.Instance : gm; // the turning asks the game's own list
            live.PCs.Add(priest);
            live.NPCs.Add(wight);
            wight.Stats.CreatureType = "Undead";
            priest.Actions.Reset();
            bool Turns(IKnowledgeProvider provider)
            {
                KnowledgeService.Provider = provider;
                bool turns = AIProfile.DefaultShouldTurnUndead(priest);
                KnowledgeService.Provider = board.Provider;
                return turns;
            }
            Assert(live.CanUseTurnUndead(priest, out string cannot) && Turns(board.Provider) && Turns(open), "A cleric turns an undead in view", cannot);
            FairBoard.Saw(priest, wight);
            FairBoard.Vanish(wight);
            Assert(Turns(board.Provider), "And one that vanished nearby: turning needs no line of sight (PHB p.159)");
            TestHelpers.SetGridPosition(wight, 40, 11);
            Assert(Turns(board.Provider), "Not told: that it has gone out of the reach of the turning");
            Assert(!Turns(open), "And open information tells: that it is out of reach");
            TestHelpers.SetGridPosition(wight, 14, 11);
            Assert(Turns(open), "Control: under open information it turns one within reach, seen or not");
            wight.ForceEndInvisibility("test");
            wight.ApplyCondition(CombatConditionType.Turned, 5, "Test");
            Assert(!Turns(board.Provider) && !Turns(open), "It does not turn one that flees from a turning already");
            FairBoard.Saw(priest, wight);
            FairBoard.Vanish(wight);
            Assert(!Turns(board.Provider) && !Turns(open), "Nor one that vanished while it fled");
            wight.RemoveCondition(CombatConditionType.Turned);
            Assert(!Turns(board.Provider), "Not told: that a turning has ended out of sight");
            Assert(Turns(open), "And open information tells: that a turning has ended");
            FairBoard.Saw(priest, wight);
            Assert(Turns(board.Provider), "Told once it sees it again: that it no longer flees");
            wight.ApplyCondition(CombatConditionType.Turned, 5, "Test");
            Assert(Turns(board.Provider), "Not told: that somebody turned it out of sight");
            Assert(!Turns(open), "And open information tells: that somebody turned it");
            live.PCs.Remove(priest);
            live.NPCs.Remove(wight);
            board.Creatures.Remove(priest);
            board.Creatures.Remove(wight);
            TestHelpers.DestroyCharacters(priest, wight);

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
        Fails("that a swarm is immune to a scorching ray", SpellNames.SCORCHING_RAY, f => f.Stats.IsSwarm = true);
        Fails("that a foe cannot understand a command", SpellNames.COMMAND, f => f.Stats.INT = 2, LanguageDependentRules.ReasonNoLanguage);
    }

    /// <summary>
    /// What a spell that failed teaches of the next one (step 20): the score falls once, by the immunity itself or by what was
    /// withstood, and with it the reason to cast.
    /// </summary>
    private static void TestImmunityOnceSeen()
    {
        void Learns(string what, string spellId, Action<CharacterController> hidden, Action<CharacterController, CharacterController> tried, bool affects)
        {
            using var board = new FairBoard();
            CharacterController watcher = board.Add("Watcher", CharacterTeam.Player, 60, cls: "Wizard", intelligence: 16), foe = board.Foe(62);
            SpellData spell = SpellDatabase.GetSpell(spellId);
            float Score() => AISpellcastingStrategist.ScoreSpellComprehensive(spell, watcher, foe, KnowledgeService.KnownTo(watcher), null)
                + AISpellcastingStrategist.ScoreEnemyTarget(watcher, foe, spell, null);
            float plain = Score();
            hidden(foe);
            float before = Score();
            Assert(before == plain && AreaAimSearch.WouldAffect(spell, foe, watcher), "Not told before it tries: " + what, plain + " -> " + before);
            tried(watcher, foe);
            Assert(Score() < before && AreaAimSearch.WouldAffect(spell, foe, watcher) == affects, "Told once it was tried: " + what, before + " -> " + Score());
        }
        Learns("that fire does not harm a foe", SpellNames.FIREBALL, f => f.Stats.DamageImmunities.Add(DamageType.Fire),
            (w, f) => FairBoard.Hit(f, 20, DamageType.Fire, AttackSource.Spell, DamageBypassTag.None), affects: false);
        Learns("that no spell touches its mind", SpellNames.CHARM_PERSON, f => f.Stats.Immunities.immuneToMindAffecting = true,
            (w, f) => w.Memory.Open(f).NoteMindImmunity(), affects: false);
        Learns("that a foe withstands a hold", SpellNames.HOLD_PERSON, f => f.Stats.AddFeat("Iron Will"),
            (w, f) => w.Memory.Open(f).NoteOwnSpellFailed(SpellNames.HOLD_PERSON), affects: true);

        // A resistance: the blow that shows it wounds the foe as well, so the term alone is compared.
        using var field = new FairBoard();
        CharacterController caster = field.Add("Watcher", CharacterTeam.Player, 60, cls: "Wizard", intelligence: 16), resistant = field.Foe(62);
        resistant.Stats.DamageResistances.Add(new DamageResistanceEntry { Type = DamageType.Fire, Amount = 10 });
        SpellData fireball = SpellDatabase.GetSpell(SpellNames.FIREBALL);
        float unknown = AISpellcastingStrategist.GetResistancePenalty(caster, resistant, fireball);
        FairBoard.Hit(resistant, 20, DamageType.Fire, AttackSource.Spell, DamageBypassTag.None);
        Assert(unknown == 0f && AISpellcastingStrategist.GetResistancePenalty(caster, resistant, fireball) < 0f, "Told once it was tried: that a foe resists fire", unknown.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// A ray goes to the square a caster remembers (step 20): whether a globe stops it there is asked of that square, not of the one the
    /// foe has gone to since. A ray refused, or allowed again, would tell where it went.
    /// </summary>
    private static void TestGlobeAroundAFoeOutOfSight()
    {
        void Moves(string what, int believedY, int trueY)
        {
            using var board = new FairBoard();
            CharacterController caster = board.Add("Watcher", CharacterTeam.Player, 60, cls: "Wizard", level: 9, intelligence: 18), foe = board.Foe(62);
            TestHelpers.SetGridPosition(foe, 62, believedY);
            var globe = new GameObject("FairTwinTests_Globe").AddComponent<LesserGlobeOfInvulnerabilityAreaEffect>();
            try
            {
                for (int x = 61; x <= 63; x++)
                    for (int y = 64; y <= 66; y++)
                        globe.AffectedCells.Add(new Vector2Int(x, y));
                AreaEffectManager.Instance.RegisterAreaEffect(globe);
                SpellData ray = SpellDatabase.GetSpell(SpellNames.SCORCHING_RAY);
                SpellData heightened = SpellDatabase.GetSpell(SpellNames.HOLD_PERSON).Clone();
                var heighten = new MetamagicData { HeightenToLevel = 4 };
                heighten.Toggle(MetamagicFeatId.HeightenSpell);
                heightened = AiMetamagicPlanner.CandidateFor(heightened, heighten);
                var open = new OmniscientKnowledgeProvider(() => new List<CharacterController>(board.Creatures));
                string Choice(IKnowledgeProvider provider)
                {
                    KnowledgeService.Provider = provider;
                    string chosen = (AISpellcastingStrategist.SelectBestSpellTarget(caster, ray, null, KnowledgeService.KnownTo(caster), null) == foe) + " "
                        + AISpellcastingStrategist.IsWorthwhileSpellTarget(caster, ray, foe, null) + " " + AreaAimSearch.WouldAffect(ray, foe, caster) + " "
                        + FrameCheck.Text(AiMetamagicPlanner.Value(caster, heightened, foe, board.Creatures, null));
                    KnowledgeService.Provider = board.Provider;
                    return chosen;
                }

                string seen = Choice(board.Provider);
                Assert(seen == Choice(open) && seen.StartsWith(believedY < 64 ? "True True True" : "False False False", StringComparison.Ordinal),
                    "A foe in view is a target for a ray unless a globe holds it: " + what, seen);
                FairBoard.Saw(caster, foe);
                FairBoard.Vanish(foe);
                string fairOne = Choice(board.Provider), openOne = Choice(open);
                TestHelpers.SetGridPosition(foe, 62, trueY);
                string fairTwo = Choice(board.Provider), openTwo = Choice(open);
                Assert(fairOne == seen && fairTwo == fairOne, "Not told: " + what, seen + " -> " + fairOne + " -> " + fairTwo);
                Assert(openOne != openTwo, "And open information tells: " + what, openOne + " -> " + openTwo);
            }
            finally
            {
                AreaEffectManager.Instance.UnregisterAreaEffect(globe);
                UnityEngine.Object.DestroyImmediate(globe.gameObject);
            }
        }
        Moves("that a foe out of sight has gone into a globe", 60, 65);
        Moves("that a foe out of sight has come out of a globe", 65, 60);
    }

    private static void Sanctify(CharacterController c)
    {
        SpellData spell = SpellDatabase.GetSpell(SpellNames.SANCTUARY).Clone();
        c.Stats.SanctuaryActive = true;
        c.Stats.SanctuaryDC = 15;
        c.Stats.ActiveSanctuaryEffect = c.StatusEffectManager.AddEffect(spell, c.Stats.CharacterName, 5);
    }

    /// <summary>
    /// A choice of step 19 between two boards that differ in one hidden thing: the same under fair information, another under open
    /// information. <paramref name="hidden"/> is done again and again, up to 40 times, until the open choice changes.
    /// </summary>
    private static void Choice(string what, Action<CharacterController, CharacterController> before, Action<CharacterController> hidden,
        Func<CharacterController, CharacterController, object> choose, string cls = "Fighter", int foeAt = 61)
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Add("Watcher", CharacterTeam.Player, 60, cls: cls), foe = board.Foe(foeAt);
        FairBoard.Wear(foe, ItemID.WeaponLongsword, EquipSlot.RightHand);
        before?.Invoke(watcher, foe);
        watcher.Actions?.Reset();
        var open = new OmniscientKnowledgeProvider(() => new List<CharacterController>(board.Creatures));
        string Under(IKnowledgeProvider provider)
        {
            KnowledgeService.Provider = provider;
            string chosen = FrameCheck.Text(choose(watcher, foe));
            KnowledgeService.Provider = board.Provider;
            return chosen;
        }
        string fairOne = Under(board.Provider), openOne = Under(open), openTwo = openOne;
        int times = 0;
        for (; times < 40 && openTwo == openOne; times++)
        {
            hidden(foe);
            openTwo = Under(open);
        }
        string fairTwo = Under(board.Provider);
        Assert(fairOne == fairTwo, "Its choice does not go by " + what, fairOne + " -> " + fairTwo);
        Assert(openOne != openTwo, "And under open information it does: " + what, openOne + " after " + times);
    }

    /// <summary>The choices of step 19 that need a creature of their own kind.</summary>
    private static void TestWhomToFight()
    {
        void Harder(CharacterController f) => f.Stats.NaturalArmorBonus++;
        Choice("a foe's armor class: Rapid Shot", (w, f) =>
        {
            FairBoard.Wear(w, ItemID.WeaponLongbow, EquipSlot.RightHand);
            w.Stats.AddFeat("Point Blank Shot");
            w.Stats.AddFeat("Rapid Shot");
        }, Harder, (w, f) => AIProfile.DefaultShouldUseRapidShot(w, f, w.GetEquippedMainWeapon()), foeAt: 64);
        Choice("a foe's armor class: a flurry of blows", null, Harder, (w, f) => AIProfile.DefaultShouldUseFlurryOfBlows(w, f), cls: "Monk");
        Choice("a foe's armor class: two weapons", (w, f) =>
        {
            FairBoard.Wear(w, ItemID.WeaponLongsword, EquipSlot.RightHand);
            FairBoard.Wear(w, ItemID.WeaponShortsword, EquipSlot.LeftHand);
            w.Stats.AddFeat("Two-Weapon Fighting");
        }, Harder, (w, f) => AIProfile.DefaultShouldUseTwoWeaponFighting(w, f));
        Choice("how well a foe reads a feint", (w, f) =>
        {
            w.Stats.CHA = 30;
            w.Stats.BaseAttackBonusOverride = 3;
            w.Stats.AddFeat("Improved Feint");
        }, f => f.Stats.BaseAttackBonusOverride = 14, (w, f) => AIProfile.DefaultShouldFeint(w, f), cls: "Rogue");
        Choice("a foe's alignment: a paladin's smite", (w, f) => f.Stats.CharacterAlignment = Alignment.TrueNeutral, f => f.Stats.CharacterAlignment = Alignment.LawfulEvil,
            (w, f) => SmiteRules.AiBelievesSmiteFoe(w, f), cls: "Paladin");

        // What becomes of a foe out of sight.
        void OutOfSight(CharacterController w, CharacterController f)
        {
            FairBoard.Saw(w, f);
            FairBoard.Vanish(f);
        }
        void Falls(CharacterController f) => f.Stats.CurrentHP = -3;
        Choice("the kind of a foe that it only heard: a feint", (w, f) =>
        {
            w.Stats.CHA = 30;
            w.Stats.BaseAttackBonusOverride = 3;
            w.Stats.AddFeat("Improved Feint");
            f.Stats.BaseAttackBonusOverride = 8;
            FairBoard.Vanish(f);
            LastKnownPositionTracker.Ensure(w).Pinpoint(f);
        }, f => f.Stats.CreatureType = "Magical Beast", (w, f) => AIProfile.DefaultShouldFeint(w, f) + " " + TargetNumbers.Humanoid(w, f), cls: "Rogue");
        Choice("the fall of a foe out of sight: a bard's song", (w, f) =>
        {
            w.Stats.Skills["Perform"] = new Skill("Perform", AbilityType.CHA, isClassSkill: true) { Ranks = 8 };
            w.Stats.EnsureBardicMusicInitialized();
            OutOfSight(w, f);
        }, Falls, (w, f) => AIProfile.DefaultBardicMusicChoice(w, KnowledgeService.KnownTo(w)) != null, cls: "Bard");
        Choice("the fall of a foe out of sight: a Cleave", OutOfSight, Falls,
            (w, f) => GameManager.Instance.ChooseCleaveTargetForAI(w, new List<CharacterController> { f }) != null);
        Choice("that a foe out of sight has fallen prone: an animal's charge", (w, f) =>
        {
            w.Stats.HasTripAttack = true;
            OutOfSight(w, f);
        }, f => f.ApplyCondition(CombatConditionType.Prone, 5, "Test"), (w, f) =>
        {
            var animal = AIProfile.CreateRuntime(typeof(AnimalAIProfile));
            bool charges = animal.ShouldPreferCharge(w, f, 4, preferAggression: true);
            UnityEngine.Object.DestroyImmediate(animal);
            return charges;
        });
        Choice("the immunity a foe was born with: a stunning blow", null, f => f.Stats.Immunities.immuneToCriticalHits = true, (w, f) => TargetNumbers.ImmuneToStunningFist(w, f), cls: "Monk");
    }

    /// <summary>The choices of step 20b that need a creature of their own kind.</summary>
    private static void TestManeuversAndGazes()
    {
        void Stronger(CharacterController f) => f.Stats.STR += 2;
        Choice("a foe's grapple modifier: a hopeless grab", null, Stronger, (w, f) => AIProfile.DefaultShouldSkipImprovedGrab(w, f, null));
        using (var board = new FairBoard())
        {
            // Hold with the jaws only while another foe is in reach, which Choice's board does not have.
            CharacterController watcher = board.Watcher(), foe = board.Foe(61), other = board.Add("Other", CharacterTeam.Enemy, 60, 61);
            watcher.Stats.STR = 60;
            FairBoard.Wear(watcher, ItemID.WeaponLongsword, EquipSlot.RightHand);
            bool Holds(IKnowledgeProvider provider)
            {
                KnowledgeService.Provider = provider;
                bool holds = AIProfile.DefaultShouldHoldWithImprovedGrab(watcher, foe, board.Creatures);
                KnowledgeService.Provider = board.Provider;
                return holds;
            }
            var open = new OmniscientKnowledgeProvider(() => new List<CharacterController>(board.Creatures));
            bool fairOne = Holds(board.Provider), openOne = Holds(open);
            foe.Stats.STR += 80;
            Assert(fairOne && Holds(board.Provider), "Its choice does not go by a foe's grapple modifier: a hold with one part of the body", fairOne.ToString());
            Assert(openOne && !Holds(open), "And under open information it does: a hold with one part of the body", openOne.ToString());
        }
        Choice("the magic in a foe's weapon: which one to take", (w, f) => FairBoard.Wear(f, ItemID.WeaponShortsword, EquipSlot.LeftHand),
            f => f.GetComponent<InventoryComponent>().CharacterInventory.LeftHandSlot.EnhancementBonus++, (w, f) => AIProfile.DefaultChooseManeuverItem(w, f, SpecialAttackType.Disarm));

        void Gazes(CharacterController w, AuraEffectType effect)
            => w.ConfigureAuraAbility(new AuraAbilityDefinition { Name = "Gaze", IsGaze = true, IsWillSave = true, SaveDC = 15, RangeFeet = 30, Effect = effect, OwnKindImmune = false, DurationRounds = 1 });
        Choice("a foe's immunity to gazes", (w, f) => Gazes(w, AuraEffectType.Stunned), f => f.Stats.Immunities.immuneToGaze = true,
            (w, f) => GazeValue.PassiveValue(w, f) + " " + GazeValue.ActiveValue(w, f));
        Choice("a foe's death ward: a gaze that kills", (w, f) => Gazes(w, AuraEffectType.Death), f => f.Stats.DeathWardActive = true, (w, f) => GazeValue.PassiveValue(w, f));

        // What it was seen to get, and what its kind is, count.
        using (var board = new FairBoard())
        {
            CharacterController gazer = board.Watcher(), foe = board.Foe(61);
            Gazes(gazer, AuraEffectType.Death);
            float before = GazeValue.PassiveValue(gazer, foe);
            foe.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.DEATH_WARD).Clone(), foe.Stats.CharacterName, 10);
            float unseen = GazeValue.PassiveValue(gazer, foe);
            gazer.Memory.Open(foe).NoteSpell(new SpellSeen(SpellNames.DEATH_WARD, 4, CastSourceKind.PreparedSlot, false, false, 1, new[] { foe.EncounterEntityId }));
            Assert(before > 0f && unseen == before && GazeValue.PassiveValue(gazer, foe) == 0f, "Told once it was seen: that a death ward keeps a deadly gaze off", before + " -> " + unseen);
            CharacterController ghoul = board.Add("Ghoul", CharacterTeam.Enemy, 60, 61);
            float living = GazeValue.PassiveValue(gazer, ghoul);
            ghoul.Stats.CreatureType = "Undead";
            Assert(living > 0f && GazeValue.PassiveValue(gazer, ghoul) == 0f, "Told: that an undead does not die of a gaze", living.ToString(CultureInfo.InvariantCulture));
        }

        // A foe that it does not see is reckoned with where it is believed.
        using (var board = new FairBoard())
        {
            CharacterController watcher = board.Watcher(), foe = board.Foe(61);
            FairBoard.Wear(foe, ItemID.WeaponLongsword, EquipSlot.RightHand);
            TurnOptionValue.ReachKind Reach() => new TurnOptionValue.FoeReach(watcher, foe).ReachOf(watcher);
            TurnOptionValue.ReachKind seen = Reach();
            FairBoard.Saw(watcher, foe);
            FairBoard.Vanish(foe);
            TurnOptionValue.ReachKind remembered = Reach();
            LastKnownPositionTracker.Ensure(watcher).ClearAllPositions();
            Assert(seen == TurnOptionValue.ReachKind.Threatens && remembered == seen && Reach() == TurnOptionValue.ReachKind.None,
                "A foe is a threat from where it was last seen, and none without a square", seen + " -> " + remembered + " -> " + Reach());
        }
    }

    private static AreaPlacement BestAim(string spellId, CharacterController caster)
        => AreaAimSearch.FindBest(SpellDatabase.GetSpell(spellId), caster, KnowledgeService.KnownTo(caster), null);

    /// <summary>The aim of an area spell (step 21): by the squares the caster has the others in, and by what it knows of them.</summary>
    private static void TestWhereToAim()
    {
        void SeenThenGone(CharacterController w, CharacterController f)
        {
            FairBoard.Saw(w, f);
            FairBoard.Vanish(f);
        }
        void WalksOff(CharacterController f) => TestHelpers.SetGridPosition(f, f.GridPosition.x + 3, f.GridPosition.y + 2);
        Choice("where an unseen foe has gone: the aim of a burst", SeenThenGone, WalksOff, (w, f) => BestAim(SpellNames.FIREBALL, w), cls: "Wizard", foeAt: 70);
        Choice("where an unseen foe has gone: the aim of a cone", SeenThenGone, WalksOff, (w, f) => BestAim(SpellNames.BURNING_HANDS, w), cls: "Wizard", foeAt: 62);
        Choice("where an unseen foe has gone: the aim of a line", SeenThenGone, WalksOff, (w, f) => BestAim(SpellNames.LIGHTNING_BOLT, w), cls: "Wizard", foeAt: 64);
        Choice("a foe's Hit Dice: a Sleep", (w, f) => f.Stats.HitDice = 1, f => f.Stats.HitDice++, (w, f) => BestAim(SpellNames.SLEEP, w), cls: "Wizard", foeAt: 64);
        Choice("a foe's immunity to sleep: a Sleep", (w, f) => f.Stats.HitDice = 1, f => f.Stats.IsMindless = true, (w, f) => BestAim(SpellNames.SLEEP, w), cls: "Wizard", foeAt: 64);
        Choice("that no magic puts an elf to sleep: a Sleep", (w, f) => f.Stats.HitDice = 1, f => f.Stats.Race = RaceDatabase.GetRace("Elf"), (w, f) => BestAim(SpellNames.SLEEP, w), cls: "Wizard", foeAt: 64);
        Choice("a prayer nobody saw said against a foe: another", null,
            f => f.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.PRAYER).Clone(), f.Stats.CharacterName, 5), (w, f) => BestAim(SpellNames.PRAYER, w), cls: "Cleric");

        // What it does know counts: the whole space of a big foe it has seen, a foe without a square not at all, an ally only in view.
        using var board = new FairBoard();
        CharacterController caster = board.Add("Caster", CharacterTeam.Player, 60, cls: "Wizard"), giant = board.Add("Giant", CharacterTeam.Enemy, 70, 62), friend = board.Add("Friend", CharacterTeam.Player, 61, 60);
        giant.Stats.TryShiftCurrentSize(1);
        List<Vector2Int> filled = giant.GetOccupiedSquares();
        SeenThenGone(caster, giant);
        TestHelpers.SetGridPosition(giant, 90, 90);
        var spaces = new KnownSpaces(caster);
        Assert(filled.Count == 4 && !spaces.IsSeen(giant) && spaces.SquaresOf(giant).Count == 4 && filled.TrueForAll(spaces.SquaresOf(giant).Contains),
            "A big foe out of sight is believed on all the squares it was seen to fill", spaces.SquaresOf(giant).Count.ToString());
        AreaPlacement corner = BestAim(SpellNames.FIREBALL, caster);
        Assert(corner != null && corner.EnemiesHit == 1 && spaces.InArea(corner.Cells, corner.Volume, giant) && !AoESystem.IsCreatureInArea(corner.Cells, corner.Volume, giant),
            "A Fireball is aimed at where it was, and would not take it where it is", corner?.ToString());
        AreaPlacement both = BestAim(SpellNames.BLESS, caster);
        FairBoard.Vanish(friend);
        AreaPlacement alone = BestAim(SpellNames.BLESS, caster);
        Assert(both != null && both.AlliesBenefited == 2 && alone != null && alone.AlliesBenefited == 1, "An ally out of sight does not count for a Bless", both + " -> " + alone);
        LastKnownPositionTracker.Ensure(caster).ClearAllPositions();
        Assert(new KnownSpaces(caster).SquaresOf(giant).Count == 0 && BestAim(SpellNames.FIREBALL, caster) == null, "No aim at a foe it has no square for");
        KnowledgeService.Provider = new OmniscientKnowledgeProvider(() => new List<CharacterController>(board.Creatures));
        Assert(BestAim(SpellNames.FIREBALL, caster) is AreaPlacement open && AoESystem.IsCreatureInArea(open.Cells, open.Volume, giant), "And under open information the Fireball finds it");
        KnowledgeService.Provider = board.Provider;
    }

    /// <summary>The aims that need the grid (step 21): a breath's cone and a burst around its caster.</summary>
    private static void TestAimsOnTheGrid()
    {
        SquareGrid grid = SquareGrid.Instance;
        GameObject gridObject = null;
        if (grid == null)
        {
            gridObject = new GameObject("FairTwinTests_Grid");
            grid = gridObject.AddComponent<SquareGrid>();
            grid.Width = grid.Height = 20;
            grid.GenerateGrid();
        }
        try
        {
            using var board = new FairBoard();
            CharacterController breather = board.Add("Breather", CharacterTeam.Enemy, 10, 10), foe = board.Add("Foe", CharacterTeam.Player, 13, 10), other = board.Add("Other", CharacterTeam.Player, 13, 11);
            var open = new OmniscientKnowledgeProvider(() => new List<CharacterController>(board.Creatures));
            void Put(CharacterController c, int x, int y)
            {
                grid.ClearCreatureOccupancy(c);
                TestHelpers.SetGridPosition(c, x, y);
                grid.SetCreatureOccupancy(c, new Vector2Int(x, y), 1);
            }
            Put(breather, 10, 10);
            Put(foe, 13, 10);
            Put(other, 13, 11);
            T Under<T>(IKnowledgeProvider provider, Func<T> ask)
            {
                KnowledgeService.Provider = provider;
                T answer = ask();
                KnowledgeService.Provider = board.Provider;
                return answer;
            }
            string Cone(CharacterController at) => AoESystem.BestDirectedAimAt(breather, breather.GridPosition, AoEShape.Cone, 6, at, grid) is AreaAim aim ? aim.Origin + " " + aim.DirIndex : "none";
            string Centre() => AoESystem.BestCreatureCentredOrigin(breather, 2, grid).ToString();

            Assert(Under(board.Provider, () => Cone(foe)) == Under(open, () => Cone(foe)) && Cone(foe) != "none", "At foes in view the cone is the same under both", Cone(foe));
            FairBoard.Saw(breather, foe);
            FairBoard.Vanish(foe);
            string fairOne = Cone(foe), openOne = Under(open, () => Cone(foe));
            Put(foe, 7, 10);
            string fairTwo = Cone(foe), openTwo = Under(open, () => Cone(foe));
            Assert(fairOne == fairTwo && fairOne != "none", "Not told: where an unseen foe has gone, by the aim of a breath", fairOne + " -> " + fairTwo);
            Assert(openOne != openTwo, "And open information tells: the aim of a breath", openOne + " -> " + openTwo);

            // A third foe that nobody has noticed does not draw the cone.
            CharacterController lurker = board.Add("Lurker", CharacterTeam.Player, 13, 7);
            FairBoard.Vanish(lurker);
            Put(lurker, 13, 7);
            Assert(Cone(other) == Without(() => Cone(other)), "Not told: that an unnoticed foe stands there, by the aim of a breath");
            string Without(Func<string> ask)
            {
                Vector2Int at = lurker.GridPosition;
                Put(lurker, 1, 1);
                string answer = ask();
                Put(lurker, at.x, at.y);
                return answer;
            }

            // A burst of 10 ft. around its caster has four corners to start from: the unnoticed foe by one of them does not choose it.
            Put(other, 1, 19);
            Put(foe, 19, 1);
            var fairCentres = new HashSet<string>();
            var openCentres = new HashSet<string>();
            foreach (Vector2Int at in new[] { new Vector2Int(12, 11), new Vector2Int(8, 9), new Vector2Int(12, 9), new Vector2Int(8, 11) })
            {
                Put(lurker, at.x, at.y);
                fairCentres.Add(Centre());
                openCentres.Add(Under(open, Centre));
            }
            Assert(fairCentres.Count == 1, "Not told: where an unnoticed foe stands, by the corner a burst around its caster starts from", string.Join(" ", fairCentres));
            Assert(openCentres.Count > 1, "And open information tells: the corner of that burst", string.Join(" ", openCentres));
        }
        finally
        {
            if (gridObject != null)
                UnityEngine.Object.DestroyImmediate(gridObject);
        }
    }

    /// <summary>How well a stranger sees does not show (step 20b): where the light is poor, a gaze is worth the same against either twin.</summary>
    private static void TestEyesInTheDark()
    {
        void Gazes(CharacterController c) => c.ConfigureAuraAbility(new AuraAbilityDefinition { Name = "Gaze", IsGaze = true, IsWillSave = true, SaveDC = 15, RangeFeet = 30,
            Effect = AuraEffectType.Stunned, OwnKindImmune = false, DurationRounds = 1 });
        void SeesInTheDark(CharacterController c) => c.Stats.Senses = new CreatureSenses { DarkvisionFeet = 60 };
        LightLevel before = LightField.Ambient;
        try
        {
            foreach (LightLevel light in new[] { LightLevel.Shadowy, LightLevel.Dark })
            {
                LightField.Ambient = light;
                Choice("a foe's darkvision: its own gaze, light " + light, (w, f) => { SeesInTheDark(w); Gazes(w); }, SeesInTheDark,
                    (w, f) => GazeValue.PassiveValue(w, f) + " " + GazeValue.ActiveValue(w, f));
            }
            Choice("a gazer's darkvision: what its gaze may cost", (w, f) => { SeesInTheDark(w); Gazes(f); }, SeesInTheDark, (w, f) => GazeValue.SelfLossPerSave(w, f));
        }
        finally
        {
            LightField.Ambient = before;
        }
    }

    /// <summary>With its eyes shut a creature cannot tell that a gazer has turned invisible, and so has no gaze any more: its stance goes by the gazer it remembers.</summary>
    private static void TestGazerThatVanished()
    {
        AIService ai = GameManager.Instance != null ? GameManager.Instance.GetComponent<AIService>() : null;
        Choice("a gazer that has turned invisible: whether to open its eyes", (w, f) =>
        {
            f.ConfigureAuraAbility(new AuraAbilityDefinition { Name = "Gaze", IsGaze = true, IsWillSave = true, SaveDC = 15, RangeFeet = 30, Effect = AuraEffectType.Stunned, OwnKindImmune = false, DurationRounds = 1 });
            FairBoard.Saw(w, f);
            GazeRules.SetStance(w, GazeStance.Shut, GameManager.Instance);
        }, FairBoard.Vanish, (w, f) =>
        {
            AiDecisionTrace.BeginTurn(w, "Watcher", 1, "", "");
            ai?.TryChooseGazeStanceForAI(w);
            string rows = "";
            foreach (AiDecisionTrace.TurnRecord turn in AiDecisionTrace.OpenRecords)
                foreach (AiDecisionTrace.Decision row in turn.Decisions)
                    if (row.Site == "GazeStance")
                        rows += row.Chosen + " " + row.Reason;
            AiDecisionTrace.CancelTurn(w);
            return rows;
        });
    }

    /// <summary>That a gaze left a creature immune for the day is known to whoever saw it then, and to nobody else (R22; step 20b).</summary>
    private static void TestImmunityForTheDay()
    {
        using var board = new FairBoard();
        CharacterController gazer = board.Watcher(), friend = board.Add("Friend", CharacterTeam.Player, 60, 61), foe = board.Foe(61);
        // Fear shows in whoever it takes hold of; the save against an attack penalty does not.
        var fear = new AuraAbilityDefinition { Name = "Dread", IsGaze = true, IsWillSave = true, SaveDC = 15, RangeFeet = 30, Effect = AuraEffectType.Frightened, GrantsImmunityOnSave = true, OwnKindImmune = false };
        var quiet = new AuraAbilityDefinition { Name = "Unease", IsGaze = true, IsWillSave = true, SaveDC = 15, RangeFeet = 30, Effect = AuraEffectType.AttackPenalty, GrantsImmunityOnSave = true, OwnKindImmune = false };
        bool Told(CharacterController observer, AuraAbilityDefinition aura) => ((EstimatedNumbers)KnowledgeService.Numbers(observer, foe)).SeemsImmuneTo(gazer, aura);
        try
        {
            friend.ApplyCondition(CombatConditionType.Blinded, 5, "Test");
            AIService.GrantAuraSaveImmunity(foe, gazer, fear.FullName);
            AIService.GrantAuraSaveImmunity(foe, gazer, quiet.FullName);
            friend.RemoveCondition(CombatConditionType.Blinded);
            Assert(Told(gazer, fear), "Told to whoever saw it: that a foe is immune to a gaze for the day");
            Assert(!Told(friend, fear), "Not told to an ally that was blind then");
            Assert(!Told(gazer, quiet), "Not told: a save against an effect without a sign");
        }
        finally
        {
            AIService.ForgetAuraSaveImmunities(foe);
        }
    }

    /// <summary>A question about a grapple modifier changes nothing on the board (DC3): a hold whose victim is gone is left for a rule to end.</summary>
    private static void TestQuestionEndsNoHold()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), holder = board.Foe(61), held = board.Add("Held", CharacterTeam.Player, 62);
        holder.Stats.SetNaturalAttacks(new[] { new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, Count = 1, IsPrimary = true } });
        holder.Stats.HasImprovedGrab = true;
        holder.Stats.ImprovedGrabTriggerAttackName = "Bite";
        holder.Stats.CurrentSizeCategory = SizeCategory.Large;
        Func<int, string, int, int> filter = ScenarioHooks.RollFilter;
        int rolls = 0;
        ScenarioHooks.RollFilter = (sides, context, natural) => context == "Grapple check" ? (rolls++ % 2 == 0 ? 20 : 1) : natural;
        SpecialAttackResult grab;
        try
        {
            grab = holder.ResolveImprovedGrabFreeAttempt(held, holder.GetNaturalAttackByWeaponName("Bite"), holdWithBodyPart: true);
        }
        finally
        {
            ScenarioHooks.RollFilter = filter;
        }
        int free = holder.Stats.BaseAttackBonus + holder.Stats.STRMod + holder.GetGrappleSizeModifier();
        Assert(grab != null && grab.Success && holder.GetGrappleModifier() == free - 20, "A hold by the jaws alone is at -20", holder.GetGrappleModifier() + " of " + free);
        CharacterStats kept = held.Stats;
        held.Stats = null; // gone without the death that would release it
        int fair = KnowledgeService.Numbers(watcher, holder).GrappleModifier;
        KnowledgeService.Provider = new OmniscientKnowledgeProvider(() => new List<CharacterController>(board.Creatures));
        int open = KnowledgeService.Numbers(watcher, holder).GrappleModifier;
        KnowledgeService.Provider = board.Provider;
        bool stands = holder.PeekGrappleOpponent() == held;
        bool ruleEndsIt = !holder.IsHoldingWithImprovedGrab() && holder.PeekGrappleOpponent() == null;
        held.Stats = kept;
        Assert(open == free && stands, "Asking for a grapple modifier ends no hold", fair + " " + open + " of " + free);
        Assert(ruleEndsIt, "A rule that asks for the hold does end it");
    }

    /// <summary>
    /// What a kind alone tells of an immunity (BreathEffectRules.KindIsImmune, AuraEffectRules.KindIsImmune; step 20b) is what the rule says
    /// of a plain creature of that kind, and the estimate of a foe in view says the same.
    /// </summary>
    private static void TestKindsShowTheirImmunities()
    {
        using var board = new FairBoard();
        CharacterController watcher = board.Watcher(), foe = board.Foe(61);
        int constitution = foe.Stats.CON;
        foreach (string kind in new[] { "Humanoid", "Undead", "Construct", "Dragon", "Ooze", "Plant", "Elemental", "Vermin", "Outsider", "Magical Beast" })
        {
            foe.Stats.CreatureType = kind;
            foe.Stats.CON = kind == "Undead" || kind == "Construct" ? CharacterStats.NO_SCORE : constitution;
            SubjectNumbers told = KnowledgeService.Numbers(watcher, foe);
            var wrong = new List<string>();
            foreach (SavingThrowType save in new[] { SavingThrowType.Fortitude, SavingThrowType.Will })
            {
                var mode = new BreathWeaponDefinition { SaveType = save };
                foreach (BreathEffect effect in Breaths)
                {
                    bool rule = BreathEffectRules.Immunity(effect, mode, watcher, foe, true) != null;
                    bool mind = effect.Kind == BreathEffectKind.Repel; // the immunity of the mind is asked apart
                    if ((!mind && BreathEffectRules.KindIsImmune(effect, mode, kind) != rule) || told.ImmuneToBreathEffect(effect, mode, watcher, true) != rule)
                        wrong.Add(save + " " + effect.Name);
                }
                foreach (AuraEffectType effect in Enum.GetValues(typeof(AuraEffectType)))
                    foreach (bool living in new[] { false, true })
                    {
                        var aura = new AuraAbilityDefinition { Name = "Sign", Effect = effect, IsWillSave = save == SavingThrowType.Will, LivingOnly = living, OwnKindImmune = false };
                        bool rule = AuraEffectRules.Immunity(foe, watcher, aura) != null;
                        if (AuraEffectRules.KindIsImmune(aura, kind) != rule || ((EstimatedNumbers)told).SeemsImmuneTo(watcher, aura) != rule)
                            wrong.Add(save + " " + effect + (living ? " of the living" : ""));
                    }
            }
            Assert(wrong.Count == 0, "What a kind is immune to is what the rule says: " + kind, string.Join(", ", wrong));
        }
        foe.Stats.CON = constitution;
    }

    /// <summary>What a creature has seen of a foe tells it whom to fight (step 19).</summary>
    private static void TestWhatShowsWhomToFight()
    {
        void Told(string what, Action<CharacterController, CharacterController> before, Action<CharacterController, CharacterController> seen,
            Func<CharacterController, CharacterController, bool> knows, string cls = "Fighter")
        {
            using var board = new FairBoard();
            CharacterController watcher = board.Add("Watcher", CharacterTeam.Player, 60, cls: cls), foe = board.Foe(61);
            before?.Invoke(watcher, foe);
            bool first = knows(watcher, foe);
            seen(watcher, foe);
            Assert(!first && knows(watcher, foe), "Told once it was seen: " + what, first + " -> " + knows(watcher, foe));
        }
        void Casts(CharacterController watcher, CharacterController foe, string spellId, CastSourceKind source = CastSourceKind.PreparedSlot, bool healed = false)
            => watcher.Memory.Open(foe).NoteSpell(new SpellSeen(spellId, 1, source, healed, false, 1, new[] { foe.EncounterEntityId }));
        Told("that a caster of magic missiles is a wizard", null, (w, f) => Casts(w, f, SpellNames.MAGIC_MISSILE),
            (w, f) => TargetNumbers.KnownAs(w, f, "Wizard") && TargetNumbers.Spellcaster(w, f) && !TargetNumbers.KnownAs(w, f, "Cleric"));
        Told("that a healer is a cleric", null, (w, f) => Casts(w, f, SpellNames.CURE_LIGHT_WOUNDS, healed: true),
            (w, f) => TargetNumbers.KnownAs(w, f, "Cleric") && !TargetNumbers.KnownAs(w, f, "Wizard"));
        Told("that it casts, not by a scroll or a wand", (w, f) => { Casts(w, f, SpellNames.MAGIC_MISSILE, CastSourceKind.Scroll); Casts(w, f, SpellNames.MAGIC_MISSILE, CastSourceKind.Wand); },
            (w, f) => Casts(w, f, SpellNames.MAGIC_MISSILE), (w, f) => TargetNumbers.Spellcaster(w, f));
        Told("that an undead is a foe to smite", null, (w, f) => f.Stats.CreatureType = "Undead", (w, f) => SmiteRules.AiBelievesSmiteFoe(w, f), "Paladin");
        Told("that the caster of an evil spell is", null, (w, f) => Casts(w, f, SpellNames.PROTECTION_FROM_GOOD), (w, f) => SmiteRules.AiBelievesSmiteFoe(w, f), "Paladin");
        Told("that a Sanctuary has turned an attack away", (w, f) => Sanctify(f), (w, f) => OutcomeRecorder.OnSanctuaryHeld(f),
            (w, f) => AttackLegality.WardTargetScoreAdjustment(w, f) < 0f);
        Told("that a Sanctuary seen to hold is not the next one", (w, f) =>
        {
            Sanctify(f);
            OutcomeRecorder.OnSanctuaryHeld(f);
            Sanctify(f);
        }, (w, f) => OutcomeRecorder.OnSanctuaryHeld(f), (w, f) => AttackLegality.WardTargetScoreAdjustment(w, f) < 0f);
        Told("that a creature without a body is no prey", null, (w, f) => f.ConfigureIncorporeal(true), (w, f) => !TargetNumbers.HarmedBySwarm(w, w, f));

        // A swarm lay on it for nothing: it is no prey while the reason lasts. That it has ended is not hidden.
        using var field = new FairBoard();
        CharacterController swarm = field.Watcher(), prey = field.Foe(60);
        OutcomeRecorder.OnSwarmAttack(swarm, prey, failed: true);
        Assert(swarm.Memory.About(prey).SwarmAttackFailed && TargetNumbers.HarmedBySwarm(swarm, swarm, prey), "A swarm remembers that its attack did nothing, and that the prey can be harmed again");
        OutcomeRecorder.OnSwarmAttack(swarm, prey, failed: false);
        Assert(!swarm.Memory.About(prey).SwarmAttackFailed, "An attack that works takes the note away");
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
        Shown("that its sword burns", f => f.GetEquippedMainWeapon().Enchantment = new ItemEnchantmentData { Abilities = new List<EnchantmentType> { EnchantmentType.Flaming } });
        Shown("that it is of the undead", f => f.Stats.CreatureType = "Undead");
        Shown("that it stands on more than two legs", f => f.Stats.IsExceptionallyStable = true);
        Shown("that images surround it", f => f.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.MIRROR_IMAGE).Clone(), f.Stats.CharacterName, 5));
        Shown("that a blow misses it", f => FairBoard.Attack(f, 19, hit: false));
    }
}
}
