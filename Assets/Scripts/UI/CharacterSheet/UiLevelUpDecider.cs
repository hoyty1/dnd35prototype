using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// The player's answers to a level-up (gameplay loop step 7): <see cref="LevelUpUI"/> asks for the class and the ability score,
/// the panels of <see cref="CharacterCreationManager"/> for the rest. A panel that cannot be built leaves its choice out, so
/// that the game goes on.
/// </summary>
public sealed class UiLevelUpDecider : ILevelUpDecider
{
    private readonly LevelUpUI _window;
    private CharacterCreationManager _panels;

    public UiLevelUpDecider(LevelUpUI window) => _window = window;

    /// <summary>Without the level-up window, for a level whose class is applied (<see cref="LevelUpFlow.RunChoices"/>).</summary>
    public UiLevelUpDecider(CharacterCreationManager panels) => _panels = panels;

    /// <summary>A decider on the scene's level-up window, which is built when there is none; null without a canvas.</summary>
    public static UiLevelUpDecider Find()
    {
        LevelUpUI window = Object.FindObjectOfType<LevelUpUI>();
        if (window == null)
        {
            Canvas canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                Debug.LogError("[LevelUp] No Canvas found!");
                return null;
            }
            window = UiPostFightDecider.CreateFullScreen<LevelUpUI>("LevelUpUI", canvas);
            Debug.Log("[LevelUp] LevelUpUI created");
        }
        return new UiLevelUpDecider(window);
    }

    public bool IsSynchronous => false;

    public void ChooseClass(LevelUpSession session, List<string> classes, Action<string> answer) => _window.ShowClassChoice(session, classes, answer);

    public void ChooseAbility(LevelUpSession session, Action<AbilityType> answer) => _window.ShowAbilityChoice(session, answer);

    public void MakeRangerChoices(LevelUpSession session, Action done) => WithPanels(p => p.ShowRangerChoices(session, done), done);

    public void ChooseFeats(LevelUpSession session, LevelUpFeatSource source, int count, int monkLevel, Action<IList<string>> answer)
        => WithPanels(p => p.ShowFeatSelection(session, source, count, monkLevel, answer), () => answer(null));

    public void SpendSkillPoints(LevelUpSession session, Action done) => WithPanels(p => p.ShowSkillSelection(session, done), done);

    public void ChooseSpecialization(LevelUpSession session, Action<WizardSpecialization> answer)
        => WithPanels(p => p.ShowWizardSpecializationSelection(session, answer), () => answer(null));

    public void ChooseFamiliar(LevelUpSession session, Action<WizardFamiliar> answer)
        => WithPanels(p => p.ShowWizardFamiliarSelection(session, answer), () => answer(null));

    public void ChooseDomains(LevelUpSession session, int count, Action<IList<string>> answer)
        => WithPanels(p => p.ShowDomainSelection(session, count, answer), () => answer(null));

    public void ChooseSpells(LevelUpSession session, LevelUpSpellOffer offer, Action<IList<string>> answer)
        => WithPanels(p => p.ShowSpellSelection(session, offer, answer), () => answer(null));

    /// <summary>The new slots stay open: the player fills them on the preparation screen.</summary>
    public void PrepareSpells(LevelUpSession session, Action done) => done();

    private void WithPanels(Action<CharacterCreationManager> show, Action without)
    {
        if (_panels == null)
            _panels = _window.GetOrCreateCharacterCreationManager();
        if (_panels != null)
        {
            show(_panels);
            return;
        }
        Debug.LogWarning("[LevelUp] CharacterCreationManager unavailable: a choice is left out.");
        without();
    }
}
