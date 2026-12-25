#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using DND35.AI.Knowledge;
using DND35.AI.Valuation;
using Tests.Scenarios;
using Tests.Utilities;
using UnityEngine;

namespace Tests.AI
{
/// <summary>
/// Batch 17 step 13b (docs/designs/fair_sight_batch17.md "Nets", 2): the truth probe.
/// <list type="bullet">
/// <item>Whose read a call stack is: the provider's (answered), the innermost AI code's, or nobody's; a question with no observer.</item>
/// <item>Live: only reads of a foe, inside a decision, while the probe is on; each hooked getter with its kind; the place names
/// the reading line's file, method and the function it called; the legal set is told apart; asking as the observer is answered.</item>
/// <item>The harness option probe=on.</item>
/// </list>
/// Either mode.
/// </summary>
public static class TruthProbeTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== TRUTH PROBE TESTS (batch 17 step 13b) ======");
        TestClassify();
        TestOption();
        var made = new List<CharacterController>();
        try
        {
            AiDecisionTimer.OverrideEnabled(true);
            AiDecisionTimer.Reset();
            TruthProbe.AiFileForTest = "Tests/AI/TruthProbeTests.cs";
            TestLive(made);
        }
        finally
        {
            TruthProbe.Start(); // drops what the test recorded
            TruthProbe.Stop();
            TruthProbe.AiFileForTest = null;
            AiDecisionTimer.OverrideEnabled(null);
            AiDecisionTimer.Reset();
            TestHelpers.DestroyCharacters(made.ToArray());
        }
        Debug.Log($"====== Truth Probe Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = null)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}" + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }

    private static string Verdict(bool byNobody, params string[] files)
        => TruthProbe.Classify(files, byNobody, out int at) + " " + at;

    private static void TestClassify()
    {
        const string stats = "Character/Stats/CharacterStats.cs", threat = "Combat/Core/ThreatSystem.cs", service = "AI/Knowledge/KnowledgeService.cs",
            numbers = "AI/Knowledge/SubjectNumbers.cs", facts = "AI/Knowledge/KnowledgeFacts.cs", target = "AI/Valuation/TargetNumbers.cs",
            attack = "AI/Valuation/AttackValue.cs", spell = "AI/Valuation/SpellValue.cs", ai = "Services/AIService.cs";
        Assert(Verdict(false, stats, ai) == "PastProvider 1" && Verdict(false, stats, threat, "", spell, ai) == "PastProvider 3"
               && Verdict(false, stats, "Combat/Behaviors/FlightRules.cs") == "PastProvider 1",
            "a read belongs to the innermost AI code, straight or through a rule");
        Assert(Verdict(false, stats, numbers, target, spell, ai) == "Answered -1" && Verdict(false, stats, threat, numbers, target, spell) == "Answered -1"
               && Verdict(false, stats, service, ai) == "Answered -1",
            "a read under the provider answers a question, through a rule too");
        Assert(Verdict(false, stats, facts, ai) == "PastProvider 2" && Verdict(false, stats, facts, service, ai) == "Answered -1",
            "a fact function called past the provider belongs to its caller");
        Assert(Verdict(true, service, target, spell, ai) == "PastProvider 2" && Verdict(true, service, attack, attack, threat, ai) == "PastProvider 4"
               && Verdict(true, service, attack, threat, numbers, target, spell) == "Answered -1" && Verdict(true, service, attack, service, spell) == "Answered -1",
            "a question with no observer belongs to the code that left it out, unless the provider asks it on the way to an answer");
        Assert(Verdict(false, stats, threat, "_Core/GameManager.cs") == "NoAiCode -1" && Verdict(false) == "NoAiCode -1" && Verdict(true) == "NoAiCode -1",
            "a stack without AI code is nobody's");
    }

    private static void TestOption()
    {
        RunOptions on = RunOptions.Parse("probe=on;aiSpeed=2", out string e1);
        RunOptions none = RunOptions.Parse("", out string e2);
        RunOptions bad = RunOptions.Parse("probe=maybe", out string e3);
        Assert(e1 == null && on.Probe && on.ToString().EndsWith(";probe=on") && e2 == null && !none.Probe && !none.ToString().Contains("probe")
               && bad == null && e3 != null, "probe=on is a run option, off by default", on + " / " + none + " / " + e3);
    }

    private static int ReadHitPoints(CharacterController c) => c.Stats.CurrentHP;

    private static void TestLive(List<CharacterController> made)
    {
        CharacterController npc = TestHelpers.CreateCharacter(name: "TP Decider", level: 3, str: 14, bab: 3);
        CharacterController foe = TestHelpers.CreateCharacter(name: "TP Foe", level: 3, str: 14, bab: 3);
        CharacterController ally = TestHelpers.CreateCharacter(name: "TP Ally", level: 3, str: 14, bab: 3);
        made.AddRange(new[] { npc, foe, ally });
        npc.SetTeam(CharacterTeam.Enemy);
        ally.SetTeam(CharacterTeam.Enemy);
        foe.SetTeam(CharacterTeam.Player);

        TruthProbe.Start();
        ReadHitPoints(foe);
        int outside = TruthProbe.Sites().Count;
        using (AiDecisionTimer.Open(AiTimeBucket.Target, npc))
        {
            ReadHitPoints(npc);
            ReadHitPoints(ally);
        }
        Assert(outside == 0 && TruthProbe.Sites().Count == 0 && TruthProbe.Answered == 0 && TruthProbe.Unplaced == 0,
            "a read outside a decision, of the decider itself or of an ally is no finding");

        using (AiDecisionTimer.Open(AiTimeBucket.Target, npc))
        {
            ReadHitPoints(foe);
            ReadHitPoints(foe);
        }
        List<TruthProbe.Site> sites = TruthProbe.Sites();
        TruthProbe.Site s = sites.FirstOrDefault();
        Assert(sites.Count == 1 && s.Reads == 2 && s.Kind == TruthKind.HitPoints && s.File == "Tests/AI/TruthProbeTests.cs" && s.Method == "ReadHitPoints"
               && s.Via == "CharacterStats.CurrentHP" && s.Line > 0 && !s.LegalSet,
            "two reads of a foe's hit points at one line are one place, named by file, line, method and getter", TruthProbe.Tsv());
        Assert(TruthProbe.Tsv().StartsWith("#file\tline\tmethod\tkind\tvia\tlegalSet\treads\n") && TruthProbe.Tsv().Contains("\tCharacterStats.CurrentHP\t0\t2\n"),
            "the report is one line for each place", TruthProbe.Tsv());

        TruthProbe.Start();
        using (AiDecisionTimer.Open(AiTimeBucket.LegalSet, npc))
        {
            CharacterStats st = foe.Stats;
            int sum = st.ArmorClass + st.TouchArmorClass + st.WillSave + st.BaseAttackBonus + (st.HasFeat("Dodge") ? 1 : 0) + (st.IsWizard ? 1 : 0)
                + (st.TryGetTypedImmunity(new HashSet<DamageType> { DamageType.Fire }, out _) ? 1 : 0) + npc.GetMinimumDistanceToTarget(foe)
                + VerticalGeometry.AnchorDistanceSquares(foe, npc);
        }
        var kinds = new HashSet<TruthKind>(TruthProbe.Sites().Select(x => x.Kind));
        Assert(kinds.SetEquals(new[] { TruthKind.ArmorClass, TruthKind.Save, TruthKind.Attack, TruthKind.Feat, TruthKind.Class, TruthKind.Defense, TruthKind.Place })
               && TruthProbe.Sites().TrueForAll(x => x.LegalSet) && TruthProbe.Sites().Exists(x => x.Via == "CharacterStats.IsWizard" && x.Kind == TruthKind.Class),
            "armor class, saves, attack, feats, class, defenses and distances are seen, and the legal set's reads are told apart", TruthProbe.Tsv());

        TruthProbe.Start();
        using (AiDecisionTimer.Open(AiTimeBucket.Spell, npc))
        {
            float v = TargetNumbers.ArmorClassOf(npc, foe) + AttackValue.ExpectedSingleAttackDamage(foe, 15, npc, npc) + TargetNumbers.AoOHitChance(npc, foe, npc)
                + TargetNumbers.ExpectedAoODamage(npc, foe, npc);
        }
        Assert(TruthProbe.Sites().Count == 0 && TruthProbe.Answered > 0, "numbers asked as the decider are answered questions, the opportunity attack's rule behind them too", TruthProbe.Tsv());
        using (AiDecisionTimer.Open(AiTimeBucket.Spell, npc))
        {
            float v = AttackValue.ExpectedSingleAttackDamage(foe, 15, npc) + KnowledgeService.Numbers(null, foe).ArmorClass;
        }
        Assert(TruthProbe.Sites().Count == 2 && TruthProbe.Sites().TrueForAll(x => x.Kind == TruthKind.NoObserver && x.Method == "TestLive"),
            "a question with no observer is a finding, at the line that left it out", TruthProbe.Tsv());

        TruthProbe.Start();
        TruthProbe.AiFileForTest = null; // this file is no AI code now, as a rules partial's choice (batch 17 step 15)
        using (AiDecisionTimer.Open(AiTimeBucket.Target, npc))
            ReadHitPoints(foe);
        long unplaced = TruthProbe.Unplaced;
        using (AiDecision.Open(AiTimeBucket.Target, npc))
            ReadHitPoints(foe);
        TruthProbe.AiFileForTest = "Tests/AI/TruthProbeTests.cs";
        sites = TruthProbe.Sites();
        Assert(unplaced == 1 && TruthProbe.Unplaced == 1 && sites.Count == 1 && sites[0].File == "Tests/AI/TruthProbeTests.cs" && sites[0].Method == "ReadHitPoints",
            "without AI code on the stack, the read belongs to the file that opened the decision", TruthProbe.Tsv() + TruthProbe.Unplaced);

        TruthProbe.Stop();
        long before = TruthProbe.Sites().Sum(x => x.Reads);
        using (AiDecisionTimer.Open(AiTimeBucket.Target, npc))
            ReadHitPoints(foe);
        Assert(!TruthProbe.On && TruthProbe.Sites().Sum(x => x.Reads) == before, "off, it records nothing and keeps the last record");
    }
}
}
#endif
