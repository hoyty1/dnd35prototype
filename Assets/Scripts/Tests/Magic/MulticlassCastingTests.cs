using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Magic
{
/// <summary>
/// Batch 15 step 7 (docs/designs/npc_spellcasting_batch15.md; SPL-011, SPL-159, SPL-108): multiclass casting and the
/// druid's conversion. Rules (checked 2026-11-30 in the PHB): p.59 (a multiclass character gains spells from each of its
/// spellcasting classes, keeps each class's spells per day, key ability and caster level apart, and tracks which class
/// it prepares and casts each spell as), p.54 and p.28 (the sorcerer and the bard cast known spells from Charisma-based
/// spells per day), p.8 (a key score of 10 + the level to cast a spell of that level), p.32 (a cleric converts a prepared
/// spell that is not a domain spell into a cure or inflict spell of its level), p.35 (a druid converts a prepared spell
/// into a summon nature's ally of its level; no 0-level one exists).
/// <list type="bullet">
/// <item>Cleric 3/Sorcerer 2: Bless spends a cleric slot, Magic Missile a sorcerer spell per day, each pool apart; the
/// casting class is chosen by the spell (SpellcastingComponent.CastingClassFor), a requested class that cannot cast it
/// spends nothing; with Charisma 10 the sorcerer cannot cast a 1st-level spell while the cleric still casts Bless (R3);
/// the cleric still converts into Cure Light Wounds.</item>
/// <item>Bard 2/Sorcerer 2: two spontaneous classes (SPL-011), each with its own known spells and spells per day; a spell
/// both know goes to the one with more spells per day of its level left; Silent Spell's bard test reads the source's
/// class; RestoreAllSlots restores both; a flat creation list is split by the class lists, a shared spell learned once.</item>
/// <item>Wizard 3/Sorcerer 1: a spell prepared and also known is cast from the prepared slot by default, as a
/// PreparedSlot source (so it may be quickened, PHB p.88, p.98; SPL-159), and as a SpontaneousSlot when the sorcerer
/// entry is picked.</item>
/// <item>Druid 3: Summon Nature's Ally I-IV are its conversion spells (SPL-108); a prepared 1st-level spell converts and
/// is spent; an orison never converts; the AI's conversion candidates offer Summon Nature's Ally I only when it is not
/// already castable from a prepared slot (the AI casts the prepared one first).</item>
/// <item>The step 7 review: a cast's caster level is its source's class's before the spend (PHB p.59: a Wizard
/// 3/Sorcerer 1's sorcerer Magic Missile at caster level 1, a Bard 4/Sorcerer 2's sorcerer Charm Person at 2); a
/// wild-shaped druid without Natural Spell has no conversion (PHB p.37); a Cleric/Bard's known Cure Light Wounds does not
/// remove the cleric's conversion candidate; an AI metamagic candidate casts as the class it was tested as.</item>
/// </list>
/// Builds controllers without CharacterController.Init (as SpontaneousCastAvailabilityTests does), so it runs in edit or
/// Play mode.
/// </summary>
public static class MulticlassCastingTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        RaceDatabase.Init();
        ClassRegistry.Init();
        FeatDefinitions.Init();
        ItemDatabase.Init();
        SpellDatabase.Init();

        Debug.Log("====== MULTICLASS CASTING TESTS (batch 15 step 7: SPL-011, SPL-159, SPL-108) ======");

        TestClericSorcererPools();
        TestClericSorcererKeyAbility();
        TestBardSorcererTwoSpontaneousClasses();
        TestBardSorcererFlatList();
        TestWizardSorcererPreparedFirst();
        TestDruidConversion();
        TestAiConversionCandidates();
        TestCasterLevelByRequestClass();
        TestWildShapedDruidConversion();
        TestBardClericConversionNotSuppressed();
        TestMetamagicCandidateCarriesClass();

        Debug.Log($"====== Results: {_passed} passed, {_failed} failed ======");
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

    // ========== HELPERS ==========

    /// <summary>
    /// A Human caster with the class levels <paramref name="levels"/> (the first is its main class), the given scores,
    /// its component kit, and a SpellcastingComponent built from <paramref name="known"/> (a flat list) or
    /// <paramref name="knownByClass"/>.
    /// </summary>
    private static CharacterController CreateCaster(string label, (string cls, int level)[] levels, int wis, int intelligence, int cha,
        List<string> known = null, Dictionary<string, List<string>> knownByClass = null,
        SpontaneousCastingType spontaneous = SpontaneousCastingType.None, Alignment alignment = Alignment.TrueNeutral)
    {
        int total = levels.Sum(l => l.level);
        var go = new GameObject("MulticlassCastingTest_" + label);
        var controller = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(
            name: label, level: total, characterClass: levels[0].cls,
            str: 10, dex: 14, con: 12, wis: wis, intelligence: intelligence, cha: cha,
            bab: total / 2, armorBonus: 0, shieldBonus: 0,
            damageDice: 4, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: 6 * total, raceName: "Human");
        stats.ClassLevels = levels.Select(l => new ClassLevelEntry(l.cls, l.level)).ToList();
        stats.CharacterClass = levels[0].cls;
        stats.CharacterAlignment = alignment;
        stats.SpontaneousCasting = spontaneous;
        if (levels.Any(l => l.cls == "Cleric"))
            stats.ChosenDomains = new List<string> { "Healing", "Sun" };
        stats.InvalidateClassLevelCache();
        controller.Stats = stats;

        var inventory = go.AddComponent<InventoryComponent>();
        inventory.Init(stats);
        SpellComponentKit.Give(stats, inventory.CharacterInventory);

        var spellComp = go.AddComponent<SpellcastingComponent>();
        spellComp.SelectedSpellIds = known ?? new List<string>();
        spellComp.SelectedSpellIdsByClass = knownByClass;
        spellComp.Init(stats);
        return controller;
    }

    private static void Cleanup(CharacterController controller)
    {
        if (controller != null && controller.gameObject != null)
            Object.DestroyImmediate(controller.gameObject);
    }

    private static SpellData Spell(string id) => SpellDatabase.GetSpell(id);

    /// <summary>
    /// Puts a clone of <paramref name="spellId"/> in the first regular slot of <paramref name="cls"/> of
    /// <paramref name="level"/>; false when there is none.
    /// </summary>
    private static bool PrepareIn(SpellcastingComponent sc, string cls, int level, string spellId)
    {
        SpellSlot slot = sc.SpellSlots.FirstOrDefault(s => s != null && s.Level == level && !s.IsDomainSlot && !s.IsUsed
            && string.Equals(s.CasterClassName, cls, System.StringComparison.OrdinalIgnoreCase)
            && (s.PreparedSpell == null || s.PreparedSpell.SpellId != spellId)
            && !sc.SpellSlots.Any(o => o != s && o != null && !o.IsUsed && o.PreparedSpell != null && o.PreparedSpell.SpellId == spellId && o.Level == level
                && string.Equals(o.CasterClassName, cls, System.StringComparison.OrdinalIgnoreCase)));
        if (slot == null)
            return sc.SpellSlots.Any(s => s != null && s.Level == level && !s.IsUsed && s.PreparedSpell != null && s.PreparedSpell.SpellId == spellId
                && string.Equals(s.CasterClassName, cls, System.StringComparison.OrdinalIgnoreCase));
        slot.PreparedSpell = Spell(spellId).Clone();
        sc.SyncPreparedSpellsFromSlots();
        return true;
    }

    /// <summary>Marks every prepared slot used except one of each class/spell pair in <paramref name="keep"/>.</summary>
    private static void SpendAllBut(SpellcastingComponent sc, params (string cls, string spellId)[] keep)
    {
        var toKeep = keep.ToList();
        foreach (SpellSlot slot in sc.SpellSlots)
        {
            if (slot == null || slot.IsUsed)
                continue;
            int i = toKeep.FindIndex(k => slot.PreparedSpell != null && slot.PreparedSpell.SpellId == k.spellId
                && string.Equals(slot.CasterClassName, k.cls, System.StringComparison.OrdinalIgnoreCase));
            if (i >= 0)
            {
                toKeep.RemoveAt(i);
                continue;
            }
            slot.IsUsed = true;
        }
        sc.SyncPreparedSpellsFromSlots();
    }

    private static int UnusedSlots(SpellcastingComponent sc, string cls, int level)
        => sc.SpellSlots.Count(s => s != null && s.Level == level && !s.IsUsed && !s.IsDomainSlot
            && string.Equals(s.CasterClassName, cls, System.StringComparison.OrdinalIgnoreCase));

    // ========== TESTS ==========

    /// <summary>A neutral good Cleric 3/Sorcerer 2 (Wis 14, Cha 14): each class casts from its own pool (PHB p.59).</summary>
    private static void TestClericSorcererPools()
    {
        CharacterController c = null;
        try
        {
            c = CreateCaster("Cleric3Sorcerer2", new[] { ("Cleric", 3), ("Sorcerer", 2) }, wis: 14, intelligence: 10, cha: 14,
                known: new List<string> { SpellNames.MAGIC_MISSILE }, spontaneous: SpontaneousCastingType.Cure, alignment: Alignment.NeutralGood);
            SpellcastingComponent sc = c.Spellcasting;
            Assert(sc != null && sc.HasPreparedSlots && sc.IsSpontaneousCaster && sc.SpontaneousClasses.Count == 1
                   && sc.SpontaneousClasses[0].CasterClassName == "Sorcerer",
                "Cleric 3/Sorcerer 2 has cleric slots and one spontaneous class, the sorcerer");
            if (sc == null || sc.SpontaneousData == null)
                return;
            SpellData bless = Spell(SpellNames.BLESS);
            SpellData missile = Spell(SpellNames.MAGIC_MISSILE);
            Assert(PrepareIn(sc, "Cleric", 1, SpellNames.BLESS), "Bless is prepared in a cleric 1st-level slot");
            Assert(sc.SpontaneousData.IsSpellKnown(SpellNames.MAGIC_MISSILE, 1) && sc.SpontaneousData.GetSlotsRemaining(1) > 0,
                "The sorcerer knows Magic Missile with a 1st-level spell per day left");

            Assert(sc.CastingClassFor(bless) == "Cleric" && sc.CastingClassFor(missile) == "Sorcerer",
                "The casting class is chosen by the spell: Bless as a cleric, Magic Missile as a sorcerer (SPL-159)",
                $"got {sc.CastingClassFor(bless)} and {sc.CastingClassFor(missile)}");
            Assert(CastSource.SlotKindFor(sc, bless) == CastSourceKind.PreparedSlot && CastSource.SlotKindFor(sc, missile) == CastSourceKind.SpontaneousSlot,
                "Bless is a prepared-slot cast, Magic Missile a spontaneous one (PHB p.88, p.98: the source decides)");
            Assert(sc.GetCastablePreparedSpells().Any(s => s != null && s.SpellId == SpellNames.BLESS)
                   && sc.GetCastablePreparedSpells().Any(s => s != null && s.SpellId == SpellNames.MAGIC_MISSILE)
                   && sc.CanCast(bless) && sc.CanCast(missile),
                "The castable list and CanCast offer both classes' spells");

            Assert(sc.CastingClassFor(missile, null, "Cleric") == null && !sc.CastSpellFromSlot(missile, "Cleric"),
                "Magic Missile cannot be cast as a cleric: the named class refuses and nothing is spent");

            int clericBefore = UnusedSlots(sc, "Cleric", 1);
            int sorcBefore = sc.SpontaneousData.GetSlotsRemaining(1);
            bool castMissile = sc.CastSpellFromSlot(missile);
            Assert(castMissile && sc.SpontaneousData.GetSlotsRemaining(1) == sorcBefore - 1 && UnusedSlots(sc, "Cleric", 1) == clericBefore,
                "Magic Missile spends a sorcerer spell per day and no cleric slot",
                $"cast {castMissile}, sorcerer {sorcBefore}->{sc.SpontaneousData.GetSlotsRemaining(1)}, cleric {clericBefore}->{UnusedSlots(sc, "Cleric", 1)}");
            bool castBless = sc.CastSpellFromSlot(bless);
            Assert(castBless && UnusedSlots(sc, "Cleric", 1) == clericBefore - 1 && sc.SpontaneousData.GetSlotsRemaining(1) == sorcBefore - 1,
                "Bless spends a cleric slot and no sorcerer spell per day",
                $"cast {castBless}, cleric {clericBefore}->{UnusedSlots(sc, "Cleric", 1)}");

            // The cleric's conversion is unchanged by the sorcerer levels (PHB p.32).
            Assert(PrepareIn(sc, "Cleric", 1, SpellNames.BLESS) && sc.ConversionClassForSacrifice(bless) == "Cleric"
                   && sc.GetSpontaneousSpell(1, "Cleric") != null && sc.GetSpontaneousSpell(1, "Cleric").SpellId == SpellNames.CURE_LIGHT_WOUNDS,
                "The cleric still converts a prepared Bless into Cure Light Wounds");

            sc.RestoreAllSlots();
            Assert(sc.SpontaneousData.GetSlotsRemaining(1) == sc.SpontaneousData.GetMaxSlots(1) && UnusedSlots(sc, "Cleric", 1) == sc.SpellSlots.Count(s => s != null && s.Level == 1 && !s.IsDomainSlot && s.CasterClassName == "Cleric"),
                "A rest restores both the cleric slots and the sorcerer spells per day");
        }
        finally { Cleanup(c); }
    }

    /// <summary>Each class reads its own key ability (R3, PHB p.8, p.59): Charisma 10 keeps the sorcerer from 1st-level spells, not the cleric.</summary>
    private static void TestClericSorcererKeyAbility()
    {
        CharacterController c = null;
        try
        {
            c = CreateCaster("Cleric3Sorcerer2LowCha", new[] { ("Cleric", 3), ("Sorcerer", 2) }, wis: 14, intelligence: 10, cha: 10,
                known: new List<string> { SpellNames.MAGIC_MISSILE }, spontaneous: SpontaneousCastingType.Cure, alignment: Alignment.NeutralGood);
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpontaneousData == null)
            {
                Assert(false, "Cleric 3/Sorcerer 2 (Cha 10) has a sorcerer class");
                return;
            }
            SpellData bless = Spell(SpellNames.BLESS);
            SpellData missile = Spell(SpellNames.MAGIC_MISSILE);
            PrepareIn(sc, "Cleric", 1, SpellNames.BLESS);
            Assert(!sc.CanCast(missile) && sc.CastingClassFor(missile) == null,
                "With Charisma 10 the sorcerer cannot cast a 1st-level spell (PHB p.8: Cha 11 needed)");
            Assert(sc.CanCast(bless) && sc.CastingClassFor(bless) == "Cleric",
                "The cleric, with Wisdom 14, still casts Bless (its own key ability, PHB p.59)");
        }
        finally { Cleanup(c); }
    }

    /// <summary>A Bard 2/Sorcerer 2 (Cha 14): two spontaneous classes, each with its own spells (SPL-011).</summary>
    private static void TestBardSorcererTwoSpontaneousClasses()
    {
        CharacterController c = null;
        try
        {
            var byClass = new Dictionary<string, List<string>>
            {
                { "Sorcerer", new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.CHARM_PERSON } },
                { "Bard", new List<string> { SpellNames.CURE_LIGHT_WOUNDS, SpellNames.CHARM_PERSON } }
            };
            c = CreateCaster("Bard2Sorcerer2", new[] { ("Bard", 2), ("Sorcerer", 2) }, wis: 10, intelligence: 10, cha: 14, knownByClass: byClass);
            SpellcastingComponent sc = c.Spellcasting;
            Assert(sc != null && !sc.HasPreparedSlots && sc.SpontaneousClasses.Count == 2
                   && sc.GetSpontaneousData("Sorcerer") != null && sc.GetSpontaneousData("Bard") != null,
                "Bard 2/Sorcerer 2 has two spontaneous classes and no prepared slots");
            if (sc == null || sc.GetSpontaneousData("Sorcerer") == null || sc.GetSpontaneousData("Bard") == null)
                return;
            SpontaneousCastingData sor = sc.GetSpontaneousData("Sorcerer");
            SpontaneousCastingData brd = sc.GetSpontaneousData("Bard");
            SpellData missile = Spell(SpellNames.MAGIC_MISSILE);
            SpellData cure = Spell(SpellNames.CURE_LIGHT_WOUNDS);
            SpellData charm = Spell(SpellNames.CHARM_PERSON);

            Assert(sor.IsSpellKnown(SpellNames.MAGIC_MISSILE, 1) && !brd.IsSpellKnownAtAnyLevel(SpellNames.MAGIC_MISSILE)
                   && brd.IsSpellKnown(SpellNames.CURE_LIGHT_WOUNDS, 1) && !sor.IsSpellKnownAtAnyLevel(SpellNames.CURE_LIGHT_WOUNDS),
                "Each class knows its own list: Magic Missile the sorcerer, Cure Light Wounds the bard");
            Assert(sor.GetSlotsRemaining(1) > 0 && brd.GetSlotsRemaining(1) > 0,
                "Both classes have 1st-level spells per day (PHB p.54, p.28 with Cha 14)",
                $"sorcerer {sor.GetSlotsRemaining(1)}, bard {brd.GetSlotsRemaining(1)}");
            Assert(sc.CastingClassFor(missile) == "Sorcerer" && sc.CastingClassFor(cure) == "Bard",
                "Magic Missile is cast as a sorcerer, Cure Light Wounds as a bard (by the spell, not the class order)");
            Assert(CastSource.SlotKindFor(sc, cure) == CastSourceKind.SpontaneousSlot && sc.GetCastablePreparedSpells().Any(s => s != null && s.SpellId == SpellNames.CURE_LIGHT_WOUNDS),
                "The bard's Cure Light Wounds is a castable spontaneous spell (SPL-011: the bard's spells were lost)");

            int sorBefore = sor.GetSlotsRemaining(1), brdBefore = brd.GetSlotsRemaining(1);
            bool castCure = sc.CastSpellFromSlot(cure);
            Assert(castCure && brd.GetSlotsRemaining(1) == brdBefore - 1 && sor.GetSlotsRemaining(1) == sorBefore,
                "Cure Light Wounds spends a bard spell per day and no sorcerer one",
                $"cast {castCure}, bard {brdBefore}->{brd.GetSlotsRemaining(1)}, sorcerer {sorBefore}->{sor.GetSlotsRemaining(1)}");
            bool castMissile = sc.CastSpellFromSlot(missile);
            Assert(castMissile && sor.GetSlotsRemaining(1) == sorBefore - 1 && brd.GetSlotsRemaining(1) == brdBefore - 1,
                "Magic Missile spends a sorcerer spell per day and no bard one");

            // A spell both classes know: the class with more spells per day of its level left, then the other.
            string first = sc.CastingClassFor(charm);
            Assert(first == (sor.GetSlotsRemaining(1) >= brd.GetSlotsRemaining(1) ? "Sorcerer" : "Bard"),
                "Charm Person, known by both, is cast as the class with more 1st-level spells per day left", $"got {first}");
            Assert(brd.GetSlotsRemaining(1) == 0 && sc.CastingClassFor(charm, null, "Bard") == null && sc.CastingClassFor(charm) == "Sorcerer",
                "With the bard's 1st-level spell per day spent, Charm Person cannot be cast as a bard and goes to the sorcerer");

            // PHB p.100: Silent Spell cannot enhance a bard spell; the source's class says whether the cast is one.
            var asSorcerer = new CastSource { Kind = CastSourceKind.SpontaneousSlot, CastingClass = "Sorcerer" };
            var asBard = new CastSource { Kind = CastSourceKind.SpontaneousSlot, CastingClass = "Bard" };
            Assert(!MetamagicSystem.IsBardSpell(charm, c.Stats, asSorcerer) && MetamagicSystem.IsBardSpell(charm, c.Stats, asBard),
                "A Charm Person cast as a sorcerer is not a bard spell; cast as a bard it is (PHB p.100)");

            sc.RestoreAllSlots();
            Assert(sor.GetSlotsRemaining(1) == sor.GetMaxSlots(1) && brd.GetSlotsRemaining(1) == brd.GetMaxSlots(1),
                "A rest restores both classes' spells per day");
            Assert(sc.CastingClassFor(charm, null, "Bard") == "Bard" && sc.CastingClassFor(charm, null, "Sorcerer") == "Sorcerer",
                "Either class may be named for Charm Person (the PC menu's two entries)");
            while (sor.GetSlotsRemaining(1) > 0)
                sor.SpendSlot(1);
            Assert(sc.CastingClassFor(charm) == "Bard" && sc.CanCast(charm) && !sc.CanCast(missile),
                "With the sorcerer's 1st-level spells spent, Charm Person falls to the bard and Magic Missile is refused");
        }
        finally { Cleanup(c); }
    }

    /// <summary>A flat creation list for a Bard 2/Sorcerer 2 is split by the class lists, a shared spell learned once.</summary>
    private static void TestBardSorcererFlatList()
    {
        CharacterController c = null;
        try
        {
            c = CreateCaster("Bard2Sorcerer2Flat", new[] { ("Sorcerer", 2), ("Bard", 2) }, wis: 10, intelligence: 10, cha: 14,
                known: new List<string> { SpellNames.MAGIC_MISSILE, SpellNames.CURE_LIGHT_WOUNDS, SpellNames.CHARM_PERSON });
            SpellcastingComponent sc = c.Spellcasting;
            SpontaneousCastingData sor = sc != null ? sc.GetSpontaneousData("Sorcerer") : null;
            SpontaneousCastingData brd = sc != null ? sc.GetSpontaneousData("Bard") : null;
            if (sor == null || brd == null)
            {
                Assert(false, "Bard 2/Sorcerer 2 (flat list) has both spontaneous classes");
                return;
            }
            Assert(sor.IsSpellKnownAtAnyLevel(SpellNames.MAGIC_MISSILE) && brd.IsSpellKnownAtAnyLevel(SpellNames.CURE_LIGHT_WOUNDS)
                   && !brd.IsSpellKnownAtAnyLevel(SpellNames.MAGIC_MISSILE) && !sor.IsSpellKnownAtAnyLevel(SpellNames.CURE_LIGHT_WOUNDS),
                "A flat list gives each spell to the class whose list has it");
            Assert(sor.IsSpellKnownAtAnyLevel(SpellNames.CHARM_PERSON) != brd.IsSpellKnownAtAnyLevel(SpellNames.CHARM_PERSON),
                "Charm Person, on both lists, is learned by one class only");
        }
        finally { Cleanup(c); }
    }

    /// <summary>
    /// A Wizard 3/Sorcerer 1 (Int 14, Cha 14) with Magic Missile prepared and known: the prepared slot is cast first, as a
    /// PreparedSlot source; the sorcerer entry gives a SpontaneousSlot source (SPL-159).
    /// </summary>
    private static void TestWizardSorcererPreparedFirst()
    {
        CharacterController c = null;
        try
        {
            c = CreateCaster("Wizard3Sorcerer1", new[] { ("Wizard", 3), ("Sorcerer", 1) }, wis: 10, intelligence: 14, cha: 14,
                knownByClass: new Dictionary<string, List<string>> { { "Sorcerer", new List<string> { SpellNames.MAGIC_MISSILE } } });
            SpellcastingComponent sc = c.Spellcasting;
            SpontaneousCastingData sor = sc != null ? sc.GetSpontaneousData("Sorcerer") : null;
            if (sor == null || !sc.HasPreparedSlots)
            {
                Assert(false, "Wizard 3/Sorcerer 1 has wizard slots and the sorcerer class");
                return;
            }
            SpellData missile = Spell(SpellNames.MAGIC_MISSILE);
            Assert(PrepareIn(sc, "Wizard", 1, SpellNames.MAGIC_MISSILE) && sor.IsSpellKnown(SpellNames.MAGIC_MISSILE, 1),
                "Magic Missile is prepared in a wizard slot and known by the sorcerer");
            Assert(sc.CastingClassFor(missile) == "Wizard" && CastSource.SlotKindFor(sc, missile) == CastSourceKind.PreparedSlot,
                "By default the prepared wizard slot is cast, a PreparedSlot source (no full-round metamagic, Quicken allowed: PHB p.88, p.98)");
            Assert(CastSource.SlotKindFor(sc, missile, null, "Sorcerer") == CastSourceKind.SpontaneousSlot
                   && CastSource.ForSlot(sc, missile, null, "Sorcerer").CastingClass == "Sorcerer",
                "The sorcerer entry gives a SpontaneousSlot source cast as a sorcerer");
            int wizBefore = UnusedSlots(sc, "Wizard", 1);
            int sorBefore = sor.GetSlotsRemaining(1);
            bool asSorcerer = sc.CastSpellFromSlot(missile, "Sorcerer");
            Assert(asSorcerer && sor.GetSlotsRemaining(1) == sorBefore - 1 && UnusedSlots(sc, "Wizard", 1) == wizBefore,
                "Cast as a sorcerer, it spends the sorcerer spell per day and keeps the wizard slot");
            bool byDefault = sc.CastSpellFromSlot(missile);
            Assert(byDefault && UnusedSlots(sc, "Wizard", 1) == wizBefore - 1 && sor.GetSlotsRemaining(1) == sorBefore - 1,
                "Cast with no class named, it spends the prepared wizard slot");
        }
        finally { Cleanup(c); }
    }

    /// <summary>A druid 3 (Wis 14) converts a prepared spell into Summon Nature's Ally of its level (PHB p.35; SPL-108).</summary>
    private static void TestDruidConversion()
    {
        CharacterController c = null;
        try
        {
            c = CreateCaster("Druid3", new[] { ("Druid", 3) }, wis: 14, intelligence: 10, cha: 10);
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || !sc.HasPreparedSlots)
            {
                Assert(false, "Druid 3 has prepared slots");
                return;
            }
            Assert(sc.HasConversion("Druid") && !sc.HasConversion("Cleric"), "A druid converts; it has no cleric conversion");
            Assert(sc.GetSpontaneousSpell(1, "Druid")?.SpellId == SpellNames.SUMMON_NATURES_ALLY_1
                   && sc.GetSpontaneousSpell(2, "Druid")?.SpellId == SpellNames.SUMMON_NATURES_ALLY_2
                   && sc.GetSpontaneousSpell(0, "Druid") == null,
                "Its conversion spells are Summon Nature's Ally I and II; there is no 0-level one");
            Assert(sc.ConversionClassOf(Spell(SpellNames.SUMMON_NATURES_ALLY_1)) == "Druid" && sc.ConversionClassOf(Spell(SpellNames.CURE_LIGHT_WOUNDS)) == null,
                "Summon Nature's Ally I is the druid's conversion spell; Cure Light Wounds is no druid conversion");

            SpellData cure = Spell(SpellNames.CURE_LIGHT_WOUNDS);
            Assert(PrepareIn(sc, "Druid", 1, SpellNames.CURE_LIGHT_WOUNDS) && PrepareIn(sc, "Druid", 0, SpellNames.LIGHT),
                "Cure Light Wounds and Light are prepared in druid slots");
            Assert(sc.ConversionClassForSacrifice(cure) == "Druid" && sc.CanConvertSpellToSpontaneous(cure, "Druid")
                   && sc.CanSpontaneousCast(1, null, "Druid"),
                "The prepared Cure Light Wounds converts, as the druid's (the Convert button's class)");
            Assert(!sc.CanConvertSpellToSpontaneous(Spell(SpellNames.LIGHT), "Druid") && sc.ConversionClassForSacrifice(Spell(SpellNames.LIGHT)) == null,
                "An orison never converts (no 0-level summon nature's ally)");

            int before = UnusedSlots(sc, "Druid", 1);
            bool spent = sc.SpontaneousCastFromSpecificSpell(SpellNames.CURE_LIGHT_WOUNDS, 1, "Druid");
            Assert(spent && UnusedSlots(sc, "Druid", 1) == before - 1,
                "The conversion gives up exactly one 1st-level druid slot", $"spent {spent}, {before}->{UnusedSlots(sc, "Druid", 1)}");
        }
        finally { Cleanup(c); }
    }

    /// <summary>
    /// The AI's conversion candidates (AiConversionPlanner): a druid's Summon Nature's Ally I only when no prepared slot
    /// holds it (the AI casts the prepared spell first); a Cleric/Sorcerer's cure conversion as before.
    /// </summary>
    private static void TestAiConversionCandidates()
    {
        CharacterController druid = null, cleric = null;
        try
        {
            druid = CreateCaster("Druid3Ai", new[] { ("Druid", 3) }, wis: 14, intelligence: 10, cha: 10);
            SpellcastingComponent sc = druid.Spellcasting;
            if (sc == null || !sc.HasPreparedSlots)
            {
                Assert(false, "Druid 3 (AI) has prepared slots");
                return;
            }
            PrepareIn(sc, "Druid", 1, SpellNames.CURE_LIGHT_WOUNDS);
            SpendAllBut(sc, ("Druid", SpellNames.CURE_LIGHT_WOUNDS));
            List<SpellData> candidates = AiConversionPlanner.Candidates(druid, sc.GetCastablePreparedSpells());
            SpellData sna = candidates.FirstOrDefault(s => s != null && s.SpellId == SpellNames.SUMMON_NATURES_ALLY_1);
            Assert(sna != null && sna.AiConversionLevel == 1 && sna.AiConversionSacrificeId == SpellNames.CURE_LIGHT_WOUNDS,
                "With only Cure Light Wounds prepared, the AI may convert it into Summon Nature's Ally I",
                $"candidates: {string.Join(",", candidates.Select(s => s.SpellId))}");
            Assert(SpellCastRequest.AiSourceFor(druid, sna) is CastSource src && src.Kind == CastSourceKind.SpontaneousConversion && src.CastingClass == "Druid",
                "The AI's source for it is the druid's conversion, as the Convert button's");

            sc.RestoreAllSlots();
            PrepareIn(sc, "Druid", 1, SpellNames.SUMMON_NATURES_ALLY_1);
            PrepareIn(sc, "Druid", 1, SpellNames.CURE_LIGHT_WOUNDS);
            SpendAllBut(sc, ("Druid", SpellNames.SUMMON_NATURES_ALLY_1), ("Druid", SpellNames.CURE_LIGHT_WOUNDS));
            List<SpellData> castable = sc.GetCastablePreparedSpells();
            Assert(castable.Any(s => s != null && s.SpellId == SpellNames.SUMMON_NATURES_ALLY_1)
                   && !AiConversionPlanner.Candidates(druid, castable).Any(s => s != null && s.SpellId == SpellNames.SUMMON_NATURES_ALLY_1),
                "With Summon Nature's Ally I prepared, the AI casts the prepared slot: no conversion candidate for it");

            cleric = CreateCaster("Cleric3Sorcerer2Ai", new[] { ("Cleric", 3), ("Sorcerer", 2) }, wis: 14, intelligence: 10, cha: 14,
                known: new List<string> { SpellNames.MAGIC_MISSILE }, spontaneous: SpontaneousCastingType.Cure, alignment: Alignment.NeutralGood);
            SpellcastingComponent csc = cleric.Spellcasting;
            if (csc == null)
                return;
            PrepareIn(csc, "Cleric", 1, SpellNames.BLESS);
            SpendAllBut(csc, ("Cleric", SpellNames.BLESS)); // no cure spell prepared, so the conversion is a candidate
            List<SpellData> clericCandidates = AiConversionPlanner.Candidates(cleric, csc.GetCastablePreparedSpells());
            Assert(clericCandidates.Any(s => s != null && s.SpellId == SpellNames.CURE_LIGHT_WOUNDS && s.AiConversionLevel == 1)
                   && !clericCandidates.Any(s => s != null && SpontaneousCastingHelper.GetSummonNaturesAllyLevel(s.SpellId) >= 1),
                "A Cleric/Sorcerer's candidates are its cure conversions, never a summon nature's ally");
        }
        finally
        {
            Cleanup(druid);
            Cleanup(cleric);
        }
    }

    /// <summary>
    /// The caster level of a request follows the class its source names, before any spend (PHB p.59: the spell's effect
    /// is based on the level of the class it is cast as; batch 15 step 7 review).
    /// </summary>
    private static void TestCasterLevelByRequestClass()
    {
        CharacterController wiz = null, bard = null;
        try
        {
            wiz = CreateCaster("Wizard3Sorcerer1Cl", new[] { ("Wizard", 3), ("Sorcerer", 1) }, wis: 10, intelligence: 14, cha: 14,
                knownByClass: new Dictionary<string, List<string>> { { "Sorcerer", new List<string> { SpellNames.MAGIC_MISSILE } } });
            SpellcastingComponent sc = wiz.Spellcasting;
            SpellData missile = Spell(SpellNames.MAGIC_MISSILE);
            if (sc == null || !PrepareIn(sc, "Wizard", 1, SpellNames.MAGIC_MISSILE))
            {
                Assert(false, "Wizard 3/Sorcerer 1 prepares Magic Missile");
                return;
            }
            var asSorcerer = new SpellCastRequest { Caster = wiz, Spell = missile, Source = CastSource.ForSlot(sc, missile, null, "Sorcerer") };
            var byDefault = new SpellCastRequest { Caster = wiz, Spell = missile, Source = CastSource.ForSlot(sc, missile) };
            Assert(CasterLevelRules.For(asSorcerer) == 1 && CasterLevelRules.For(byDefault) == 3,
                "Wizard 3/Sorcerer 1: Magic Missile cast as a sorcerer is caster level 1 before the spend; the default (wizard slot) 3",
                $"sorcerer {CasterLevelRules.For(asSorcerer)}, default {CasterLevelRules.For(byDefault)}");

            var byClass = new Dictionary<string, List<string>>
            {
                { "Sorcerer", new List<string> { SpellNames.CHARM_PERSON } },
                { "Bard", new List<string> { SpellNames.CHARM_PERSON } }
            };
            bard = CreateCaster("Bard4Sorcerer2Cl", new[] { ("Bard", 4), ("Sorcerer", 2) }, wis: 10, intelligence: 10, cha: 14, knownByClass: byClass);
            SpellcastingComponent bsc = bard.Spellcasting;
            SpellData charm = Spell(SpellNames.CHARM_PERSON);
            if (bsc == null || bsc.GetSpontaneousData("Sorcerer") == null)
            {
                Assert(false, "Bard 4/Sorcerer 2 has the sorcerer class");
                return;
            }
            var charmSorc = new SpellCastRequest { Caster = bard, Spell = charm, Source = CastSource.ForSlot(bsc, charm, null, "Sorcerer") };
            var charmBard = new SpellCastRequest { Caster = bard, Spell = charm, Source = CastSource.ForSlot(bsc, charm, null, "Bard") };
            Assert(CasterLevelRules.For(charmSorc) == 2 && CasterLevelRules.RangeSquares(charmSorc) == charm.GetRangeSquaresForCasterLevel(2)
                   && CasterLevelRules.For(charmBard) == 4 && CasterLevelRules.RangeSquares(charmBard) == charm.GetRangeSquaresForCasterLevel(4),
                "Bard 4/Sorcerer 2: Charm Person's range is measured at the casting class's caster level (sorcerer 2, bard 4)",
                $"sorcerer CL {CasterLevelRules.For(charmSorc)} range {CasterLevelRules.RangeSquares(charmSorc)}, bard CL {CasterLevelRules.For(charmBard)} range {CasterLevelRules.RangeSquares(charmBard)}");
        }
        finally
        {
            Cleanup(wiz);
            Cleanup(bard);
        }
    }

    /// <summary>
    /// A druid 5 in an animal form without Natural Spell cannot convert into Summon Nature's Ally (V, S, DF; PHB p.37), and
    /// the AI gets no such candidate; with Natural Spell she can (batch 15 step 7 review).
    /// </summary>
    private static void TestWildShapedDruidConversion()
    {
        CharacterController druid = null;
        try
        {
            druid = CreateCaster("Druid5Shaped", new[] { ("Druid", 5) }, wis: 14, intelligence: 10, cha: 10);
            SpellcastingComponent sc = druid.Spellcasting;
            SpellData cure = Spell(SpellNames.CURE_LIGHT_WOUNDS);
            if (sc == null || !PrepareIn(sc, "Druid", 1, SpellNames.CURE_LIGHT_WOUNDS))
            {
                Assert(false, "Druid 5 prepares Cure Light Wounds");
                return;
            }
            SpendAllBut(sc, ("Druid", SpellNames.CURE_LIGHT_WOUNDS));
            Assert(sc.CanConvertSpellToSpontaneous(cure, "Druid") && sc.CanSpontaneousCast(1, null, "Druid"),
                "In her own form the druid converts Cure Light Wounds");

            druid.Stats.ActiveWildShape = new WildShapeState { FormId = "test_form", FormName = "Test form" };
            druid.Stats.Feats.Remove("Natural Spell");
            bool candidate = AiConversionPlanner.Candidates(druid, sc.GetCastablePreparedSpells())
                .Any(s => s != null && s.SpellId == SpellNames.SUMMON_NATURES_ALLY_1);
            Assert(!sc.CanConvertSpellToSpontaneous(cure, "Druid") && !sc.CanSpontaneousCast(1, null, "Druid") && !candidate,
                "Wild-shaped without Natural Spell: no conversion and no AI candidate (PHB p.37)");

            druid.Stats.Feats.Add("Natural Spell");
            candidate = AiConversionPlanner.Candidates(druid, sc.GetCastablePreparedSpells())
                .Any(s => s != null && s.SpellId == SpellNames.SUMMON_NATURES_ALLY_1);
            Assert(sc.CanConvertSpellToSpontaneous(cure, "Druid") && sc.CanSpontaneousCast(1, null, "Druid") && candidate,
                "Wild-shaped with Natural Spell: the conversion and the AI candidate are back");
            druid.Stats.Feats.Remove("Natural Spell");
            druid.Stats.ActiveWildShape = null;
        }
        finally { Cleanup(druid); }
    }

    /// <summary>
    /// A Cleric 3/Bard 2 whose bard knows Cure Light Wounds still gets the cleric's Cure Light Wounds conversion candidate:
    /// only a prepared slot holding the spell suppresses it (batch 15 step 7 review).
    /// </summary>
    private static void TestBardClericConversionNotSuppressed()
    {
        CharacterController c = null;
        try
        {
            c = CreateCaster("Cleric3Bard2Ai", new[] { ("Cleric", 3), ("Bard", 2) }, wis: 14, intelligence: 10, cha: 14,
                knownByClass: new Dictionary<string, List<string>> { { "Bard", new List<string> { SpellNames.CURE_LIGHT_WOUNDS } } },
                spontaneous: SpontaneousCastingType.Cure, alignment: Alignment.NeutralGood);
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.GetSpontaneousData("Bard") == null || !PrepareIn(sc, "Cleric", 1, SpellNames.BLESS))
            {
                Assert(false, "Cleric 3/Bard 2 has the bard class and prepares Bless");
                return;
            }
            SpendAllBut(sc, ("Cleric", SpellNames.BLESS));
            List<SpellData> castable = sc.GetCastablePreparedSpells();
            List<SpellData> candidates = AiConversionPlanner.Candidates(c, castable);
            Assert(castable.Any(s => s != null && s.SpellId == SpellNames.CURE_LIGHT_WOUNDS)
                   && candidates.Any(s => s != null && s.SpellId == SpellNames.CURE_LIGHT_WOUNDS && s.AiConversionLevel == 1),
                "The bard's known Cure Light Wounds does not remove the cleric's conversion candidate",
                $"candidates: {string.Join(",", candidates.Select(s => s.SpellId))}");
        }
        finally { Cleanup(c); }
    }

    /// <summary>
    /// An AI metamagic candidate casts as the class it was tested as (SpellData.AiCastingClass): a Wizard 3/Sorcerer 1's
    /// sorcerer candidate of Magic Missile is a sorcerer SpontaneousSlot source though a wizard slot holds the spell, and a
    /// Quickened option is refused on that source while the plain spell's wizard source would allow it (PHB p.98; batch
    /// 15 step 7 review).
    /// </summary>
    private static void TestMetamagicCandidateCarriesClass()
    {
        CharacterController c = null;
        try
        {
            c = CreateCaster("Wizard3Sorcerer1Mm", new[] { ("Wizard", 3), ("Sorcerer", 1) }, wis: 10, intelligence: 14, cha: 14,
                knownByClass: new Dictionary<string, List<string>> { { "Sorcerer", new List<string> { SpellNames.MAGIC_MISSILE } } });
            SpellcastingComponent sc = c.Spellcasting;
            SpellData missile = Spell(SpellNames.MAGIC_MISSILE);
            if (sc == null || !PrepareIn(sc, "Wizard", 1, SpellNames.MAGIC_MISSILE))
            {
                Assert(false, "Wizard 3/Sorcerer 1 prepares Magic Missile (metamagic)");
                return;
            }
            c.Stats.Feats.Add("Quicken Spell");
            c.Stats.Feats.Add("Extend Spell");
            var quicken = new MetamagicData();
            quicken.AppliedMetamagic.Add(MetamagicFeatId.QuickenSpell);
            Assert(MetamagicSystem.ValidateMetamagicApplication(missile, quicken, c.Stats, SpellCastRequest.AiSourceFor(c, missile)) == null
                   && MetamagicSystem.ValidateMetamagicApplication(missile, quicken, c.Stats, CastSource.ForSlot(sc, missile, quicken, "Sorcerer")) != null,
                "Quicken is allowed on the wizard's prepared source and refused on the sorcerer's spontaneous one (PHB p.98)");

            var extend = new MetamagicData();
            extend.AppliedMetamagic.Add(MetamagicFeatId.ExtendSpell);
            SpellData candidate = AiMetamagicPlanner.CandidateFor(missile, extend, 1, "Sorcerer");
            CastSource src = SpellCastRequest.AiSourceFor(c, candidate);
            Assert(candidate != missile && candidate.AiCastingClass == "Sorcerer" && src.CastingClass == "Sorcerer"
                   && src.Kind == CastSourceKind.SpontaneousSlot && missile.AiCastingClass == null && candidate.Clone().AiCastingClass == null,
                "A sorcerer candidate casts as the sorcerer (a SpontaneousSlot source); the template is untouched and a clone drops the class",
                $"class {src.CastingClass}, kind {src.Kind}");
        }
        finally { Cleanup(c); }
    }
}
}
