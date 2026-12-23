using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.Character
{
/// <summary>
/// CHR-067 (combat basics steps 10b and 10c, owner answer Q1): the in-scope creatures and the true dragons take their MM
/// Listen, Spot, Hide and Move Silently. Golden rows: for each creature and each of the four skills its MM entry prints, a spawned creature's
/// <see cref="CharacterStats.GetSkillBonus"/> equals the printed total (each row cites its page; the DMG row cites the DMG
/// sample). The data (<see cref="MonsterSkillData"/>) stores ranks only; the total comes from the game's own terms
/// (ability, size on Hide, feats, the race's bonuses, the entry's racial bonuses in the bonus ledger, armor check penalty),
/// so a row that fails shows a term the game computes differently from the MM. A difference the game explains is listed
/// in <see cref="Exceptions"/> with its reason and the total the game gives.
/// <para>Also checked: the definitions carry the data (cloned, never shared; CRE-023), the skeleton and zombie lose it
/// (MM p.226, p.266), the creatures without a four-skill line have none, conditional bonuses stay off the total, the
/// entry's racial bonuses are typed Racial bonuses, and a DMG encounter NPC row's class takes the class's DMG sample
/// ranks. Step 10c adds the coverage check over every id of the DMG tables and summon lists, each entry ranking exactly
/// its printed skills, the dragons' MM p.69 rule, and a celestial and a fiendish summon keeping their base's skills
/// (MM p.31, p.108). The spawn rows need Play mode (a scene GameManager).</para>
/// </summary>
public static class MmSkillTotalsTests
{
    private static int _passed;
    private static int _failed;

    private static readonly Vector2Int SpawnPos = new Vector2Int(-57, -57);

    /// <summary>(id, skill, printed total, page): every four-skill total the in-scope entries and the dragon samples print.</summary>
    private static readonly (string id, string skill, int total, string page)[] Rows =
    {
        ("aboleth", "Listen", 16, "MM p.9"),
        ("aboleth", "Spot", 16, "MM p.9"),
        ("air_mephit", "Hide", 13, "MM p.181"),
        ("air_mephit", "Listen", 6, "MM p.181"),
        ("air_mephit", "Move Silently", 9, "MM p.181"),
        ("air_mephit", "Spot", 6, "MM p.181"),
        ("allip", "Hide", 8, "MM p.10"),
        ("allip", "Listen", 7, "MM p.10"),
        ("allip", "Spot", 7, "MM p.10"),
        ("annis", "Hide", 5, "MM p.143"),
        ("annis", "Listen", 10, "MM p.143"),
        ("annis", "Spot", 10, "MM p.143"),
        ("ape", "Listen", 6, "MM p.268"),
        ("ape", "Spot", 6, "MM p.268"),
        ("arrowhawk_juvenile", "Listen", 7, "MM p.19"),
        ("arrowhawk_juvenile", "Move Silently", 11, "MM p.19"),
        ("arrowhawk_juvenile", "Spot", 7, "MM p.19"),
        ("average_salamander", "Hide", 11, "MM p.219"),
        ("average_salamander", "Listen", 8, "MM p.219"),
        ("average_salamander", "Move Silently", 11, "MM p.219"),
        ("average_salamander", "Spot", 8, "MM p.219"),
        ("average_xorn", "Hide", 10, "MM p.261"),
        ("average_xorn", "Listen", 10, "MM p.261"),
        ("average_xorn", "Move Silently", 10, "MM p.261"),
        ("average_xorn", "Spot", 10, "MM p.261"),
        ("babau", "Hide", 19, "MM p.40"),
        ("babau", "Listen", 19, "MM p.40"),
        ("babau", "Move Silently", 19, "MM p.40"),
        ("badger", "Listen", 3, "MM p.268"),
        ("badger", "Spot", 3, "MM p.268"),
        ("barghest", "Hide", 11, "MM p.23"),
        ("barghest", "Listen", 11, "MM p.23"),
        ("barghest", "Move Silently", 10, "MM p.23"),
        ("barghest", "Spot", 11, "MM p.23"),
        ("basilisk", "Hide", 0, "MM p.24"),
        ("basilisk", "Listen", 7, "MM p.24"),
        ("basilisk", "Spot", 7, "MM p.24"),
        ("bat_swarm", "Listen", 11, "MM p.237"),
        ("bat_swarm", "Spot", 11, "MM p.237"),
        ("bearded_devil", "Hide", 11, "MM p.52"),
        ("bearded_devil", "Listen", 9, "MM p.52"),
        ("bearded_devil", "Move Silently", 9, "MM p.52"),
        ("bearded_devil", "Spot", 9, "MM p.52"),
        ("behir", "Hide", 5, "MM p.25"),
        ("behir", "Listen", 4, "MM p.25"),
        ("behir", "Spot", 4, "MM p.25"),
        ("bison", "Listen", 7, "MM p.270"),
        ("bison", "Spot", 5, "MM p.270"),
        ("black_bear", "Listen", 4, "MM p.269"),
        ("black_bear", "Spot", 4, "MM p.269"),
        ("blue_slaad", "Hide", 9, "MM p.229"),
        ("blue_slaad", "Listen", 9, "MM p.229"),
        ("blue_slaad", "Move Silently", 13, "MM p.229"),
        ("blue_slaad", "Spot", 9, "MM p.229"),
        ("boar", "Listen", 7, "MM p.270"),
        ("boar", "Spot", 5, "MM p.270"),
        ("bodak", "Listen", 11, "MM p.28"),
        ("bodak", "Move Silently", 10, "MM p.28"),
        ("bodak", "Spot", 11, "MM p.28"),
        ("bralani", "Hide", 13, "MM p.93"),
        ("bralani", "Listen", 13, "MM p.93"),
        ("bralani", "Move Silently", 13, "MM p.93"),
        ("bralani", "Spot", 13, "MM p.93"),
        ("brown_bear", "Listen", 4, "MM p.269"),
        ("brown_bear", "Spot", 7, "MM p.269"),
        ("bugbear", "Hide", 4, "MM p.29"),
        ("bugbear", "Listen", 4, "MM p.29"),
        ("bugbear", "Move Silently", 6, "MM p.29"),
        ("bugbear", "Spot", 4, "MM p.29"),
        ("carrion_crawler", "Listen", 6, "MM p.30"),
        ("carrion_crawler", "Spot", 6, "MM p.30"),
        ("celestial_lion", "Hide", 3, "MM p.31"),
        ("celestial_lion", "Listen", 5, "MM p.31"),
        ("celestial_lion", "Move Silently", 11, "MM p.31"),
        ("celestial_lion", "Spot", 5, "MM p.31"),
        ("centipede_swarm", "Spot", 4, "MM p.238"),
        ("chain_devil", "Listen", 13, "MM p.53"),
        ("chain_devil", "Spot", 13, "MM p.53"),
        ("chaos_beast", "Hide", 12, "MM p.33"),
        ("chaos_beast", "Listen", 11, "MM p.33"),
        ("chaos_beast", "Spot", 11, "MM p.33"),
        ("choker", "Hide", 10, "MM p.34"),
        ("choker", "Move Silently", 6, "MM p.34"),
        ("chuul", "Hide", 13, "MM p.35"),
        ("chuul", "Listen", 11, "MM p.35"),
        ("chuul", "Spot", 11, "MM p.35"),
        ("cloaker", "Hide", 8, "MM p.36"),
        ("cloaker", "Listen", 13, "MM p.36"),
        ("cloaker", "Move Silently", 12, "MM p.36"),
        ("cloaker", "Spot", 13, "MM p.36"),
        ("cockatrice", "Listen", 7, "MM p.37"),
        ("cockatrice", "Spot", 7, "MM p.37"),
        ("constrictor_snake", "Hide", 10, "MM p.279"),
        ("constrictor_snake", "Listen", 7, "MM p.279"),
        ("constrictor_snake", "Spot", 7, "MM p.279"),
        ("crocodile", "Hide", 7, "MM p.271"),
        ("crocodile", "Listen", 4, "MM p.271"),
        ("crocodile", "Spot", 4, "MM p.271"),
        ("dark_naga", "Listen", 15, "MM p.191"),
        ("dark_naga", "Spot", 15, "MM p.191"),
        ("darkmantle", "Hide", 10, "MM p.38"),
        ("darkmantle", "Listen", 5, "MM p.38"),
        ("darkmantle", "Spot", 5, "MM p.38"),
        ("deinonychus", "Hide", 12, "MM p.60"),
        ("deinonychus", "Listen", 10, "MM p.60"),
        ("deinonychus", "Spot", 10, "MM p.60"),
        ("derro", "Hide", 10, "MM p.49"),
        ("derro", "Listen", 1, "MM p.49"),
        ("derro", "Move Silently", 8, "MM p.49"),
        ("destrachan", "Hide", 8, "MM p.49"),
        ("destrachan", "Listen", 25, "MM p.49"),
        ("destrachan", "Move Silently", 7, "MM p.49"),
        ("digester", "Hide", 9, "MM p.59"),
        ("digester", "Listen", 6, "MM p.59"),
        ("digester", "Spot", 6, "MM p.59"),
        ("dire_ape", "Listen", 5, "MM p.62"),
        ("dire_ape", "Move Silently", 4, "MM p.62"),
        ("dire_ape", "Spot", 6, "MM p.62"),
        ("dire_badger", "Listen", 6, "MM p.62"),
        ("dire_badger", "Spot", 6, "MM p.62"),
        ("dire_bat", "Hide", 4, "MM p.62"),
        ("dire_bat", "Listen", 12, "MM p.62"),
        ("dire_bat", "Move Silently", 11, "MM p.62"),
        ("dire_bat", "Spot", 8, "MM p.62"),
        ("dire_bear", "Listen", 10, "MM p.63"),
        ("dire_bear", "Spot", 10, "MM p.63"),
        ("dire_boar", "Listen", 8, "MM p.63"),
        ("dire_boar", "Spot", 8, "MM p.63"),
        ("dire_rat", "Hide", 8, "MM p.64"),
        ("dire_rat", "Listen", 4, "MM p.64"),
        ("dire_rat", "Move Silently", 4, "MM p.64"),
        ("dire_rat", "Spot", 4, "MM p.64"),
        ("dire_weasel", "Hide", 8, "MM p.65"),
        ("dire_weasel", "Listen", 3, "MM p.65"),
        ("dire_weasel", "Move Silently", 8, "MM p.65"),
        ("dire_weasel", "Spot", 5, "MM p.65"),
        ("dire_wolf", "Hide", 0, "MM p.65"),
        ("dire_wolf", "Listen", 9, "MM p.65"),
        ("dire_wolf", "Move Silently", 4, "MM p.65"),
        ("dire_wolf", "Spot", 9, "MM p.65"),
        ("dire_wolverine", "Listen", 7, "MM p.66"),
        ("dire_wolverine", "Spot", 7, "MM p.66"),
        ("displacer_beast", "Hide", 10, "MM p.66"),
        ("displacer_beast", "Listen", 5, "MM p.66"),
        ("displacer_beast", "Move Silently", 7, "MM p.66"),
        ("displacer_beast", "Spot", 5, "MM p.66"),
        ("djinni", "Listen", 12, "MM p.114"),
        ("djinni", "Move Silently", 14, "MM p.114"),
        ("djinni", "Spot", 12, "MM p.114"),
        ("dog", "Listen", 5, "MM p.271"),
        ("dog", "Spot", 5, "MM p.271"),
        ("doppelganger", "Listen", 6, "MM p.67"),
        ("doppelganger", "Spot", 6, "MM p.67"),
        ("dretch", "Hide", 9, "MM p.42"),
        ("dretch", "Listen", 5, "MM p.42"),
        ("dretch", "Move Silently", 5, "MM p.42"),
        ("dretch", "Spot", 5, "MM p.42"),
        ("drider", "Hide", 10, "MM p.89"),
        ("drider", "Listen", 9, "MM p.89"),
        ("drider", "Move Silently", 12, "MM p.89"),
        ("drider", "Spot", 9, "MM p.89"),
        ("drow", "Hide", 0, "MM p.102"),
        ("drow", "Listen", 2, "MM p.102"),
        ("drow", "Spot", 3, "MM p.102"),
        ("duergar", "Listen", 3, "MM p.91"),
        ("duergar", "Move Silently", -4, "MM p.91"),
        ("duergar", "Spot", 2, "MM p.91"),
        ("dust_mephit", "Hide", 13, "MM p.181"),
        ("dust_mephit", "Listen", 6, "MM p.181"),
        ("dust_mephit", "Move Silently", 9, "MM p.181"),
        ("dust_mephit", "Spot", 6, "MM p.181"),
        ("dwarf_warrior", "Listen", 2, "MM p.91"),
        ("dwarf_warrior", "Spot", 2, "MM p.91"),
        ("eagle", "Listen", 4, "MM p.272"),
        ("eagle", "Spot", 16, "MM p.272"),
        ("earth_mephit", "Hide", 9, "MM p.182"),
        ("earth_mephit", "Listen", 6, "MM p.182"),
        ("earth_mephit", "Move Silently", 5, "MM p.182"),
        ("earth_mephit", "Spot", 6, "MM p.182"),
        ("efreeti", "Listen", 15, "MM p.115"),
        ("efreeti", "Move Silently", 16, "MM p.115"),
        ("efreeti", "Spot", 15, "MM p.115"),
        ("elf_warrior", "Hide", 1, "MM p.102"),
        ("elf_warrior", "Listen", 2, "MM p.102"),
        ("elf_warrior", "Spot", 2, "MM p.102"),
        ("erinyes", "Hide", 17, "MM p.54"),
        ("erinyes", "Listen", 16, "MM p.54"),
        ("erinyes", "Move Silently", 17, "MM p.54"),
        ("erinyes", "Spot", 16, "MM p.54"),
        ("ethereal_filcher", "Listen", 9, "MM p.104"),
        ("ethereal_filcher", "Spot", 9, "MM p.104"),
        ("ethereal_marauder", "Listen", 5, "MM p.105"),
        ("ethereal_marauder", "Move Silently", 5, "MM p.105"),
        ("ethereal_marauder", "Spot", 4, "MM p.105"),
        ("ettercap", "Hide", 9, "MM p.106"),
        ("ettercap", "Listen", 4, "MM p.106"),
        ("ettercap", "Spot", 8, "MM p.106"),
        ("ettin", "Listen", 10, "MM p.106"),
        ("ettin", "Spot", 10, "MM p.106"),
        ("fiendish_dire_rat", "Hide", 8, "MM p.107"),
        ("fiendish_dire_rat", "Listen", 4, "MM p.107"),
        ("fiendish_dire_rat", "Move Silently", 4, "MM p.107"),
        ("fiendish_dire_rat", "Spot", 4, "MM p.107"),
        ("fire_mephit", "Hide", 11, "MM p.182"),
        ("fire_mephit", "Listen", 6, "MM p.182"),
        ("fire_mephit", "Move Silently", 7, "MM p.182"),
        ("fire_mephit", "Spot", 6, "MM p.182"),
        ("flamebrother_salamander", "Hide", 12, "MM p.219"),
        ("flamebrother_salamander", "Listen", 11, "MM p.219"),
        ("flamebrother_salamander", "Move Silently", 6, "MM p.219"),
        ("flamebrother_salamander", "Spot", 11, "MM p.219"),
        ("formian_taskmaster", "Hide", 12, "MM p.109"),
        ("formian_taskmaster", "Listen", 12, "MM p.109"),
        ("formian_taskmaster", "Move Silently", 12, "MM p.109"),
        ("formian_taskmaster", "Spot", 12, "MM p.109"),
        ("formian_worker", "Hide", 6, "MM p.109"),
        ("formian_worker", "Listen", 4, "MM p.109"),
        ("formian_worker", "Spot", 4, "MM p.109"),
        ("gargoyle", "Hide", 7, "MM p.113"),
        ("gargoyle", "Listen", 4, "MM p.113"),
        ("gargoyle", "Spot", 4, "MM p.113"),
        ("gauth", "Hide", 11, "MM p.26"),
        ("gauth", "Listen", 4, "MM p.26"),
        ("gauth", "Spot", 17, "MM p.26"),
        ("ghast", "Hide", 8, "MM p.119"),
        ("ghast", "Move Silently", 8, "MM p.119"),
        ("ghast", "Spot", 8, "MM p.119"),
        ("ghost", "Hide", -1, "MM p.117"),
        ("ghost", "Listen", 11, "MM p.117"),
        ("ghost", "Spot", 11, "MM p.117"),
        ("ghoul", "Hide", 6, "MM p.119"),
        ("ghoul", "Move Silently", 6, "MM p.119"),
        ("ghoul", "Spot", 7, "MM p.119"),
        ("giant_bee", "Spot", 5, "MM p.284"),
        ("giant_constrictor_snake", "Hide", 10, "MM p.280"),
        ("giant_constrictor_snake", "Listen", 9, "MM p.280"),
        ("giant_constrictor_snake", "Spot", 9, "MM p.280"),
        ("giant_crocodile", "Hide", 1, "MM p.271"),
        ("giant_crocodile", "Listen", 5, "MM p.271"),
        ("giant_crocodile", "Spot", 5, "MM p.271"),
        ("giant_eagle", "Listen", 6, "MM p.93"),
        ("giant_eagle", "Spot", 15, "MM p.93"),
        ("giant_owl", "Listen", 17, "MM p.205"),
        ("giant_owl", "Move Silently", 8, "MM p.205"),
        ("giant_owl", "Spot", 10, "MM p.205"),
        ("giant_praying_mantis", "Hide", -1, "MM p.285"),
        ("giant_praying_mantis", "Spot", 6, "MM p.285"),
        ("giant_wasp", "Spot", 9, "MM p.285"),
        ("gibbering_mouther", "Listen", 4, "MM p.126"),
        ("gibbering_mouther", "Spot", 9, "MM p.126"),
        ("gnoll", "Listen", 2, "MM p.130"),
        ("gnoll", "Spot", 3, "MM p.130"),
        ("goblin", "Hide", 5, "MM p.133"),
        ("goblin", "Listen", 2, "MM p.133"),
        ("goblin", "Move Silently", 5, "MM p.133"),
        ("goblin", "Spot", 2, "MM p.133"),
        ("gorgon", "Listen", 9, "MM p.137"),
        ("gorgon", "Spot", 8, "MM p.137"),
        ("greater_barghest", "Hide", 10, "MM p.23"),
        ("greater_barghest", "Listen", 16, "MM p.23"),
        ("greater_barghest", "Move Silently", 14, "MM p.23"),
        ("greater_barghest", "Spot", 16, "MM p.23"),
        ("greater_shadow", "Hide", 14, "MM p.221"),
        ("greater_shadow", "Listen", 9, "MM p.221"),
        ("greater_shadow", "Spot", 9, "MM p.221"),
        ("green_hag", "Hide", 9, "MM p.143"),
        ("green_hag", "Listen", 11, "MM p.143"),
        ("green_hag", "Spot", 11, "MM p.143"),
        ("grick", "Hide", 3, "MM p.139"),
        ("grick", "Listen", 6, "MM p.139"),
        ("grick", "Spot", 6, "MM p.139"),
        ("grimlock", "Hide", 3, "MM p.140"),
        ("grimlock", "Listen", 5, "MM p.140"),
        ("grimlock", "Spot", 3, "MM p.140"),
        ("halfling_warrior", "Hide", 4, "MM p.149"),
        ("halfling_warrior", "Listen", 3, "MM p.149"),
        ("halfling_warrior", "Move Silently", 1, "MM p.149"),
        ("harpy", "Listen", 7, "MM p.151"),
        ("harpy", "Spot", 3, "MM p.151"),
        ("hawk", "Listen", 4, "MM p.273"),
        ("hawk", "Spot", 16, "MM p.273"),
        ("hell_hound", "Hide", 13, "MM p.152"),
        ("hell_hound", "Listen", 7, "MM p.152"),
        ("hell_hound", "Move Silently", 13, "MM p.152"),
        ("hell_hound", "Spot", 7, "MM p.152"),
        ("hellcat", "Hide", 13, "MM p.54"),
        ("hellcat", "Listen", 17, "MM p.54"),
        ("hellcat", "Move Silently", 20, "MM p.54"),
        ("hellcat", "Spot", 13, "MM p.54"),
        ("hellwasp_swarm", "Hide", 19, "MM p.238"),
        ("hellwasp_swarm", "Listen", 10, "MM p.238"),
        ("hellwasp_swarm", "Spot", 10, "MM p.238"),
        ("hill_giant", "Listen", 3, "MM p.123"),
        ("hill_giant", "Spot", 6, "MM p.123"),
        ("hippogriff", "Listen", 4, "MM p.152"),
        ("hippogriff", "Spot", 8, "MM p.152"),
        ("hobgoblin", "Hide", 3, "MM p.153"),
        ("hobgoblin", "Listen", 2, "MM p.153"),
        ("hobgoblin", "Move Silently", 3, "MM p.153"),
        ("hobgoblin", "Spot", 2, "MM p.153"),
        ("hobgoblin_warrior", "Hide", 3, "MM p.153"),
        ("hobgoblin_warrior", "Listen", 2, "MM p.153"),
        ("hobgoblin_warrior", "Move Silently", 3, "MM p.153"),
        ("hobgoblin_warrior", "Spot", 2, "MM p.153"),
        ("hound_archon", "Hide", 9, "MM p.17"),
        ("hound_archon", "Listen", 10, "MM p.17"),
        ("hound_archon", "Move Silently", 9, "MM p.17"),
        ("hound_archon", "Spot", 10, "MM p.17"),
        ("howler", "Hide", 8, "MM p.154"),
        ("howler", "Listen", 13, "MM p.154"),
        ("howler", "Move Silently", 12, "MM p.154"),
        ("howler", "Spot", 13, "MM p.154"),
        ("huge_monstrous_centipede", "Hide", 2, "MM p.286"),
        ("huge_monstrous_centipede", "Spot", 4, "MM p.286"),
        ("human_monk_3", "Hide", 7, "DMG p.118 sample scaled to 3rd level: 6 ranks + Dex 13 (RULES_COVERAGE 4.1, 2026-12-19)"),
        ("human_monk_5", "Hide", 10, "DMG p.118"),
        ("human_monk_7", "Hide", 12, "DMG p.118 sample scaled to 7th level: 10 ranks + Dex 14 (RULES_COVERAGE 4.1, 2026-12-19)"),
        ("hydra_5head", "Listen", 6, "MM p.156"),
        ("hydra_5head", "Spot", 6, "MM p.156"),
        ("hyena", "Hide", 3, "MM p.274"),
        ("hyena", "Listen", 6, "MM p.274"),
        ("hyena", "Spot", 4, "MM p.274"),
        ("ice_mephit", "Hide", 13, "MM p.182"),
        ("ice_mephit", "Listen", 6, "MM p.182"),
        ("ice_mephit", "Move Silently", 9, "MM p.182"),
        ("ice_mephit", "Spot", 6, "MM p.182"),
        ("imp", "Hide", 17, "MM p.56"),
        ("imp", "Listen", 7, "MM p.56"),
        ("imp", "Move Silently", 9, "MM p.56"),
        ("imp", "Spot", 7, "MM p.56"),
        ("invisible_stalker", "Listen", 13, "MM p.160"),
        ("invisible_stalker", "Move Silently", 15, "MM p.160"),
        ("invisible_stalker", "Spot", 13, "MM p.160"),
        ("janni", "Listen", 11, "MM p.116"),
        ("janni", "Move Silently", 6, "MM p.116"),
        ("janni", "Spot", 11, "MM p.116"),
        ("kobold_warrior", "Hide", 6, "MM p.161"),
        ("kobold_warrior", "Listen", 2, "MM p.161"),
        ("kobold_warrior", "Move Silently", 2, "MM p.161"),
        ("kobold_warrior", "Spot", 2, "MM p.161"),
        ("krenshar", "Hide", 4, "MM p.163"),
        ("krenshar", "Listen", 3, "MM p.163"),
        ("krenshar", "Move Silently", 6, "MM p.163"),
        ("lantern_archon", "Listen", 4, "MM p.16"),
        ("lantern_archon", "Spot", 4, "MM p.16"),
        ("large_shark", "Listen", 8, "MM p.279"),
        ("large_shark", "Spot", 7, "MM p.279"),
        ("large_viper", "Hide", 8, "MM p.280"),
        ("large_viper", "Listen", 7, "MM p.280"),
        ("large_viper", "Spot", 8, "MM p.280"),
        ("lion", "Hide", 3, "MM p.275"),
        ("lion", "Listen", 5, "MM p.275"),
        ("lion", "Move Silently", 11, "MM p.275"),
        ("lion", "Spot", 5, "MM p.275"),
        ("locust_swarm", "Listen", 4, "MM p.239"),
        ("locust_swarm", "Spot", 4, "MM p.239"),
        // Step 10c: the A-L entries outside the tables whose skill line moved from text into data.
        ("dire_lion", "Hide", 2, "MM p.63"),
        ("dire_lion", "Listen", 7, "MM p.63"),
        ("dire_lion", "Move Silently", 5, "MM p.63"),
        ("dire_lion", "Spot", 7, "MM p.63"),
        ("dire_tiger", "Hide", 7, "MM p.65"),
        ("dire_tiger", "Listen", 6, "MM p.65"),
        ("dire_tiger", "Move Silently", 11, "MM p.65"),
        ("dire_tiger", "Spot", 7, "MM p.65"),
        ("goblin_warrior", "Hide", 5, "MM p.133"),
        ("goblin_warrior", "Listen", 2, "MM p.133"),
        ("goblin_warrior", "Move Silently", 5, "MM p.133"),
        ("goblin_warrior", "Spot", 2, "MM p.133"),
        ("leopard", "Hide", 8, "MM p.274"),
        ("leopard", "Listen", 6, "MM p.274"),
        ("leopard", "Move Silently", 8, "MM p.274"),
        ("leopard", "Spot", 6, "MM p.274"),
        // Step 10c: M-Z.
        ("magma_mephit", "Hide", 11, "MM p.183"),
        ("magma_mephit", "Listen", 6, "MM p.183"),
        ("magma_mephit", "Move Silently", 7, "MM p.183"),
        ("magma_mephit", "Spot", 6, "MM p.183"),
        ("manticore", "Listen", 5, "MM p.179"),
        ("manticore", "Spot", 9, "MM p.179"),
        ("medium_air_elemental", "Listen", 3, "MM p.96"),
        ("medium_air_elemental", "Spot", 4, "MM p.96"),
        ("medium_earth_elemental", "Listen", 4, "MM p.97"),
        ("medium_earth_elemental", "Spot", 3, "MM p.97"),
        ("medium_fire_elemental", "Listen", 3, "MM p.99"),
        ("medium_fire_elemental", "Spot", 4, "MM p.99"),
        ("medium_water_elemental", "Listen", 3, "MM p.100"),
        ("medium_water_elemental", "Spot", 4, "MM p.100"),
        ("medusa", "Move Silently", 8, "MM p.180"),
        ("medusa", "Spot", 8, "MM p.180"),
        ("mimic", "Listen", 8, "MM p.186"),
        ("mimic", "Spot", 8, "MM p.186"),
        ("mind_flayer", "Hide", 10, "MM p.187"),
        ("mind_flayer", "Listen", 11, "MM p.187"),
        ("mind_flayer", "Move Silently", 10, "MM p.187"),
        ("mind_flayer", "Spot", 11, "MM p.187"),
        ("minor_xorn", "Hide", 10, "MM p.261"),
        ("minor_xorn", "Listen", 6, "MM p.261"),
        ("minor_xorn", "Move Silently", 3, "MM p.261"),
        ("minor_xorn", "Spot", 8, "MM p.261"),
        ("minotaur", "Listen", 7, "MM p.188"),
        ("minotaur", "Spot", 7, "MM p.188"),
        ("mohrg", "Hide", 21, "MM p.189"),
        ("mohrg", "Listen", 11, "MM p.189"),
        ("mohrg", "Move Silently", 21, "MM p.189"),
        ("mohrg", "Spot", 15, "MM p.189"),
        ("monkey", "Hide", 10, "MM p.276"),
        ("monkey", "Listen", 3, "MM p.276"),
        ("monkey", "Spot", 3, "MM p.276"),
        ("monstrous_centipede_large", "Hide", 6, "MM p.286"),
        ("monstrous_centipede_large", "Spot", 4, "MM p.286"),
        ("monstrous_centipede_medium", "Hide", 10, "MM p.286"),
        ("monstrous_centipede_medium", "Spot", 4, "MM p.286"),
        ("monstrous_scorpion_large", "Hide", 0, "MM p.287"),
        ("monstrous_scorpion_large", "Spot", 4, "MM p.287"),
        ("monstrous_scorpion_small", "Hide", 8, "MM p.287"),
        ("monstrous_scorpion_small", "Spot", 4, "MM p.287"),
        ("monstrous_spider_large", "Hide", 3, "MM p.289"),
        ("monstrous_spider_large", "Spot", 4, "MM p.289"),
        ("monstrous_spider_medium", "Hide", 7, "MM p.288"),
        ("monstrous_spider_medium", "Spot", 4, "MM p.288"),
        ("monstrous_spider_small", "Hide", 11, "MM p.288"),
        ("monstrous_spider_small", "Spot", 4, "MM p.288"),
        ("mummy", "Hide", 7, "MM p.190"),
        ("mummy", "Listen", 8, "MM p.190"),
        ("mummy", "Move Silently", 7, "MM p.190"),
        ("mummy", "Spot", 8, "MM p.190"),
        ("noble_djinni", "Listen", 15, "MM p.115"),
        ("noble_djinni", "Move Silently", 16, "MM p.115"),
        ("noble_djinni", "Spot", 15, "MM p.115"),
        ("octopus", "Hide", 11, "MM p.276"),
        ("octopus", "Listen", 2, "MM p.276"),
        ("octopus", "Spot", 5, "MM p.276"),
        ("ogre", "Listen", 2, "MM p.199"),
        ("ogre", "Spot", 2, "MM p.199"),
        ("ogre_mage", "Listen", 10, "MM p.200"),
        ("ogre_mage", "Spot", 10, "MM p.200"),
        ("ooze_mephit", "Hide", 10, "MM p.183"),
        ("ooze_mephit", "Listen", 6, "MM p.183"),
        ("ooze_mephit", "Move Silently", 6, "MM p.183"),
        ("ooze_mephit", "Spot", 6, "MM p.183"),
        ("otyugh", "Hide", -1, "MM p.204"),
        ("otyugh", "Listen", 6, "MM p.204"),
        ("otyugh", "Spot", 6, "MM p.204"),
        ("owl", "Listen", 16, "MM p.277"),
        ("owl", "Move Silently", 17, "MM p.277"),
        ("owl", "Spot", 8, "MM p.277"),
        ("owlbear", "Listen", 8, "MM p.206"),
        ("owlbear", "Spot", 8, "MM p.206"),
        ("phantom_fungus", "Listen", 4, "MM p.207"),
        ("phantom_fungus", "Move Silently", 6, "MM p.207"),
        ("phantom_fungus", "Spot", 4, "MM p.207"),
        ("phase_spider", "Move Silently", 11, "MM p.207"),
        ("phase_spider", "Spot", 4, "MM p.207"),
        ("phasm", "Listen", 12, "MM p.208"),
        ("phasm", "Spot", 12, "MM p.208"),
        ("quasit", "Hide", 17, "MM p.46"),
        ("quasit", "Listen", 7, "MM p.46"),
        ("quasit", "Move Silently", 9, "MM p.46"),
        ("quasit", "Spot", 6, "MM p.46"),
        ("rat_swarm", "Hide", 14, "MM p.239"),
        ("rat_swarm", "Listen", 6, "MM p.239"),
        ("rat_swarm", "Move Silently", 6, "MM p.239"),
        ("rat_swarm", "Spot", 7, "MM p.239"),
        ("raven", "Listen", 5, "MM p.278"),
        ("raven", "Spot", 7, "MM p.278"),
        ("red_slaad", "Hide", 8, "MM p.228"),
        ("red_slaad", "Listen", 8, "MM p.228"),
        ("red_slaad", "Move Silently", 12, "MM p.228"),
        ("red_slaad", "Spot", 8, "MM p.228"),
        ("riding_dog", "Listen", 5, "MM p.272"),
        ("riding_dog", "Spot", 5, "MM p.272"),
        ("rust_monster", "Listen", 7, "MM p.216"),
        ("rust_monster", "Spot", 7, "MM p.216"),
        ("salt_mephit", "Hide", 9, "MM p.184"),
        ("salt_mephit", "Listen", 6, "MM p.184"),
        ("salt_mephit", "Move Silently", 5, "MM p.184"),
        ("salt_mephit", "Spot", 6, "MM p.184"),
        ("satyr", "Hide", 13, "MM p.219"),
        ("satyr", "Listen", 15, "MM p.219"),
        ("satyr", "Move Silently", 13, "MM p.219"),
        ("satyr", "Spot", 15, "MM p.219"),
        ("shadow", "Hide", 8, "MM p.221"),
        ("shadow", "Listen", 7, "MM p.221"),
        ("shadow", "Spot", 7, "MM p.221"),
        ("shadow_mastiff", "Hide", 8, "MM p.222"),
        ("shadow_mastiff", "Listen", 8, "MM p.222"),
        ("shadow_mastiff", "Move Silently", 8, "MM p.222"),
        ("shadow_mastiff", "Spot", 8, "MM p.222"),
        ("shocker_lizard", "Hide", 11, "MM p.224"),
        ("shocker_lizard", "Listen", 4, "MM p.224"),
        ("shocker_lizard", "Spot", 4, "MM p.224"),
        ("skum", "Hide", 6, "MM p.228"),
        ("skum", "Listen", 7, "MM p.228"),
        ("skum", "Move Silently", 6, "MM p.228"),
        ("skum", "Spot", 7, "MM p.228"),
        ("small_air_elemental", "Listen", 2, "MM p.96"),
        ("small_air_elemental", "Spot", 3, "MM p.96"),
        ("small_earth_elemental", "Listen", 3, "MM p.97"),
        ("small_earth_elemental", "Spot", 2, "MM p.97"),
        ("small_fire_elemental", "Listen", 2, "MM p.99"),
        ("small_fire_elemental", "Spot", 3, "MM p.99"),
        ("small_viper", "Hide", 11, "MM p.280"),
        ("small_viper", "Listen", 7, "MM p.280"),
        ("small_viper", "Spot", 7, "MM p.280"),
        ("small_water_elemental", "Listen", 2, "MM p.100"),
        ("small_water_elemental", "Spot", 3, "MM p.100"),
        ("spectre", "Hide", 13, "MM p.232"),
        ("spectre", "Listen", 14, "MM p.232"),
        ("spectre", "Spot", 14, "MM p.232"),
        ("spider_swarm", "Hide", 15, "MM p.240"),
        ("spider_swarm", "Spot", 4, "MM p.240"),
        ("steam_mephit", "Hide", 11, "MM p.184"),
        ("steam_mephit", "Listen", 6, "MM p.184"),
        ("steam_mephit", "Move Silently", 7, "MM p.184"),
        ("steam_mephit", "Spot", 6, "MM p.184"),
        ("stirge", "Hide", 14, "MM p.236"),
        ("stirge", "Listen", 4, "MM p.236"),
        ("stirge", "Spot", 4, "MM p.236"),
        ("stone_giant", "Hide", 6, "MM p.124"),
        ("stone_giant", "Spot", 12, "MM p.124"),
        ("succubus", "Hide", 10, "MM p.47"),
        ("succubus", "Listen", 19, "MM p.47"),
        ("succubus", "Move Silently", 10, "MM p.47"),
        ("succubus", "Spot", 19, "MM p.47"),
        ("svirfneblin", "Hide", 2, "MM p.132"),
        ("svirfneblin", "Listen", 2, "MM p.132"),
        ("svirfneblin", "Spot", 2, "MM p.132"),
        ("thoqqua", "Listen", 5, "MM p.242"),
        ("thoqqua", "Move Silently", 3, "MM p.242"),
        ("tiger", "Hide", 3, "MM p.281"),
        ("tiger", "Listen", 3, "MM p.281"),
        ("tiger", "Move Silently", 9, "MM p.281"),
        ("tiger", "Spot", 3, "MM p.281"),
        ("troglodyte", "Hide", 5, "MM p.246"),
        ("troglodyte", "Listen", 3, "MM p.246"),
        ("troll", "Listen", 5, "MM p.247"),
        ("troll", "Spot", 6, "MM p.247"),
        ("umber_hulk", "Listen", 11, "MM p.249"),
        ("unicorn", "Listen", 11, "MM p.250"),
        ("unicorn", "Move Silently", 9, "MM p.250"),
        ("unicorn", "Spot", 11, "MM p.250"),
        ("vampire_spawn", "Hide", 10, "MM p.253"),
        ("vampire_spawn", "Listen", 11, "MM p.253"),
        ("vampire_spawn", "Move Silently", 10, "MM p.253"),
        ("vampire_spawn", "Spot", 11, "MM p.253"),
        ("vargouille", "Hide", 9, "MM p.254"),
        ("vargouille", "Listen", 5, "MM p.254"),
        ("vargouille", "Move Silently", 5, "MM p.254"),
        ("vargouille", "Spot", 5, "MM p.254"),
        ("viper_huge", "Hide", 3, "MM p.280"),
        ("viper_huge", "Listen", 7, "MM p.280"),
        ("viper_huge", "Spot", 7, "MM p.280"),
        ("viper_large", "Hide", 8, "MM p.280"),
        ("viper_large", "Listen", 7, "MM p.280"),
        ("viper_large", "Spot", 8, "MM p.280"),
        ("viper_medium", "Hide", 12, "MM p.280"),
        ("viper_medium", "Listen", 5, "MM p.280"),
        ("viper_medium", "Spot", 5, "MM p.280"),
        ("viper_small", "Hide", 11, "MM p.280"),
        ("viper_small", "Listen", 7, "MM p.280"),
        ("viper_small", "Spot", 7, "MM p.280"),
        ("water_mephit", "Hide", 10, "MM p.185"),
        ("water_mephit", "Listen", 6, "MM p.185"),
        ("water_mephit", "Move Silently", 6, "MM p.185"),
        ("water_mephit", "Spot", 6, "MM p.185"),
        ("wolf", "Hide", 2, "MM p.283"),
        ("wolf", "Listen", 3, "MM p.283"),
        ("wolf", "Move Silently", 3, "MM p.283"),
        ("wolf", "Spot", 3, "MM p.283"),
        ("wolf_pack_hunter", "Hide", 2, "MM p.283"),
        ("wolf_pack_hunter", "Listen", 3, "MM p.283"),
        ("wolf_pack_hunter", "Move Silently", 3, "MM p.283"),
        ("wolf_pack_hunter", "Spot", 3, "MM p.283"),
        ("wolverine", "Listen", 6, "MM p.283"),
        ("wolverine", "Spot", 6, "MM p.283"),
        ("worg", "Hide", 4, "MM p.256"),
        ("worg", "Listen", 6, "MM p.256"),
        ("worg", "Move Silently", 6, "MM p.256"),
        ("worg", "Spot", 6, "MM p.256"),
        ("wraith", "Hide", 11, "MM p.258"),
        ("wraith", "Listen", 12, "MM p.258"),
        ("wraith", "Spot", 12, "MM p.258"),
        ("xill", "Listen", 9, "MM p.259"),
        ("xill", "Move Silently", 11, "MM p.259"),
        ("xill", "Spot", 9, "MM p.259"),
        ("yeth_hound", "Listen", 11, "MM p.260"),
        ("yeth_hound", "Spot", 11, "MM p.260"),
        ("yuan_ti_halfblood", "Hide", 10, "MM p.264"),
        ("yuan_ti_halfblood", "Listen", 16, "MM p.264"),
        ("yuan_ti_halfblood", "Spot", 16, "MM p.264"),
        ("yuan_ti_pureblood", "Hide", 3, "MM p.263"),
        ("yuan_ti_pureblood", "Listen", 4, "MM p.263"),
        ("yuan_ti_pureblood", "Spot", 4, "MM p.263"),
        // Step 10c: the MM dragon sample blocks of the ages built (wyrmling to adult).
        // Entries that got their skill line on 2026-12-23, most of them outside the levels 1-8 tables; printed totals.
        ("ankheg", "Listen", 6, "MM p.14"),
        ("ankheg", "Spot", 3, "MM p.14"),
        ("beholder", "Hide", 12, "MM p.26"),
        ("beholder", "Listen", 18, "MM p.26"),
        ("beholder", "Spot", 22, "MM p.26"),
        ("bulette", "Listen", 9, "MM p.30"),
        ("bulette", "Spot", 3, "MM p.30"),
        ("cheetah", "Hide", 6, "MM p.271"),
        ("cheetah", "Listen", 4, "MM p.271"),
        ("cheetah", "Move Silently", 6, "MM p.271"),
        ("cheetah", "Spot", 4, "MM p.271"),
        ("chimera", "Hide", 1, "MM p.34"),
        ("chimera", "Listen", 9, "MM p.34"),
        ("chimera", "Spot", 9, "MM p.34"),
        ("couatl", "Listen", 16, "MM p.37"),
        ("couatl", "Spot", 16, "MM p.37"),
        ("elder_xorn", "Hide", 14, "MM p.261"),
        ("elder_xorn", "Listen", 18, "MM p.261"),
        ("elder_xorn", "Move Silently", 18, "MM p.261"),
        ("elder_xorn", "Spot", 22, "MM p.261"),
        ("fire_giant", "Spot", 14, "MM p.121"),
        ("frost_giant", "Spot", 12, "MM p.122"),
        ("giant_centipede", "Hide", 10, "MM p.286"),
        ("giant_centipede", "Spot", 4, "MM p.286"),
        ("girallon", "Move Silently", 8, "MM p.127"),
        ("girallon", "Spot", 6, "MM p.127"),
        ("green_slaad", "Hide", 9, "MM p.230"),
        ("green_slaad", "Listen", 12, "MM p.230"),
        ("green_slaad", "Move Silently", 13, "MM p.230"),
        ("green_slaad", "Spot", 12, "MM p.230"),
        ("hydra_7head", "Listen", 7, "MM p.156"),
        ("hydra_7head", "Spot", 7, "MM p.156"),
        ("hydra_9head", "Listen", 8, "MM p.157"),
        ("hydra_9head", "Spot", 8, "MM p.157"),
        ("lich", "Hide", 15, "MM p.167"),
        ("lich", "Listen", 12, "MM p.167"),
        ("lich", "Move Silently", 16, "MM p.167"),
        ("lich", "Spot", 12, "MM p.167"),
        ("monitor_lizard", "Hide", 6, "MM p.275"),
        ("monitor_lizard", "Listen", 4, "MM p.275"),
        ("monitor_lizard", "Move Silently", 6, "MM p.275"),
        ("monitor_lizard", "Spot", 4, "MM p.275"),
        ("monstrous_centipede_colossal", "Hide", -7, "MM p.286"),
        ("monstrous_centipede_colossal", "Spot", 4, "MM p.286"),
        ("monstrous_centipede_gargantuan", "Hide", -2, "MM p.286"),
        ("monstrous_centipede_gargantuan", "Spot", 4, "MM p.286"),
        ("monstrous_centipede_huge", "Hide", 2, "MM p.286"),
        ("monstrous_centipede_huge", "Spot", 4, "MM p.286"),
        ("monstrous_centipede_small", "Hide", 14, "MM p.286"),
        ("monstrous_centipede_small", "Spot", 4, "MM p.286"),
        ("monstrous_centipede_tiny", "Hide", 18, "MM p.286"),
        ("monstrous_centipede_tiny", "Spot", 4, "MM p.286"),
        ("monstrous_scorpion_colossal", "Hide", -12, "MM p.288"),
        ("monstrous_scorpion_colossal", "Spot", 4, "MM p.288"),
        ("monstrous_scorpion_gargantuan", "Hide", -8, "MM p.288"),
        ("monstrous_scorpion_gargantuan", "Spot", 4, "MM p.288"),
        ("monstrous_scorpion_huge", "Hide", -4, "MM p.287"),
        ("monstrous_scorpion_huge", "Spot", 4, "MM p.287"),
        ("monstrous_scorpion_medium", "Hide", 4, "MM p.287"),
        ("monstrous_scorpion_medium", "Spot", 4, "MM p.287"),
        ("monstrous_scorpion_tiny", "Hide", 12, "MM p.287"),
        ("monstrous_scorpion_tiny", "Spot", 4, "MM p.287"),
        ("monstrous_spider_colossal", "Hide", -10, "MM p.289"),
        ("monstrous_spider_colossal", "Spot", 7, "MM p.289"),
        ("monstrous_spider_gargantuan", "Hide", -5, "MM p.289"),
        ("monstrous_spider_gargantuan", "Spot", 4, "MM p.289"),
        ("monstrous_spider_huge", "Hide", -1, "MM p.289"),
        ("monstrous_spider_huge", "Spot", 4, "MM p.289"),
        ("monstrous_spider_tiny", "Hide", 15, "MM p.288"),
        ("monstrous_spider_tiny", "Spot", 4, "MM p.288"),
        ("nightmare", "Listen", 12, "MM p.194"),
        ("nightmare", "Move Silently", 11, "MM p.194"),
        ("nightmare", "Spot", 12, "MM p.194"),
        ("ogre_brute", "Listen", 2, "MM p.199"),
        ("ogre_brute", "Spot", 2, "MM p.199"),
        ("orc_berserker", "Listen", 4, "DMG p.112"),
        ("orc_sadist", "Listen", 1, "MM p.203"),
        ("orc_sadist", "Spot", 1, "MM p.203"),
        ("orc_warrior", "Listen", 1, "MM p.203"),
        ("orc_warrior", "Spot", 1, "MM p.203"),
        ("purple_worm", "Listen", 18, "MM p.211"),
        ("rakshasa", "Listen", 13, "MM p.212"),
        ("rakshasa", "Move Silently", 13, "MM p.212"),
        ("rakshasa", "Spot", 11, "MM p.212"),
        ("spirit_naga", "Listen", 14, "MM p.192"),
        ("spirit_naga", "Spot", 14, "MM p.192"),
        ("treant", "Hide", -9, "MM p.245"),
        ("treant", "Listen", 8, "MM p.245"),
        ("treant", "Spot", 8, "MM p.245"),
        ("vampire", "Hide", 10, "MM p.251"),
        ("vampire", "Listen", 17, "MM p.251"),
        ("vampire", "Move Silently", 10, "MM p.251"),
        ("vampire", "Spot", 17, "MM p.251"),
        ("viper_tiny", "Hide", 15, "MM p.280"),
        ("viper_tiny", "Listen", 6, "MM p.280"),
        ("viper_tiny", "Spot", 6, "MM p.280"),
        ("werebear", "Listen", 4, "MM p.171"),
        ("werebear", "Spot", 5, "MM p.171"),
        ("wereboar", "Listen", 5, "MM p.172"),
        ("wereboar", "Spot", 4, "MM p.172"),
        ("wererat", "Hide", 5, "MM p.173"),
        ("wererat", "Listen", 4, "MM p.173"),
        ("wererat", "Move Silently", 4, "MM p.173"),
        ("wererat", "Spot", 4, "MM p.173"),
        ("weretiger", "Hide", 2, "MM p.174"),
        ("weretiger", "Listen", 6, "MM p.174"),
        ("weretiger", "Move Silently", 12, "MM p.174"),
        ("weretiger", "Spot", 6, "MM p.174"),
        ("werewolf", "Hide", 6, "MM p.175"),
        ("werewolf", "Listen", 1, "MM p.175"),
        ("werewolf", "Move Silently", 6, "MM p.175"),
        ("werewolf", "Spot", 1, "MM p.175"),
        ("werewolf_lord", "Hide", 6, "MM p.176"),
        ("werewolf_lord", "Listen", 9, "MM p.176"),
        ("werewolf_lord", "Move Silently", 12, "MM p.176"),
        ("werewolf_lord", "Spot", 13, "MM p.176"),
        ("wight", "Hide", 8, "MM p.255"),
        ("wight", "Listen", 10, "MM p.255"),
        ("wight", "Move Silently", 16, "MM p.255"),
        ("wight", "Spot", 10, "MM p.255"),
        ("wight_dreadwalker", "Hide", 8, "MM p.255"),
        ("wight_dreadwalker", "Listen", 10, "MM p.255"),
        ("wight_dreadwalker", "Move Silently", 16, "MM p.255"),
        ("wight_dreadwalker", "Spot", 10, "MM p.255"),
        ("will_o_wisp", "Listen", 17, "MM p.255"),
        ("will_o_wisp", "Spot", 17, "MM p.255"),
        ("wyvern", "Hide", 7, "MM p.259"),
        ("wyvern", "Listen", 13, "MM p.259"),
        ("wyvern", "Move Silently", 11, "MM p.259"),
        ("wyvern", "Spot", 16, "MM p.259"),
        ("yuan_ti_abomination", "Hide", 8, "MM p.264"),
        ("yuan_ti_abomination", "Listen", 19, "MM p.264"),
        ("yuan_ti_abomination", "Move Silently", 12, "MM p.264"),
        ("yuan_ti_abomination", "Spot", 19, "MM p.264"),
        // The same, built by a template or with class levels: totals derived from the data, no printed line.
        ("dire_wereboar", "Listen", 14, "MM p.177"),
        ("dire_wereboar", "Spot", 11, "MM p.177"),
        ("goblin_adept", "Move Silently", 5, "MM p.134"),
        ("goblin_warchief", "Move Silently", 3, "MM p.134"),
        ("hobgoblin_captain", "Move Silently", -1, "MM p.153"),
        ("hobgoblin_sergeant", "Move Silently", -2, "MM p.153, DMG p.117"),
        ("werewolf_afflicted", "Hide", 6, "MM p.175"),
        ("werewolf_afflicted", "Listen", 2, "MM p.175"),
        ("werewolf_afflicted", "Move Silently", 6, "MM p.175"),
        ("werewolf_afflicted", "Spot", 2, "MM p.175"),
        ("dragon_black_young_adult", "Hide", 8, "MM p.72"),
        ("dragon_black_young_adult", "Listen", 17, "MM p.72"),
        ("dragon_black_young_adult", "Move Silently", 16, "MM p.72"),
        ("dragon_black_young_adult", "Spot", 17, "MM p.72"),
        ("dragon_green_adult", "Hide", 0, "MM p.75"),
        ("dragon_green_adult", "Listen", 25, "MM p.75"),
        ("dragon_green_adult", "Move Silently", 20, "MM p.75"),
        ("dragon_green_adult", "Spot", 25, "MM p.75"),
        ("dragon_white_young", "Listen", 12, "MM p.78"),
        ("dragon_white_young", "Spot", 12, "MM p.78"),
        ("dragon_brass_wyrmling", "Hide", 7, "MM p.80"),
        ("dragon_brass_wyrmling", "Listen", 6, "MM p.80"),
        ("dragon_brass_wyrmling", "Spot", 6, "MM p.80"),
        ("dragon_bronze_juvenile", "Hide", 5, "MM p.82"),
        ("dragon_bronze_juvenile", "Listen", 21, "MM p.82"),
        ("dragon_bronze_juvenile", "Spot", 21, "MM p.82"),
        ("dragon_copper_young", "Listen", 13, "MM p.83"),
        ("dragon_copper_young", "Spot", 13, "MM p.83"),
        ("dragon_gold_adult", "Hide", -1, "MM p.85"),
        ("dragon_gold_adult", "Listen", 30, "MM p.85"),
        ("dragon_gold_adult", "Move Silently", 7, "MM p.85"),
        ("dragon_gold_adult", "Spot", 30, "MM p.85"),
        ("dragon_silver_young_adult", "Hide", -4, "MM p.87"),
        ("dragon_silver_young_adult", "Listen", 24, "MM p.87"),
        ("dragon_silver_young_adult", "Spot", 24, "MM p.87"),
    };

    /// <summary>
    /// Rows where the game's total differs from the printed one for a reason the game explains: "id|skill" to the game's
    /// total and the reason.
    /// </summary>
    private static readonly Dictionary<string, (int gameTotal, string reason)> Exceptions =
        new Dictionary<string, (int, string)>(StringComparer.OrdinalIgnoreCase)
    {
        // Every row below was checked term by term on 2026-12-19: the difference is the listed definition field. The rows
        // read the definition's own armor and shield, never a random masterwork upgrade of the spawn (StandardGearSkillBonus).
        { "annis|Hide", (6, "the definition differs from the MM block: Dex 15 (MM 12) +1 (CRE-154)") },
        { "bat_swarm|Listen", (10, "the definition differs from the MM block: Wis 12 (MM 14) -1 (CRE-104)") },
        { "bat_swarm|Spot", (10, "the definition differs from the MM block: Wis 12 (MM 14) -1 (CRE-104)") },
        { "chuul|Hide", (10, "the definition differs from the MM block: Dex 10 (MM 16) -3 (CRE-130)") },
        { "darkmantle|Hide", (11, "the definition differs from the MM block: Dex 12 (MM 10) +1 (CRE-117)") },
        { "derro|Hide", (12, "the definition differs from the MM block: Dex 16 (MM 14) +1; armor check penalty -1 (MM -2) +1 (CRE-119)") },
        { "derro|Move Silently", (10, "the definition differs from the MM block: Dex 16 (MM 14) +1; armor check penalty -1 (MM -2) +1 (CRE-119)") },
        { "destrachan|Hide", (9, "the definition differs from the MM block: Dex 14 (MM 12) +1 (CRE-120)") },
        { "destrachan|Move Silently", (8, "the definition differs from the MM block: Dex 14 (MM 12) +1 (CRE-120)") },
        { "displacer_beast|Hide", (9, "the definition differs from the MM block: Dex 12 (MM 15) -1 (CRE-086)") },
        { "displacer_beast|Move Silently", (6, "the definition differs from the MM block: Dex 12 (MM 15) -1 (CRE-086)") },
        { "djinni|Move Silently", (13, "the definition differs from the MM block: Dex 17 (MM 19) -1 (CRE-087)") },
        { "drow|Hide", (1, "the definition differs from the MM block: armor check penalty -2 (MM -3: it has no light shield) +1 (CRE-091)") },
        { "duergar|Move Silently", (2, "the definition differs from the MM block: armor check penalty -2 (MM -7) +5 (CRE-097); the printed total is also one below its own terms, so 0 ranks +1 (RULES_COVERAGE 4.1)") },
        { "elf_warrior|Hide", (2, "the definition differs from the MM block: armor check penalty -1 (MM -2) +1 (CRE-100)") },
        { "erinyes|Hide", (15, "the definition differs from the MM block: Dex 17 (MM 21) -2 (CRE-101)") },
        { "erinyes|Move Silently", (15, "the definition differs from the MM block: Dex 17 (MM 21) -2 (CRE-101)") },
        { "ethereal_marauder|Move Silently", (6, "the definition differs from the MM block: Dex 15 (MM 12) +1 (CRE-162)") },
        { "ettercap|Hide", (8, "the definition differs from the MM block: Dex 15 (MM 17) -1 (CRE-163)") },
        { "flamebrother_salamander|Listen", (9, "the definition differs from the MM block: Wis 10 (MM 15) -2 (CRE-166)") },
        { "flamebrother_salamander|Spot", (9, "the definition differs from the MM block: Wis 10 (MM 15) -2 (CRE-166)") },
        { "ghast|Hide", (7, "the definition differs from the MM block: Dex 15 (MM 17) -1 (CRE-149)") },
        { "ghast|Move Silently", (7, "the definition differs from the MM block: Dex 15 (MM 17) -1 (CRE-149)") },
        { "ghost|Hide", (10, "the definition differs from the MM block: Dex 14 (MM 13) +1; armor check penalty +0 (MM -8) +8 (CRE-150); the printed total is also two below its own terms, so 0 ranks +2 (RULES_COVERAGE 4.1)") },
        { "ghost|Listen", (14, "the definition differs from the MM block: Wis 14 (MM 12) +1; feats +2 (MM 0) +2 (CRE-150)") },
        { "ghost|Spot", (14, "the definition differs from the MM block: Wis 14 (MM 12) +1; feats +2 (MM 0) +2 (CRE-150)") },
        { "giant_crocodile|Hide", (0, "the definition differs from the MM block: Dex 10 (MM 12) -1 (CRE-093)") },
        { "giant_praying_mantis|Hide", (1, "the definition differs from the MM block: Dex 12 (MM 8) +2 (CRE-050)") },
        { "greater_shadow|Hide", (15, "the definition differs from the MM block: Dex 16 (MM 15) +1 (CRE-125)") },
        { "harpy|Listen", (6, "the definition differs from the MM block: Wis 10 (MM 12) -1 (CRE-140)") },
        { "harpy|Spot", (2, "the definition differs from the MM block: Wis 10 (MM 12) -1 (CRE-140)") },
        { "hellcat|Hide", (12, "the definition differs from the MM block: Dex 19 (MM 21) -1 (CRE-143)") },
        { "hellcat|Move Silently", (19, "the definition differs from the MM block: Dex 19 (MM 21) -1 (CRE-143)") },
        { "hobgoblin|Hide", (4, "the definition differs from the MM block: armor check penalty -1 (MM -2) +1 (its light_steel_shield id is not an item, CRE-052)") },
        { "hobgoblin|Move Silently", (4, "the definition differs from the MM block: armor check penalty -1 (MM -2) +1 (its light_steel_shield id is not an item, CRE-052)") },
        { "hobgoblin_warrior|Listen", (3, "the definition differs from the MM block: Wis 10 (MM 9) +1 (CRE-182)") },
        { "hobgoblin_warrior|Spot", (3, "the definition differs from the MM block: Wis 10 (MM 9) +1 (CRE-182)") },
        // Step 10c, checked term by term on 2026-12-19 in the same way.
        { "dire_lion|Move Silently", (6, "the printed total is one below its own terms at 0 ranks (+2 Dex, +4 racial), so 0 ranks +1 (RULES_COVERAGE 4.1)") },
        { "magma_mephit|Hide", (9, "the definition differs from the MM block: Dex 8 (MM 13) -2 (CRE-235)") },
        { "magma_mephit|Move Silently", (5, "the definition differs from the MM block: Dex 8 (MM 13) -2 (CRE-235)") },
        { "octopus|Hide", (10, "the definition differs from the MM block: Dex 15 (MM 17) -1 (CRE-247)") },
        { "phantom_fungus|Listen", (6, "the definition differs from the MM block: Wis 14 (MM 11) +2 (CRE-179)") },
        { "phantom_fungus|Spot", (6, "the definition differs from the MM block: Wis 14 (MM 11) +2 (CRE-179)") },
        { "phase_spider|Move Silently", (10, "the definition differs from the MM block: Dex 15 (MM 17) -1 (CRE-180)") },
        { "rat_swarm|Hide", (2, "the definition differs from the MM block: size Large (MM Tiny), -4 instead of +8, -12 (CRE-196)") },
        { "shadow_mastiff|Hide", (9, "the definition differs from the MM block: Dex 15 (MM 13) +1 (CRE-212)") },
        { "shadow_mastiff|Move Silently", (9, "the definition differs from the MM block: Dex 15 (MM 13) +1 (CRE-212)") },
        { "spider_swarm|Hide", (3, "the definition differs from the MM block: size Large (MM Diminutive), -4 instead of +12, -16 (CRE-241); the printed total is also four below its own terms, so 0 ranks +4 (RULES_COVERAGE 4.1)") },
        { "steam_mephit|Hide", (13, "the definition differs from the MM block: Dex 17 (MM 13) +2 (CRE-216)") },
        { "steam_mephit|Move Silently", (9, "the definition differs from the MM block: Dex 17 (MM 13) +2 (CRE-216)") },
        { "svirfneblin|Hide", (7, "the definition differs from the MM block: armor check penalty -2 (MM -7: a chain shirt for banded mail and a buckler) +5 (CRE-227)") },
        { "yeth_hound|Listen", (7, "the printed +11 needs 9 ranks, above the 3-HD maximum of 6 (PHB p.62): capped at 6 ranks (RULES_COVERAGE 4.1)") },
        { "yeth_hound|Spot", (7, "the printed +11 needs 9 ranks, above the 3-HD maximum of 6 (PHB p.62): capped at 6 ranks (RULES_COVERAGE 4.1)") },
        { "yuan_ti_halfblood|Hide", (12, "the definition differs from the MM block: Dex 14 (MM 13) +1; armor check penalty +0 (MM -1) +1 (CRE-257)") },
        { "yuan_ti_halfblood|Listen", (15, "the definition differs from the MM block: Wis 16 (MM 18) -1 (CRE-257)") },
        { "yuan_ti_halfblood|Spot", (15, "the definition differs from the MM block: Wis 16 (MM 18) -1 (CRE-257)") },
        { "yuan_ti_pureblood|Hide", (5, "the definition differs from the MM block: Dex 15 (MM 13) +1; armor check penalty +0 (MM -1) +1 (CRE-258)") },
        { "yuan_ti_pureblood|Listen", (5, "the definition differs from the MM block: Wis 12 (MM 10) +1 (CRE-258)") },
        { "yuan_ti_pureblood|Spot", (5, "the definition differs from the MM block: Wis 12 (MM 10) +1 (CRE-258)") },
        { "monstrous_scorpion_colossal|Hide", (-13, "the printed total is one above its own terms at 0 ranks (-1 Dex, -16 Colossal, +4 racial); mindless, so 0 ranks") },
        { "monstrous_spider_colossal|Spot", (4, "the printed total is three above its own terms at 0 ranks (+4 racial, Wis 10); mindless, so 0 ranks") },
        { "werebear|Spot", (4, "the hybrid column prints one more than the other two forms at the same Wis 11, so 4 ranks") },
        { "dragon_brass_wyrmling|Hide", (8, "the printed total is one below its own terms at 0 ranks (+8 Tiny), so 0 ranks +1 (RULES_COVERAGE 4.1)") },
        { "dragon_gold_adult|Hide", (-3, "the definition differs from the MM block: feats -2 (no Stealthy; the MM sample has it) (CRE-335)") },
        { "dragon_gold_adult|Move Silently", (5, "the definition differs from the MM block: feats -2 (no Stealthy; the MM sample has it) (CRE-335)") },
    };

    /// <summary>
    /// In-scope entries whose MM block prints none of the four skills (no data on purpose): the mindless or "Skills: --"
    /// entries, the lizardfolk (Balance, Jump and Swim only, MM p.169) and the human paladins (the DMG p.118 paladin sample
    /// takes Concentration, Heal and Ride only).
    /// </summary>
    private static readonly string[] NoFourSkillLine =
    {
        "black_pudding", "flesh_golem", "gelatinous_cube", "giant_bombardier_beetle", "giant_fire_beetle",
        "giant_stag_beetle", "giant_worker_ant", "gray_ooze", "lemure", "lizardfolk",
        "human_paladin_3", "human_paladin_5", "human_paladin_7",
        // Step 10c, M-Z: the ochre jelly (Climb only, MM p.202), the shrieker and the violet fungus (mindless, no skills,
        // MM p.112).
        "ochre_jelly", "shrieker", "violet_fungus",
        // Base of the 8th-level table's human barbarian 5, whose ranks are the DMG p.112 barbarian's; no MM entry of its own.
        "human_warrior",
    };

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        NPCDatabase.Init();
        ItemDatabase.Init();
        FeatDefinitions.Init();
        ClassRegistry.Init();

        Debug.Log("====== MM SKILL TOTALS TESTS (CHR-067) ======");

        TestDefinitionsCarryTheData();
        TestCloneIsDeep();
        TestSkeletonAndZombieHaveNoSkills();
        TestEntriesWithoutALineHaveNoData();
        TestEveryReferencedIdIsCovered();
        TestEveryPrintedSkillHasDataAndARow();
        TestDragonsTakeTheMmRule();
        TestDmgNpcRowTakesTheClassSample();
        TestClassSkillFlags();
        TestShadowBrightLightPenaltyIsStored();

        if (GameManager.Instance == null)
        {
            Assert(false, "MM skill total spawn tests need Play mode with a scene GameManager");
        }
        else
        {
            TestGoldenTotals();
            TestRacialBonusIsTypedAndConditionalIsOffTheTotal();
            TestTemplatedSummonKeepsItsSkills();
        }

        Debug.Log($"====== Results: {_passed} passed, {_failed} failed ======");
    }

    private static void TestDefinitionsCarryTheData()
    {
        Debug.Log("--- Every entry with data registers with its ranks, racial and conditional bonuses ---");
        int checkedEntries = 0;
        foreach (MonsterSkillData.Entry e in MonsterSkillData.Entries)
        {
            NPCDefinition def = NPCDatabase.Get(e.NpcId);
            if (!Assert(def != null, $"{e.NpcId} ({e.Source}) is a registered entry"))
                continue;
            checkedEntries++;
            bool same = def.SkillRanks != null && def.SkillRanks.Count == e.Ranks.Count;
            if (same)
                foreach (KeyValuePair<string, int> kvp in e.Ranks)
                    same &= def.SkillRanks.TryGetValue(kvp.Key, out int r) && r == kvp.Value;
            Assert(same, $"{e.NpcId}: definition ranks equal the data", Describe(def.SkillRanks));
            Assert(!ReferenceEquals(def.SkillRanks, e.Ranks), $"{e.NpcId}: the definition holds its own copy of the ranks");
            bool racialSame = def.RacialSkillBonuses != null && def.RacialSkillBonuses.Count == e.RacialBonuses.Count;
            if (racialSame)
                foreach (KeyValuePair<string, int> kvp in e.RacialBonuses)
                    racialSame &= def.RacialSkillBonuses.TryGetValue(kvp.Key, out int v) && v == kvp.Value;
            Assert(racialSame, $"{e.NpcId}: definition racial bonuses equal the data (skill and value)", Describe(def.RacialSkillBonuses));
            bool condSame = def.ConditionalSkillBonuses != null && def.ConditionalSkillBonuses.Count == e.Conditional.Count;
            if (condSame)
                for (int i = 0; i < e.Conditional.Count; i++)
                {
                    ConditionalSkillBonus a = def.ConditionalSkillBonuses[i], b = e.Conditional[i];
                    condSame &= a != null && b != null && !ReferenceEquals(a, b)
                                && string.Equals(a.SkillName, b.SkillName, StringComparison.OrdinalIgnoreCase)
                                && a.Value == b.Value && a.Type == b.Type && a.Condition == b.Condition && a.SourcePage == b.SourcePage;
                }
            Assert(condSame, $"{e.NpcId}: definition conditional bonuses equal the data (skill, value, type, tag, page), each its own copy",
                def.ConditionalSkillBonuses != null ? string.Join("; ", def.ConditionalSkillBonuses) : "null");
        }
        // 123 A-L entries (step 10b), 4 more A-L entries whose text skill line moved into data, 78 M-Z entries (77 MM blocks
        // and wolf_pack_hunter, the MM p.283 wolf under its stored id) and the 60
        // dragons of DragonData (step 10c), and 58 entries of 2026-12-23 (custom creatures, lycanthropes, vermin sizes and MM
        // creatures outside the levels 1-8 tables).
        Assert(checkedEntries == ExpectedEntries, $"{ExpectedEntries} entries carry data (got {checkedEntries})");

        int rowCreatures = 0;
        var seen = new HashSet<string>();
        foreach (var row in Rows)
            if (seen.Add(row.id)) rowCreatures++;
        int ruleDragons = 0;
        foreach (MonsterSkillData.Entry e in MonsterSkillData.Entries)
            if (e.NpcId.StartsWith("dragon_", StringComparison.Ordinal) && !MonsterSkillData.DragonSamples.ContainsKey(e.NpcId))
                ruleDragons++;
        Assert(rowCreatures == checkedEntries - ruleDragons,
            $"every entry with data but the {ruleDragons} dragons without an MM sample has golden rows ({rowCreatures} creatures, {Rows.Length} rows)");
    }

    private const int ExpectedEntries = 123 + 4 + 78 + 60 + 58;

    private static void TestCloneIsDeep()
    {
        Debug.Log("--- Clone copies the skill data (CRE-023) ---");
        NPCDefinition template = NPCDatabase.Get("lion");
        if (!Assert(template != null, "lion is registered"))
            return;
        NPCDefinition clone = template.Clone();
        Assert(!ReferenceEquals(clone.SkillRanks, template.SkillRanks), "Clone: SkillRanks is a new dictionary");
        Assert(!ReferenceEquals(clone.RacialSkillBonuses, template.RacialSkillBonuses), "Clone: RacialSkillBonuses is a new dictionary");
        Assert(!ReferenceEquals(clone.ConditionalSkillBonuses, template.ConditionalSkillBonuses), "Clone: ConditionalSkillBonuses is a new list");
        Assert(clone.ConditionalSkillBonuses.Count == 1 && !ReferenceEquals(clone.ConditionalSkillBonuses[0], template.ConditionalSkillBonuses[0]),
            "Clone: each conditional bonus is copied");
        clone.SkillRanks["Hide"] = 99;
        clone.RacialSkillBonuses["Hide"] = 99;
        clone.ConditionalSkillBonuses[0].Value = 99;
        Assert(template.SkillRanks["Hide"] == 0 && template.RacialSkillBonuses["Hide"] == 4 && template.ConditionalSkillBonuses[0].Value == 8,
            "changing a clone leaves the template alone");
        Assert(clone.SkillRanks.ContainsKey("move silently"), "the ranks dictionary is case-insensitive after Clone");
    }

    private static void TestSkeletonAndZombieHaveNoSkills()
    {
        Debug.Log("--- A skeleton or zombie has no skills (MM p.226, p.266) ---");
        NPCDefinition bugbear = NPCDatabase.Get("bugbear");
        if (!Assert(bugbear != null && bugbear.SkillRanks.Count > 0, "bugbear has ranks"))
            return;
        NPCDefinition skel = SkeletonTemplate.Apply(bugbear);
        Assert(skel != null && skel.SkillRanks.Count == 0 && skel.RacialSkillBonuses.Count == 0 && skel.ConditionalSkillBonuses.Count == 0,
            "bugbear skeleton: no ranks, racial or conditional skill bonuses");
        NPCDefinition zombie = ZombieTemplate.Apply(bugbear);
        Assert(zombie != null && zombie.SkillRanks.Count == 0 && zombie.RacialSkillBonuses.Count == 0,
            "bugbear zombie: no ranks or racial skill bonuses");
        Assert(bugbear.SkillRanks.Count > 0 && bugbear.RacialSkillBonuses.ContainsKey("Move Silently"),
            "the templates leave the bugbear entry's data alone");
    }

    private static void TestEntriesWithoutALineHaveNoData()
    {
        Debug.Log("--- In-scope entries without a four-skill line carry none ---");
        foreach (string id in NoFourSkillLine)
        {
            NPCDefinition def = NPCDatabase.Get(id);
            if (!Assert(def != null, $"{id} is registered"))
                continue;
            Assert(MonsterSkillData.Get(id) == null && def.SkillRanks.Count == 0, $"{id}: no four-skill ranks (its MM block prints none)");
        }
    }

    private static void TestEveryReferencedIdIsCovered()
    {
        Debug.Log("--- Every id of the DMG tables and the summon lists has data or a listed reason ---");
        var referenced = new SortedSet<string>(StringComparer.Ordinal);
        Dictionary<int, DungeonEncounterTable> tables = DungeonEncounterTableData.BuildAllTables();
        if (Assert(tables != null && tables.Count > 0, "the DMG encounter tables build"))
        {
            // The hard-coded tables and the CSV ones that play uses.
            foreach (Dictionary<int, DungeonEncounterTable> set in new[] { tables, DungeonEncounterTableManager.GetAllTables() })
                foreach (DungeonEncounterTable table in set.Values)
                    foreach (DungeonEncounterTableEntry entry in table.Entries)
                        if (entry?.Creatures != null)
                            foreach (EncounterCreatureEntry c in entry.Creatures)
                                if (!string.IsNullOrEmpty(c?.BaseCreatureId)) referenced.Add(c.BaseCreatureId);
        }
        foreach (string field in new[] { "OptionsByLevel", "NaturesAllyOptionsByLevel" })
        {
            var fi = typeof(SummonMonsterLists).GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var lists = fi?.GetValue(null) as Dictionary<int, List<SummonMonsterOption>>;
            if (!Assert(lists != null, $"SummonMonsterLists.{field} is readable"))
                continue;
            foreach (List<SummonMonsterOption> options in lists.Values)
                if (options != null)
                    foreach (SummonMonsterOption o in options)
                        if (!string.IsNullOrEmpty(o?.NpcDefinitionId)) referenced.Add(o.NpcDefinitionId);
        }

        var none = new HashSet<string>(NoFourSkillLine, StringComparer.Ordinal);
        var missing = new List<string>();
        int covered = 0;
        var unregistered = new List<string>();
        foreach (string id in referenced)
        {
            if (id.Length == 0)
                continue;
            if (NPCDatabase.Get(id) == null)
            {
                unregistered.Add(id);
                continue;
            }
            // A skeleton or zombie has no skills (MM p.226, p.266).
            if (MonsterSkillData.Get(id) != null || none.Contains(id)
                || id.StartsWith("skeleton_", StringComparison.Ordinal) || id.StartsWith("zombie_", StringComparison.Ordinal))
                covered++;
            else
                missing.Add(id);
        }
        Assert(missing.Count == 0, $"every id the DMG tables and summon lists reference has four-skill data or a NoFourSkillLine reason ({covered} covered)",
            "missing: " + string.Join(", ", missing));
        Assert(covered >= 195, $"the coverage check reaches the in-scope set (at least 195 registered ids, got {covered})",
            unregistered.Count > 0 ? "unregistered (no NPCDatabase entry): " + string.Join(", ", unregistered) : null);
    }

    /// <summary>
    /// Every entry with data has a rank for exactly the four skills its MM block prints (each printed skill has a golden
    /// row, and a skill the block leaves out takes no ranks: the creature rolls it with its ability, size and racial terms
    /// only). The dragons without a sample block are checked by <see cref="TestDragonsTakeTheMmRule"/>.
    /// </summary>
    private static void TestEveryPrintedSkillHasDataAndARow()
    {
        Debug.Log("--- Each entry's ranked skills are exactly the four-skill totals its MM block prints ---");
        var printed = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var row in Rows)
        {
            if (!printed.TryGetValue(row.id, out HashSet<string> set))
                printed[row.id] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            set.Add(row.skill);
        }
        var mismatched = new List<string>();
        int checkedEntries = 0;
        foreach (MonsterSkillData.Entry e in MonsterSkillData.Entries)
        {
            if (!printed.TryGetValue(e.NpcId, out HashSet<string> set))
                continue;
            checkedEntries++;
            bool same = set.Count == e.Ranks.Count;
            foreach (string skill in set)
                same &= e.Ranks.ContainsKey(skill);
            if (!same)
                mismatched.Add($"{e.NpcId} (rows {string.Join("/", set)}; ranks {Describe(e.Ranks)})");
        }
        Assert(mismatched.Count == 0, $"every entry ranks exactly its printed skills ({checkedEntries} entries)", string.Join("; ", mismatched));
    }

    private static void TestDragonsTakeTheMmRule()
    {
        Debug.Log("--- The dragons: Listen and Spot at HD + 3 without a sample block (MM p.69, delegated RAW reading 2026-12-19); the sample's ranks with one ---");
        int dragons = 0, samples = 0;
        var wrong = new List<string>();
        foreach (DragonType type in DragonData.AllTypes())
        {
            DragonTypeTemplate template = DragonData.GetTemplate(type);
            foreach (DragonAgeCategory age in DragonData.AllAges())
            {
                string id = DragonData.GetNPCId(type, age);
                MonsterSkillData.Entry e = MonsterSkillData.Get(id);
                NPCDefinition def = NPCDatabase.Get(id);
                dragons++;
                if (e == null || def == null)
                {
                    wrong.Add(id + " (no data or no definition)");
                    continue;
                }
                if (MonsterSkillData.DragonSamples.ContainsKey(id))
                {
                    samples++;
                    continue; // golden rows
                }
                int max = template.AgeStats[age].HitDice + 3;
                bool ok = e.Ranks.Count == 2 && Rank(def, "Listen") == max && Rank(def, "Spot") == max && def.HitDice + 3 == max;
                if (!ok)
                    wrong.Add($"{id} (HD {def.HitDice}, ranks {Describe(def.SkillRanks)}, expected Listen and Spot {max})");
            }
        }
        Assert(dragons == 60 && wrong.Count == 0, $"all {dragons} dragons have data; the {dragons - samples} without a sample have Listen and Spot at HD + 3 and no Hide or Move Silently ranks",
            string.Join("; ", wrong));
        Assert(samples == 8, $"the eight MM sample ages from wyrmling to adult use their blocks (got {samples})");
    }

    private static void TestTemplatedSummonKeepsItsSkills()
    {
        Debug.Log("--- A celestial or fiendish summon keeps its base creature's skills (MM p.31, p.108) ---");
        foreach ((string baseId, string template, string[] skills) in new[]
                 {
                     ("dog", "celestial", new[] { "Listen", "Spot" }),
                     ("monstrous_spider_small", "fiendish", new[] { "Hide", "Spot" }),
                 })
        {
            NPCDefinition baseDef = NPCDatabase.Get(baseId);
            if (!Assert(baseDef != null, $"{baseId} is registered"))
                continue;
            NPCDefinition withTemplate = baseDef.Clone();
            withTemplate.AppliedTemplateIds.Add(template);
            NPCDefinition templated = CreatureTemplateRegistry.ApplyTemplatesClone(withTemplate);
            if (!Assert(templated != null && CreatureTemplateRegistry.IsTemplateBaked(templated, template), $"{template} {baseId}: the template applies"))
                continue;
            bool sameRanks = templated.SkillRanks.Count == baseDef.SkillRanks.Count;
            foreach (KeyValuePair<string, int> kvp in baseDef.SkillRanks)
                sameRanks &= templated.SkillRanks.TryGetValue(kvp.Key, out int r) && r == kvp.Value;
            Assert(sameRanks && !ReferenceEquals(templated.SkillRanks, baseDef.SkillRanks), $"{template} {baseId}: the same ranks in its own copy",
                Describe(templated.SkillRanks));
            CharacterController a = Spawn(baseDef.Clone(), baseId + "_base");
            CharacterController b = Spawn(templated, baseId + "_" + template);
            try
            {
                // The template's own ability changes (CRE-008: the game's template raises Dex or Wis, which the MM
                // template does not) move a total only by the ability modifier; every other term stays the base's.
                foreach (string skill in skills)
                {
                    bool dex = skill == "Hide" || skill == "Move Silently";
                    int abilityShift = dex ? b.Stats.DEXMod - a.Stats.DEXMod : b.Stats.WISMod - a.Stats.WISMod;
                    int expected = a.Stats.GetSkillBonus(skill) + abilityShift;
                    Assert(b.Stats.GetSkillBonus(skill) == expected,
                        $"{template} {baseId}: {skill} {Fmt(b.Stats.GetSkillBonus(skill))} is the base's {Fmt(a.Stats.GetSkillBonus(skill))} plus only the template's ability shift {Fmt(abilityShift)} (CRE-008)",
                        Breakdown(b.Stats, skill));
                    Assert(b.Stats.EffectSkillBonus(skill) == a.Stats.EffectSkillBonus(skill),
                        $"{template} {baseId}: {skill} keeps the base's racial ledger bonus {Fmt(a.Stats.EffectSkillBonus(skill))}");
                }
            }
            finally
            {
                Cleanup(a);
                Cleanup(b);
            }
        }
    }

    private static void TestDmgNpcRowTakesTheClassSample()
    {
        Debug.Log("--- A DMG encounter NPC row takes its class's DMG sample ranks (delegated RAW reading 2026-12-19) ---");
        ICharacterClass rogue = ClassRegistry.GetClass("Rogue");
        ICharacterClass druid = ClassRegistry.GetClass("Druid");
        ICharacterClass fighter = ClassRegistry.GetClass("Fighter");
        NPCDefinition goblin = NPCDatabase.Get("goblin")?.Clone();
        if (Assert(rogue != null && goblin != null, "Rogue class and goblin entry exist"))
        {
            CreatureClassEngine.ApplyEncounterClassLevel(goblin, rogue, 5, ClassAdvancement.DmgNpc);
            Assert(Rank(goblin, "Hide") == 8 && Rank(goblin, "Listen") == 8 && Rank(goblin, "Move Silently") == 4 && Rank(goblin, "Spot") == 8,
                "goblin rogue 5: the DMG p.123 sample's ranks replace the warrior's (Hide 8, Listen 8, Move Silently 4, Spot 8)",
                Describe(goblin.SkillRanks));
            Assert(goblin.RacialSkillBonuses.TryGetValue("Move Silently", out int ms) && ms == 4,
                "goblin rogue 5 keeps the goblin's +4 racial bonus on Move Silently (MM p.133)");
        }
        NPCDefinition hobgoblin = NPCDatabase.Get("hobgoblin")?.Clone();
        if (Assert(fighter != null && hobgoblin != null, "Fighter class and hobgoblin entry exist"))
        {
            CreatureClassEngine.ApplyEncounterClassLevel(hobgoblin, fighter, 5, ClassAdvancement.DmgNpc);
            Assert(Rank(hobgoblin, "Move Silently") == 1 && hobgoblin.SkillRanks.Count == 1,
                "hobgoblin fighter 5: the DMG p.117 sample's Move Silently 1 only", Describe(hobgoblin.SkillRanks));
        }
        NPCDefinition lizardfolk = NPCDatabase.Get("lizardfolk")?.Clone();
        if (Assert(druid != null && lizardfolk != null, "Druid class and lizardfolk entry exist"))
        {
            CreatureClassEngine.ApplyEncounterClassLevel(lizardfolk, druid, 5, ClassAdvancement.DmgNpc);
            Assert(lizardfolk.SkillRanks.Count == 0, "lizardfolk druid 5: the DMG p.115 sample has none of the four skills",
                Describe(lizardfolk.SkillRanks));
        }
        ICharacterClass cleric = ClassRegistry.GetClass("Cleric");
        Assert(MonsterSkillData.DmgNpcSampleRank("Cleric", 5, "Listen") == 4,
            "cleric sample: Listen 4 ranks (DMG p.114 prints +11, but Listen is a cleric cross-class skill: 4 is the 5th-level maximum, PHB p.62)");
        Assert(MonsterSkillData.DmgNpcSampleRank("Monk", 3, "Hide") == 6 && MonsterSkillData.DmgNpcSampleRank("Monk", 7, "Hide") == 10
               && MonsterSkillData.DmgNpcSampleRank("Rogue", 7, "Move Silently") == 5 && MonsterSkillData.DmgNpcSampleRank("Cleric", 3, "Listen") == 3,
            "another level scales the sample: rank x (level + 3) / 8 (monk Hide 6 at 3rd, 10 at 7th; rogue Move Silently 5 at 7th; cleric Listen 3 at 3rd)");
        NPCDefinition trogBase = NPCDatabase.Get("troglodyte");
        NPCDefinition trog = trogBase?.Clone();
        if (Assert(cleric != null && trog != null, "Cleric class and troglodyte entry exist"))
        {
            bool listed = trogBase.SkillRanks.TryGetValue("Listen", out int baseListen);
            CreatureClassEngine.ApplyEncounterClassLevel(trog, cleric, 5, ClassAdvancement.DmgNpc);
            int hd = Mathf.Max(1, trog.HitDice);
            int cap = listed ? hd + 3 : (hd + 3) / 2;
            int expected = Mathf.Min(cap, baseListen + 4);
            Assert(Rank(trog, "Listen") == expected,
                $"troglodyte cleric 5 ({hd} HD): Listen {expected} ranks, the sample's 4 added to its own {baseListen} within the {(listed ? "class" : "cross-class")} maximum {cap} (PHB p.62)",
                Describe(trog.SkillRanks));
            Assert(NpcSkillRules.IsClassSkillOf(trog, "Listen") == listed,
                $"troglodyte cleric 5: Listen is {(listed ? "a racial class skill" : "cross-class (not a cleric skill, no racial listing)")}");
        }
        NPCDefinition monsterGoblin = NPCDatabase.Get("goblin")?.Clone();
        if (rogue != null && monsterGoblin != null)
        {
            CreatureClassEngine.ApplyClassToDefinition(monsterGoblin, rogue, 5, ClassAdvancement.Monster);
            Assert(Rank(monsterGoblin, "Hide") == 1, "outside the DMG rows the base keeps its ranks", Describe(monsterGoblin.SkillRanks));
        }
    }

    private static void TestClassSkillFlags()
    {
        Debug.Log("--- A spawned rank is a class skill only when a class or the racial Hit Dice make it one (PHB p.62, MM p.291) ---");
        NPCDefinition lion = NPCDatabase.Get("lion");
        if (lion != null)
            Assert(NpcSkillRules.IsClassSkillOf(lion, "Hide") && NpcSkillRules.IsClassSkillOf(lion, "Move Silently"),
                "lion (racial Hit Dice only): its MM skills are class skills");
        NPCDefinition goblin = NPCDatabase.Get("goblin");
        if (goblin != null)
            Assert(!NpcSkillRules.IsClassSkillOf(goblin, "Hide") && !NpcSkillRules.IsClassSkillOf(goblin, "Listen"),
                "goblin warrior 1: Hide and Listen are warrior cross-class skills (PHB p.62; DMG p.109)");
        ICharacterClass fighter = ClassRegistry.GetClass("Fighter");
        ICharacterClass rogue = ClassRegistry.GetClass("Rogue");
        NPCDefinition hobgoblin = NPCDatabase.Get("hobgoblin")?.Clone();
        if (fighter != null && hobgoblin != null)
        {
            CreatureClassEngine.ApplyEncounterClassLevel(hobgoblin, fighter, 5, ClassAdvancement.DmgNpc);
            Assert(!NpcSkillRules.IsClassSkillOf(hobgoblin, "Move Silently"),
                "hobgoblin fighter 5: the sample's Move Silently is a fighter cross-class skill (PHB p.37)");
        }
        NPCDefinition goblinRogue = NPCDatabase.Get("goblin")?.Clone();
        if (rogue != null && goblinRogue != null)
        {
            CreatureClassEngine.ApplyEncounterClassLevel(goblinRogue, rogue, 5, ClassAdvancement.DmgNpc);
            Assert(NpcSkillRules.IsClassSkillOf(goblinRogue, "Hide") && NpcSkillRules.IsClassSkillOf(goblinRogue, "Spot"),
                "goblin rogue 5: Hide and Spot are rogue class skills");
        }
    }

    private static void TestShadowBrightLightPenaltyIsStored()
    {
        Debug.Log("--- The greater shadow keeps both of its MM p.222 Hide conditions ---");
        NPCDefinition shadow = NPCDatabase.Get("greater_shadow");
        if (!Assert(shadow != null, "greater_shadow is registered"))
            return;
        ConditionalSkillBonus dim = shadow.ConditionalSkillBonuses.Find(b => b.Condition == SkillBonusConditions.ShadowyIllumination);
        ConditionalSkillBonus bright = shadow.ConditionalSkillBonuses.Find(b => b.Condition == SkillBonusConditions.BrightLight);
        Assert(dim != null && dim.SkillName == "Hide" && dim.Value == 4 && dim.Type == BonusType.Racial && dim.SourcePage == 222,
            "greater shadow: +4 racial on Hide in shadowy illumination (MM p.222)");
        Assert(bright != null && bright.SkillName == "Hide" && bright.Value == -4 && bright.SourcePage == 222,
            "greater shadow: -4 on Hide in brightly lit areas (MM p.222)");
    }

    private static void TestGoldenTotals()
    {
        Debug.Log($"--- Golden rows: GetSkillBonus equals the printed total ({Rows.Length} rows) ---");
        string currentId = null;
        CharacterController cc = null;
        NPCDefinition currentDef = null;
        int exceptionsUsed = 0;
        try
        {
            foreach (var row in Rows)
            {
                if (row.id != currentId)
                {
                    Cleanup(cc);
                    cc = null;
                    currentId = row.id;
                    NPCDefinition def = NPCDatabase.Get(row.id);
                    currentDef = def;
                    if (!Assert(def != null, $"{row.id} is registered"))
                        continue;
                    cc = Spawn(def.Clone(), row.id);
                }
                if (cc == null)
                    continue;

                CharacterStats s = cc.Stats;
                int got = StandardGearSkillBonus(s, currentDef, row.skill);
                string key = row.id + "|" + row.skill;
                if (Exceptions.TryGetValue(key, out var ex))
                {
                    exceptionsUsed++;
                    Assert(got == ex.gameTotal, $"{row.id} {row.skill}: game {Fmt(ex.gameTotal)} for the printed {Fmt(row.total)} ({row.page}; listed: {ex.reason})",
                        Breakdown(s, row.skill));
                    continue;
                }
                Assert(got == row.total, $"{row.id} {row.skill} {Fmt(row.total)} ({row.page})", Breakdown(s, row.skill));
            }
        }
        finally
        {
            Cleanup(cc);
        }
        Assert(exceptionsUsed == Exceptions.Count, $"every listed exception is a golden row ({exceptionsUsed} of {Exceptions.Count})");
    }

    private static void TestRacialBonusIsTypedAndConditionalIsOffTheTotal()
    {
        Debug.Log("--- The entry's racial bonus is a typed Racial bonus; a conditional bonus stays off the total ---");
        NPCDefinition lion = NPCDatabase.Get("lion");
        if (!Assert(lion != null, "lion is registered"))
            return;
        CharacterController cc = Spawn(lion.Clone(), "lion_typed");
        try
        {
            CharacterStats s = cc.Stats;
            Assert(s.EffectSkillBonus("Hide") == 4 && s.Bonuses.BestOfType(BonusTarget.Skill, BonusType.Racial, "Hide") == 4,
                "lion: the +4 racial bonus on Hide is in the bonus ledger as Racial (MM p.275)", Breakdown(s, "Hide"));
            Assert(s.GetRacialSkillModifier("Hide") == s.SizeHideModifier,
                "lion: GetRacialSkillModifier adds only the size term (no race), so the racial bonus is not counted twice", Breakdown(s, "Hide"));
            List<ConditionalSkillBonus> hideCond = NpcSkillRules.ConditionalBonusesFor(s, "Hide");
            Assert(hideCond.Count == 1 && hideCond[0].Value == 8 && hideCond[0].Condition == SkillBonusConditions.TallGrassOrUndergrowth,
                "lion: the +8 in tall grass or undergrowth is stored with its tag (MM p.275)");
            Assert(s.GetSkillBonus("Hide") == 3, "lion: Hide stays +3, the printed total, without the conditional bonus", Breakdown(s, "Hide"));
            // Applied as batch 17 will (its own ledger source), the +8 stacks with the +4 racial bonus: Hide +11, the +12
            // racial bonus of tall grass (MM p.275) over the same other terms.
            var appliedBy = new object();
            s.Bonuses.Add(appliedBy, BonusTarget.Skill, hideCond[0].Type, hideCond[0].Value, NpcSkillRules.ConditionalLedgerSource(hideCond[0]),
                label: "tall grass", detail: "Hide");
            Assert(s.GetSkillBonus("Hide") == 11, "lion in tall grass: the conditional +8 under its own source stacks with the racial +4 (Hide +11)",
                Breakdown(s, "Hide"));
            s.Bonuses.RemoveOwner(appliedBy);
            Assert(s.GetSkillBonus("Hide") == 3, "lion: removing the conditional bonus restores Hide +3", Breakdown(s, "Hide"));
            NPCDefinition shadow = NPCDatabase.Get("greater_shadow");
            if (shadow != null)
            {
                CharacterController sc = Spawn(shadow.Clone(), "greater_shadow_conditions");
                try
                {
                    Assert(NpcSkillRules.ConditionalBonusesFor(sc.Stats, "Hide").Count == 2,
                        "greater shadow: the spawn carries both Hide conditions, off the total");
                }
                finally
                {
                    Cleanup(sc);
                }
            }
            Assert(s.Skills.TryGetValue("Move Silently", out Skill ms) && ms.Ranks == 4 && ms.IsClassSkill,
                "lion: Move Silently has its 4 ranks as a class skill");
        }
        finally
        {
            Cleanup(cc);
        }
    }

    private static readonly string[] UpgradePrefixes = { "mw_", "mithral_", "adamantine_" };

    /// <summary>
    /// <paramref name="s"/>'s total in <paramref name="skill"/> with the definition's own armor and shield: the spawn may
    /// upgrade a listed armor or shield to masterwork or a special material at random by CR
    /// (ItemMaterialFactory.GetRandomMaterialArmor), which lowers the armor check penalty; the MM block is the standard
    /// item, so the golden rows put the listed item back for the reading (and restore the spawned one).
    /// </summary>
    private static int StandardGearSkillBonus(CharacterStats s, NPCDefinition def, string skill)
    {
        ItemData armor = s.EquippedArmorItem, shield = s.EquippedShieldItem;
        try
        {
            s.EquippedArmorItem = ListedStandardItem(armor, def);
            s.EquippedShieldItem = ListedStandardItem(shield, def);
            return s.GetSkillBonus(skill);
        }
        finally
        {
            s.EquippedArmorItem = armor;
            s.EquippedShieldItem = shield;
        }
    }

    private static ItemData ListedStandardItem(ItemData item, NPCDefinition def)
    {
        if (item == null || string.IsNullOrEmpty(item.Id) || def?.EquipmentIds == null)
            return item;
        foreach (string prefix in UpgradePrefixes)
        {
            if (!item.Id.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            string baseId = item.Id.Substring(prefix.Length);
            bool listedUpgraded = def.EquipmentIds.Exists(e => e.ItemId == item.Id);
            bool listedBase = def.EquipmentIds.Exists(e => e.ItemId == baseId);
            if (listedUpgraded || !listedBase)
                return item;
#pragma warning disable CS0618 // the definition lists items by storage string
            ItemData listed = ItemDatabase.Get(baseId); // read only: restored before anything else runs
#pragma warning restore CS0618
            return listed ?? item;
        }
        return item;
    }

    private static int Rank(NPCDefinition def, string skill)
        => def?.SkillRanks != null && def.SkillRanks.TryGetValue(skill, out int r) ? r : 0;

    private static CharacterController Spawn(NPCDefinition def, string label)
    {
        var go = new GameObject("MmSkillTotalsTest_" + label);
        CharacterController cc = go.AddComponent<CharacterController>();
        GameManager.Instance.InitializeNPCFromDefinition(cc, def, SpawnPos, null, null);
        return cc;
    }

    private static void Cleanup(CharacterController cc)
    {
        if (cc == null)
            return;
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.Grid != null)
            gm.Grid.ClearCreatureOccupancy(cc);
        Object.DestroyImmediate(cc.gameObject);
    }

    private static string Breakdown(CharacterStats s, string skill)
    {
        int ranks = s.Skills != null && s.Skills.TryGetValue(skill, out Skill sk) && sk != null ? sk.Ranks : 0;
        return $"total {Fmt(s.GetSkillBonus(skill))}: ranks {ranks}, DEX {s.DEX}, WIS {s.WIS}, size {s.CurrentSizeCategory}, " +
               $"racial(race+size) {Fmt(s.GetRacialSkillModifier(skill))}, feats {Fmt(s.GetFeatSkillBonus(skill))}, " +
               $"ledger {Fmt(s.EffectSkillBonus(skill))}, ACP {Fmt(s.GetArmorCheckPenaltyForSkill(skill))}, race {(s.Race != null ? s.Race.RaceName : "none")}";
    }

    private static string Describe(Dictionary<string, int> map)
    {
        if (map == null) return "null";
        var parts = new List<string>();
        foreach (KeyValuePair<string, int> kvp in map) parts.Add(kvp.Key + " " + kvp.Value);
        return "{" + string.Join(", ", parts) + "}";
    }

    private static string Fmt(int v) => v >= 0 ? "+" + v : v.ToString();

    private static bool Assert(bool condition, string label, string detail = null)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  PASS: {label}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  FAIL: {label}" + (detail != null ? $" ({detail})" : ""));
        }
        return condition;
    }
}
}
