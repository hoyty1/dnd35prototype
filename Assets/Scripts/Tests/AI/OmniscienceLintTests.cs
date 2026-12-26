#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Tests.AI
{
/// <summary>
/// Batch 14 step 3 (docs/designs/personalities_batch14.md "New facts"; design section 8, the omniscience lint): the
/// personality and valuation code reads other creatures only through the knowledge facade (ITargetView), so batch 17 can
/// add a provider that gates facts by perception and the considerations never notice. The strict lint fails when a file
/// under Assets/Scripts/AI/Personality or Assets/Scripts/AI/Valuation dereferences a target or a view's Subject into
/// .Stats, .GridPosition, .HasCondition or an .Is* member (a target is an identifier named subject, target*, *target,
/// foe*, enemy*, enemies, victim* or candidate*, or an element of one), and when it reads a view's .Subject at all,
/// except its .name (for a trace row) and a null comparison: an alias such as <c>var s = view.Subject;</c> is flagged
/// where it is made. The creature's own state goes through names that hold the observer (self, me, observer, npc,
/// actor) and view.Observer; a new identifier that holds a target must match the target pattern above (TargetName), or
/// the lint cannot see it. It skips SelfFacts.cs (the creature's own state) and TargetNumbers.cs (the way to the
/// provider's numbers; since TargetName matches the class name, a TargetNumbers member named Stats, GridPosition,
/// HasCondition or Is* is flagged in every caller), and ignores comments and strings.
/// <para>Batch 17 step 13 adds the counted lint (docs/designs/fair_sight_batch17.md "Nets", 1): every AI choice, in all of AI/,
/// AIService, the compelled turns (Combat/Behaviors) and the methods of the rules partials that hold AI choices
/// (<see cref="ChoiceMethods"/>, the plan's F4), with one table for each kind of read that should go through
/// KnowledgeService: <see cref="NumberReads"/>, <see cref="PositionReads"/>, <see cref="ClassReads"/>,
/// <see cref="NullObservers"/> and <see cref="EveryoneReads"/> (step 17). The tables hold the counts of the day the lint was widened and may only fall: a file over its
/// count fails (ask the provider), and one under it fails too, so the count is lowered with the code and cannot hide a new
/// read. <see cref="Census"/> prints the tables as they should read now. A fifth check finds reads of the fair-information
/// setting anywhere in the game code (<see cref="MayReadSetting"/>).</para>
/// <para>What the counted lint takes for another creature: every receiver whose name does not say it is the chooser
/// (<see cref="ChooserNames"/>; in a method of a rules partial, its first CharacterController parameter too; a <c>caster</c> in
/// Combat/Behaviors is the charmer or the source of the confusion, not the chooser, and counts). So an
/// <c>attacker</c> counts even where it is the chooser (it is a foe elsewhere: AI-092, whose reads step 13b sent through
/// the attacker's numbers), and an ally counts, because where an
/// unseen ally stands is not known either. It is a ratchet on these textual forms, not a full guarantee. It does not see: a
/// read through a CharacterStats local (making the local is counted once), another getter of the creature than those in
/// <see cref="CreatureRead"/>, a condition or a sign that is seen anyway
/// (<see cref="SeenOrNamed"/>, HasCondition, IsUnconscious), a call that measures to a creature's true place
/// (GetMinimumDistanceToTarget, a flanking or threat test), or a foe held in a variable with a chooser's name. The
/// strict lint above still holds AI/Personality and AI/Valuation to none for a target.</para>
/// The matchers are checked on sample lines first. Either mode (reads the source files).
/// </summary>
public static class OmniscienceLintTests
{
    private static int _passed;
    private static int _failed;

    private static readonly string[] Folders = { "Scripts/AI/Personality", "Scripts/AI/Valuation" };
    private static readonly HashSet<string> Skipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "SelfFacts.cs", "TargetNumbers.cs" };

    private const string Members = @"(?:Stats|GridPosition|HasCondition|Is[A-Z]\w*)\b";
    private static readonly Regex Dereference = new Regex(@"\b(?<id>[A-Za-z_]\w*)\s*(?:\[[^\]]*\])?\s*\??\.\s*" + Members, RegexOptions.Compiled);
    private static readonly Regex TargetName = new Regex(@"^(?:subject|target\w*|\w*target|foe\w*|enemy\w*|enemies|victim\w*|candidate\w*)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>A read of a view's Subject other than its .name or a null comparison (the truth behind the facade).</summary>
    private static readonly Regex SubjectRead = new Regex(@"\??\.\s*Subject\b(?!\s*(?:\??\.\s*name\b|[!=]=\s*null\b))", RegexOptions.Compiled);

    private static readonly Regex Comments = new Regex(@"//[^\n]*|/\*.*?\*/", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Strings = new Regex(@"@""(?:[^""]|"""")*""|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])'", RegexOptions.Compiled);

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== OMNISCIENCE LINT TESTS (batch 14 step 3) ======");

        TestMatcher();
        TestFolders();
        TestCountedMatchers();
        TestCountedReads();
        TestSettingReads();

        Debug.Log($"====== Omniscience Lint Results: {_passed} passed, {_failed} failed ======");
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

    /// <summary>The forbidden reads in <paramref name="source"/>, as "line N: text".</summary>
    public static List<string> Violations(string source)
    {
        var found = new List<string>();
        if (string.IsNullOrEmpty(source))
            return found;
        // Blank comments and strings but keep the line breaks, so line numbers stay true.
        string code = Comments.Replace(source, m => Regex.Replace(m.Value, @"[^\n]", " "));
        code = Strings.Replace(code, m => new string(' ', m.Value.Length));
        string[] lines = code.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            foreach (Match m in Dereference.Matches(lines[i]))
                if (TargetName.IsMatch(m.Groups["id"].Value))
                    found.Add("line " + (i + 1) + ": " + m.Value.Trim());
            foreach (Match m in SubjectRead.Matches(lines[i]))
                found.Add("line " + (i + 1) + ": a Subject read (" + lines[i].Trim() + ")");
        }
        return found;
    }

    private static void TestMatcher()
    {
        var bad = new[]
        {
            "int hp = target.Stats.CurrentHP;",
            "bool d = view.Subject.IsDead;",
            "var p = foe?.GridPosition;",
            "if (enemies[i].HasCondition(CombatConditionType.Prone)) {}",
            "float ac = bestTarget.Stats.ArmorClass;",
            "bool c = candidate . IsUnconscious;",
            "var s = view.Subject; int hp = s.Stats.CurrentHP;",
            "CharacterController c = view.Subject;",
            "int team = (int)view.Subject.Team;",
            "var size = view?.Subject.GetCurrentSizeCategory();",
            "Foo(view.Subject);"
        };
        var good = new[]
        {
            "FactValue f = view.Get(FactKey.Down);",
            "int str = self.Stats.STRMod;",
            "CharacterController me = view.Observer; var s = me.Stats;",
            "// target.Stats.CurrentHP in a comment",
            "string s = \"target.Stats\";",
            "float ac = targetAC + 2; bool t = targeting.Equals(x);",
            "var v = KnowledgeService.ViewOf(self, target);",
            "string n = view != null && view.Subject != null ? view.Subject.name : \"?\";",
            "if (view.Subject == null) return 0f;",
            "string m = view?.Subject?.name;"
        };
        var missed = new List<string>();
        foreach (string s in bad)
            if (Violations(s).Count == 0)
                missed.Add(s);
        Assert(missed.Count == 0, "the lint flags a target's or Subject's .Stats, .GridPosition, .HasCondition and .Is*, and any other Subject read or alias",
            string.Join(" | ", missed));
        var wrong = new List<string>();
        foreach (string s in good)
            if (Violations(s).Count != 0)
                wrong.Add(s + " -> " + string.Join(", ", Violations(s)));
        Assert(wrong.Count == 0, "the lint passes facade reads, the creature's own stats, a Subject's name or null check, comments and strings",
            string.Join(" | ", wrong));
    }

    private static void TestFolders()
    {
        int files = 0;
        foreach (string folder in Folders)
        {
            string dir = Path.Combine(Application.dataPath, folder);
            if (!Directory.Exists(dir))
            {
                Assert(false, "the folder " + folder + " exists", dir);
                continue;
            }
            foreach (string path in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(path);
                if (Skipped.Contains(name))
                    continue;
                files++;
                List<string> v = Violations(File.ReadAllText(path));
                Assert(v.Count == 0, folder + "/" + name + " reads targets only through ITargetView", string.Join("; ", v));
            }
        }
        Assert(files >= 8, "the lint read the personality and valuation files", files + " files");
    }

    // ── The counted lint (batch 17 step 13) ──

    private enum Read { Number, Position, Class, NullObserver, Everyone }

    /// <summary>Files under AI/ that are the provider itself: the truth is read there, once.</summary>
    private static readonly HashSet<string> ProviderFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "AI/Knowledge/KnowledgeService.cs", "AI/Knowledge/KnowledgeFacts.cs", "AI/Knowledge/SubjectNumbers.cs", "AI/Knowledge/KnowledgeFrame.cs",
        "AI/Knowledge/PerceivedKnowledgeProvider.cs", "AI/Knowledge/EstimatedNumbers.cs", "AI/Knowledge/ConditionVisibility.cs", "AI/Knowledge/SeenLook.cs",
        "AI/Knowledge/KnownPlace.cs"
    };

    /// <summary>
    /// The AI choices in rules partials, by file and method (every overload): F4's list, the AI's own picks beside them.
    /// The rest of such a file is rules, which read the truth. A method that is renamed or moved fails the lint: follow it.
    /// </summary>
    private static readonly Dictionary<string, string[]> ChoiceMethods = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        { "_Core/GameManager.cs", new[] { "TryNPCRageForAI" } },
        { "_Core/GameManager.NPCTurns.cs", new[] { "AI_SummonedCreature", "SelectSummonTargetByCommand", "HasNPCCoupDeGraceOption", "CoupDeGraceTargetsForAI", "ChooseNPCFallbackManeuver",
            "TryNPCSpecialAttackIfBeneficial", "ChooseImprovedGrabForAI", "ChooseHasteNaturalAttackIndexForAI", "ChooseGrappleNaturalAttackForAI",
            "ChooseNextAttackStepForAI", "TryNPCDeclareFlurryOfBlows", "SelectBestAdaptiveFullAttackTarget", "TryTakeFiveFootStepForAdaptiveFullAttack",
            "ChooseFiveFootStepForAdaptiveFullAttack",
            "AimBreathWeapon", "TryImmediateSearchAfterLastKnownMiss" } },
        { "_Core/GameManager.AttackResolved.cs", new[] { "ChooseCleaveTargetForAI" } },
        { "_Core/GameManager.AttackedReactions.cs", new[] { "AimAcidSpray", "CountSprayFoesLessAllies", "ShouldUseAttackedReactionForAI" } },
        { "Combat/Maneuvers/StandardManeuvers.cs", new[] { "ChooseBullRushPushForAI" } },
        { "Combat/Maneuvers/GrappleSystem.cs", new[] { "ChooseNPCGrappleEscapeForFlight", "ChooseNPCGrappleAction", "ShouldNPCRenewDuePin", "ShouldForceLethalGrappleDamageForNPC",
            "AI_ImprovedGrabHoldDamageCheck" } },
        { "Combat/Maneuvers/OverrunSystem.cs", new[] { "TryPlanOverrunPathForAI" } },
        { "Combat/Maneuvers/SupportActions.cs", new[] { "ShouldNPCUseCharge" } },
        { "Combat/Actions/Executors/GameManager.ItemActions.cs", new[] { "AiItemAreaAim" } },
        { "Combat/Special/SmiteRules.cs", new[] { "AiBelievesSmiteFoe" } },
        { "Combat/Special/WildShapeSystem.cs", new[] { "TryNPCWildShapeTurnForAI" } },
        { "Combat/Special/LayOnHandsSystem.cs", new[] { "TryNPCLayOnHandsTurnForAI" } },
        { "Combat/Special/BardicMusicSystem.cs", new[] { "TryNPCBardicMusicTurnForAI" } },
        { "Combat/Special/TurnUndeadSystem.cs", new[] { "TryNPCTurnUndeadTurnForAI", "WouldBreakTurningAtForAI" } },
        { "Combat/Special/TemplateSmiteSystem.cs", new[] { "TryNPCDeclareSmite" } },
        { "Spell/Special/GameManager_FlamingSphere.cs", new[] { "GetDirectSpellEffectRamsForAI" } },
        { "Spell/Special/AlterSelfRules.cs", new[] { "ChooseFormForAI" } },
        { "Spell/Resolution/GameManager.CastDeciders.cs", new[] { "FindAiSummonSquare", "FindTouchApproachSquareForAI" } },
        { "Spell/Resolution/GameManager_Spells_D.cs", new[] { "FindDimensionDoorEscapeDestination" } },
        { "Spell/Special/WishExecutor.cs", new[] { "DecideAIWish" } },
    };

    // The four tables start at the counts of batch 17 step 13 (2026-12-25) and may only fall: Census() prints them. Step 13b
    // added the weapon in hand, the reach and the move of this turn to the numbers (9 reads). Step 15b took
    // out the four fallbacks to a target's true armor class, step 17b the swarm a spell cannot affect, step 18 the 29 places that a move or a
    // range went by.

    /// <summary>Another creature's hit points, armor class, saves, defenses and other hidden numbers, or its whole CharacterStats handed on: ask KnowledgeService.Numbers.</summary>
    private static readonly Dictionary<string, int> NumberReads = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        { "AI/AIProfile.cs", 20 },
        { "AI/AISpellcastingStrategist.cs", 36 },
        { "AI/AiAttackGuard.cs", 4 }, // its attacker is the chooser, and a foe where the AI asks whether that foe can shoot
        { "AI/AiHeightChoice.cs", 3 },
        { "AI/AiReadyChoice.cs", 2 },
        { "AI/AiTargetFilter.cs", 2 },
        { "AI/Consumables/AiConsumableChooser.cs", 1 },
        { "AI/Custom/CustomAIExample.cs", 3 },
        { "AI/NaturalAttackChoice.cs", 1 },
        { "AI/Profiles/DragonAIProfile.cs", 3 },
        { "AI/Profiles/HealerAIProfile.cs", 7 },
        { "AI/Profiles/SpellcasterAIProfile.cs", 6 },
        { "AI/Profiles/UndeadBruteAIProfile.cs", 3 },
        { "AI/Profiles/UndeadIncorporealAIProfile.cs", 6 },
        { "AI/Profiles/UndeadTacticalAIProfile.cs", 2 },
        { "AI/Profiles/VampireAIProfile.cs", 5 },
        { "AI/Spellcasting/AiCastChoiceHeuristics.cs", 4 },
        { "AI/Spellcasting/AiMetamagicPlanner.cs", 5 },
        { "AI/Spellcasting/AreaAimSearch.cs", 5 },
        { "Combat/Behaviors/CharmedBehaviorController.cs", 5 },
        { "Combat/Maneuvers/GrappleSystem.cs", 2 },
        { "Combat/Special/SmiteRules.cs", 1 },
        { "Services/AIService.cs", 32 },
        { "Spell/Special/WishExecutor.cs", 3 }, // its own side's wounds; listed as a choice since step 17
        { "_Core/GameManager.NPCTurns.cs", 1 },
    };

    /// <summary>Another creature's true square, space or height: ask KnowledgeService.Where.</summary>
    private static readonly Dictionary<string, int> PositionReads = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        { "AI/AIProfile.cs", 3 },
        { "AI/AISpellcastingStrategist.cs", 3 },
        { "AI/AiHeightChoice.cs", 2 }, // the attacker's own height
        { "AI/AiReadyChoice.cs", 1 }, // the height of a Sighting
        { "AI/LastKnownPositionTracker.cs", 6 }, // the sighting store itself: it records the square of what is seen
        { "AI/Profiles/AnimalAIProfile.cs", 3 },
        { "AI/Profiles/DragonAIProfile.cs", 2 },
        { "AI/Profiles/LichAIProfile.cs", 3 },
        { "AI/Profiles/UndeadBruteAIProfile.cs", 3 },
        { "AI/Profiles/UndeadIncorporealAIProfile.cs", 3 },
        { "AI/Profiles/UndeadMindlessAIProfile.cs", 1 },
        { "AI/Profiles/UndeadTacticalAIProfile.cs", 3 },
        { "AI/Profiles/VampireAIProfile.cs", 1 },
        { "AI/Spellcasting/AreaAimSearch.cs", 15 },
        { "AI/Valuation/TargetNumbers.cs", 2 }, // both behind LocatesTruly, which respects sight (F8)
        { "AI/Valuation/TurnOptionValue.cs", 2 },
        { "Combat/Actions/Executors/GameManager.ItemActions.cs", 2 },
        { "Combat/Behaviors/CharmedBehaviorController.cs", 2 },
        { "Combat/Behaviors/ConfusedBehaviorController.cs", 1 },
        { "Combat/Behaviors/FlightRules.cs", 11 },
        { "Combat/Behaviors/FrightenedBehaviorController.cs", 4 },
        { "Combat/Behaviors/SuggestedBehaviorController.cs", 1 },
        { "Combat/Maneuvers/OverrunSystem.cs", 3 },
        { "Services/AIService.cs", 10 }, // of a creature it sees, or the height of a Sighting
        { "Spell/Special/GameManager_FlamingSphere.cs", 4 },
        { "_Core/GameManager.NPCTurns.cs", 2 },
    };

    /// <summary>Another creature's class, class level, feats and class-like abilities: they are known once seen in use.</summary>
    private static readonly Dictionary<string, int> ClassReads = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        { "AI/AISpellcastingStrategist.cs", 10 },
        { "AI/AiReadyChoice.cs", 3 },
        { "AI/NPCTemplateAIConfigurator.cs", 5 },
        { "AI/Profiles/DragonAIProfile.cs", 4 },
        { "AI/Profiles/LichAIProfile.cs", 4 },
        { "AI/Profiles/SpellcasterAIProfile.cs", 7 },
        { "AI/Profiles/UndeadIncorporealAIProfile.cs", 2 },
        { "AI/Profiles/VampireAIProfile.cs", 1 },
        { "Combat/Maneuvers/GrappleSystem.cs", 1 },
        { "Services/AIService.cs", 6 },
    };

    /// <summary>
    /// A knowledge question with a literal null observer, or an estimate of AttackValue that leaves its optional observer out
    /// (<see cref="LacksObserver"/>) or of ThreatSystem (<see cref="TrueAoOEstimate"/>), which is answered with the truth: name the creature that asks. None since step 13b.
    /// </summary>
    private static readonly Dictionary<string, int> NullObservers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Everybody in the fight, which only a rule may ask for: a choice asks KnowledgeService.KnownTo (or RulesRoster for a flanking or
    /// threat test). What is left at step 17 are rules that live in these files.
    /// </summary>
    private static readonly Dictionary<string, int> EveryoneReads = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        { "Combat/Behaviors/CharmedBehaviorController.cs", 1 }, // the charmer, by name
        { "Combat/Behaviors/ConfusedBehaviorController.cs", 2 }, // the caster by name; the nearest creature it notices (PHB p.212)
        { "Combat/Behaviors/FascinatedBehaviorController.cs", 1 }, // the source by name
        { "Combat/Behaviors/FlightRules.cs", 3 }, // the turner; the key of the kept flight
        { "Combat/Behaviors/FrightenedBehaviorController.cs", 1 }, // the source by name
        { "Services/AIService.cs", 4 }, // the turner (2), whom a swarm harms, whom it could move onto
    };

    /// <summary>
    /// Files under Assets/Scripts that may read the fair-information setting or choose the provider: the setting, the service
    /// that hands it to the provider choice, the provider (batch 17 step 15b) and the player's screen (step 16; the button asks it). The
    /// plan also allows PartyLog (step 22b); a rule never (DC3).
    /// </summary>
    private static readonly HashSet<string> MayReadSetting = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "_Core/GameSettings.cs", "Services/AIService.cs", "AI/Knowledge/KnowledgeService.cs", "AI/Knowledge/PerceivedKnowledgeProvider.cs",
        "UI/Presentation/PartyView.cs", "AI/Knowledge/KnownPlace.cs"
    };

    /// <summary>Names that hold the creature that chooses (a leading underscore aside).</summary>
    private static readonly HashSet<string> ChooserNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "self", "me", "observer", "npc", "actor", "caster", "mover", "owner", "healer", "swarm", "summon"
    };

    /// <summary>In this folder the chooser is the <c>actor</c>, and a <c>caster</c> is another creature: who charmed or confused it.</summary>
    private const string CompelledTurns = "Combat/Behaviors";

    /// <summary>CharacterStats members that are not counted: the name, what is seen of a creature in view, and its conditions (their own question, ConditionVisibility, step 15b).</summary>
    private static readonly HashSet<string> SeenOrNamed = new HashSet<string>(StringComparer.Ordinal)
    {
        "CharacterName", "IsDead", "IsUnconscious", "IsProne", "CurrentSizeCategory", "CreatureType", "HasCreatureTag", "CreatureTags",
        "IsSwarm", "ActiveConditions", "MovementBlockedByCondition", "IsFatiguedOrExhausted"
    };

    private static readonly Regex CreatureRead = new Regex(
        @"(?:\b(?<id>[A-Za-z_]\w*)\s*(?:\[[^\]]*\])?|[\)\]])\s*[?!]?\s*\.\s*(?<m>Stats|GridPosition|ElevationFeet|GetOccupiedSquares|GetGrappleModifier|GetEquippedMainWeapon|GetMeleeMaxAttackDistance|Spellcasting)\b"
        + @"(?!\s*(?:[!=]=\s*null|is\s+(?:not\s+)?null)\b)(?:\s*[?!]?\s*\.\s*(?<s>\w+))?", RegexOptions.Compiled);

    /// <summary>CharacterStats members that tell a class, a level, a feat or a class-like ability.</summary>
    private static readonly Regex ClassMember = new Regex(
        @"^(?:Is(?:Barbarian|Bard|Cleric|Druid|Fighter|Monk|Paladin|Ranger|Rogue|Sorcerer|Wizard|Adept|Aristocrat|Commoner|Expert|Warrior|Spellcaster)|HasClass|CharacterClass|ClassLevels"
        + @"|GetClassLevel|GetCasterLevel|Level|(?:Barbarian|Bard|Cleric|Druid|Fighter|Monk|Paladin|Ranger|Rogue|Sorcerer|Wizard|Adept)Level|HasFeat|Feats|HasImprovedGrab|HasPounce|HasTripAttack"
        + @"|SpontaneousCasting|ChosenDomains|SpellLikeAbilities)$", RegexOptions.Compiled);

    private static readonly Regex NullObserver = new Regex(
        @"\b(?:KnowledgeService\s*\.\s*(?:ViewOf|KnownTo|RulesRoster|Where|Numbers)|Provider\s*\.\s*(?:GetView|Roster|Where|Numbers)|TargetNumbers\s*\.\s*\w+"
        + @"|TurnOptionValue\s*\.\s*(?:SingleAttackDamage|AverageHitOn|FoeReach)|BreathValue\s*\.\s*AlreadyAffected)"
        + @"\s*\(\s*(?:observer\s*:\s*)?null\b", RegexOptions.Compiled);

    /// <summary>A creature's move of this turn, asked of the GameManager with the creature as the argument (SubjectNumbers.CurrentMoveSquares).</summary>
    private static readonly Regex MoveRead = new Regex(@"\bGetCurrentMoveRangeSquares\s*\(\s*(?<id>\w+)\s*(?:\[[^\]]*\])?\s*\)", RegexOptions.Compiled);

    private static readonly Regex EveryoneRead = new Regex(@"\b(?:GetCombatantsForRules|(?:Combat_)?GetAllCharacters)\s*\(", RegexOptions.Compiled);

    /// <summary>The rules' own opportunity attack estimates, which are the truth: ask TargetNumbers.AoOHitChance or ExpectedAoODamage as the chooser.</summary>
    private static readonly Regex TrueAoOEstimate = new Regex(@"\bThreatSystem\s*\.\s*(?:EstimateExpectedAoODamage|EstimateAoOHitChance)\s*\(", RegexOptions.Compiled);

    /// <summary>AttackValue's estimates, whose observer comes last and may be left out (the truth, for rules and tests), with the place it has in the list.</summary>
    private static readonly Regex AttackEstimate = new Regex(
        @"\bAttackValue\s*\.\s*(?<f>ExpectedRoundDamage|ExpectedSingleAttackDamage|ExpectedNaturalAttacksBesideWeapon|AverageMeleeDamage|MainHitDice)\s*\(", RegexOptions.Compiled);

    /// <summary>Whether the call of an <see cref="AttackEstimate"/> whose bracket opens at <paramref name="open"/> names no observer.</summary>
    private static bool LacksObserver(string code, string function, int open)
    {
        int close = AfterClose(code, open) - 1;
        var arguments = new List<string>();
        int depth = 0, from = open + 1;
        for (int i = open + 1; i <= close && i < code.Length; i++)
        {
            char c = code[i];
            if (i == close || (c == ',' && depth == 0))
            {
                arguments.Add(code.Substring(from, i - from).Trim());
                from = i + 1;
            }
            else if (c == '(' || c == '[' || c == '{')
                depth++;
            else if (c == ')' || c == ']' || c == '}')
                depth--;
        }
        int place = function == "AverageMeleeDamage" ? 1 : function == "MainHitDice" ? 4 : 3;
        string observer = arguments.Find(a => Regex.IsMatch(a, @"^observer\s*:"));
        if (observer != null)
            observer = observer.Substring(observer.IndexOf(':') + 1).Trim();
        else if (arguments.Count > place)
            observer = arguments[place];
        return observer == null || observer == "null";
    }

    /// <summary>The setting by name, the provider being set, or a test of which provider it is (the setting by the back door).</summary>
    private static readonly Regex SettingRead = new Regex(
        @"\bInformationMode\b|\bShowsTruePlaces\b|\bGameSettings\s*\.\s*(?:Instance\s*[?!]?\s*\.\s*)?\w*Information\w*|\bKnowledgeService\s*\.\s*(?:Provider|InformationSource)\s*=(?!=)|\b(?:is|as)\s+(?:not\s+)?(?:\w+\s*\.\s*)*(?:\w+KnowledgeProvider|TrueNumbers|OwnSideNumbers|EstimatedNumbers)\b",
        RegexOptions.Compiled);

    /// <summary>A file with none of these has no <see cref="SettingRead"/>.</summary>
    private static readonly string[] SettingWords = { "GameSettings", "InformationMode", "KnowledgeService", "KnowledgeProvider", "TrueNumbers", "OwnSideNumbers", "EstimatedNumbers" };

    private static readonly Regex ChooserParameter = new Regex(@"\bCharacterController\s+(?<id>\w+)", RegexOptions.Compiled);

    /// <summary>The source with comments and strings blanked and every line break kept.</summary>
    private static string Blank(string source)
    {
        string code = Comments.Replace(source, m => Regex.Replace(m.Value, @"[^\n]", " "));
        return Strings.Replace(code, m => Regex.Replace(m.Value, @"[^\n]", " "));
    }

    private static int LineOf(string code, int index)
    {
        int line = 1;
        for (int i = 0; i < index; i++)
            if (code[i] == '\n')
                line++;
        return line;
    }

    /// <summary>The counted reads in <paramref name="code"/> (blanked) from <paramref name="start"/> to <paramref name="end"/>, as (kind, "line N: text"); <paramref name="chooser"/> is one more name of the chooser, <paramref name="notChooser"/> one of <see cref="ChooserNames"/> that is not.</summary>
    private static List<KeyValuePair<Read, string>> CountedReads(string code, int start, int end, string chooser = null, string notChooser = null)
    {
        var found = new List<KeyValuePair<Read, string>>();
        void Add(Read kind, Match m) => found.Add(new KeyValuePair<Read, string>(kind,
            "line " + LineOf(code, m.Index) + ": " + Regex.Replace(m.Value.Trim(), @"\s+", " ")));
        // The length bounds the search: without it every method of a rules partial would scan to the end of its file.
        for (Match m = CreatureRead.Match(code, start, end - start); m.Success; m = m.NextMatch())
        {
            string id = m.Groups["id"].Value;
            if (id.Length > 0 && id != notChooser && (ChooserNames.Contains(id.TrimStart('_')) || id == chooser))
                continue;
            string member = m.Groups["m"].Value;
            string stat = m.Groups["s"].Value;
            if (member == "GridPosition" || member == "ElevationFeet" || member == "GetOccupiedSquares")
                Add(Read.Position, m);
            else if (member == "Spellcasting" || ClassMember.IsMatch(stat))
                Add(Read.Class, m);
            else if (!SeenOrNamed.Contains(stat))
                Add(Read.Number, m);
        }
        for (Match m = MoveRead.Match(code, start, end - start); m.Success; m = m.NextMatch())
        {
            string id = m.Groups["id"].Value;
            if (id == notChooser || !(ChooserNames.Contains(id.TrimStart('_')) || id == chooser))
                Add(Read.Number, m);
        }
        for (Match m = NullObserver.Match(code, start, end - start); m.Success; m = m.NextMatch())
            Add(Read.NullObserver, m);
        for (Match m = TrueAoOEstimate.Match(code, start, end - start); m.Success; m = m.NextMatch())
            Add(Read.NullObserver, m);
        for (Match m = AttackEstimate.Match(code, start, end - start); m.Success; m = m.NextMatch())
            if (LacksObserver(code, m.Groups["f"].Value, m.Index + m.Length - 1))
                Add(Read.NullObserver, m);
        for (Match m = EveryoneRead.Match(code, start, end - start); m.Success; m = m.NextMatch())
            Add(Read.Everyone, m);
        return found;
    }

    /// <summary>The index after the bracket that closes the one at <paramref name="open"/>.</summary>
    private static int AfterClose(string code, int open)
    {
        char o = code[open], c = o == '(' ? ')' : '}';
        int depth = 0;
        for (int i = open; i < code.Length; i++)
        {
            if (code[i] == o) depth++;
            else if (code[i] == c && --depth == 0) return i + 1;
        }
        return code.Length;
    }

    /// <summary>The counted reads in every overload of <paramref name="method"/>, one that returns a tuple included; false when the file declares none.</summary>
    private static bool TryReadsOfMethod(string code, string method, List<KeyValuePair<Read, string>> into)
    {
        bool any = false;
        foreach (Match m in Regex.Matches(code, @"\b(?:public|private|internal|protected)\b[^;{}=()]*(?:\([^;{}=()]*\)\s*)?\b" + Regex.Escape(method) + @"\s*\("))
        {
            any = true;
            int open = m.Index + m.Length - 1;
            int body = AfterClose(code, open);
            Match chooser = ChooserParameter.Match(code, open, body - open);
            while (body < code.Length && char.IsWhiteSpace(code[body])) body++;
            int end = body < code.Length && code[body] == '{' ? AfterClose(code, body) : code.IndexOf(';', body) + 1;
            into.AddRange(CountedReads(code, body, end, chooser.Success ? chooser.Groups["id"].Value : null));
        }
        return any;
    }

    private static string ScriptsRoot => Path.Combine(Application.dataPath, "Scripts");

    private static string Relative(string path) => path.Substring(ScriptsRoot.Length).TrimStart('\\', '/').Replace('\\', '/');

    /// <summary>Every counted read in the AI's choices, by file; <paramref name="problems"/> names a file or method of the lists that is gone.</summary>
    private static SortedDictionary<string, List<KeyValuePair<Read, string>>> Survey(List<string> problems)
    {
        var all = new SortedDictionary<string, List<KeyValuePair<Read, string>>>(StringComparer.Ordinal);
        var whole = new List<string> { Path.Combine(ScriptsRoot, "Services/AIService.cs") };
        whole.AddRange(Directory.GetFiles(Path.Combine(ScriptsRoot, "AI"), "*.cs", SearchOption.AllDirectories));
        whole.AddRange(Directory.GetFiles(Path.Combine(ScriptsRoot, CompelledTurns), "*.cs", SearchOption.AllDirectories));
        foreach (string path in whole)
        {
            string rel = Relative(path);
            if (ProviderFiles.Contains(rel))
                continue;
            string code = Blank(File.ReadAllText(path));
            bool compelled = rel.StartsWith(CompelledTurns + "/", StringComparison.OrdinalIgnoreCase);
            all[rel] = CountedReads(code, 0, code.Length, notChooser: compelled ? "caster" : null);
        }
        foreach (KeyValuePair<string, string[]> kv in ChoiceMethods)
        {
            string path = Path.Combine(ScriptsRoot, kv.Key);
            if (!File.Exists(path))
            {
                problems.Add(kv.Key + " is gone");
                continue;
            }
            string code = Blank(File.ReadAllText(path));
            var reads = new List<KeyValuePair<Read, string>>();
            foreach (string method in kv.Value)
                if (!TryReadsOfMethod(code, method, reads))
                    problems.Add(kv.Key + " declares no " + method);
            all[kv.Key] = reads;
        }
        return all;
    }

    private static Dictionary<string, int> TableOf(Read kind)
        => kind == Read.Number ? NumberReads : kind == Read.Position ? PositionReads : kind == Read.Class ? ClassReads : kind == Read.NullObserver ? NullObservers : EveryoneReads;

    /// <summary>The tables as they should read now, ready to paste, each with its total.</summary>
    public static string Census()
    {
        var sb = new System.Text.StringBuilder();
        SortedDictionary<string, List<KeyValuePair<Read, string>>> all = Survey(new List<string>());
        foreach (Read kind in Enum.GetValues(typeof(Read)))
        {
            int total = 0;
            var rows = new System.Text.StringBuilder();
            foreach (KeyValuePair<string, List<KeyValuePair<Read, string>>> kv in all)
            {
                int n = kv.Value.FindAll(r => r.Key == kind).Count;
                if (n == 0)
                    continue;
                total += n;
                rows.Append("        { \"").Append(kv.Key).Append("\", ").Append(n).Append(" },\n");
            }
            sb.Append(kind).Append(": ").Append(total).Append('\n').Append(rows);
        }
        return sb.ToString();
    }

    private static void TestCountedReads()
    {
        var problems = new List<string>();
        SortedDictionary<string, List<KeyValuePair<Read, string>>> all = Survey(problems);
        Assert(problems.Count == 0, "every AI choice listed in a rules partial is where the list says", string.Join("; ", problems));
        Assert(all.Count >= 80, "the counted lint read the AI's files", all.Count + " files");
        foreach (Read kind in Enum.GetValues(typeof(Read)))
        {
            Dictionary<string, int> table = TableOf(kind);
            var wrong = new List<string>();
            foreach (KeyValuePair<string, List<KeyValuePair<Read, string>>> kv in all)
            {
                List<KeyValuePair<Read, string>> reads = kv.Value.FindAll(r => r.Key == kind);
                table.TryGetValue(kv.Key, out int allowed);
                if (reads.Count > allowed)
                    wrong.Add(kv.Key + ": " + reads.Count + " reads, " + allowed + " allowed; ask KnowledgeService instead ("
                        + string.Join("; ", reads.ConvertAll(r => r.Value)) + ")");
                else if (reads.Count < allowed)
                    wrong.Add(kv.Key + ": lower its count from " + allowed + " to " + reads.Count);
            }
            foreach (string file in table.Keys)
                if (!all.ContainsKey(file))
                    wrong.Add(file + ": the table names a file the lint does not read (remove it)");
            Assert(wrong.Count == 0, kind + " reads of another creature in the AI's choices are at their counts, no more", string.Join(" | ", wrong));
        }
    }

    private static void TestSettingReads()
    {
        var wrong = new List<string>();
        foreach (string path in Directory.GetFiles(ScriptsRoot, "*.cs", SearchOption.AllDirectories))
        {
            string rel = Relative(path);
            if (rel.StartsWith("Tests/", StringComparison.OrdinalIgnoreCase) || MayReadSetting.Contains(rel))
                continue;
            string source = File.ReadAllText(path);
            if (!Array.Exists(SettingWords, w => source.IndexOf(w, StringComparison.Ordinal) >= 0))
                continue; // most files: not worth blanking
            string code = Blank(source);
            foreach (Match m in SettingRead.Matches(code))
                wrong.Add(rel + " line " + LineOf(code, m.Index) + ": " + m.Value.Trim());
        }
        Assert(wrong.Count == 0, "only the provider choice and the party's screen read the fair-information setting (DC3)", string.Join(" | ", wrong));
    }

    private static void TestCountedMatchers()
    {
        // Each sample with the reads it holds: N a number, P a position, C a class or feat, O a null observer, E everybody.
        var samples = new[]
        {
            ("int hp = target.Stats.CurrentHP;", "N"),
            ("CharacterStats ts = foe.Stats;", "N"),
            ("float ac = attacker.Stats.ArmorClass;", "N"), // AI-092: a foe passed as the attacker
            ("float s = Score(enemies[i].Stats);", "N"),
            ("int hp = Nearest(npc).Stats.CurrentHP;", "N"),
            ("int hp = candidate?.Stats?.TotalMaxHP ?? 0;", "N"),
            ("int d = Squares(npc.GridPosition, ally.GridPosition, ally.ElevationFeet);", "PP"),
            ("foreach (Vector2Int q in foe.GetOccupiedSquares()) {} var mine = npc.GetOccupiedSquares(); var at = foe.GetOccupiedSquaresAt(q);", "P"),
            ("bool weaker = npc.GetGrappleModifier() < opponent.GetGrappleModifier();", "N"),
            ("bool c = c2.Stats.IsWizard || c2.Stats.HasFeat(name) || c2.Spellcasting != null;", "CC"),
            ("bool c = foe.Spellcasting.CanCast();", "C"),
            ("var n = KnowledgeService.Numbers(null, foe); int ac = TargetNumbers.ArmorClassOf(null);", "OO"),
            ("Sighting s = KnowledgeService.Provider.Where(observer: null, foe);", "O"),
            ("float v = AttackValue.ExpectedRoundDamage(foe, ac, npc) + AttackValue.ExpectedSingleAttackDamage(foe, Mathf.Max(ac, 10), npc, null);", "OO"),
            ("float v = AttackValue.AverageMeleeDamage(ally); bool r = new TurnOptionValue.FoeReach(null, foe).CanAttack;", "OO"),
            ("float v = AttackValue.ExpectedRoundDamage(foe, KnownAC(npc, foe), npc, npc) + AttackValue.ExpectedRoundDamage(foe, ac, observer: npc) + AttackValue.AverageMeleeDamage(ally, npc);", ""),
            ("ItemData w = foe.GetEquippedMainWeapon(); int r = enemies[i].GetMeleeMaxAttackDistance(); ItemData mine = npc.GetEquippedMainWeapon();", "NN"),
            ("int m = gm.GetCurrentMoveRangeSquares(foe) + gm.GetCurrentMoveRangeSquares(npc) + KnowledgeService.Numbers(npc, foe).CurrentMoveSquares;", "N"),
            ("float d = ThreatSystem.EstimateExpectedAoODamage(foe, npc) * ThreatSystem.EstimateAoOHitChance(foe, npc);", "OO"),
            ("float d = ThreatSystem.CalculateExpectedAoODamageForRangedAttack(npc, foes, alreadyFiltered: true) + TargetNumbers.ExpectedAoODamage(npc, foe, npc);", ""),
            ("if (target.Stats == null || foe.Stats != null || foe.Stats is null) return;", ""),
            ("string n = target.Stats.CharacterName; bool d = target.Stats.IsDead || target.IsUnconscious;", ""),
            ("int hp = npc.Stats.CurrentHP; var p = _mover.GridPosition; var q = view.Observer.Stats;", ""),
            ("var n = KnowledgeService.Numbers(npc, foe).ArmorClass; Vector2Int p = KnowledgeService.Where(npc, foe).Square;", ""),
            ("var all = _gameManager.GetCombatantsForRules(); foreach (var c in GetAllCharacters()) {} all = KnowledgeService.KnownTo(npc);", "EE"),
            ("// target.Stats.CurrentHP", ""),
        };
        var wrong = new List<string>();
        foreach ((string code, string expected) in samples)
        {
            string blank = Blank(code);
            string got = string.Concat(CountedReads(blank, 0, blank.Length).ConvertAll(r => r.Key == Read.NullObserver ? "O" : r.Key.ToString().Substring(0, 1)));
            if (got != expected)
                wrong.Add(code + " -> '" + got + "', expected '" + expected + "'");
        }
        Assert(wrong.Count == 0, "the counted lint finds a creature's numbers, positions, classes and null observers, and passes the chooser's own, null tests, names and the provider", string.Join(" | ", wrong));

        const string charmer = "bool hurt = caster.Stats.CurrentHP < 5; int d = Squares(actor.GridPosition, caster.GridPosition);";
        Assert(CountedReads(charmer, 0, charmer.Length).Count == 0 && CountedReads(charmer, 0, charmer.Length, notChooser: "caster").Count == 2,
            "in the compelled turns a caster is another creature and counts, elsewhere it is the chooser");

        const string partial = "class G { private int Pick(CharacterController beetle, CharacterController foe) { return beetle.Stats.STR + foe.Stats.STR; }\n"
            + "internal int Pick(CharacterController foe) => foe.Stats.CurrentHP; void Rule(CharacterController foe) { foe.TakeDamage(foe.Stats.CurrentHP); }"
            + " int Calls() { return Pick(null); } }";
        var reads = new List<KeyValuePair<Read, string>>();
        bool found = TryReadsOfMethod(partial, "Pick", reads);
        Assert(found && reads.Count == 1 && !TryReadsOfMethod(partial, "Gone", reads),
            "a rules partial counts only the named method, every overload, without the creature it chooses for", string.Join("; ", reads.ConvertAll(r => r.Value)));

        var settingBad = new[] { "if (GameSettings.Instance.Information == x) {}", "InformationMode m = InformationMode.Fair;", "KnowledgeService.Provider = p;", "KnowledgeService.InformationSource = null;",
            "if (KnowledgeService.Provider is OmniscientKnowledgeProvider) {}", "var t = n as DND35.AI.Knowledge.TrueNumbers;" };
        var settingGood = new[] { "var p = KnowledgeService.Provider;", "GameSettings.Instance.GroupAiTurns = true;", "var n = new TrueNumbers(o, s);" };
        Assert(Array.TrueForAll(settingBad, s => SettingRead.IsMatch(s)) && !Array.Exists(settingGood, s => SettingRead.IsMatch(s)),
            "the setting lint finds the setting, the provider being set and a test of its type, and passes a plain question");
    }
}
}
#endif
