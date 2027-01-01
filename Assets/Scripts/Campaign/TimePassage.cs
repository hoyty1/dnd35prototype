using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What <see cref="TimePassage.PassRounds"/> did.</summary>
public sealed class ElapseReport
{
    /// <summary>The rounds that passed, and how many of them were played as a round; the others were jumped over.</summary>
    public long Rounds, Ticks;
}

/// <summary>
/// Time passes for the party outside a fight (gameplay loop step 29): every duration on it is real time (PHB p.176), so what
/// the campaign's clock passes is taken off it. The clock's events are the only callers (GameManager.ListenToClock); who needs
/// time to pass advances the clock. A fight ticks its own rounds (GameManager.OnNewRound, OnInitiativeCountReached).
///
/// It makes no difference where a member is: with a place in the party or without one, shown or hidden. The dead have no
/// running effects, but the spells on their gear run on, as on what lies in the stash.
/// </summary>
public static class TimePassage
{
    /// <summary>
    /// <paramref name="rounds"/> rounds pass for <paramref name="living"/>, the spells on all the party's gear and the areas around
    /// creatures. It jumps to the next round in which something is due and plays that one (GameManager.TickRoundOutsideFight), again
    /// and again: so whatever ends does it where it ends in a fight too, with its own line in the log, and in its order.
    /// </summary>
    public static ElapseReport PassRounds(GameManager gm, IReadOnlyList<CampaignMember> living, long rounds)
    {
        var report = new ElapseReport();
        while (report.Rounds < rounds)
        {
            // Anew each time: an effect that ends may leave another one (Color Spray's stages), and a hero may die.
            List<CharacterController> creatures = Creatures(living);
            List<ItemData> looseItems = LooseItems(gm, creatures);
            List<RoundCounter> counters = creatures.SelectMany(RoundCounters.Of)
                .Concat(RoundCounters.OfItems(creatures.SelectMany(RoundCounters.ItemsOn).Concat(looseItems)))
                .Concat(RoundCounters.OfEmanations()).ToList();
            long left = rounds - report.Rounds;
            if (counters.Count == 0)
            {
                report.Rounds += left;
                break;
            }

            int step = (int)Math.Min(left, counters.Min(c => c.RoundsLeft));
            foreach (RoundCounter counter in counters)
                counter.Skip(step - 1);
            gm.TickRoundOutsideFight(creatures, looseItems);
            report.Rounds += step;
            report.Ticks++;
        }
        return report;
    }

    /// <summary>
    /// An hour is full: nonlethal damage heals by 1 for each character level (PHB p.146), twelve times that with a ring of
    /// regeneration, which also heals 1 hit point for each level (DMG p.232). The ring speeds up natural healing, so it mends no
    /// wound of one whom nobody has tended and who has not begun to heal by himself (<see cref="RecoveryRules.IsUntended"/>; PHB p.146).
    /// </summary>
    public static void PassHour(GameManager gm, IReadOnlyList<CampaignMember> living)
    {
        foreach (CharacterController creature in Creatures(living))
        {
            bool ring = RegenerationEffect.HasActiveRegeneration(creature);
            CharacterStats stats = creature.Stats;
            int healed = stats.HealNonlethalDamage(Math.Max(1, stats.GetHitDice()) * (ring ? 12 : 1));
            if (healed > 0)
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Success("💤", $"{PartyLog.Who(creature)} recovers from {healed} nonlethal damage{PartyLog.Hp(creature, $" ({stats.NonlethalDamage} left)")}."));
            int regenerated = ring && !RecoveryRules.IsUntended(creature) ? creature.GetComponent<RegenerationEffect>().ApplyHourlyRegeneration() : 0;
            if (regenerated > 0)
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Success("💍", $"{PartyLog.Who(creature)}'s Ring of Regeneration heals {regenerated} HP."));
        }
    }

    /// <summary>It is dawn: who is awake below 0 hit points without help may begin to heal. Gameplay loop step 37 renews the day's uses here.</summary>
    public static void PassDawn(GameManager gm, IReadOnlyList<CampaignMember> living)
    {
        foreach (CharacterController creature in Creatures(living))
            RecoveryRules.PassDay(gm, creature);
    }

    private static List<CharacterController> Creatures(IReadOnlyList<CampaignMember> living)
        => living.Select(m => m.Controller).Where(c => c != null && c.Stats != null && !c.Stats.IsDead).ToList();

    /// <summary>What no living member has at hand: the stash, the gear of the dead and what a wild shape has taken in.</summary>
    private static List<ItemData> LooseItems(GameManager gm, List<CharacterController> creatures)
    {
        IEnumerable<ItemData> stash = gm.Campaign.Stash != null ? gm.Campaign.Stash.GetItems() : Enumerable.Empty<ItemData>();
        IEnumerable<ItemData> ofTheDead = gm.Campaign.Members.Select(m => m.Controller).Where(c => c != null && c.Stats != null && !creatures.Contains(c)).SelectMany(RoundCounters.ItemsOn);
        IEnumerable<ItemData> melded = creatures.Where(c => WildShapeRules.IsWildShaped(c.Stats)).SelectMany(c => c.Stats.ActiveWildShape.MeldedEquipment.Select(p => p.Value));
        return stash.Concat(ofTheDead).Concat(melded).Where(i => i != null).Distinct().ToList();
    }
}
