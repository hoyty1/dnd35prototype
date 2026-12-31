using System.Collections.Generic;
using System.Linq;

// Time outside a fight (gameplay loop step 29): the clock tells TimePassage, and what a round does then is here, because most
// of the ticks are GameManager's own. A fight's rounds are in OnNewRound, OnInitiativeCountReached and BeginCombatantTurn.
public partial class GameManager
{
    /// <summary>
    /// Whatever time the campaign's clock passes, the party lives through it. The clock belongs to this GameManager and is never
    /// replaced (CampaignState.Clock), so this is done once, at game start.
    /// </summary>
    private void ListenToClock()
    {
        Campaign.Clock.Advanced += (rounds, _) =>
        {
            if (TimePassage.PassRounds(this, Campaign.Living().ToList(), rounds).Ticks > 0)
                UpdateAllStatsUI();
        };
        Campaign.Clock.HourPassed += _ =>
        {
            TimePassage.PassHour(this, Campaign.Living().ToList());
            UpdateAllStatsUI();
        };
        Campaign.Clock.DawnPassed += at =>
        {
            TimePassage.PassDawn(Campaign.Living().ToList());
            Campaign.LastDawn = at;
        };
    }

    /// <summary>
    /// One round for <paramref name="creatures"/>, all of them alive, wherever they are. There is no turn order, so all of it
    /// happens at once: what a fight does at the round's boundary, then what it does at a creature's initiative count, then what
    /// it does at the start of its turn, in the order of the fight's own methods. Whatever is new in one of those and counts
    /// rounds belongs here too, and gets its line in <see cref="RoundCounters"/>.
    /// </summary>
    internal void TickRoundOutsideFight(IReadOnlyList<CharacterController> creatures, IReadOnlyList<ItemData> looseItems)
    {
        using TurnDurations.AnchorScope noCount = TurnDurations.AtRoundBoundary(); // what begins now ticks here as well

        foreach (CharacterController c in creatures)
        {
            TickCharacterSpellDurations(c, null, roundBoundary: true);
            TickAlignmentDetection(c);
        }
        // The gear of a wild shape that ended in this round is back on its wearer, and had its round there.
        var atHand = new HashSet<ItemData>(creatures.SelectMany(RoundCounters.ItemsOn));
        TickLooseItemSpells(looseItems.Where(i => !atHand.Contains(i)));
        foreach (CharacterController c in creatures)
            TickControlLink(c, null);
        foreach (CharacterController c in creatures)
            _conditionService?.UpdateConditionTimers(c);
        TickEmanations();

        foreach (CharacterController c in creatures)
        {
            TickBardicMusicAtCount(c);
            TickRageAtCount(c);
        }

        foreach (CharacterController c in creatures)
        {
            if (c.Stats.IsDead)
                continue;
            TickDomainPowerDurations(c);
            ApplyMelfsAcidArrowTurnStartDamage(c);
            BleedingRules.AtTurnStart(c, this);
            c.ApplyRegenerationAtTurnStart();
            c.TickTurnCooldowns();
            TrueStrikeEffect insight = c.GetComponent<TrueStrikeEffect>();
            if (insight != null)
                insight.EndUnused();
        }
    }

    /// <summary>The spells on items that nobody has at hand (the stash, a dead member's gear, gear melded into a wild shape).</summary>
    private void TickLooseItemSpells(IEnumerable<ItemData> items)
    {
        foreach (ItemData item in items)
            foreach (ItemSpellEffect ended in item.TickItemSpellEffects())
                CombatUI?.ShowCombatLog(CombatLogHelper.Expired("⏱", $"{(string.IsNullOrWhiteSpace(ended.SpellName) ? "Item Spell" : ended.SpellName)} expires on {item.Name}."));
    }
}
