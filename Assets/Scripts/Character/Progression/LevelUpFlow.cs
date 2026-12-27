using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The order of a level-up (gameplay loop step 7), the same for whoever makes the choices: an <see cref="ILevelUpDecider"/>
/// is asked, <see cref="LevelUpRules"/> says what may be chosen and applies the answer. Used after a won fight
/// (<see cref="UiPostFightDecider.RunLevelUps"/>) and after character creation.
/// </summary>
public static class LevelUpFlow
{
    /// <summary>
    /// Takes each of <paramref name="characters"/> in turn through the levels waiting for him, then calls <paramref name="done"/>.
    /// The player's windows answer, or in the scenario harness its policy (<see cref="ScenarioHooks.LevelUpDecider"/>).
    /// </summary>
    public static void Run(IReadOnlyList<CharacterController> characters, Action done) => RunFrom(characters, 0, done);

    private static void RunFrom(IReadOnlyList<CharacterController> characters, int index, Action done)
    {
        if (index >= characters.Count)
        {
            Debug.Log("[LevelUp] All level-ups processed");
            done?.Invoke();
            return;
        }

        ILevelUpDecider decider = ScenarioHooks.LevelUpDecider ?? UiLevelUpDecider.Find();
        if (decider == null)
        {
            Debug.LogError("[LevelUp] No level-up window can be built; the levels stay pending.");
            done?.Invoke();
            return;
        }

        Run(characters[index], decider, () => RunFrom(characters, index + 1, done));
    }

    /// <summary>Takes one character through every level waiting for him with the answers of <paramref name="decider"/>.</summary>
    public static void Run(CharacterController character, ILevelUpDecider decider, Action done)
    {
        LevelUpSession session = LevelUpRules.Open(character);
        if (session == null)
        {
            Debug.LogWarning("[LevelUp] A character without stats has no level-up.");
            done?.Invoke();
            return;
        }

        int before = session.Stats.PendingLevelUps;
        void GoOn()
        {
            int left = session.Stats.PendingLevelUps;
            // A synchronous decider would ask for the same level for ever and overflow the stack.
            if (before > 0 && left >= before)
                Debug.LogError($"[LevelUp] {session.Stats.CharacterName}: the level was not applied; the rest stay pending ({left}).");
            else if (LevelUpRules.LevelPending(session))
            {
                Run(character, decider, done);
                return;
            }
            done?.Invoke();
        }

        Debug.Log($"[LevelUp] {session.Stats.CharacterName}: level {session.Data.NewLevel}, {session.Stats.PendingLevelUps} pending");
        List<string> classes = LevelUpRules.ClassChoices(session);
        Ask<string>(decider, session, "class", answer => decider.ChooseClass(session, classes, answer), className =>
        {
            LevelUpRules.ApplyClass(session, className);
            if (!session.Data.NeedsAbilityIncrease)
            {
                RunChoices(session, decider, GoOn);
                return;
            }
            Ask<AbilityType>(decider, session, "ability score", answer => decider.ChooseAbility(session, answer), ability =>
            {
                LevelUpRules.ApplyAbility(session, ability);
                RunChoices(session, decider, GoOn);
            });
        });
    }

    /// <summary>
    /// The choices of a level whose class is applied and whose ability score is raised, up to its end
    /// (<see cref="LevelUpRules.Finish"/>); <paramref name="done"/> asks whether another level waits.
    /// </summary>
    public static void RunChoices(LevelUpSession session, ILevelUpDecider decider, Action done)
    {
        CharacterStats stats = session.Stats;

        // The ranger's choices come first: his combat style feats count as prerequisites while the style applies, and PHB
        // p.87 lets a character take a feat at the level he gains its prerequisite (CHR-020). A choice still pending from
        // creation is asked here too.
        void Ranger()
        {
            void Next() => Feats(LevelUpRules.FeatOffers(session), 0);
            if (!RangerRules.HasPendingChoices(stats))
            {
                Next();
                return;
            }
            stats.RangerFavoredEnemies ??= new FavoredEnemyData();
            stats.RangerCombatStyle ??= new CombatStyleData();
            Ask(decider, session, "ranger", answer => decider.MakeRangerChoices(session, answer), Next);
        }

        void Feats(List<(LevelUpFeatSource source, int count)> offers, int index)
        {
            if (index >= offers.Count)
            {
                Skills();
                return;
            }

            (LevelUpFeatSource source, int count) = offers[index];
            int monkLevel = source == LevelUpFeatSource.MonkBonus ? session.Data.MonkBonusFeatLevelToSelect : 0;
            if (LevelUpRules.HasNothingToPick(stats, source, monkLevel))
            {
                Debug.Log($"[LevelUp] {stats.CharacterName} already has every monk bonus feat of level {monkLevel}; no pick.");
                Feats(offers, index + 1);
                return;
            }
            Ask<IList<string>>(decider, session, "feat", answer => decider.ChooseFeats(session, source, count, monkLevel, answer), feats =>
            {
                LevelUpRules.ApplyFeats(stats, feats);
                Feats(offers, index + 1);
            });
        }

        void Skills()
        {
            if (LevelUpRules.SkillPoints(session) > 0)
                Ask(decider, session, "skill", answer => decider.SpendSkillPoints(session, answer), NewWizard);
            else
                NewWizard();
        }

        void NewWizard()
        {
            if (!LevelUpRules.NeedsWizardChoices(session))
            {
                Domains();
                return;
            }
            Ask<WizardSpecialization>(decider, session, "school", answer => decider.ChooseSpecialization(session, answer), school =>
            {
                LevelUpRules.ApplySpecialization(session, school);
                Ask<WizardFamiliar>(decider, session, "familiar", answer => decider.ChooseFamiliar(session, answer), familiar =>
                {
                    LevelUpRules.ApplyFamiliar(session, familiar);
                    Domains();
                });
            });
        }

        void Domains()
        {
            if (!LevelUpRules.NeedsSpellStep(session))
            {
                Finish();
                return;
            }
            // Before the domains: their slots are made anew when they are chosen.
            LevelUpRules.EnsureSpellcasting(session);
            if (!LevelUpRules.NeedsDomains(session))
            {
                Spells();
                return;
            }
            Ask<IList<string>>(decider, session, "domain", answer => decider.ChooseDomains(session, LevelUpRules.DomainsToChoose, answer), domains =>
            {
                LevelUpRules.ApplyDomains(session, domains);
                Spells();
            });
        }

        void Spells()
        {
            LevelUpSpellOffer offer = LevelUpRules.SpellOffer(session);
            if (offer.Count <= 0)
            {
                Finish();
                return;
            }
            Ask<IList<string>>(decider, session, "spell", answer => decider.ChooseSpells(session, offer, answer), spells =>
            {
                LevelUpRules.ApplySpells(session, spells);
                Finish();
            });
        }

        void Finish()
        {
            LevelUpRules.Finish(session);
            SpellcastingComponent spellcasting = session.Character.Spellcasting;
            if (spellcasting != null && spellcasting.HasPreparedSlots)
                Ask(decider, session, "preparation", answer => decider.PrepareSpells(session, answer), () => done?.Invoke());
            else
                done?.Invoke();
        }

        Ranger();
    }

    private static void Ask(ILevelUpDecider decider, LevelUpSession session, string what, Action<Action> question, Action next)
        => Ask<bool>(decider, session, what, answer => question(() => answer(true)), _ => next());

    /// <summary>
    /// Asks one question and goes on with <paramref name="next"/> when it is answered. A second answer is ignored, so that no
    /// choice is applied twice; a synchronous decider that has not answered is an error, because the game would stand still.
    /// </summary>
    private static void Ask<T>(ILevelUpDecider decider, LevelUpSession session, string what, Action<Action<T>> question, Action<T> next)
    {
        bool answered = false;
        question(answer =>
        {
            if (answered)
            {
                Debug.LogWarning($"[LevelUp] A second answer to the {what} choice of {session.Stats.CharacterName} is ignored.");
                return;
            }
            answered = true;
            next(answer);
        });
        if (!answered && decider.IsSynchronous)
            Debug.LogError($"[LevelUp] {decider.GetType().Name} did not answer the {what} choice of {session.Stats.CharacterName}.");
    }
}
