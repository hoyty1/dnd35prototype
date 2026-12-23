#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Magic
{
/// <summary>
/// Batch 16 step 17 (docs/designs/mm_specials_batch16.md, b16-spell-like-creatures; CRE-015, CRE-017, CRE-195, CRE-176,
/// CRE-205, AI-108): the creatures' spell-like abilities as Monster Manual data (MonsterSpellLikeData,
/// NPCDefinition.SpellLikeAbilities, DragonData's per-age lists) and the PHB p.286 summon rule. RAW applied: each entry's
/// "Spell-Like Abilities" line (uses, caster level, self-only notes; MM p.315), a dragon's abilities by age at its age
/// category or sorcerer caster level, whichever is higher (MM p.69), a spell the game lacks left out at the spawn and
/// listed (DR4, SPL-365), the svirfneblin's +4 racial DC (MM p.132). The data and text checks run in edit or Play mode;
/// the spawn checks (the template unchanged, the slot reset) need a scene GameManager and run in the Play pass.
/// </summary>
public static class SpellLikeDataTests
{
    private static int _passed;
    private static int _failed;

    /// <summary>Every in-scope creature of the plan's F6 list (batch 16 step 17) and the ten mephits, and the couatl (step 19).</summary>
    private static readonly string[] InScope =
    {
        "lantern_archon", "hound_archon", "barghest", "greater_barghest", "drow", "derro", "svirfneblin", "duergar", "imp",
        "quasit", "dretch", "green_hag", "annis", "mind_flayer", "ogre_mage", "yuan_ti_pureblood", "yuan_ti_halfblood",
        "yuan_ti_abomination", "janni", "succubus", "erinyes", "babau", "djinni", "efreeti", "unicorn", "drider",
        "air_mephit", "dust_mephit", "earth_mephit", "fire_mephit", "ice_mephit", "magma_mephit", "ooze_mephit",
        "salt_mephit", "steam_mephit", "water_mephit", "couatl",
        "aboleth", "bearded_devil", "blue_slaad", "bralani", "green_slaad"
    };

    /// <summary>The spells each entry names that the game lacks (DR4; SPL-365), by creature.</summary>
    private static readonly Dictionary<string, string> ExpectedMissing = new Dictionary<string, string>
    {
        { "aboleth", "illusory_wall,mirage_arcana,programmed_image,project_image,veil" },
        { "bearded_devil", "greater_teleport" },
        { "green_slaad", "dispel_law" },
        { "barghest", "misdirection" },
        { "greater_barghest", "misdirection,mass_bulls_strength" },
        { "imp", "commune" },
        { "quasit", "cause_fear_30ft_burst,commune" },
        { "green_hag", "pass_without_trace,tongues,water_breathing" },
        { "ogre_mage", "gaseous_form" },
        { "yuan_ti_pureblood", "animal_trance" },
        { "yuan_ti_halfblood", "animal_trance" },
        { "yuan_ti_abomination", "animal_trance,baleful_polymorph" },
        { "janni", "speak_with_animals,create_food_and_water,ethereal_jaunt,change_size" },
        { "succubus", "ethereal_jaunt,greater_teleport" },
        { "erinyes", "greater_teleport" },
        { "babau", "greater_teleport" },
        { "djinni", "create_food_and_water,create_wine,major_creation,wind_walk,gaseous_form" },
        { "efreeti", "gaseous_form,permanent_image,change_size" },
        { "earth_mephit", "change_size" },
        { "ice_mephit", "chill_metal" },
        { "unicorn", "greater_teleport" },
        { "drider", "clairaudience_clairvoyance" },
    };

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== SPELL-LIKE DATA TESTS (batch 16 step 17) ======");

        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();

        TestEveryEntry();
        TestLists();
        TestMissing();
        TestText();
        TestDragons();
        TestSummonRule();

        if (GameManager.Instance != null)
        {
            TestSpawnAndReset();
            TestBuiltSpellRules();
        }
        else
            Debug.Log("  SKIP: the spawn checks (no scene GameManager; they run in the Play pass)");

        Debug.Log($"====== Results: {_passed} passed, {_failed} failed ======");
    }

    private static string Describe(List<SpellLikeAbility> list)
        => list == null ? "null" : string.Join(",", list.Select(a => a.SpellId + " " + a.DescribeFrequency()
            + (a.CasterLevel > 0 ? " CL" + a.CasterLevel : "") + (a.SelfOnly ? " self" : "") + (a.DcBonus != 0 ? " DC+" + a.DcBonus : "")));

    private static void TestEveryEntry()
    {
        var missingEntries = new List<string>();
        var mismatched = new List<string>();
        foreach (string id in InScope)
        {
            MonsterSpellLikeData.Entry e = MonsterSpellLikeData.Get(id);
            NPCDefinition def = NPCDatabase.Get(id);
            if (e == null || def == null)
            {
                missingEntries.Add(id + (e == null ? " (no data)" : " (no NPC)"));
                continue;
            }
            if (Describe(def.SpellLikeAbilities) != Describe(e.Abilities))
                mismatched.Add(id + ": " + Describe(def.SpellLikeAbilities) + " vs " + Describe(e.Abilities));
            if (!e.Abilities.All(a => a.Source == SpellLikeAbility.SourceCreature))
                mismatched.Add(id + ": a source other than the creature's");
        }
        Assert(missingEntries.Count == 0, "Every in-scope creature has its data and its NPC entry (" + InScope.Length + ")", string.Join("; ", missingEntries));
        Assert(mismatched.Count == 0, "Every entry's SpellLikeAbilities is its data, in the MM's order", string.Join("; ", mismatched));
        Assert(MonsterSpellLikeData.Entries.All(e => InScope.Contains(e.NpcId)) && MonsterSpellLikeData.Entries.Count == InScope.Length,
            "The data holds exactly the in-scope creatures", string.Join(",", MonsterSpellLikeData.Entries.Select(e => e.NpcId)));
        NPCDefinition doppelganger = NPCDatabase.Get("doppelganger");
        Assert(doppelganger != null && (doppelganger.SpellLikeAbilities == null || doppelganger.SpellLikeAbilities.Count == 0),
            "The doppelganger has no spell-like ability: its detect thoughts is supernatural (MM p.67)");
        List<SpellLikeAbility> a1 = MonsterSpellLikeData.For("barghest"), a2 = MonsterSpellLikeData.For("barghest");
        Assert(a1 != null && a2 != null && !ReferenceEquals(a1, a2) && !ReferenceEquals(a1[0], a2[0])
               && !ReferenceEquals(a1[0], MonsterSpellLikeData.Get("barghest").Abilities[0]),
            "For returns a fresh copy each time (the data is never shared, CRE-023)");
        Assert(MonsterSpellLikeData.For("goblin") == null, "A creature with no entry gets null");
    }

    private static void TestLists()
    {
        void Is(string id, string want, string rule)
        {
            string got = Describe(MonsterSpellLikeData.Get(id)?.Abilities);
            Assert(got == want, id + ": " + rule, got);
        }
        Is("lantern_archon", "aid at will CL3,detect_evil at will CL3,continual_flame at will CL3", "aid, detect evil, continual flame at will, CL 3 (MM p.16)");
        Is("hound_archon", "aid at will CL6,continual_flame at will CL6,detect_evil at will CL6,message at will CL6", "aid, continual flame, detect evil, message at will, CL 6 (MM p.17)");
        Is("barghest", "blink at will,levitate at will,misdirection at will,rage at will,charm_monster 1/day,crushing_despair 1/day,dimension_door 1/day",
            "at will blink, levitate, misdirection, rage; 1/day charm monster, crushing despair, dimension door; CL = HD (MM p.22; CRE-320)");
        Is("drow", "dancing_lights 1/day,darkness 1/day,faerie_fire 1/day", "1/day dancing lights, darkness, faerie fire (MM p.103)");
        Is("svirfneblin", "blindness_deafness 1/day DC+4,blur 1/day DC+4,disguise_self 1/day DC+4", "1/day blindness/deafness, blur, disguise self, +4 racial DC (MM p.132)");
        Is("duergar", "enlarge_person 1/day CL3 self,invisibility 1/day CL3 self", "1/day enlarge person and invisibility on itself, CL 3 (MM p.92)");
        Is("imp", "detect_good at will CL6,detect_magic at will CL6,invisibility at will CL6 self,suggestion 1/day CL6,commune 1/day CL12",
            "at will detect good, detect magic, invisibility (self); 1/day suggestion; commune 1/week (MM p.56)");
        Is("dretch", "cause_fear 1/day CL2,stinking_cloud 1/day CL2", "1/day cause fear and stinking cloud, CL 2 (MM p.43; CRE-089)");
        Is("aboleth", "hypnotic_pattern at will CL16,illusory_wall at will CL16,mirage_arcana at will CL16,persistent_image at will CL16,programmed_image at will CL16,project_image at will CL16,veil at will CL16",
            "seven illusions at will, CL 16 (MM p.8)");
        Is("bearded_devil", "greater_teleport at will CL12 self", "at will greater teleport, CL 12 (MM p.52)");
        Is("blue_slaad", "hold_person at will CL8,passwall at will CL8,telekinesis at will CL8,chaos_hammer 1/day CL8",
            "at will hold person, passwall, telekinesis; 1/day chaos hammer, CL 8 (MM p.230)");
        Is("bralani", "blur at will CL6,charm_person at will CL6,gust_of_wind at will CL6,mirror_image at will CL6,wind_wall at will CL6,lightning_bolt 2/day CL6,cure_serious_wounds 2/day CL6",
            "five at will, 2/day lightning bolt and cure serious wounds, CL 6 (MM p.94)");
        Is("green_slaad", "chaos_hammer at will CL9,detect_magic at will CL9,detect_thoughts at will CL9,fear at will CL9,protection_from_law at will CL9,see_invisible at will CL9,shatter at will CL9,dispel_law 3/day CL9,deeper_darkness 3/day CL9,fireball 3/day CL9",
            "seven at will, 3/day dispel law, deeper darkness, fireball, CL 9 (MM p.230)");
        Is("annis", "disguise_self 3/day CL8,fog_cloud 3/day CL8", "3/day disguise self and fog cloud, CL 8 (MM p.143; CRE-154)");
        Is("mind_flayer", "charm_monster at will CL8,detect_thoughts at will CL8,levitate at will CL8,plane_shift at will CL8,suggestion at will CL8",
            "psionics at will, CL 8 (MM p.187)");
        Is("ogre_mage", "darkness at will CL9,invisibility at will CL9,charm_person 1/day CL9,cone_of_cold 1/day CL9,gaseous_form 1/day CL9,sleep 1/day CL9",
            "at will darkness, invisibility; 1/day charm person, cone of cold, gaseous form, sleep; CL 9 (MM p.200)");
        Is("fire_mephit", "scorching_ray 1/hour CL3,heat_metal 1/day CL6", "1/hour scorching ray as a 3rd-level sorcerer, 1/day heat metal CL 6 (MM p.182; CRE-017)");
        Is("efreeti", "detect_magic at will CL12,produce_flame at will CL12,pyrotechnics at will CL12,scorching_ray at will CL12,invisibility 3/day CL12,wall_of_fire 3/day CL12,gaseous_form 1/day CL12,permanent_image 1/day CL12,change_size 2/day CL12",
            "the efreeti's list, CL 12, and its change size 2/day (MM p.116-117)");
        Is("janni", "invisibility 3/day CL12 self,speak_with_animals 3/day CL12,create_food_and_water 1/day CL7,ethereal_jaunt 1/day CL12,change_size 2/day CL12",
            "the janni's list and its change size 2/day (MM p.116-117)");
        Is("earth_mephit", "soften_earth 1/day CL6,change_size 1/hour self", "soften earth 1/day CL 6, change size on itself 1/hour (MM p.182)");
        Is("drider", "dancing_lights 1/day CL6,clairaudience_clairvoyance 1/day CL6,darkness 1/day CL6,detect_good 1/day CL6,detect_law 1/day CL6,detect_magic 1/day CL6,dispel_magic 1/day CL6,faerie_fire 1/day CL6,levitate 1/day CL6,suggestion 1/day CL6",
            "ten abilities 1/day, CL 6 (MM p.90)");
        Is("unicorn", "detect_evil at will,cure_light_wounds 3/day CL5,cure_moderate_wounds 1/day CL5,neutralize_poison 1/day CL8,greater_teleport 1/day self",
            "detect evil at will; cures CL 5; neutralize poison CL 8; greater teleport within its forest (MM p.250)");
        Is("couatl", "detect_chaos at will CL9,detect_evil at will CL9,detect_good at will CL9,detect_law at will CL9,detect_thoughts at will CL9,invisibility at will CL9,plane_shift at will CL9",
            "its psionics at will, CL 9 (MM p.37; step 19)");
        MonsterSpellLikeData.Entry fire = MonsterSpellLikeData.Get("fire_mephit");
        Assert(fire != null && fire.Abilities[0].PerHour && !fire.Abilities[1].PerHour, "A mephit's 1/hour ability is per hour (DR1: once per encounter)");
        MonsterSpellLikeData.Entry dretch = MonsterSpellLikeData.Get("dretch");
        Assert(dretch != null && dretch.NotSpells.Contains("summon tanar'ri"), "The dretch's summon tanar'ri is listed as no spell (it stays text)");
        // Change size is enlarge or reduce person that also works on the creature itself (an outsider): a spell variant
        // left out (DR4, delegated RAW reading 2026-12-03), never named as no spell.
        Assert(new[] { "janni", "efreeti", "earth_mephit" }.All(id => MonsterSpellLikeData.Get(id) != null
                   && MonsterSpellLikeData.Get(id).Abilities.Any(a => a.SpellId == MonsterSpellLikeData.ChangeSize)
                   && !MonsterSpellLikeData.Get(id).NotSpells.Any(n => n.StartsWith("change size", StringComparison.OrdinalIgnoreCase))),
            "The genies' and the earth mephit's change size is a variant ability, not a non-spell (MM p.116-117, p.182)");
        MonsterSpellLikeData.Entry efreeti = MonsterSpellLikeData.Get("efreeti");
        SpellLikeAbility ray = efreeti?.Abilities.FirstOrDefault(a => a.SpellId == SpellNames.SCORCHING_RAY);
        Assert(ray != null && ray.Notes == "1 ray only", "The efreeti's scorching ray keeps its one-ray limit (MM p.116; SPL-125's fix must read it)");
    }

    private static void TestMissing()
    {
        var wrong = new List<string>();
        var allMissing = new HashSet<string>();
        foreach (string id in InScope)
        {
            MonsterSpellLikeData.Entry e = MonsterSpellLikeData.Get(id);
            if (e == null)
                continue;
            List<string> missing = MonsterSpellLikeData.MissingSpellIds(e.Abilities);
            foreach (string m in missing)
                allMissing.Add(m);
            string want = ExpectedMissing.TryGetValue(id, out string w) ? w : "";
            if (string.Join(",", missing) != want)
                wrong.Add(id + ": " + string.Join(",", missing) + " (want " + want + ")");
        }
        Assert(wrong.Count == 0, "Each entry's left-out spells are exactly the ones the game lacks (DR4; SPL-365)", string.Join("; ", wrong));
        Assert(allMissing.All(m => SpellDatabase.GetSpell(m) == null), "No listed left-out spell is in SpellDatabase", string.Join(",", allMissing));
        Assert(!allMissing.Contains(SpellNames.FAERIE_FIRE) && !allMissing.Contains(SpellNames.DEEPER_DARKNESS) && !allMissing.Contains(SpellNames.SUGGESTION),
            "Faerie fire, deeper darkness and suggestion are in the game (Q3, steps 8b and 8c)");

        // GrantAll leaves a missing spell out and grants the rest.
        var stats = new CharacterStats();
        int granted = SpellLikeAbilityRules.GrantAll(stats, MonsterSpellLikeData.For("green_hag"), SpellLikeAbility.SourceCreature);
        Assert(granted == 4 && stats.SpellLikeAbilities.Count == 4 && !stats.SpellLikeAbilities.Has(MonsterSpellLikeData.Tongues),
            "The green hag is granted four of its seven abilities: pass without trace, tongues and water breathing are left out (DR4)",
            granted + " granted");
    }

    private static void TestText()
    {
        var wrong = new List<string>();
        foreach (string id in InScope)
        {
            NPCDefinition def = NPCDatabase.Get(id);
            if (def == null)
                continue;
            string line = MonsterSpellLikeData.Text(id);
            int n = def.SpecialAbilities != null ? def.SpecialAbilities.Count(t => t == line) : 0;
            if (n != 1)
                wrong.Add(id + " prints the data's line " + n + " times");
            if (line == null || !line.StartsWith("Spell-Like Abilities (Sp):", StringComparison.Ordinal))
                wrong.Add(id + ": " + line);
        }
        Assert(wrong.Count == 0, "Every entry prints its data's Spell-Like Abilities line once (the text in step with the data)", string.Join("; ", wrong));

        bool Has(string id, string fragment) => NPCDatabase.Get(id)?.SpecialAbilities?.Any(t => t.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0) == true;
        Assert(!Has("ogre_mage", "Polymorph (Sp)") && !Has("efreeti", "Polymorph (Sp)") && !Has("succubus", "Polymorph (Sp)")
               && Has("ogre_mage", "Change Shape (Su)") && Has("efreeti", "Change Shape (Su)") && Has("succubus", "Change Shape (Su)"),
            "The ogre mage, efreeti and succubus change shape (Su), no polymorph spell-like ability (MM p.200, p.116, p.48)");
        Assert(!Has("imp", "Invisibility (Su)") && !Has("quasit", "Invisibility (Su)") && !Has("hound_archon", "Detect Evil (Su)"),
            "The imp's and quasit's invisibility and the hound archon's detect evil are spell-like, not supernatural (MM p.56, p.46, p.17)");
        Assert(!Has("yuan_ti_abomination", "Blasphemy") && !Has("yuan_ti_abomination", "All halfblood SLAs"),
            "The abomination's list is its own: no blasphemy, not the halfblood's at will (MM p.265; CRE-195)");
        Assert(!Has("annis", "alter self") && Has("annis", "3/day—disguise self, fog cloud"), "The annis: 3/day disguise self and fog cloud (MM p.143; CRE-154)");
        Assert(Has("dretch", "cause fear") && !Has("dretch", "scare"), "The dretch: cause fear, not scare (MM p.43; CRE-089)");
        Assert(Has("svirfneblin", "blindness/deafness"), "The svirfneblin's blindness/deafness is printed (MM p.132)");
        Assert(Has("barghest", "rage"), "The barghest's rage is printed (MM p.22; CRE-320)");

        // Each non-spell (Sp) ability is named once: by the data's line, not again by a hand-written line beside it.
        var repeated = new List<string>();
        foreach (string id in InScope)
        {
            MonsterSpellLikeData.Entry e = MonsterSpellLikeData.Get(id);
            NPCDefinition def = NPCDatabase.Get(id);
            if (e == null || def == null || def.SpecialAbilities == null)
                continue;
            string line = MonsterSpellLikeData.Text(id);
            foreach (string n in e.NotSpells)
            {
                int paren = n.IndexOf(" (", StringComparison.Ordinal);
                string name = paren > 0 ? n.Substring(0, paren) : n;
                foreach (string t in def.SpecialAbilities)
                    if (t != line && t.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                        repeated.Add(id + ": '" + name + "' in '" + t + "'");
            }
        }
        Assert(repeated.Count == 0, "No hand-written line repeats a non-spell ability the data's line names", string.Join("; ", repeated));
        Assert(!Has("yuan_ti_halfblood", "pureblood SLAs"), "The halfblood's list is its own, not the pureblood's (MM p.264)");
    }

    private static void TestDragons()
    {
        string D(DragonType t, DragonAgeCategory a, int sorc) => Describe(MonsterSpellLikeData.ForDragon(t, a, sorc));
        Assert(D(DragonType.Gold, DragonAgeCategory.Young, 1) == "" && D(DragonType.Gold, DragonAgeCategory.Juvenile, 1) == "bless 3/day CL4",
            "Gold: bless 3/day from the juvenile age, CL = the age category 4 when it is higher (MM p.69, p.85)",
            D(DragonType.Gold, DragonAgeCategory.Juvenile, 1));
        Assert(D(DragonType.Gold, DragonAgeCategory.Juvenile, 7) == "bless 3/day CL7", "CL = the sorcerer caster level when it is higher (MM p.69)");
        Assert(D(DragonType.Red, DragonAgeCategory.Juvenile, 0) == "locate_object 4/day CL4" && D(DragonType.Red, DragonAgeCategory.Adult, 0) == "locate_object 6/day CL6",
            "Red: locate object once per day per age category (MM p.76)", D(DragonType.Red, DragonAgeCategory.Adult, 0));
        Assert(D(DragonType.Black, DragonAgeCategory.Young, 0) == "" && D(DragonType.Black, DragonAgeCategory.Juvenile, 0) == "darkness 3/day CL4",
            "Black: darkness 3/day from the juvenile age (MM p.72)");
        Assert(D(DragonType.Blue, DragonAgeCategory.Wyrmling, 0) == "create_water 3/day CL1"
               && D(DragonType.Blue, DragonAgeCategory.Adult, 0) == "create_water 3/day CL6,ventriloquism 3/day CL6",
            "Blue: create water at every age, ventriloquism from adult (MM p.73)");
        Assert(D(DragonType.Green, DragonAgeCategory.YoungAdult, 0) == "" && D(DragonType.Green, DragonAgeCategory.Adult, 0) == "suggestion 3/day CL6",
            "Green: suggestion 3/day from adult (MM p.75)");
        Assert(D(DragonType.White, DragonAgeCategory.Adult, 0) == "fog_cloud 3/day CL6,gust_of_wind 3/day CL6", "White: fog cloud from juvenile, gust of wind from adult (MM p.78)");
        Assert(D(DragonType.Brass, DragonAgeCategory.Wyrmling, 0) == "speak_with_animals at will CL1"
               && MonsterSpellLikeData.MissingSpellIds(MonsterSpellLikeData.ForDragon(DragonType.Brass, DragonAgeCategory.Wyrmling, 0)).SequenceEqual(new[] { "speak_with_animals" }),
            "Brass: speak with animals at will at every age, left out at the spawn (DR4; SPL-363)");
        Assert(D(DragonType.Copper, DragonAgeCategory.Adult, 0) == "stone_shape 2/day CL6" && D(DragonType.Silver, DragonAgeCategory.Adult, 0) == "fog_cloud 3/day CL6,feather_fall 2/day CL6",
            "Copper: stone shape from adult; silver: feather fall from juvenile, fog cloud from adult (MM p.83, p.87)");

        // Every registered dragon's definition carries its age's list (CRE-015: the stand-in template lists are gone).
        var wrong = new List<string>();
        int checkedDefs = 0;
        foreach (DragonType t in Enum.GetValues(typeof(DragonType)))
        {
            foreach (DragonAgeCategory a in Enum.GetValues(typeof(DragonAgeCategory)))
            {
                NPCDefinition def = NPCDatabase.Get(DragonData.GetNPCId(t, a));
                if (def == null)
                    continue;
                checkedDefs++;
                List<SpellLikeAbility> list = def.SpellLikeAbilities ?? new List<SpellLikeAbility>();
                List<SpellLikeAbility> want = MonsterSpellLikeData.ForDragon(t, a, 0);
                string got = string.Join(",", list.Select(x => x.SpellId + " " + x.DescribeFrequency()));
                string exp = string.Join(",", want.Select(x => x.SpellId + " " + x.DescribeFrequency()));
                if (got != exp || list.Any(x => x.CasterLevel < (int)a))
                    wrong.Add(def.Id + ": " + got + " (want " + exp + ")");
            }
        }
        Assert(checkedDefs > 0 && wrong.Count == 0, "Every dragon definition has its age's abilities at a caster level of at least its age category (" + checkedDefs + " checked)", string.Join("; ", wrong));
    }

    private static void TestSummonRule()
    {
        string[] forbidden = { SpellNames.SUMMON_MONSTER_1, SpellNames.SUMMON_NATURES_ALLY_2, SpellNames.DIMENSION_DOOR, SpellNames.PLANE_SHIFT,
            MonsterSpellLikeData.GreaterTeleport, MonsterSpellLikeData.EtherealJaunt };
        Assert(forbidden.All(s => SpellLikeAbilityRules.SummonForbiddenSpellIds.Contains(s)),
            "A summon's summoning, teleportation and planar travel abilities are listed (PHB p.286)");
        Assert(SpellLikeAbilityRules.SummonForbiddenSpellIds.Contains(SpellNames.BLINK) && SpellLikeAbilityRules.SummonForbiddenSpellIds.Contains(SpellNames.INSECT_PLAGUE),
            "Blink (to the Ethereal Plane, PHB p.206) and insect plague (it conjures swarms, PHB p.244) are listed (delegated RAW reading 2026-12-03)");
        Assert(!SpellLikeAbilityRules.SummonForbiddenSpellIds.Contains(SpellNames.AID) && !SpellLikeAbilityRules.SummonForbiddenSpellIds.Contains(SpellNames.LEVITATE),
            "Aid and levitate are not");
        Assert(!SpellLikeAbilityRules.IsSummonedTravelOrConjuring(null, SpellNames.DIMENSION_DOOR), "No caster, no refusal");
    }

    private static void TestSpawnAndReset()
    {
        GameManager gm = GameManager.Instance;
        GameObject go = null;
        try
        {
            NPCDefinition template = NPCDatabase.Get("barghest");
            string before = Describe(template.SpellLikeAbilities);
            go = new GameObject("SpellLikeDataTests_barghest");
            CharacterController b = go.AddComponent<CharacterController>();
            gm.InitializeNPCFromDefinition(b, template, new Vector2Int(-70, -70), null, null);
            SpellLikeAbilityState state = SpellLikeAbilityRules.StateOf(b);
            Assert(state != null && state.Count == 6 && !state.Has(MonsterSpellLikeData.Misdirection) && state.UsesLeft(SpellNames.CHARM_MONSTER) == 1,
                "A spawned barghest is granted six abilities with full uses, misdirection left out (DR4)", state != null ? Describe(state.Abilities.ToList()) : "null");
            SpellLikeAbilityRules.Spend(b, SpellNames.CHARM_MONSTER);
            Assert(Describe(template.SpellLikeAbilities) == before && template.SpellLikeAbilities.Count == 7
                   && !ReferenceEquals(state.Get(SpellNames.BLINK), template.SpellLikeAbilities[0]),
                "The database template is unchanged after the spawn and a use (CRE-023)", Describe(template.SpellLikeAbilities));
            Assert(!gm.IsSummonedCreature(b) && SpellLikeAbilityRules.Refusal(b, SpellNames.DIMENSION_DOOR) == null,
                "A barghest that is not summoned may use its dimension door (the PHB p.286 rule is a summon's)");

            b.ResetForNewCreature("SpellLikeDataTests");
            Assert(state.Count == 0, "A reused slot clears the old creature's abilities and uses (CRE-046)");
        }
        finally
        {
            TestHelpers.Cleanup(go);
        }
    }

    private static CharacterController SpawnNpc(string id, Vector2Int cell, List<GameObject> made)
    {
        NPCDefinition def = NPCDatabase.Get(id);
        if (def == null)
            return null;
        var go = new GameObject("SpellLikeDataTests_" + id);
        made.Add(go);
        CharacterController c = go.AddComponent<CharacterController>();
        GameManager.Instance.InitializeNPCFromDefinition(c, def, cell, null, null);
        return c;
    }

    /// <summary>
    /// The two rules this step adds to the shared spell-like path (SpellLikeAbilityRules.BuildSpell, read by the PC's
    /// Monster Abilities list and the AI alike): the svirfneblin's +4 racial DC (MM p.132) and a telepathic user's
    /// language-dependent ability heard without sound (step 8c's delegated RAW reading, MM p.187, p.48).
    /// </summary>
    private static void TestBuiltSpellRules()
    {
        var made = new List<GameObject>();
        try
        {
            CharacterController svirf = SpawnNpc("svirfneblin", new Vector2Int(-72, -72), made);
            SpellData bd = svirf != null ? SpellLikeAbilityRules.BuildSpell(svirf, SpellNames.BLINDNESS_DEAFNESS) : null;
            int baseDc = bd != null ? SpellSaveDCRules.ExplainSpellLikeAbility(svirf.Stats, SpellDatabase.GetSpell(SpellNames.BLINDNESS_DEAFNESS)).Total : 0;
            Assert(bd != null && bd.SaveDC == baseDc + 4,
                "A svirfneblin's blindness/deafness DC is 10 + 2 + its Charisma modifier + 4 racial (MM p.132)", bd != null ? bd.SaveDC + " vs " + baseDc : "null");

            CharacterController flayer = SpawnNpc("mind_flayer", new Vector2Int(-74, -72), made);
            CharacterController imp = SpawnNpc("imp", new Vector2Int(-76, -72), made);
            CharacterController listener = SpawnNpc("goblin", new Vector2Int(-74, -70), made);
            CharacterController beast = SpawnNpc("wolf", new Vector2Int(-76, -70), made);
            Assert(flayer != null && imp != null && listener != null && beast != null, "The telepathy test's creatures spawn");
            if (flayer == null || imp == null || listener == null || beast == null)
                return;
            GameManager.Instance.ApplyCondition(listener, CombatConditionType.Deafened, 10);
            GameManager.Instance.ApplyCondition(beast, CombatConditionType.Deafened, 10);
            SpellData fs = SpellLikeAbilityRules.BuildSpell(flayer, SpellNames.SUGGESTION);
            SpellData isug = SpellLikeAbilityRules.BuildSpell(imp, SpellNames.SUGGESTION);
            Assert(fs != null && fs.SpellLikeTelepathic && isug != null && !isug.SpellLikeTelepathic,
                "The mind flayer's built suggestion is telepathic, the imp's is not (Telepathy100 tag)");
            Assert(fs != null && LanguageDependentRules.SpellProblem(fs, flayer, listener) == null,
                "A mind flayer's suggestion reaches a deafened goblin: telepathy needs no sound");
            Assert(isug != null && LanguageDependentRules.SpellProblem(isug, imp, listener) == LanguageDependentRules.ReasonDeafened,
                "An imp's suggestion does not reach the deafened goblin", isug != null ? LanguageDependentRules.SpellProblem(isug, imp, listener) : "null");
            Assert(fs != null && LanguageDependentRules.SpellProblem(fs, flayer, beast) == LanguageDependentRules.ReasonNoLanguage,
                "A mind flayer's suggestion still needs a language: a wolf (Int 2) is not affected", fs != null ? LanguageDependentRules.SpellProblem(fs, flayer, beast) : "null");
        }
        finally
        {
            TestHelpers.Cleanup(made.ToArray());
        }
    }

    private static void Assert(bool condition, string name, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log("  PASS: " + name);
        }
        else
        {
            _failed++;
            Debug.LogError("  FAIL: " + name + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }
}
}
#endif
