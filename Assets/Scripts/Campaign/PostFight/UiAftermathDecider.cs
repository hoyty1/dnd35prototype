using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// The player's answers in the minute after a won fight (gameplay loop step 31): the window <see cref="AftermathUI"/>, only in a round
/// in which somebody is dying and only until he leaves the rest to <see cref="AftermathPolicy"/>. For the others who need help, a
/// bleeding wound or a stable friend whom nobody has tended, the policy acts without a question.
/// </summary>
public sealed class UiAftermathDecider : IAftermathDecider
{
    public static readonly UiAftermathDecider Instance = new UiAftermathDecider();

    /// <summary>"Help until everyone is stable" was pressed in this minute.</summary>
    private bool _leftToThem;

    private UiAftermathDecider() { }

    public bool IsSynchronous => false;

    public void Begin() => _leftToThem = false;

    public void PlayRound(GameManager gm, AftermathRound round, Action done)
    {
        AftermathUI window = !_leftToThem && round.InNeed.Exists(c => c.CurrentHPState == HPState.Dying) ? FindOrCreateWindow(gm) : null;
        if (window == null)
        {
            AftermathPolicy.Instance.PlayRound(gm, round, done);
            return;
        }
        window.Open(round, done, leaveToThem: () =>
        {
            _leftToThem = true;
            AftermathPolicy.Instance.PlayRound(gm, round, done);
        });
    }

    /// <summary>
    /// What can be done now, in the words of the buttons: for each one who needs help, the worst off first, what each free member can do for
    /// him. Whether it is allowed is asked when it is chosen.
    /// </summary>
    internal static List<(string Label, Func<ActionContext> Action)> Choices(AftermathRound round)
    {
        var choices = new List<(string Label, Func<ActionContext> Action)>();
        foreach (CharacterController patient in round.InNeed)
            foreach (CharacterController helper in round.Free)
            {
                string who = helper.Stats.CharacterName, whom = patient.Stats.CharacterName;
                if (helper == patient && !BleedingRules.IsBleeding(helper))
                    continue;
                int bonus = helper.Stats.GetSkillBonus("Heal"), dc = RecoveryRules.NeedsFirstAid(patient) ? GameManager.FirstAidDc : BleedingRules.HealCheckDc;
                choices.Add(($"{who}: first aid for {whom} (Heal {bonus:+0;-0;+0} against {dc})", () => AftermathPolicy.FirstAid(helper, patient)));
                foreach (SpellData cure in AftermathPolicy.CuresOf(helper).GroupBy(s => s.SpellId).Select(g => g.First()))
                    choices.Add(($"{who}: {cure.Name} on {whom}", () => AftermathPolicy.CastCure(helper, cure, patient)));
                if (AftermathPolicy.GivePotion(helper, patient) is ActionContext potion)
                    choices.Add(($"{who}: {(helper.IsHoldingRetrievedItem(potion.Item) ? "give" : "take out")} {potion.Item.Name} for {whom}", () => AftermathPolicy.GivePotion(helper, patient)));
            }
        return choices;
    }

    private static AftermathUI FindOrCreateWindow(GameManager gm)
    {
        AftermathUI window = Object.FindObjectsByType<AftermathUI>(FindObjectsInactive.Include).FirstOrDefault();
        if (window != null)
            return window;
        Canvas canvas = gm.CombatUI != null ? gm.CombatUI.GetComponentInParent<Canvas>() : null;
        if (canvas != null)
            return UiPostFightDecider.CreateFullScreen<AftermathUI>("AftermathUI", canvas);
        Debug.LogWarning("[Aftermath] No Canvas for the window of the minute after the fight; the party helps by itself.");
        return null;
    }
}
