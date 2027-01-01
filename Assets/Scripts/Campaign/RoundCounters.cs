using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

/// <summary>One count of rounds that runs down on a creature, an item or an area around a creature, as it stands now.</summary>
public sealed class RoundCounter
{
    private readonly Action<int> _skip;

    /// <summary>For tests and records.</summary>
    public string Name { get; }

    /// <summary>What the player reads on a screen between fights; null for what is no running effect to him: a roll to come, or harm that his card names in another way.</summary>
    public string Label { get; }

    /// <summary>In how many rounds its next round matters: the one that ends it, or the very next one when it acts each round. At least 1.</summary>
    public int RoundsLeft { get; }

    /// <summary>It does something in every round (a burn, a bleeding wound), so no round may be left out.</summary>
    public bool EachRound => _skip == null;

    /// <summary>It starts anew when it is over (a roll by the hour), and what stops it is not the time.</summary>
    public bool Recurs { get; }

    /// <param name="skip">Takes this many rounds off the count and does nothing else; null for one that acts each round.</param>
    public RoundCounter(string name, int roundsLeft, Action<int> skip, string label = null, bool recurs = false)
    {
        Name = name;
        Label = label;
        Recurs = recurs;
        RoundsLeft = skip == null ? 1 : Math.Max(1, roundsLeft);
        _skip = skip;
    }

    /// <summary>Lets <paramref name="rounds"/> rounds go by in which nothing happens: always fewer than <see cref="RoundsLeft"/>.</summary>
    public void Skip(int rounds)
    {
        if (rounds > 0)
            _skip?.Invoke(rounds);
    }
}

/// <summary>
/// Every count of rounds that can run on a party member outside a fight (gameplay loop step 29): what <see cref="TimePassage"/>
/// jumps over. A count that is not here is taken off by one round where many have passed, so <b>a new one needs its line</b>,
/// and its tick in GameManager.TickRoundOutsideFight. Tests.Campaign.RoundCounterLintTests fails on a countdown nobody sorted.
/// A count without an end (-1) and one that lasts as long as its caster concentrates (-2) have no line while they are so, and
/// neither has a number that only repeats a tracked effect's: its effect's next tick sets it.
/// </summary>
public static class RoundCounters
{
    /// <summary>The counts on <paramref name="creature"/> itself; none for a dead one. What it carries: <see cref="OfItems"/>.</summary>
    public static List<RoundCounter> Of(CharacterController creature)
    {
        var counters = new List<RoundCounter>();
        if (creature == null || creature.Stats == null || creature.Stats.IsDead)
            return counters;
        CharacterStats stats = creature.Stats;
        StatusEffectManager effects = creature.StatusEffectManager;

        void Count(string name, int left, Action<int> skip, string label) { if (left > 0) counters.Add(new RoundCounter(name, left, skip, label)); }
        void EachRound(string name, bool runs) { if (runs) counters.Add(new RoundCounter(name, 1, null)); }

        // Tracked spells and conditions. 0 rounds left is over at the next tick.
        foreach (ActiveSpellEffect effect in effects != null ? effects.ActiveEffects : new List<ActiveSpellEffect>())
            if (effect != null && effect.RemainingRounds >= 0)
                counters.Add(new RoundCounter("spell " + effect.SpellId, effect.RemainingRounds, n => effect.RemainingRounds -= n, effect.SpellName));
        foreach (StatusEffect condition in stats.ActiveConditions)
            if (condition != null && condition.RemainingRounds >= 0)
                counters.Add(new RoundCounter("condition " + condition.Type, condition.RemainingRounds, n => condition.RemainingRounds -= n, ConditionRules.GetDefinition(condition.Type).DisplayName));

        // What spells keep apart from the tracked effects (EffectService).
        foreach (ResistEnergyEffectData resist in stats.ActiveResistEnergyEffects ?? new List<ResistEnergyEffectData>())
            if (resist != null)
                counters.Add(new RoundCounter("resist energy " + resist.ToDamageType(), resist.DurationRemainingRounds, n => resist.DurationRemainingRounds -= n, $"Resist Energy ({resist.ToDamageType()})"));
        foreach (ProtectionFromEnergyEffectData ward in stats.ActiveProtectionFromEnergyEffects ?? new List<ProtectionFromEnergyEffectData>())
            if (ward != null)
                counters.Add(new RoundCounter("protection from energy " + ward.GetDisplayLabel(), ward.DurationRemainingRounds, n => ward.DurationRemainingRounds -= n, $"Protection from Energy ({ward.GetDisplayLabel()})"));
        if (creature.ActiveEnfeeblementEffect is EnfeebledConditionData weak)
            counters.Add(new RoundCounter("enfeeblement", weak.RemainingRounds, n => weak.RemainingRounds -= n, "Ray of Enfeeblement"));
        if (creature.ActiveTouchOfIdiocyEffect is TouchOfIdiocyConditionData dull)
            counters.Add(new RoundCounter("touch of idiocy", dull.RemainingRounds, n => dull.RemainingRounds -= n, "Touch of Idiocy"));
        if (EffectService.RunsOutAlone(creature, creature.ActiveFalseLifeEffect))
            Count("temporary hit points of " + creature.ActiveFalseLifeEffect.SourceSpellId, creature.ActiveFalseLifeEffect.DurationRemainingRounds, n => creature.ActiveFalseLifeEffect.DurationRemainingRounds -= n, SpellName(creature.ActiveFalseLifeEffect.SourceSpellId));
        CommandUndeadEffectData link = creature.ActiveCommandUndeadEffect;
        if (link != null && link.IsActive)
            Count("control " + link.SourceSpellId, link.DurationRemainingRounds, n => link.DurationRemainingRounds -= n, SpellName(link.SourceSpellId));

        // The cleric's flags without a tracked effect (EffectService.TickClericSpell2/3/4Durations). The first three end at 0,
        // the others do not run out without a count (a worn ring of freedom of movement).
        void Flag(string spellId, bool active, int left, Action<int> skip, bool endsAtZero = false)
        {
            if (active && (left > 0 || endsAtZero) && EffectService.FlagCopy(effects, spellId) == null)
                counters.Add(new RoundCounter("flag " + spellId, left, skip, SpellName(spellId)));
        }
        Flag(SpellNames.DEATH_KNELL, stats.DeathKnellActive, stats.DeathKnellRoundsRemaining, n => stats.DeathKnellRoundsRemaining -= n, endsAtZero: true);
        Flag(SpellNames.SILENCE, stats.SilenceActive, stats.SilenceRoundsRemaining, n => stats.SilenceRoundsRemaining -= n, endsAtZero: true);
        Flag(SpellNames.ALIGN_WEAPON, stats.AlignWeaponActive, stats.AlignWeaponRoundsRemaining, n => stats.AlignWeaponRoundsRemaining -= n, endsAtZero: true);
        Flag(SpellNames.PRAYER, stats.PrayerActive, stats.PrayerRoundsRemaining, n => stats.PrayerRoundsRemaining -= n);
        Flag(SpellNames.DEATH_WARD, stats.DeathWardActive, stats.DeathWardRoundsRemaining, n => stats.DeathWardRoundsRemaining -= n);
        Flag(SpellNames.DIVINE_POWER, stats.DivinePowerActive, stats.DivinePowerRoundsRemaining, n => stats.DivinePowerRoundsRemaining -= n);
        Flag(SpellNames.FREEDOM_OF_MOVEMENT, stats.FreedomOfMovementActive, stats.FreedomOfMovementRoundsRemaining, n => stats.FreedomOfMovementRoundsRemaining -= n);
        Flag(SpellNames.SPELL_IMMUNITY, stats.SpellImmunityActive, stats.SpellImmunityRoundsRemaining, n => stats.SpellImmunityRoundsRemaining -= n);
        Flag(SpellNames.REPEL_VERMIN, stats.RepelVerminActive, stats.RepelVerminRoundsRemaining, n => stats.RepelVerminRoundsRemaining -= n);
        Flag(SpellNames.NEUTRALIZE_POISON, stats.NeutralizePoisonImmunityActive, stats.NeutralizePoisonImmunityRoundsRemaining, n => stats.NeutralizePoisonImmunityRoundsRemaining -= n);

        // Class and domain powers.
        if (stats.IsRaging)
            counters.Add(new RoundCounter("rage", stats.RageRoundsRemaining, n => stats.RageRoundsRemaining -= n, "Rage"));
        Count("strength domain", stats.StrengthDomainBonusRounds, n => stats.StrengthDomainBonusRounds -= n, "Strength domain power");
        Count("travel domain", stats.TravelDomainFreedomRounds, n => stats.TravelDomainFreedomRounds -= n, "Travel domain power");
        if (WildShapeRules.IsWildShaped(stats))
            Count("wild shape", stats.ActiveWildShape.DurationRounds, n => stats.ActiveWildShape.DurationRounds -= n, "Wild shape");
        BardicMusicData song = stats.BardBardicMusic;
        EachRound("bardic music", song != null && (song.IsEffectActive || song.InspiredAllies.Count > 0)); // each ally's own count of rounds since he heard it

        if (RecoveryRules.RollsToWake(creature))
            counters.Add(new RoundCounter("waking roll", creature.WakingRollRounds, n => creature.WakingRollRounds -= n, recurs: true));

        // What acts each round.
        EachRound("detection", creature.HasActiveAlignmentDetection); // it looks again
        EachRound("acid arrow", creature.ActiveMelfsAcidArrowEffect != null && creature.ActiveMelfsAcidArrowEffect.IsActive && creature.ActiveMelfsAcidArrowEffect.RemainingDamageRounds > 0);
        EachRound("bleeding", BleedingRules.IsBleeding(creature));
        EachRound("dying", creature.CurrentHPState == HPState.Dying); // the roll to become stable
        TrueStrikeEffect insight = creature.GetComponent<TrueStrikeEffect>();
        EachRound("true strike", insight != null && insight.IsActive()); // the next round is its last

        creature.AddTurnCounters(counters);
        return counters;
    }

    private static string SpellName(string spellId) => SpellDatabase.GetSpell(spellId)?.Name ?? spellId;

    /// <summary>The spells on <paramref name="items"/>, each item once.</summary>
    public static List<RoundCounter> OfItems(IEnumerable<ItemData> items)
    {
        var counters = new List<RoundCounter>();
        foreach (ItemData item in items.Where(i => i != null && i.ActiveSpellEffects != null).Distinct())
            foreach (ItemSpellEffect effect in item.ActiveSpellEffects)
                if (effect != null && effect.RemainingRounds >= 0)
                    counters.Add(new RoundCounter("item spell " + effect.SpellId + " on " + item.Name, effect.RemainingRounds, n => effect.RemainingRounds -= n, $"{effect.SpellName} on {item.Name}"));
        return counters;
    }

    /// <summary>The areas around creatures (EffectService's emanations).</summary>
    public static List<RoundCounter> OfEmanations()
        => EffectService.GetActiveEmanations()
            .Select(e => new RoundCounter("emanation " + e.GetEffectName(), e.RemainingRounds, n => e.RemainingRounds -= n)).ToList();

    /// <summary>What <paramref name="creature"/> wears, holds and carries.</summary>
    public static IEnumerable<ItemData> ItemsOn(CharacterController creature)
    {
        Inventory inventory = creature != null && creature.InventoryComp != null ? creature.InventoryComp.CharacterInventory : null;
        return inventory != null ? FightAftermath.ItemsOf(inventory) : Enumerable.Empty<ItemData>();
    }
}
