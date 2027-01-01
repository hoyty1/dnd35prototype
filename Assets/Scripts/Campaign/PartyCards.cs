using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The party as the screen between fights shows it (gameplay loop step 32): a card for each member and what runs on him with its time.
/// It only reads. The counts are those of <see cref="RoundCounters"/>, so what the clock passes and what the player reads are one.
/// </summary>
public static class PartyCards
{
    private static readonly AbilityType[] Abilities = { AbilityType.STR, AbilityType.DEX, AbilityType.CON, AbilityType.INT, AbilityType.WIS, AbilityType.CHA };

    /// <summary>
    /// What runs out by itself on <paramref name="c"/> and what he carries, good or bad, by its name, with the rounds it still has: a spell,
    /// a condition, a class power, a spell on an item. What has no end is not in it, nor what acts each round (a bleeding wound).
    /// </summary>
    public static List<(string Name, int Rounds)> Running(CharacterController c)
        => RoundCounters.Of(c).Concat(RoundCounters.OfItems(RoundCounters.ItemsOn(c)))
            .Where(r => r.Label != null && !r.EachRound && !r.Recurs)
            .GroupBy(r => r.Label).Select(g => (g.Key, g.Min(r => r.RoundsLeft))).ToList();

    /// <summary>What of it is over when <paramref name="rounds"/> rounds have passed, each with whom it runs on: "Bless: Ana, Bo".</summary>
    public static List<string> EndingWithin(IEnumerable<CharacterController> party, long rounds)
        => party.Where(c => c != null && c.Stats != null)
            .SelectMany(c => Running(c).Where(r => r.Rounds <= rounds).Select(r => (r.Name, Who: c.Stats.CharacterName)))
            .GroupBy(e => e.Name).Select(g => g.Key + ": " + string.Join(", ", g.Select(e => e.Who))).ToList();

    /// <summary>"8 rounds" below a minute, else as the clock says it ("1 h 50 min").</summary>
    public static string Time(int rounds)
        => rounds >= SpellDurationRules.RoundsPerMinute ? CampContext.Words(rounds) : rounds == 1 ? "1 round" : rounds + " rounds";

    /// <summary>
    /// The card of <paramref name="c"/>: hit points and state, conditions, harm to his scores, spells left, daily uses left and what runs on
    /// him. Setting out now passes <paramref name="untilFight"/> rounds (the rest of the morning's hour; none in a break): what does not last so long is
    /// marked.
    /// </summary>
    public static string Of(CharacterController c, long untilFight)
    {
        CharacterStats stats = c.Stats;
        string head = $"<b>{stats.CharacterName}</b>, {stats.ClassSummary}: ";
        if (c.IsDead || stats.IsDead)
            return head + "dead";

        var state = new List<string> { $"{stats.CurrentHP} of {stats.TotalMaxHP} hp" };
        if (stats.NonlethalDamage > 0)
            state.Add(stats.NonlethalDamage + " nonlethal");
        if (c.CurrentHPState != HPState.Healthy)
            state.Add(c.CurrentHPState.ToString().ToLowerInvariant());
        if (AftermathRound.NeedsHelp(c))
            state.Add(BleedingRules.IsBleeding(c) ? "<color=#FF9080>bleeds</color>" : "<color=#FF9080>needs first aid</color>");

        var lines = new List<string> { head + string.Join(", ", state) };
        void Line(string name, IEnumerable<string> parts)
        {
            string all = string.Join(", ", parts);
            if (all.Length > 0)
                lines.Add($"   {name}: {all}");
        }
        string Ends(int rounds) => rounds <= untilFight ? $"{Time(rounds)}, <color=#FFC060>over before the fight</color>" : Time(rounds);

        List<StatusEffect> conditions = c.GetActiveConditions().Where(e => e != null).ToList();
        string NameOf(StatusEffect e) => ConditionRules.GetDefinition(e.Type).DisplayName;
        Line("Conditions", conditions.Select(e => e.RemainingRounds > 0 ? $"{NameOf(e)} ({Ends(e.RemainingRounds)})" : NameOf(e)).Distinct());
        Line("Harm", Harm(c));
        Line("Spells left", SpellsLeft(c));
        Line("Uses left today", UsesLeft(c));
        var shown = new HashSet<string>(conditions.Select(NameOf));
        IEnumerable<string> endless = c.StatusEffectManager == null ? Enumerable.Empty<string>()
            : c.StatusEffectManager.ActiveEffects.Where(e => e != null && e.RemainingRounds < 0 && e.SpellName != null).Select(e => e.SpellName + " (no end)");
        Line("Running", Running(c).Where(r => !shown.Contains(r.Name)).Select(r => $"{r.Name} ({Ends(r.Rounds)})").Concat(endless));
        if (RecoveryRules.CannotFight(c))
            lines.Add("   <color=#FFC060>Cannot fight: stays behind if the party sets out now</color>");
        return string.Join("\n", lines);
    }

    /// <summary>The card of a dead member, in grey: since which day, and of what.</summary>
    public static string OfFallen(CampaignMember member)
        => $"<color=#8C8C8C><b>{member.Name}</b>, {member.Controller.Stats.ClassSummary}: dead since day {CampaignClock.DayAt(member.Fallen.DiedAt)} ({member.Fallen.Cause})</color>";

    private static IEnumerable<string> Harm(CharacterController c)
    {
        CharacterStats stats = c.Stats;
        foreach (AbilityType ability in Abilities)
            foreach ((string kind, int points) in new[] { ("damage", stats.GetAbilityDamage(ability)), ("drain", stats.GetAbilityDrain(ability)), ("curse", stats.GetCursePenalty(ability)) })
                if (points != 0)
                    yield return $"{ability} {kind} {Math.Abs(points)}";
        foreach (ActiveDisease disease in c.ActiveDiseases)
            if (disease != null && disease.DiseaseData != null && !disease.IsIncubating) // nobody knows of it before
                yield return disease.DiseaseData.Name;
    }

    /// <summary>By caster class and spell level: "Wizard 0th 3/3, 1st 1/2".</summary>
    private static IEnumerable<string> SpellsLeft(CharacterController c)
    {
        SpellcastingComponent casting = c.Spellcasting;
        if (casting == null)
            yield break;
        foreach (IGrouping<string, SpellSlot> cls in casting.SpellSlots.Where(s => s != null).GroupBy(s => s.CasterClassName))
            yield return (cls.Key + " " + string.Join(", ", cls.GroupBy(s => s.Level).OrderBy(g => g.Key).Select(g => $"{Ordinal(g.Key)} {g.Count(s => s.CanCast)}/{g.Count()}"))).Trim();
        foreach (SpontaneousCastingData data in casting.SpontaneousClasses)
        {
            int[] most = data.GetSlotsMaxArray(), left = data.GetSlotsRemainingArray();
            yield return data.CasterClassName + " " + string.Join(", ", Enumerable.Range(0, most.Length).Where(l => most[l] > 0).Select(l => $"{Ordinal(l)} {left[l]}/{most[l]}"));
        }
    }

    public static string Ordinal(int level) => level switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => level + "th" };

    private static IEnumerable<string> UsesLeft(CharacterController c)
    {
        CharacterStats stats = c.Stats;
        foreach ((string name, int left, int most) in new[]
                 {
                     ("rage", stats.MaxRagesPerDay - stats.RagesUsedToday, stats.MaxRagesPerDay),
                     ("turn undead", stats.MaxTurnUndeadAttemptsPerDay - stats.TurnUndeadAttemptsUsedToday, stats.MaxTurnUndeadAttemptsPerDay),
                     ("bardic music", BardicMusicRules.UsesLeft(stats), BardicMusicRules.UsesPerDay(stats)),
                     ("wild shape", WildShapeRules.UsesLeft(stats), WildShapeRules.UsesPerDay(stats)),
                     ("smite", SmiteRules.UsesLeft(stats), SmiteRules.UsesPerDay(stats)),
                     ("stunning fist", StunningFistRules.UsesLeft(stats), stats.StunningFistUsesPerDay),
                     ("lay on hands", LayOnHandsRules.RemainingPool(stats), LayOnHandsRules.MaxPool(stats)),
                 })
            if (most > 0)
                yield return $"{name} {Math.Max(0, left)}/{most}";
        foreach (SpellLikeAbility ability in SpellLikeAbilityRules.Listed(c))
            if (!ability.IsAtWill)
                yield return $"{SpellDatabase.GetSpell(ability.SpellId)?.Name ?? ability.SpellId} {stats.SpellLikeAbilities.UsesLeft(ability.SpellId)}/{ability.UsesPerDay}";
        foreach ((string domain, int used) in new[]
                 {
                     ("Strength", stats.StrengthDomainUsesToday), ("Destruction", stats.DestructionDomainUsesToday), ("Death", stats.DeathDomainUsesToday),
                     ("Sun", stats.SunDomainUsesToday), ("Travel", stats.TravelDomainUsesToday), ("Luck", stats.LuckDomainUsesToday),
                 })
            if (stats.HasDomain(domain))
                yield return $"{domain} domain {(used > 0 ? 0 : 1)}/1";
    }
}
