#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Encounters
{
/// <summary>
/// What the rest after a fight (GameManager.RestorePartyAfterCombat) does to each value it touches, one assertion for each:
/// spent or set first, then rested. It says in behaviour what the rest's text pins say in source text, so the method can be
/// cut into parts (gameplay loop steps 2 and 8). The rest in a running fight, its field effects and summons, and the reset
/// before the next encounter are the rules/gl-* scenarios (Tests/Scenarios/Catalog/BetweenFightsScenarios.cs).
/// Known lines of the rest that neither these tests nor the scenarios see: the stash's first filling, the summons' side lists
/// and AI profiles, one of the two condition clears without the other, the refresh of the visual size, the recalculation of
/// the gear's bonuses, the ring of regeneration's healing (everybody has all his hit points by then), the log lines and the
/// refresh of the panels.
/// Where today's rest is not the rule, the assertion names the issue: it pins what the game does, not a ruling.
/// Play only (a scene GameManager and grid). The party list holds the suite's own characters while it runs.
/// </summary>
public static class BetweenFightsTests
{
    private const string RingInstance = "between_fights_ring";
    private const string RingAbility = "test_power";

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== BETWEEN FIGHTS TESTS (gameplay loop step 2) ==========");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Between-fights tests need Play mode with a scene GameManager and grid");
        }
        else
        {
            TestDailyUsesComeBack(gm);
            TestSpellStateEnds(gm);
            TestWhatTheRestKeeps(gm);
            TestWhoRests(gm);
        }

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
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

    // ── Helpers ─────────────────────────────────────────────────────────

    /// <summary>One value the rest gives back or ends: how it is spent or set, and whether it is.</summary>
    private readonly struct Spent
    {
        public readonly string Name;
        public readonly Action Set;
        public readonly Func<bool> IsSet;

        public Spent(string name, Action set, Func<bool> isSet)
        {
            Name = name;
            Set = set;
            IsSet = isSet;
        }
    }

    private static CharacterController Make(string name, string characterClass, int level = 5, string race = "Human")
    {
        TestHelpers.EnsureCoreDatabasesInitialized();
        var go = new GameObject("BetweenFights_" + name);
        go.AddComponent<SpriteRenderer>();
        CharacterController c = go.AddComponent<CharacterController>();
        CharacterStats stats = TestHelpers.CreateStats(name, level, characterClass, str: 14, dex: 12, con: 12, wis: 14, intelligence: 16, cha: 16,
            bab: level / 2, raceName: race);
        stats.EnsureMulticlassDataInitialized();
        c.Init(stats, new Vector2Int(-1, -1), null, null);
        c.SetTeam(CharacterTeam.Player);
        go.AddComponent<InventoryComponent>().Init(stats);
        if (stats.IsSpellcaster)
            go.AddComponent<SpellcastingComponent>().Init(stats);
        (c.StatusEffectManager ?? go.AddComponent<StatusEffectManager>()).Init(stats);
        return c;
    }

    /// <summary>Runs <paramref name="test"/> with <paramref name="party"/> in place of the scene's party, then puts that back and destroys them.</summary>
    private static void WithParty(GameManager gm, CharacterController[] party, Action test)
    {
        var scene = new List<CharacterController>(gm.PCs);
        gm.PCs.Clear();
        gm.PCs.AddRange(party);
        try
        {
            test();
        }
        finally
        {
            gm.PCs.Clear();
            gm.PCs.AddRange(scene);
            TestHelpers.DestroyCharacters(party);
        }
    }

    /// <summary>Sets every value, checks that each is set, rests, and checks that none is any more.</summary>
    private static void RestEnds(GameManager gm, params Spent[] values)
    {
        foreach (Spent v in values)
        {
            v.Set();
            Assert(v.IsSet(), "Control: " + v.Name + " before the rest");
        }
        gm.Harness_RestorePartyAfterCombat();
        foreach (Spent v in values)
            Assert(!v.IsSet(), "The rest ends or renews: " + v.Name);
    }

    // ── Tests ───────────────────────────────────────────────────────────

    /// <summary>The uses that count by the day, class by class, and those of the items.</summary>
    private static void TestDailyUsesComeBack(GameManager gm)
    {
        CharacterController barbarian = Make("Barbarian", "Barbarian"), paladin = Make("Paladin", "Paladin"), bard = Make("Bard", "Bard"),
            cleric = Make("Cleric", "Cleric"), gnome = Make("Gnome", "Monk", race: "Gnome"), bare = Make("Bare Gnome", "Fighter", race: "Gnome");
        WithParty(gm, new[] { barbarian, paladin, bard, cleric, gnome, bare }, () =>
        {
            CharacterStats barb = barbarian.Stats, pal = paladin.Stats, cler = cleric.Stats, monk = gnome.Stats;
            BardicMusicData music = BardicMusicRules.Data(bard.Stats);
            SpellLikeAbility racial = monk.SpellLikeAbilities != null ? monk.SpellLikeAbilities.Abilities.FirstOrDefault(a => !a.IsAtWill) : null;
            Assert(music != null && pal.GetPaladinSmiteEvil() != null && pal.GetPaladinLayOnHands() != null && racial != null && bare.Stats.SpellLikeAbilities != null,
                "Control: the bard has bardic music, the paladin smites and lay on hands, each gnome a spell-like ability by the day");
            if (music == null || pal.PaladinSmiteEvil == null || pal.PaladinLayOnHands == null || racial == null || bare.Stats.SpellLikeAbilities == null)
                return;

            var wondrous = new ItemData { Id = "between_fights_wondrous", Name = "Test Wondrous Item", Type = ItemType.Wondrous, IsWondrous = true, WondrousUsesPerDay = 1 };
            gnome.InventoryComp.CharacterInventory.AddItem(wondrous);
            ItemData Ring(string id, string name) => new ItemData { Id = "between_fights_" + id, Name = name, Type = ItemType.Ring, IsRing = true, RingId = id };
            ItemData charged = Ring("charged", "Test Charged Ring"), turning = Ring(RingNames.RING_OF_SPELL_TURNING, "Test Ring of Spell Turning"),
                djinni = Ring(RingNames.RING_OF_DJINNI_CALLING, "Test Ring of Djinni Calling");
            charged.RingMaxCharges = 50;
            charged.RingChargesPerDay = 10;
            gnome.InventoryComp.CharacterInventory.LeftRingSlot = charged;
            gnome.InventoryComp.CharacterInventory.RightRingSlot = turning;
            bare.InventoryComp.CharacterInventory.LeftRingSlot = djinni;
            RingUseTracker rings = RingUseTracker.Instance;
            rings.RegisterDailyAbility(RingInstance, RingAbility, 1);
            int rests = rings.RestsSinceWeeklyReset;
            try
            {
                RestEnds(gm,
                    new Spent("a barbarian's running rage", () => barb.ActivateRage(), () => barb.IsRaging),
                    new Spent("the rages of the day", () => { }, () => barb.RagesUsedToday > 0),
                    new Spent("the one rage of an encounter", () => { }, () => barb.RagedThisEncounter),
                    new Spent("the plain fatigue flag, which the end of the rage sets", () => barb.IsFatigued = true, () => barb.IsFatigued),
                    new Spent("smite evil", () => pal.PaladinSmiteEvil.ExpendSmite(), () => pal.PaladinSmiteEvil.UsesExpended > 0),
                    new Spent("a declared smite", () => pal.DeclaredSmite = SmiteSource.PaladinSmiteEvil, () => pal.DeclaredSmite != SmiteSource.None),
                    new Spent("the lay on hands pool", () => pal.PaladinLayOnHands.HealLiving(1), () => pal.PaladinLayOnHands.PoolUsed > 0),
                    new Spent("a template's smite", () => pal.TemplateSmiteUsed = true, () => pal.TemplateSmiteUsed),
                    new Spent("bardic music", () => music.SpendUse(), () => music.UsesExpended > 0),
                    new Spent("a song under way", () => music.BeginActive(BardicAbility.InspireCourage), () => music.IsPerforming),
                    new Spent("inspire courage's bonus", () => bard.Stats.SetInspireCourage(1),
                        () => bard.Stats.HasInspireCourageBonus || bard.Stats.AppliedInspireCourageValue != 0 || bard.Stats.Bonuses.Total(BonusTarget.AttackRoll) != 0),
                    new Spent("inspire competence's bonus", () => barb.Bonuses.Set(BardicMusicRules.CompetenceBonusSource, BonusTarget.Skill, BonusType.Competence, 2, "Inspire Competence", "Hide"),
                        () => barb.Bonuses.OwnerValue(BardicMusicRules.CompetenceBonusSource, BonusTarget.Skill) != 0),
                    new Spent("a charge's bonus", () => barb.Bonuses.Set(CharacterStats.ChargeBonusSource, BonusTarget.AttackRoll, BonusType.Untyped, 2, "Charge"),
                        () => barb.Bonuses.OwnerValue(CharacterStats.ChargeBonusSource, BonusTarget.AttackRoll) != 0),
                    new Spent("turn undead", () => cler.TurnUndeadAttemptsUsedToday = 2, () => cler.TurnUndeadAttemptsUsedToday > 0),
                    new Spent("the Strength domain's use", () => cler.StrengthDomainUsesToday = 1, () => cler.StrengthDomainUsesToday > 0),
                    new Spent("the Strength domain's rounds", () => cler.StrengthDomainBonusRounds = 1, () => cler.StrengthDomainBonusRounds > 0),
                    new Spent("the Strength domain's bonus", () => cler.TemporarySTRBonus = 5, () => cler.TemporarySTRBonus > 0),
                    new Spent("the Destruction domain's use", () => cler.DestructionDomainUsesToday = 1, () => cler.DestructionDomainUsesToday > 0),
                    new Spent("the Destruction domain's declared smite", () => cler.DestructionSmiteActive = true, () => cler.DestructionSmiteActive),
                    new Spent("the Death domain's use", () => cler.DeathDomainUsesToday = 1, () => cler.DeathDomainUsesToday > 0),
                    new Spent("the Sun domain's use", () => cler.SunDomainUsesToday = 1, () => cler.SunDomainUsesToday > 0),
                    new Spent("the Sun domain's greater turning", () => cler.GreaterTurningActive = true, () => cler.GreaterTurningActive),
                    new Spent("the Travel domain's use", () => cler.TravelDomainUsesToday = 1, () => cler.TravelDomainUsesToday > 0),
                    new Spent("the Travel domain's rounds", () => cler.TravelDomainFreedomRounds = 3, () => cler.TravelDomainFreedomRounds > 0),
                    new Spent("the Luck domain's use", () => cler.LuckDomainUsesToday = 1, () => cler.LuckDomainUsesToday > 0),
                    new Spent("the Luck domain's pending reroll", () => cler.LuckRerollPending = true, () => cler.LuckRerollPending),
                    new Spent("stunning fist's count (it is unset, and counted anew at the next use)", () => monk.StunningFistUsesRemaining = 0, () => monk.StunningFistUsesRemaining != -1),
                    new Spent("a declared stunning fist", () => monk.StunningFistDeclared = true, () => monk.StunningFistDeclared),
                    new Spent("the round's stunning fist attempt", () => monk.StunningFistAttemptedThisRound = true, () => monk.StunningFistAttemptedThisRound),
                    new Spent("a race's spell-like ability", () => monk.SpellLikeAbilities.Spend(racial.SpellId),
                        () => monk.SpellLikeAbilities.UsesLeft(racial.SpellId) < racial.UsesPerDay),
                    new Spent("a race's spell-like abilities that were lost (granted again)", () => bare.Stats.SpellLikeAbilities.Clear(),
                        () => bare.Stats.SpellLikeAbilities.UsesLeft(racial.SpellId) < racial.UsesPerDay),
                    new Spent("a wondrous item's daily use", () => wondrous.WondrousUsesToday = 1, () => wondrous.WondrousUsesToday > 0),
                    new Spent("a ring's daily use", () => rings.ConsumeDailyUse(RingInstance, RingAbility), () => rings.GetDailyUsesRemaining(RingInstance, RingAbility) == 0),
                    new Spent("a ring's count of X-ray uses", () => rings.IncrementXRayUse(RingInstance), () => rings.GetXRayUsesThisRest(RingInstance) > 0),
                    new Spent("a ring's charges (some of them)", () => charged.RingCurrentCharges = 30, () => charged.RingCurrentCharges <= 30),
                    new Spent("a ring of spell turning's pool", () => turning.RingSpellTurningPool = 0,
                        () => turning.RingSpellTurningPool == 0 || !gnome.StatusEffectManager.HasEffect(SpellNames.SPELL_TURNING)),
                    new Spent("a called djinni's mark on its ring", () => djinni.RingDjinniSummoned = true, () => djinni.RingDjinniSummoned));

                Assert(rings.RestsSinceWeeklyReset == (rests + 1) % 7, "One rest counts once towards the rings' weekly uses",
                    $"({rests} before, {rings.RestsSinceWeeklyReset} after)");
            }
            finally
            {
                rings.UnregisterRing(RingInstance);
            }
        });
    }

    /// <summary>Slots, held charges, records of single spells, conditions, poison and hit points.</summary>
    private static void TestSpellStateEnds(GameManager gm)
    {
        CharacterController wizard = Make("Wizard", "Wizard"), fighter = Make("Fighter", "Fighter");
        WithParty(gm, new[] { wizard, fighter }, () =>
        {
            CharacterStats s = fighter.Stats;
            SpellcastingComponent spells = wizard.Spellcasting;
            SpellData Clone(string id) => SpellDatabase.GetSpell(id).Clone();
            var sword = new ItemData { Id = "between_fights_sword", Name = "Test Sword", Type = ItemType.Weapon };
            fighter.InventoryComp.CharacterInventory.AddItem(sword);
            Assert(spells != null && spells.SpellSlots.Count > 1, "Control: the wizard has spell slots");
            if (spells == null || spells.SpellSlots.Count < 2)
                return;

            // One item with a spell on it in each equipment slot: the rest names every slot.
            global::Inventory worn = fighter.InventoryComp.CharacterInventory;
            ItemData Worn(string slot) => new ItemData { Id = "between_fights_" + slot, Name = "Test Item (" + slot + ")", Type = ItemType.Misc };
            var wornItems = new Dictionary<string, ItemData>
            {
                ["right hand"] = worn.RightHandSlot = Worn("right hand"), ["left hand"] = worn.LeftHandSlot = Worn("left hand"),
                ["hands"] = worn.HandsSlot = Worn("hands"), ["head"] = worn.HeadSlot = Worn("head"), ["face"] = worn.FaceEyesSlot = Worn("face"),
                ["neck"] = worn.NeckSlot = Worn("neck"), ["torso"] = worn.TorsoSlot = Worn("torso"), ["armor"] = worn.ArmorRobeSlot = Worn("armor"),
                ["waist"] = worn.WaistSlot = Worn("waist"), ["back"] = worn.BackSlot = Worn("back"), ["wrists"] = worn.WristsSlot = Worn("wrists"),
                ["left ring"] = worn.LeftRingSlot = Worn("left ring"), ["right ring"] = worn.RightRingSlot = Worn("right ring"), ["feet"] = worn.FeetSlot = Worn("feet")
            };
            IEnumerable<Spent> wornSpells = wornItems.Select(w => new Spent("a spell on the item in the slot: " + w.Key,
                () => w.Value.ActiveSpellEffects.Add(new ItemSpellEffect(SpellNames.MAGIC_WEAPON, "Magic Weapon", "Wizard", 5, 50)), () => w.Value.ActiveSpellEffects.Count > 0));
            int strength = s.STR;

            RestEnds(gm, wornSpells.Concat(new[]
            {
                new Spent("a Death Knell flag no tracked effect holds, with the Strength it gave (SPL-003)",
                    () => { s.DeathKnellActive = true; s.DeathKnellStrBonus = 2; s.DeathKnellCLBonus = 1; s.STR += 2; },
                    () => s.DeathKnellActive || s.DeathKnellCLBonus != 0 || s.STR != strength),
                new Spent("a Silence flag no tracked effect holds (SPL-003)", () => s.SilenceActive = true, () => s.SilenceActive),
                new Spent("an Align Weapon flag no tracked effect holds (SPL-003)", () => s.AlignWeaponActive = true, () => s.AlignWeaponActive),
                new Spent("spell slots", () => { foreach (SpellSlot slot in spells.SpellSlots) slot.IsUsed = true; }, () => spells.SpellSlots.Any(slot => slot.IsUsed)),
                new Spent("a held touch charge", () => spells.SetHeldTouchCharge(Clone(SpellNames.SHOCKING_GRASP), null), () => spells.HasHeldTouchCharge),
                new Spent("the caster's list of running buffs", () => spells.ActiveBuffs[SpellNames.SHIELD] = 5, () => spells.ActiveBuffs.Count > 0),
                new Spent("Mage Armor's own fields", () => { spells.MageArmorActive = true; spells.MageArmorACBonus = 4; }, () => spells.MageArmorActive || spells.MageArmorACBonus != 0),
                new Spent("a tracked spell effect", () => fighter.StatusEffectManager.AddEffect(Clone(SpellNames.SHIELD_OF_FAITH), "Wizard", 5),
                    () => fighter.StatusEffectManager.HasEffect(SpellNames.SHIELD_OF_FAITH)),
                new Spent("Disguise Self", () => fighter.ApplyDisguiseSelfEffect("Elf", 10, wizard), () => fighter.ActiveDisguiseSelfEffect != null),
                new Spent("Expeditious Retreat", () => fighter.ApplyExpeditiousRetreatEffect(30, 10, wizard), () => fighter.ActiveExpeditiousRetreatEffect != null),
                new Spent("Invisibility", () => fighter.ApplyInvisibilityEffect(10, wizard), () => fighter.HasActiveInvisibilityEffect),
                new Spent("See Invisibility", () => fighter.ApplySeeInvisibilityEffect(10, wizard), () => fighter.ActiveSeeInvisibilityEffect != null),
                new Spent("Glitterdust", () => fighter.ApplyGlitterdustEffect(10, wizard, false), () => fighter.ActiveGlitterdustEffect != null),
                new Spent("Melf's Acid Arrow", () => fighter.ApplyMelfsAcidArrowEffect(3, wizard), () => fighter.ActiveMelfsAcidArrowEffect != null),
                new Spent("Ray of Enfeeblement", () => fighter.ApplyEnfeeblementEffect(4, 10, wizard), () => fighter.ActiveEnfeeblementEffect != null || s.EnfeeblementStrengthPenalty != 0),
                new Spent("Touch of Idiocy, with the Wisdom it took", () => fighter.ApplyTouchOfIdiocyEffect(0, 2, 0, 10, wizard),
                    () => fighter.ActiveTouchOfIdiocyEffect != null || s.AbilityScoreDamage.GetDamage(AbilityType.WIS) != 0),
                new Spent("a changed size", () => s.CurrentSizeCategory = global::SizeCategory.Large, () => s.CurrentSizeCategory != s.BaseSizeCategory),
                new Spent("Resist Energy", () => s.ActiveResistEnergyEffects.Add(new ResistEnergyEffectData()), () => s.ActiveResistEnergyEffects.Count > 0),
                new Spent("Protection from Energy", () => s.ActiveProtectionFromEnergyEffects.Add(new ProtectionFromEnergyEffectData()), () => s.ActiveProtectionFromEnergyEffects.Count > 0),
                new Spent("Protection from Arrows", () => s.ActiveProtectionFromArrowsEffect = new ProtectionFromArrowsEffectData(), () => s.ActiveProtectionFromArrowsEffect != null),
                new Spent("Stoneskin", () => s.ActiveStoneskinEffect = new StoneskinEffectData(), () => s.ActiveStoneskinEffect != null),
                new Spent("Dimensional Anchor", () => s.ActiveDimensionalAnchorEffect = new DimensionalAnchorEffectData(), () => s.ActiveDimensionalAnchorEffect != null),
                new Spent("a condition", () => gm.ApplyCondition(fighter, CombatConditionType.Shaken, 10, wizard), () => fighter.HasCondition(CombatConditionType.Shaken)),
                new Spent("negative levels (CORE-036)", () => gm.ApplyCondition(fighter, CombatConditionType.EnergyDrained, -1, wizard), () => s.NegativeLevelCount > 0),
                new Spent("a poison whose second save is still to come", () => fighter.ActivePoisons.Add(new ActivePoison(PoisonDatabase.GetPoison("medium_spider_venom"))), () => fighter.ActivePoisons.Count > 0),
                new Spent("a spell on a carried item", () => sword.ActiveSpellEffects.Add(new ItemSpellEffect(SpellNames.MAGIC_WEAPON, "Magic Weapon", "Wizard", 5, 50)), () => sword.ActiveSpellEffects.Count > 0),
                new Spent("a started full-round action", () => fighter.StartedFullRound = new StartedFullRoundAction { Kind = StartedFullRoundKind.Reload }, () => fighter.StartedFullRound != null),
                new Spent("a spent standard action", () => fighter.CommitStandardAction(), () => !fighter.Actions.HasStandardAction),
                new Spent("temporary hit points", () => s.TempHP = 7, () => s.TempHP > 0),
                new Spent("a bonus to maximum hit points", () => s.BonusMaxHP = 6, () => s.BonusMaxHP > 0),
                new Spent("nonlethal damage", () => s.ApplyNonlethalDamage(2), () => s.NonlethalDamage > 0),
                new Spent("lost hit points", () => s.CurrentHP -= 5, () => s.CurrentHP < s.TotalMaxHP)
            }).ToArray());
        });
    }

    /// <summary>What the rest leaves alone.</summary>
    private static void TestWhatTheRestKeeps(GameManager gm)
    {
        CharacterController wizard = Make("Wizard", "Wizard"), fighter = Make("Fighter", "Fighter");
        WithParty(gm, new[] { wizard, fighter }, () =>
        {
            CharacterStats s = fighter.Stats;
            wizard.Spellcasting.AutoPrepareClass("Wizard");
            string Prepared() => string.Join(",", wizard.Spellcasting.SpellSlots.Select(x => x.Level + ":" + (x.PreparedSpell != null ? x.PreparedSpell.SpellId : "-")));
            string prepared = Prepared();
            var potion = new ItemData { Id = "between_fights_potion", Name = "Test Potion", Type = ItemType.Misc };
            fighter.InventoryComp.CharacterInventory.AddItem(potion);
            s.ExperiencePoints = 1234;
            fighter.ApplyAbilityDamage(AbilityType.STR, 2, "Test");
            s.AbilityScoreDamage.ApplyDrain(AbilityType.CON, 1);
            var disease = new ActiveDisease(DiseaseDatabase.GetDisease(DiseaseType.FilthFever));
            fighter.ActiveDiseases.Add(disease);
            string DiseaseState() => $"{fighter.ActiveDiseases.Count} disease(s), {disease.DaysUntilActive} days, incubating {disease.IsIncubating}, {disease.ConsecutiveSuccessfulSaves} saves";
            string diseaseBefore = DiseaseState();
            fighter.ApplyHasteEffect(5, wizard);
            s.HasteAttackBonus = 1;
            int gold = gm.PartyGold;

            gm.Harness_RestorePartyAfterCombat();

            Assert(prepared.Contains(":") && Prepared() == prepared, "The rest keeps which spells are prepared", $"({prepared} -> {Prepared()})");
            Assert(s.ExperiencePoints == 1234 && s.Level == 5, "The rest keeps experience and level");
            Assert(fighter.InventoryComp.CharacterInventory.GeneralSlots.Contains(potion) && gm.PartyGold == gold, "The rest keeps the gear and the gold");
            Assert(s.AbilityScoreDamage.GetDamage(AbilityType.STR) == 2 && s.AbilityScoreDamage.GetDrain(AbilityType.CON) == 1,
                "Today the rest heals no ability damage (CORE-035); drain it rightly leaves (PHB p.304)");
            Assert(fighter.ActiveDiseases.Contains(disease) && DiseaseState() == diseaseBefore,
                "Today a disease neither progresses nor ends with the rest (CORE-035)", $"({diseaseBefore} -> {DiseaseState()})");
            Assert(fighter.HasActiveHasteEffect && s.HasteAttackBonus == 1, "Today Haste's bonus outlasts the rest (SPL-058)");
        });
    }

    /// <summary>Everybody in the party who is on the field rests, on his own start square; a hidden member does not.</summary>
    private static void TestWhoRests(GameManager gm)
    {
        CharacterController first = Make("First", "Fighter"), hidden = Make("Hidden", "Fighter"), third = Make("Third", "Fighter");
        WithParty(gm, new[] { first, hidden, third }, () =>
        {
            first.Stats.CurrentHP -= 3;
            hidden.Stats.CurrentHP -= 3;
            third.Stats.CurrentHP = -10;
            Assert(third.IsDead, "Control: the third member is dead");
            hidden.gameObject.SetActive(false);
            gm.Harness_RestorePartyAfterCombat();
            Assert(first.Stats.CurrentHP == first.Stats.TotalMaxHP, "A member on the field is healed");
            Assert(!third.IsDead && third.CurrentHPState == HPState.Healthy && third.Stats.CurrentHP == third.Stats.TotalMaxHP,
                "Today the rest raises a dead member, with all his hit points (CORE-015)");
            Assert(hidden.Stats.CurrentHP == hidden.Stats.TotalMaxHP - 3, "A member who is not on the field is left as he was");
            Assert(first.GridPosition == new Vector2Int(3, 6) && third.GridPosition == new Vector2Int(3, 12),
                "Each stands on the start square of his place in the party", $"({first.GridPosition}, {third.GridPosition})");
        });

        WithParty(gm, new CharacterController[0], () =>
        {
            RingUseTracker rings = RingUseTracker.Instance;
            rings.RegisterDailyAbility(RingInstance, RingAbility, 1);
            try
            {
                rings.ConsumeDailyUse(RingInstance, RingAbility);
                int rests = rings.RestsSinceWeeklyReset;
                gm.Harness_RestorePartyAfterCombat();
                Assert(rings.RestsSinceWeeklyReset == rests && rings.GetDailyUsesRemaining(RingInstance, RingAbility) == 0,
                    "Without a party nobody rests: no item's use comes back and no rest is counted",
                    $"({rests} rests before, {rings.RestsSinceWeeklyReset} after, {rings.GetDailyUsesRemaining(RingInstance, RingAbility)} uses left)");
            }
            finally
            {
                rings.UnregisterRing(RingInstance);
            }
        });
    }
}
}
#endif
