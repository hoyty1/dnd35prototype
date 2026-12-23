using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Character
{
/// <summary>
/// Tests for D&D 3.5 proficiency penalties and armor check penalty (ACP) skill handling.
/// Run by calling ProficiencyAndAcpTests.RunAll() from any MonoBehaviour.
/// </summary>
public static class ProficiencyAndAcpTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== PROFICIENCY & ACP TESTS ======");

        RaceDatabase.Init();
        ItemDatabase.Init();

        TestWeaponProficiencyPenalty();
        TestClassWeaponListsAndCopies();
        TestCopiesKeepTheirKind();
        TestElfWeaponCopies();
        TestArmorProficiencyPenalty();
        TestShieldProficiencyPenalty();
        TestSkillAcpWithNonProficientShield();
        TestSwimDoublesFinalAcp();
        TestEscapeArtistReceivesAcp();
        TestNonAcpSkillUnaffected();
        TestMaxDexLimitedByArmorOnly();
        TestShieldDoesNotCapDexWhenUnarmored();
        TestWeaponProficiencyLookupByName();
        TestPhbPaladinAndRangerLists();
        FeatDefinitions.Init();
        TestWeaponProficiencyFeats();
        TestWarDomainProficiencyFeat();
        TestArmorAndShieldProficiencyFeats();
        TestProficiencyFeatPrerequisites();
        TestProficiencyFeatPicker();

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

    /// <summary>PHB p.44: paladins have shields except tower shields; p.47: rangers have light armor and shields except tower shields.</summary>
    private static void TestPhbPaladinAndRangerLists()
    {
        var paladin = MakeChar("Paladin");
        Assert(paladin.HasShieldProficiency() && !paladin.HasTowerShieldProficiency(),
            "Paladin is proficient with shields but not tower shields (PHB p.44)");
        Assert(paladin.HasHeavyArmorProficiency(), "Paladin is proficient with all armor (PHB p.44)");

        var ranger = MakeChar("Ranger");
        Assert(ranger.HasLightArmorProficiency() && !ranger.HasMediumArmorProficiency() && !ranger.HasHeavyArmorProficiency(),
            "Ranger is proficient with light armor only (PHB p.47)");
        Assert(ranger.HasShieldProficiency() && !ranger.HasTowerShieldProficiency(),
            "Ranger is proficient with shields but not tower shields (PHB p.47)");

        var towerShield = ItemDatabase.GetItem(ItemIDs.TOWER_SHIELD);
        paladin.EquippedShieldItem = towerShield;
        Assert(towerShield != null && paladin.GetArmorNonProficiencyAttackPenalty() < 0,
            "Paladin with a tower shield takes its attack penalty (PHB p.44)",
            "penalty " + paladin.GetArmorNonProficiencyAttackPenalty());

        var breastplate = ItemDatabase.GetItem(ItemIDs.BREASTPLATE);
        Assert(breastplate != null && !ranger.IsProficientWithArmor(breastplate),
            "Ranger is not proficient with a breastplate (medium armor, PHB p.47)");
    }

    // ---- Proficiency feats (combat basics step 5, CHR-022; PHB p.89-102) ----

    /// <summary>
    /// Simple Weapon Proficiency gives every simple weapon (PHB p.100); Martial and Exotic Weapon Proficiency name one
    /// weapon of their kind each (PHB p.97, p.94), a masterwork or +1 copy of it included; a martial feat naming an exotic
    /// weapon gives nothing.
    /// </summary>
    private static void TestWeaponProficiencyFeats()
    {
        var spear = ItemDatabase.GetItem(ItemIDs.SPEAR);
        var longsword = ItemDatabase.GetItem(ItemIDs.LONGSWORD);
        var battleaxe = ItemDatabase.GetItem(ItemIDs.BATTLEAXE);
        var chain = ItemDatabase.GetItem(ItemIDs.SPIKED_CHAIN);
        var whip = ItemDatabase.GetItem(ItemIDs.WHIP);

        var wizard = MakeChar("Wizard");
        Assert(wizard.GetWeaponNonProficiencyPenalty(spear) == -4, "Wizard: a spear is not on the wizard's list (-4, PHB p.57)");
        wizard.AddFeat(FeatDefinitions.SimpleWeaponProficiency);
        Assert(wizard.HasSimpleWeaponProficiency() && wizard.GetWeaponNonProficiencyPenalty(spear) == 0,
            "Wizard with Simple Weapon Proficiency: the spear at no penalty (PHB p.100)");
        Assert(wizard.GetWeaponNonProficiencyPenalty(longsword) == -4, "Simple Weapon Proficiency gives no martial weapon");

        wizard.AddFeat("Martial Weapon Proficiency (longsword)");
        Assert(wizard.GetWeaponNonProficiencyPenalty(longsword) == 0 && wizard.GetWeaponNonProficiencyPenalty(battleaxe) == -4,
            "Martial Weapon Proficiency (longsword): the longsword only, not the battleaxe (PHB p.97)");
        Assert(!wizard.HasMartialWeaponProficiency(), "Martial Weapon Proficiency is not proficiency with all martial weapons");
        var magicSword = ItemDatabase.CloneItem(ItemID.WeaponLongsword);
        magicSword.Name = "+1 Longsword";
        magicSword.Id = "longsword_plus1_test";
        Assert(wizard.IsProficientWithWeapon(magicSword), "Martial Weapon Proficiency (longsword) covers a +1 longsword");
        wizard.AddFeat("Martial Weapon Proficiency (spiked chain)");
        Assert(!wizard.IsProficientWithWeapon(chain), "A martial feat naming an exotic weapon gives nothing (PHB p.97)");

        var fighter = MakeChar("Fighter");
        Assert(fighter.GetWeaponNonProficiencyPenalty(chain) == -4, "Fighter: the spiked chain is exotic (-4, PHB p.37)");
        fighter.AddFeat("Exotic Weapon Proficiency (spiked chain)");
        Assert(fighter.GetWeaponNonProficiencyPenalty(chain) == 0 && fighter.GetWeaponNonProficiencyPenalty(whip) == -4,
            "Exotic Weapon Proficiency (spiked chain): the spiked chain only, not the whip (PHB p.94)");
        Assert(fighter.IsProficientWithWeaponByName("Spiked Chain"), "The by-name lookup (feat prerequisites) reads the feat too");

        // A shield bash is a martial weapon (PHB Table 7-5), named by its kind, wood or steel alike.
        var lightWooden = ItemDatabase.GetItem(ItemIDs.SHIELD_LIGHT_WOODEN);
        var lightSteel = ItemDatabase.GetItem(ItemIDs.SHIELD_LIGHT_STEEL);
        var heavySteel = ItemDatabase.GetItem(ItemIDs.SHIELD_HEAVY_STEEL);
        var heavySpiked = ItemDatabase.GetItem(ItemIDs.SHIELD_HEAVY_STEEL_SPIKED);
        var cleric = MakeChar("Cleric");
        Assert(cleric.GetWeaponNonProficiencyPenalty(lightSteel) == -4, "Cleric: a light shield bash is martial (-4, PHB p.32, Table 7-5)");
        cleric.AddFeat("Martial Weapon Proficiency (light shield)");
        Assert(cleric.GetWeaponNonProficiencyPenalty(lightSteel) == 0 && cleric.GetWeaponNonProficiencyPenalty(lightWooden) == 0
               && cleric.GetWeaponNonProficiencyPenalty(heavySteel) == -4,
            "Martial Weapon Proficiency (light shield): every light shield's bash, not a heavy shield's (PHB Table 7-5)");
        var druid = MakeChar("Druid");
        druid.AddFeat("Martial Weapon Proficiency (Shield, Heavy Steel (Spiked))");
        Assert(druid.GetWeaponNonProficiencyPenalty(heavySpiked) == 0,
            "An entry naming the item 'Shield, Heavy Steel (Spiked)' keeps its own parentheses and covers the spiked shield",
            "params: " + string.Join(", ", druid.GetFeatParameters(FeatDefinitions.MartialWeaponProficiency)));
    }

    /// <summary>
    /// Armor Proficiency (light, medium, heavy), Shield Proficiency and Tower Shield Proficiency take the armor check
    /// penalty off attack rolls and leave it, once, on the armor check skills (PHB p.89, p.100-101). The wearer's skill
    /// penalty before the feat is not asserted: the game doubles a nonproficient wearer's skill penalty, the CHR-153
    /// deviation (PHB p.89 and p.122 apply it once).
    /// </summary>
    private static void TestArmorAndShieldProficiencyFeats()
    {
        var wizard = MakeChar("Wizard");
        var chainShirt = ItemDatabase.GetItem(ItemIDs.CHAIN_SHIRT); // light, ACP -2
        wizard.EquippedArmorItem = chainShirt;
        int before = wizard.GetArmorNonProficiencyAttackPenalty();
        int climbBefore = wizard.GetArmorCheckPenaltyForSkill("Climb");
        wizard.AddFeat(FeatDefinitions.ArmorProficiencyLight);
        Assert(before == -2 && wizard.GetArmorNonProficiencyAttackPenalty() == 0,
            "Wizard with Armor Proficiency (light): no chain shirt penalty on attacks (PHB p.89)",
            "before " + before + ", after " + wizard.GetArmorNonProficiencyAttackPenalty());
        Assert(wizard.GetArmorCheckPenaltyForSkill("Climb") == -2,
            "Armor Proficiency (light): the chain shirt's check penalty on Climb is its own -2 (PHB p.89)",
            "before " + climbBefore + " (CHR-153 doubling), after " + wizard.GetArmorCheckPenaltyForSkill("Climb"));
        Assert(!wizard.HasMediumArmorProficiency(), "Armor Proficiency (light) gives no medium armor");

        var rogue = MakeChar("Rogue");
        var fullPlate = ItemDatabase.GetItem(ItemIDs.FULL_PLATE);
        var breastplate = ItemDatabase.GetItem(ItemIDs.BREASTPLATE);
        rogue.AddFeat(FeatDefinitions.ArmorProficiencyMedium);
        Assert(rogue.IsProficientWithArmor(breastplate) && !rogue.IsProficientWithArmor(fullPlate),
            "Rogue with Armor Proficiency (medium): a breastplate, not full plate (PHB p.89)");
        rogue.AddFeat(FeatDefinitions.ArmorProficiencyHeavy);
        rogue.EquippedArmorItem = fullPlate;
        Assert(rogue.GetArmorNonProficiencyAttackPenalty() == 0, "Rogue with Armor Proficiency (heavy): full plate at no attack penalty",
            "got " + rogue.GetArmorNonProficiencyAttackPenalty());

        var shieldRogue = MakeChar("Rogue");
        var heavySteel = ItemDatabase.GetItem(ItemIDs.SHIELD_HEAVY_STEEL);
        var tower = ItemDatabase.GetItem(ItemIDs.TOWER_SHIELD);
        shieldRogue.AddFeat(FeatDefinitions.ShieldProficiency);
        shieldRogue.EquippedShieldItem = heavySteel;
        Assert(shieldRogue.GetArmorNonProficiencyAttackPenalty() == 0 && shieldRogue.GetArmorCheckPenaltyForSkill("Climb") == -2,
            "Rogue with Shield Proficiency: a heavy steel shield at no attack penalty and its own -2 on Climb (PHB p.100)");
        shieldRogue.EquippedShieldItem = tower;
        Assert(shieldRogue.GetArmorNonProficiencyAttackPenalty() == -10, "Shield Proficiency gives no tower shield (PHB p.101)",
            "got " + shieldRogue.GetArmorNonProficiencyAttackPenalty());
        shieldRogue.AddFeat(FeatDefinitions.TowerShieldProficiency);
        Assert(shieldRogue.GetArmorNonProficiencyAttackPenalty() == 0, "Rogue with Tower Shield Proficiency: the tower shield at no attack penalty",
            "got " + shieldRogue.GetArmorNonProficiencyAttackPenalty());
    }

    /// <summary>
    /// Prerequisites (PHB p.89, p.94, p.101): medium armor needs light, heavy needs light and medium, the tower shield needs
    /// shields, exotic weapons need base attack bonus +1. A class that has the proficiency "automatically has" the feat, so
    /// it meets the prerequisite.
    /// </summary>
    private static void TestProficiencyFeatPrerequisites()
    {
        FeatDefinition medium = FeatDefinitions.GetFeat(FeatDefinitions.ArmorProficiencyMedium);
        FeatDefinition heavy = FeatDefinitions.GetFeat(FeatDefinitions.ArmorProficiencyHeavy);
        FeatDefinition towerFeat = FeatDefinitions.GetFeat(FeatDefinitions.TowerShieldProficiency);
        FeatDefinition exotic = FeatDefinitions.GetFeat(FeatDefinitions.ExoticWeaponProficiency);
        Assert(medium != null && heavy != null && towerFeat != null && exotic != null
               && FeatDefinitions.GetFeat(FeatDefinitions.ArmorProficiencyLight) != null
               && FeatDefinitions.GetFeat(FeatDefinitions.ShieldProficiency) != null
               && FeatDefinitions.GetFeat(FeatDefinitions.SimpleWeaponProficiency) != null
               && FeatDefinitions.GetFeat(FeatDefinitions.MartialWeaponProficiency) != null,
            "The eight proficiency feats are defined (PHB p.89-102)");
        if (medium == null || heavy == null || towerFeat == null || exotic == null)
            return;

        var wizard = MakeChar("Wizard");
        Assert(!medium.MeetsPrerequisites(wizard), "Wizard: Armor Proficiency (medium) needs light armor first (PHB p.89)");
        wizard.AddFeat(FeatDefinitions.ArmorProficiencyLight);
        Assert(medium.MeetsPrerequisites(wizard) && !heavy.MeetsPrerequisites(wizard),
            "Wizard with light armor: medium is open, heavy still needs medium (PHB p.89)");
        Assert(!towerFeat.MeetsPrerequisites(wizard), "Wizard: Tower Shield Proficiency needs Shield Proficiency (PHB p.101)");

        var ranger = MakeChar("Ranger");
        Assert(medium.MeetsPrerequisites(ranger) && towerFeat.MeetsPrerequisites(ranger),
            "Ranger: its class's light armor and shields meet the medium armor and tower shield prerequisites (PHB p.47)");

        var novice = new CharacterStats("Novice", 1, "Wizard", 10, 14, 12, 10, 14, 10, 0, 0, 0, 4, 1, 0, 6, 1, 4, "Human");
        novice.BaseAttackBonusOverride = 0;
        Assert(!exotic.MeetsPrerequisites(novice) && exotic.MeetsPrerequisites(MakeChar("Fighter")),
            "Exotic Weapon Proficiency needs base attack bonus +1 (PHB p.94)");
        Assert(exotic.IsFighterBonus, "Exotic Weapon Proficiency is a fighter bonus feat (PHB p.94)");

        Assert(FeatNameParser.TryParse(FeatDefinitions.ArmorProficiencyLight, out string n1, out string p1)
               && n1 == FeatDefinitions.ArmorProficiencyLight && string.IsNullOrEmpty(p1),
            "'Armor Proficiency (light)' is a whole defined feat name", n1 + " / " + p1);
        Assert(FeatNameParser.TryParse("Exotic Weapon Proficiency (repeating crossbow)", out string n2, out string p2)
               && n2 == FeatDefinitions.ExoticWeaponProficiency && p2 == "repeating crossbow",
            "'Exotic Weapon Proficiency (repeating crossbow)' -> the feat and its weapon", n2 + " / " + p2);
        Assert(FeatNameParser.TryParse("Weapon Focus (Composite Longbow (+2))", out string n3, out string p3)
               && n3 == "Weapon Focus" && p3 == "Composite Longbow (+2)",
            "A parameter keeps its own parentheses", n3 + " / " + p3);
    }

    /// <summary>
    /// The creation and level-up picker: Martial and Exotic Weapon Proficiency ask for a weapon of their kind not yet held;
    /// a proficiency the creature already has is not offered (PHB p.89-101: its class "need not select it"); Weapon Focus
    /// may name a weapon whose proficiency feat was picked in the same session (PHB p.87).
    /// </summary>
    private static void TestProficiencyFeatPicker()
    {
        Assert(FeatManager.RequiresFeatChoice(FeatDefinitions.GetFeat(FeatDefinitions.MartialWeaponProficiency))
               && FeatManager.RequiresFeatChoice(FeatDefinitions.GetFeat(FeatDefinitions.ExoticWeaponProficiency))
               && !FeatManager.RequiresFeatChoice(FeatDefinitions.GetFeat(FeatDefinitions.SimpleWeaponProficiency)),
            "Martial and Exotic Weapon Proficiency name a weapon; Simple Weapon Proficiency does not");

        var wizard = MakeChar("Wizard");
        var martial = FeatManager.GetFeatChoiceOptions(wizard, FeatDefinitions.MartialWeaponProficiency);
        Assert(martial.Contains("Longsword") && !martial.Contains("Dagger") && !martial.Contains("Spiked Chain"),
            "Wizard: Martial Weapon Proficiency offers martial weapons only", string.Join(", ", martial));
        Assert(martial.Contains("Light Shield") && martial.Contains("Heavy Spiked Shield") && !martial.Contains("Shield, Light Steel"),
            "Wizard: Martial Weapon Proficiency offers the shield bashes by kind (PHB Table 7-5)", string.Join(", ", martial));
        var clericOptions = FeatManager.GetFeatChoiceOptions(MakeChar("Cleric"), FeatDefinitions.MartialWeaponProficiency);
        Assert(clericOptions.Contains("Light Shield") && clericOptions.Contains("Heavy Shield"),
            "Cleric (shield-proficient, no martial weapons): the shield bashes are offered", string.Join(", ", clericOptions));
        wizard.AddFeat("Martial Weapon Proficiency (Longsword)");
        Assert(!FeatManager.GetFeatChoiceOptions(wizard, FeatDefinitions.MartialWeaponProficiency).Contains("Longsword"),
            "A martial weapon already named is not offered again");

        var fighter = MakeChar("Fighter");
        Assert(FeatManager.GetFeatChoiceOptions(fighter, FeatDefinitions.MartialWeaponProficiency).Count == 0,
            "Fighter: no martial weapon left to name (PHB p.97)");
        var exotic = FeatManager.GetFeatChoiceOptions(fighter, FeatDefinitions.ExoticWeaponProficiency);
        Assert(exotic.Contains("Spiked Chain") && exotic.Contains("Whip") && !exotic.Contains("Longsword"),
            "Fighter: Exotic Weapon Proficiency offers the exotic weapons", string.Join(", ", exotic));
        var session = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>
        {
            { FeatDefinitions.ExoticWeaponProficiency, new System.Collections.Generic.List<string> { "Spiked Chain" } }
        };
        Assert(!FeatManager.GetFeatChoiceOptions(fighter, FeatDefinitions.ExoticWeaponProficiency, session).Contains("Spiked Chain"),
            "A weapon picked in this session is not offered again");
        Assert(!FeatManager.GetFeatChoiceOptions(fighter, "Weapon Focus").Contains("Spiked Chain")
               && FeatManager.GetFeatChoiceOptions(fighter, "Weapon Focus", session).Contains("Spiked Chain"),
            "Weapon Focus names the spiked chain once its Exotic Weapon Proficiency is picked in the same session (PHB p.87)");

        var available = FeatDefinitions.GetAvailableFeats(fighter);
        Assert(!available.Exists(f => f.FeatName == FeatDefinitions.ArmorProficiencyHeavy || f.FeatName == FeatDefinitions.ShieldProficiency
                                      || f.FeatName == FeatDefinitions.TowerShieldProficiency || f.FeatName == FeatDefinitions.SimpleWeaponProficiency)
               && !available.Exists(f => f.FeatName == FeatDefinitions.MartialWeaponProficiency)
               && available.Exists(f => f.FeatName == FeatDefinitions.ExoticWeaponProficiency),
            "Fighter: the proficiencies it has (every martial weapon included) are not offered; Exotic Weapon Proficiency is");
        var wizardAvailable = FeatDefinitions.GetAvailableFeats(MakeChar("Wizard"));
        Assert(wizardAvailable.Exists(f => f.FeatName == FeatDefinitions.ArmorProficiencyLight)
               && wizardAvailable.Exists(f => f.FeatName == FeatDefinitions.SimpleWeaponProficiency)
               && !wizardAvailable.Exists(f => f.FeatName == FeatDefinitions.ArmorProficiencyMedium),
            "Wizard: light armor and simple weapons are offered, medium armor is not (its prerequisite)");
        Assert(FeatManager.AlreadyHasProficiencyOf(fighter, FeatDefinitions.ArmorProficiencyHeavy)
               && !FeatManager.AlreadyHasProficiencyOf(MakeChar("Wizard"), FeatDefinitions.ArmorProficiencyLight),
            "AlreadyHasProficiencyOf: the fighter has heavy armor, the wizard no light armor");
    }

    private static CharacterStats MakeChar(string className, string race = "Human")
    {
        // Use simple baseline level-3 stats for test construction.
        return new CharacterStats("Test", 3, className,
            14, 14, 14, 10, 10, 10,
            2, 0, 0,
            8, 1, 0,
            6, 1, 20,
            race);
    }

    private static void TestWeaponProficiencyPenalty()
    {
        var fighter = MakeChar("Fighter");
        var wizard = MakeChar("Wizard");
        var longsword = ItemDatabase.Get(ItemIDs.LONGSWORD);

        int fighterPenalty = fighter.GetWeaponNonProficiencyPenalty(longsword);
        int wizardPenalty = wizard.GetWeaponNonProficiencyPenalty(longsword);

        Assert(fighterPenalty == 0, "Fighter proficient with longsword has no penalty", $"got {fighterPenalty}");
        Assert(wizardPenalty == -4, "Wizard non-proficient with longsword gets -4", $"got {wizardPenalty}");
    }

    /// <summary>Class weapon lists of the PHB, and masterwork, special-material, magic and composite copies of a listed weapon.</summary>
    private static void TestClassWeaponListsAndCopies()
    {
        ItemData Item(string id) => ItemDatabase.GetItem(id);
        var sorcerer = MakeChar("Sorcerer");
        Assert(sorcerer.IsProficientWithWeapon(Item(ItemIDs.SHORTSPEAR)) && sorcerer.IsProficientWithWeapon(Item(ItemIDs.MACE_HEAVY))
               && !sorcerer.IsProficientWithWeapon(Item(ItemIDs.LONGSWORD)),
            "Sorcerer: all simple weapons, no martial ones (PHB p.54)");

        var wizard = MakeChar("Wizard");
        foreach (string id in new[] { "dagger_plus1", "silver_dagger", "mw_silver_dagger", "cold_iron_dagger", "adamantine_dagger" })
            Assert(Item(id) != null && wizard.IsProficientWithWeapon(Item(id)), $"Wizard: a {id} is a dagger (PHB p.57, p.122)");
        Assert(Item("silver_longsword") != null && !wizard.IsProficientWithWeapon(Item("silver_longsword")), "Wizard: a silver longsword is still a longsword");

        var rogue = MakeChar("Rogue");
        Assert(rogue.IsProficientWithWeapon(Item(ItemIDs.COMPOSITE_SHORTBOW)) && rogue.IsProficientWithWeapon(Item(ItemIDs.COMPOSITE_SHORTBOW_2))
               && !rogue.IsProficientWithWeapon(Item(ItemIDs.COMPOSITE_LONGBOW)),
            "Rogue: the shortbow covers the composite shortbow of any strength rating, not the composite longbow (PHB p.50, p.121)");
        var bard = MakeChar("Bard");
        foreach (string id in new[] { "rapier_plus1", "mw_rapier", "short_sword_plus2", "composite_shortbow_1_plus1", "mw_composite_shortbow_2" })
            Assert(Item(id) != null && bard.IsProficientWithWeapon(Item(id)) && rogue.IsProficientWithWeapon(Item(id)),
                $"Bard and rogue: a {id} is a weapon of their lists (PHB p.28, p.50)");

        // A copy whose id says nothing of its base (random loot, an unregistered enchantment) keeps its kind too.
        Assert(rogue.GetWeaponNonProficiencyPenalty(Looted(ItemIDs.RAPIER)) == 0 && wizard.GetWeaponNonProficiencyPenalty(Looted("mw_crossbow_light")) == 0
               && wizard.GetWeaponNonProficiencyPenalty(Looted(ItemIDs.LONGSWORD)) == -4,
            "Looted copies: a rapier for the rogue and a light crossbow for the wizard at no penalty, a longsword at -4 for the wizard");
        Assert(Item("longsword_plus1_holy") != null && bard.IsProficientWithWeapon(Item("longsword_plus1_holy")),
            "Bard: a +1 holy longsword is a longsword");
    }

    /// <summary>A magic copy under an id and a name of its own, as the loot generator and the named items make them.</summary>
    private static ItemData Looted(string baseId)
    {
#pragma warning disable CS0618 // string ids: material copies have no ItemID
        ItemData item = ItemDatabase.CloneItem(baseId);
#pragma warning restore CS0618
        item.Id = "loot_test_" + baseId + "_1_1234";
        item.Name = "Test Heirloom";
        item.EnhancementBonus = 1;
        return item;
    }

    /// <summary>
    /// Every registered copy of a weapon names its plain item as its kind (ItemData.KindId), so no factory can bring back
    /// the -4 with a copy; clones and builder copies keep it, a plain item is its own kind.
    /// </summary>
    private static void TestCopiesKeepTheirKind()
    {
        var wrong = new System.Collections.Generic.List<string>();
        int copies = 0;
        foreach (ItemData item in ItemDatabase.AllItems)
        {
            if (item == null || item.Type != ItemType.Weapon)
                continue;
            if (item.EnhancementBonus <= 0 && !item.IsMasterwork && item.Enchantment == null && item.Material == null)
                continue;
            copies++;
            ItemData plain = ItemDatabase.GetItem(item.KindId);
            if (item.KindId == item.Id || plain == null || plain.KindId != plain.Id || plain.Proficiency != item.Proficiency
                || plain.IsMasterwork || plain.EnhancementBonus > 0)
                wrong.Add(item.Id + " -> " + item.KindId);
        }
        Assert(copies > 100 && wrong.Count == 0, "Every magic, masterwork and special-material weapon names its plain weapon as its kind",
            copies + " copies; wrong: " + string.Join(", ", wrong));

        ItemData copy = Looted("mw_silver_dagger");
        ItemData built = ItemBuilder.Weapon("test_built_dagger").FromBase("dagger_plus1").Named("Test Blade").Build();
        Assert(ItemDatabase.GetItem(ItemIDs.DAGGER).KindId == ItemIDs.DAGGER && copy.KindId == ItemIDs.DAGGER && built.KindId == ItemIDs.DAGGER,
            "A dagger, a clone of a masterwork silver dagger and a builder copy of a +1 dagger are all daggers",
            copy.KindId + ", " + built.KindId);
    }

    /// <summary>
    /// PHB p.16: an elf of any class is proficient with the longsword, rapier, longbow and shortbow, composite bows
    /// included; CHR-135: the copies and the composite bows too.
    /// </summary>
    private static void TestElfWeaponCopies()
    {
        ItemData Item(string id) => ItemDatabase.GetItem(id);
        var elf = MakeChar("Wizard", "Elf");
        foreach (string id in new[] { ItemIDs.LONGSWORD, "longsword_plus1", "longsword_plus1_holy", "mw_rapier", "longbow_plus2",
                     ItemIDs.COMPOSITE_LONGBOW, ItemIDs.COMPOSITE_LONGBOW_2, "mw_composite_longbow_2", ItemIDs.COMPOSITE_SHORTBOW,
                     "composite_shortbow_1_plus1" })
            Assert(Item(id) != null && elf.GetWeaponNonProficiencyPenalty(Item(id)) == 0, $"Elf wizard: a {id} at no penalty (PHB p.16)");
        Assert(elf.GetWeaponNonProficiencyPenalty(Item(ItemIDs.GREATSWORD)) == -4 && MakeChar("Wizard").GetWeaponNonProficiencyPenalty(Item("longsword_plus1")) == -4,
            "The elf wizard's greatsword and the human wizard's +1 longsword stay at -4");
        FeatDefinitions.Init();
        Assert(!FeatManager.GetProficiencyChoiceOptions(elf, FeatDefinitions.MartialWeaponProficiency).Exists(o => o.Contains("bow")),
            "The feat picker offers the elf no bow it is already proficient with");
    }

    /// <summary>
    /// PHB p.189, p.97: the War domain gives Weapon Focus and, for a martial favored weapon, the Martial Weapon Proficiency
    /// feat, so both cover a +1 copy of it; a simple favored weapon needs no feat.
    /// </summary>
    private static void TestWarDomainProficiencyFeat()
    {
        System.Reflection.MethodInfo grant = typeof(GameManager).GetMethod("GrantWarDomainFeats",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        Assert(grant != null, "GameManager.GrantWarDomainFeats exists");
        if (grant == null)
            return;

        var cleric = MakeChar("Cleric");
        cleric.DeityId = "heironeous";
        grant.Invoke(null, new object[] { cleric });
        ItemData magicSword = ItemDatabase.GetItem("longsword_plus1");
        Assert(cleric.GetFeatParameters(FeatDefinitions.MartialWeaponProficiency).Contains("Longsword"),
            "War cleric of Heironeous: Martial Weapon Proficiency (Longsword) as a feat");
        Assert(cleric.GetWeaponNonProficiencyPenalty(magicSword) == 0 && FeatManager.GetWeaponFocusBonus(cleric, magicSword) == 1
               && cleric.GetWeaponNonProficiencyPenalty(ItemDatabase.GetItem(ItemIDs.BATTLEAXE)) == -4,
            "War cleric of Heironeous: a +1 longsword at no penalty and with Weapon Focus, a battleaxe at -4");

        var hextorite = MakeChar("Cleric");
        hextorite.DeityId = "hextor";
        grant.Invoke(null, new object[] { hextorite });
        Assert(hextorite.GetWeaponNonProficiencyPenalty(ItemDatabase.GetItem("mw_flail_heavy")) == 0, "War cleric of Hextor: a masterwork heavy flail at no penalty");

        var erythnul = MakeChar("Cleric");
        erythnul.DeityId = "erythnul";
        grant.Invoke(null, new object[] { erythnul });
        Assert(!erythnul.HasFeat(FeatDefinitions.MartialWeaponProficiency) && FeatManager.GetWeaponFocusBonus(erythnul, ItemDatabase.GetItem(ItemIDs.MORNINGSTAR)) == 1,
            "War cleric of Erythnul: the morningstar is simple, so Weapon Focus only");
    }

    private static void TestArmorProficiencyPenalty()
    {
        var fighter = MakeChar("Fighter");
        var rogue = MakeChar("Rogue");
        var fullPlate = ItemDatabase.Get(ItemIDs.FULL_PLATE);

        fighter.EquippedArmorItem = fullPlate;
        rogue.EquippedArmorItem = fullPlate;

        Assert(fighter.GetArmorNonProficiencyAttackPenalty() == 0,
            "Fighter proficient with heavy armor has no armor attack penalty");
        Assert(rogue.GetArmorNonProficiencyAttackPenalty() == -6,
            "Rogue non-proficient heavy armor applies ACP as attack penalty (-6)",
            $"got {rogue.GetArmorNonProficiencyAttackPenalty()}");
    }

    private static void TestShieldProficiencyPenalty()
    {
        var fighter = MakeChar("Fighter");
        var rogue = MakeChar("Rogue");
        var towerShield = ItemDatabase.Get(ItemIDs.TOWER_SHIELD);

        fighter.EquippedShieldItem = towerShield;
        rogue.EquippedShieldItem = towerShield;

        Assert(fighter.GetArmorNonProficiencyAttackPenalty() == 0,
            "Fighter has tower shield proficiency and gets no tower shield attack penalty",
            $"got {fighter.GetArmorNonProficiencyAttackPenalty()}");
        Assert(rogue.GetArmorNonProficiencyAttackPenalty() == -10,
            "Rogue lacks shield/tower shield proficiency and gets -10 penalty",
            $"got {rogue.GetArmorNonProficiencyAttackPenalty()}");
    }

    private static void TestSkillAcpWithNonProficientShield()
    {
        var rogue = MakeChar("Rogue");
        var heavySteelShield = ItemDatabase.Get(ItemIDs.SHIELD_HEAVY_STEEL); // ACP 2

        rogue.EquippedShieldItem = heavySteelShield;

        int climbPenalty = rogue.GetArmorCheckPenaltyForSkill("Climb");
        Assert(climbPenalty == -4,
            "Non-proficient shield doubles ACP for ACP skills (-2 -> -4)",
            $"got {climbPenalty}");
    }

    private static void TestSwimDoublesFinalAcp()
    {
        var rogue = MakeChar("Rogue");
        var heavySteelShield = ItemDatabase.Get(ItemIDs.SHIELD_HEAVY_STEEL); // ACP 2, doubled to 4 if non-proficient

        rogue.EquippedShieldItem = heavySteelShield;

        int swimPenalty = rogue.GetArmorCheckPenaltyForSkill("Swim");
        Assert(swimPenalty == -8,
            "Swim doubles the final ACP (non-proficient shield: -4 -> -8)",
            $"got {swimPenalty}");
    }

    private static void TestEscapeArtistReceivesAcp()
    {
        var fighter = MakeChar("Fighter");
        var chainShirt = ItemDatabase.Get(ItemIDs.CHAIN_SHIRT); // ACP 2

        fighter.EquippedArmorItem = chainShirt;

        int escapeArtistPenalty = fighter.GetArmorCheckPenaltyForSkill("Escape Artist");
        Assert(escapeArtistPenalty == -2,
            "Escape Artist is treated as an ACP-affected skill",
            $"got {escapeArtistPenalty}");
    }

    private static void TestMaxDexLimitedByArmorOnly()
    {
        var fighter = MakeChar("Fighter");
        fighter.DEX = 20; // +5

        var fullPlate = ItemDatabase.Get(ItemIDs.FULL_PLATE); // Max Dex +1
        var heavyShield = ItemDatabase.Get(ItemIDs.SHIELD_HEAVY_STEEL);

        var inv = new global::Inventory { OwnerStats = fighter, ArmorSlot = fullPlate, LeftHandSlot = heavyShield };
        inv.RecalculateStats();

        Assert(fighter.MaxDexBonus == 1,
            "Max Dex cap is sourced from armor (full plate +1)",
            $"got {fighter.MaxDexBonus}");

        Assert(fighter.ArmorClass == 21,
            "AC applies capped DEX with armor and shield (10 + 8 armor + 1 dex cap + 2 shield)",
            $"got {fighter.ArmorClass}");
    }

    private static void TestShieldDoesNotCapDexWhenUnarmored()
    {
        var rogue = MakeChar("Rogue");
        rogue.DEX = 20; // +5

        var towerShield = ItemDatabase.Get(ItemIDs.TOWER_SHIELD);

        var inv = new global::Inventory { OwnerStats = rogue, ArmorSlot = null, LeftHandSlot = towerShield };
        inv.RecalculateStats();

        Assert(rogue.MaxDexBonus == -1,
            "Shield alone does not impose a Max Dex cap",
            $"got {rogue.MaxDexBonus}");

        Assert(rogue.ArmorClass == 19,
            "Unarmored AC keeps full DEX while using shield (10 + 5 DEX + 4 shield)",
            $"got {rogue.ArmorClass}");
    }

    private static void TestNonAcpSkillUnaffected()
    {
        var rogue = MakeChar("Rogue");
        var heavySteelShield = ItemDatabase.Get(ItemIDs.SHIELD_HEAVY_STEEL);

        rogue.EquippedShieldItem = heavySteelShield;

        int spotPenalty = rogue.GetArmorCheckPenaltyForSkill("Spot");
        Assert(spotPenalty == 0, "Non-ACP skill (Spot) gets no armor check penalty", $"got {spotPenalty}");
    }

    private static void TestWeaponProficiencyLookupByName()
    {
        var wizard = MakeChar("Wizard");

        Assert(wizard.IsProficientWithWeaponByName("Crossbow, Light"),
            "Wizard proficiency lookup by display name works for light crossbow");
        Assert(!wizard.IsProficientWithWeaponByName("Longsword"),
            "Wizard proficiency lookup by display name returns false for longsword");
    }
}

}
