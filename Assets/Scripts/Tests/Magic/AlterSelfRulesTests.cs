using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DND35e.Identifiers;
using Tests.Utilities;

namespace Tests.Magic
{
/// <summary>
/// Batch 15 step 19 (R16, DC7 of docs/designs/npc_spellcasting_batch15.md; SPL-135): AlterSelfRules, the one Alter Self
/// rule for every caster (PHB p.197). The form limits (the caster's type without subtypes, within one size of its normal
/// size, at most the caster level and 5 Hit Dice, a kind of the bestiary: no template, class sample or test fixture); the
/// natural weapons (not a weapon stand-in or an unarmed strike, and without the form's on-hit special attacks); the AI's
/// pick (the highest natural-attack value against the foe, a form's racial Multiattack counted, ties by natural armor);
/// the form applied (natural armor, natural weapons, racial bonus feats, size, land speed at most 60 ft., own ability
/// scores kept) and ended (everything restored, also when the tracked effect is removed); a second casting replacing a
/// longer-lasting first; Alter Self and a wild shape refusing each other; the AI's value of the spell. Needs Play mode
/// (CharacterController.Init).
/// </summary>
public static class AlterSelfRulesTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== ALTER SELF RULES TESTS (batch 15 step 19, SPL-135) ======");

        TestHelpers.EnsureCoreDatabasesInitialized();
        NPCDatabase.Init();

        TestLimits();
        TestFormLegality();
        TestNaturalWeapons();
        TestAiPickAndApply();

        Debug.Log($"====== Alter Self Rules Results: {_passed} passed, {_failed} failed ======");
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

    /// <summary>A Human wizard's stats: Str 12, Dex 12, Con 12, Int 16; Medium humanoid.</summary>
    private static CharacterStats WizardStats(int level)
        => TestHelpers.CreateStats(name: "AlterWizard" + level, level: level, characterClass: "Wizard",
            str: 12, dex: 12, con: 12, wis: 10, intelligence: 16, cha: 10, bab: level / 2);

    private static void TestLimits()
    {
        Assert(AlterSelfRules.MaxFormHitDice(3) == 3 && AlterSelfRules.MaxFormHitDice(5) == 5 && AlterSelfRules.MaxFormHitDice(9) == 5,
            "The form's Hit Dice are at most the caster level, never more than 5 (PHB p.197)");
        Assert(AlterSelfRules.BaseType("Humanoid (Reptilian)") == AlterSelfRules.BaseType("Humanoid")
               && AlterSelfRules.BaseType("Monstrous Humanoid") != AlterSelfRules.BaseType("Humanoid"),
            "The type is compared without subtypes; a monstrous humanoid is another type");
        NPCDefinition fast = NPCDatabase.Get("lizardfolk").Clone();
        fast.BaseSpeed = 16;
        Assert(AlterSelfRules.FormLandSpeedSquares(fast) == AlterSelfRules.MaxLandSpeedSquares && AlterSelfRules.MaxLandSpeedSquares == 12,
            "A form's land speed is at most 60 ft. (PHB p.197)");
    }

    private static void TestFormLegality()
    {
        CharacterStats wiz = WizardStats(5);
        string why;
        Assert(AlterSelfRules.IsLegalForm(wiz, 5, NPCDatabase.Get("lizardfolk"), out why)
               && AlterSelfRules.IsLegalForm(wiz, 5, NPCDatabase.Get("troglodyte"), out _)
               && AlterSelfRules.IsLegalForm(wiz, 5, NPCDatabase.Get("goblin"), out _),
            "A Medium human may become a lizardfolk, a troglodyte or a Small goblin (humanoids, within one size)", why);
        Assert(!AlterSelfRules.IsLegalForm(wiz, 5, NPCDatabase.Get("gargoyle"), out _), "Not a gargoyle: a monstrous humanoid, another type");
        Assert(!AlterSelfRules.IsLegalForm(wiz, 5, NPCDatabase.Get("ogre"), out _), "Not an ogre: a giant");
        Assert(!AlterSelfRules.IsLegalForm(wiz, 5, NPCDatabase.Get("werewolf"), out _), "Not a werewolf: a creature with a template (PHB p.197)");
        Assert(!AlterSelfRules.IsLegalForm(wiz, 5, NPCDatabase.Get("human_monk_3"), out _)
               && !AlterSelfRules.IsLegalForm(wiz, 5, NPCDatabase.Get("goblin_adept"), out _),
            "Not a class sample (a monk 3, an adept): a member of a kind with a class, not a kind");
        Assert(!AlterSelfRules.IsLegalForm(wiz, 5, NPCDatabase.Get("target_dummy"), out _), "Not a test fixture (no MM entry)");
        Assert(AlterSelfRules.IsLegalForm(wiz, 3, NPCDatabase.Get("bugbear"), out _) && !AlterSelfRules.IsLegalForm(wiz, 2, NPCDatabase.Get("bugbear"), out _),
            "A 3-HD bugbear at caster level 3, not at caster level 2");
        NPCDefinition huge = NPCDatabase.Get("lizardfolk").Clone();
        huge.SizeCategory = SizeCategory.Huge;
        Assert(!AlterSelfRules.IsLegalForm(wiz, 5, huge, out _), "Not a form two sizes larger");

        List<NPCDefinition> forms = AlterSelfRules.GetAvailableForms(wiz, 5);
        bool allLegal = forms.Count > 0;
        bool sorted = true;
        for (int i = 0; i < forms.Count; i++)
        {
            allLegal &= AlterSelfRules.IsLegalForm(wiz, 5, forms[i], out _);
            if (i > 0 && forms[i - 1].ResolveTotalHitDice() > forms[i].ResolveTotalHitDice())
                sorted = false;
        }
        Assert(allLegal && sorted && forms.Exists(f => f.Id == "troglodyte") && !forms.Exists(f => f.Id == "gargoyle"),
            "The wizard 5's form list holds only legal forms, by Hit Dice", forms.Count + " forms");
    }

    private static void TestNaturalWeapons()
    {
        List<NaturalAttackDefinition> trog = AlterSelfRules.NaturalWeaponsOf(NPCDatabase.Get("troglodyte"));
        Assert(trog.Count == 2 && trog.Exists(a => a.Name == "Claw" && a.Count == 2) && trog.Exists(a => a.Name == "Bite" && !a.IsPrimary),
            "A troglodyte's natural weapons: two claws and a secondary bite");
        Assert(AlterSelfRules.NaturalWeaponsOf(NPCDatabase.Get("gnoll")).Count == 0,
            "A gnoll has none: it fights with a battleaxe (MM p.130)");
        Assert(!AlterSelfRules.IsNaturalWeapon(new NaturalAttackDefinition { Name = "Battleaxe", DamageDice = 8, DamageCount = 1, PhysicalDamageTypes = DamageBypassTag.Slashing }),
            "A manufactured weapon's stand-in is no natural weapon");
        Assert(!AlterSelfRules.IsNaturalWeapon(new NaturalAttackDefinition { Name = "Unarmed Strike", DamageDice = 3 }),
            "An unarmed strike is no natural weapon");

        // PHB p.197: the form's natural weapons, none of its special attacks (a fixture form, not a database template).
        var venomous = new NPCDefinition
        {
            Id = "alter_self_test_venomous",
            Name = "Venomous Form",
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, IsPrimary = true, Range = 1,
                    PoisonOnHitId = "medium_monstrous_spider", ParalysisOnHitDC = 14, ParalysisOnHitDurationRounds = 4,
                    EnergyDrainOnHit = 1, EnergyDrainRemovalDC = 14, AbilityDrainAmount = 2, HasDiseaseOnHit = true,
                    PetrificationOnHitDC = 15, BonusElementalDamageDice = 6, BonusElementalDamageCount = 1,
                    HasBloodDrain = true, BloodDrainConDamagePerRound = 1
                }
            }
        };
        List<NaturalAttackDefinition> bite = AlterSelfRules.NaturalWeaponsOf(venomous);
        NaturalAttackDefinition b = bite.Count == 1 ? bite[0] : null;
        Assert(b != null && b.Name == "Bite" && b.DamageDice == 6 && b.IsPrimary
               && string.IsNullOrEmpty(b.PoisonOnHitId) && b.ParalysisOnHitDC == 0 && b.EnergyDrainOnHit == 0 && b.AbilityDrainAmount == 0
               && !b.HasDiseaseOnHit && b.PetrificationOnHitDC == 0 && b.BonusElementalDamageDice == 0 && !b.HasBloodDrain
               && venomous.NaturalAttacks[0].ParalysisOnHitDC == 14,
            "A form's bite comes without its poison, paralysis, drain, disease, petrification, energy dice or blood drain (PHB p.197); the form is untouched");
    }

    private static void TestAiPickAndApply()
    {
        CharacterController wiz = null, foe = null;
        try
        {
            wiz = TestHelpers.CreateCharacter(name: "Alter Wizard", characterClass: "Wizard", level: 5, str: 12, dex: 12, con: 12,
                wis: 10, intelligence: 16, cha: 10, bab: 2, gridPosition: new Vector2Int(-90, -210));
            foe = TestHelpers.CreateWarrior("Alter Foe", 3);
            foe.GridPosition = new Vector2Int(-89, -210);
            wiz.SetTeam(CharacterTeam.Player);
            foe.SetTeam(CharacterTeam.Enemy);
            CharacterStats s = wiz.Stats;

            float lizard = AlterSelfRules.FormAttackValue(wiz, NPCDatabase.Get("lizardfolk"), foe);
            float trog = AlterSelfRules.FormAttackValue(wiz, NPCDatabase.Get("troglodyte"), foe);
            Assert(lizard > 0f && trog > lizard + 0.0001f && AlterSelfRules.FormAttackValue(wiz, NPCDatabase.Get("goblin"), foe) == 0f,
                "The troglodyte's claws and bite are worth more than the lizardfolk's: its racial bonus feat Multiattack (MM p.246) puts the bite at -2, not -5 (MM p.312); a goblin's no natural weapons nothing",
                $"lizardfolk {lizard}, troglodyte {trog}");
            NPCDefinition pick = AlterSelfRules.ChooseFormForAI(wiz, 5, foe, out float value);
            Assert(pick != null && pick.Id == "troglodyte" && Mathf.Abs(value - trog) < 0.0001f,
                "The AI takes the troglodyte: the best natural attacks against the foe (DC7)", pick != null ? pick.Id : "none");

            int strBefore = s.STR, acBefore = s.ArmorClass, speedBefore = s.BaseSpeed;
            SpellData alter = SpellDatabase.GetSpell(SpellNames.ALTER_SELF).Clone();
            Assert(DND35.AI.Valuation.SpellValue.AlterSelfValue(alter, wiz, new List<CharacterController> { wiz, foe }, out _) > 0f,
                "The AI values Alter Self above nothing for an unarmed wizard beside a foe");

            string log = AlterSelfRules.Apply(wiz, NPCDatabase.Get("troglodyte"));
            Assert(AlterSelfRules.IsAltered(s) && s.ActiveAlterSelf.FormId == "troglodyte" && log != null, "The wizard is in troglodyte form", log);
            Assert(s.NaturalArmorBonus == 6 && s.ArmorClass == acBefore + 6, "Natural armor +6, AC 6 higher", $"AC {acBefore} -> {s.ArmorClass}");
            Assert(s.NaturalAttacks.Count == 2 && wiz.UsesInnateNaturalAttackSequence(), "It fights with two claws and a bite");
            Assert(s.STR == strBefore && s.BaseAttackBonus == 2, "It keeps its own Strength and base attack bonus (PHB p.197)");
            Assert(s.HasFeat("Multiattack"), "It gains the troglodyte's racial bonus feat Multiattack (PHB p.197, MM p.246)");
            Assert(s.CurrentSizeCategory == SizeCategory.Medium && s.BaseSpeed == 6, "Medium, 30 ft.");

            AlterSelfRules.Apply(wiz, NPCDatabase.Get("halfling_warrior"));
            Assert(s.CurrentSizeCategory == SizeCategory.Small && s.BaseSpeed == 4 && s.NaturalAttacks.Count == 0 && s.ArmorClass == acBefore + 1,
                "A second form replaces the first: a halfling is Small (+1 AC), 20 ft., no natural weapons",
                $"{s.CurrentSizeCategory}, {s.BaseSpeed * 5} ft, AC {s.ArmorClass}");

            Assert(AlterSelfRules.End(wiz) && !AlterSelfRules.IsAltered(s), "The form ends");
            Assert(s.CurrentSizeCategory == SizeCategory.Medium && s.BaseSpeed == speedBefore && s.NaturalArmorBonus == 0
                   && s.NaturalAttacks.Count == 0 && s.ArmorClass == acBefore,
                "Its own form is back: Medium, its speed, no natural armor or attacks, its AC");
            Assert(!s.HasFeat("Multiattack"), "The form's racial bonus feat goes with it");

            // A wild shape in force: no Alter Self form (delegated RAW reading 2026-11-30, RULES_COVERAGE 4.1).
            s.ActiveWildShape = new WildShapeState { FormId = "black_bear", FormName = "Black bear" };
            string wildRefusal = AlterSelfRules.Refusal(wiz, 5, "lizardfolk", out string wildDetail);
            int wildForms = AlterSelfRules.GetAvailableForms(wiz, 5).Count;
            s.ActiveWildShape = null;
            Assert(wildRefusal == AlterSelfRules.ReasonIllegalForm && wildForms == 0,
                "A wild-shaped creature takes no Alter Self form: refused, and the deciders' list is empty", wildDetail);

            // The tracked effect's end reverts the form (StatusEffectManager: expiry, dispel, the rest).
            StatusEffectManager mgr = wiz.StatusEffectManager ?? wiz.gameObject.AddComponent<StatusEffectManager>();
            mgr.Init(s);
            ActiveSpellEffect effect = mgr.AddEffect(alter, s.CharacterName, 5);
            AlterSelfRules.Apply(wiz, NPCDatabase.Get("lizardfolk"));
            if (effect != null)
                mgr.RemoveEffect(effect);
            Assert(effect != null && !AlterSelfRules.IsAltered(s) && s.NaturalArmorBonus == 0, "Removing the Alter Self effect ends the form");

#if UNITY_EDITOR
            // A second casting replaces a longer-lasting first (delegated RAW reading 2026-11-30): the old copy and its form
            // end, so StatusEffectManager.AddEffect's keep-the-stronger rule never keeps the old form over the new choice.
            if (GameManager.Instance != null)
            {
                ActiveSpellEffect longer = mgr.AddEffect(alter, "Scroll", 20);
                AlterSelfRules.Apply(wiz, NPCDatabase.Get("lizardfolk"));
                ActiveSpellEffect second = GameManager.Instance.Harness_ApplySpellBuff(wiz, wiz, alter.Clone());
                StatusEffectManager live = wiz.StatusEffectManager;
                int copies = live != null ? live.ActiveEffects.Count(e => e.SpellId == SpellNames.ALTER_SELF) : -1;
                Assert(longer != null && second != null && second != longer && copies == 1 && second.CasterLevel < 20 && !AlterSelfRules.IsAltered(s),
                    "A second Alter Self replaces a longer-lasting first: the old form ends and the new casting is the one copy (no form named outside a cast: its own)",
                    $"copies {copies}, CL {(second != null ? second.CasterLevel : -1)}, form {(s.ActiveAlterSelf != null ? s.ActiveAlterSelf.FormId : "none")}");
                live?.RemoveEffectsBySpellId(SpellNames.ALTER_SELF);
            }
#endif

            Assert(AlterSelfRules.Refusal(wiz, 5, "gargoyle", out _) == AlterSelfRules.ReasonIllegalForm
                   && AlterSelfRules.Refusal(wiz, 5, null, out _) == null && AlterSelfRules.Refusal(wiz, 5, "lizardfolk", out _) == null,
                "The cast core refuses an illegal form; no form (its own) and a legal one pass");
        }
        finally
        {
            TestHelpers.Cleanup(wiz != null ? wiz.gameObject : null, foe != null ? foe.gameObject : null);
        }

        // An altered creature takes no wild shape (WildShapeRules.CanAssume; the same delegated reading).
        CharacterController druid = null;
        try
        {
            druid = TestHelpers.CreateCharacter(name: "Alter Druid", characterClass: "Druid", level: 5, str: 10, dex: 12, con: 12,
                wis: 16, intelligence: 10, cha: 10, bab: 3, gridPosition: new Vector2Int(-90, -214));
            AlterSelfRules.Apply(druid, NPCDatabase.Get("lizardfolk"));
            bool can = WildShapeRules.CanAssume(druid, out string why);
            Assert(WildShapeRules.HasAbility(druid.Stats) && AlterSelfRules.IsAltered(druid.Stats) && !can && why == "In an Alter Self form",
                "A druid 5 in a lizardfolk form cannot wild shape (\"In an Alter Self form\")", why);
            AlterSelfRules.End(druid);
        }
        finally
        {
            TestHelpers.Cleanup(druid != null ? druid.gameObject : null);
        }
    }
}
}
