using System.Collections.Generic;

/// <summary>
/// GameManager partial class: the PC's Whirlwind Attack, Manyshot and Stunning Fist buttons (combat basics step 19,
/// CMB-022; PHB p.102, p.97, p.101). Each runs the catalog's entry through <see cref="RunPlayerAction"/>, the executor
/// the AI and the harness run: Whirlwind Attack at once (it takes every opponent within reach), Manyshot after a list of
/// the foes within 30 ft. (and, with more than two arrows possible, a list of the arrow counts), Stunning Fist as a
/// declaration before the next unarmed attack. The scenario harness picks list options by label prefix.
/// </summary>
public partial class GameManager
{
    /// <summary>The PC's Whirlwind Attack button: the whirlwind-attack entry (WhirlwindAttackActionExecutor).</summary>
    public void OnWhirlwindAttackButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
            return;
        if (RedirectPinnedCharacterToGrappleMenu(pc, WhirlwindAttackRules.FeatName))
            return;
        if (IsActionBlockedByFlight(pc, ActionIds.WhirlwindAttack, WhirlwindAttackRules.FeatName))
            return;
        EndAttackSequence();
        RunPlayerAction(ActionContext.For(ActionIds.WhirlwindAttack, pc, ActorSource.Ui));
    }

    /// <summary>
    /// The PC's Manyshot button: the foes it may shoot (ManyshotRules.Targets), then the arrows when it may fire more than
    /// two (PHB p.97: the shooter's choice), then the manyshot entry (ManyshotActionExecutor). A refusal is logged.
    /// </summary>
    public void OnManyshotButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
            return;
        if (RedirectPinnedCharacterToGrappleMenu(pc, ManyshotRules.FeatName))
            return;
        if (IsActionBlockedByFlight(pc, ActionIds.Manyshot, ManyshotRules.FeatName))
            return;
        Legality start = ManyshotRules.StartRefusal(pc);
        List<CharacterController> targets = start.Ok ? ManyshotRules.Targets(pc, GetAllCharacters()) : new List<CharacterController>();
        if (!start.Ok || targets.Count == 0)
        {
            string why = !start.Ok ? start.Reason : "no foe within 30 ft. it may shoot";
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} cannot use Manyshot: {why}."));
            ShowActionChoices();
            return;
        }
        var labels = new List<string>();
        foreach (CharacterController t in targets)
            labels.Add(SightRules.Sees(pc, t) ? $"{t.Stats.CharacterName} ({pc.GetMinimumDistanceToTarget(t, chebyshev: false) * 5} ft.)"
                : $"{(PartyView.InForce ? PartyView.UnseenName : t.Stats.CharacterName + ", unseen,")} at {KnownTargetText(pc, t)}");
        CombatUI?.ShowPickUpItemSelection(
            actorName: pc.Stats.CharacterName,
            itemOptions: labels,
            onSelect: index =>
            {
                if (index < 0 || index >= targets.Count)
                {
                    ShowActionChoices();
                    return;
                }
                ChooseManyshotArrows(pc, targets[index]);
            },
            onCancel: ShowActionChoices,
            titleOverride: "Manyshot",
            bodyOverride: "Choose the target (within 30 ft.):");
    }

    /// <summary>Manyshot's arrow count when more than two are possible (PHB p.97), then the entry.</summary>
    private void ChooseManyshotArrows(CharacterController pc, CharacterController target)
    {
        int most = ManyshotRules.ArrowsToFire(pc, 0);
        if (most <= 2)
        {
            RunManyshot(pc, target, 2);
            return;
        }
        var labels = new List<string>();
        for (int n = 2; n <= most; n++)
            labels.Add($"{n} arrows ({ManyshotRules.Penalty(n)} to the attack roll)");
        CombatUI?.ShowPickUpItemSelection(
            actorName: pc.Stats.CharacterName,
            itemOptions: labels,
            onSelect: index =>
            {
                if (index < 0 || index >= labels.Count)
                {
                    ShowActionChoices();
                    return;
                }
                RunManyshot(pc, target, index + 2);
            },
            onCancel: ShowActionChoices,
            titleOverride: "Manyshot",
            bodyOverride: $"How many arrows at {target.Stats.CharacterName}?");
    }

    private void RunManyshot(CharacterController pc, CharacterController target, int arrows)
    {
        EndAttackSequence();
        ActionContext ctx = ActionContext.For(ActionIds.Manyshot, pc, ActorSource.Ui, target);
        ctx.Variant = arrows.ToString();
        RunPlayerAction(ctx);
    }

    /// <summary>The PC's Stunning Fist button: the declaration before its next unarmed attack (StunningFistActionExecutor).</summary>
    public void OnStunningFistButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
            return;
        RunPlayerAction(ActionContext.For(ActionIds.StunningFist, pc, ActorSource.Ui));
    }
}
