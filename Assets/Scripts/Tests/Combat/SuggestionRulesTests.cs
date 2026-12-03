using System.Collections.Generic;
using UnityEngine;
using DND35.AI.Valuation;
using DND35e.Identifiers;
using Object = UnityEngine.Object;

namespace Tests.Combat
{
/// <summary>
/// Suggestion and the language-dependent rule (PHB p.285, p.174; batch 16 step 8c, docs/designs/mm_specials_batch16.md;
/// SPL-346, SPL-334): the spell's data; its save DC as a class spell (wizard 3rd, bard 2nd) and as a spell-like ability
/// (10 + 3 + Charisma modifier, MM p.315: the sorcerer/wizard level); each case of LanguageDependentRules (Int 3 or more
/// understands, Int 2 or less, no score or mindless does not; deafened; a Silence on the listener or on the speaker; a
/// telepathic speaker needs no sound but still a listener with a language; the caster itself; a spell without the
/// descriptor); the rule in SpellCaster.Cast for Command and Suggestion (no effect, no save rolled) and not for an ordinary
/// listener; and the countersong's DC for any Suggested condition (BardicMusicRules.OngoingSonicOrLanguageEffectDC reads
/// the stored DC); the creature's own Intelligence, not one lowered by ability damage, decides (batch 16 step 8c review);
/// and the AI's side of the rule: SpellValue.ControlValue gives 0 (with no other foe; SpellValue.FoeFor values the ordinary
/// fighter instead when there is one) and AISpellcastingStrategist.IsWorthwhileSpellTarget
/// (ScoreEnemyTarget) refuses Suggestion and Command at a wolf, a deafened fighter and a fighter inside a Silence, and
/// AreaAimSearch.WouldAffect leaves them out of a Mass Suggestion (with a caster inside a Silence, everyone). The refusal of
/// a foe already suggested by the caster's side reads the GameManager's tracked conditions, so a Play scenario pins it
/// (rules/suggestion-language-gate-ai). Edit mode, like DazeMonsterAndHideousLaughterRulesTests: the controllers are built
/// without Init.
/// </summary>
public static class SuggestionRulesTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== SUGGESTION RULES TESTS (batch 16 step 8c) ======");

        RaceDatabase.Init();
        ClassRegistry.Init();
        ItemDatabase.Init();
        SpellDatabase.Init();

        TestData();
        TestSaveDCs();
        TestLanguageHelper();
        TestSpellCasterGate();
        TestCountersongDC();
        TestAiRefusals();

        Debug.Log($"====== Suggestion Rules Results: {_passed} passed, {_failed} failed ======");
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

    private static CharacterStats Stats(string name, string className, int level, int intelligence = 12, int cha = 12)
    {
        CharacterStats stats = new CharacterStats(
            name: name,
            level: level,
            characterClass: className,
            str: 12,
            dex: 12,
            con: 12,
            wis: 12,
            intelligence: intelligence,
            cha: cha,
            bab: Mathf.Max(1, level / 2),
            armorBonus: 0,
            shieldBonus: 0,
            damageDice: 6,
            damageCount: 1,
            bonusDamage: 0,
            baseSpeed: 6,
            atkRange: 1,
            baseHitDieHP: 24,
            raceName: "Human");
        stats.HitDice = level;
        return stats;
    }

    // ── Data ───────────────────────────────────────────────────────

    private static void TestData()
    {
        SpellData s = SpellDatabase.GetSpell(SpellNames.SUGGESTION);
        Assert(s != null && s.SpellId == "suggestion" && s.Name == "Suggestion", "Suggestion is in SpellDatabase as 'suggestion' (PHB p.285)");
        if (s == null)
            return;
        Assert(s.GetSpellLevelFor("Bard") == 2 && s.GetSpellLevelFor("Sorcerer") == 3 && s.GetSpellLevelFor("Wizard") == 3
               && s.GetSpellLevelFor("Cleric") < 0,
            "Brd 2, Sor/Wiz 3, not a cleric spell");
        Assert(s.School == "Enchantment" && s.IsMindAffecting
               && s.HasDescriptor(SpellDescriptor.LanguageDependent) && s.HasDescriptor(SpellDescriptor.MindAffecting),
            "Enchantment (Compulsion) [Language-Dependent, Mind-Affecting]");
        Assert(s.HasVerbalComponent && !s.HasSomaticComponent && s.HasMaterialComponent, "V, M with no somatic component");
        Assert(s.TargetType == SpellTargetType.SingleEnemy && s.RangeCategory == SpellRangeCategory.Close, "One creature at close range");
        Assert(s.AllowsSavingThrow && s.SavingThrowType == "Will" && s.SpellResistanceApplies, "Will negates; spell resistance applies");
        Assert(s.DurationType == DurationType.Hours && s.DurationValue == 1 && s.DurationScalesWithLevel, "1 hour/level");
        Assert(SpellDurationRules.Rounds(s, 5) == 3000, "At caster level 5 it lasts 3,000 rounds (5 hours)", SpellDurationRules.Rounds(s, 5).ToString());
        Assert(!s.BlockedByProtectionFromAlignment, "No ongoing control: a ward against control does not suppress it (PHB p.266; CORE-038 reading)");
        Assert(s.EffectType == SpellEffectType.Control && !s.IsPlaceholder, "A Control spell, not a placeholder");
    }

    // ── Save DCs ───────────────────────────────────────────────────

    private static void TestSaveDCs()
    {
        SpellData s = SpellDatabase.GetSpell(SpellNames.SUGGESTION);
        if (s == null)
            return;
        CharacterStats wizard = Stats("Wizard", "Wizard", 5, intelligence: 16);
        Assert(SpellSaveDCRules.Compute(wizard, s, null, "Wizard") == 16, "A wizard with Int 16 casts it at DC 10 + 3 + 3 = 16 (PHB p.176)",
            SpellSaveDCRules.Compute(wizard, s, null, "Wizard").ToString());
        CharacterStats bard = Stats("Bard", "Bard", 5, cha: 16);
        Assert(SpellSaveDCRules.Compute(bard, s, null, "Bard") == 15, "A bard with Cha 16 casts it at DC 10 + 2 + 3 = 15 (a 2nd-level bard spell)",
            SpellSaveDCRules.Compute(bard, s, null, "Bard").ToString());
        Assert(SpellSaveDCRules.GetSpellLikeAbilityLevel(s) == 3, "As a spell-like ability it is 3rd level (the sorcerer/wizard version, MM p.315)");
        CharacterStats imp = Stats("Imp", "Outsider", 3, intelligence: 10, cha: 14);
        Assert(SpellSaveDCRules.ComputeSpellLikeAbility(imp, s) == 15, "An imp's (Cha 14) is DC 10 + 3 + 2 = 15 (MM p.56)",
            SpellSaveDCRules.ComputeSpellLikeAbility(imp, s).ToString());
        CharacterStats flayer = Stats("Mind Flayer", "Aberration", 8, intelligence: 19, cha: 17);
        Assert(SpellSaveDCRules.ComputeSpellLikeAbility(flayer, s) == 16, "A mind flayer's (Cha 17) is DC 10 + 3 + 3 = 16 (MM p.187)",
            SpellSaveDCRules.ComputeSpellLikeAbility(flayer, s).ToString());
    }

    // ── The language helper ────────────────────────────────────────

    private static void TestLanguageHelper()
    {
        CharacterStats caster = Stats("Caster", "Wizard", 5);
        CharacterStats fighter = Stats("Fighter", "Fighter", 3, intelligence: 10);
        CharacterStats dull = Stats("Dull", "Fighter", 3, intelligence: 3);
        CharacterStats wolf = Stats("Wolf", "Animal", 2, intelligence: 2);
        CharacterStats noScore = Stats("Zombie", "Undead", 2, intelligence: 10);
        noScore.INT = CharacterStats.NO_SCORE;
        CharacterStats mindless = Stats("Vermin", "Vermin", 2, intelligence: 10);
        mindless.IsMindless = true;

        Assert(LanguageDependentRules.Problem(caster, fighter, false) == null, "An Int 10 listener understands the caster");
        Assert(LanguageDependentRules.Problem(caster, dull, false) == null, "An Int 3 listener understands the caster (the CHR-026 reading)");
        Assert(LanguageDependentRules.Problem(caster, wolf, false) == LanguageDependentRules.ReasonNoLanguage, "An Int 2 listener does not (no language)");
        Assert(LanguageDependentRules.Problem(caster, noScore, false) == LanguageDependentRules.ReasonNoLanguage, "A listener with no Intelligence score does not");
        Assert(LanguageDependentRules.Problem(caster, mindless, false) == LanguageDependentRules.ReasonNoLanguage, "A mindless listener does not");
        Assert(LanguageDependentRules.Problem(caster, fighter, true) == LanguageDependentRules.ReasonDeafened, "A deafened listener does not hear the words");

        fighter.SilenceActive = true;
        Assert(LanguageDependentRules.Problem(caster, fighter, false) == LanguageDependentRules.ReasonListenerSilenced, "A listener inside a Silence does not hear them");
        fighter.SilenceActive = false;
        caster.SilenceActive = true;
        Assert(LanguageDependentRules.Problem(caster, fighter, false) == LanguageDependentRules.ReasonSpeakerSilenced, "Nor does a listener whose speaker is inside a Silence");

        // The telepathy reading (MM p.187; recorded for step 17): no sound needed, a language still needed.
        Assert(LanguageDependentRules.Problem(caster, fighter, true, telepathic: true) == null,
            "A telepathic speaker reaches a deafened listener, even from a Silence");
        caster.SilenceActive = false;
        Assert(LanguageDependentRules.Problem(caster, wolf, false, telepathic: true) == LanguageDependentRules.ReasonNoLanguage,
            "A telepathic speaker still needs a listener with a language (Int 2: none)");

        SpellData command = SpellDatabase.GetSpell(SpellNames.COMMAND);
        SpellData enthrall = SpellDatabase.GetSpell(SpellNames.ENTHRALL);
        SpellData mass = SpellDatabase.GetSpell(SpellNames.MASS_SUGGESTION);
        SpellData suggestion = SpellDatabase.GetSpell(SpellNames.SUGGESTION);
        SpellData charm = SpellDatabase.GetSpell(SpellNames.CHARM_PERSON);
        Assert(LanguageDependentRules.IsLanguageDependent(command) && LanguageDependentRules.IsLanguageDependent(enthrall)
               && LanguageDependentRules.IsLanguageDependent(mass) && LanguageDependentRules.IsLanguageDependent(suggestion),
            "Command, Enthrall, Mass Suggestion and Suggestion are language-dependent (PHB p.211, p.227, p.285)");
        Assert(!LanguageDependentRules.IsLanguageDependent(charm) && LanguageDependentRules.SpellProblem(charm, caster, wolf) == null,
            "Charm Person is not, so the rule never refuses it");
        Assert(LanguageDependentRules.SpellProblem(suggestion, caster, caster) == null, "The rule does not apply to the caster itself");
        Assert(LanguageDependentRules.SpellProblem(command, caster, wolf) == LanguageDependentRules.ReasonNoLanguage, "Command at a wolf: no language");

        // The creature's own score decides, not one lowered by ability damage (PHB p.9, p.229; batch 16 step 8c review).
        CharacterStats dulled = Stats("Dulled", "Fighter", 3, intelligence: 10);
        dulled.AbilityScoreDamage.ApplyDamage(AbilityType.INT, 8);
        Assert(dulled.EffectiveINTScore == 2 && LanguageDependentRules.HasLanguage(dulled)
               && LanguageDependentRules.Problem(caster, dulled, false) == null,
            "An Int 10 listener with 8 points of Intelligence damage (score 2) still understands: its languages stay",
            "effective=" + dulled.EffectiveINTScore);

        fighter.ActiveConditions.Add(new StatusEffect(CombatConditionType.Deafened, "test", 5));
        Assert(LanguageDependentRules.SpellProblem(suggestion, caster, fighter) == LanguageDependentRules.ReasonDeafened,
            "The stats form reads the Deafened condition");
        fighter.ActiveConditions.Clear();
    }

    // ── The rule in SpellCaster.Cast ────────────────────────────────

    private static CharacterController Controller(CharacterStats stats, CharacterTeam team, Vector2Int at)
    {
        GameObject go = new GameObject($"SuggestionRules_{stats.CharacterName}");
        CharacterController controller = go.AddComponent<CharacterController>();
        controller.Stats = stats;
        controller.SetTeam(team);
        controller.GridPosition = at;
        InventoryComponent inv = go.AddComponent<InventoryComponent>();
        inv.Init(stats);
        StatusEffectManager statusMgr = go.AddComponent<StatusEffectManager>();
        statusMgr.Init(stats);
        return controller;
    }

    private static void TestSpellCasterGate()
    {
        CharacterController caster = null, wolf = null, fighter = null;
        try
        {
            caster = Controller(Stats("Cleric", "Cleric", 5), CharacterTeam.Player, new Vector2Int(1, 1));
            wolf = Controller(Stats("Wolf", "Animal", 2, intelligence: 2), CharacterTeam.Enemy, new Vector2Int(2, 1));
            fighter = Controller(Stats("Fighter", "Fighter", 3, intelligence: 10), CharacterTeam.Enemy, new Vector2Int(2, 2));

            SpellData command = SpellDatabase.GetSpell(SpellNames.COMMAND);
            SpellResult r = SpellCaster.Cast(command, caster.Stats, wolf.Stats, null, false, false, caster, wolf);
            Assert(!r.Success && r.LanguageNotUnderstood && !r.RequiredSave && r.SaveRoll == 0,
                "Command at a wolf (Int 2) has no effect and rolls no save (PHB p.174; SPL-334)",
                $"success={r.Success} language={r.LanguageNotUnderstood} save={r.RequiredSave} reason={r.NoEffectReason}");
            Assert(!string.IsNullOrEmpty(r.NoEffectReason) && r.NoEffectReason.Contains("PHB p.174"), "The result says why", r.NoEffectReason);

            SpellData suggestion = SpellDatabase.GetSpell(SpellNames.SUGGESTION);
            fighter.Stats.SilenceActive = true;
            r = SpellCaster.Cast(suggestion, caster.Stats, fighter.Stats, null, false, false, caster, fighter);
            Assert(!r.Success && r.LanguageNotUnderstood, "Suggestion at a fighter inside a Silence has no effect", r.NoEffectReason);
            fighter.Stats.SilenceActive = false;

            r = SpellCaster.Cast(suggestion, caster.Stats, fighter.Stats, null, false, true, caster, fighter);
            Assert(!r.LanguageNotUnderstood && r.Success, "Suggestion at an ordinary fighter who fails the save lands",
                $"success={r.Success} reason={r.NoEffectReason}");
            r = SpellCaster.Cast(suggestion, caster.Stats, fighter.Stats, null, false, false, caster, fighter);
            Assert(!r.LanguageNotUnderstood && r.RequiredSave && r.SaveType == "Will", "and the ordinary fighter makes a Will save",
                $"save={r.RequiredSave} type={r.SaveType}");
        }
        finally
        {
            if (caster != null) Object.DestroyImmediate(caster.gameObject);
            if (wolf != null) Object.DestroyImmediate(wolf.gameObject);
            if (fighter != null) Object.DestroyImmediate(fighter.gameObject);
        }
    }

    // ── The AI's side ──────────────────────────────────────────────

    private static void TestAiRefusals()
    {
        var made = new List<CharacterController>();
        try
        {
            CharacterController wizard = Controller(Stats("AI Wizard", "Wizard", 7, intelligence: 16), CharacterTeam.Enemy, new Vector2Int(1, 1));
            CharacterController wolf = Controller(Stats("Wolf", "Animal", 2, intelligence: 2), CharacterTeam.Player, new Vector2Int(3, 1));
            CharacterController deaf = Controller(Stats("Deaf Fighter", "Fighter", 3, intelligence: 10), CharacterTeam.Player, new Vector2Int(3, 2));
            CharacterController silenced = Controller(Stats("Silenced Fighter", "Fighter", 3, intelligence: 10), CharacterTeam.Player, new Vector2Int(3, 3));
            CharacterController plain = Controller(Stats("Plain Fighter", "Fighter", 3, intelligence: 10), CharacterTeam.Player, new Vector2Int(3, 4));
            made.AddRange(new[] { wizard, wolf, deaf, silenced, plain });
            deaf.Stats.ActiveConditions.Add(new StatusEffect(CombatConditionType.Deafened, "test", 50));
            silenced.Stats.SilenceActive = true;
            var all = new List<CharacterController>(made);

            SpellData suggestion = SpellDatabase.GetSpell(SpellNames.SUGGESTION);
            SpellData command = SpellDatabase.GetSpell(SpellNames.COMMAND);
            SpellData mass = SpellDatabase.GetSpell(SpellNames.MASS_SUGGESTION);
            CharacterController[] refused = { wolf, deaf, silenced };
            string[] reasons = { LanguageDependentRules.ReasonNoLanguage, LanguageDependentRules.ReasonDeafened, LanguageDependentRules.ReasonListenerSilenced };

            foreach (SpellData spell in new[] { suggestion, command })
            {
                for (int i = 0; i < refused.Length; i++)
                {
                    // Alone with the caster: no other foe to value it against, so it is worth nothing.
                    var pair = new List<CharacterController> { wizard, refused[i] };
                    float v = SpellValue.ControlValue(spell, wizard, refused[i], pair, null, 1f, out string why);
                    Assert(v == 0f && why != null && why.Contains(reasons[i]),
                        $"ControlValue: {spell.Name} at the {refused[i].Stats.CharacterName}, the only foe, is worth 0 (language-dependent)", $"value={v} reason={why}");
                    Assert(!AISpellcastingStrategist.IsWorthwhileSpellTarget(wizard, spell, refused[i], null),
                        $"ScoreEnemyTarget refuses {spell.Name} at the {refused[i].Stats.CharacterName}");
                    // With an ordinary foe on the field, the value is the ordinary foe's (SpellValue.FoeFor), as the aim is.
                    CharacterController valued = SpellValue.FoeFor(spell, wizard, refused[i], all, null, out string noFoe);
                    Assert(valued == plain && noFoe == null,
                        $"FoeFor: {spell.Name} with the {refused[i].Stats.CharacterName} as the turn's foe is valued at the ordinary fighter",
                        valued != null ? valued.Stats.CharacterName : "none");
                }
                float plainValue = 0f;
                string plainWhy = null;
                try { plainValue = SpellValue.ControlValue(spell, wizard, plain, all, null, 1f, out plainWhy); }
                catch (System.Exception e) { plainWhy = "threw " + e.GetType().Name + ": " + e.Message; }
                Assert(plainValue > 0f, $"ControlValue: {spell.Name} at an ordinary fighter is worth more than 0", $"value={plainValue} reason={plainWhy}");
            }

            for (int i = 0; i < refused.Length; i++)
                Assert(!AreaAimSearch.WouldAffect(mass, refused[i], wizard),
                    $"AreaAimSearch.WouldAffect: Mass Suggestion leaves out the {refused[i].Stats.CharacterName}");
            Assert(AreaAimSearch.WouldAffect(mass, plain, wizard), "AreaAimSearch.WouldAffect: Mass Suggestion takes the ordinary fighter");
            wizard.Stats.SilenceActive = true;
            Assert(!AreaAimSearch.WouldAffect(mass, plain, wizard),
                "AreaAimSearch.WouldAffect: from a caster inside a Silence, it affects no one (the cast's own call)");
            wizard.Stats.SilenceActive = false;
        }
        finally
        {
            foreach (CharacterController c in made)
                if (c != null) Object.DestroyImmediate(c.gameObject);
        }
    }

    // ── Countersong ────────────────────────────────────────────────

    private static void TestCountersongDC()
    {
        var spellSuggestion = new ConditionService.ActiveCondition
        {
            Type = CombatConditionType.Suggested,
            SourceId = SpellNames.SUGGESTION,
            Data = new SuggestedConditionData { Course = SuggestedCourse.LeaveTheFight, SaveDC = 17, SourceEffectName = "Suggestion" }
        };
        Assert(BardicMusicRules.OngoingSonicOrLanguageEffectDC(spellSuggestion) == 17,
            "A countersong's new save against the Suggestion spell uses the DC it was cast at (PHB p.29)");
        var anyCourse = new ConditionService.ActiveCondition
        {
            Type = CombatConditionType.Suggested,
            SourceId = "some_spell_like_suggestion",
            Data = new SuggestedConditionData { SaveDC = 21 }
        };
        Assert(BardicMusicRules.OngoingSonicOrLanguageEffectDC(anyCourse) == 21,
            "Any Suggested condition, whatever its source id, keeps its stored DC (a wand or a spell-like ability)");
        Assert(BardicMusicRules.OngoingSonicOrLanguageEffectDC(new ConditionService.ActiveCondition { Type = CombatConditionType.Shaken }) == 0,
            "A condition with no source spell has no countersong DC");
    }
}
}
