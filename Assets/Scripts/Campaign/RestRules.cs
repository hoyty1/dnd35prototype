using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

/// <summary>How a member spends the night: asleep after a day on his feet, or in bed since the dawn before it.</summary>
public enum RestKind { Night, BedRest }

/// <summary>What the party's night is to be, member by member.</summary>
public sealed class RestRequest
{
    /// <summary>Who is not named sleeps the night. Bed rest is a whole day and night, from dawn to dawn: whoever asks for it has kept the member in bed since the dawn before.</summary>
    public readonly Dictionary<CampaignMember, RestKind> Kind = new Dictionary<CampaignMember, RestKind>();
    /// <summary>Whose long-term care succeeded on the day that this night ends.</summary>
    public readonly HashSet<CampaignMember> Tended = new HashSet<CampaignMember>();

    public RestKind KindOf(CampaignMember member) => Kind.TryGetValue(member, out RestKind kind) ? kind : RestKind.Night;

    /// <summary>The night that begins now: everybody sleeps, and who had the day's care is tended (<see cref="RestRules.HadCare"/>).</summary>
    public static RestRequest Tonight(CampaignState campaign)
    {
        var request = new RestRequest();
        request.Tended.UnionWith(campaign.Living().Where(m => RestRules.HadCare(m.Controller, campaign.Clock.Now)));
        return request;
    }
}

/// <summary>What a rest gave one creature.</summary>
public sealed class RestGain
{
    public int HealedHp;
    /// <summary>Points of ability damage, those of all scores together.</summary>
    public int HealedAbility;
    /// <summary>He has had the eight hours of rest that a wizard, sorcerer or bard needs before he readies his spells (PHB p.178-179).</summary>
    public bool CanPrepareArcane;
}

/// <summary>
/// Natural healing (gameplay loop step 35; PHB p.76, p.146, p.308; DMG p.289, p.293), for any creature. A night of eight hours gives back 1 hit point
/// for each level and 1 point to each damaged ability score, a whole day and night in bed twice that, and long-term care doubles either. It comes once in 24 hours,
/// at the end of the night, and bed rest takes the place of the night's healing (delegated RAW reading R9 of docs/designs/gameplay_loop.md).
/// What goes by the hour, nonlethal damage for one, is not here: the clock's events do it (<see cref="TimePassage"/>).
/// Nothing disturbs a night in town, and nobody sleeps in his armor there (CHR-168).
/// </summary>
public static class RestRules
{
    public const int NightHours = 8;
    public const int NightRounds = NightHours * SpellDurationRules.RoundsPerHour;

    /// <summary>
    /// The living members sleep for eight hours from now on, by the day's plan from 22:00 to 6:00. Returns what each of them has
    /// of it; who dies in the night is not in it.
    /// </summary>
    public static Dictionary<CampaignMember, RestGain> Night(GameManager gm, RestRequest request)
    {
        List<CampaignMember> resting = gm.Campaign.Living().Where(m => m.Controller != null && m.Controller.Stats != null).ToList();
        for (int hour = 1; hour <= NightHours; hour++)
        {
            gm.Campaign.Clock.Advance(SpellDurationRules.RoundsPerHour, TimeReason.Night);
            foreach (CampaignMember member in resting)
                AfterHours(member.Controller, hour);
        }

        var gains = new Dictionary<CampaignMember, RestGain>();
        foreach (CampaignMember member in resting.Where(m => !IsDead(m.Controller)))
            gains[member] = Heal(gm, member.Controller, request.KindOf(member), request.Tended.Contains(member));
        foreach (CampaignMember member in gains.Keys) // after the healing, which can bring a helper to his feet
            PutOnProperly(gm, member.Controller);
        gm.Campaign.RestsTaken++;
        gm.UpdateAllStatsUI();
        return gains;
    }

    /// <summary>
    /// The natural healing of a night or of a day in bed that <paramref name="c"/> has behind him. Hit points up to his maximum, and none
    /// for one whom nobody has tended and who has not begun to heal by himself (PHB p.146, which speaks of hit points only);
    /// neither nonlethal damage, drain nor a curse's penalty. Stone heals nothing. Long-term care is such tending (HealSkillRules.CareTask).
    /// A ring of regeneration heals wounds by the hour in place of this, and care does not speed it up (DMG p.232); it does nothing for an ability score.
    /// </summary>
    public static RestGain Heal(GameManager gm, CharacterController c, RestKind kind, bool tended)
    {
        var gain = new RestGain();
        if (IsDead(c) || c.HasConditionDirect(CombatConditionType.Petrified))
            return gain;
        int times = (kind == RestKind.BedRest ? 2 : 1) * (tended ? 2 : 1);
        gain.CanPrepareArcane = true;
        gain.HealedAbility = c.HealAbilityDamageDaily(times, "Natural healing");
        gain.HealedHp = RecoveryRules.IsUntended(c) || RegenerationEffect.HasActiveRegeneration(c) ? 0 : c.Stats.HealLethalDamage(times * c.Stats.NaturalHealingLevel);
        if (gain.HealedHp > 0)
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Success("🛏", $"{PartyLog.Who(c)} heals {gain.HealedHp} HP {(kind == RestKind.BedRest ? "in a day and a night in bed" : "overnight")}{(tended ? ", with long-term care" : "")}{PartyLog.Hp(c, $" ({c.Stats.CurrentHP}/{c.Stats.TotalMaxHP})")}."));
        return gain;
    }

    /// <summary>
    /// <paramref name="c"/> has now rested for <paramref name="hours"/> full hours: after the first an exhausted creature is fatigued, after
    /// the eighth a fatigued one is not (PHB p.308). The eight count from the beginning of the rest for whoever began it exhausted
    /// too (delegated RAW reading 2027-01-02, RULES_COVERAGE 4.1). Call it once for each hour.
    /// </summary>
    public static void AfterHours(CharacterController c, long hours)
    {
        if (IsDead(c) || c.HasConditionDirect(CombatConditionType.Petrified))
            return;
        if (hours == 1 && c.Stats.IsExhaustedState)
        {
            c.RemoveCondition(CombatConditionType.Exhausted);
            c.ApplyCondition(CombatConditionType.Fatigued, SpellDurationRules.PermanentRounds, "Exhaustion");
        }
        if (hours == NightHours)
        {
            c.Stats.IsFatigued = false;
            c.RemoveCondition(CombatConditionType.Fatigued);
        }
    }

    /// <summary>
    /// Whether <paramref name="c"/> had long-term care on the day to which the night around <paramref name="time"/> belongs, a time of the
    /// campaign's clock: it doubles that day's bed rest and the night after it (R28). The hours before dawn belong to the day before.
    /// </summary>
    public static bool HadCare(CharacterController c, long time)
        => c != null && c.LongTermCareDay > 0 && c.LongTermCareDay == CampaignClock.DayAt(time - CampaignClock.DawnHour * SpellDurationRules.RoundsPerHour);

    /// <summary>
    /// The armor was off for the night and is put on again in the ordinary time, so the harm of haste is over (PHB p.123). Not for half-plate and
    /// full plate while nobody of the party can help, for then they go on in haste only, nor for one who is stone and wears it still.
    /// </summary>
    private static void PutOnProperly(GameManager gm, CharacterController c)
    {
        Inventory worn = c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
        if (worn?.ArmorRobeSlot == null || !worn.ArmorRobeSlot.DonnedHastily || c.HasConditionDirect(CombatConditionType.Petrified)
            || DonArmorRules.HastyOnly(worn.ArmorRobeSlot, gm.FreeHelperOf(c) != null))
            return;
        worn.ArmorRobeSlot.DonnedHastily = false;
        worn.RecalculateStats();
    }

    private static bool IsDead(CharacterController c) => c.IsDead || c.Stats.IsDead;
}
