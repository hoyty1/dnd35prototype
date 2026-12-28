#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Tests.Utilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.UI
{
/// <summary>
/// What today's level-up windows make of every class, to the letter (gameplay loop step 3). The ready-made characters of
/// 1st level (ReadyMadeCharacters) go through the real windows (LevelUpUI and the panels of CharacterCreationManager),
/// driven through their buttons by one fixed rule:
/// keep the class (a <see cref="Plan.NewClass"/> is chosen once, at <see cref="Plan.NewClassAt"/>); raise the class's main
/// ability; take the first feat that can be picked and its first weapon, skill or school; fill the skills from the top of
/// the list with "Max"; take the first spells offered (one wizard the last); archery, the first favored enemy and the first domains.
/// For each level the record has four lines: what the summary shows, what the windows offered, what they asked in their
/// order with the answer, and what changed on the character (<see cref="CharacterDump"/>).
/// "offered" has for each list "rows/those that can be picked #checksum", read before the first pick; the checksum covers
/// every row in its order and whether it can be picked, so a feat, skill or spell added to the game moves these lines.
/// THE RECORD IS NO RULING: it holds today's faults too (CHR-007, CHR-012, CHR-216, SPL-039 and others).
/// A step that fixes one changes the lines it names, and no other.
/// When a line differs, the whole record of the run is written to Logs/TestRunner/level-up-golden.txt, and the lists behind
/// the checksums to level-up-offers.txt beside it; both are deleted when a run starts.
/// Average hit points, so there are no dice. Needs Play mode (the scene GameManager builds the characters).
/// </summary>
public static class LevelUpGoldenTests
{
    private const int LastLevel = 8;

    private sealed class Plan
    {
        public string Class;
        /// <summary>The class taken instead when the character reaches this level; kept from then on.</summary>
        public string NewClass;
        public int NewClassAt;
        public int To = LastLevel;
        /// <summary>Levels queued at once, as character creation queues them (GameManager.SetupCreatedCharacters); 1 is a fight's award.</summary>
        public int AtOnce = 1;
        /// <summary>At this level no skill point is spent: all go to the class's pool and come back at its next level (CHR-155).</summary>
        public int SavesPointsAt;
        /// <summary>A new wizard specializes in the first school, without the first ones he may give up, and takes this familiar.</summary>
        public string Familiar;
        /// <summary>Takes the last spells offered instead of the first: those of the highest level.</summary>
        public bool LastSpells;

        public string Title => Class + " 1"
            + (NewClass != null ? $", {NewClass} from {NewClassAt} on" : "")
            + (Familiar != null ? ", a specialist with a familiar" : "")
            + (SavesPointsAt > 0 ? $", the skill points of {SavesPointsAt} saved" : "")
            + (LastSpells ? ", the last spells" : "")
            + (AtOnce > 1 ? $", {AtOnce} levels at once" : "");
    }

    /// <summary>The eleven classes to 8th level; two mixes of the plan; five more for windows and picks no other row has.</summary>
    private static List<Plan> Plans()
    {
        var plans = ReadyMadeCharacters.Classes.Select(c => new Plan { Class = c }).ToList();
        plans.Add(new Plan { Class = "Fighter", NewClass = "Wizard", NewClassAt = 2 });
        plans.Add(new Plan { Class = "Cleric", NewClass = "Wizard", NewClassAt = 3, Familiar = "Toad" });
        plans.Add(new Plan { Class = "Fighter", NewClass = "Cleric", NewClassAt = 2, To = 4 }); // the domain window
        plans.Add(new Plan { Class = "Rogue", NewClass = "Monk", NewClassAt = 2, To = 7 });     // the monk's list for a new monk
        plans.Add(new Plan { Class = "Sorcerer", NewClass = "Bard", NewClassAt = 2, To = 4, SavesPointsAt = 2 }); // two classes with spells known
        plans.Add(new Plan { Class = "Ranger", To = 3, AtOnce = 2 });                           // one run of the windows for two levels
        plans.Add(new Plan { Class = "Wizard", LastSpells = true });                             // spells of 2nd to 4th level in the book
        return plans;
    }

    private static readonly Dictionary<string, string> MainAbility = new Dictionary<string, string>
    {
        ["Fighter"] = "Strength", ["Rogue"] = "Dexterity", ["Cleric"] = "Wisdom", ["Wizard"] = "Intelligence", ["Monk"] = "Wisdom",
        ["Barbarian"] = "Strength", ["Sorcerer"] = "Charisma", ["Ranger"] = "Dexterity", ["Paladin"] = "Charisma", ["Bard"] = "Charisma",
        ["Druid"] = "Wisdom"
    };

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        File.Delete(RecordFile("level-up-golden.txt")); // the files of an earlier run are not this one's
        File.Delete(RecordFile("level-up-offers.txt"));
        Debug.Log("========== LEVEL-UP GOLDEN RECORD (gameplay loop step 3) ==========");

        TestHelpers.EnsureCoreDatabasesInitialized();
        GameManager gm = GameManager.Instance;
        Assert(Application.isPlaying && gm != null && gm.Grid != null, "The scene GameManager is there (Play mode)");
        Assert(Object.FindAnyObjectByType<RangerFeatureSelectionUI>() == null, "No ranger panel is in the scene: the level-up would open that one, not the test's");
        if (_failed == 0)
            RunRecord(gm);

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
    }

    private static void RunRecord(GameManager gm)
    {
        List<Plan> plans = Plans();
        Dictionary<string, List<string>> golden = Parse(Golden);
        AssertEq(string.Join("; ", golden.Keys), string.Join("; ", plans.Select(p => p.Title)), "The stored record has these characters in this order");

        string started = $"# Run of {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC";
        var record = new List<string> { started };
        var offers = new List<string> { started };
        int failedBefore = _failed;
        HPCalculationMode hitPoints = GameSettings.Instance.hpCalculationMode;
        GameSettings.Instance.hpCalculationMode = HPCalculationMode.Average;
        try
        {
            foreach (Plan plan in plans)
            {
                offers.Add("== " + plan.Title);
                List<string> lines = LevelUp(gm, plan, offers).Select(l => l.TrimEnd()).ToList(); // as Parse reads the stored ones
                record.Add("== " + plan.Title);
                record.AddRange(lines);
                Compare(plan.Title, golden.TryGetValue(plan.Title, out List<string> stored) ? stored : new List<string>(), lines);
            }
        }
        finally
        {
            GameSettings.Instance.hpCalculationMode = hitPoints;
        }

        if (_failed == failedBefore && golden.Count == plans.Count)
            return;
        File.WriteAllText(RecordFile("level-up-golden.txt"), string.Join("\n", record) + "\n");
        File.WriteAllText(RecordFile("level-up-offers.txt"), string.Join("\n", offers) + "\n");
        Debug.Log("The record of this run is in Logs/TestRunner/level-up-golden.txt, the lists offered in level-up-offers.txt");
    }

    private static string RecordFile(string name)
        => Path.Combine(Directory.CreateDirectory(Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "TestRunner")).FullName, name);

    // ========== THE STORED RECORD ==========

    private static Dictionary<string, List<string>> Parse(string text)
    {
        var result = new Dictionary<string, List<string>>();
        List<string> current = null;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r', ' ');
            if (line.Length == 0)
                continue;
            if (line.StartsWith("== ", StringComparison.Ordinal))
                result[line.Substring(3)] = current = new List<string>();
            else
                current?.Add(line);
        }
        return result;
    }

    /// <summary>One assertion for each line; a line's key (its text up to the first colon) names it.</summary>
    private static void Compare(string title, List<string> stored, List<string> lines)
    {
        for (int i = 0; i < Mathf.Max(stored.Count, lines.Count); i++)
        {
            string want = i < stored.Count ? stored[i] : "(no line)";
            string got = i < lines.Count ? lines[i] : "(no line)";
            string key = i < lines.Count ? got : want;
            AssertEq(got, want, $"{title}: {key.Substring(0, Mathf.Max(0, key.IndexOf(':')))}");
        }
    }

    private static void AssertEq(string got, string want, string testName) => Assert(got == want, testName, $"\n    got      {got}\n    expected {want}");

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

    // ========== ONE CHARACTER THROUGH THE WINDOWS ==========

    /// <summary>Drops the windows' own log lines (thousands) and counts their errors; warnings and errors go on.</summary>
    private sealed class QuietLog : ILogHandler
    {
        public readonly ILogHandler Inner = Debug.unityLogger.logHandler;
        public int Errors;

        public void LogFormat(LogType logType, Object context, string format, params object[] args)
        {
            if (logType == LogType.Log)
                return;
            if (logType != LogType.Warning)
                Errors++;
            Inner.LogFormat(logType, context, format, args);
        }

        public void LogException(Exception exception, Object context)
        {
            Errors++;
            Inner.LogException(exception, context);
        }
    }

    private static List<string> LevelUp(GameManager gm, Plan plan, List<string> offers)
    {
        var canvasObject = new GameObject("LevelUpGolden_Canvas", typeof(RectTransform));
        // Switched off as a whole, and "open" is read below it: each button that closes or opens starts a color fade, the
        // fades wait for the frame's end, and the whole record runs in one frame (seven minutes with them).
        canvasObject.SetActive(false);
        var characterObject = new GameObject("LevelUpGolden_" + plan.Class);
        var rangerObject = new GameObject("LevelUpGolden_Ranger");
        var log = new QuietLog();
        Debug.unityLogger.logHandler = log;
        Windows windows = null;
        string problem;
        try
        {
            CharacterController character = characterObject.AddComponent<CharacterController>();
            gm.Harness_BuildCreatedCharacter(character, ReadyMadeCharacters.Get(plan.Class, 1));
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            // The flow has no place for the ranger's panel: it takes the active one it finds, so this one is on an object of its own.
            rangerObject.AddComponent<RangerFeatureSelectionUI>().BuildUI(canvas);
            windows = new Windows(canvas, character, plan, offers);
            problem = windows.Run();
        }
        catch (Exception ex) // the other characters still run, and the record is written
        {
            problem = $"{windows?.Place ?? "before the first window"}: {ex}";
        }
        finally
        {
            Debug.unityLogger.logHandler = log.Inner;
            TestHelpers.Cleanup(characterObject, rangerObject, canvasObject);
        }
        Assert(problem == null, plan.Title + ": the windows go on to the end", problem);
        Assert(log.Errors == 0, plan.Title + ": the windows log no error", $"{log.Errors} errors");
        return windows?.Lines ?? new List<string>();
    }

    /// <summary>The level-up windows of one character on a canvas of the test's own, and the rule that answers them.</summary>
    private sealed class Windows
    {
        private readonly CharacterController _character;
        private readonly Plan _plan;
        private readonly LevelUpUI _levelUp;
        private readonly Transform _feats, _weapons, _skills, _spells, _school, _familiar, _domains, _ranger;
        private readonly List<string> _answers = new List<string>();
        private readonly List<string> _offered = new List<string>();
        private readonly List<string> _lists;
        private CharacterDump _before;
        private string _shown;
        private int _reached;
        private bool _done;

        private CharacterStats Stats => _character.Stats;

        /// <summary>The record's lines so far.</summary>
        public List<string> Lines { get; } = new List<string>();

        /// <summary>Where the level-up stands, for a report of what went wrong.</summary>
        public string Place => $"level {Stats.Level} with {Stats.PendingLevelUps} pending [{string.Join("; ", _answers)}]";

        /// <param name="lists">Gets the names behind each checksum of the "offered" lines.</param>
        public Windows(Canvas canvas, CharacterController character, Plan plan, List<string> lists)
        {
            _lists = lists;
            _character = character;
            _plan = plan;
            CharacterCreationManager manager = canvas.gameObject.AddComponent<CharacterCreationManager>();
            manager.Harness_BuildPanels(canvas);
            Transform[] all = canvas.GetComponentsInChildren<Transform>(true);
            _feats = all.First(t => t.name == "FeatPanel");
            _weapons = all.First(t => t.name == "WeaponPickerPanel");
            _skills = all.First(t => t.name == "SkillsPanel");
            _spells = all.First(t => t.name == "SpellSelPanel");
            _school = all.First(t => t.name == "WizardSpecPanel");
            _familiar = all.First(t => t.name == "FamiliarPanel");
            _domains = all.First(t => t.name == "DomainPanel");
            _ranger = all.First(t => t.name == "RangerFeaturePanel");
            var levelUpObject = new GameObject("LevelUpUI", typeof(RectTransform));
            levelUpObject.transform.SetParent(canvas.transform, false);
            _levelUp = levelUpObject.AddComponent<LevelUpUI>();
            _levelUp.Harness_UseManager(manager);
        }

        /// <summary>Writes the record's lines up to the plan's last level; null, or what held the level-up up.</summary>
        public string Run()
        {
            _before = CharacterDump.Of(_character);
            Lines.Add("start: " + _before.Line());
            while (Stats.Level < _plan.To)
            {
                int level = Stats.Level;
                // What a fight's award (CharacterStats.AddExperience) and character creation do; the total follows by itself.
                Stats.PendingLevelUps += _plan.AtOnce;
                Stats.EnsureMulticlassDataInitialized();
                _done = false;
                LevelUpFlow.Run(_character, new UiLevelUpDecider(_levelUp), () => _done = true);
                for (int window = 0; !_done; window++)
                {
                    string stuck = window < 20 * _plan.AtOnce ? AnswerOpenWindow() : "no end";
                    if (stuck != null)
                        return $"{Place}: {stuck}";
                }
                CloseLevel();
                if (Stats.PendingLevelUps != 0 || Stats.Level != level + _plan.AtOnce)
                    return $"{Place} after level {level}";
            }
            return null;
        }

        /// <summary>Writes the four lines of the level whose windows were answered last.</summary>
        private void CloseLevel()
        {
            if (_shown == null)
                return;
            CharacterDump after = CharacterDump.Of(_character);
            string to = "to " + (Stats.Level - Stats.PendingLevelUps);
            Lines.Add($"{to} shown: {_shown}");
            Lines.Add($"{to} offered: {string.Join("; ", _offered)}");
            Lines.Add($"{to} asked: {string.Join("; ", _answers)}");
            Lines.Add($"{to} changed: {CharacterDump.Changes(_before, after)}");
            _before = after;
            _shown = null;
            _offered.Clear();
            _answers.Clear();
        }

        /// <summary>Notes a list as the window shows it before a pick: its rows, those that can be picked, a checksum of both.</summary>
        private void Offer(string what, IEnumerable<(string name, bool open)> rows)
        {
            List<string> list = rows.Select(r => (r.open ? "+" : "-") + r.name).ToList();
            uint sum = 2166136261; // FNV-1a: string.GetHashCode is not promised to stay the same
            foreach (char c in string.Join("\n", list))
                sum = unchecked((sum ^ c) * 16777619);
            string entry = $"{what} {list.Count}/{list.Count(x => x[0] == '+')} #{sum:x8}";
            _offered.Add(entry);
            _lists.Add($"to {_reached} {entry}: {string.Join(", ", list)}");
        }

        private void Offer(string what, IEnumerable<Button> buttons) => Offer(what, buttons.Select(b => (b.name, b.gameObject.activeSelf && b.interactable)));

        /// <summary>Answers the window that is open; null when it could, else what is wrong.</summary>
        private string AnswerOpenWindow()
        {
            Transform panel = _levelUp.transform.Find("LevelUpPanel");
            if (IsOpen(_weapons)) return "the weapon list is open by itself";
            if (panel != null && IsOpen(panel))
                return new[] { _feats, _skills, _spells, _school, _familiar, _domains, _ranger }.Any(IsOpen)
                    ? "the level-up window is open behind another one" : AnswerLevelUp(panel.Find("Viewport/Content"));
            if (IsOpen(_feats)) return AnswerFeats();
            if (IsOpen(_skills)) return AnswerSkills();
            if (IsOpen(_spells)) return AnswerSpells();
            if (IsOpen(_school)) return AnswerSchool();
            if (IsOpen(_familiar)) return AnswerFamiliar();
            if (IsOpen(_domains)) return AnswerDomains();
            if (IsOpen(_ranger)) return AnswerRanger();
            return "no window is open";
        }

        // ---------- the level-up window itself: summary with the class, ability score ----------

        private string AnswerLevelUp(Transform content)
        {
            List<Transform> rows = NewestLevelUpRows(content);
            List<Button> buttons = rows.Where(r => r.name == "Button").Select(r => r.GetComponent<Button>()).ToList();
            if (buttons.Count == 1)
                return AnswerSummary(rows, buttons[0]);

            Offer("abilities", buttons.Select(b => (Label(b), b.interactable)));
            Button ability = buttons.FirstOrDefault(b => Label(b).StartsWith(MainAbility[Stats.CharacterClass] + ":", StringComparison.Ordinal));
            if (ability == null)
                return "the ability window does not offer the main ability";
            _answers.Add("ability " + Plain(Label(ability)));
            return Click(ability) ? null : "the ability window does not take the main ability";
        }

        private string AnswerSummary(List<Transform> rows, Button goOn)
        {
            CloseLevel(); // the next level of a queue: the one before is finished
            _reached = Stats.Level - Stats.PendingLevelUps + 1;
            TMP_Dropdown classes = rows.First(r => r.name == "ClassDropdownRow").GetComponentInChildren<TMP_Dropdown>(true);
            string chosen = classes.options[classes.value].text;
            if (_plan.NewClass != null && _reached == _plan.NewClassAt && chosen != _plan.NewClass)
            {
                classes.value = classes.options.FindIndex(o => o.text == _plan.NewClass); // shows the summary again for that class
                return null;
            }
            _shown = string.Join("; ", rows.Select(r => r.GetComponent<TMP_Text>()).Where(t => t != null && t.text.StartsWith("•", StringComparison.Ordinal))
                .Select(t => Plain(t.text.Substring(1).Trim())));
            Offer("classes", classes.options.Select(o => (o.text, true)));
            _answers.Add("class " + chosen);
            return Click(goOn) ? null : "the summary does not go on";
        }

        // ---------- feats ----------

        private string AnswerFeats()
        {
            string title = _feats.Find("Title") != null ? _feats.Find("Title").GetComponent<Text>().text : "Feats";
            var picked = new List<string>();
            Button confirm = Named(_feats, "ConfirmBtn");
            Offer(title, NewestRows(ContentOf(_feats, "Content")).Select(r => (r.name.Substring("FeatRow_".Length), CanSelect(r))));
            while (!confirm.interactable)
            {
                Transform row = NewestRows(ContentOf(_feats, "Content"))
                    .FirstOrDefault(CanSelect);
                if (row == null || picked.Count > 5)
                    return title + ": no feat can be picked";
                string feat = row.name.Substring("FeatRow_".Length);
                Click(Named(row, "SelectBtn"));
                if (IsOpen(_weapons))
                {
                    List<Transform> weapons = NewestRows(ContentOf(_weapons, "WPContent"));
                    Offer("for " + feat, weapons.Select(w => (w.name.Substring("WPRow_".Length), Named(w, "WPBtn").interactable)));
                    Transform weapon = weapons.FirstOrDefault();
                    if (weapon == null)
                        return title + ": no weapon, skill or school for " + feat;
                    Click(Named(weapon, "WPBtn"));
                    feat += $" ({weapon.name.Substring("WPRow_".Length)})";
                }
                picked.Add(feat);
            }
            _answers.Add($"{title}: {string.Join(", ", picked)}");
            return Click(confirm) ? null : title + ": Confirm does nothing";
        }

        private static bool CanSelect(Transform feat) => Named(feat, "SelectBtn").interactable && Label(Named(feat, "SelectBtn")) == "Select";

        // ---------- skills ----------

        private string AnswerSkills()
        {
            int points = Stats.AvailableSkillPoints; // the window's own count while it is open: new points and the class's pool
            var raised = new List<string>();
            List<Transform> rows = NewestRows(ContentOf(_skills, "ScrollContent"));
            Offer("skills with their cost", rows.Select(r => ($"{r.name.Substring("SkillRow_".Length)} {r.Find("Cost").GetComponent<Text>().text}", Named(r, "MaxRank").interactable)));
            foreach (Transform row in rows)
            {
                string skill = row.name.Substring("SkillRow_".Length);
                int ranks = Stats.Skills[skill].Ranks;
                if (Stats.Level != _plan.SavesPointsAt && Click(Named(row, "MaxRank")))
                    raised.Add($"{skill} +{Stats.Skills[skill].Ranks - ranks}");
            }
            _answers.Add($"skills, {points} points: {string.Join(", ", raised)}" + (Stats.AvailableSkillPoints > 0 ? $", {Stats.AvailableSkillPoints} left" : ""));
            return Click(Named(_skills, "ConfirmBtn")) ? null : "the skills do not go on";
        }

        // ---------- spells ----------

        private string AnswerSpells()
        {
            var learned = new List<string>();
            Button confirm = Named(_spells, "ConfirmBtn");
            List<Transform> list = NewestRows(ContentOf(_spells, "Content"));
            List<Transform> rows = list.Where(IsSpell).ToList();
            for (int i = 0; i < list.Count; i++)
            {
                if (!IsSpell(list[i])) // the header of a spell level: its rows follow
                    Offer("spells " + list[i].name.Substring("Header".Length), list.Skip(i + 1).TakeWhile(IsSpell).Select(r => (r.name.Substring("Row_".Length), Named(r, "SelBtn").interactable)));
            }
            if (_plan.LastSpells)
                rows.Reverse();
            foreach (Transform row in rows)
            {
                if (confirm.interactable)
                    break;
                if (Click(Named(row, "SelBtn")))
                    learned.Add(row.name.Substring("Row_".Length));
            }
            _answers.Add("spells: " + string.Join(", ", learned));
            return Click(confirm) ? null : "the spells cannot be confirmed";
        }

        private static bool IsSpell(Transform row) => row.name.StartsWith("Row_", StringComparison.Ordinal);

        // ---------- the classes' own choices ----------

        private string AnswerRanger()
        {
            var choices = new List<string>();
            foreach (string kind in new[] { "Style_", "Favored_", "Increase_" })
            {
                List<Button> buttons = Children(_ranger, kind).Select(t => t.GetComponent<Button>()).ToList();
                Button first = buttons.FirstOrDefault(b => b.gameObject.activeSelf && b.interactable);
                if (first == null)
                    continue;
                Offer(kind.TrimEnd('_').ToLowerInvariant(), buttons);
                choices.Add(kind == "Increase_" ? "increase " + first.GetComponentInChildren<Text>().text.Replace("\n", " ") : first.name.Replace("_", " ").ToLowerInvariant());
                Click(first);
            }
            _answers.Add("ranger: " + string.Join(", ", choices));
            return Click(Named(_ranger, "Confirm")) ? null : "the ranger's choices cannot be confirmed";
        }

        private string AnswerSchool()
        {
            Button confirm = Named(_school, "Confirm");
            var choices = new List<string> { "Generalist" };
            if (_plan.Familiar != null)
            {
                Transform first = Children(_school, "School_").First();
                Click(Named(_school, "Specialist"));
                Click(first.GetComponent<Button>());
                choices[0] = first.name.Replace("_", " ");
                Offer("schools", Children(_school, "School_").Select(t => t.GetComponent<Button>()));
                Offer("prohibited", Children(_school, "Prohibited_").Select(t => t.GetComponent<Button>()));
                foreach (Transform given in Children(_school, "Prohibited_"))
                {
                    if (!confirm.interactable && Click(given.GetComponent<Button>()))
                        choices.Add(given.name.Replace("_", " "));
                }
            }
            _answers.Add("wizard: " + string.Join(", ", choices));
            return Click(confirm) ? null : "the wizard's school cannot be confirmed";
        }

        private string AnswerFamiliar()
        {
            string familiar = _plan.Familiar ?? "None";
            Offer("familiars", Children(_familiar, "Familiar_").Select(t => t.GetComponent<Button>()));
            _answers.Add("familiar: " + familiar);
            return Click(Named(_familiar, "Familiar_" + familiar)) && Click(Named(_familiar, "Confirm")) ? null : "the familiar cannot be confirmed";
        }

        private string AnswerDomains()
        {
            var picked = new List<string>();
            Button confirm = Named(_domains, "Confirm");
            List<Transform> domains = NewestRows(Children(_domains, "Domain_"));
            Offer("domains", domains.Select(t => t.GetComponent<Button>()));
            foreach (Transform domain in domains)
            {
                if (!confirm.interactable && Click(domain.GetComponent<Button>()))
                    picked.Add(domain.name.Substring("Domain_".Length));
            }
            _answers.Add("domains: " + string.Join(", ", picked));
            return Click(confirm) ? null : "the domains cannot be confirmed";
        }

        // ---------- helpers ----------

        private static Transform ContentOf(Transform panel, string name) => panel.GetComponentInChildren<ScrollRect>(true).GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        private static List<Transform> Children(Transform parent, string prefix)
            => Enumerable.Range(0, parent.childCount).Select(parent.GetChild).Where(t => t.name.StartsWith(prefix, StringComparison.Ordinal)).ToList();

        private static List<Transform> NewestRows(Transform content) => NewestRows(Enumerable.Range(0, content.childCount).Select(content.GetChild).ToList());

        /// <summary>
        /// The rows of the list's last build, top first. A rebuild leaves the old rows in place to the frame's end and adds
        /// its own after them; each build goes down the list, so the last one begins where the way back stops rising.
        /// </summary>
        private static List<Transform> NewestRows(List<Transform> rows)
        {
            int first = rows.Count - 1;
            while (first > 0 && Y(rows[first - 1]) > Y(rows[first]))
                first--;
            return rows.Skip(Mathf.Max(0, first)).ToList();
        }

        /// <summary>The level-up window's rows: those from the last title on.</summary>
        private static List<Transform> NewestLevelUpRows(Transform content)
        {
            List<Transform> rows = Enumerable.Range(0, content.childCount).Select(content.GetChild).ToList();
            return rows.Skip(rows.FindLastIndex(r => r.name == "Title")).ToList();
        }

        private static float Y(Transform row) => ((RectTransform)row).anchoredPosition.y;

        private static Button Named(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            return child != null ? child.GetComponent<Button>() : null;
        }

        /// <summary>Whether the object is shown, the canvas itself left out.</summary>
        private static bool IsOpen(Transform shown)
        {
            for (Transform t = shown; t != null && t.GetComponent<Canvas>() == null; t = t.parent)
            {
                if (!t.gameObject.activeSelf)
                    return false;
            }
            return true;
        }

        /// <summary>A mouse click: only a shown, interactable button reacts.</summary>
        private static bool Click(Button button)
        {
            if (button == null || !IsOpen(button.transform) || !button.interactable)
                return false;
            button.onClick.Invoke();
            return true;
        }

        private static string Label(Button button)
        {
            TMP_Text modern = button.GetComponentInChildren<TMP_Text>(true);
            return modern != null ? modern.text : button.GetComponentInChildren<Text>(true).text;
        }

        private static string Plain(string text) => text.Replace("→", "->");
    }

    /// <summary>The stored record; see the class summary for its lines. To renew named lines, copy them from Logs/TestRunner/level-up-golden.txt of that very run.</summary>
    private const string Golden = @"
== Fighter 1
start: classes: Fighter 1 | advancing: Fighter | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 13/13 | scores: Str 16, Dex 12, Con 16 (base 14), Int 10, Wis 10, Cha 11 (base 13) | feats: Power Attack, Weapon Focus (Longsword) | skills: Climb 4, Jump 4 | points: 8 granted, 0 open, Fighter pool 0
to 2 shown: Hit Points: +8; Base Attack Bonus: 1 -> 2; Fortitude Save: 5 -> 6; Feat: Choose 1 new feat; Skill Points: 2 available
to 2 offered: classes 11/11 #84e3abe1; Select Fighter Bonus Feat 47/14 #c4212a46; skills with their cost 42/42 #d01c867e
to 2 asked: class Fighter; Select Fighter Bonus Feat: Blind-Fight; skills, 2 points: Climb +1, Handle Animal +1
to 2 changed: classes: -Fighter 1, +Fighter 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -13/13, +21/21 | feats: +Blind-Fight | skills: -Climb 4, +Climb 5, +Handle Animal 1 | points: -8 granted, +10 granted
to 3 shown: Hit Points: +9; Base Attack Bonus: 2 -> 3; Reflex Save: 1 -> 2; Will Save: 0 -> 1; Feat: Choose 1 new feat; Skill Points: 2 available
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/53 #7cd6052a; skills with their cost 42/42 #d01c867e
to 3 asked: class Fighter; Select Level-Up Feat: Combat Casting; skills, 2 points: Climb +1, Handle Animal +1
to 3 changed: classes: -Fighter 2, +Fighter 3 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -21/21, +30/30 | feats: +Combat Casting | skills: -Climb 5, -Handle Animal 1, +Climb 6, +Handle Animal 2 | points: -10 granted, +12 granted
to 4 shown: Hit Points: +8; Base Attack Bonus: 3 -> 4; Fortitude Save: 6 -> 7; Ability Score: +1 to one ability; Feat: Choose 1 new feat; Skill Points: 2 available
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #7bf0771e; Select Fighter Bonus Feat 47/14 #e6c189a6; for Exotic Weapon Proficiency 2/2 #1dff3748; skills with their cost 42/42 #d01c867e
to 4 asked: class Fighter; ability Strength: 16 (+3) -> 17 (+3); Select Fighter Bonus Feat: Exotic Weapon Proficiency (Spiked Chain); skills, 2 points: Climb +1, Handle Animal +1
to 4 changed: classes: -Fighter 3, +Fighter 4 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -30/30, +38/38 | scores: -Str 16, +Str 17 | feats: +Exotic Weapon Proficiency (Spiked Chain) | skills: -Climb 6, -Handle Animal 2, +Climb 7, +Handle Animal 3 | points: -12 granted, +14 granted
to 5 shown: Hit Points: +9; Base Attack Bonus: 4 -> 5; Skill Points: 2 available
to 5 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #d01c867e
to 5 asked: class Fighter; skills, 2 points: Climb +1, Handle Animal +1
to 5 changed: classes: -Fighter 4, +Fighter 5 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -38/38, +47/47 | skills: -Climb 7, -Handle Animal 3, +Climb 8, +Handle Animal 4 | points: -14 granted, +16 granted
to 6 shown: Hit Points: +8; Base Attack Bonus: 5 -> 6; Fortitude Save: 7 -> 8; Reflex Save: 2 -> 3; Will Save: 1 -> 2; Feats: Choose 2 new feats; Skill Points: 2 available
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/53 #f0aac2a2; Select Fighter Bonus Feat 47/14 #e6c189a6; for Exotic Weapon Proficiency 1/1 #748e0c64; skills with their cost 42/42 #d01c867e
to 6 asked: class Fighter; Select Level-Up Feat: Endurance; Select Fighter Bonus Feat: Exotic Weapon Proficiency (Whip); skills, 2 points: Climb +1, Handle Animal +1
to 6 changed: classes: -Fighter 5, +Fighter 6 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -47/47, +55/55 | feats: +Endurance, +Exotic Weapon Proficiency (Whip) | skills: -Climb 8, -Handle Animal 4, +Climb 9, +Handle Animal 5 | points: -16 granted, +18 granted
to 7 shown: Hit Points: +9; Base Attack Bonus: 6 -> 7; Skill Points: 2 available
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #d01c867e
to 7 asked: class Fighter; skills, 2 points: Climb +1, Handle Animal +1
to 7 changed: classes: -Fighter 6, +Fighter 7 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -55/55, +64/64 | skills: -Climb 9, -Handle Animal 5, +Climb 10, +Handle Animal 6 | points: -18 granted, +20 granted
to 8 shown: Hit Points: +8; Base Attack Bonus: 7 -> 8; Fortitude Save: 8 -> 9; Ability Score: +1 to one ability; Feat: Choose 1 new feat; Skill Points: 2 available
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #93cd8c0b; Select Fighter Bonus Feat 47/15 #5af46f74; skills with their cost 42/42 #d01c867e
to 8 asked: class Fighter; ability Strength: 17 (+3) -> 18 (+4); Select Fighter Bonus Feat: Quick Draw; skills, 2 points: Climb +1, Handle Animal +1
to 8 changed: classes: -Fighter 7, +Fighter 8 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -64/64, +72/72 | scores: -Str 17, +Str 18 | feats: +Quick Draw | skills: -Climb 10, -Handle Animal 6, +Climb 11, +Handle Animal 7 | points: -20 granted, +22 granted
== Rogue 1
start: classes: Rogue 1 | advancing: Rogue | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 6/6 | scores: Str 12, Dex 19 (base 17), Con 10 (base 12), Int 14, Wis 13, Cha 10 | feats: Improved Initiative | skills: Climb 4, Disable Device 4, Hide 4, Listen 4, Move Silently 4, Open Lock 4, Search 4, Sleight of Hand 4, Spot 4, Use Magic Device 4 | points: 40 granted, 0 open, Rogue pool 0
to 2 shown: Hit Points: +3; Base Attack Bonus: 0 -> 1; Reflex Save: 6 -> 7; Skill Points: 10 available
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #0822723e
to 2 asked: class Rogue; skills, 10 points: Appraise +5, Balance +5
to 2 changed: classes: -Rogue 1, +Rogue 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -6/6, +9/9 | skills: +Appraise 5, +Balance 5 | points: -40 granted, +50 granted
to 3 shown: Hit Points: +4; Base Attack Bonus: 1 -> 2; Fortitude Save: 0 -> 1; Will Save: 1 -> 2; Feat: Choose 1 new feat; Skill Points: 10 available
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/56 #1d8c9110; skills with their cost 42/42 #0822723e
to 3 asked: class Rogue; Select Level-Up Feat: Armor Proficiency (medium); skills, 10 points: Appraise +1, Balance +1, Bluff +6, Climb +2
to 3 changed: classes: -Rogue 2, +Rogue 3 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -9/9, +13/13 | feats: +Armor Proficiency (medium) | skills: -Appraise 5, -Balance 5, -Climb 4, +Appraise 6, +Balance 6, +Bluff 6, +Climb 6 | points: -50 granted, +60 granted
to 4 shown: Hit Points: +3; Base Attack Bonus: 2 -> 3; Reflex Save: 7 -> 8; Ability Score: +1 to one ability; Skill Points: 10 available
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #a748e906; skills with their cost 42/42 #0822723e
to 4 asked: class Rogue; ability Dexterity: 19 (+4) -> 20 (+5); skills, 10 points: Appraise +1, Balance +1, Bluff +1, Climb +1, Decipher Script +6
to 4 changed: classes: -Rogue 3, +Rogue 4 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -13/13, +16/16 | scores: -Dex 19 (base 17), +Dex 20 (base 18) | skills: -Appraise 6, -Balance 6, -Bluff 6, -Climb 6, +Appraise 7, +Balance 7, +Bluff 7, +Climb 7, +Decipher Script 6 | points: -60 granted, +70 granted
to 5 shown: Hit Points: +4; Skill Points: 10 available
to 5 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #0822723e
to 5 asked: class Rogue; skills, 10 points: Appraise +1, Balance +1, Bluff +1, Climb +1, Decipher Script +2, Diplomacy +4
to 5 changed: classes: -Rogue 4, +Rogue 5 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -16/16, +20/20 | skills: -Appraise 7, -Balance 7, -Bluff 7, -Climb 7, -Decipher Script 6, +Appraise 8, +Balance 8, +Bluff 8, +Climb 8, +Decipher Script 8, +Diplomacy 4 | points: -70 granted, +80 granted
to 6 shown: Hit Points: +3; Base Attack Bonus: 3 -> 4; Fortitude Save: 1 -> 2; Reflex Save: 9 -> 10; Will Save: 2 -> 3; Feat: Choose 1 new feat; Skill Points: 10 available
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/56 #9ad1a988; skills with their cost 42/42 #0822723e
to 6 asked: class Rogue; Select Level-Up Feat: Armor Proficiency (heavy); skills, 10 points: Appraise +1, Balance +1, Bluff +1, Climb +1, Decipher Script +1, Diplomacy +5
to 6 changed: classes: -Rogue 5, +Rogue 6 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -20/20, +23/23 | feats: +Armor Proficiency (heavy) | skills: -Appraise 8, -Balance 8, -Bluff 8, -Climb 8, -Decipher Script 8, -Diplomacy 4, +Appraise 9, +Balance 9, +Bluff 9, +Climb 9, +Decipher Script 9, +Diplomacy 9 | points: -80 granted, +90 granted
to 7 shown: Hit Points: +4; Base Attack Bonus: 4 -> 5; Skill Points: 10 available
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #0822723e
to 7 asked: class Rogue; skills, 10 points: Appraise +1, Balance +1, Bluff +1, Climb +1, Decipher Script +1, Diplomacy +1, Disable Device +4
to 7 changed: classes: -Rogue 6, +Rogue 7 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -23/23, +27/27 | skills: -Appraise 9, -Balance 9, -Bluff 9, -Climb 9, -Decipher Script 9, -Diplomacy 9, -Disable Device 4, +Appraise 10, +Balance 10, +Bluff 10, +Climb 10, +Decipher Script 10, +Diplomacy 10, +Disable Device 8 | points: -90 granted, +100 granted
to 8 shown: Hit Points: +3; Base Attack Bonus: 5 -> 6; Reflex Save: 10 -> 11; Ability Score: +1 to one ability; Skill Points: 10 available
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #8b0f83b6; skills with their cost 42/42 #0822723e
to 8 asked: class Rogue; ability Dexterity: 20 (+5) -> 21 (+5); skills, 10 points: Appraise +1, Balance +1, Bluff +1, Climb +1, Decipher Script +1, Diplomacy +1, Disable Device +3, Disguise +1
to 8 changed: classes: -Rogue 7, +Rogue 8 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -27/27, +30/30 | scores: -Dex 20 (base 18), +Dex 21 (base 19) | skills: -Appraise 10, -Balance 10, -Bluff 10, -Climb 10, -Decipher Script 10, -Diplomacy 10, -Disable Device 8, +Appraise 11, +Balance 11, +Bluff 11, +Climb 11, +Decipher Script 11, +Diplomacy 11, +Disable Device 11, +Disguise 1 | points: -100 granted, +110 granted
== Cleric 1
start: classes: Cleric 1 | advancing: Cleric | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 10/10 | scores: Str 14, Dex 10, Con 14, Int 10, Wis 16, Cha 12 | feats: Alertness, Scribe Scroll | skills: Concentration 4, Heal 4, Spellcraft 4 | points: 12 granted, 0 open, Cleric pool 0 | choices: domain Healing, domain Good, converts to Cure | known: Cleric 0: the whole list, Cleric 1: the whole list | slots: Cleric 0: cure_minor_wounds, Cleric 0: guidance, Cleric 0: light, Cleric 1: bless, Cleric 1: shield_of_faith, Cleric 1 domain: cure_light_wounds
to 2 shown: Hit Points: +6; Base Attack Bonus: 0 -> 1; Fortitude Save: 4 -> 5; Will Save: 5 -> 6; Skill Points: 3 available; Spells: Access higher-level divine spells
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #e615e6a9
to 2 asked: class Cleric; skills, 3 points: Concentration +1, Diplomacy +2
to 2 changed: classes: -Cleric 1, +Cleric 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -10/10, +16/16 | skills: -Concentration 4, +Concentration 5, +Diplomacy 2 | points: -12 granted, +15 granted | slots: +Cleric 0: open, +Cleric 1: open
to 3 shown: Hit Points: +7; Base Attack Bonus: 1 -> 2; Reflex Save: 0 -> 1; Feat: Choose 1 new feat; Skill Points: 3 available; Spells: Access higher-level divine spells
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/55 #544d3762; skills with their cost 42/42 #e615e6a9
to 3 asked: class Cleric; Select Level-Up Feat: Blind-Fight; skills, 3 points: Concentration +1, Diplomacy +2
to 3 changed: classes: -Cleric 2, +Cleric 3 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -16/16, +23/23 | feats: +Blind-Fight | skills: -Concentration 5, -Diplomacy 2, +Concentration 6, +Diplomacy 4 | points: -15 granted, +18 granted | known: +Cleric 2: the whole list | slots: +Cleric 2: open x2, +Cleric 2 domain: open
to 4 shown: Hit Points: +6; Base Attack Bonus: 2 -> 3; Fortitude Save: 5 -> 6; Will Save: 6 -> 7; Ability Score: +1 to one ability; Skill Points: 3 available; Spells: Access higher-level divine spells
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #96f795d1; skills with their cost 42/42 #e615e6a9
to 4 asked: class Cleric; ability Wisdom: 16 (+3) -> 17 (+3); skills, 3 points: Concentration +1, Diplomacy +2
to 4 changed: classes: -Cleric 3, +Cleric 4 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -23/23, +29/29 | scores: -Wis 16, +Wis 17 | skills: -Concentration 6, -Diplomacy 4, +Concentration 7, +Diplomacy 6 | points: -18 granted, +21 granted | slots: +Cleric 0: open, +Cleric 1: open, +Cleric 2: open
to 5 shown: Hit Points: +7; Skill Points: 3 available; Spells: Access higher-level divine spells
to 5 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #e615e6a9
to 5 asked: class Cleric; skills, 3 points: Concentration +1, Diplomacy +2
to 5 changed: classes: -Cleric 4, +Cleric 5 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -29/29, +36/36 | skills: -Concentration 7, -Diplomacy 6, +Concentration 8, +Diplomacy 8 | points: -21 granted, +24 granted | known: +Cleric 3: the whole list | slots: +Cleric 3: open x2, +Cleric 3 domain: open
to 6 shown: Hit Points: +6; Base Attack Bonus: 3 -> 4; Fortitude Save: 6 -> 7; Reflex Save: 1 -> 2; Will Save: 7 -> 8; Feat: Choose 1 new feat; Skill Points: 3 available; Spells: Access higher-level divine spells
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/56 #99092924; skills with their cost 42/42 #e615e6a9
to 6 asked: class Cleric; Select Level-Up Feat: Combat Casting; skills, 3 points: Concentration +1, Diplomacy +1, Heal +1
to 6 changed: classes: -Cleric 5, +Cleric 6 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -36/36, +42/42 | feats: +Combat Casting | skills: -Concentration 8, -Diplomacy 8, -Heal 4, +Concentration 9, +Diplomacy 9, +Heal 5 | points: -24 granted, +27 granted | slots: +Cleric 2: open, +Cleric 3: open
to 7 shown: Hit Points: +7; Base Attack Bonus: 4 -> 5; Skill Points: 3 available; Spells: Access higher-level divine spells
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #e615e6a9
to 7 asked: class Cleric; skills, 3 points: Concentration +1, Diplomacy +1, Heal +1
to 7 changed: classes: -Cleric 6, +Cleric 7 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -42/42, +49/49 | skills: -Concentration 9, -Diplomacy 9, -Heal 5, +Concentration 10, +Diplomacy 10, +Heal 6 | points: -27 granted, +30 granted | known: +Cleric 4: the whole list | slots: +Cleric 0: open, +Cleric 1: open, +Cleric 4: open, +Cleric 4 domain: open
to 8 shown: Hit Points: +6; Base Attack Bonus: 5 -> 6; Fortitude Save: 7 -> 8; Will Save: 8 -> 9; Ability Score: +1 to one ability; Skill Points: 3 available; Spells: Access higher-level divine spells
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #3391446e; skills with their cost 42/42 #e615e6a9
to 8 asked: class Cleric; ability Wisdom: 17 (+3) -> 18 (+4); skills, 3 points: Concentration +1, Diplomacy +1, Heal +1
to 8 changed: classes: -Cleric 7, +Cleric 8 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -49/49, +55/55 | scores: -Wis 17, +Wis 18 | skills: -Concentration 10, -Diplomacy 10, -Heal 6, +Concentration 11, +Diplomacy 11, +Heal 7 | points: -30 granted, +33 granted | slots: +Cleric 3: open, +Cleric 4: open x2
== Wizard 1
start: classes: Wizard 1 | advancing: Wizard | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 7/7 | scores: Str 8, Dex 16 (base 14), Con 10 (base 12), Int 17, Wis 13, Cha 10 | feats: Scribe Scroll, Toughness | skills: Concentration 4, Decipher Script 4, Knowledge (Arcana) 4, Knowledge (Dungeoneering) 4, Spellcraft 4 | points: 20 granted, 0 open, Wizard pool 0 | known: Wizard 0: the whole list, Wizard 1: cause_fear, Wizard 1: charm_person, Wizard 1: color_spray, Wizard 1: magic_missile, Wizard 1: sleep, Wizard 1: summon_monster_1 | slots: Wizard 0: daze, Wizard 0: ray_of_frost, Wizard 0: acid_splash, Wizard 1: sleep, Wizard 1: color_spray
to 2 shown: Hit Points: +2; Base Attack Bonus: 0 -> 1; Will Save: 3 -> 4; Skill Points: 5 available; Spells: Learn wizard spell(s)
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/36 #12f6a8a2
to 2 asked: class Wizard; skills, 5 points: Appraise +5; spells: alarm, animate_rope
to 2 changed: classes: -Wizard 1, +Wizard 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -7/7, +9/9 | skills: +Appraise 5 | points: -20 granted, +25 granted | known: +Wizard 1: alarm, +Wizard 1: animate_rope | slots: +Wizard 0: open, +Wizard 1: alarm
to 3 shown: Hit Points: +3; Fortitude Save: 0 -> 1; Reflex Save: 3 -> 4; Feat: Choose 1 new feat; Skill Points: 5 available; Spells: Learn wizard spell(s)
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/60 #97466570; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/34 #dabd108e; spells 2 51/51 #a19c035d
to 3 asked: class Wizard; Select Level-Up Feat: Armor Proficiency (light); skills, 5 points: Appraise +1, Concentration +2, Decipher Script +2; spells: burning_hands, chill_touch
to 3 changed: classes: -Wizard 2, +Wizard 3 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -9/9, +12/12 | feats: +Armor Proficiency (light) | skills: -Appraise 5, -Concentration 4, -Decipher Script 4, +Appraise 6, +Concentration 6, +Decipher Script 6 | points: -25 granted, +30 granted | known: +Wizard 1: burning_hands, +Wizard 1: chill_touch | slots: +Wizard 2: open x2
to 4 shown: Hit Points: +2; Base Attack Bonus: 1 -> 2; Will Save: 4 -> 5; Ability Score: +1 to one ability; Skill Points: 5 available; Spells: Learn wizard spell(s)
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #4fcfb5f5; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/32 #42fa28da; spells 2 51/51 #a19c035d
to 4 asked: class Wizard; ability Intelligence: 17 (+3) -> 18 (+4); skills, 6 points: Appraise +1, Concentration +1, Decipher Script +1, Diplomacy +3; spells: comprehend_languages, detect_secret_doors
to 4 changed: classes: -Wizard 3, +Wizard 4 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -12/12, +14/14 | scores: -Int 17, +Int 18 | skills: -Appraise 6, -Concentration 6, -Decipher Script 6, +Appraise 7, +Concentration 7, +Decipher Script 7, +Diplomacy 3 | points: -30 granted, +36 granted | known: +Wizard 1: comprehend_languages, +Wizard 1: detect_secret_doors | slots: +Wizard 1: comprehend_languages, +Wizard 2: open
to 5 shown: Hit Points: +3; Feat: Choose 1 new feat; Skill Points: 6 available; Spells: Learn wizard spell(s)
to 5 offered: classes 11/11 #84e3abe1; Select Wizard Bonus Feat 18/14 #1030b06f; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/30 #573362f6; spells 2 51/51 #a19c035d; spells 3 32/32 #0f1cdc7c
to 5 asked: class Wizard; Select Wizard Bonus Feat: Empower Spell; skills, 6 points: Appraise +1, Concentration +1, Decipher Script +1, Diplomacy +3; spells: detect_undead, disguise_self
to 5 changed: classes: -Wizard 4, +Wizard 5 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -14/14, +17/17 | feats: +Empower Spell | skills: -Appraise 7, -Concentration 7, -Decipher Script 7, -Diplomacy 3, +Appraise 8, +Concentration 8, +Decipher Script 8, +Diplomacy 6 | points: -36 granted, +42 granted | known: +Wizard 1: detect_undead, +Wizard 1: disguise_self | slots: +Wizard 3: open x2
to 6 shown: Hit Points: +2; Base Attack Bonus: 2 -> 3; Fortitude Save: 1 -> 2; Reflex Save: 4 -> 5; Will Save: 5 -> 6; Feat: Choose 1 new feat; Skill Points: 6 available; Spells: Learn wizard spell(s)
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/61 #83e30f5e; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/28 #65c42b2e; spells 2 51/51 #a19c035d; spells 3 32/32 #0f1cdc7c
to 6 asked: class Wizard; Select Level-Up Feat: Armor Proficiency (medium); skills, 6 points: Appraise +1, Concentration +1, Decipher Script +1, Diplomacy +3; spells: endure_elements, enlarge_person
to 6 changed: classes: -Wizard 5, +Wizard 6 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -17/17, +19/19 | feats: +Armor Proficiency (medium) | skills: -Appraise 8, -Concentration 8, -Decipher Script 8, -Diplomacy 6, +Appraise 9, +Concentration 9, +Decipher Script 9, +Diplomacy 9 | points: -42 granted, +48 granted | known: +Wizard 1: endure_elements, +Wizard 1: enlarge_person | slots: +Wizard 2: open, +Wizard 3: open
to 7 shown: Hit Points: +3; Skill Points: 6 available; Spells: Learn wizard spell(s)
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/26 #2e0cac4e; spells 2 51/51 #a19c035d; spells 3 32/32 #0f1cdc7c; spells 4 26/26 #36a9bcaa
to 7 asked: class Wizard; skills, 6 points: Appraise +1, Concentration +1, Decipher Script +1, Diplomacy +1, Knowledge (Arcana) +2; spells: erase, expeditious_retreat
to 7 changed: classes: -Wizard 6, +Wizard 7 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -19/19, +22/22 | skills: -Appraise 9, -Concentration 9, -Decipher Script 9, -Diplomacy 9, -Knowledge (Arcana) 4, +Appraise 10, +Concentration 10, +Decipher Script 10, +Diplomacy 10, +Knowledge (Arcana) 6 | points: -48 granted, +54 granted | known: +Wizard 1: erase, +Wizard 1: expeditious_retreat | slots: +Wizard 1: erase, +Wizard 4: open x2
to 8 shown: Hit Points: +2; Base Attack Bonus: 3 -> 4; Will Save: 6 -> 7; Ability Score: +1 to one ability; Skill Points: 6 available; Spells: Learn wizard spell(s)
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #e340ae64; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/24 #693c6b72; spells 2 51/51 #a19c035d; spells 3 32/32 #0f1cdc7c; spells 4 26/26 #36a9bcaa
to 8 asked: class Wizard; ability Intelligence: 18 (+4) -> 19 (+4); skills, 6 points: Appraise +1, Concentration +1, Decipher Script +1, Diplomacy +1, Knowledge (Arcana) +2; spells: feather_fall, floating_disk
to 8 changed: classes: -Wizard 7, +Wizard 8 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -22/22, +24/24 | scores: -Int 18, +Int 19 | skills: -Appraise 10, -Concentration 10, -Decipher Script 10, -Diplomacy 10, -Knowledge (Arcana) 6, +Appraise 11, +Concentration 11, +Decipher Script 11, +Diplomacy 11, +Knowledge (Arcana) 8 | points: -54 granted, +60 granted | known: +Wizard 1: feather_fall, +Wizard 1: floating_disk | slots: +Wizard 3: open, +Wizard 4: open
== Monk 1
start: classes: Monk 1 | advancing: Monk | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 9/9 | scores: Str 14, Dex 16, Con 12, Int 10, Wis 15, Cha 8 | feats: Dodge, Improved Unarmed Strike, Mobility, Stunning Fist | skills: Climb 4, Jump 4, Listen 4, Move Silently 4, Tumble 4 | points: 20 granted, 0 open, Monk pool 0
to 2 shown: Hit Points: +5; Base Attack Bonus: 0 -> 1; Fortitude Save: 3 -> 4; Reflex Save: 5 -> 6; Will Save: 4 -> 5; Feat: Choose 1 new feat; Skill Points: 5 available
to 2 offered: classes 11/11 #84e3abe1; Select Monk Bonus Feat (Level 2) 2/2 #706d6778; skills with their cost 42/42 #f4f1e532
to 2 asked: class Monk; Select Monk Bonus Feat (Level 2): Combat Reflexes; skills, 5 points: Balance +5
to 2 changed: classes: -Monk 1, +Monk 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -9/9, +14/14 | feats: +Combat Reflexes | skills: +Balance 5 | points: -20 granted, +25 granted
to 3 shown: Hit Points: +6; Base Attack Bonus: 1 -> 2; Feat: Choose 1 new feat; Skill Points: 5 available
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/56 #d4824ec0; skills with their cost 42/42 #f4f1e532
to 3 asked: class Monk; Select Level-Up Feat: Armor Proficiency (light); skills, 5 points: Balance +1, Climb +2, Concentration +2
to 3 changed: classes: -Monk 2, +Monk 3 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -14/14, +20/20 | feats: +Armor Proficiency (light) | skills: -Balance 5, -Climb 4, +Balance 6, +Climb 6, +Concentration 2 | points: -25 granted, +30 granted
to 4 shown: Hit Points: +5; Base Attack Bonus: 2 -> 3; Fortitude Save: 4 -> 5; Reflex Save: 6 -> 7; Will Save: 5 -> 6; Ability Score: +1 to one ability; Skill Points: 5 available
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #971af8e2; skills with their cost 42/42 #f4f1e532
to 4 asked: class Monk; ability Wisdom: 15 (+2) -> 16 (+3); skills, 5 points: Balance +1, Climb +1, Concentration +3
to 4 changed: classes: -Monk 3, +Monk 4 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -20/20, +25/25 | scores: -Wis 15, +Wis 16 | skills: -Balance 6, -Climb 6, -Concentration 2, +Balance 7, +Climb 7, +Concentration 5 | points: -30 granted, +35 granted
to 5 shown: Hit Points: +6; Skill Points: 5 available
to 5 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #f4f1e532
to 5 asked: class Monk; skills, 5 points: Balance +1, Climb +1, Concentration +3
to 5 changed: classes: -Monk 4, +Monk 5 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -25/25, +31/31 | skills: -Balance 7, -Climb 7, -Concentration 5, +Balance 8, +Climb 8, +Concentration 8 | points: -35 granted, +40 granted
to 6 shown: Hit Points: +5; Base Attack Bonus: 3 -> 4; Fortitude Save: 5 -> 6; Reflex Save: 7 -> 8; Will Save: 7 -> 8; Feats: Choose 2 new feats; Skill Points: 5 available
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/57 #f1699276; Select Monk Bonus Feat (Level 6) 2/2 #57a4e65a; skills with their cost 42/42 #f4f1e532
to 6 asked: class Monk; Select Level-Up Feat: Armor Proficiency (medium); Select Monk Bonus Feat (Level 6): Improved Disarm; skills, 5 points: Balance +1, Climb +1, Concentration +1, Diplomacy +2
to 6 changed: classes: -Monk 5, +Monk 6 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -31/31, +36/36 | feats: +Armor Proficiency (medium), +Improved Disarm | skills: -Balance 8, -Climb 8, -Concentration 8, +Balance 9, +Climb 9, +Concentration 9, +Diplomacy 2 | points: -40 granted, +45 granted
to 7 shown: Hit Points: +6; Base Attack Bonus: 4 -> 5; Skill Points: 5 available
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #f4f1e532
to 7 asked: class Monk; skills, 5 points: Balance +1, Climb +1, Concentration +1, Diplomacy +2
to 7 changed: classes: -Monk 6, +Monk 7 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -36/36, +42/42 | skills: -Balance 9, -Climb 9, -Concentration 9, -Diplomacy 2, +Balance 10, +Climb 10, +Concentration 10, +Diplomacy 4 | points: -45 granted, +50 granted
to 8 shown: Hit Points: +5; Base Attack Bonus: 5 -> 6; Fortitude Save: 6 -> 7; Reflex Save: 8 -> 9; Will Save: 8 -> 9; Ability Score: +1 to one ability; Skill Points: 5 available
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #a9b6c87f; skills with their cost 42/42 #f4f1e532
to 8 asked: class Monk; ability Wisdom: 16 (+3) -> 17 (+3); skills, 5 points: Balance +1, Climb +1, Concentration +1, Diplomacy +2
to 8 changed: classes: -Monk 7, +Monk 8 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -42/42, +47/47 | scores: -Wis 16, +Wis 17 | skills: -Balance 10, -Climb 10, -Concentration 10, -Diplomacy 4, +Balance 11, +Climb 11, +Concentration 11, +Diplomacy 6 | points: -50 granted, +55 granted
== Barbarian 1
start: classes: Barbarian 1 | advancing: Barbarian | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 15/15 | scores: Str 19 (base 17), Dex 13, Con 16, Int 6 (base 8), Wis 10, Cha 4 (base 6) | feats: Weapon Focus (Greataxe) | skills: Climb 4, Survival 4 | points: 8 granted, 0 open, Barbarian pool 0
to 2 shown: Hit Points: +9; Base Attack Bonus: 1 -> 2; Fortitude Save: 5 -> 6; Skill Points: 2 available
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #6554646c
to 2 asked: class Barbarian; skills, 2 points: Climb +1, Handle Animal +1
to 2 changed: classes: -Barbarian 1, +Barbarian 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -15/15, +24/24 | skills: -Climb 4, +Climb 5, +Handle Animal 1 | points: -8 granted, +10 granted
to 3 shown: Hit Points: +10; Base Attack Bonus: 2 -> 3; Reflex Save: 1 -> 2; Will Save: 0 -> 1; Feat: Choose 1 new feat; Skill Points: 2 available
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/54 #d2e80c60; skills with their cost 42/42 #6554646c
to 3 asked: class Barbarian; Select Level-Up Feat: Armor Proficiency (heavy); skills, 2 points: Climb +1, Handle Animal +1
to 3 changed: classes: -Barbarian 2, +Barbarian 3 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -24/24, +34/34 | feats: +Armor Proficiency (heavy) | skills: -Climb 5, -Handle Animal 1, +Climb 6, +Handle Animal 2 | points: -10 granted, +12 granted
to 4 shown: Hit Points: +9; Base Attack Bonus: 3 -> 4; Fortitude Save: 6 -> 7; Ability Score: +1 to one ability; Skill Points: 2 available
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #afc75b7a; skills with their cost 42/42 #6554646c
to 4 asked: class Barbarian; ability Strength: 19 (+4) -> 20 (+5); skills, 2 points: Climb +1, Handle Animal +1
to 4 changed: classes: -Barbarian 3, +Barbarian 4 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -34/34, +43/43 | scores: -Str 19 (base 17), +Str 20 (base 18) | skills: -Climb 6, -Handle Animal 2, +Climb 7, +Handle Animal 3 | points: -12 granted, +14 granted
to 5 shown: Hit Points: +10; Base Attack Bonus: 4 -> 5; Skill Points: 2 available
to 5 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #6554646c
to 5 asked: class Barbarian; skills, 2 points: Climb +1, Handle Animal +1
to 5 changed: classes: -Barbarian 4, +Barbarian 5 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -43/43, +53/53 | skills: -Climb 7, -Handle Animal 3, +Climb 8, +Handle Animal 4 | points: -14 granted, +16 granted
to 6 shown: Hit Points: +9; Base Attack Bonus: 5 -> 6; Fortitude Save: 7 -> 8; Reflex Save: 2 -> 3; Will Save: 1 -> 2; Feat: Choose 1 new feat; Skill Points: 2 available
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/53 #e7e8894a; skills with their cost 42/42 #6554646c
to 6 asked: class Barbarian; Select Level-Up Feat: Blind-Fight; skills, 2 points: Climb +1, Handle Animal +1
to 6 changed: classes: -Barbarian 5, +Barbarian 6 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -53/53, +62/62 | feats: +Blind-Fight | skills: -Climb 8, -Handle Animal 4, +Climb 9, +Handle Animal 5 | points: -16 granted, +18 granted
to 7 shown: Hit Points: +10; Base Attack Bonus: 6 -> 7; Skill Points: 2 available
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #6554646c
to 7 asked: class Barbarian; skills, 2 points: Climb +1, Handle Animal +1
to 7 changed: classes: -Barbarian 6, +Barbarian 7 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -62/62, +72/72 | skills: -Climb 9, -Handle Animal 5, +Climb 10, +Handle Animal 6 | points: -18 granted, +20 granted
to 8 shown: Hit Points: +9; Base Attack Bonus: 7 -> 8; Fortitude Save: 8 -> 9; Ability Score: +1 to one ability; Skill Points: 2 available
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #3625faa6; skills with their cost 42/42 #6554646c
to 8 asked: class Barbarian; ability Strength: 20 (+5) -> 21 (+5); skills, 2 points: Climb +1, Handle Animal +1
to 8 changed: classes: -Barbarian 7, +Barbarian 8 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -72/72, +81/81 | scores: -Str 20 (base 18), +Str 21 (base 19) | skills: -Climb 10, -Handle Animal 6, +Climb 11, +Handle Animal 7 | points: -20 granted, +22 granted
== Sorcerer 1
start: classes: Sorcerer 1 | advancing: Sorcerer | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 8/8 | scores: Str 8, Dex 14, Con 12, Int 10, Wis 13, Cha 17 | feats: Combat Casting, Toughness | skills: Concentration 4, Knowledge (Arcana) 4, Spellcraft 4 | points: 12 granted, 0 open, Sorcerer pool 0 | known: Sorcerer 0: daze, Sorcerer 0: ghost_sound, Sorcerer 0: light, Sorcerer 0: ray_of_frost, Sorcerer 1: magic_missile, Sorcerer 1: sleep | slots: Sorcerer 0: 5/5, Sorcerer 1: 4/4
to 2 shown: Hit Points: +3; Base Attack Bonus: 0 -> 1; Will Save: 3 -> 4; Skill Points: 3 available; Spells: Learn sorcerer spell(s)
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #d0c2b9cb; spells 0 19/15 #492c151e
to 2 asked: class Sorcerer; skills, 3 points: Bluff +3; spells: acid_splash
to 2 changed: classes: -Sorcerer 1, +Sorcerer 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -8/8, +11/11 | skills: +Bluff 3 | points: -12 granted, +15 granted | known: +Sorcerer 0: acid_splash | slots: -Sorcerer 0: 5/5, -Sorcerer 1: 4/4, +Sorcerer 0: 6/6, +Sorcerer 1: 5/5
to 3 shown: Hit Points: +4; Fortitude Save: 1 -> 2; Reflex Save: 2 -> 3; Feat: Choose 1 new feat; Skill Points: 3 available; Spells: Learn sorcerer spell(s)
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/56 #9ff7dccc; skills with their cost 42/42 #d0c2b9cb; spells 1 42/40 #eeba54b6
to 3 asked: class Sorcerer; Select Level-Up Feat: Armor Proficiency (light); skills, 3 points: Bluff +3; spells: alarm
to 3 changed: classes: -Sorcerer 2, +Sorcerer 3 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -11/11, +15/15 | feats: +Armor Proficiency (light) | skills: -Bluff 3, +Bluff 6 | points: -15 granted, +18 granted | known: +Sorcerer 1: alarm | slots: -Sorcerer 1: 5/5, +Sorcerer 1: 6/6
to 4 shown: Hit Points: +3; Base Attack Bonus: 1 -> 2; Will Save: 4 -> 5; Ability Score: +1 to one ability; Skill Points: 3 available; Spells: Learn sorcerer spell(s)
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #8178e285; skills with their cost 42/42 #d0c2b9cb; spells 0 19/14 #50ffbf28; spells 2 51/51 #a19c035d
to 4 asked: class Sorcerer; ability Charisma: 17 (+3) -> 18 (+4); skills, 3 points: Bluff +1, Concentration +2; spells: arcane_mark, acid_arrow
to 4 changed: classes: -Sorcerer 3, +Sorcerer 4 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -15/15, +18/18 | scores: -Cha 17, +Cha 18 | skills: -Bluff 6, -Concentration 4, +Bluff 7, +Concentration 6 | points: -18 granted, +21 granted | known: +Sorcerer 0: arcane_mark, +Sorcerer 2: acid_arrow | slots: -Sorcerer 1: 6/6, +Sorcerer 1: 7/7, +Sorcerer 2: 4/4
to 5 shown: Hit Points: +4; Skill Points: 3 available; Spells: Learn sorcerer spell(s)
to 5 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #d0c2b9cb; spells 1 42/39 #933bd36c; spells 2 51/50 #d9b13fdf
to 5 asked: class Sorcerer; skills, 3 points: Bluff +1, Concentration +2; spells: animate_rope, alter_self
to 5 changed: classes: -Sorcerer 4, +Sorcerer 5 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -18/18, +22/22 | skills: -Bluff 7, -Concentration 6, +Bluff 8, +Concentration 8 | points: -21 granted, +24 granted | known: +Sorcerer 1: animate_rope, +Sorcerer 2: alter_self | slots: -Sorcerer 2: 4/4, +Sorcerer 2: 5/5
to 6 shown: Hit Points: +3; Base Attack Bonus: 2 -> 3; Fortitude Save: 2 -> 3; Reflex Save: 3 -> 4; Will Save: 5 -> 6; Feat: Choose 1 new feat; Skill Points: 3 available; Spells: Learn sorcerer spell(s)
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/58 #cd8ac29c; skills with their cost 42/42 #d0c2b9cb; spells 0 19/13 #a71efa66; spells 3 32/32 #0f1cdc7c
to 6 asked: class Sorcerer; Select Level-Up Feat: Armor Proficiency (medium); skills, 3 points: Bluff +1, Concentration +1, Diplomacy +1; spells: dancing_lights, blink
to 6 changed: classes: -Sorcerer 5, +Sorcerer 6 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -22/22, +25/25 | feats: +Armor Proficiency (medium) | skills: -Bluff 8, -Concentration 8, +Bluff 9, +Concentration 9, +Diplomacy 1 | points: -24 granted, +27 granted | known: +Sorcerer 0: dancing_lights, +Sorcerer 3: blink | slots: -Sorcerer 2: 5/5, +Sorcerer 2: 6/6, +Sorcerer 3: 4/4
to 7 shown: Hit Points: +4; Skill Points: 3 available; Spells: Learn sorcerer spell(s)
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #d0c2b9cb; spells 1 42/38 #0c738412; spells 2 51/49 #5e1b55d5; spells 3 32/31 #7b6f61ee
to 7 asked: class Sorcerer; skills, 3 points: Bluff +1, Concentration +1, Diplomacy +1; spells: burning_hands, arcane_lock, daylight
to 7 changed: classes: -Sorcerer 6, +Sorcerer 7 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -25/25, +29/29 | skills: -Bluff 9, -Concentration 9, -Diplomacy 1, +Bluff 10, +Concentration 10, +Diplomacy 2 | points: -27 granted, +30 granted | known: +Sorcerer 1: burning_hands, +Sorcerer 2: arcane_lock, +Sorcerer 3: daylight | slots: -Sorcerer 2: 6/6, -Sorcerer 3: 4/4, +Sorcerer 2: 7/7, +Sorcerer 3: 5/5
to 8 shown: Hit Points: +3; Base Attack Bonus: 3 -> 4; Will Save: 6 -> 7; Ability Score: +1 to one ability; Skill Points: 3 available; Spells: Learn sorcerer spell(s)
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #e87390c4; skills with their cost 42/42 #d0c2b9cb; spells 0 19/12 #3bdd0e00; spells 4 26/26 #36a9bcaa
to 8 asked: class Sorcerer; ability Charisma: 18 (+4) -> 19 (+4); skills, 3 points: Bluff +1, Concentration +1, Diplomacy +1; spells: detect_magic, bestow_curse
to 8 changed: classes: -Sorcerer 7, +Sorcerer 8 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -29/29, +32/32 | scores: -Cha 18, +Cha 19 | skills: -Bluff 10, -Concentration 10, -Diplomacy 2, +Bluff 11, +Concentration 11, +Diplomacy 3 | points: -30 granted, +33 granted | known: +Sorcerer 0: detect_magic, +Sorcerer 4: bestow_curse | slots: -Sorcerer 3: 5/5, +Sorcerer 3: 6/6, +Sorcerer 4: 4/4
== Ranger 1
start: classes: Ranger 1 | advancing: Ranger | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 9/9 | scores: Str 14, Dex 16, Con 12, Int 10, Wis 14, Cha 10 | feats: Point Blank Shot, Precise Shot, Track | skills: Climb 4, Hide 4, Knowledge (Nature) 4, Listen 4, Move Silently 4, Spot 4, Survival 4 | points: 28 granted, 0 open, Ranger pool 0 | choices: favored Magical Beast +2
to 2 shown: Hit Points: +5; Base Attack Bonus: 1 -> 2; Fortitude Save: 3 -> 4; Reflex Save: 5 -> 6; Skill Points: 7 available; Spells: Review spell progression
to 2 offered: classes 11/11 #84e3abe1; style 2/2 #cd134677; skills with their cost 42/42 #53ddf59d
to 2 asked: class Ranger; ranger: style archery; skills, 7 points: Climb +1, Concentration +5, Handle Animal +1
to 2 changed: classes: -Ranger 1, +Ranger 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -9/9, +14/14 | skills: -Climb 4, +Climb 5, +Concentration 5, +Handle Animal 1 | points: -28 granted, +35 granted | choices: +style Archery
to 3 shown: Hit Points: +6; Base Attack Bonus: 2 -> 3; Will Save: 2 -> 3; Feat: Choose 1 new feat; Skill Points: 7 available; Spells: Review spell progression
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/56 #733891bc; skills with their cost 42/42 #53ddf59d
to 3 asked: class Ranger; Select Level-Up Feat: Armor Proficiency (medium); skills, 7 points: Climb +1, Concentration +1, Handle Animal +5
to 3 changed: classes: -Ranger 2, +Ranger 3 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -14/14, +20/20 | feats: +Armor Proficiency (medium), +Endurance | skills: -Climb 5, -Concentration 5, -Handle Animal 1, +Climb 6, +Concentration 6, +Handle Animal 6 | points: -35 granted, +42 granted
to 4 shown: Hit Points: +5; Base Attack Bonus: 3 -> 4; Fortitude Save: 4 -> 5; Reflex Save: 6 -> 7; Ability Score: +1 to one ability; Skill Points: 7 available; Spells: Review spell progression
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #78b469a9; skills with their cost 42/42 #53ddf59d
to 4 asked: class Ranger; ability Dexterity: 16 (+3) -> 17 (+3); skills, 7 points: Climb +1, Concentration +1, Handle Animal +1, Heal +4
to 4 changed: classes: -Ranger 3, +Ranger 4 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -20/20, +25/25 | scores: -Dex 16, +Dex 17 | skills: -Climb 6, -Concentration 6, -Handle Animal 6, +Climb 7, +Concentration 7, +Handle Animal 7, +Heal 4 | points: -42 granted, +49 granted
to 5 shown: Hit Points: +6; Base Attack Bonus: 4 -> 5; Skill Points: 7 available; Spells: Review spell progression
to 5 offered: classes 11/11 #84e3abe1; favored 32/31 #b481d335; increase 6/2 #58004aee; skills with their cost 42/42 #53ddf59d
to 5 asked: class Ranger; ranger: favored aberration, increase Magical Beast (+4); skills, 7 points: Climb +1, Concentration +1, Handle Animal +1, Heal +4
to 5 changed: classes: -Ranger 4, +Ranger 5 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -25/25, +31/31 | skills: -Climb 7, -Concentration 7, -Handle Animal 7, -Heal 4, +Climb 8, +Concentration 8, +Handle Animal 8, +Heal 8 | points: -49 granted, +56 granted | choices: -favored Magical Beast +2, +favored Magical Beast +4, +favored Aberration +2
to 6 shown: Hit Points: +5; Base Attack Bonus: 5 -> 6; Fortitude Save: 5 -> 6; Reflex Save: 7 -> 8; Will Save: 3 -> 4; Feat: Choose 1 new feat; Skill Points: 7 available; Spells: Review spell progression
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/60 #12b30c40; skills with their cost 42/42 #53ddf59d
to 6 asked: class Ranger; Select Level-Up Feat: Armor Proficiency (heavy); skills, 7 points: Climb +1, Concentration +1, Handle Animal +1, Heal +1, Hide +3
to 6 changed: classes: -Ranger 5, +Ranger 6 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -31/31, +36/36 | feats: +Armor Proficiency (heavy) | skills: -Climb 8, -Concentration 8, -Handle Animal 8, -Heal 8, -Hide 4, +Climb 9, +Concentration 9, +Handle Animal 9, +Heal 9, +Hide 7 | points: -56 granted, +63 granted
to 7 shown: Hit Points: +6; Base Attack Bonus: 6 -> 7; Skill Points: 7 available; Spells: Review spell progression
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #53ddf59d
to 7 asked: class Ranger; skills, 7 points: Climb +1, Concentration +1, Handle Animal +1, Heal +1, Hide +3
to 7 changed: classes: -Ranger 6, +Ranger 7 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -36/36, +42/42 | skills: -Climb 9, -Concentration 9, -Handle Animal 9, -Heal 9, -Hide 7, +Climb 10, +Concentration 10, +Handle Animal 10, +Heal 10, +Hide 10 | points: -63 granted, +70 granted
to 8 shown: Hit Points: +5; Base Attack Bonus: 7 -> 8; Fortitude Save: 6 -> 7; Reflex Save: 8 -> 9; Ability Score: +1 to one ability; Skill Points: 7 available; Spells: Review spell progression
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #a6610ae4; skills with their cost 42/42 #53ddf59d
to 8 asked: class Ranger; ability Dexterity: 17 (+3) -> 18 (+4); skills, 7 points: Climb +1, Concentration +1, Handle Animal +1, Heal +1, Hide +1, Jump +2
to 8 changed: classes: -Ranger 7, +Ranger 8 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -42/42, +47/47 | scores: -Dex 17, +Dex 18 | skills: -Climb 10, -Concentration 10, -Handle Animal 10, -Heal 10, -Hide 10, +Climb 11, +Concentration 11, +Handle Animal 11, +Heal 11, +Hide 11, +Jump 2 | points: -70 granted, +77 granted
== Paladin 1
start: classes: Paladin 1 | advancing: Paladin | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 12/12 | scores: Str 16, Dex 10, Con 14, Int 10, Wis 12, Cha 14 | feats: Improved Initiative, Weapon Focus (Longsword) | skills: Diplomacy 4, Heal 4, Ride 4 | points: 12 granted, 0 open, Paladin pool 0
to 2 shown: Hit Points: +7; Base Attack Bonus: 1 -> 2; Fortitude Save: 4 -> 5; Skill Points: 3 available; Spells: Review spell progression
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #f4b64693
to 2 asked: class Paladin; skills, 3 points: Concentration +3
to 2 changed: classes: -Paladin 1, +Paladin 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -12/12, +19/19 | skills: +Concentration 3 | points: -12 granted, +15 granted
to 3 shown: Hit Points: +8; Base Attack Bonus: 2 -> 3; Feat: Choose 1 new feat; Skill Points: 3 available; Spells: Review spell progression
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/52 #badbfba4; skills with their cost 42/42 #f4b64693
to 3 asked: class Paladin; Select Level-Up Feat: Blind-Fight; skills, 3 points: Concentration +3
to 3 changed: classes: -Paladin 2, +Paladin 3 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -19/19, +27/27 | feats: +Blind-Fight | skills: -Concentration 3, +Concentration 6 | points: -15 granted, +18 granted
to 4 shown: Hit Points: +7; Base Attack Bonus: 3 -> 4; Ability Score: +1 to one ability; Skill Points: 3 available; Spells: Review spell progression
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #5d0b3f19; skills with their cost 42/42 #f4b64693
to 4 asked: class Paladin; ability Charisma: 14 (+2) -> 15 (+2); skills, 3 points: Concentration +1, Diplomacy +2
to 4 changed: classes: -Paladin 3, +Paladin 4 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -27/27, +34/34 | scores: -Cha 14, +Cha 15 | skills: -Concentration 6, -Diplomacy 4, +Concentration 7, +Diplomacy 6 | points: -18 granted, +21 granted
to 5 shown: Hit Points: +8; Base Attack Bonus: 4 -> 5; Skill Points: 3 available; Spells: Review spell progression
to 5 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #f4b64693
to 5 asked: class Paladin; skills, 3 points: Concentration +1, Diplomacy +2
to 5 changed: classes: -Paladin 4, +Paladin 5 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -34/34, +42/42 | skills: -Concentration 7, -Diplomacy 6, +Concentration 8, +Diplomacy 8 | points: -21 granted, +24 granted
to 6 shown: Hit Points: +7; Base Attack Bonus: 5 -> 6; Feat: Choose 1 new feat; Skill Points: 3 available; Spells: Review spell progression
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/54 #bb2ef160; skills with their cost 42/42 #f4b64693
to 6 asked: class Paladin; Select Level-Up Feat: Combat Casting; skills, 3 points: Concentration +1, Diplomacy +1, Handle Animal +1
to 6 changed: classes: -Paladin 5, +Paladin 6 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -42/42, +49/49 | feats: +Combat Casting | skills: -Concentration 8, -Diplomacy 8, +Concentration 9, +Diplomacy 9, +Handle Animal 1 | points: -24 granted, +27 granted
to 7 shown: Hit Points: +8; Base Attack Bonus: 6 -> 7; Skill Points: 3 available; Spells: Review spell progression
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #f4b64693
to 7 asked: class Paladin; skills, 3 points: Concentration +1, Diplomacy +1, Handle Animal +1
to 7 changed: classes: -Paladin 6, +Paladin 7 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -49/49, +57/57 | skills: -Concentration 9, -Diplomacy 9, -Handle Animal 1, +Concentration 10, +Diplomacy 10, +Handle Animal 2 | points: -27 granted, +30 granted
to 8 shown: Hit Points: +7; Base Attack Bonus: 7 -> 8; Ability Score: +1 to one ability; Skill Points: 3 available; Spells: Review spell progression
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #bb4a2d72; skills with their cost 42/42 #f4b64693
to 8 asked: class Paladin; ability Charisma: 15 (+2) -> 16 (+3); skills, 3 points: Concentration +1, Diplomacy +1, Handle Animal +1
to 8 changed: classes: -Paladin 7, +Paladin 8 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -57/57, +64/64 | scores: -Cha 15, +Cha 16 | skills: -Concentration 10, -Diplomacy 10, -Handle Animal 2, +Concentration 11, +Diplomacy 11, +Handle Animal 3 | points: -30 granted, +33 granted
== Bard 1
start: classes: Bard 1 | advancing: Bard | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 7/7 | scores: Str 10, Dex 14, Con 12, Int 13, Wis 10, Cha 16 | feats: Dodge | skills: Decipher Script 4, Diplomacy 4, Gather Information 4, Listen 4, Perform 4, Spellcraft 4, Use Magic Device 4 | points: 28 granted, 0 open, Bard pool 0 | known: Bard 0: daze_brd, Bard 0: ghost_sound_brd, Bard 0: light_brd, Bard 0: resistance_brd | slots: Bard 0: 2/2
to 2 shown: Hit Points: +4; Base Attack Bonus: 0 -> 1; Reflex Save: 4 -> 5; Will Save: 2 -> 3; Skill Points: 7 available; Spells: Review spell progression
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #6d019abc; spells 0 14/14 #2a7178a3; spells 1 19/19 #3f2d1c35
to 2 asked: class Bard; skills, 7 points: Appraise +5, Balance +2; spells: dancing_lights, alarm, animate_rope
to 2 changed: classes: -Bard 1, +Bard 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -7/7, +11/11 | skills: +Appraise 5, +Balance 2 | points: -28 granted, +35 granted | known: +Bard 0: dancing_lights, +Bard 1: alarm, +Bard 1: animate_rope | slots: -Bard 0: 2/2, +Bard 0: 3/3, +Bard 1: 1/1
to 3 shown: Hit Points: +5; Base Attack Bonus: 1 -> 2; Fortitude Save: 1 -> 2; Feat: Choose 1 new feat; Skill Points: 7 available; Spells: Review spell progression
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/58 #99fe3e34; skills with their cost 42/42 #6d019abc; spells 0 14/13 #e1ee408d; spells 1 19/17 #dff57951
to 3 asked: class Bard; Select Level-Up Feat: Armor Proficiency (medium); skills, 7 points: Appraise +1, Balance +4, Bluff +2; spells: daze, charm_person
to 3 changed: classes: -Bard 2, +Bard 3 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -11/11, +16/16 | feats: +Armor Proficiency (medium) | skills: -Appraise 5, -Balance 2, +Appraise 6, +Balance 6, +Bluff 2 | points: -35 granted, +42 granted | known: +Bard 0: daze, +Bard 1: charm_person | slots: -Bard 1: 1/1, +Bard 1: 2/2
to 4 shown: Hit Points: +4; Base Attack Bonus: 2 -> 3; Reflex Save: 5 -> 6; Will Save: 3 -> 4; Ability Score: +1 to one ability; Skill Points: 7 available; Spells: Review spell progression
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #5e4a6bc0; skills with their cost 42/42 #6d019abc; spells 1 1/0 #c2ffb89b; spells 2 30/30 #c2e03069
to 4 asked: class Bard; ability Charisma: 16 (+3) -> 17 (+3); skills, 7 points: Appraise +1, Balance +1, Bluff +5; spells: alter_self, bears_endurance
to 4 changed: classes: -Bard 3, +Bard 4 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -16/16, +20/20 | scores: -Cha 16, +Cha 17 | skills: -Appraise 6, -Balance 6, -Bluff 2, +Appraise 7, +Balance 7, +Bluff 7 | points: -42 granted, +49 granted | known: +Bard 2: alter_self, +Bard 2: bears_endurance | slots: -Bard 1: 2/2, +Bard 1: 3/3, +Bard 2: 1/1
to 5 shown: Hit Points: +5; Skill Points: 7 available; Spells: Review spell progression
to 5 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #6d019abc; spells 1 19/16 #5bb7f423; spells 2 30/28 #a8ba77d9
to 5 asked: class Bard; skills, 7 points: Appraise +1, Balance +1, Bluff +1, Climb +4; spells: comprehend_languages, blindness_deafness
to 5 changed: classes: -Bard 4, +Bard 5 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -20/20, +25/25 | skills: -Appraise 7, -Balance 7, -Bluff 7, +Appraise 8, +Balance 8, +Bluff 8, +Climb 4 | points: -49 granted, +56 granted | known: +Bard 1: comprehend_languages, +Bard 2: blindness_deafness | slots: -Bard 1: 3/3, -Bard 2: 1/1, +Bard 1: 4/4, +Bard 2: 2/2
to 6 shown: Hit Points: +4; Base Attack Bonus: 3 -> 4; Fortitude Save: 2 -> 3; Reflex Save: 6 -> 7; Will Save: 4 -> 5; Feat: Choose 1 new feat; Skill Points: 7 available; Spells: Review spell progression
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/60 #6a0bf908; skills with their cost 42/42 #6d019abc
to 6 asked: class Bard; Select Level-Up Feat: Armor Proficiency (heavy); skills, 7 points: Appraise +1, Balance +1, Bluff +1, Climb +4
to 6 changed: classes: -Bard 5, +Bard 6 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -25/25, +29/29 | feats: +Armor Proficiency (heavy) | skills: -Appraise 8, -Balance 8, -Bluff 8, -Climb 4, +Appraise 9, +Balance 9, +Bluff 9, +Climb 8 | points: -56 granted, +63 granted | slots: -Bard 2: 2/2, +Bard 2: 3/3
to 7 shown: Hit Points: +5; Base Attack Bonus: 4 -> 5; Skill Points: 7 available; Spells: Review spell progression
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #6d019abc; spells 1 1/0 #c2ffb89b; spells 2 30/27 #f314373f; spells 3 13/13 #cd359186
to 7 asked: class Bard; skills, 7 points: Appraise +1, Balance +1, Bluff +1, Climb +2, Concentration +2; spells: blur, charm_monster, crushing_despair
to 7 changed: classes: -Bard 6, +Bard 7 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -29/29, +34/34 | skills: -Appraise 9, -Balance 9, -Bluff 9, -Climb 8, +Appraise 10, +Balance 10, +Bluff 10, +Climb 10, +Concentration 2 | points: -63 granted, +70 granted | known: +Bard 2: blur, +Bard 3: charm_monster, +Bard 3: crushing_despair | slots: +Bard 3: 1/1
to 8 shown: Hit Points: +4; Base Attack Bonus: 5 -> 6; Reflex Save: 7 -> 8; Will Save: 5 -> 6; Ability Score: +1 to one ability; Skill Points: 7 available; Spells: Review spell progression
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #d35ae715; skills with their cost 42/42 #6d019abc; spells 3 13/11 #c9dba032
to 8 asked: class Bard; ability Charisma: 17 (+3) -> 18 (+4); skills, 7 points: Appraise +1, Balance +1, Bluff +1, Climb +1, Concentration +3; spells: cure_serious_wounds
to 8 changed: classes: -Bard 7, +Bard 8 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -34/34, +38/38 | scores: -Cha 17, +Cha 18 | skills: -Appraise 10, -Balance 10, -Bluff 10, -Climb 10, -Concentration 2, +Appraise 11, +Balance 11, +Bluff 11, +Climb 11, +Concentration 5 | points: -70 granted, +77 granted | known: +Bard 3: cure_serious_wounds | slots: -Bard 2: 3/3, -Bard 3: 1/1, +Bard 2: 4/4, +Bard 3: 2/2
== Druid 1
start: classes: Druid 1 | advancing: Druid | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 10/10 | scores: Str 12, Dex 10, Con 14, Int 10, Wis 16, Cha 13 | feats: Combat Casting, Scribe Scroll | skills: Concentration 4, Handle Animal 4, Heal 4, Spellcraft 4, Survival 4 | points: 20 granted, 0 open, Druid pool 0 | known: Druid 0: the whole list, Druid 1: the whole list, Druid 2: the whole list | slots: Druid 0: resistance x2, Druid 0: light, Druid 1: entangle, Druid 1: cure_light_wounds
to 2 shown: Hit Points: +6; Base Attack Bonus: 0 -> 1; Fortitude Save: 4 -> 5; Will Save: 5 -> 6; Skill Points: 5 available; Spells: Access higher-level divine spells
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #8dc4bd58
to 2 asked: class Druid; skills, 5 points: Climb +5
to 2 changed: classes: -Druid 1, +Druid 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -10/10, +16/16 | skills: +Climb 5 | points: -20 granted, +25 granted | slots: +Druid 0: open, +Druid 1: open
to 3 shown: Hit Points: +7; Base Attack Bonus: 1 -> 2; Reflex Save: 0 -> 1; Feat: Choose 1 new feat; Skill Points: 5 available; Spells: Access higher-level divine spells
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/54 #77d2c828; skills with their cost 42/42 #8dc4bd58
to 3 asked: class Druid; Select Level-Up Feat: Armor Proficiency (heavy); skills, 5 points: Climb +1, Concentration +2, Diplomacy +2
to 3 changed: classes: -Druid 2, +Druid 3 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -16/16, +23/23 | feats: +Armor Proficiency (heavy) | skills: -Climb 5, -Concentration 4, +Climb 6, +Concentration 6, +Diplomacy 2 | points: -25 granted, +30 granted | slots: +Druid 2: open x2
to 4 shown: Hit Points: +6; Base Attack Bonus: 2 -> 3; Fortitude Save: 5 -> 6; Will Save: 6 -> 7; Ability Score: +1 to one ability; Skill Points: 5 available; Spells: Access higher-level divine spells
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #cb13666c; skills with their cost 42/42 #8dc4bd58
to 4 asked: class Druid; ability Wisdom: 16 (+3) -> 17 (+3); skills, 5 points: Climb +1, Concentration +1, Diplomacy +3
to 4 changed: classes: -Druid 3, +Druid 4 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -23/23, +29/29 | scores: -Wis 16, +Wis 17 | skills: -Climb 6, -Concentration 6, -Diplomacy 2, +Climb 7, +Concentration 7, +Diplomacy 5 | points: -30 granted, +35 granted | slots: +Druid 0: open, +Druid 1: open, +Druid 2: open
to 5 shown: Hit Points: +7; Skill Points: 5 available; Spells: Access higher-level divine spells
to 5 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #8dc4bd58
to 5 asked: class Druid; skills, 5 points: Climb +1, Concentration +1, Diplomacy +3
to 5 changed: classes: -Druid 4, +Druid 5 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -29/29, +36/36 | skills: -Climb 7, -Concentration 7, -Diplomacy 5, +Climb 8, +Concentration 8, +Diplomacy 8 | points: -35 granted, +40 granted | known: +Druid 3: the whole list | slots: +Druid 3: open x2
to 6 shown: Hit Points: +6; Base Attack Bonus: 3 -> 4; Fortitude Save: 6 -> 7; Reflex Save: 1 -> 2; Will Save: 7 -> 8; Feat: Choose 1 new feat; Skill Points: 5 available; Spells: Access higher-level divine spells
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/55 #219ab1e6; skills with their cost 42/42 #8dc4bd58
to 6 asked: class Druid; Select Level-Up Feat: Blind-Fight; skills, 5 points: Climb +1, Concentration +1, Diplomacy +1, Handle Animal +2
to 6 changed: classes: -Druid 5, +Druid 6 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -36/36, +42/42 | feats: +Blind-Fight | skills: -Climb 8, -Concentration 8, -Diplomacy 8, -Handle Animal 4, +Climb 9, +Concentration 9, +Diplomacy 9, +Handle Animal 6 | points: -40 granted, +45 granted | slots: +Druid 2: open, +Druid 3: open
to 7 shown: Hit Points: +7; Base Attack Bonus: 4 -> 5; Skill Points: 5 available; Spells: Access higher-level divine spells
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #8dc4bd58
to 7 asked: class Druid; skills, 5 points: Climb +1, Concentration +1, Diplomacy +1, Handle Animal +2
to 7 changed: classes: -Druid 6, +Druid 7 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -42/42, +49/49 | skills: -Climb 9, -Concentration 9, -Diplomacy 9, -Handle Animal 6, +Climb 10, +Concentration 10, +Diplomacy 10, +Handle Animal 8 | points: -45 granted, +50 granted | known: +Druid 4: the whole list | slots: +Druid 0: open, +Druid 1: open, +Druid 4: open
to 8 shown: Hit Points: +6; Base Attack Bonus: 5 -> 6; Fortitude Save: 7 -> 8; Will Save: 8 -> 9; Ability Score: +1 to one ability; Skill Points: 5 available; Spells: Access higher-level divine spells
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #5d0a486b; skills with their cost 42/42 #8dc4bd58
to 8 asked: class Druid; ability Wisdom: 17 (+3) -> 18 (+4); skills, 5 points: Climb +1, Concentration +1, Diplomacy +1, Handle Animal +2
to 8 changed: classes: -Druid 7, +Druid 8 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -49/49, +55/55 | scores: -Wis 17, +Wis 18 | skills: -Climb 10, -Concentration 10, -Diplomacy 10, -Handle Animal 8, +Climb 11, +Concentration 11, +Diplomacy 11, +Handle Animal 10 | points: -50 granted, +55 granted | slots: +Druid 3: open, +Druid 4: open x2
== Fighter 1, Wizard from 2 on
start: classes: Fighter 1 | advancing: Fighter | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 13/13 | scores: Str 16, Dex 12, Con 16 (base 14), Int 10, Wis 10, Cha 11 (base 13) | feats: Power Attack, Weapon Focus (Longsword) | skills: Climb 4, Jump 4 | points: 8 granted, 0 open, Fighter pool 0
to 2 shown: Hit Points: +5; Will Save: 0 -> 2; Skill Points: 2 available; Spells: Learn wizard spell(s)
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #2e94f3f2; familiars 10/10 #8a403b9e; spells 1 42/42 #d3ba6682
to 2 asked: class Wizard; skills, 2 points: Appraise +2; wizard: Generalist; familiar: None; spells: alarm, animate_rope, burning_hands
to 2 changed: classes: +Wizard 1 | advancing: -Fighter, +Wizard | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -13/13, +18/18 | skills: +Appraise 2 | points: -8 granted, +10 granted, +Wizard pool 0 | known: +Wizard 0: the whole list, +Wizard 1: alarm, +Wizard 1: animate_rope, +Wizard 1: burning_hands | slots: +Wizard 0: open x3
to 3 shown: Hit Points: +6; Base Attack Bonus: 1 -> 2; Will Save: 2 -> 3; Feat: Choose 1 new feat; Skill Points: 2 available; Spells: Learn wizard spell(s)
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/56 #aed92ec8; skills with their cost 42/42 #2e94f3f2
to 3 asked: class Wizard; Select Level-Up Feat: Blind-Fight; skills, 2 points: Appraise +2
to 3 changed: classes: -Wizard 1, +Wizard 2 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -18/18, +24/24 | feats: +Blind-Fight | skills: -Appraise 2, +Appraise 4 | points: -10 granted, +12 granted | slots: +Wizard 0: open
to 4 shown: Hit Points: +5; Reflex Save: 1 -> 2; Ability Score: +1 to one ability; Skill Points: 2 available; Spells: Learn wizard spell(s)
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #7bf0771e; skills with their cost 42/42 #2e94f3f2; spells 0 19/0 #b736d6e8; spells 1 42/39 #dc5d7a38
to 4 asked: class Wizard; ability Intelligence: 10 (+0) -> 11 (+0); skills, 2 points: Appraise +2; spells: cause_fear, charm_person
to 4 changed: classes: -Wizard 2, +Wizard 3 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -24/24, +29/29 | scores: -Int 10, +Int 11 | skills: -Appraise 4, +Appraise 6 | points: -12 granted, +14 granted | known: +Wizard 1: cause_fear, +Wizard 1: charm_person | slots: +Wizard 1: cause_fear, +Wizard 1: charm_person
to 5 shown: Hit Points: +6; Base Attack Bonus: 2 -> 3; Will Save: 3 -> 4; Skill Points: 2 available; Spells: Learn wizard spell(s)
to 5 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #2e94f3f2; spells 0 19/0 #b736d6e8; spells 1 42/37 #89b722e8
to 5 asked: class Wizard; skills, 2 points: Appraise +2; spells: chill_touch, color_spray
to 5 changed: classes: -Wizard 3, +Wizard 4 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -29/29, +35/35 | skills: -Appraise 6, +Appraise 8 | points: -14 granted, +16 granted | known: +Wizard 1: chill_touch, +Wizard 1: color_spray | slots: +Wizard 1: chill_touch
to 6 shown: Hit Points: +5; Feats: Choose 2 new feats; Skill Points: 2 available; Spells: Learn wizard spell(s)
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/59 #3c44ebee; Select Wizard Bonus Feat 18/15 #3fd1f215; skills with their cost 42/42 #2e94f3f2; spells 0 19/0 #b736d6e8; spells 1 42/35 #89a7af54
to 6 asked: class Wizard; Select Level-Up Feat: Combat Casting; Select Wizard Bonus Feat: Empower Spell; skills, 2 points: Appraise +1, Concentration +1; spells: comprehend_languages, detect_secret_doors
to 6 changed: classes: -Wizard 4, +Wizard 5 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -35/35, +40/40 | feats: +Combat Casting, +Empower Spell | skills: -Appraise 8, +Appraise 9, +Concentration 1 | points: -16 granted, +18 granted | known: +Wizard 1: comprehend_languages, +Wizard 1: detect_secret_doors
to 7 shown: Hit Points: +6; Base Attack Bonus: 3 -> 4; Reflex Save: 2 -> 3; Will Save: 4 -> 5; Skill Points: 2 available; Spells: Learn wizard spell(s)
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #2e94f3f2; spells 0 19/0 #b736d6e8; spells 1 42/33 #adcb0d58
to 7 asked: class Wizard; skills, 2 points: Appraise +1, Concentration +1; spells: detect_undead, disguise_self
to 7 changed: classes: -Wizard 5, +Wizard 6 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -40/40, +46/46 | skills: -Appraise 9, -Concentration 1, +Appraise 10, +Concentration 2 | points: -18 granted, +20 granted | known: +Wizard 1: detect_undead, +Wizard 1: disguise_self
to 8 shown: Hit Points: +5; Ability Score: +1 to one ability; Skill Points: 2 available; Spells: Learn wizard spell(s)
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #41b6e439; skills with their cost 42/42 #2e94f3f2; spells 0 19/0 #b736d6e8; spells 1 42/31 #9af83cb0; spells 2 51/51 #a19c035d
to 8 asked: class Wizard; ability Intelligence: 11 (+0) -> 12 (+1); skills, 3 points: Appraise +1, Climb +1; spells: endure_elements, enlarge_person
to 8 changed: classes: -Wizard 6, +Wizard 7 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -46/46, +51/51 | scores: -Int 11, +Int 12 | skills: -Appraise 10, -Climb 4, +Appraise 11, +Climb 5 | points: -20 granted, +23 granted | known: +Wizard 1: endure_elements, +Wizard 1: enlarge_person | slots: +Wizard 1: endure_elements, +Wizard 1: enlarge_person, +Wizard 2: open x3
== Cleric 1, Wizard from 3 on, a specialist with a familiar
start: classes: Cleric 1 | advancing: Cleric | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 10/10 | scores: Str 14, Dex 10, Con 14, Int 10, Wis 16, Cha 12 | feats: Alertness, Scribe Scroll | skills: Concentration 4, Heal 4, Spellcraft 4 | points: 12 granted, 0 open, Cleric pool 0 | choices: domain Healing, domain Good, converts to Cure | known: Cleric 0: the whole list, Cleric 1: the whole list | slots: Cleric 0: cure_minor_wounds, Cleric 0: guidance, Cleric 0: light, Cleric 1: bless, Cleric 1: shield_of_faith, Cleric 1 domain: cure_light_wounds
to 2 shown: Hit Points: +6; Base Attack Bonus: 0 -> 1; Fortitude Save: 4 -> 5; Will Save: 5 -> 6; Skill Points: 3 available; Spells: Access higher-level divine spells
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #e615e6a9
to 2 asked: class Cleric; skills, 3 points: Concentration +1, Diplomacy +2
to 2 changed: classes: -Cleric 1, +Cleric 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -10/10, +16/16 | skills: -Concentration 4, +Concentration 5, +Diplomacy 2 | points: -12 granted, +15 granted | slots: +Cleric 0: open, +Cleric 1: open
to 3 shown: Hit Points: +5; Feat: Choose 1 new feat; Skill Points: 3 available; Spells: Learn wizard spell(s)
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/54 #7133e7e4; skills with their cost 42/42 #d9a98b12; schools 8/8 #78eeb925; prohibited 8/7 #2933d183; familiars 10/10 #8a403b9e; spells 1 32/32 #22091e9b
to 3 asked: class Wizard; Select Level-Up Feat: Blind-Fight; skills, 3 points: Appraise +3; wizard: School Abjuration, Prohibited Conjuration, Prohibited Divination; familiar: Toad; spells: alarm, animate_rope, burning_hands
to 3 changed: classes: +Wizard 1 | advancing: -Cleric, +Wizard | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -16/16, +24/24 | feats: +Blind-Fight | skills: +Appraise 3 | points: -15 granted, +18 granted, +Wizard pool 0 | choices: +school Abjuration without Conjuration and Divination, +familiar Toad | known: +Wizard 0: the whole list, +Wizard 1: alarm, +Wizard 1: animate_rope, +Wizard 1: burning_hands | slots: -Cleric 0: cure_minor_wounds, -Cleric 0: guidance, -Cleric 0: light, -Cleric 1: bless, -Cleric 1: shield_of_faith, -Cleric 1 domain: cure_light_wounds, +Cleric 0: open x3, +Cleric 1: open x2, +Cleric 1 domain: open, +Wizard 0: open x3, +Wizard 0 school: open
to 4 shown: Hit Points: +4; Base Attack Bonus: 1 -> 2; Ability Score: +1 to one ability; Skill Points: 3 available; Spells: Learn wizard spell(s)
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #96f795d1; skills with their cost 42/42 #d9a98b12; spells 0 15/0 #a5dad0ac; spells 1 32/29 #61a6d221
to 4 asked: class Wizard; ability Intelligence: 10 (+0) -> 11 (+0); skills, 3 points: Appraise +3; spells: cause_fear, charm_person
to 4 changed: classes: -Wizard 1, +Wizard 2 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -24/24, +28/28 | scores: -Int 10, +Int 11 | skills: -Appraise 3, +Appraise 6 | points: -18 granted, +21 granted | known: +Wizard 1: cause_fear, +Wizard 1: charm_person | slots: +Wizard 0: open, +Wizard 1: cause_fear, +Wizard 1: charm_person, +Wizard 1 school: open
to 5 shown: Hit Points: +5; Reflex Save: 0 -> 1; Skill Points: 3 available; Spells: Learn wizard spell(s)
to 5 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #d9a98b12; spells 0 15/0 #a5dad0ac; spells 1 32/27 #d53d4a71
to 5 asked: class Wizard; skills, 3 points: Appraise +2, Concentration +1; spells: chill_touch, color_spray
to 5 changed: classes: -Wizard 2, +Wizard 3 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -28/28, +33/33 | skills: -Appraise 6, -Concentration 5, +Appraise 8, +Concentration 6 | points: -21 granted, +24 granted | known: +Wizard 1: chill_touch, +Wizard 1: color_spray | slots: -Wizard 1 school: open, +Wizard 1 school: chill_touch
to 6 shown: Hit Points: +4; Base Attack Bonus: 2 -> 3; Feat: Choose 1 new feat; Skill Points: 3 available; Spells: Learn wizard spell(s)
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/55 #049cfd06; skills with their cost 42/42 #d9a98b12; spells 0 15/0 #a5dad0ac; spells 1 32/25 #72419f45
to 6 asked: class Wizard; Select Level-Up Feat: Combat Casting; skills, 3 points: Appraise +1, Concentration +2; spells: disguise_self, endure_elements
to 6 changed: classes: -Wizard 3, +Wizard 4 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -33/33, +37/37 | feats: +Combat Casting | skills: -Appraise 8, -Concentration 6, +Appraise 9, +Concentration 8 | points: -24 granted, +27 granted | known: +Wizard 1: disguise_self, +Wizard 1: endure_elements | slots: +Wizard 1: disguise_self
to 7 shown: Hit Points: +5; Feat: Choose 1 new feat; Skill Points: 3 available; Spells: Learn wizard spell(s)
to 7 offered: classes 11/11 #84e3abe1; Select Wizard Bonus Feat 18/14 #1030b06f; skills with their cost 42/42 #d9a98b12; spells 0 15/0 #a5dad0ac; spells 1 32/23 #398e1335
to 7 asked: class Wizard; Select Wizard Bonus Feat: Empower Spell; skills, 3 points: Appraise +1, Concentration +2; spells: enlarge_person, erase
to 7 changed: classes: -Wizard 4, +Wizard 5 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -37/37, +42/42 | feats: +Empower Spell | skills: -Appraise 9, -Concentration 8, +Appraise 10, +Concentration 10 | points: -27 granted, +30 granted | known: +Wizard 1: enlarge_person, +Wizard 1: erase
to 8 shown: Hit Points: +4; Base Attack Bonus: 3 -> 4; Reflex Save: 1 -> 2; Ability Score: +1 to one ability; Skill Points: 3 available; Spells: Learn wizard spell(s)
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #d2465bd6; skills with their cost 42/42 #d9a98b12; spells 0 15/0 #a5dad0ac; spells 1 32/21 #c4182649; spells 2 44/44 #b7c32acd
to 8 asked: class Wizard; ability Intelligence: 11 (+0) -> 12 (+1); skills, 4 points: Appraise +1, Concentration +1, Decipher Script +2; spells: expeditious_retreat, feather_fall
to 8 changed: classes: -Wizard 5, +Wizard 6 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -42/42, +46/46 | scores: -Int 11, +Int 12 | skills: -Appraise 10, -Concentration 10, +Appraise 11, +Concentration 11, +Decipher Script 2 | points: -30 granted, +34 granted | known: +Wizard 1: expeditious_retreat, +Wizard 1: feather_fall | slots: +Wizard 1: expeditious_retreat, +Wizard 2: open x3, +Wizard 2 school: open
== Fighter 1, Cleric from 2 on
start: classes: Fighter 1 | advancing: Fighter | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 13/13 | scores: Str 16, Dex 12, Con 16 (base 14), Int 10, Wis 10, Cha 11 (base 13) | feats: Power Attack, Weapon Focus (Longsword) | skills: Climb 4, Jump 4 | points: 8 granted, 0 open, Fighter pool 0
to 2 shown: Hit Points: +7; Will Save: 0 -> 2; Skill Points: 2 available; Spells: Access higher-level divine spells
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #db82e68b; domains 22/22 #cc79e401
to 2 asked: class Cleric; skills, 2 points: Climb +1; domains: Air, Animal
to 2 changed: classes: +Cleric 1 | advancing: -Fighter, +Cleric | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -13/13, +20/20 | skills: -Climb 4, +Climb 5 | points: -8 granted, +10 granted, +Cleric pool 0 | choices: +domain Air, +domain Animal, +converts to None | known: +Cleric 0: the whole list, +Cleric 1: the whole list | slots: +Cleric 0: create_water, +Cleric 0: cure_minor_wounds, +Cleric 0: guidance
to 3 shown: Hit Points: +8; Base Attack Bonus: 1 -> 2; Will Save: 2 -> 3; Feat: Choose 1 new feat; Skill Points: 2 available; Spells: Access higher-level divine spells
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/55 #60e3040e; skills with their cost 42/42 #db82e68b
to 3 asked: class Cleric; Select Level-Up Feat: Blind-Fight; skills, 2 points: Climb +1
to 3 changed: classes: -Cleric 1, +Cleric 2 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -20/20, +28/28 | feats: +Blind-Fight | skills: -Climb 5, +Climb 6 | points: -10 granted, +12 granted | slots: +Cleric 0: open
to 4 shown: Hit Points: +7; Base Attack Bonus: 2 -> 3; Reflex Save: 1 -> 2; Ability Score: +1 to one ability; Skill Points: 2 available; Spells: Access higher-level divine spells
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #7bf0771e; skills with their cost 42/42 #db82e68b
to 4 asked: class Cleric; ability Wisdom: 10 (+0) -> 11 (+0); skills, 2 points: Climb +1
to 4 changed: classes: -Cleric 2, +Cleric 3 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -28/28, +35/35 | scores: -Wis 10, +Wis 11 | skills: -Climb 6, +Climb 7 | points: -12 granted, +14 granted | known: +Cleric 2: the whole list | slots: +Cleric 1: open x2, +Cleric 1 domain: open
== Rogue 1, Monk from 2 on
start: classes: Rogue 1 | advancing: Rogue | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 6/6 | scores: Str 12, Dex 19 (base 17), Con 10 (base 12), Int 14, Wis 13, Cha 10 | feats: Improved Initiative | skills: Climb 4, Disable Device 4, Hide 4, Listen 4, Move Silently 4, Open Lock 4, Search 4, Sleight of Hand 4, Spot 4, Use Magic Device 4 | points: 40 granted, 0 open, Rogue pool 0
to 2 shown: Hit Points: +4; Fortitude Save: 0 -> 2; Will Save: 1 -> 3; Feat: Choose 1 new feat; Skill Points: 6 available
to 2 offered: classes 11/11 #84e3abe1; Select Monk Bonus Feat (Level 1) 2/2 #f85a105e; skills with their cost 42/42 #4303393e
to 2 asked: class Monk; Select Monk Bonus Feat (Level 1): Improved Grapple; skills, 6 points: Appraise +3
to 2 changed: classes: +Monk 1 | advancing: -Rogue, +Monk | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -6/6, +10/10 | feats: +Improved Grapple | skills: +Appraise 3 | points: -40 granted, +46 granted, +Monk pool 0
to 3 shown: Hit Points: +5; Base Attack Bonus: 0 -> 1; Fortitude Save: 2 -> 3; Will Save: 3 -> 4; Feats: Choose 2 new feats; Skill Points: 6 available
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/56 #1d8c9110; Select Monk Bonus Feat (Level 2) 2/2 #706d6778; skills with their cost 42/42 #4303393e
to 3 asked: class Monk; Select Level-Up Feat: Armor Proficiency (medium); Select Monk Bonus Feat (Level 2): Combat Reflexes; skills, 6 points: Appraise +3
to 3 changed: classes: -Monk 1, +Monk 2 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -10/10, +15/15 | feats: +Armor Proficiency (medium), +Combat Reflexes | skills: -Appraise 3, +Appraise 6 | points: -46 granted, +52 granted
to 4 shown: Hit Points: +4; Base Attack Bonus: 1 -> 2; Ability Score: +1 to one ability; Skill Points: 6 available
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #a748e906; skills with their cost 42/42 #4303393e
to 4 asked: class Monk; ability Wisdom: 13 (+1) -> 14 (+2); skills, 6 points: Appraise +1, Balance +4
to 4 changed: classes: -Monk 2, +Monk 3 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -15/15, +19/19 | scores: -Wis 13, +Wis 14 | skills: -Appraise 6, +Appraise 7, +Balance 4 | points: -52 granted, +58 granted
to 5 shown: Hit Points: +5; Base Attack Bonus: 2 -> 3; Fortitude Save: 3 -> 4; Will Save: 5 -> 6; Skill Points: 6 available
to 5 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #4303393e
to 5 asked: class Monk; skills, 6 points: Appraise +1, Balance +4
to 5 changed: classes: -Monk 3, +Monk 4 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -19/19, +24/24 | skills: -Appraise 7, -Balance 4, +Appraise 8, +Balance 8 | points: -58 granted, +64 granted
to 6 shown: Hit Points: +4; Feat: Choose 1 new feat; Skill Points: 6 available
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/55 #6932f8a2; skills with their cost 42/42 #4303393e
to 6 asked: class Monk; Select Level-Up Feat: Armor Proficiency (heavy); skills, 6 points: Appraise +1, Balance +1, Bluff +1, Climb +1
to 6 changed: classes: -Monk 4, +Monk 5 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -24/24, +28/28 | feats: +Armor Proficiency (heavy) | skills: -Appraise 8, -Balance 8, -Climb 4, +Appraise 9, +Balance 9, +Bluff 1, +Climb 5 | points: -64 granted, +70 granted
to 7 shown: Hit Points: +5; Base Attack Bonus: 3 -> 4; Fortitude Save: 4 -> 5; Will Save: 6 -> 7; Feat: Choose 1 new feat; Skill Points: 6 available
to 7 offered: classes 11/11 #84e3abe1; Select Monk Bonus Feat (Level 6) 2/2 #57a4e65a; skills with their cost 42/42 #4303393e
to 7 asked: class Monk; Select Monk Bonus Feat (Level 6): Improved Disarm; skills, 6 points: Appraise +1, Balance +1, Bluff +1, Climb +1
to 7 changed: classes: -Monk 5, +Monk 6 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -28/28, +33/33 | feats: +Improved Disarm | skills: -Appraise 9, -Balance 9, -Bluff 1, -Climb 5, +Appraise 10, +Balance 10, +Bluff 2, +Climb 6 | points: -70 granted, +76 granted
== Sorcerer 1, Bard from 2 on, the skill points of 2 saved
start: classes: Sorcerer 1 | advancing: Sorcerer | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 8/8 | scores: Str 8, Dex 14, Con 12, Int 10, Wis 13, Cha 17 | feats: Combat Casting, Toughness | skills: Concentration 4, Knowledge (Arcana) 4, Spellcraft 4 | points: 12 granted, 0 open, Sorcerer pool 0 | known: Sorcerer 0: daze, Sorcerer 0: ghost_sound, Sorcerer 0: light, Sorcerer 0: ray_of_frost, Sorcerer 1: magic_missile, Sorcerer 1: sleep | slots: Sorcerer 0: 5/5, Sorcerer 1: 4/4
to 2 shown: Hit Points: +4; Reflex Save: 2 -> 4; Skill Points: 7 available; Spells: Review spell progression
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #6d019abc; spells 0 14/14 #2a7178a3
to 2 asked: class Bard; skills, 7 points: , 7 left; spells: dancing_lights, daze, detect_magic, ghost_sound
to 2 changed: classes: +Bard 1 | advancing: -Sorcerer, +Bard | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -8/8, +12/12 | points: -12 granted, +19 granted, +Bard pool 7 | known: +Bard 0: dancing_lights, +Bard 0: daze, +Bard 0: detect_magic, +Bard 0: ghost_sound | slots: +Bard 0: 2/2
to 3 shown: Hit Points: +5; Base Attack Bonus: 0 -> 1; Reflex Save: 4 -> 5; Feat: Choose 1 new feat; Skill Points: 7 (new) + 7 (Bard pool) = 14 available; Spells: Review spell progression
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/55 #05529ba6; skills with their cost 42/42 #6d019abc; spells 0 14/10 #0ce6d3c7; spells 1 19/19 #3f2d1c35
to 3 asked: class Bard; Select Level-Up Feat: Armor Proficiency (medium); skills, 14 points: Appraise +6, Balance +6, Bluff +2; spells: know_direction, alarm, animate_rope
to 3 changed: classes: -Bard 1, +Bard 2 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -12/12, +17/17 | feats: +Armor Proficiency (medium) | skills: +Appraise 6, +Balance 6, +Bluff 2 | points: -19 granted, -Bard pool 7, +26 granted, +Bard pool 0 | known: +Bard 0: know_direction, +Bard 1: alarm, +Bard 1: animate_rope | slots: -Bard 0: 2/2, +Bard 0: 3/3, +Bard 1: 1/1
to 4 shown: Hit Points: +4; Base Attack Bonus: 1 -> 2; Fortitude Save: 1 -> 2; Ability Score: +1 to one ability; Skill Points: 7 available; Spells: Review spell progression
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #8178e285; skills with their cost 42/42 #6d019abc; spells 0 14/9 #6b85c99d; spells 1 19/17 #dff57951
to 4 asked: class Bard; ability Charisma: 17 (+3) -> 18 (+4); skills, 7 points: Appraise +1, Balance +1, Bluff +5; spells: light, charm_person
to 4 changed: classes: -Bard 2, +Bard 3 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -17/17, +21/21 | scores: -Cha 17, +Cha 18 | skills: -Appraise 6, -Balance 6, -Bluff 2, +Appraise 7, +Balance 7, +Bluff 7 | points: -26 granted, +33 granted | known: +Bard 0: light, +Bard 1: charm_person | slots: -Bard 1: 1/1, +Bard 1: 2/2
== Ranger 1, 2 levels at once
start: classes: Ranger 1 | advancing: Ranger | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 9/9 | scores: Str 14, Dex 16, Con 12, Int 10, Wis 14, Cha 10 | feats: Point Blank Shot, Precise Shot, Track | skills: Climb 4, Hide 4, Knowledge (Nature) 4, Listen 4, Move Silently 4, Spot 4, Survival 4 | points: 28 granted, 0 open, Ranger pool 0 | choices: favored Magical Beast +2
to 2 shown: Hit Points: +5; Base Attack Bonus: 1 -> 2; Fortitude Save: 3 -> 4; Reflex Save: 5 -> 6; Skill Points: 7 available; Spells: Review spell progression
to 2 offered: classes 11/11 #84e3abe1; style 2/2 #cd134677; skills with their cost 42/42 #53ddf59d
to 2 asked: class Ranger; ranger: style archery; skills, 7 points: Climb +2, Concentration +5
to 2 changed: classes: -Ranger 1, +Ranger 2 | level: -1 (1 HD, 0 pending), +3 (2 HD, 1 pending) | hp: -9/9, +14/14 | skills: -Climb 4, +Climb 6, +Concentration 5 | points: -28 granted, +35 granted | choices: +style Archery
to 3 shown: Hit Points: +6; Base Attack Bonus: 2 -> 3; Will Save: 2 -> 3; Feat: Choose 1 new feat; Skill Points: 7 available; Spells: Review spell progression
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/56 #733891bc; skills with their cost 42/41 #8f204c37
to 3 asked: class Ranger; Select Level-Up Feat: Armor Proficiency (medium); skills, 7 points: Concentration +1, Handle Animal +6
to 3 changed: classes: -Ranger 2, +Ranger 3 | level: -3 (2 HD, 1 pending), +3 (3 HD, 0 pending) | hp: -14/14, +20/20 | feats: +Armor Proficiency (medium), +Endurance | skills: -Concentration 5, +Concentration 6, +Handle Animal 6 | points: -35 granted, +42 granted
== Wizard 1, the last spells
start: classes: Wizard 1 | advancing: Wizard | level: 1 (1 HD, 0 pending) | xp: 0 | hp: 7/7 | scores: Str 8, Dex 16 (base 14), Con 10 (base 12), Int 17, Wis 13, Cha 10 | feats: Scribe Scroll, Toughness | skills: Concentration 4, Decipher Script 4, Knowledge (Arcana) 4, Knowledge (Dungeoneering) 4, Spellcraft 4 | points: 20 granted, 0 open, Wizard pool 0 | known: Wizard 0: the whole list, Wizard 1: cause_fear, Wizard 1: charm_person, Wizard 1: color_spray, Wizard 1: magic_missile, Wizard 1: sleep, Wizard 1: summon_monster_1 | slots: Wizard 0: daze, Wizard 0: ray_of_frost, Wizard 0: acid_splash, Wizard 1: sleep, Wizard 1: color_spray
to 2 shown: Hit Points: +2; Base Attack Bonus: 0 -> 1; Will Save: 3 -> 4; Skill Points: 5 available; Spells: Learn wizard spell(s)
to 2 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/36 #12f6a8a2
to 2 asked: class Wizard; skills, 5 points: Appraise +5; spells: ventriloquism, unseen_servant
to 2 changed: classes: -Wizard 1, +Wizard 2 | level: -1 (1 HD, 0 pending), +2 (2 HD, 0 pending) | hp: -7/7, +9/9 | skills: +Appraise 5 | points: -20 granted, +25 granted | known: +Wizard 1: unseen_servant, +Wizard 1: ventriloquism | slots: +Wizard 0: open, +Wizard 1: ventriloquism
to 3 shown: Hit Points: +3; Fortitude Save: 0 -> 1; Reflex Save: 3 -> 4; Feat: Choose 1 new feat; Skill Points: 5 available; Spells: Learn wizard spell(s)
to 3 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/60 #97466570; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/34 #9e815956; spells 2 51/51 #a19c035d
to 3 asked: class Wizard; Select Level-Up Feat: Armor Proficiency (light); skills, 5 points: Appraise +1, Concentration +2, Decipher Script +2; spells: whispering_wind, web
to 3 changed: classes: -Wizard 2, +Wizard 3 | level: -2 (2 HD, 0 pending), +3 (3 HD, 0 pending) | hp: -9/9, +12/12 | feats: +Armor Proficiency (light) | skills: -Appraise 5, -Concentration 4, -Decipher Script 4, +Appraise 6, +Concentration 6, +Decipher Script 6 | points: -25 granted, +30 granted | known: +Wizard 2: web, +Wizard 2: whispering_wind | slots: +Wizard 2: whispering_wind, +Wizard 2: web
to 4 shown: Hit Points: +2; Base Attack Bonus: 1 -> 2; Will Save: 4 -> 5; Ability Score: +1 to one ability; Skill Points: 5 available; Spells: Learn wizard spell(s)
to 4 offered: classes 11/11 #84e3abe1; abilities 6/6 #4fcfb5f5; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/34 #9e815956; spells 2 51/49 #49ef8951
to 4 asked: class Wizard; ability Intelligence: 17 (+3) -> 18 (+4); skills, 6 points: Appraise +1, Concentration +1, Decipher Script +1, Diplomacy +3; spells: touch_of_idiocy, tashas_hideous_laughter
to 4 changed: classes: -Wizard 3, +Wizard 4 | level: -3 (3 HD, 0 pending), +4 (4 HD, 0 pending) | hp: -12/12, +14/14 | scores: -Int 17, +Int 18 | skills: -Appraise 6, -Concentration 6, -Decipher Script 6, +Appraise 7, +Concentration 7, +Decipher Script 7, +Diplomacy 3 | points: -30 granted, +36 granted | known: +Wizard 2: tashas_hideous_laughter, +Wizard 2: touch_of_idiocy | slots: +Wizard 1: open, +Wizard 2: touch_of_idiocy
to 5 shown: Hit Points: +3; Feat: Choose 1 new feat; Skill Points: 6 available; Spells: Learn wizard spell(s)
to 5 offered: classes 11/11 #84e3abe1; Select Wizard Bonus Feat 18/14 #1030b06f; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/34 #9e815956; spells 2 51/47 #13885c81; spells 3 32/32 #0f1cdc7c
to 5 asked: class Wizard; Select Wizard Bonus Feat: Empower Spell; skills, 6 points: Appraise +1, Concentration +1, Decipher Script +1, Diplomacy +3; spells: wind_wall, vampiric_touch
to 5 changed: classes: -Wizard 4, +Wizard 5 | level: -4 (4 HD, 0 pending), +5 (5 HD, 0 pending) | hp: -14/14, +17/17 | feats: +Empower Spell | skills: -Appraise 7, -Concentration 7, -Decipher Script 7, -Diplomacy 3, +Appraise 8, +Concentration 8, +Decipher Script 8, +Diplomacy 6 | points: -36 granted, +42 granted | known: +Wizard 3: vampiric_touch, +Wizard 3: wind_wall | slots: +Wizard 3: wind_wall, +Wizard 3: vampiric_touch
to 6 shown: Hit Points: +2; Base Attack Bonus: 2 -> 3; Fortitude Save: 1 -> 2; Reflex Save: 4 -> 5; Will Save: 5 -> 6; Feat: Choose 1 new feat; Skill Points: 6 available; Spells: Learn wizard spell(s)
to 6 offered: classes 11/11 #84e3abe1; Select Level-Up Feat 110/61 #83e30f5e; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/34 #9e815956; spells 2 51/47 #13885c81; spells 3 32/30 #3f59771c
to 6 asked: class Wizard; Select Level-Up Feat: Armor Proficiency (medium); skills, 6 points: Appraise +1, Concentration +1, Decipher Script +1, Diplomacy +3; spells: summon_monster_3, suggestion
to 6 changed: classes: -Wizard 5, +Wizard 6 | level: -5 (5 HD, 0 pending), +6 (6 HD, 0 pending) | hp: -17/17, +19/19 | feats: +Armor Proficiency (medium) | skills: -Appraise 8, -Concentration 8, -Decipher Script 8, -Diplomacy 6, +Appraise 9, +Concentration 9, +Decipher Script 9, +Diplomacy 9 | points: -42 granted, +48 granted | known: +Wizard 3: suggestion, +Wizard 3: summon_monster_3 | slots: +Wizard 2: open, +Wizard 3: summon_monster_3
to 7 shown: Hit Points: +3; Skill Points: 6 available; Spells: Learn wizard spell(s)
to 7 offered: classes 11/11 #84e3abe1; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/34 #9e815956; spells 2 51/47 #13885c81; spells 3 32/28 #af5effcc; spells 4 26/26 #36a9bcaa
to 7 asked: class Wizard; skills, 6 points: Appraise +1, Concentration +1, Decipher Script +1, Diplomacy +1, Knowledge (Arcana) +2; spells: wall_of_ice, wall_of_fire
to 7 changed: classes: -Wizard 6, +Wizard 7 | level: -6 (6 HD, 0 pending), +7 (7 HD, 0 pending) | hp: -19/19, +22/22 | skills: -Appraise 9, -Concentration 9, -Decipher Script 9, -Diplomacy 9, -Knowledge (Arcana) 4, +Appraise 10, +Concentration 10, +Decipher Script 10, +Diplomacy 10, +Knowledge (Arcana) 6 | points: -48 granted, +54 granted | known: +Wizard 4: wall_of_fire, +Wizard 4: wall_of_ice | slots: +Wizard 1: open, +Wizard 4: wall_of_ice, +Wizard 4: wall_of_fire
to 8 shown: Hit Points: +2; Base Attack Bonus: 3 -> 4; Will Save: 6 -> 7; Ability Score: +1 to one ability; Skill Points: 6 available; Spells: Learn wizard spell(s)
to 8 offered: classes 11/11 #84e3abe1; abilities 6/6 #e340ae64; skills with their cost 42/42 #8c03274e; spells 0 19/0 #b736d6e8; spells 1 42/34 #9e815956; spells 2 51/47 #13885c81; spells 3 32/28 #af5effcc; spells 4 26/24 #3a9655da
to 8 asked: class Wizard; ability Intelligence: 18 (+4) -> 19 (+4); skills, 6 points: Appraise +1, Concentration +1, Decipher Script +1, Diplomacy +1, Knowledge (Arcana) +2; spells: summon_monster_4, stoneskin
to 8 changed: classes: -Wizard 7, +Wizard 8 | level: -7 (7 HD, 0 pending), +8 (8 HD, 0 pending) | hp: -22/22, +24/24 | scores: -Int 18, +Int 19 | skills: -Appraise 10, -Concentration 10, -Decipher Script 10, -Diplomacy 10, -Knowledge (Arcana) 6, +Appraise 11, +Concentration 11, +Decipher Script 11, +Diplomacy 11, +Knowledge (Arcana) 8 | points: -54 granted, +60 granted | known: +Wizard 4: stoneskin, +Wizard 4: summon_monster_4 | slots: +Wizard 3: open, +Wizard 4: summon_monster_4
";
}
}
#endif
