using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Character
{
/// <summary>
/// CRE-045: the NPC data's attack-math feats and natural-attack sequences against the Monster Manual.
/// Multiattack (MM p.304) needs three or more natural weapons; a definition that lists it with fewer is wrong data,
/// since CharacterStats.GetNaturalAttackSequencePenalty reads the feat by name (secondary attacks -2 instead of -5).
/// The other checks pin the MM entries the 2026-10-08 audit corrected, so a later edit cannot quietly undo them, and the
/// giant bombardier beetle's acid spray data (MM p.285; CRE-040, batch 12 step 2).
/// Reads the shared NPCDatabase templates only (never mutates them); runs in edit or Play mode.
/// </summary>
public static class NpcFeatDataTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        NPCDatabase.Init();

        Debug.Log("========== NPC FEAT DATA TESTS (CRE-045) ==========");

        TestMultiattackNeedsThreeNaturalAttacks();
        TestSalamandersHaveNoMultiattack();
        TestPrimarySecondaryFlagsFollowMm();
        TestFormianTaskmasterSequence();
        TestWeaponFinesseBySize();
        TestWeaponFinesseAndPowerAttackEntries();
        TestLycanthropeAttackFeats();
        TestManeuverFeats();
        TestEtherealFilcherNotStable();
        TestBombardierBeetleAcidSpray();
        TestFeatParameterStringsParse();
        TestWeaponFeatsNameAnAttack();
        TestHydraBitesMatchTheMM();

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

    /// <summary>Natural weapons in a definition: every named entry times its Count (a 0-damage tongue is still one).</summary>
    private static int NaturalWeaponCount(NPCDefinition def)
    {
        if (def.NaturalAttacks == null) return 0;
        return def.NaturalAttacks.Where(a => a != null && !string.IsNullOrWhiteSpace(a.Name)).Sum(a => Mathf.Max(1, a.Count));
    }

    private static bool Has(NPCDefinition def, string feat) => def != null && def.Feats != null && def.Feats.Contains(feat);

    private static NPCDefinition Get(string id)
    {
        NPCDefinition def = NPCDatabase.Get(id);
        if (def == null) Assert(false, $"NPC entry {id} exists");
        return def;
    }

    // MM p.304 Multiattack, prerequisite: three or more natural weapons. Every registered definition (MM creatures,
    // custom ones, dragons, lycanthropes and summon aliases).
    private static void TestMultiattackNeedsThreeNaturalAttacks()
    {
        var bad = new List<string>();
        int withFeat = 0;
        foreach (NPCDefinition def in NPCDatabase.AllNPCs)
        {
            if (!Has(def, "Multiattack")) continue;
            withFeat++;
            int n = NaturalWeaponCount(def);
            if (n < 3) bad.Add($"{def.Id} ({n})");
        }
        Assert(withFeat > 0, "Some definitions list Multiattack (the check below is not vacuous)", $"count {withFeat}");
        Assert(bad.Count == 0, "Every definition with Multiattack has three or more natural attacks (MM p.304)",
            "fewer: " + string.Join(", ", bad));
    }

    // MM p.219 gives salamanders Multiattack without the three natural weapons, but its own attack lines take the
    // -5 on the tail slap; the owner's rule (Multiattack only with three or more natural attacks) keeps it off.
    private static void TestSalamandersHaveNoMultiattack()
    {
        foreach (string id in new[] { "flamebrother_salamander", "average_salamander" })
        {
            NPCDefinition def = Get(id);
            if (def == null) continue;
            Assert(!Has(def, "Multiattack"), $"{id} has no Multiattack (one natural weapon)");
            Assert(Has(def, "Improved Natural Attack (tail)"), $"{id} lists Improved Natural Attack (tail) (MM p.219)");
        }
    }

    private static void AssertSequence(string id, string primaryName, int primaryCount, string secondaryName, string rule)
    {
        NPCDefinition def = Get(id);
        if (def == null || def.NaturalAttacks == null) return;
        NaturalAttackDefinition first = def.NaturalAttacks.FirstOrDefault();
        NaturalAttackDefinition sec = def.NaturalAttacks.FirstOrDefault(a => a.Name == secondaryName);
        bool ok = first != null && first.Name == primaryName && first.IsPrimary && first.Count == primaryCount
            && first.BonusDamageSource == DamageBonusSource.Strength
            && sec != null && !sec.IsPrimary && sec.BonusDamageSource == DamageBonusSource.StrengthHalf;
        Assert(ok, $"{id}: {primaryCount} {primaryName} primary first, {secondaryName} secondary ({rule})",
            string.Join("; ", def.NaturalAttacks.Select(a => $"{a.Name}x{a.Count}{(a.IsPrimary ? "P" : "S")} {a.BonusDamageSource}")));
    }

    // MM p.312: the attacks listed at the full bonus are primary, the lower ones secondary (half Strength to damage).
    private static void TestPrimarySecondaryFlagsFollowMm()
    {
        AssertSequence("green_slaad", "Claw", 2, "Bite", "MM p.230");
        AssertSequence("hellcat", "Claw", 2, "Bite", "MM p.54");
        AssertSequence("rakshasa", "Claw", 2, "Bite", "MM p.211");
        AssertSequence("nightmare", "Hoof", 2, "Bite", "MM p.194");

        // Natural attacks printed at the full bonus when used alone, although secondary beside a weapon.
        foreach (var (id, attack, page) in new[] { ("medusa", "Snakes", "MM p.180"), ("minotaur", "Gore", "MM p.188"), ("drider", "Bite", "MM p.89") })
        {
            NPCDefinition def = Get(id);
            NaturalAttackDefinition natural = def?.NaturalAttacks?.FirstOrDefault(a => a.Name == attack);
            Assert(natural != null && natural.IsPrimary, $"{id}: {attack} at the full attack bonus as its only attack ({page})");
        }

        NPCDefinition chimera = Get("chimera");
        if (chimera != null)
        {
            var heads = chimera.NaturalAttacks.Where(a => a.Name.StartsWith("Bite") || a.Name.StartsWith("Gore")).ToList();
            NaturalAttackDefinition claw = chimera.NaturalAttacks.FirstOrDefault(a => a.Name == "Claw");
            Assert(heads.Count == 3 && heads.All(a => a.IsPrimary) && claw != null && !claw.IsPrimary && claw.Count == 2
                && Has(chimera, "Multiattack"),
                "chimera: three heads primary, 2 claws secondary, Multiattack (MM p.34)");
        }
    }

    // MM p.109: sting +10 and 2 claws +8, Dodge, Improved Initiative, Multiattack.
    private static void TestFormianTaskmasterSequence()
    {
        NPCDefinition def = Get("formian_taskmaster");
        if (def == null) return;
        NaturalAttackDefinition sting = def.NaturalAttacks.FirstOrDefault(a => a.Name == "Sting");
        NaturalAttackDefinition claw = def.NaturalAttacks.FirstOrDefault(a => a.Name == "Claw");
        Assert(sting != null && sting.IsPrimary && claw != null && !claw.IsPrimary && claw.Count == 2 && Has(def, "Multiattack"),
            "formian_taskmaster: sting primary, 2 claws secondary, Multiattack (MM p.109)");
    }

    // MM p.286-289: monstrous centipedes Tiny to Large, scorpions Tiny and Small, spiders Tiny to Medium have Weapon
    // Finesse as a bonus feat; the larger sizes list no feats.
    private static void TestWeaponFinesseBySize()
    {
        string[] sizes = { "tiny", "small", "medium", "large", "huge", "gargantuan", "colossal" };
        CheckSizes("monstrous_centipede_", sizes, 4);
        CheckSizes("monstrous_scorpion_", sizes, 2);
        CheckSizes("monstrous_spider_", sizes, 3);
    }

    private static void CheckSizes(string prefix, string[] sizes, int finesseUpTo)
    {
        for (int i = 0; i < sizes.Length; i++)
        {
            NPCDefinition def = Get(prefix + sizes[i]);
            if (def == null) continue;
            bool expected = i < finesseUpTo;
            Assert(Has(def, "Weapon Finesse") == expected,
                $"{prefix}{sizes[i]} {(expected ? "has" : "has no")} Weapon Finesse (MM p.286-289)");
        }
    }

    private static void TestWeaponFinesseAndPowerAttackEntries()
    {
        var finesse = new Dictionary<string, bool>
        {
            { "gibbering_mouther", true },   // MM p.126
            { "small_air_elemental", true },  // MM p.96
            { "small_fire_elemental", true }, // MM p.99
            { "dire_weasel", true },          // MM p.65
            { "large_viper", true },          // MM p.280
            { "small_viper", true },          // MM p.280
            { "octopus", true },              // MM p.276
            { "phasm", false },               // MM p.208: Dodge and Mobility, no Weapon Finesse
            { "shocker_lizard", false },      // MM p.225: Improved Initiative only
        };
        foreach (var kv in finesse)
        {
            NPCDefinition def = Get(kv.Key);
            if (def != null) Assert(Has(def, "Weapon Finesse") == kv.Value, $"{kv.Key} {(kv.Value ? "has" : "has no")} Weapon Finesse");
        }

        var powerAttack = new Dictionary<string, bool>
        {
            { "babau", true },                // MM p.40
            { "small_earth_elemental", true }, // MM p.97
            { "small_water_elemental", true }, // MM p.100
            { "earth_mephit", true },         // MM p.182
            { "water_mephit", true },         // MM p.185
            { "air_mephit", false },          // MM p.181
            { "blue_slaad", false },          // MM p.229: Dodge, Mobility, Multiattack
            { "red_slaad", false },           // MM p.229
            { "gorgon", false },              // MM p.137
            { "howler", false },              // MM p.154
        };
        foreach (var kv in powerAttack)
        {
            NPCDefinition def = Get(kv.Key);
            if (def != null) Assert(Has(def, "Power Attack") == kv.Value, $"{kv.Key} {(kv.Value ? "has" : "has no")} Power Attack");
        }

        NPCDefinition wraith = Get("wraith");
        if (wraith != null)
            Assert(!wraith.Feats.Any(f => f.StartsWith("Improved Natural Attack")), "wraith has no Improved Natural Attack (MM p.258)");
    }

    // MM p.171-176: the lycanthropes' attack-math feats.
    private static void TestLycanthropeAttackFeats()
    {
        NPCDefinition werebear = Get("werebear");
        if (werebear != null)
            Assert(Has(werebear, "Multiattack") && Has(werebear, "Power Attack") && NaturalWeaponCount(werebear) >= 3,
                "werebear has Multiattack and Power Attack (MM p.171)");
        NPCDefinition werewolf = Get("werewolf");
        if (werewolf != null)
            Assert(!Has(werewolf, "Power Attack") && Has(werewolf, "Weapon Focus (bite)"),
                "werewolf has Weapon Focus (bite) and no Power Attack (MM p.175)");
        NPCDefinition weretiger = Get("weretiger");
        if (weretiger != null)
            Assert(!Has(weretiger, "Power Attack") && !Has(weretiger, "Weapon Focus")
                && Has(weretiger, "Improved Natural Attack (bite)") && Has(weretiger, "Improved Natural Attack (claw)"),
                "weretiger has Improved Natural Attack (bite, claw), no Power Attack or Weapon Focus (MM p.174)");
    }

    // Maneuver feats the code reads (CharacterController bull rush and overrun, ThreatSystem AoO): MM p.229 gives the
    // blue slaad Dodge, Mobility and Multiattack (no Improved Bull Rush); MM p.121-122 give the fire and frost giants
    // Improved Overrun.
    private static void TestManeuverFeats()
    {
        NPCDefinition slaad = Get("blue_slaad");
        if (slaad != null)
            Assert(!Has(slaad, "Improved Bull Rush") && Has(slaad, "Dodge") && Has(slaad, "Mobility") && Has(slaad, "Multiattack"),
                "blue_slaad has Dodge, Mobility, Multiattack and no Improved Bull Rush (MM p.229)");
        foreach (string id in new[] { "fire_giant", "frost_giant" })
        {
            NPCDefinition def = Get(id);
            if (def != null) Assert(Has(def, "Improved Overrun"), $"{id} has Improved Overrun (MM p.121-122)");
        }
    }

    // MM p.104: the ethereal filcher balances on a single leg, so it is not exceptionally stable (PHB p.154, p.158;
    // corrects the 2026-10-07 classification; owner informed 2026-10-08).
    private static void TestEtherealFilcherNotStable()
    {
        NPCDefinition def = Get("ethereal_filcher");
        if (def != null)
            Assert(!def.IsExceptionallyStable && !def.Clone().IsExceptionallyStable, "ethereal_filcher is not exceptionally stable (one leg, MM p.104)");
    }

    // MM p.285 Acid Spray (Ex): a 10-ft cone once per round, Fortitude DC 13 or 1d4+2 acid (a success negates); the DC is
    // Constitution-based (10 + half of 2 HD + Con +2). NPCDefinition.Clone copies every BreathWeaponDefinition field (CRE-023).
    private static void TestBombardierBeetleAcidSpray()
    {
        NPCDefinition def = Get("giant_bombardier_beetle");
        if (def == null)
            return;
        BreathWeaponDefinition spray = def.BreathWeapon;
        Assert(spray != null, "giant_bombardier_beetle has its acid spray definition (MM p.285)");
        if (spray == null)
            return;
        Assert(spray.Shape == BreathWeaponShape.Cone && spray.RangeFeet == 10, "acid spray is a 10-ft cone (MM p.285)",
            $"(shape {spray.Shape}, {spray.RangeFeet} ft)");
        Assert(spray.DamageCount == 1 && spray.DamageDice == 4 && spray.DamageBonus == 2 && spray.DamageType == DamageType.Acid,
            "acid spray deals 1d4+2 acid (MM p.285)", $"({spray.DamageCount}d{spray.DamageDice}+{spray.DamageBonus} {spray.DamageType})");
        int conMod = (def.CON - 10) / 2;
        Assert(spray.SaveDC == 13 && spray.SaveDC == 10 + def.HitDice / 2 + conMod,
            "acid spray DC 13 = 10 + half HD + Con modifier (MM p.285)", $"(DC {spray.SaveDC}, HD {def.HitDice}, Con {def.CON})");
        Assert(spray.SaveType == SavingThrowType.Fortitude && !spray.IsReflexSave && spray.SaveNegates,
            "acid spray: a Fortitude save negates (MM p.285)", $"({spray.SaveType}, negates {spray.SaveNegates})");
        Assert(spray.OncePerRound && string.IsNullOrEmpty(spray.RechargeDice), "acid spray is usable once per round, no recharge dice (MM p.285)");
        Assert(def.SpecialAbilities != null && def.SpecialAbilities.Any(a => a.StartsWith("Acid Spray") && a.Contains("1d4+2") && a.Contains("Fortitude DC 13")),
            "the beetle's acid spray text matches MM p.285");

        NPCDefinition clone = def.Clone();
        BreathWeaponDefinition c = clone.BreathWeapon;
        Assert(c != null && !ReferenceEquals(c, spray) && c.DamageBonus == 2 && c.SaveType == SavingThrowType.Fortitude
            && c.SaveNegates && c.OncePerRound && c.RechargeDice == spray.RechargeDice,
            "NPCDefinition.Clone deep-copies every acid spray field (CRE-023)");
    }

    // ---- Feat parameters (combat basics step 4, CHR-008) ----

    /// <summary>
    /// Every feat string of the NPC data (NPCDatabase.AllNPCs: MM creatures, custom ones, dragons, lycanthropes, summon
    /// aliases; and the DMG class templates, TemplateData) parses with FeatNameParser: a "Name (param)" entry splits into a
    /// known feat and its choice, a whole defined name ("Rapid Reload (Light Crossbow)") stays whole, and each of the five
    /// weapon feats names its weapon (PHB p.94-95, p.102), so no bare "Weapon Focus" is left for the attack math to ignore.
    /// </summary>
    private static void TestFeatParameterStringsParse()
    {
        var sources = new List<KeyValuePair<string, List<string>>>();
        foreach (NPCDefinition def in NPCDatabase.AllNPCs)
        {
            if (def != null && def.Feats != null)
                sources.Add(new KeyValuePair<string, List<string>>(def.Id, def.Feats));
        }
        foreach (NPCTemplate template in TemplateData.GetAllTemplates())
        {
            if (template != null && template.Feats != null)
                sources.Add(new KeyValuePair<string, List<string>>("template " + template.Key, template.Feats));
        }

        FeatDefinitions.Init();
        var unparsed = new List<string>();
        var unknown = new List<string>();
        var bareWeaponFeats = new List<string>();
        int parameterised = 0;
        int total = 0;
        foreach (var source in sources)
        {
            foreach (string raw in source.Value)
            {
                total++;
                if (!FeatNameParser.TryParse(raw, out string name, out string parameter))
                {
                    unparsed.Add(source.Key + ": '" + raw + "'");
                    continue;
                }
                if (!string.IsNullOrEmpty(parameter))
                    parameterised++;
                if (FeatDefinitions.GetFeat(name) == null && !IsKnownUndefinedFeat(name))
                    unknown.Add(source.Key + ": '" + raw + "' -> '" + name + "'");
                if (System.Array.IndexOf(FeatManager.WeaponChoiceFeats, name) >= 0 && string.IsNullOrEmpty(parameter))
                    bareWeaponFeats.Add(source.Key + ": '" + raw + "'");
                if (raw.Contains("(") && string.IsNullOrEmpty(parameter) && FeatDefinitions.GetFeat(raw) == null)
                    unparsed.Add(source.Key + ": '" + raw + "' (parenthesis left in the name)");
            }
        }

        Assert(total > 0 && parameterised > 0,
            $"The parser reads {total} NPC feat strings, {parameterised} of them 'Name (param)'");
        Assert(unparsed.Count == 0, "Every NPC feat string parses (FeatNameParser.TryParse)",
            string.Join("; ", unparsed.Take(10)));
        Assert(unknown.Count == 0, "Every parsed NPC feat name is a defined feat (or a listed MM feat with no definition)",
            string.Join("; ", unknown.Take(10)));
        Assert(bareWeaponFeats.Count == 0, "No NPC weapon feat is bare: each names its weapon (PHB p.102; CHR-008)",
            string.Join("; ", bareWeaponFeats.Take(10)));

        // The parser's own cases
        FeatNameParser.TryParse("Weapon Focus (bite)", out string n1, out string p1);
        Assert(n1 == "Weapon Focus" && p1 == "bite", "'Weapon Focus (bite)' -> Weapon Focus, bite", n1 + " / " + p1);
        FeatNameParser.TryParse("Rapid Reload (Light Crossbow)", out string n2, out string p2);
        Assert(n2 == "Rapid Reload (Light Crossbow)" && string.IsNullOrEmpty(p2),
            "'Rapid Reload (Light Crossbow)' is a whole defined feat name", n2 + " / " + p2);
        FeatNameParser.TryParse("Expertise", out string n3, out string _);
        Assert(n3 == "Combat Expertise", "'Expertise' (the MM's name) reads as Combat Expertise", n3);
        FeatNameParser.TryParse("Toughness", out string n4, out string p4);
        Assert(n4 == "Toughness" && string.IsNullOrEmpty(p4), "A bare name stays bare", n4 + " / " + p4);
    }

    /// <summary>
    /// MM and DMG feats the NPC data lists that have no FeatDefinitions entry: monster feats (MM p.303-304) and a few
    /// others. Multiattack is read by name (CharacterStats.GetNaturalAttackSequencePenalty); the rest have no rule yet.
    /// </summary>
    private static bool IsKnownUndefinedFeat(string name)
    {
        switch (name)
        {
            case "Ability Focus":
            case "Awesome Blow":
            case "Flyby Attack":
            case "Hover":
            case "Improved Natural Armor":
            case "Improved Natural Attack":
            case "Leadership":
            case "Multiattack":
            case "Quicken Spell-Like Ability":
            case "Snatch":
            case "Wingover":
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Each weapon feat in the MM data names a weapon the creature attacks with: one of its natural attacks, a weapon it
    /// carries or its entry describes (EntryWeaponIds: the troglodyte's javelin, MM p.246, not carried yet),
    /// or the unarmed strike (MM p.304), matched as the attack math matches it (FeatManager.WeaponNamesMatch).
    /// The werewolf lord's bastard sword (MM p.176) is carried as a longsword stand-in (CR 10, out of scope), so its
    /// bastard sword feats name no weapon it holds; the manticore's spikes (MM p.179) are not built as an attack yet
    /// (CRE-199), so its Weapon Focus (spikes) names none either.
    /// </summary>
    private static void TestWeaponFeatsNameAnAttack()
    {
        ItemDatabase.Init();
        var orphans = new List<string>();
        int checkedFeats = 0;
        foreach (NPCDefinition def in NPCDatabase.AllNPCs)
        {
            if (def == null || def.Feats == null)
                continue;
            var attacks = new List<string> { "Unarmed Strike" };
            if (def.NaturalAttacks != null)
                attacks.AddRange(def.NaturalAttacks.Where(a => a != null && !string.IsNullOrWhiteSpace(a.Name)).Select(a => a.Name));
            if (def.EquipmentIds != null)
            {
                foreach (EquipmentSlotPair pair in def.EquipmentIds)
                {
                    if (pair == null || string.IsNullOrEmpty(pair.ItemId))
                        continue;
                    attacks.Add(pair.ItemId);
                    ItemData item = ItemDatabase.AllItems.FirstOrDefault(i => i != null && i.Id == pair.ItemId);
                    if (item != null)
                        attacks.Add(item.Name);
                }
            }
            if (def.EntryWeaponIds != null)
            {
                foreach (string id in def.EntryWeaponIds)
                {
                    if (string.IsNullOrEmpty(id))
                        continue;
                    attacks.Add(id);
                    ItemData item = ItemDatabase.AllItems.FirstOrDefault(i => i != null && i.Id == id);
                    if (item != null)
                        attacks.Add(item.Name);
                }
            }

            foreach (string raw in def.Feats)
            {
                if (!FeatNameParser.TryParse(raw, out string name, out string parameter)
                    || System.Array.IndexOf(FeatManager.WeaponChoiceFeats, name) < 0 || string.IsNullOrEmpty(parameter))
                    continue;
                checkedFeats++;
                if (parameter == "bastard sword" && def.Id != null && def.Id.Contains("werewolf_lord"))
                    continue;
                if (parameter == "spikes" && def.Id == "manticore")
                    continue; // CRE-199: the spike volley is not an attack yet

                if (!attacks.Any(a => FeatManager.WeaponNamesMatch(parameter, a)))
                    orphans.Add(def.Id + ": '" + raw + "' (attacks: " + string.Join(", ", attacks) + ")");
            }
        }
        Assert(checkedFeats > 0 && orphans.Count == 0,
            $"Each of the {checkedFeats} NPC weapon feats names one of the creature's attacks (MM p.304; CHR-008)",
            string.Join("; ", orphans.Take(8)));
    }

    /// <summary>
    /// The hydras' bites against MM p.156 now that "Weapon Focus (bite)" counts (CHR-008, CRE-186): the five-headed hydra
    /// has no Weapon Focus (Combat Reflexes, Iron Will, Toughness), so its bites are +6 (BAB +5, Str +3, Huge -2); the
    /// seven-headed one has Weapon Focus (bite), so +10 (BAB +7, Str +4, Huge -2, +1). Huge is -2 on attacks (PHB p.134).
    /// </summary>
    private static void TestHydraBitesMatchTheMM()
    {
        FeatDefinitions.Init();
        var cases = new[] { ("hydra_5head", 6), ("hydra_7head", 10) };
        foreach (var (id, printed) in cases)
        {
            NPCDefinition def = NPCDatabase.Get(id);
            if (def == null)
            {
                Assert(false, id + " exists");
                continue;
            }
            var stats = new CharacterStats();
            stats.AddFeats(def.Feats);
            int weaponFocus = FeatManager.GetWeaponFocusBonus(stats, "Bite");
            int bite = def.BAB + (def.STR - 10) / 2 - 2 + weaponFocus;
            Assert(def.SizeCategory == SizeCategory.Huge && bite == printed,
                $"{id}: each bite is +{printed} (MM p.156)", $"got +{bite} (Weapon Focus +{weaponFocus})");
        }
    }
}
}
