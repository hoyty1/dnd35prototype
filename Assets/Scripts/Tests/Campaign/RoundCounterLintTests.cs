#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Tests.Campaign
{
/// <summary>
/// No count of rounds may be forgotten when time passes outside a fight (gameplay loop step 29). Every place in the game code that
/// takes a round off something is found by its text and must be sorted here, and so must every field of CharacterStats that holds
/// rounds. A new one that can run on a party member between two fights needs its line in <see cref="RoundCounters"/>, its tick in
/// GameManager.TickRoundOutsideFight and its case in <see cref="TimePassageTests"/>. Either mode.
/// </summary>
public static class RoundCounterLintTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== ROUND COUNTER LINT TESTS (gameplay loop step 29) ==========");
        TestCountdowns();
        TestStatsFields();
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

    // ── Countdowns in the code ──────────────────────────────────────────

    private const string Counted = "counted: ", Repeats = "repeats a tracked effect: ", Field = "goes with the battlefield: ", Unused = "nothing in play reaches it: ", Other = "no duration on a creature: ";

    /// <summary>"File.cs name", how many places, and what becomes of it when time passes outside a fight.</summary>
    private static readonly (string site, int places, string why)[] Sorted =
    {
        ("ActiveSpellEffect.cs RemainingRounds", 1, Counted + "tracked spells"),
        ("StatusEffect.cs RemainingRounds", 1, Counted + "conditions"),
        ("EffectService.cs DurationRemainingRounds", 3, Counted + "Resist Energy, Protection from Energy, Vampiric Touch's hit points"),
        ("EffectService.cs roundsRemaining", 1, Counted + "a cleric's flag without a tracked effect"),
        ("CharacterController.cs RemainingRounds", 2, Counted + "Ray of Enfeeblement, Touch of Idiocy"),
        ("CharacterController.cs DurationRemainingRounds", 2, Counted + "a detection (each round); Expeditious Retreat's repeats its tracked effect, and its tick has no caller"),
        ("GameManager.SpellCasting.cs DurationRemainingRounds", 1, Counted + "a detection, each round"),
        ("GameManager.SpellCasting.cs RemainingDamageRounds", 1, Counted + "an acid arrow, each round"),
        ("ItemSpellEffect.cs RemainingRounds", 1, Counted + "spells on items, the stash's too"),
        ("EmanationEffectData.cs RemainingRounds", 1, Counted + "emanations"),
        ("CommandUndeadEffectData.cs DurationRemainingRounds", 1, Counted + "control links"),
        ("GameManager_DomainPowers.cs StrengthDomainBonusRounds", 1, Counted + "domain powers"),
        ("GameManager_DomainPowers.cs TravelDomainFreedomRounds", 1, Counted + "domain powers"),
        ("CharacterStats.cs RageRoundsRemaining", 1, Counted + "rage"),
        ("BardicMusicData.cs LingerRoundsRemaining", 1, Counted + "bardic music, each round"),
        ("WildShapeRules.cs DurationRounds", 1, Counted + "wild shape"),
        ("RecoveryRules.cs WakingRollRounds", 1, Counted + "a stable creature's hour"),
        ("CharacterController.cs _breathWeaponCooldownRemaining", 2, Counted + "a breath's recharge (its tick, and the line for RoundCounters)"),
        ("CharacterController.cs _rangedSpecialAttackCooldownRounds", 2, Counted + "a ranged special attack's recharge (the same)"),
        ("CharacterController.cs _terrainManipulationDurationRemaining", 2, Counted + "a terrain power (the same)"),
        ("CharacterController.cs _regenerationSuppressedRoundsRemaining", 1, Counted + "regeneration, each round"),

        ("InvisibilitySphereEffect.cs RemainingRounds", 1, Repeats + "its members' records show the sphere's rounds"),

        ("PersistentAreaEffect.cs RoundsRemaining", 1, Field + "areas"),
        ("WebAreaEffect.cs _burnRoundsRemaining", 1, Field + "a burning web"),
        ("WindEffect.cs RoundsRemaining", 1, Field + "winds"),
        ("GameManager_Grease.cs RemainingRounds", 1, Field + "grease"),
        ("GameManager_FlamingSphere.cs RemainingRounds", 1, Field + "flaming spheres"),
        ("GameManager.SpellCasting.cs RemainingRounds", 1, Field + "summoned creatures (R12)"),
        ("PoisonTiming.cs RoundsUntilSecondary", 1, Field + "a poison's second save is made when the fight ends"),

        ("ScareEffectData.cs DurationRemainingRounds", 1, Unused + "the record ends with its condition (CharacterController.DropFearAndParalysisRecordsFor)"),
        ("GhoulTouchEffectData.cs ParalysisRemainingRounds", 1, Unused + "the same"),
        ("GameManager_Spells_S.cs SpiritualWeaponRoundsRemaining", 1, Unused + "the weapon goes with its tracked effect; its later attacks are not built (SPL-043)"),
        ("WildShapeData.cs RoundsRemaining", 1, Unused + "an older model that only tests use (CHR-048)"),
        ("SummoningService.cs RemainingRounds", 1, Unused + "a dormant copy (CORE-023)"),
        ("WondrousItemActivation.cs WondrousHasteRoundsRemaining", 1, Unused + "boots of speed cannot be activated (ITM-019, ITM-021)"),
        ("AnimatedShieldBehavior.cs _animationRoundsRemaining", 1, Unused + "specific items do not enter play (ITM-025)"),
        ("MithralFullPlateOfSpeedBehavior.cs _roundsRemaining", 1, Unused + "the same (ITM-025)"),
        ("WingedShieldBehavior.cs _flyRoundsRemaining", 1, Unused + "the same (ITM-025)"),

        ("CampaignClock.cs rounds", 1, Other + "the clock's own stretch of time"),
    };

    private const string Name = @"(\w*(?:rounds\w*|CooldownRemaining|DurationRemaining))";
    private static readonly Regex[] Countdown =
    {
        new Regex(Name + @"(?:\[[^\]]*\])?\s*(?:--|-=)", RegexOptions.IgnoreCase), // x.Rounds--, x.Rounds -= n
        new Regex(@"--\s*(?:\w+\.)*" + Name, RegexOptions.IgnoreCase), // --x.Rounds
        new Regex(@"\.Max\(\s*\d+\s*,\s*(?:\w+\.)*" + Name + @"\s*-\s*1\s*\)", RegexOptions.IgnoreCase), // Mathf.Max(0, x.Rounds - 1)
    };

    private static void Find(string file, string text, SortedDictionary<string, int> found)
    {
        foreach (string line in text.Split('\n'))
        {
            if (!line.Contains("--") && !line.Contains("-=") && !line.Contains(".Max("))
                continue; // most lines, without the search
            string code = line.Split(new[] { "//" }, StringSplitOptions.None)[0];
            foreach (Match match in Countdown.SelectMany(r => r.Matches(code).Cast<Match>()))
            {
                string site = file + " " + match.Groups[1].Value;
                found.TryGetValue(site, out int n);
                found[site] = n + 1;
            }
        }
    }

    private static void TestCountdowns()
    {
        var control = new SortedDictionary<string, int>(StringComparer.Ordinal);
        Find("X.cs", "a.FooRoundsLeft--;\nif (--b.c.barRounds > 0)\nx = Mathf.Max(0, y.RemainingRounds - 1); // z.OtherRounds--\n_fooCooldownRemaining -= n;\nrounds[c]--;\ncount--;", control);
        Assert(string.Join(", ", control.Keys) == "X.cs FooRoundsLeft, X.cs RemainingRounds, X.cs _fooCooldownRemaining, X.cs barRounds, X.cs rounds",
            "Control: the search finds each way a round is taken off, and no comment", string.Join(", ", control.Keys));

        var found = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (string path in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories))
        {
            string file = Path.GetFileName(path);
            if (!path.Replace('\\', '/').Contains("/Tests/") && file != "RoundCounters.cs")
                Find(file, File.ReadAllText(path), found);
        }
        Dictionary<string, int> sorted = Sorted.ToDictionary(s => s.site, s => s.places);
        List<string> wrong = found.Where(f => !sorted.TryGetValue(f.Key, out int places) || places != f.Value).Select(f => f.Key + " x" + f.Value).ToList();
        Assert(wrong.Count == 0, "Every countdown of rounds in the game code is sorted: a new one needs its line in RoundCounters, or a reason why not", string.Join(", ", wrong));
        List<string> gone = sorted.Keys.Where(s => !found.ContainsKey(s)).ToList();
        Assert(gone.Count == 0, "No line of the list is out of date", string.Join(", ", gone));
    }

    // ── Fields of CharacterStats ────────────────────────────────────────

    private static readonly Dictionary<string, string> StatsFields = new Dictionary<string, string>
    {
        { "RageRoundsRemaining", Counted + "rage" },
        { "StrengthDomainBonusRounds", Counted + "strength domain" },
        { "TravelDomainFreedomRounds", Counted + "travel domain" },
        { "DeathKnellRoundsRemaining", Counted + "flag" }, { "SilenceRoundsRemaining", Counted + "flag" }, { "AlignWeaponRoundsRemaining", Counted + "flag" },
        { "PrayerRoundsRemaining", Counted + "flag" }, { "DeathWardRoundsRemaining", Counted + "flag" }, { "DivinePowerRoundsRemaining", Counted + "flag" },
        { "FreedomOfMovementRoundsRemaining", Counted + "flag" }, { "SpellImmunityRoundsRemaining", Counted + "flag" }, { "RepelVerminRoundsRemaining", Counted + "flag" },
        { "NeutralizePoisonImmunityRoundsRemaining", Counted + "flag" },
        { "FireShieldDurationRounds", Repeats + "Fire Shield" },
        { "SpiritualWeaponRoundsRemaining", Unused + "the number the casting set; the weapon goes with its tracked effect (SPL-043)" },
        { "WondrousHasteRoundsRemaining", Unused + "boots of speed (ITM-019, ITM-021)" },
    };

    private static void TestStatsFields()
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var fields = new HashSet<string>(typeof(CharacterStats).GetFields(all).Where(f => f.Name.EndsWith("Rounds", StringComparison.Ordinal) || f.Name.Contains("RoundsRemaining")).Select(f => f.Name));
        List<string> unsorted = fields.Where(f => !StatsFields.ContainsKey(f)).OrderBy(f => f, StringComparer.Ordinal).ToList();
        Assert(unsorted.Count == 0, "Every field of CharacterStats that holds rounds is sorted", string.Join(", ", unsorted));
        List<string> gone = StatsFields.Keys.Where(f => !fields.Contains(f)).ToList();
        Assert(gone.Count == 0, "And none in the list is gone", string.Join(", ", gone));

        string counters = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Campaign/RoundCounters.cs"));
        List<string> missing = StatsFields.Where(f => f.Value.StartsWith(Counted, StringComparison.Ordinal) && !counters.Contains("stats." + f.Key + " -= n")).Select(f => f.Key).ToList();
        Assert(missing.Count == 0, "RoundCounters takes the rounds off each that is counted", string.Join(", ", missing));
    }
}
}
#endif
