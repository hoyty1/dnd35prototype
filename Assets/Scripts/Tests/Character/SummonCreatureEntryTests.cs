using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Tests.Character
{
/// <summary>
/// CRE-003: the creature IDs that the Summon Monster lists (PHB p.287), Summon Nature's Ally, wondrous items and presets
/// name resolve to their own Monster Manual entries. Before the fix <c>NPCDatabase.RegisterSummonCreatureAliases</c> ran
/// last in <c>Init</c> and replaced badger, riding_dog, owl, raven and giant_bee with clones of dire_badger, dog, eagle
/// and dire_bat. Checks each entry against its MM stat block (badger p.268, riding dog p.272, owl p.277, raven p.278,
/// giant bee p.284), the one remaining alias (wolf, MM p.283), every summon option's ID, and that an alias never
/// replaces an existing entry. PCs and NPCs summon through the same <c>GameManager.SpawnSummonedCreature</c>, so one data
/// path covers both. Also checked: the MM stat blocks of other creature entries, the true dragons' age tables (MM p.71-88)
/// and the natural poisons. Pure data: no scene needed; database templates are only read.
/// </summary>
public static class SummonCreatureEntryTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        NPCDatabase.Init();

        Debug.Log("====== SUMMON CREATURE ENTRY TESTS (CRE-003) ======");

        TestBadger();
        TestRidingDog();
        TestOwl();
        TestRaven();
        TestGiantBee();
        TestWolfAliasOnly();
        TestEverySummonOptionResolves();
        TestAliasNeverReplacesEntry();
        TestStatBlocks();
        TestDragons();
        TestNaturalPoisons();
        TestDmgPoisons();
        TestLycanthropeBases();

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
            Debug.LogError($"  FAIL: {testName}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})"));
        }
    }

    private static bool IsAlias(NPCDefinition def)
    {
        return def != null && def.CreatureTags != null && def.CreatureTags.Contains("SummonAlias");
    }

    /// <summary>One MM stat block: size, CR, HD and hp total, the six abilities (-1 = no score), natural armor and the first natural attack.</summary>
    private static void CheckEntry(string id, string page, SizeCategory size, string cr, int hd, int hp,
        int str, int dex, int con, int intel, int wis, int cha, int naturalArmor,
        string attackName, int attackDice, int attackCount)
    {
        NPCDefinition d = NPCDatabase.Get(id);
        Assert(d != null, $"{id} is registered ({page})");
        if (d == null)
            return;

        Assert(d.Id == id && !IsAlias(d), $"{id} is its own entry, not a summon alias ({page})",
            $"Id={d.Id}, tags={string.Join(",", d.CreatureTags ?? new List<string>())}");
        Assert(d.SizeCategory == size, $"{id} size {size} ({page})", $"got {d.SizeCategory}");
        Assert(d.ChallengeRating == cr, $"{id} CR {cr} ({page})", $"got {d.ChallengeRating}");
        Assert(d.HitDice == hd && d.BaseHitDieHP == hp, $"{id} {hd} HD, {hp} hp ({page})", $"got {d.HitDice} HD, {d.BaseHitDieHP} hp");
        string abilities = $"{d.STR}/{d.DEX}/{d.CON}/{d.INT}/{d.WIS}/{d.CHA}";
        string want = $"{str}/{dex}/{con}/{intel}/{wis}/{cha}";
        Assert(abilities == want, $"{id} Str/Dex/Con/Int/Wis/Cha {want} ({page})", $"got {abilities}");
        Assert(d.NaturalArmorBonus == naturalArmor, $"{id} natural armor +{naturalArmor} ({page})", $"got {d.NaturalArmorBonus}");

        NaturalAttackDefinition first = d.NaturalAttacks != null && d.NaturalAttacks.Count > 0 ? d.NaturalAttacks[0] : null;
        Assert(first != null && first.Name == attackName && first.DamageDice == attackDice && first.DamageCount == 1 && first.Count == attackCount,
            $"{id} {attackCount} x {attackName} 1d{attackDice} ({page})",
            first == null ? "no natural attack" : $"got {first.Count} x {first.Name} {first.DamageCount}d{first.DamageDice}");
    }

    private static bool HasFeat(NPCDefinition d, string feat) => d != null && d.Feats != null && d.Feats.Contains(feat);

    private static void TestBadger()
    {
        // MM p.268: Small, 1d8+2 (6 hp), AC 15 (+1 size, +3 Dex, +1 natural), 2 claws 1d2-1 and bite 1d3-1,
        // Str 8 Dex 17 Con 15 Int 2 Wis 12 Cha 6, feats Multiattack and Track (bonus).
        CheckEntry("badger", "MM p.268", SizeCategory.Small, "1/2", 1, 6, 8, 17, 15, 2, 12, 6, 1, "Claw", 2, 2);
        NPCDefinition d = NPCDatabase.Get("badger");
        Assert(d != null && d.NaturalAttacks.Count == 2 && d.NaturalAttacks[1].Name == "Bite" && d.NaturalAttacks[1].DamageDice == 3,
            "badger bite 1d3 (MM p.268)");
        Assert(HasFeat(d, "Multiattack") && HasFeat(d, "Track") && !HasFeat(d, "Agile"), "badger feats Multiattack and Track only (MM p.268)",
            d == null ? "" : string.Join(",", d.Feats));
    }

    private static void TestRidingDog()
    {
        // MM p.272: Medium, 2d8+4 (13 hp), AC 16 (+2 Dex, +4 natural), bite 1d6+3, Str 15 Dex 15 Con 15 Int 2 Wis 12 Cha 6.
        CheckEntry("riding_dog", "MM p.272", SizeCategory.Medium, "1", 2, 13, 15, 15, 15, 2, 12, 6, 4, "Bite", 6, 1);
    }

    private static void TestOwl()
    {
        // MM p.277: Tiny, 1d8 (4 hp), AC 17 (+2 size, +3 Dex, +2 natural), talons 1d4-3, Str 4 Dex 17 Con 10 Int 2
        // Wis 14 Cha 4, CR 1/4, feats Alertness and Weapon Finesse (bonus).
        CheckEntry("owl", "MM p.277", SizeCategory.Tiny, "1/4", 1, 4, 4, 17, 10, 2, 14, 4, 2, "Talons", 4, 1);
        NPCDefinition d = NPCDatabase.Get("owl");
        Assert(HasFeat(d, "Alertness") && HasFeat(d, "Weapon Finesse"), "owl feats Alertness and Weapon Finesse (MM p.277)");
    }

    private static void TestRaven()
    {
        // MM p.278: Tiny, 1/4 d8 (1 hp, modelled as 1 HD), AC 14 (+2 size, +2 Dex), claws 1d2-5, Str 1 Dex 15 Con 10
        // Int 2 Wis 14 Cha 6, CR 1/6, feats Alertness and Weapon Finesse (bonus).
        CheckEntry("raven", "MM p.278", SizeCategory.Tiny, "1/6", 1, 1, 1, 15, 10, 2, 14, 6, 0, "Claws", 2, 1);
        NPCDefinition d = NPCDatabase.Get("raven");
        Assert(HasFeat(d, "Alertness") && HasFeat(d, "Weapon Finesse"), "raven feats Alertness and Weapon Finesse (MM p.278)");
    }

    private static void TestGiantBee()
    {
        // MM p.284: Medium vermin, 3d8 (13 hp), AC 14 (+2 Dex, +2 natural), sting 1d4 plus poison, Str 11 Dex 14 Con 11
        // Int - Wis 12 Cha 9, no feats; poison Fort DC 11, 1d4 Con initial and secondary; vermin are mindless.
        CheckEntry("giant_bee", "MM p.284", SizeCategory.Medium, "1", 3, 13, 11, 14, 11, CharacterStats.NO_SCORE, 12, 9, 2, "Sting", 4, 1);
        NPCDefinition d = NPCDatabase.Get("giant_bee");
        Assert(d != null && d.IsMindless, "giant bee is mindless (MM p.284, vermin traits)");
        Assert(d != null && (d.Feats == null || d.Feats.Count == 0), "giant bee has no feats (MM p.284)",
            d == null || d.Feats == null ? "" : string.Join(",", d.Feats));

        string poisonId = d != null && d.NaturalAttacks.Count > 0 ? d.NaturalAttacks[0].PoisonOnHitId : null;
        PoisonData poison = PoisonDatabase.GetPoison(poisonId);
        bool conDamage = poison != null
            && poison.FortitudeDC == 11
            && poison.InitialDamage != null && poison.InitialDamage.Count == 1
            && poison.InitialDamage[0].Ability == AbilityType.CON && poison.InitialDamage[0].DamageAmount == "1d4"
            && poison.SecondaryDamage != null && poison.SecondaryDamage.Count == 1
            && poison.SecondaryDamage[0].Ability == AbilityType.CON && poison.SecondaryDamage[0].DamageAmount == "1d4";
        Assert(conDamage, "giant bee poison: Fort DC 11, 1d4 Con initial and secondary (MM p.284)",
            poison == null ? $"no poison '{poisonId}'" : $"DC {poison.FortitudeDC}, initial {poison.InitialDamage?[0].Ability} {poison.InitialDamage?[0].DamageAmount}");
    }

    private static void TestWolfAliasOnly()
    {
        // The wolf (MM p.283) is stored as wolf_pack_hunter; the summon lists name it "wolf", the only alias.
        NPCDefinition wolf = NPCDatabase.Get("wolf");
        NPCDefinition baseWolf = NPCDatabase.Get("wolf_pack_hunter");
        Assert(wolf != null && baseWolf != null && wolf != baseWolf && IsAlias(wolf)
               && wolf.HitDice == baseWolf.HitDice && wolf.STR == baseWolf.STR && wolf.BaseHitDieHP == baseWolf.BaseHitDieHP,
            "wolf is a summon alias with wolf_pack_hunter's statistics (MM p.283)");
        // Its four MM skills too (CHR-067, combat basics step 10c): the same ranks under both ids.
        bool sameRanks = wolf != null && baseWolf != null && baseWolf.SkillRanks != null && baseWolf.SkillRanks.Count == 4
                         && wolf.SkillRanks != null && wolf.SkillRanks.Count == baseWolf.SkillRanks.Count;
        if (sameRanks)
            foreach (KeyValuePair<string, int> kv in baseWolf.SkillRanks)
                sameRanks &= wolf.SkillRanks.TryGetValue(kv.Key, out int r) && r == kv.Value;
        Assert(sameRanks, "wolf and wolf_pack_hunter hold the same four MM p.283 skill ranks");

        var aliases = new List<string>();
        foreach (NPCDefinition d in NPCDatabase.AllNPCs)
            if (IsAlias(d))
                aliases.Add(d.Id);
        Assert(aliases.Count == 1 && aliases[0] == "wolf", "wolf is the only summon alias", string.Join(",", aliases));
    }

    private static void TestEverySummonOptionResolves()
    {
        // A wizard is unrestricted by alignment (PHB p.287), so every option of every list is offered.
        CharacterStats wizard = new CharacterStats("Test Wizard", 1, "Wizard", 10, 10, 10, 10, 10, 10, 0, 0, 0, 6, 1, 0, 6, 1, 8);
        int options = 0;
        var bad = new List<string>();
        for (int level = 1; level <= 9; level++)
        {
            for (int list = 0; list < 2; list++)
            {
                foreach (SummonMonsterOption option in SummonMonsterLists.GetFilteredOptionsForListLevel(level, wizard, list == 1))
                {
                    options++;
                    NPCDefinition d = NPCDatabase.Get(option.NpcDefinitionId);
                    if (d == null || d.Id != option.NpcDefinitionId || (IsAlias(d) && option.NpcDefinitionId != "wolf"))
                        bad.Add((list == 1 ? "SNA " : "SM ") + level + " " + option.DisplayName + " -> " + option.NpcDefinitionId);
                }
            }
        }
        Assert(options > 0 && bad.Count == 0, $"every Summon Monster and Summon Nature's Ally option ({options}) names its own entry",
            string.Join("; ", bad));
    }

    /// <summary>(id, page, size, CR, HD, hp, Str/Dex/Con/Int/Wis/Cha with "-" for no score, natural armor) as printed.</summary>
    private static readonly (string id, string page, SizeCategory size, string cr, int hd, int hp, string scores, int naturalArmor)[] StatBlocks =
    {
        ("ankheg", "MM p.14", SizeCategory.Large, "3", 3, 28, "21/10/17/1/13/6", 9),
        ("beholder", "MM p.26", SizeCategory.Large, "13", 11, 93, "10/14/18/17/15/15", 15),
        ("bulette", "MM p.30", SizeCategory.Huge, "7", 9, 94, "27/15/20/2/13/6", 12),
        ("chimera", "MM p.34", SizeCategory.Large, "7", 9, 76, "19/13/17/4/13/10", 9),
        ("girallon", "MM p.126", SizeCategory.Large, "6", 7, 58, "22/17/14/2/12/7", 4),
        ("orc_warrior", "MM p.203", SizeCategory.Medium, "1/2", 1, 5, "17/11/12/8/7/6", 0),
        ("purple_worm", "MM p.211", SizeCategory.Gargantuan, "12", 16, 200, "35/6/25/1/8/8", 15),
        ("green_slaad", "MM p.230", SizeCategory.Large, "9", 9, 76, "23/13/19/10/10/12", 13),
        ("wyvern", "MM p.259", SizeCategory.Large, "6", 7, 59, "19/12/15/6/12/9", 8),
        ("elder_xorn", "MM p.260", SizeCategory.Large, "8", 15, 130, "25/10/19/10/11/10", 16),
        ("cheetah", "MM p.271", SizeCategory.Medium, "2", 3, 19, "16/19/15/2/12/6", 1),
        ("small_viper", "MM p.280", SizeCategory.Small, "1/2", 1, 4, "6/17/11/1/12/2", 3),
        ("viper_small", "MM p.280", SizeCategory.Small, "1/2", 1, 4, "6/17/11/1/12/2", 3),
        ("monstrous_centipede_tiny", "MM p.286", SizeCategory.Tiny, "1/8", 1, 1, "1/15/10/-/10/2", 0),
        ("monstrous_centipede_small", "MM p.286", SizeCategory.Small, "1/4", 1, 2, "5/15/10/-/10/2", 1),
        ("monstrous_centipede_medium", "MM p.286", SizeCategory.Medium, "1/2", 1, 4, "9/15/10/-/10/2", 2),
        ("monstrous_centipede_large", "MM p.286", SizeCategory.Large, "1", 3, 13, "13/15/10/-/10/2", 3),
        ("monstrous_centipede_huge", "MM p.286", SizeCategory.Huge, "2", 6, 33, "17/15/12/-/10/2", 6),
        ("monstrous_centipede_gargantuan", "MM p.286", SizeCategory.Gargantuan, "6", 12, 66, "23/15/12/-/10/2", 10),
        ("monstrous_centipede_colossal", "MM p.286", SizeCategory.Colossal, "9", 24, 132, "27/13/12/-/10/2", 16),
        ("monstrous_scorpion_tiny", "MM p.287-288", SizeCategory.Tiny, "1/4", 1, 4, "3/10/14/-/10/2", 2),
        ("monstrous_scorpion_small", "MM p.287-288", SizeCategory.Small, "1/2", 1, 6, "9/10/14/-/10/2", 3),
        ("monstrous_scorpion_medium", "MM p.287-288", SizeCategory.Medium, "1", 2, 13, "13/10/14/-/10/2", 4),
        ("monstrous_scorpion_large", "MM p.287-288", SizeCategory.Large, "3", 5, 32, "19/10/14/-/10/2", 7),
        ("monstrous_scorpion_huge", "MM p.287-288", SizeCategory.Huge, "7", 10, 75, "23/10/16/-/10/2", 12),
        ("monstrous_scorpion_gargantuan", "MM p.287-288", SizeCategory.Gargantuan, "10", 20, 150, "31/10/16/-/10/2", 18),
        ("monstrous_scorpion_colossal", "MM p.287-288", SizeCategory.Colossal, "12", 40, 300, "35/8/16/-/10/2", 25),
        ("monstrous_spider_tiny", "MM p.288-289", SizeCategory.Tiny, "1/4", 1, 2, "3/17/10/-/10/2", 0),
        ("monstrous_spider_small", "MM p.288-289", SizeCategory.Small, "1/2", 1, 4, "7/17/10/-/10/2", 0),
        ("monstrous_spider_medium", "MM p.288-289", SizeCategory.Medium, "1", 2, 11, "11/17/12/-/10/2", 1),
        ("monstrous_spider_large", "MM p.288-289", SizeCategory.Large, "2", 4, 22, "15/17/12/-/10/2", 2),
        ("monstrous_spider_huge", "MM p.288-289", SizeCategory.Huge, "5", 8, 52, "19/17/14/-/10/2", 5),
        ("monstrous_spider_gargantuan", "MM p.288-289", SizeCategory.Gargantuan, "8", 16, 104, "25/17/14/-/10/2", 10),
        ("monstrous_spider_colossal", "MM p.288-289", SizeCategory.Colossal, "11", 32, 208, "31/15/14/-/10/2", 18),
    };

    private static void TestStatBlocks()
    {
        Debug.Log("--- Creature entries against their MM stat blocks ---");
        foreach (var e in StatBlocks)
        {
            NPCDefinition d = NPCDatabase.Get(e.id);
            if (!CheckBlock(d, e.id, e.page, e.size, e.cr, e.hd, e.hp, e.scores, e.naturalArmor))
                continue;
            if (d.CreatureType == "Vermin")
                Assert(d.IsMindless, $"{e.id} is mindless (vermin, {e.page})");
        }
    }

    /// <summary>One block in one assertion; false when the entry is missing.</summary>
    private static bool CheckBlock(NPCDefinition d, string id, string page, SizeCategory size, string cr, int hd, int hp, string scores, int naturalArmor)
    {
        if (d == null)
        {
            Assert(false, $"{id} is registered ({page})");
            return false;
        }
        string S(int v) => v == CharacterStats.NO_SCORE ? "-" : v.ToString();
        string got = $"{d.SizeCategory}, CR {d.ChallengeRating}, {d.HitDice} HD, {d.BaseHitDieHP} hp, {S(d.STR)}/{S(d.DEX)}/{S(d.CON)}/{S(d.INT)}/{S(d.WIS)}/{S(d.CHA)}, natural +{d.NaturalArmorBonus}";
        string want = $"{size}, CR {cr}, {hd} HD, {hp} hp, {scores}, natural +{naturalArmor}";
        Assert(got == want, $"{id}: {want} ({page})", "got " + got);
        return true;
    }

    /// <summary>
    /// The true dragons up to adult: (id, printed page of the age table, size, CR, HD, hp, Str/Dex/Con/Int/Wis/Cha, natural
    /// armor, spell resistance). The young adult silver is the MM p.87 sample: Toughness (+3 hp) and Improved Natural Armor (+1).
    /// </summary>
    private static readonly (string id, int page, SizeCategory size, string cr, int hd, int hp, string scores, int naturalArmor, int sr)[] Dragons =
    {
        ("dragon_black_wyrmling", 70, SizeCategory.Tiny, "3", 4, 30, "11/10/13/8/11/8", 3, 0),
        ("dragon_black_very_young", 70, SizeCategory.Small, "4", 7, 52, "13/10/13/8/11/8", 6, 0),
        ("dragon_black_young", 70, SizeCategory.Medium, "5", 10, 85, "15/10/15/10/11/10", 9, 0),
        ("dragon_black_juvenile", 70, SizeCategory.Medium, "7", 13, 110, "17/10/15/10/11/10", 12, 0),
        ("dragon_black_young_adult", 70, SizeCategory.Large, "9", 16, 152, "19/10/17/12/13/12", 15, 17),
        ("dragon_black_adult", 70, SizeCategory.Large, "11", 19, 199, "23/10/19/12/13/12", 18, 18),
        ("dragon_blue_wyrmling", 73, SizeCategory.Small, "3", 6, 45, "13/10/13/10/11/10", 5, 0),
        ("dragon_blue_very_young", 73, SizeCategory.Medium, "4", 9, 76, "15/10/15/10/11/10", 8, 0),
        ("dragon_blue_young", 73, SizeCategory.Medium, "6", 12, 102, "17/10/15/12/13/12", 11, 0),
        ("dragon_blue_juvenile", 73, SizeCategory.Large, "8", 15, 142, "19/10/17/14/15/14", 14, 0),
        ("dragon_blue_young_adult", 73, SizeCategory.Large, "11", 18, 189, "23/10/19/14/15/14", 17, 19),
        ("dragon_blue_adult", 73, SizeCategory.Huge, "14", 21, 241, "27/10/21/16/17/16", 20, 21),
        ("dragon_green_wyrmling", 74, SizeCategory.Small, "3", 5, 37, "13/10/13/10/11/10", 4, 0),
        ("dragon_green_very_young", 74, SizeCategory.Medium, "4", 8, 68, "15/10/15/10/11/10", 7, 0),
        ("dragon_green_young", 74, SizeCategory.Medium, "5", 11, 93, "17/10/15/12/13/12", 10, 0),
        ("dragon_green_juvenile", 74, SizeCategory.Large, "8", 14, 133, "19/10/17/14/15/14", 13, 0),
        ("dragon_green_young_adult", 74, SizeCategory.Large, "11", 17, 178, "23/10/19/14/15/14", 16, 19),
        ("dragon_green_adult", 74, SizeCategory.Huge, "13", 20, 230, "27/10/21/16/17/16", 19, 21),
        ("dragon_red_wyrmling", 75, SizeCategory.Medium, "4", 7, 59, "17/10/15/10/11/10", 6, 0),
        ("dragon_red_very_young", 75, SizeCategory.Large, "5", 10, 95, "21/10/17/12/13/12", 9, 0),
        ("dragon_red_young", 75, SizeCategory.Large, "7", 13, 123, "25/10/17/12/13/12", 12, 0),
        ("dragon_red_juvenile", 75, SizeCategory.Large, "10", 16, 168, "29/10/19/14/15/14", 15, 0),
        ("dragon_red_young_adult", 75, SizeCategory.Huge, "13", 19, 218, "31/10/21/14/15/14", 18, 19),
        ("dragon_red_adult", 75, SizeCategory.Huge, "15", 22, 253, "33/10/21/16/19/16", 21, 21),
        ("dragon_white_wyrmling", 77, SizeCategory.Tiny, "2", 3, 22, "11/10/13/6/11/6", 2, 0),
        ("dragon_white_very_young", 77, SizeCategory.Small, "3", 6, 45, "13/10/13/6/11/6", 5, 0),
        ("dragon_white_young", 77, SizeCategory.Medium, "4", 9, 76, "15/10/15/6/11/6", 8, 0),
        ("dragon_white_juvenile", 77, SizeCategory.Medium, "6", 12, 102, "17/10/15/8/11/8", 11, 0),
        ("dragon_white_young_adult", 77, SizeCategory.Large, "8", 15, 142, "19/10/17/8/11/10", 14, 16),
        ("dragon_white_adult", 77, SizeCategory.Large, "10", 18, 189, "23/10/19/10/11/12", 17, 18),
        ("dragon_brass_wyrmling", 79, SizeCategory.Tiny, "3", 4, 30, "11/10/13/10/11/10", 3, 0),
        ("dragon_brass_very_young", 79, SizeCategory.Small, "4", 7, 52, "13/10/13/10/11/10", 6, 0),
        ("dragon_brass_young", 79, SizeCategory.Medium, "6", 10, 85, "15/10/15/12/13/12", 9, 0),
        ("dragon_brass_juvenile", 79, SizeCategory.Medium, "8", 13, 110, "17/10/15/12/13/12", 12, 0),
        ("dragon_brass_young_adult", 79, SizeCategory.Large, "10", 16, 152, "19/10/17/14/15/14", 15, 18),
        ("dragon_brass_adult", 79, SizeCategory.Large, "12", 19, 199, "23/10/19/14/15/14", 18, 20),
        ("dragon_bronze_wyrmling", 80, SizeCategory.Small, "3", 6, 45, "13/10/13/14/15/14", 5, 0),
        ("dragon_bronze_very_young", 80, SizeCategory.Medium, "5", 9, 76, "15/10/15/14/15/14", 8, 0),
        ("dragon_bronze_young", 80, SizeCategory.Medium, "7", 12, 102, "17/10/15/16/17/16", 11, 0),
        ("dragon_bronze_juvenile", 80, SizeCategory.Large, "9", 15, 142, "19/10/17/18/19/18", 14, 0),
        ("dragon_bronze_young_adult", 80, SizeCategory.Large, "12", 18, 189, "23/10/19/18/19/18", 17, 20),
        ("dragon_bronze_adult", 80, SizeCategory.Huge, "15", 21, 241, "27/10/21/20/21/20", 20, 22),
        ("dragon_copper_wyrmling", 83, SizeCategory.Tiny, "3", 5, 37, "11/10/13/12/13/12", 4, 0),
        ("dragon_copper_very_young", 83, SizeCategory.Small, "5", 8, 60, "13/10/13/12/13/12", 7, 0),
        ("dragon_copper_young", 83, SizeCategory.Medium, "7", 11, 93, "15/10/15/14/15/14", 10, 0),
        ("dragon_copper_juvenile", 83, SizeCategory.Medium, "9", 14, 119, "17/10/15/14/15/14", 13, 0),
        ("dragon_copper_young_adult", 83, SizeCategory.Large, "11", 17, 161, "19/10/17/16/17/16", 16, 19),
        ("dragon_copper_adult", 83, SizeCategory.Large, "14", 20, 210, "23/10/19/16/17/16", 19, 21),
        ("dragon_gold_wyrmling", 84, SizeCategory.Medium, "5", 8, 68, "17/10/15/14/15/14", 7, 0),
        ("dragon_gold_very_young", 84, SizeCategory.Large, "7", 11, 104, "21/10/17/16/17/16", 10, 0),
        ("dragon_gold_young", 84, SizeCategory.Large, "9", 14, 133, "25/10/17/16/17/16", 13, 0),
        ("dragon_gold_juvenile", 84, SizeCategory.Large, "11", 17, 178, "29/10/19/18/19/18", 16, 0),
        ("dragon_gold_young_adult", 84, SizeCategory.Huge, "14", 20, 230, "31/10/21/18/19/18", 19, 21),
        ("dragon_gold_adult", 84, SizeCategory.Huge, "16", 23, 264, "33/10/21/20/21/20", 22, 23),
        ("dragon_silver_wyrmling", 87, SizeCategory.Small, "4", 7, 52, "13/10/13/14/15/14", 6, 0),
        ("dragon_silver_very_young", 87, SizeCategory.Medium, "5", 10, 85, "15/10/15/14/15/14", 9, 0),
        ("dragon_silver_young", 87, SizeCategory.Medium, "7", 13, 110, "17/10/15/16/17/16", 12, 0),
        ("dragon_silver_juvenile", 87, SizeCategory.Large, "10", 16, 152, "19/10/17/18/19/18", 15, 0),
        ("dragon_silver_young_adult", 87, SizeCategory.Large, "13", 19, 202, "23/10/19/18/19/18", 19, 20),
        ("dragon_silver_adult", 87, SizeCategory.Huge, "15", 22, 253, "27/10/21/20/21/20", 21, 22),
    };

    private static void TestDragons()
    {
        Debug.Log("--- The ten true dragons, wyrmling to adult, against the MM age tables ---");
        Assert(Dragons.Length == 60, "60 dragon rows");
        foreach (var e in Dragons)
        {
            NPCDefinition d = NPCDatabase.Get(e.id);
            if (!CheckBlock(d, e.id, "MM p." + e.page, e.size, e.cr, e.hd, e.hp, e.scores, e.naturalArmor))
                continue;
            Assert(d.SpellResistance == e.sr && d.BAB == e.hd, $"{e.id}: SR {e.sr}, base attack +{e.hd} (MM p.{e.page})", $"got SR {d.SpellResistance}, +{d.BAB}");
        }
    }

    /// <summary>
    /// The sample lycanthropes share one 1st-level human warrior (Str 13, Dex 11, Con 12, Int 10, Wis 9, Cha 8; MM p.170-175);
    /// the animal adds its Dexterity and the template +2 Wisdom. Checked where the game's entry follows it.
    /// </summary>
    private static void TestLycanthropeBases()
    {
        foreach ((string id, int dex, string page) in new[]
                 {
                     ("werewolf", 15, "MM p.175"), ("wererat", 17, "MM p.173"), ("weretiger", 15, "MM p.174"),
                 })
        {
            NPCDefinition d = NPCDatabase.Get(id);
            Assert(d != null && d.DEX == dex, $"{id} hybrid Dex {dex} ({page})", d == null ? "missing" : "got " + d.DEX);
        }
        foreach (string id in new[] { "werewolf", "wererat", "wereboar", "weretiger", "werebear" })
        {
            NPCDefinition d = NPCDatabase.Get(id);
            Assert(d != null && d.WIS == 11, $"{id} hybrid Wis 11 (MM p.170-175)", d == null ? "missing" : "got " + d.WIS);
        }
        NPCDefinition wolf = NPCDatabase.Get("werewolf");
        Assert(wolf != null && $"{wolf.STR}/{wolf.DEX}/{wolf.CON}/{wolf.INT}/{wolf.WIS}/{wolf.CHA}" == "15/15/16/10/11/8" && wolf.NaturalArmorBonus == 4,
            "werewolf hybrid 15/15/16/10/11/8, natural +4 (MM p.175)");
        foreach (string feat in new[] { "Improved Initiative", "Iron Will", "Stealthy", "Track", "Weapon Focus (bite)" })
            Assert(wolf != null && wolf.Feats.FindAll(f => f == feat).Count == 1, $"werewolf has {feat} once (MM p.175)");
    }

    /// <summary>(poison id, page, Fort DC, ability, initial and secondary damage, the creatures that deliver it).</summary>
    private static readonly (string poison, string page, int dc, AbilityType ability, string initial, string secondary, string[] creatures)[] NaturalPoisons =
    {
        ("tiny_centipede_poison", "MM p.287", 10, AbilityType.DEX, "1", "1", new[] { "monstrous_centipede_tiny" }),
        ("small_monstrous_centipede_poison", "MM p.287", 10, AbilityType.DEX, "1d2", "1d2", new[] { "monstrous_centipede_small" }),
        ("medium_centipede_poison", "MM p.287", 10, AbilityType.DEX, "1d3", "1d3", new[] { "monstrous_centipede_medium", "giant_centipede" }),
        ("large_centipede_poison", "MM p.287", 11, AbilityType.DEX, "1d4", "1d4", new[] { "monstrous_centipede_large" }),
        ("huge_centipede_poison", "MM p.287", 14, AbilityType.DEX, "1d6", "1d6", new[] { "monstrous_centipede_huge" }),
        ("gargantuan_centipede_poison", "MM p.287", 17, AbilityType.DEX, "1d8", "1d8", new[] { "monstrous_centipede_gargantuan" }),
        ("colossal_centipede_poison", "MM p.287", 23, AbilityType.DEX, "2d6", "2d6", new[] { "monstrous_centipede_colossal" }),
        ("tiny_scorpion_poison", "MM p.288", 12, AbilityType.CON, "1", "1", new[] { "monstrous_scorpion_tiny" }),
        ("small_scorpion_poison", "MM p.288", 12, AbilityType.CON, "1d2", "1d2", new[] { "monstrous_scorpion_small" }),
        ("medium_scorpion_poison", "MM p.288", 13, AbilityType.CON, "1d3", "1d3", new[] { "monstrous_scorpion_medium" }),
        ("large_scorpion_poison", "MM p.288", 14, AbilityType.CON, "1d4", "1d4", new[] { "monstrous_scorpion_large" }),
        ("huge_scorpion_poison", "MM p.288", 18, AbilityType.CON, "1d6", "1d6", new[] { "monstrous_scorpion_huge" }),
        ("gargantuan_scorpion_poison", "MM p.288", 23, AbilityType.CON, "1d8", "1d8", new[] { "monstrous_scorpion_gargantuan" }),
        ("colossal_scorpion_poison", "MM p.288", 33, AbilityType.CON, "1d10", "1d10", new[] { "monstrous_scorpion_colossal" }),
        ("tiny_spider_poison", "MM p.289", 10, AbilityType.STR, "1d2", "1d2", new[] { "monstrous_spider_tiny" }),
        ("small_spider_poison", "MM p.289", 10, AbilityType.STR, "1d3", "1d3", new[] { "monstrous_spider_small" }),
        ("medium_spider_poison", "MM p.288", 12, AbilityType.STR, "1d4", "1d4", new[] { "monstrous_spider_medium" }),
        ("spider_swarm_poison", "MM p.239-240", 11, AbilityType.STR, "1d3", "1d3", new[] { "spider_swarm" }),
        ("large_spider_poison", "MM p.289", 13, AbilityType.STR, "1d6", "1d6", new[] { "monstrous_spider_large" }),
        ("huge_spider_poison", "MM p.289", 16, AbilityType.STR, "1d8", "1d8", new[] { "monstrous_spider_huge" }),
        ("gargantuan_spider_poison", "MM p.289", 20, AbilityType.STR, "2d6", "2d6", new[] { "monstrous_spider_gargantuan" }),
        ("colossal_spider_poison", "MM p.289", 28, AbilityType.STR, "2d8", "2d8", new[] { "monstrous_spider_colossal" }),
        ("small_viper_poison", "MM p.281", 10, AbilityType.CON, "1d6", "1d6", new[] { "small_viper", "viper_small" }),
        ("purple_worm_sting", "MM p.212", 25, AbilityType.STR, "1d6", "2d6", new[] { "purple_worm" }),
        ("hellwasp_swarm_poison", "MM p.238", 18, AbilityType.DEX, "1d6", "1d6", new[] { "hellwasp_swarm" }),
    };

    private static void TestNaturalPoisons()
    {
        Debug.Log("--- Natural poisons: DC and damage as printed, and delivered by their creatures' attacks ---");
        foreach (var e in NaturalPoisons)
        {
            PoisonData p = PoisonDatabase.GetPoison(e.poison);
            bool ok = p != null && p.FortitudeDC == e.dc && Deals(p.InitialDamage, e.ability, e.initial) && Deals(p.SecondaryDamage, e.ability, e.secondary);
            Assert(ok, $"{e.poison}: Fort DC {e.dc}, {e.initial}/{e.secondary} {e.ability} ({e.page})",
                p == null ? "not in PoisonDatabase" : $"DC {p.FortitudeDC}, {p.InitialDamage?[0].DamageAmount}/{p.SecondaryDamage?[0].DamageAmount} {p.InitialDamage?[0].Ability}");
            foreach (string id in e.creatures)
                Assert(PoisonIds(NPCDatabase.Get(id)).Contains(e.poison), $"{id} delivers {e.poison} ({e.page})", string.Join(",", PoisonIds(NPCDatabase.Get(id))));
        }

        // An id with no poison behind it does nothing and says nothing.
        var unresolved = new List<string>();
        foreach (NPCDefinition d in NPCDatabase.AllNPCs)
            foreach (string id in PoisonIds(d))
                if (PoisonDatabase.GetPoison(id) == null)
                    unresolved.Add(d.Id + ": " + id);
        Assert(unresolved.Count == 0, "every poison id in the creature data is in PoisonDatabase", string.Join("; ", unresolved));
    }

    /// <summary>
    /// DMG Table 8-3 (p.297): type, DC, ability damage (0 = none; * = drain) and price. Unconsciousness and paralysis are
    /// effects, not ability damage, so they read 0 here; the sassone leaf's hit point damage has no field and is left out.
    /// </summary>
    private static readonly (string id, PoisonType type, int dc, string initial, string secondary, int price)[] DmgPoisons =
    {
        ("nitharit", PoisonType.Contact, 13, "0", "3d6 CON", 650),
        ("malyss_root_paste", PoisonType.Contact, 16, "1 DEX", "2d4 DEX", 500),
        ("terinav_root", PoisonType.Contact, 16, "1d6 DEX", "2d6 DEX", 750),
        ("black_lotus_extract", PoisonType.Contact, 20, "3d6 CON", "3d6 CON", 4500),
        ("dragon_bile", PoisonType.Contact, 26, "3d6 STR", "0", 1500),
        ("striped_toadstool", PoisonType.Ingested, 11, "1 WIS", "2d6 WIS + 1d4 INT", 180),
        ("arsenic", PoisonType.Ingested, 13, "1 CON", "1d8 CON", 120),
        ("id_moss", PoisonType.Ingested, 14, "1d4 INT", "2d6 INT", 125),
        ("oil_of_taggit", PoisonType.Ingested, 15, "0", "0", 90),
        ("lich_dust", PoisonType.Ingested, 17, "2d6 STR", "1d6 STR", 250),
        ("dark_reaver_powder", PoisonType.Ingested, 18, "2d6 CON", "1d6 CON + 1d6 STR", 300),
        ("ungol_dust", PoisonType.Inhaled, 15, "1 CHA", "1d6 CHA + 1 CHA*", 1000),
        ("insanity_mist", PoisonType.Inhaled, 15, "1d4 WIS", "2d6 WIS", 1500),
        ("burnt_othur_fumes", PoisonType.Inhaled, 18, "1 CON*", "3d6 CON", 2100),
        ("black_adder_venom", PoisonType.Injury, 11, "1d6 CON", "1d6 CON", 120),
        ("small_centipede_poison", PoisonType.Injury, 11, "1d2 DEX", "1d2 DEX", 90),
        ("bloodroot", PoisonType.Injury, 12, "0", "1d4 CON + 1d3 WIS", 100),
        ("drow_poison", PoisonType.Injury, 13, "0", "0", 75),
        ("greenblood_oil", PoisonType.Injury, 13, "1 CON", "1d2 CON", 100),
        ("blue_whinnis", PoisonType.Injury, 14, "1 CON", "0", 120),
        ("medium_spider_venom", PoisonType.Injury, 14, "1d4 STR", "1d4 STR", 150),
        ("shadow_essence", PoisonType.Injury, 17, "1 STR*", "2d6 STR", 250),
        ("wyvern_poison", PoisonType.Injury, 17, "2d6 CON", "2d6 CON", 3000),
        ("large_scorpion_venom", PoisonType.Injury, 18, "1d6 STR", "1d6 STR", 200),
        ("giant_wasp_poison", PoisonType.Injury, 18, "1d6 DEX", "1d6 DEX", 210),
        ("deathblade", PoisonType.Injury, 20, "1d6 CON", "2d6 CON", 1800),
        ("purple_worm_poison", PoisonType.Injury, 24, "1d6 STR", "2d6 STR", 700),
    };

    private static void TestDmgPoisons()
    {
        Debug.Log("--- The poisons of DMG Table 8-3 ---");
        foreach (var e in DmgPoisons)
        {
            PoisonData p = PoisonDatabase.GetPoison(e.id);
            Assert(p != null && p.Type == e.type && p.FortitudeDC == e.dc && AbilityDamageText(p.InitialDamage) == e.initial
                   && AbilityDamageText(p.SecondaryDamage) == e.secondary && p.PriceInGold == e.price,
                $"{e.id}: {e.type} DC {e.dc}, {e.initial} / {e.secondary}, {e.price} gp (DMG p.297)",
                p == null ? "not in PoisonDatabase" : $"{p.Type} DC {p.FortitudeDC}, {AbilityDamageText(p.InitialDamage)} / {AbilityDamageText(p.SecondaryDamage)}, {p.PriceInGold} gp");
        }
    }

    private static string AbilityDamageText(List<AbilityDamageEffect> damage)
    {
        var parts = new List<string>();
        if (damage != null)
            foreach (AbilityDamageEffect d in damage)
                if (d != null && d.DamageAmount != "0")
                    parts.Add(d.DamageAmount + " " + d.Ability + (d.IsDrain ? "*" : ""));
        return parts.Count == 0 ? "0" : string.Join(" + ", parts);
    }

    private static bool Deals(List<AbilityDamageEffect> damage, AbilityType ability, string amount)
        => damage != null && damage.Count == 1 && damage[0].Ability == ability && damage[0].DamageAmount == amount;

    private static List<string> PoisonIds(NPCDefinition d)
    {
        var ids = new List<string>();
        if (d?.NaturalAttacks != null)
            foreach (NaturalAttackDefinition a in d.NaturalAttacks)
                if (a != null && !string.IsNullOrEmpty(a.PoisonOnHitId))
                    ids.Add(a.PoisonOnHitId);
        if (d?.SwarmTraits != null && !string.IsNullOrEmpty(d.SwarmTraits.PoisonId))
            ids.Add(d.SwarmTraits.PoisonId);
        return ids;
    }

    private static void TestAliasNeverReplacesEntry()
    {
        MethodInfo register = typeof(NPCDatabase).GetMethod("RegisterSummonAlias", BindingFlags.NonPublic | BindingFlags.Static);
        Assert(register != null, "NPCDatabase.RegisterSummonAlias exists (reflection)");
        if (register == null)
            return;

        NPCDefinition owl = NPCDatabase.Get("owl");
        register.Invoke(null, new object[] { "owl", "eagle", "Owl" });
        NPCDefinition after = NPCDatabase.Get("owl");
        bool kept = after == owl;
        if (!kept && owl != null)
            NPCDatabase.RegisterExternal(owl); // restore the real entry for the rest of the session
        Assert(kept, "a summon alias never replaces an existing entry (owl stays the MM owl, not an eagle clone)");
    }
}
}
