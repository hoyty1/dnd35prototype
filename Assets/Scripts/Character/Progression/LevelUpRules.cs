using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The rules of a level-up without any window (gameplay loop step 6): what may be chosen, and what a choice does to the
/// character. <see cref="LevelUpFlow"/> asks an <see cref="ILevelUpDecider"/> and applies the answers through this class; the
/// windows ask here what to show. A level is made in this order: class (<see cref="ApplyClass"/> takes the hit die), ability score,
/// the ranger's choices (<see cref="RangerRules"/>; his style feats count as prerequisites), feats
/// (<see cref="FeatOffers"/>), skills, a new wizard's school and familiar, spells (a new cleric's domains first),
/// <see cref="Finish"/>.
/// Known faults moved here as they were: CHR-007, CHR-116, CHR-155, CHR-216, CHR-245, SPL-579, SPL-580.
/// </summary>
public static class LevelUpRules
{
    /// <summary>A cleric chooses two domains (PHB p.32).</summary>
    public const int DomainsToChoose = 2;

    /// <summary>The DMG's classes for non-player characters: a hero never takes a level in one.</summary>
    private static readonly HashSet<string> NpcClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "Warrior", "Adept", "Commoner", "Expert", "Aristocrat" };

    // ========== OPEN AND FINISH ==========

    /// <summary>The next level of <paramref name="character"/>: the one after the class levels he has. Null without stats.</summary>
    public static LevelUpSession Open(CharacterController character)
    {
        CharacterStats stats = character != null ? character.Stats : null;
        if (stats == null)
            return null;

        int pending = Mathf.Max(0, stats.PendingLevelUps);
        int appliedLevel = 0;
        if (stats.ClassLevels != null)
        {
            foreach (ClassLevelEntry entry in stats.ClassLevels)
            {
                if (entry != null)
                    appliedLevel += Mathf.Max(0, entry.Level);
            }
        }

        if (appliedLevel <= 0)
            appliedLevel = Mathf.Max(1, stats.Level - pending);

        int oldLevel = Mathf.Max(1, appliedLevel);
        int newLevel = pending > 0 ? oldLevel + 1 : Mathf.Max(2, stats.Level);
        LevelUpData data = LevelUpCalculator.CalculateLevelUp(character, oldLevel, newLevel);
        return new LevelUpSession { Character = character, Data = data, ClassName = data.SelectedClassName };
    }

    /// <summary>Whether the character has another level waiting.</summary>
    public static bool LevelPending(LevelUpSession session) => session?.Stats != null && session.Stats.PendingLevelUps > 0;

    /// <summary>Ends the level: the spell slots of the new level are there. True when another level is waiting (<see cref="Open"/>).</summary>
    public static bool Finish(LevelUpSession session)
    {
        SpellcastingComponent spellcasting = session?.Character != null ? session.Character.Spellcasting : null;
        if (spellcasting != null)
            spellcasting.RefreshSpellSlots();
        return LevelPending(session);
    }

    // ========== CLASS ==========

    /// <summary>
    /// The classes the level may be taken in: every class but the NPC classes. Completes <see cref="LevelUpData.AvailableClasses"/>
    /// and returns it, and names a class in the session when none is chosen yet.
    /// </summary>
    public static List<string> ClassChoices(LevelUpSession session)
    {
        if (session?.Data == null || session.Stats == null)
            return new List<string>();

        LevelUpData data = session.Data;
        CharacterStats stats = session.Stats;
        ClassRegistry.Init();

        data.AvailableClasses ??= new List<string>();
        data.AvailableClasses.RemoveAll(c => c != null && NpcClasses.Contains(c));

        var listed = new HashSet<string>(data.AvailableClasses.Where(c => !string.IsNullOrWhiteSpace(c)), StringComparer.OrdinalIgnoreCase);
        foreach (string className in ClassRegistry.ClassNames ?? new string[0])
        {
            if (!string.IsNullOrWhiteSpace(className) && !NpcClasses.Contains(className) && listed.Add(className))
                data.AvailableClasses.Add(className);
        }

        string present = !string.IsNullOrWhiteSpace(stats.CharacterClass)
            ? stats.CharacterClass
            : (stats.ClassLevels != null && stats.ClassLevels.Count > 0 ? stats.ClassLevels[0].ClassName : null);
        if (!string.IsNullOrWhiteSpace(present) && !NpcClasses.Contains(present) && listed.Add(present))
            data.AvailableClasses.Add(present);

        if (string.IsNullOrWhiteSpace(data.SelectedClassName))
            data.SelectedClassName = present;
        if (string.IsNullOrWhiteSpace(session.ClassName))
            session.ClassName = data.SelectedClassName;
        if (string.IsNullOrWhiteSpace(session.ClassName) && data.AvailableClasses.Count > 0)
            session.ClassName = data.AvailableClasses[0];
        return data.AvailableClasses;
    }

    /// <summary>Looks at a class before it is applied: <see cref="LevelUpSession.Data"/> then says what its level gives.</summary>
    public static void ChooseClass(LevelUpSession session, string className)
    {
        session.ClassName = className;
        if (!string.IsNullOrWhiteSpace(className))
            LevelUpCalculator.Preview(session.Data, className);
    }

    /// <summary>Takes the level in <paramref name="className"/> (the present class when blank); the hit die is rolled here.</summary>
    public static void ApplyClass(LevelUpSession session, string className)
    {
        CharacterStats stats = session?.Stats;
        if (stats == null || stats.PendingLevelUps <= 0)
            return;

        string chosen = string.IsNullOrWhiteSpace(className) ? stats.CharacterClass : className;
        stats.ApplyPendingLevelUp(chosen);
        session.ClassName = chosen;
        LevelUpCalculator.ForReachedLevel(session.Data, chosen);
    }

    // ========== ABILITY SCORE ==========

    /// <summary>
    /// Raises one score by 1 at every fourth character level (PHB p.58), when <see cref="LevelUpData.NeedsAbilityIncrease"/>. The level's
    /// skill points follow a raised Intelligence. In a wild shape the druid's own Strength, Dexterity or Constitution rises and the form's
    /// stays what it is: the difference the form makes is 1 smaller.
    /// </summary>
    public static void ApplyAbility(LevelUpSession session, AbilityType ability)
    {
        CharacterStats stats = session?.Stats;
        if (stats == null || ability == AbilityType.None)
            return;

        session.Data.SelectedAbility = ability.ToString();
        WildShapeState form = stats.ActiveWildShape;
        switch (ability)
        {
            case AbilityType.STR: stats.BaseSTR++; if (form != null) form.StrengthDelta--; else stats.STR++; break;
            case AbilityType.DEX: stats.BaseDEX++; if (form != null) form.DexterityDelta--; else stats.DEX++; break;
            case AbilityType.CON: stats.BaseCON++; if (form != null) form.ConstitutionDelta--; else stats.CON++; break;
            case AbilityType.INT: stats.BaseINT++; stats.INT++; break;
            case AbilityType.WIS: stats.BaseWIS++; stats.WIS++; break;
            case AbilityType.CHA: stats.BaseCHA++; stats.CHA++; break;
        }

        LevelUpCalculator.UpdateSkillPoints(session.Data);
        Debug.Log($"[LevelUpRules] Applied +1 to {ability}");
    }

    // ========== FEATS ==========

    /// <summary>
    /// The feat lists this level is asked for, in their order, with the number of picks. A monk's list may have nothing left
    /// when its turn comes: ask <see cref="HasNothingToPick"/> then, not before, because a feat of an earlier list counts.
    /// </summary>
    public static List<(LevelUpFeatSource source, int count)> FeatOffers(LevelUpSession session)
    {
        var offers = new List<(LevelUpFeatSource source, int count)>();
        LevelUpData data = session?.Data;
        if (data == null || !data.NeedsFeat || session.Stats == null)
            return offers;

        void Add(LevelUpFeatSource source, int count)
        {
            if (count > 0)
                offers.Add((source, count));
        }

        Add(LevelUpFeatSource.General, data.GeneralFeatsToSelect);
        Add(LevelUpFeatSource.FighterBonus, data.FighterBonusFeatsToSelect);
        Add(LevelUpFeatSource.MonkBonus, data.MonkBonusFeatLevelToSelect > 0 ? 1 : 0);
        Add(LevelUpFeatSource.WizardBonus, data.WizardBonusFeatsToSelect);
        return offers;
    }

    /// <summary>
    /// A monk who already has both feats of a bonus list has nothing to choose, so the level-up goes on with no feat (delegated
    /// RAW reading 2026-12-23, RULES_COVERAGE 4.1: PHB p.41 names two feats and no substitute).
    /// </summary>
    public static bool HasNothingToPick(CharacterStats stats, LevelUpFeatSource source, int monkLevel)
        => source == LevelUpFeatSource.MonkBonus && FeatDefinitions.GetMonkBonusFeatsForLevel(monkLevel, stats).Count == 0;

    /// <summary>
    /// The whole list of a source in the order it is shown, with the feats that cannot be picked (a monk's list leaves out what
    /// he has). <paramref name="monkLevel"/> names the monk's list: 1, 2 or 6.
    /// </summary>
    public static List<FeatDefinition> FeatList(CharacterStats stats, LevelUpFeatSource source, int monkLevel = 0)
    {
        switch (source)
        {
            case LevelUpFeatSource.MonkBonus: return FeatDefinitions.GetMonkBonusFeatsForLevel(monkLevel, stats);
            case LevelUpFeatSource.WizardBonus: return FeatDefinitions.GetAllWizardBonusFeats();
            case LevelUpFeatSource.FighterBonus: return FeatDefinitions.GetAllFeatsSorted().FindAll(f => f.IsFighterBonus);
            default: return FeatDefinitions.GetAllFeatsSorted();
        }
    }

    /// <summary>
    /// The feats that may be picked next from a list, after <paramref name="picked"/> (names as <see cref="ApplyFeats"/> takes
    /// them, "Weapon Focus (Longsword)"). For a feat that names a weapon, skill or school ask <see cref="FeatOptions"/>.
    /// </summary>
    public static List<FeatDefinition> FeatChoices(CharacterStats stats, LevelUpFeatSource source, int monkLevel, IList<string> picked)
    {
        if (stats == null)
            return new List<FeatDefinition>();
        SplitPicks(picked, out List<string> names, out Dictionary<string, List<string>> options);
        return FeatList(stats, source, monkLevel).FindAll(f => FeatStateOf(stats, f, source, names, options, int.MaxValue).CanPick);
    }

    /// <summary>What a feat may still name (weapons, skills or schools) after <paramref name="picked"/>; empty for a feat that names nothing.</summary>
    public static List<string> FeatOptions(CharacterStats stats, string featName, IList<string> picked)
    {
        SplitPicks(picked, out _, out Dictionary<string, List<string>> options);
        return FeatManager.GetFeatChoiceOptions(stats, featName, options);
    }

    private static void SplitPicks(IList<string> picked, out List<string> names, out Dictionary<string, List<string>> options)
    {
        names = new List<string>();
        options = new Dictionary<string, List<string>>();
        foreach (string pick in picked ?? new List<string>())
        {
            if (!FeatNameParser.TryParse(pick, out string name, out string option))
                continue;
            names.Add(name);
            if (option == null)
                continue;
            if (!options.TryGetValue(name, out List<string> list))
                options[name] = list = new List<string>();
            list.Add(option);
        }
    }

    /// <summary>
    /// Where <paramref name="feat"/> stands with the feats picked in this step (<paramref name="pickedNames"/>, bare names) and
    /// what they name (<paramref name="options"/>, by feat). <paramref name="picksInAll"/> is the number of feats the step gives.
    /// </summary>
    public static LevelUpFeatState FeatStateOf(CharacterStats stats, FeatDefinition feat, LevelUpFeatSource source,
        ICollection<string> pickedNames, IDictionary<string, List<string>> options, int picksInAll)
    {
        // Monk bonus feats bypass ALL prerequisites (PHB p.41). Other lists count the feats picked in this step, so chained
        // picks (Power Attack, then Improved Overrun) unlock.
        var state = new LevelUpFeatState
        {
            MeetsPrerequisites = source == LevelUpFeatSource.MonkBonus || MeetsPrerequisites(stats, feat, pickedNames),
            Picked = pickedNames.Contains(feat.FeatName)
        };
        // A proficiency feat whose proficiency the creature already has (a fighter's Armor Proficiency (heavy)) counts as
        // held: its class "need not select it" (PHB p.89-101; combat basics step 5, CHR-022).
        state.AlreadyHas = (!feat.CanTakeMultiple && stats.HasOwnFeat(feat.FeatName))
            || (!state.Picked && FeatManager.AlreadyHasProficiencyOf(stats, feat.FeatName));

        // A weapon, a skill (Skill Focus) or a school (Spell Focus, Greater Spell Focus) is named per taking, so the feat can
        // be picked again while one is left to name.
        bool namesOption = FeatManager.RequiresFeatChoice(feat);
        if (state.Picked && pickedNames.Count < picksInAll)
        {
            state.CanPickAgain = feat.CanTakeMultiple && namesOption
                ? HasOptionLeft(stats, feat.FeatName, options)
                : IsStackingFeat(feat); // Toughness, Extra Turning: each taking stacks (PHB p.94, p.101; CHR-008)
        }

        state.CanPick = state.MeetsPrerequisites && !state.AlreadyHas && (!state.Picked || state.CanPickAgain);
        // A weapon feat needs a weapon to name: Weapon Specialization with no Weapon Focus weapon left, say, cannot be taken.
        if (state.CanPick && !state.Picked && namesOption && !HasOptionLeft(stats, feat.FeatName, options))
            state.CanPick = false;

        if (source == LevelUpFeatSource.FighterBonus && !feat.IsFighterBonus)
        {
            state.CanPick = false;
            state.MeetsPrerequisites = false;
        }
        return state;
    }

    /// <summary>Whether the feat may still name a weapon, skill or school (<see cref="FeatManager.GetFeatChoiceOptions"/>).</summary>
    public static bool HasOptionLeft(CharacterStats stats, string featName, IDictionary<string, List<string>> options)
        => FeatManager.GetFeatChoiceOptions(stats, featName, options).Count > 0;

    /// <summary>Whether the character qualifies for the feat, the feats picked in this step included.</summary>
    public static bool MeetsPrerequisites(CharacterStats stats, FeatDefinition feat, ICollection<string> pickedNames)
        => feat != null && stats != null && WithPickedFeats(stats, pickedNames, () => feat.MeetsPrerequisites(stats));

    /// <summary>What the character lacks for the feat, the feats picked in this step included.</summary>
    public static List<string> UnmetPrerequisites(CharacterStats stats, FeatDefinition feat, ICollection<string> pickedNames)
        => feat == null || stats == null
            ? new List<string>()
            : WithPickedFeats(stats, pickedNames, () => feat.GetUnmetPrerequisites(stats));

    /// <summary>Swaps the character's feat names for a moment: a prerequisite reads them from the stats.</summary>
    private static T WithPickedFeats<T>(CharacterStats stats, ICollection<string> pickedNames, Func<T> evaluate)
    {
        HashSet<string> own = stats.Feats;
        var projected = new HashSet<string>(own ?? new HashSet<string>());
        projected.UnionWith(pickedNames);
        stats.Feats = projected;
        try
        {
            return evaluate();
        }
        finally
        {
            stats.Feats = own;
        }
    }

    /// <summary>
    /// The first pick that may not be confirmed, or null: a feat whose prerequisite was put back (<paramref name="missing"/>
    /// says what it lacks), or a taking whose weapon, skill or school lost its own (<paramref name="missing"/> is null then;
    /// <see cref="FindOptionWithUnmetPrerequisite"/>). A monk's bonus feat has none (PHB p.41).
    /// </summary>
    public static string FindUnmetPick(CharacterStats stats, LevelUpFeatSource source, IList<string> pickedNames,
        IDictionary<string, List<string>> options, out List<string> missing)
    {
        missing = null;
        if (source == LevelUpFeatSource.MonkBonus)
            return null;

        foreach (string featName in pickedNames)
        {
            FeatDefinition feat = FeatDefinitions.GetFeat(featName);
            if (feat == null || MeetsPrerequisites(stats, feat, pickedNames))
                continue;
            missing = UnmetPrerequisites(stats, feat, pickedNames);
            return featName;
        }
        return FindOptionWithUnmetPrerequisite(stats, options);
    }

    /// <summary>
    /// The first taking whose choice is no longer open, or null: each weapon, skill or school picked in this step must still be
    /// offered by <see cref="FeatManager.GetFeatChoiceOptions"/> once that taking is set aside, so a Weapon Specialization
    /// (Greataxe) whose Weapon Focus (Greataxe) was removed again is caught (PHB p.94-95, p.102). The name check
    /// (<see cref="MeetsPrerequisites"/>) cannot see it, because Weapon Focus is still there by name.
    /// </summary>
    public static string FindOptionWithUnmetPrerequisite(CharacterStats stats, IDictionary<string, List<string>> options)
    {
        if (stats == null || options == null)
            return null;
        foreach (var kvp in options)
        {
            if (kvp.Value == null)
                continue;
            for (int i = 0; i < kvp.Value.Count; i++)
            {
                var others = new Dictionary<string, List<string>>();
                foreach (var other in options)
                    others[other.Key] = other.Value == null ? new List<string>() : new List<string>(other.Value);
                others[kvp.Key].RemoveAt(i);
                List<string> open = FeatManager.GetFeatChoiceOptions(stats, kvp.Key, others);
                string option = kvp.Value[i];
                if (!open.Exists(o => string.Equals(o, option, StringComparison.OrdinalIgnoreCase)
                                      || FeatManager.WeaponNamesMatch(o, option)))
                    return FeatNameParser.Format(kvp.Key, option);
            }
        }
        return null;
    }

    /// <summary>
    /// A feat with no choice whose takings stack, so it may be picked again: Toughness and Extra Turning (PHB p.94, p.101;
    /// combat basics step 4, CHR-008). A feat that names a weapon or a skill is taken again with a new choice instead.
    /// </summary>
    public static bool IsStackingFeat(FeatDefinition feat)
        => feat != null && feat.CanTakeMultiple && feat.Benefit != null
           && !feat.Benefit.RequiresWeaponChoice && !feat.Benefit.RequiresSkillChoice
           && (feat.FeatName == "Toughness" || feat.FeatName == "Extra Turning");

    /// <summary>
    /// The picks as the stat-block strings <see cref="CharacterStats.AddFeat"/> reads: a feat that names something with what was
    /// picked for that taking ("Weapon Focus (Longsword)"), in pick order; every other feat bare.
    /// </summary>
    public static List<string> FormatPicks(IList<string> pickedNames, IDictionary<string, List<string>> options)
    {
        var result = new List<string>();
        if (pickedNames == null)
            return result;
        var used = new Dictionary<string, int>();
        foreach (string featName in pickedNames)
        {
            List<string> named = null;
            if (options != null && options.TryGetValue(featName, out named) && named != null)
            {
                used.TryGetValue(featName, out int index);
                if (index < named.Count)
                {
                    used[featName] = index + 1;
                    result.Add(FeatNameParser.Format(featName, named[index]));
                    continue;
                }
            }
            result.Add(featName);
        }
        return result;
    }

    /// <summary>Gives the feats picked from one list; a feat that names something comes as "Weapon Focus (Longsword)".</summary>
    public static void ApplyFeats(CharacterStats stats, IList<string> feats)
    {
        if (stats == null || feats == null)
            return;

        int hitPointsBefore = stats.FeatHPBonus;
        foreach (string featName in feats)
        {
            if (string.IsNullOrWhiteSpace(featName))
                continue;

            // "Weapon Focus (Longsword)" names its weapon; a second Toughness stacks (combat basics step 4, CHR-008).
            stats.AddFeat(featName);
            Debug.Log($"[LevelUpRules] Applied level-up feat: {featName}");
        }

        // Toughness gives its hit points at once (PHB p.101): TotalMaxHP reads the feat live, the current ones rise here (CHR-203).
        int hitPointsGained = stats.FeatHPBonus - hitPointsBefore;
        if (hitPointsGained > 0)
            stats.CurrentHP = Mathf.Min(stats.CurrentHP + hitPointsGained, stats.TotalMaxHP);
    }

    // ========== SKILLS ==========

    /// <summary>The skill points to spend at this level: the new ones and what the class's pool holds (CHR-155).</summary>
    public static int SkillPoints(LevelUpSession session)
    {
        if (session?.Data == null || session.Stats == null || session.Data.SkillPointsToAllocate <= 0)
            return 0;
        return Mathf.Max(0, session.Data.SkillPointsNew) + session.Stats.GetClassSkillPointPool(SkillClass(session));
    }

    private static string SkillClass(LevelUpSession session)
        => string.IsNullOrWhiteSpace(session.AdvancingClass) ? "Fighter" : session.AdvancingClass;

    /// <summary>
    /// Lends the level's skill points to the character's counters: until <see cref="CloseSkills"/>,
    /// <see cref="CharacterStats.AddSkillRank"/> and <see cref="CharacterStats.RemoveSkillRank"/> with the class of the result
    /// spend and give back these points only. Null when there is nothing to spend.
    /// </summary>
    public static LevelUpSkillPoints OpenSkills(LevelUpSession session)
    {
        int points = SkillPoints(session);
        if (points <= 0)
            return null;

        CharacterStats stats = session.Stats;
        var skills = new LevelUpSkillPoints
        {
            Stats = stats,
            ClassName = SkillClass(session),
            NewPoints = Mathf.Max(0, session.Data.SkillPointsNew),
            PoolPoints = stats.GetClassSkillPointPool(SkillClass(session)),
            TotalBefore = stats.TotalSkillPoints,
            AvailableBefore = stats.AvailableSkillPoints
        };
        stats.TotalSkillPoints = points;
        stats.AvailableSkillPoints = points;
        Debug.Log($"[LevelUpRules] Skill points of {stats.CharacterName}: {skills.NewPoints} new + {skills.PoolPoints} {skills.ClassName} pool.");
        return skills;
    }

    /// <summary>What was not spent goes to the class's pool; the character's total grows by the new points only.</summary>
    public static void CloseSkills(LevelUpSkillPoints skills)
    {
        CharacterStats stats = skills.Stats;
        int unspent = Mathf.Max(0, stats.AvailableSkillPoints);
        stats.SetClassSkillPointPool(skills.ClassName, unspent);
        stats.TotalSkillPoints = skills.TotalBefore + skills.NewPoints;
        stats.AvailableSkillPoints = skills.AvailableBefore;
        Debug.Log($"[LevelUpRules] Saved {unspent} unspent points to the {skills.ClassName} pool.");
    }

    /// <summary>
    /// Buys <paramref name="ranks"/> (skill name, ranks to add) with the level's points, as far as the points and the rank cap
    /// allow, and keeps the rest in the class's pool.
    /// </summary>
    public static void ApplySkills(LevelUpSession session, IDictionary<string, int> ranks)
    {
        LevelUpSkillPoints skills = OpenSkills(session);
        if (skills == null)
            return;
        foreach (KeyValuePair<string, int> skill in ranks ?? new Dictionary<string, int>())
        {
            for (int i = 0; i < skill.Value && skills.Stats.AddSkillRank(skill.Key, skills.ClassName); i++) { }
        }
        CloseSkills(skills);
    }

    // ========== A NEW WIZARD'S SCHOOL AND FAMILIAR ==========

    /// <summary>Whether this is the first wizard level, which asks for a specialization and a familiar (PHB p.55-57).</summary>
    public static bool NeedsWizardChoices(LevelUpSession session)
        => session?.Stats != null && IsClass(session.Data?.SelectedClassName, "Wizard") && session.Stats.GetClassLevel("Wizard") == 1;

    /// <summary>Null is a generalist.</summary>
    public static void ApplySpecialization(LevelUpSession session, WizardSpecialization specialization)
    {
        session.Stats.WizardSpecialization = specialization ?? WizardSpecialization.CreateGeneralist();
        session.Stats.WizardSpecialization.Normalize();
    }

    /// <summary>Null is no familiar.</summary>
    public static void ApplyFamiliar(LevelUpSession session, WizardFamiliar familiar)
        => session.Stats.ApplyWizardFamiliar(familiar ?? WizardFamiliar.CreateNone());

    // ========== DOMAINS ==========

    /// <summary>Whether a cleric level is taken and no domain is chosen yet.</summary>
    public static bool NeedsDomains(LevelUpSession session)
        => session?.Stats != null && IsClass(session.AdvancingClass, "Cleric")
           && (session.Stats.ChosenDomains == null || session.Stats.ChosenDomains.Count == 0);

    /// <summary>The domains of the cleric's deity (PHB p.32), or all of them by name without a deity.</summary>
    public static List<string> DomainChoices(CharacterStats stats)
    {
        DomainDatabase.Init();
        DeityDatabase.Init();

        DeityData deity = string.IsNullOrWhiteSpace(stats.DeityId) ? null : DeityDatabase.GetDeity(stats.DeityId);
        if (deity != null && deity.Domains != null && deity.Domains.Count > 0)
            return deity.Domains.Where(d => !string.IsNullOrWhiteSpace(d)).Distinct().ToList();

        return DomainDatabase.GetAllDomains()
            .Where(d => d != null && !string.IsNullOrWhiteSpace(d.Name))
            .Select(d => d.Name)
            .Distinct()
            .OrderBy(n => n)
            .ToList();
    }

    public static void ApplyDomains(LevelUpSession session, IList<string> domains)
    {
        session.Stats.ChosenDomains = new List<string>(domains ?? new List<string>());
        SpellcastingComponent spellcasting = session.Character.Spellcasting;
        if (spellcasting != null)
            spellcasting.RefreshSpellSlots();
    }

    // ========== SPELLS ==========

    /// <summary>
    /// Whether the level goes through the spell step: a level of a class with spells from 1st level. Paladins and rangers are
    /// not among them: they choose nothing here.
    /// </summary>
    public static bool NeedsSpellStep(LevelUpSession session)
        => session?.Data != null && session.Data.NeedsSpellSelection && session.Stats != null && CastsFromFirstLevel(session.AdvancingClass);

    private static bool CastsFromFirstLevel(string className)
        => IsClass(className, "Wizard") || IsClass(className, "Cleric") || IsClass(className, "Druid")
           || IsClass(className, "Sorcerer") || IsClass(className, "Bard");

    private static bool IsClass(string className, string expected) => string.Equals(className, expected, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The character's spellcasting with the slots of the new level, made when his first caster level comes. A new wizard's
    /// book holds the cantrips only: she chooses its other spells (<see cref="SpellOffer(LevelUpSession)"/>).
    /// </summary>
    public static SpellcastingComponent EnsureSpellcasting(LevelUpSession session)
    {
        if (session?.Stats == null)
            return null;

        SpellcastingComponent spellcasting = session.Character.Spellcasting;
        if (!CastsFromFirstLevel(session.AdvancingClass))
            return spellcasting;

        bool created = spellcasting == null;
        int wizardSpellsBefore = created ? 0 : spellcasting.GetKnownSpellsForClass("Wizard").Count;
        if (created)
        {
            spellcasting = session.Character.gameObject.AddComponent<SpellcastingComponent>();
            spellcasting.Init(session.Stats);
            Debug.Log($"[LevelUpRules] Added SpellcastingComponent for {NameOf(session.Character)}.");
        }

        spellcasting.RefreshSpellSlots();

        if (IsClass(session.AdvancingClass, "Wizard")
            && (IsFirstWizardLevel(session.Stats) || created || wizardSpellsBefore == 0))
        {
            spellcasting.ResetKnownSpellsForClass("Wizard", keepCantrips: true);
            spellcasting.ClearPreparedSpells();
        }
        return spellcasting;
    }

    public static bool IsFirstWizardLevel(CharacterStats stats) => stats != null && stats.GetClassLevel("Wizard") == 1;

    /// <summary>The 1st-level spells of a new wizard's book: 3 and the Intelligence modifier (PHB p.57).</summary>
    public static int FirstSpellbookCount(int intModifier) => Mathf.Max(1, 3 + intModifier);

    /// <summary>
    /// The spells a wizard level adds to the book: the first ones, then two at each level (PHB p.57). The first ones count by the lasting
    /// Intelligence, as the level's skill points do: they stay in the book when a spell, an item or ability damage has ended.
    /// </summary>
    public static int WizardSpellCount(CharacterStats stats)
    {
        if (stats == null)
            return 0;
        return IsFirstWizardLevel(stats) ? FirstSpellbookCount(CharacterStats.GetAbilityModifier(stats.LastingAbilityScore(AbilityType.INT))) : 2;
    }

    /// <summary>Whether a wizard of this specialization may not learn the spell. Null is a generalist.</summary>
    public static bool IsProhibited(WizardSpecialization specialization, SpellData spell)
        => spell != null && specialization != null && !specialization.IsGeneralist
           && specialization.IsProhibitedSchool(WizardSpecialization.NormalizeSchoolName(spell.School));

    /// <summary>The spells this level may add. Call <see cref="EnsureSpellcasting"/> first.</summary>
    public static LevelUpSpellOffer SpellOffer(LevelUpSession session) => SpellOffer(session?.Character, session?.AdvancingClass);

    /// <summary>As above, for a character whose level in <paramref name="className"/> is applied. A class that chooses no spells gets an empty offer.</summary>
    public static LevelUpSpellOffer SpellOffer(CharacterController character, string className)
    {
        var offer = new LevelUpSpellOffer { ClassName = className };
        if (character == null || character.Stats == null || character.Spellcasting == null)
            return offer;

        SpellDatabase.Init();
        if (IsClass(className, "Wizard"))
            OfferWizardSpells(offer, character);
        else if (IsClass(className, "Sorcerer") || IsClass(className, "Bard"))
            OfferSpellsKnown(offer, character);

        if (offer.Count > 0)
            Debug.Log($"[LevelUpRules] {NameOf(character)} ({className}) knows {offer.Known.Count} spells and picks {offer.Count} of levels {string.Join(",", offer.SpellLevels)}");
        return offer;
    }

    private static void OfferWizardSpells(LevelUpSpellOffer offer, CharacterController character)
    {
        offer.ClassName = "Wizard";
        WizardSpecialization specialization = character.Stats.WizardSpecialization ?? WizardSpecialization.CreateGeneralist();
        specialization.Normalize();

        NoteKnownSpells(offer, character.Spellcasting);
        offer.FirstSpellbook = IsFirstWizardLevel(character.Stats);
        if (offer.FirstSpellbook)
            offer.SpellLevels.Add(1);
        else
            AddWizardSpellLevels(offer.SpellLevels, character.Spellcasting);

        offer.Spells = SortedSpells(offer, "Wizard", s => !IsProhibited(specialization, s));
        // Never more spells than the list still holds: the window has no way back, so its Confirm must be reachable.
        offer.Count = Mathf.Min(WizardSpellCount(character.Stats), offer.Spells.Count(s => !offer.IsKnown(s)));
    }

    /// <summary>The spell levels with a slot; without any, level 0.</summary>
    private static void AddWizardSpellLevels(SortedSet<int> levels, SpellcastingComponent spellcasting)
    {
        for (int level = 0; level <= Mathf.Max(0, spellcasting.GetHighestSlotLevel()); level++)
        {
            if (spellcasting.GetSpellSlotsPerDay(level) > 0)
                levels.Add(level);
        }

        if (levels.Count == 0)
            levels.Add(0);
    }

    /// <summary>
    /// A sorcerer's or bard's new spells known: the open places of each level's own number, for the class that levelled up (a
    /// bard / sorcerer learns each class's spells; SPL-011), so each place takes a spell of that level only (SPL-531).
    /// </summary>
    private static void OfferSpellsKnown(LevelUpSpellOffer offer, CharacterController character)
    {
        string className = offer.ClassName;
        NoteKnownSpells(offer, character.Spellcasting);

        SpontaneousCastingData known = character.Spellcasting.GetSpontaneousData(className);
        if (known == null)
            return;

        for (int level = 0; level <= 9; level++)
        {
            int open = known.GetAvailableSlots(level);
            // A level whose list holds fewer new spells than open places asks for those only, so Confirm stays reachable.
            if (open > 0)
            {
                open = Mathf.Min(open, SpellDatabase.GetSpellsForClassAtLevel(className, level)
                    .Where(s => s != null && !offer.IsKnown(s)).Select(s => s.SpellId).Distinct().Count());
            }
            if (open <= 0)
                continue;

            offer.Count += open;
            offer.PicksByLevel[level] = open;
            offer.SpellLevels.Add(level);
        }

        if (offer.Count > 0)
            offer.Spells = SortedSpells(offer, className, s => true);
    }

    /// <summary>
    /// The spells the advancing class already knows. Only that class's own list counts: each class of a multiclass character has
    /// its own spells (PHB p.59), so a cleric's spell can still go into her wizard's spellbook, and a wizard's cantrip can still
    /// be a sorcerer's spell known (SPL-529).
    /// </summary>
    private static void NoteKnownSpells(LevelUpSpellOffer offer, SpellcastingComponent spellcasting)
    {
        SpontaneousCastingData spontaneous = spellcasting.GetSpontaneousData(offer.ClassName);
        IEnumerable<string> known = spontaneous != null
            ? spontaneous.GetAllKnownSpellIds()
            : spellcasting.GetKnownSpellsForClass(offer.ClassName).Select(s => s.SpellId);
        offer.Known.UnionWith(known.Where(id => !string.IsNullOrWhiteSpace(id)));
    }

    private static List<SpellData> SortedSpells(LevelUpSpellOffer offer, string className, Func<SpellData, bool> allowed)
        => offer.SpellLevels
            .SelectMany(level => SpellDatabase.GetSpellsForClassAtLevel(className, level))
            .Where(s => s != null && allowed(s))
            .GroupBy(s => s.SpellId)
            .Select(g => g.First())
            .OrderBy(s => offer.LevelOf(s))
            .ThenBy(s => s.Name)
            .ToList();

    /// <summary>The spells picked from <see cref="SpellOffer(LevelUpSession)"/> go into the class's own list (or book).</summary>
    public static void ApplySpells(LevelUpSession session, IList<string> spellIds)
    {
        if (session?.Character == null || spellIds == null || spellIds.Count == 0)
            return;

        SpellcastingComponent spellcasting = session.Character.Spellcasting;
        if (spellcasting == null)
        {
            Debug.LogWarning("[LevelUpRules] No SpellcastingComponent found while applying level-up spells.");
            return;
        }

        SpellDatabase.Init();
        foreach (string spellId in spellIds)
        {
            if (!string.IsNullOrWhiteSpace(spellId))
                spellcasting.LearnSpellForClass(session.AdvancingClass, spellId);
        }
        Debug.Log($"[LevelUpRules] {NameOf(session.Character)} learned as a {session.AdvancingClass}: {string.Join(", ", spellIds)}");
    }

    private static string NameOf(CharacterController character)
        => !string.IsNullOrWhiteSpace(character.Stats?.CharacterName) ? character.Stats.CharacterName : character.name;
}
