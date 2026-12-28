using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>
/// Money, counted in copper pieces (gameplay loop step 16): 10 cp to the sp, 10 sp to the gp (PHB p.112), so that a price
/// below 1 gp can be paid exactly. Whose purse pays is <see cref="PurseOf"/>.
/// </summary>
[Serializable]
public sealed class Purse
{
    public const int CpPerSp = 10;
    public const int CpPerGp = 100;

    public Purse(long copper = 0) => Copper = Math.Max(0, copper);

    /// <summary>All of it, in copper pieces; never below 0.</summary>
    public long Copper { get; private set; }

    /// <summary>The whole gold pieces in it, rounded down.</summary>
    public int WholeGp => (int)Math.Min(int.MaxValue, Copper / CpPerGp);

    /// <summary>Told once after every change of the amount. Who listens is not saved.</summary>
    [field: NonSerialized] public event Action Changed;

    /// <summary>Takes <paramref name="cp"/> out, or nothing and false when there is less in it. Nothing to pay is paid.</summary>
    public bool TrySpend(long cp)
    {
        if (cp <= 0)
            return true;
        if (cp > Copper)
            return false;
        SetTo(Copper - cp);
        return true;
    }

    /// <summary>Puts <paramref name="cp"/> in; 0 or less changes nothing.</summary>
    public void Add(long cp)
    {
        if (cp > 0)
            SetTo(Copper + cp);
    }

    /// <summary>Makes it exactly <paramref name="cp"/>, at least 0: a new game, a test. Buying and earning go through the two above.</summary>
    public void SetTo(long cp)
    {
        cp = Math.Max(0, cp);
        if (cp == Copper)
            return;
        Copper = cp;
        Changed?.Invoke();
    }

    /// <summary>An amount in words, without the coins there are none of: "3 gp 2 sp", "5 cp", "0 gp".</summary>
    public static string Format(long cp)
    {
        if (cp < 0)
            return "-" + Format(-cp);
        var parts = new List<string>();
        if (cp / CpPerGp > 0)
            parts.Add((cp / CpPerGp).ToString("N0", CultureInfo.InvariantCulture) + " gp");
        if (cp % CpPerGp / CpPerSp > 0)
            parts.Add(cp % CpPerGp / CpPerSp + " sp");
        if (cp % CpPerSp > 0)
            parts.Add(cp % CpPerSp + " cp");
        return parts.Count > 0 ? string.Join(" ", parts) : "0 gp";
    }
}

/// <summary>
/// Whose money pays for what a creature buys, casts and crafts (gameplay loop step 16, ITM-029): a member of the party pays
/// from the party's one purse, everybody else from its own. One line for both: who controls the creature does not matter.
/// </summary>
public static class PurseOf
{
    /// <summary>
    /// The party's purse when <paramref name="stats"/> belong to a member of the campaign's party, else
    /// <see cref="CharacterStats.OwnPurse"/>; without a game or a creature on the map (a test) also the own one.
    /// </summary>
    public static Purse Of(CharacterStats stats)
    {
        if (stats == null)
            return null;
        CampaignState campaign = GameManager.Instance != null ? GameManager.Instance.Campaign : null;
        CharacterController owner = stats.OwnerCharacter;
        return campaign != null && campaign.MemberOf(owner) != null ? campaign.Purse : stats.OwnPurse;
    }
}
