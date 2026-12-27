using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reuses character creation selection panels during post-combat level-up: after the class and the ability score
/// (<see cref="LevelUpUI"/>) it asks the ranger's choices, the feats, the skills, a new wizard's school and familiar and the
/// spells, one panel after the other. It holds the order and the texts; every rule is in <see cref="LevelUpRules"/>.
/// </summary>
public class CharacterCreationManager : MonoBehaviour
{
    private LevelUpSession _session;
    private Action _levelUpCompleteCallback;

    private FeatSelectionUI _featSelectionUI;
    private SkillsUIPanel _skillsUI;
    private SpellSelectionUI _spellSelectionUI;
    private DomainSelectionUI _domainSelectionUI;
    private WizardSpecializationUI _wizardSpecializationUI;
    private FamiliarSelectionUI _familiarSelectionUI;
    private bool _domainSelectionAttemptedThisFlow;

    /// <summary>
    /// Existing/new-character creation entry point (placeholder for compatibility).
    /// </summary>
    public void StartCharacterCreation(Action onComplete)
    {
        onComplete?.Invoke();
    }

    /// <summary>
    /// Starts level-up flow using existing character creation components.
    /// </summary>
    public void StartLevelUpFlow(LevelUpSession session, Action onComplete)
    {
        if (session?.Stats == null)
        {
            Debug.LogWarning("[CharacterCreationManager] StartLevelUpFlow called with null character/stats.");
            onComplete?.Invoke();
            return;
        }

        _session = session;
        _session.Data ??= new LevelUpData { Character = session.Character };
        _levelUpCompleteCallback = onComplete;
        _domainSelectionAttemptedThisFlow = false;

        Debug.Log($"[CharacterCreationManager] Starting level-up flow for {_session.Stats.CharacterName} (level {_session.Stats.Level})");

        // The ranger's choices come first: his combat style feats count as prerequisites while the style applies, and PHB
        // p.87 lets a character take a feat at the level he gains its prerequisite (CHR-020).
        ShowRangerChoices(() => ShowFeatSelection(LevelUpRules.FeatOffers(_session), 0));
    }

    /// <summary>Asks the feat lists from <paramref name="index"/> on, one after the other, then the skills.</summary>
    private void ShowFeatSelection(List<(LevelUpFeatSource source, int count)> offers, int index)
    {
        if (index >= offers.Count)
        {
            ShowSkillSelection();
            return;
        }

        LevelUpFeatSource source = offers[index].source;
        int count = offers[index].count;
        int monkLevel = source == LevelUpFeatSource.MonkBonus ? _session.Data.MonkBonusFeatLevelToSelect : 0;
        CharacterStats stats = _session.Stats;

        FeatSelectionUI featUI = FindOrCreateFeatSelectionUI();
        if (featUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] FeatSelectionUI unavailable. Skipping feat step.");
            ShowFeatSelection(offers, index + 1);
            return;
        }

        if (LevelUpRules.HasNothingToPick(stats, source, monkLevel))
        {
            Debug.Log($"[CharacterCreationManager] {stats.CharacterName} already has every monk bonus feat of level {monkLevel}; no pick.");
            ShowFeatSelection(offers, index + 1);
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

        featUI.OnFeatsConfirmed = selected =>
        {
            LevelUpRules.ApplyFeats(stats, selected);
            ShowFeatSelection(offers, index + 1);
        };
        featUI.OpenForSelection(
            stats,
            count,
            fighterBonusOnly: source == LevelUpFeatSource.FighterBonus,
            title: title,
            subtitle: subtitle,
            monkBonusLevel: monkLevel,
            wizardBonus: source == LevelUpFeatSource.WizardBonus,
            allowCancel: false);
    }

    private void ShowSkillSelection()
    {
        if (LevelUpRules.SkillPoints(_session) <= 0)
        {
            ShowWizardLevelOneChoices();
            return;
        }

        SkillsUIPanel skillsUI = FindOrCreateSkillSelectionUI();
        if (skillsUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] SkillsUIPanel unavailable. Skipping skill step.");
            ShowWizardLevelOneChoices();
            return;
        }

        skillsUI.ShowForLevelUp(_session, ShowWizardLevelOneChoices);
    }

    private void ShowWizardLevelOneChoices()
    {
        if (LevelUpRules.NeedsWizardChoices(_session))
            ShowWizardSpecializationSelection();
        else
            ShowSpellSelection();
    }

    /// <summary>
    /// A ranger's choices due at his new ranger level (PHB p.47-48; CHR-020): the combat style at 2nd and a favored enemy
    /// at 1st, 5th, 10th... with its +2 increase. Any choice still pending from creation is asked here too. Asked
    /// before feat selection, then continues with <paramref name="next"/>.
    /// </summary>
    private void ShowRangerChoices(Action next)
    {
        CharacterStats stats = _session.Stats;
        if (!RangerRules.HasPendingChoices(stats))
        {
            next?.Invoke();
            return;
        }

        RangerFeatureSelectionUI rangerUI = FindOrCreateRangerFeatureSelectionUI();
        if (rangerUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] RangerFeatureSelectionUI unavailable. The ranger choices stay pending.");
            next?.Invoke();
            return;
        }

        stats.RangerFavoredEnemies ??= new FavoredEnemyData();
        stats.RangerCombatStyle ??= new CombatStyleData();
        rangerUI.Show(stats.CharacterName, stats.RangerLevel, stats.RangerFavoredEnemies, stats.RangerCombatStyle, next);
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

    private void ShowWizardSpecializationSelection()
    {
        WizardSpecializationUI specializationUI = FindOrCreateWizardSpecializationUI();
        if (specializationUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] WizardSpecializationUI unavailable. Defaulting to generalist.");
            LevelUpRules.ApplySpecialization(_session, null);
            ShowWizardFamiliarSelection();
            return;
        }

        WizardSpecialization initial = _session.Stats.WizardSpecialization ?? WizardSpecialization.CreateGeneralist();
        specializationUI.Show(initial, selected =>
        {
            LevelUpRules.ApplySpecialization(_session, selected);
            ShowWizardFamiliarSelection();
        });
    }

    private void ShowWizardFamiliarSelection()
    {
        FamiliarSelectionUI familiarUI = FindOrCreateFamiliarSelectionUI();
        if (familiarUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] FamiliarSelectionUI unavailable. Defaulting to no familiar.");
            LevelUpRules.ApplyFamiliar(_session, null);
            ShowSpellSelection();
            return;
        }

        WizardFamiliar initial = _session.Stats.WizardFamiliar ?? WizardFamiliar.CreateNone();
        familiarUI.Show(initial, selected =>
        {
            LevelUpRules.ApplyFamiliar(_session, selected);
            ShowSpellSelection();
        });
    }

    private void ShowDomainSelection()
    {
        DomainSelectionUI domainUI = FindOrCreateDomainSelectionUI();
        if (domainUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] DomainSelectionUI unavailable. Continuing without changes.");
            ShowSpellSelection();
            return;
        }

        domainUI.Show(_session.Character, LevelUpRules.DomainsToChoose, selectedDomains =>
        {
            LevelUpRules.ApplyDomains(_session, selectedDomains);
            Debug.Log($"[CharacterCreation] Domains selected: {string.Join(", ", _session.Stats.ChosenDomains)}");
            ShowSpellSelection();
        });
    }

    private void ShowSpellSelection()
    {
        if (!LevelUpRules.NeedsSpellStep(_session))
        {
            CompleteLevelUp();
            return;
        }

        // Before the domains: their slots are made anew when they are chosen.
        LevelUpRules.EnsureSpellcasting(_session);

        if (LevelUpRules.NeedsDomains(_session) && !_domainSelectionAttemptedThisFlow)
        {
            _domainSelectionAttemptedThisFlow = true;
            ShowDomainSelection();
            return;
        }

        SpellSelectionUI spellUI = FindOrCreateSpellSelectionUI();
        if (spellUI == null)
        {
            Debug.LogWarning("[CharacterCreationManager] SpellSelectionUI unavailable. Skipping spell step.");
            CompleteLevelUp();
            return;
        }

        spellUI.ShowForLevelUp(_session.Character, _session.AdvancingClass, selectedSpellIds =>
        {
            LevelUpRules.ApplySpells(_session, selectedSpellIds);
            CompleteLevelUp();
        });
    }

    private void CompleteLevelUp()
    {
        Debug.Log($"[CharacterCreationManager] Level-up flow complete for {_session.Stats.CharacterName}");
        LevelUpRules.Finish(_session); // the caller asks whether another level is waiting (LevelUpUI)

        Action callback = _levelUpCompleteCallback;
        _session = null;
        _levelUpCompleteCallback = null;
        _domainSelectionAttemptedThisFlow = false;

        callback?.Invoke();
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
