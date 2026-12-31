/// <summary>One action taken outside a fight (GameManager.RunOutOfFight; gameplay loop step 30) and what became of it.</summary>
public sealed class OutOfFightAction
{
    public ActionContext Ctx;

    /// <summary>The rounds of the campaign's clock it took. 0 for one refused before it began, which costs nothing.</summary>
    public int RoundsTaken;

    /// <summary>
    /// Why it was not taken, or why a long casting was lost at its end, as the player reads it; null when it was taken, whatever came
    /// of it (a failed check is an action too).
    /// </summary>
    public string Refusal;

    /// <summary>What the catalog's executor did in the last round; null when none ran.</summary>
    public ActionOutcome Outcome;
}
