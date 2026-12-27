using System;
using System.Collections.Generic;

/// <summary>
/// Who makes the choices of a level-up (gameplay loop step 7): windows for the player (<see cref="UiLevelUpDecider"/>), a
/// policy in the scenario harness (<c>CampaignPolicy</c>). <see cref="LevelUpFlow"/> asks the questions in their order and
/// applies the answers through <see cref="LevelUpRules"/>; a decider holds no rule, as with <see cref="ICastDecider"/>.
/// A question is asked only when there is something to choose. Its callback is called once, at once or later; until then the
/// level-up waits. An empty answer (null, or an empty list) leaves the choice out, as a window that cannot be built does.
/// </summary>
public interface ILevelUpDecider
{
    /// <summary>True when every question is answered before its call returns; a missing answer is then logged as an error.</summary>
    bool IsSynchronous { get; }

    /// <summary>The class the level is taken in, one of <paramref name="classes"/>; null is the present class.</summary>
    void ChooseClass(LevelUpSession session, List<string> classes, Action<string> answer);

    /// <summary>The score raised by 1.</summary>
    void ChooseAbility(LevelUpSession session, Action<AbilityType> answer);

    /// <summary>
    /// The ranger's favored enemies and combat style that are due (<see cref="RangerRules.HasPendingChoices"/>), written to the
    /// character through RangerRules.TryApplyFavoredEnemySelection and TryChooseCombatStyle before <paramref name="done"/>.
    /// </summary>
    void MakeRangerChoices(LevelUpSession session, Action done);

    /// <summary>
    /// <paramref name="count"/> feats of one list (<see cref="LevelUpRules.FeatChoices"/>), as <see cref="LevelUpRules.ApplyFeats"/>
    /// takes them. <paramref name="monkLevel"/> names the monk's list and is 0 for the others.
    /// </summary>
    void ChooseFeats(LevelUpSession session, LevelUpFeatSource source, int count, int monkLevel, Action<IList<string>> answer);

    /// <summary>
    /// The level's skill points, spent on the character before <paramref name="done"/> between
    /// <see cref="LevelUpRules.OpenSkills"/> and <see cref="LevelUpRules.CloseSkills"/>, or by <see cref="LevelUpRules.ApplySkills"/>.
    /// </summary>
    void SpendSkillPoints(LevelUpSession session, Action done);

    /// <summary>A new wizard's school; null is a generalist.</summary>
    void ChooseSpecialization(LevelUpSession session, Action<WizardSpecialization> answer);

    /// <summary>A new wizard's familiar; null is none.</summary>
    void ChooseFamiliar(LevelUpSession session, Action<WizardFamiliar> answer);

    /// <summary><paramref name="count"/> of a new cleric's <see cref="LevelUpRules.DomainChoices"/>.</summary>
    void ChooseDomains(LevelUpSession session, int count, Action<IList<string>> answer);

    /// <summary>The ids of <see cref="LevelUpSpellOffer.Count"/> spells of the offer (<see cref="LevelUpSpellOffer.CanPick"/>).</summary>
    void ChooseSpells(LevelUpSession session, LevelUpSpellOffer offer, Action<IList<string>> answer);

    /// <summary>
    /// The level is finished and its slots are there: a caster who prepares may fill the new ones before
    /// <paramref name="done"/>. The player's windows leave them open: he prepares on the preparation screen.
    /// </summary>
    void PrepareSpells(LevelUpSession session, Action done);
}
