using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Who decides how the party helps its own in the minute after a won fight (gameplay loop step 31), handed over by the
/// <see cref="IPostFightDecider"/>: a small window for the player (<see cref="UiAftermathDecider"/>), else
/// <see cref="AftermathPolicy"/>. It holds no rule: each action is <see cref="AftermathRound.Act"/>.
/// </summary>
public interface IAftermathDecider
{
    /// <summary>True when every round is answered before the call returns.</summary>
    bool IsSynchronous { get; }

    /// <summary>A minute after a fight begins: whatever was decided for the last one is forgotten.</summary>
    void Begin();

    /// <summary>
    /// One round in which somebody needs help and somebody can give it. <paramref name="done"/> is called once, at once or later, and
    /// ends the round.
    /// </summary>
    void PlayRound(GameManager gm, AftermathRound round, Action done);
}

/// <summary>One round of the minute after the fight: who needs help, who can still act in it, and the action itself.</summary>
public sealed class AftermathRound
{
    private readonly GameManager _gm;
    private readonly HashSet<CharacterController> _acted = new HashSet<CharacterController>();

    public AftermathRound(GameManager gm, int number)
    {
        _gm = gm;
        Number = number;
    }

    /// <summary>From 1.</summary>
    public int Number { get; }

    /// <summary>The round is over: nobody acts in it any more.</summary>
    public bool Over { get; internal set; }

    /// <summary>He loses hit points: he is dying, bleeds, or is stable without anybody having tended him.</summary>
    public static bool NeedsHelp(CharacterController c)
        => c != null && c.Stats != null && !c.IsDead && !c.Stats.IsDead && (RecoveryRules.NeedsFirstAid(c) || BleedingRules.IsBleeding(c));

    /// <summary>Those who need help now: the dying first, the one nearest to death before the others.</summary>
    public List<CharacterController> InNeed
        => _gm.MembersOnField().Where(NeedsHelp).OrderBy(c => c.CurrentHPState == HPState.Dying ? 0 : 1).ThenBy(c => c.Stats.CurrentHP).ToList();

    /// <summary>Those who can act as they choose and have not acted in this round.</summary>
    public List<CharacterController> Free
        => Over ? new List<CharacterController>() : _gm.MembersOnField().Where(c => !_acted.Contains(c) && _gm.WhyCannotChoose(c) == null).ToList();

    /// <summary>
    /// The actor of <paramref name="ctx"/>, a new context for each action, spends his round on it: anything that is allowed outside a
    /// fight and takes no longer than a round or two (a stored potion is taken out in the first). Returns why it was refused, which costs
    /// nothing, or null.
    /// </summary>
    public string Act(ActionContext ctx, CastChoices choices = null)
    {
        if (Over || _acted.Contains(ctx.Actor))
            return "This round is spent.";
        string refusal = _gm.ActInAftermath(ctx, choices);
        if (refusal == null)
            _acted.Add(ctx.Actor);
        return refusal;
    }
}
