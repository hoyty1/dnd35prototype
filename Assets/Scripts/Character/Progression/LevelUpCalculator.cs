using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// What a level gives. <see cref="Preview"/> asks for a class before its level is taken, <see cref="ForReachedLevel"/> after it;
/// both use one body that is told the class level, so nobody counts it twice (CHR-133).
/// </summary>
public static class LevelUpCalculator
{
    public static LevelUpData CalculateLevelUp(CharacterController character, int oldLevel, int newLevel)
    {
        CharacterStats stats = character != null ? character.Stats : null;
        string characterName = stats != null && !string.IsNullOrWhiteSpace(stats.CharacterName) ? stats.CharacterName : "Unknown";

        Debug.Log($"[LevelUp] Calculating level-up for {characterName}: {oldLevel} → {newLevel}");

        LevelUpData data = new LevelUpData
        {
            Character = character,
            OldLevel = oldLevel,
            NewLevel = newLevel
        };

        if (stats == null)
        {
            Debug.LogWarning("[LevelUp] Character has no CharacterStats component; returning minimal level-up data.");
            return data;
        }

        stats.EnsureMulticlassDataInitialized();

        ClassRegistry.Init();
        data.AvailableClasses = ClassRegistry.ClassNames != null
            ? ClassRegistry.ClassNames.ToList()
            : new List<string>();

        if (!string.IsNullOrWhiteSpace(stats.CharacterClass) && !data.AvailableClasses.Contains(stats.CharacterClass))
            data.AvailableClasses.Add(stats.CharacterClass);

        data.SelectedClassName = !string.IsNullOrWhiteSpace(stats.CharacterClass)
            ? stats.CharacterClass
            : (stats.ClassLevels.Count > 0 ? stats.ClassLevels[0].ClassName : "Fighter");

        data.XPPenaltyActive = stats.HasXPPenalty;
        data.FavoredClass = stats.FavoredClass;

        // Baseline values before class choice is applied.
        data.OldBAB = stats.BaseAttackBonus;
        data.OldFortSave = stats.FortitudeSave;
        data.OldRefSave = stats.ReflexSave;
        data.OldWillSave = stats.WillSave;

        Preview(data, data.SelectedClassName);

        data.NeedsAbilityIncrease = (newLevel % 4 == 0);

        Debug.Log($"[LevelUp] Needs: Ability={data.NeedsAbilityIncrease}, Feat={data.NeedsFeat} (General={data.GeneralFeatsToSelect}, FighterBonus={data.FighterBonusFeatsToSelect}, MonkBonusLevel={data.MonkBonusFeatLevelToSelect}, WizardBonus={data.WizardBonusFeatsToSelect}), Skills={data.SkillPointsToAllocate}, Spells={data.NeedsSpellSelection}");

        return data;
    }

    /// <summary>
    /// What the next level in <paramref name="className"/> (the present class when blank) would give: the class level is the
    /// present one + 1. For the summary; nothing is applied. The hit points, attack bonus and saves are estimates of this view.
    /// </summary>
    public static void Preview(LevelUpData data, string className)
    {
        CharacterStats stats = SelectClass(data, className);
        if (stats == null)
            return;

        string selected = data.SelectedClassName;
        int projectedClassLevel = stats.GetClassLevel(selected) + 1;

        data.HPGained = EstimateHpGain(selected, CharacterStats.GetAbilityModifier(stats.LastingAbilityScore(AbilityType.CON)), stats.AveragedHalfPointHitDice);
        data.NewBAB = stats.BaseAttackBonus + EstimateBabGain(selected, projectedClassLevel);
        data.NewFortSave = stats.CONMod + EstimateProjectedBestSave(stats, selected, projectedClassLevel, SaveKind.Fort)
            + stats.FeatFortitudeBonus + stats.EffectSaveBonus(SavingThrowType.Fortitude) + stats.ConditionFortitudeModifier;
        data.NewRefSave = stats.DEXMod + EstimateProjectedBestSave(stats, selected, projectedClassLevel, SaveKind.Ref)
            + stats.FeatReflexBonus + stats.EffectSaveBonus(SavingThrowType.Reflex) + stats.ConditionReflexModifier;
        data.NewWillSave = stats.WISMod + EstimateProjectedBestSave(stats, selected, projectedClassLevel, SaveKind.Will)
            + stats.FeatWillBonus + stats.EffectSaveBonus(SavingThrowType.Will) + stats.ConditionWillModifier;

        SetGainsOfClassLevel(data, projectedClassLevel);
    }

    /// <summary>
    /// What the level in <paramref name="className"/> gives once it is applied: the class level is the one the character has now.
    /// The estimates of <see cref="Preview"/> are left as they were.
    /// </summary>
    public static void ForReachedLevel(LevelUpData data, string className)
    {
        CharacterStats stats = SelectClass(data, className);
        if (stats != null)
            SetGainsOfClassLevel(data, stats.GetClassLevel(data.SelectedClassName));
    }

    /// <summary>Notes the class (the present one when blank); null when there is no character to ask.</summary>
    private static CharacterStats SelectClass(LevelUpData data, string className)
    {
        CharacterStats stats = data?.Character != null ? data.Character.Stats : null;
        if (stats != null)
            data.SelectedClassName = string.IsNullOrWhiteSpace(className) ? stats.CharacterClass : className;
        return stats;
    }

    private static void SetGainsOfClassLevel(LevelUpData data, int classLevel)
    {
        UpdateSkillPoints(data);

        ClassRegistry.Init();
        ICharacterClass classDef = ClassRegistry.GetClass(data.SelectedClassName);
        data.NeedsSpellSelection = classDef != null && classDef.IsSpellcaster;
        ApplyFeatProgression(data, data.SelectedClassName, classLevel);
    }

    /// <summary>
    /// The skill points of the level by the lasting Intelligence (PHB p.58; <see cref="CharacterStats.LastingAbilityScore"/>).
    /// Asked again when the level's own ability increase is applied, because that counts too. Never fourfold: only the 1st
    /// character level is (PHB p.59), and no level-up reaches it, a new class's first level included.
    /// </summary>
    public static void UpdateSkillPoints(LevelUpData data)
    {
        CharacterStats stats = data?.Character != null ? data.Character.Stats : null;
        if (stats == null)
            return;

        string className = data.SelectedClassName;
        int intModifier = CharacterStats.GetAbilityModifier(stats.LastingAbilityScore(AbilityType.INT));
        // A human's extra skill point at each level after the 1st (PHB p.13; CHR-019).
        data.SkillPointsNew = Mathf.Max(1, ClassSkillDefinitions.GetBaseSkillPointsPerLevel(className) + intModifier)
            + stats.RacialExtraSkillPoints(Mathf.Max(2, data.NewLevel));
        data.SkillPointsFromClassPool = stats.GetClassSkillPointPool(className);
        data.SkillPointsToAllocate = Mathf.Max(0, data.SkillPointsNew + data.SkillPointsFromClassPool);
    }

    private static void ApplyFeatProgression(LevelUpData data, string selectedClassName, int classLevel)
    {
        int safeTotalLevel = Mathf.Max(1, data.NewLevel);
        int safeClassLevel = Mathf.Max(1, classLevel);

        data.GeneralFeatsToSelect = NeedsFeatAtLevel(safeTotalLevel) ? 1 : 0;

        bool isFighter = string.Equals(selectedClassName, "Fighter", System.StringComparison.OrdinalIgnoreCase);
        bool isWizard = string.Equals(selectedClassName, "Wizard", System.StringComparison.OrdinalIgnoreCase);
        bool isMonk = string.Equals(selectedClassName, "Monk", System.StringComparison.OrdinalIgnoreCase);

        data.FighterBonusFeatsToSelect = (isFighter && FeatDefinitions.GetsFighterBonusFeatAtLevel(safeClassLevel)) ? 1 : 0;
        data.WizardBonusFeatsToSelect = (isWizard && FeatDefinitions.GetsWizardBonusFeatAtLevel(safeClassLevel)) ? 1 : 0;
        data.MonkBonusFeatLevelToSelect = (isMonk && GetsMonkBonusFeatAtLevel(safeClassLevel)) ? safeClassLevel : 0;

        data.NeedsFeat = data.TotalFeatsToSelect > 0;
    }

    private static bool GetsMonkBonusFeatAtLevel(int monkClassLevel)
    {
        return monkClassLevel == 1 || monkClassLevel == 2 || monkClassLevel == 6;
    }

    private enum SaveKind { Fort, Ref, Will }

    private static int EstimateProjectedBestSave(CharacterStats stats, string selectedClass, int selectedProjectedLevel, SaveKind kind)
    {
        ClassRegistry.Init();
        int best = 0;

        for (int i = 0; i < stats.ClassLevels.Count; i++)
        {
            ClassLevelEntry entry = stats.ClassLevels[i];
            if (entry == null || string.IsNullOrWhiteSpace(entry.ClassName))
                continue;

            int level = entry.Level;
            if (string.Equals(entry.ClassName, selectedClass, System.StringComparison.OrdinalIgnoreCase))
                level = selectedProjectedLevel;

            ICharacterClass classDef = ClassRegistry.GetClass(entry.ClassName);
            bool isGood = false;
            if (classDef != null)
            {
                isGood = kind == SaveKind.Fort ? classDef.GoodFortitude
                    : kind == SaveKind.Ref ? classDef.GoodReflex
                    : classDef.GoodWill;
            }

            int value = isGood ? (2 + Mathf.Max(1, level) / 2) : (Mathf.Max(1, level) / 3);
            if (value > best)
                best = value;
        }

        // New class not currently present.
        if (!stats.ClassLevels.Any(c => c != null && string.Equals(c.ClassName, selectedClass, System.StringComparison.OrdinalIgnoreCase)))
        {
            ICharacterClass classDef = ClassRegistry.GetClass(selectedClass);
            bool isGood = false;
            if (classDef != null)
                isGood = kind == SaveKind.Fort ? classDef.GoodFortitude : kind == SaveKind.Ref ? classDef.GoodReflex : classDef.GoodWill;

            int candidate = isGood ? 2 : 0;
            best = Mathf.Max(best, candidate);
        }

        return best;
    }

    private static int EstimateBabGain(string className, int newClassLevel)
    {
        // From the class definition (CHR-002), as CharacterStats.BaseAttackBonus sums it.
        int oldClassLevel = Mathf.Max(0, newClassLevel - 1);
        int oldBab = ClassProgression.GetClassBaseAttackBonus(className, oldClassLevel);
        int newBab = ClassProgression.GetClassBaseAttackBonus(className, newClassLevel);
        return Mathf.Max(0, newBab - oldBab);
    }

    /// <summary>The averaged gain: the next die of the character's pooled average (owner interpretation 2026-10-11, CRE-041).</summary>
    private static int EstimateHpGain(string className, int conMod, int halfPointDiceBefore)
    {
        int hitDie = ClassProgression.GetHitDie(className);
        return ClassProgression.HitPointsForHitDie(ClassProgression.PooledAverageHitDice(hitDie, 1, halfPointDiceBefore), conMod);
    }

    private static bool NeedsFeatAtLevel(int level)
    {
        int safeLevel = Mathf.Max(1, level);
        return FeatDefinitions.GetsGeneralFeatAtLevel(safeLevel);
    }
}
