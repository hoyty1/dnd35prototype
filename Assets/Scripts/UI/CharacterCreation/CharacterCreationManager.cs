using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The selection panels of character creation, one method for each choice of a level-up they serve
/// (<see cref="UiLevelUpDecider"/>). It holds the texts and builds a panel when it is first needed; the order of the choices is
/// in <see cref="LevelUpFlow"/>, every rule in <see cref="LevelUpRules"/>. A panel that cannot be built answers with nothing.
/// </summary>
public class CharacterCreationManager : MonoBehaviour
{
    private FeatSelectionUI _featSelectionUI;
    private SkillsUIPanel _skillsUI;
    private SpellSelectionUI _spellSelectionUI;
    private DomainSelectionUI _domainSelectionUI;
    private WizardSpecializationUI _wizardSpecializationUI;
    private FamiliarSelectionUI _familiarSelectionUI;

    /// <summary>
    /// Existing/new-character creation entry point (placeholder for compatibility).
    /// </summary>
    public void StartCharacterCreation(Action onComplete)
    {
        onComplete?.Invoke();
    }

    /// <summary>The picker for one feat list of the level.</summary>
    public void ShowFeatSelection(LevelUpSession session, LevelUpFeatSource source, int count, int monkLevel, Action<IList<string>> answer)
    {
        FeatSelectionUI featUI = FindOrCreateFeatSelectionUI();
        if (featUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] FeatSelectionUI unavailable. Skipping feat step.");
            answer(null);
            return;
        }

        string title, subtitle;
        switch (source)
        {
            case LevelUpFeatSource.FighterBonus:
                title = count == 1 ? "Select Fighter Bonus Feat" : $"Select {count} Fighter Bonus Feats";
                subtitle = "Bonus feats from Fighter class level progression.";
                break;
            case LevelUpFeatSource.MonkBonus:
                title = $"Select Monk Bonus Feat (Level {monkLevel})";
                subtitle = "Monk bonus feat from Monk class level progression.";
                break;
            case LevelUpFeatSource.WizardBonus:
                title = count == 1 ? "Select Wizard Bonus Feat" : $"Select {count} Wizard Bonus Feats";
                subtitle = "Bonus feats from Wizard class level progression (metamagic/item creation/spell mastery).";
                break;
            default:
                title = count == 1 ? "Select Level-Up Feat" : $"Select {count} Level-Up Feats";
                subtitle = "General feats from total character level progression.";
                break;
        }

        featUI.OnFeatsConfirmed = selected => answer(selected);
        featUI.OpenForSelection(
            session.Stats,
            count,
            fighterBonusOnly: source == LevelUpFeatSource.FighterBonus,
            title: title,
            subtitle: subtitle,
            monkBonusLevel: monkLevel,
            wizardBonus: source == LevelUpFeatSource.WizardBonus,
            allowCancel: false);
    }

    /// <summary>The skill rows; the points are spent on the character while the panel is open.</summary>
    public void ShowSkillSelection(LevelUpSession session, Action done)
    {
        SkillsUIPanel skillsUI = FindOrCreateSkillSelectionUI();
        if (skillsUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] SkillsUIPanel unavailable. Skipping skill step.");
            done();
            return;
        }

        skillsUI.ShowForLevelUp(session, done);
    }

    /// <summary>
    /// A ranger's choices due at his new ranger level (PHB p.47-48; CHR-020): the combat style at 2nd and a favored enemy
    /// at 1st, 5th, 10th... with its +2 increase.
    /// </summary>
    public void ShowRangerChoices(LevelUpSession session, Action done)
    {
        RangerFeatureSelectionUI rangerUI = FindOrCreateRangerFeatureSelectionUI();
        if (rangerUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] RangerFeatureSelectionUI unavailable. The ranger choices stay pending.");
            done();
            return;
        }

        CharacterStats stats = session.Stats;
        rangerUI.Show(stats.CharacterName, stats.RangerLevel, stats.RangerFavoredEnemies, stats.RangerCombatStyle, done);
    }

    private RangerFeatureSelectionUI FindOrCreateRangerFeatureSelectionUI()
    {
        RangerFeatureSelectionUI existing = FindAnyObjectByType<RangerFeatureSelectionUI>();
        if (existing != null)
            return existing;

        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null)
            return null;

        GameObject uiObj = new GameObject("RangerFeatureSelectionUI", typeof(RectTransform));
        uiObj.transform.SetParent(canvas.transform, false);
        RangerFeatureSelectionUI ui = uiObj.AddComponent<RangerFeatureSelectionUI>();
        ui.BuildUI(canvas);
        return ui;
    }

    /// <summary>The school of a new wizard.</summary>
    public void ShowWizardSpecializationSelection(LevelUpSession session, Action<WizardSpecialization> answer)
    {
        WizardSpecializationUI specializationUI = FindOrCreateWizardSpecializationUI();
        if (specializationUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] WizardSpecializationUI unavailable. Defaulting to generalist.");
            answer(null);
            return;
        }

        specializationUI.Show(session.Stats.WizardSpecialization ?? WizardSpecialization.CreateGeneralist(), selected => answer(selected));
    }

    /// <summary>The familiar of a new wizard.</summary>
    public void ShowWizardFamiliarSelection(LevelUpSession session, Action<WizardFamiliar> answer)
    {
        FamiliarSelectionUI familiarUI = FindOrCreateFamiliarSelectionUI();
        if (familiarUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] FamiliarSelectionUI unavailable. Defaulting to no familiar.");
            answer(null);
            return;
        }

        familiarUI.Show(session.Stats.WizardFamiliar ?? WizardFamiliar.CreateNone(), selected => answer(selected));
    }

    /// <summary>The domains of a new cleric.</summary>
    public void ShowDomainSelection(LevelUpSession session, int count, Action<IList<string>> answer)
    {
        DomainSelectionUI domainUI = FindOrCreateDomainSelectionUI();
        if (domainUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] DomainSelectionUI unavailable. Continuing without changes.");
            answer(null);
            return;
        }

        domainUI.Show(session.Character, count, selected => answer(selected));
    }

    /// <summary>The spells a wizard, sorcerer or bard adds.</summary>
    public void ShowSpellSelection(LevelUpSession session, LevelUpSpellOffer offer, Action<IList<string>> answer)
    {
        SpellSelectionUI spellUI = FindOrCreateSpellSelectionUI();
        if (spellUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] SpellSelectionUI unavailable. Skipping spell step.");
            answer(null);
            return;
        }

        spellUI.ShowForLevelUp(session.Character, offer, selected => answer(selected));
    }

    private FeatSelectionUI FindOrCreateFeatSelectionUI()
    {
        if (_featSelectionUI != null)
            return _featSelectionUI;

        _featSelectionUI = FindObjectOfType<FeatSelectionUI>();
        if (_featSelectionUI != null)
            return _featSelectionUI;

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
            return null;

        GameObject uiObj = new GameObject("FeatSelectionUI", typeof(RectTransform));
        uiObj.transform.SetParent(canvas.transform, false);
        _featSelectionUI = uiObj.AddComponent<FeatSelectionUI>();
        _featSelectionUI.BuildUI(canvas);
        return _featSelectionUI;
    }

    private SkillsUIPanel FindOrCreateSkillSelectionUI()
    {
        if (_skillsUI != null)
            return _skillsUI;

        _skillsUI = FindObjectOfType<SkillsUIPanel>();
        if (_skillsUI != null)
            return _skillsUI;

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
            return null;

        GameObject uiObj = new GameObject("SkillsUIPanel", typeof(RectTransform));
        uiObj.transform.SetParent(canvas.transform, false);
        _skillsUI = uiObj.AddComponent<SkillsUIPanel>();
        _skillsUI.BuildUI(canvas);
        return _skillsUI;
    }

    private SpellSelectionUI FindOrCreateSpellSelectionUI()
    {
        if (_spellSelectionUI != null)
            return _spellSelectionUI;

        _spellSelectionUI = FindObjectOfType<SpellSelectionUI>();
        if (_spellSelectionUI != null)
            return _spellSelectionUI;

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
            return null;

        GameObject uiObj = new GameObject("SpellSelectionUI", typeof(RectTransform));
        uiObj.transform.SetParent(canvas.transform, false);
        _spellSelectionUI = uiObj.AddComponent<SpellSelectionUI>();
        _spellSelectionUI.BuildUI(canvas);
        return _spellSelectionUI;
    }

    private DomainSelectionUI FindOrCreateDomainSelectionUI()
    {
        if (_domainSelectionUI != null)
            return _domainSelectionUI;

        _domainSelectionUI = FindObjectOfType<DomainSelectionUI>();
        if (_domainSelectionUI != null)
            return _domainSelectionUI;

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
            return null;

        GameObject uiObj = new GameObject("DomainSelectionUI", typeof(RectTransform));
        uiObj.transform.SetParent(canvas.transform, false);
        _domainSelectionUI = uiObj.AddComponent<DomainSelectionUI>();
        _domainSelectionUI.BuildUI(canvas);
        return _domainSelectionUI;
    }

    private WizardSpecializationUI FindOrCreateWizardSpecializationUI()
    {
        if (_wizardSpecializationUI != null)
            return _wizardSpecializationUI;

        _wizardSpecializationUI = FindObjectOfType<WizardSpecializationUI>();
        if (_wizardSpecializationUI != null)
            return _wizardSpecializationUI;

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
            return null;

        GameObject uiObj = new GameObject("WizardSpecializationUI", typeof(RectTransform));
        uiObj.transform.SetParent(canvas.transform, false);
        _wizardSpecializationUI = uiObj.AddComponent<WizardSpecializationUI>();
        _wizardSpecializationUI.BuildUI(canvas);
        return _wizardSpecializationUI;
    }

    private FamiliarSelectionUI FindOrCreateFamiliarSelectionUI()
    {
        if (_familiarSelectionUI != null)
            return _familiarSelectionUI;

        _familiarSelectionUI = FindObjectOfType<FamiliarSelectionUI>();
        if (_familiarSelectionUI != null)
            return _familiarSelectionUI;

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
            return null;

        GameObject uiObj = new GameObject("FamiliarSelectionUI", typeof(RectTransform));
        uiObj.transform.SetParent(canvas.transform, false);
        _familiarSelectionUI = uiObj.AddComponent<FamiliarSelectionUI>();
        _familiarSelectionUI.BuildUI(canvas);
        return _familiarSelectionUI;
    }

#if UNITY_EDITOR
    /// <summary>
    /// Tests only (LevelUpGoldenTests): builds a set of selection panels of the test's own on <paramref name="canvas"/> and uses
    /// them, so the scene's panels and their callbacks stay as they were. The ranger's panel has no field here: the flow
    /// takes any one it finds.
    /// </summary>
    internal void Harness_BuildPanels(Canvas canvas)
    {
        _featSelectionUI = canvas.gameObject.AddComponent<FeatSelectionUI>();
        _featSelectionUI.BuildUI(canvas);
        _skillsUI = canvas.gameObject.AddComponent<SkillsUIPanel>();
        _skillsUI.BuildUI(canvas);
        _spellSelectionUI = canvas.gameObject.AddComponent<SpellSelectionUI>();
        _spellSelectionUI.BuildUI(canvas);
        _domainSelectionUI = canvas.gameObject.AddComponent<DomainSelectionUI>();
        _domainSelectionUI.BuildUI(canvas);
        _wizardSpecializationUI = canvas.gameObject.AddComponent<WizardSpecializationUI>();
        _wizardSpecializationUI.BuildUI(canvas);
        _familiarSelectionUI = canvas.gameObject.AddComponent<FamiliarSelectionUI>();
        _familiarSelectionUI.BuildUI(canvas);
    }
#endif
}
