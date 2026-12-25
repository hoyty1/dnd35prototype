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
/// information the same change must show, or the twin would prove nothing. Steps 17 to 19b add the choices they convert as rows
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
        Twin("that a dying foe has become stable", f => f.Stats.CurrentHP = -4, (watcher, foe) => foe.Stats.CurrentHP = -5);
    }

    private static void TestUnnoticedFoe()
    {
        void Hide(CharacterController watcher, CharacterController foe) => FairBoard.Vanish(foe);
        Twin("where an unnoticed foe is", f => TestHelpers.SetGridPosition(f, 75, 71), Hide);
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
