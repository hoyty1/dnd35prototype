using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The stench rule (batch 16 step 14, docs/designs/mm_specials_batch16.md R8 and DR6; CRE-031): the ghast's (MM p.119)
/// and the troglodyte's (MM p.247), read from the bearer's <see cref="StenchDefinition"/>. The same for every bearer and
/// every creature, PC or NPC: <see cref="SaveAtBearerTurnStart"/> runs from GameManager.BeginActingTurn, after the
/// bearer's aura and before the IsControllable fork.
/// <list type="bullet">
/// <item>Timing (delegated RAW reading DR6, 2026-12-03): both entries are silent on when the save is made, so the stench
/// fires once per round at the start of the bearer's acting turn, the timing of every aura since batch 13 step 19 (D13);
/// the troglodyte's "when angry or frightened" is read as always in combat.</item>
/// <item>Who saves (<see cref="Immunity"/>): every living creature within the stench's range of the bearer's space, allies
/// included (both entries say "living creatures"; the troglodyte's "all living creatures (except troglodytes)"), never the
/// bearer: not an undead or a construct (not alive, MM p.317, p.307); not one of the bearer's kind where the entry says so
/// (the troglodyte; the same base creature id, as the gaze's own kind); not a creature immune to poison (both entries;
/// <see cref="CharacterStats.IsImmuneToPoison"/>, neutralize poison's immunity); not a creature without a Constitution
/// score against a Fortitude save (MM p.312); not one that saved against this bearer's stench (24 hours: the aura ledger,
/// kept for the encounter, cleared with it by AIService.ClearAuraSaveImmunities and, for one reused slot,
/// AIService.ForgetAuraSaveImmunities, CRE-046); and not one still sickened by this bearer's stench (delegated RAW
/// reading 2026-12-03: the effect lasts its duration, so a creature still under it makes no new save that would only
/// renew it). That last test reads this class's own ledger, one record per (creature, bearer) with the round its
/// sickness lasts until, not the condition's tracked source: a creature carries one Sickened instance, whose source a
/// later application (a second bearer, Ghoul Touch) overwrites. The ledger is cleared with the aura ledger
/// (<see cref="ClearAll"/>, <see cref="Forget"/>). Unconscious, dying, stable, asleep and helpless creatures are living
/// creatures and save too; only the dead do not (delegated RAW reading 2026-12-03).</item>
/// <item>The DC is figured at read time (<see cref="SaveDC"/>): 10 + half the bearer's racial Hit Dice + the modifier
/// of the entry's ability (MM p.7; the ghast's Charisma, MM p.119; the troglodyte's Constitution, MM p.247), so a
/// troglodyte cleric with a higher Constitution has a higher DC.</item>
/// <item>The save goes through the one save roll (SaveRollRules) as a poison effect of the bearer (both entries: a
/// creature resistant to poison adds its bonus, the dwarf's +2, PHB p.15; the bearer is the source, so a protection ward
/// applies, PHB p.266). A success records the 24-hour immunity; a failure applies the entry's condition (sickened) for
/// its duration (the ghast 1d6+4 minutes, 10 rounds a minute, DR6; the troglodyte 10 rounds), with the bearer as its
/// source.</item>
/// <item>A neutralize poison spell removes the sickness (both entries; <see cref="RemoveStenchSickness"/>), and only
/// the stench's: a sickness another source still holds stays (the instance a later Ghoul Touch relabelled stays as it
/// is; one a stench relabelled is put back with its own source and remaining rounds). Delay poison is a placeholder
/// spell (no effect is modelled), so its half of the clause has no caller yet.</item>
/// </list>
/// Every save is marked (<see cref="SpecialTrace.StenchSave"/>: the bearer, the stench, the saver's side, the roll and
/// the result) and logged.
/// </summary>
public static class StenchRules
{
    /// <summary>The dice context of a creature's save against a stench (SaveRollRules; a test can force it by this label).</summary>
    public const string SaveDiceContext = "Stench save";

    /// <summary>The dice context of a stench's duration dice (DiceService; the ghast's 1d6 minutes).</summary>
    public const string DurationDiceContext = "Stench duration";

    /// <summary>The source category the stench's condition records (ConditionService), read by <see cref="RemoveStenchSickness"/>.</summary>
    public const string SourceCategory = "Stench";

    /// <summary>The name a stench's 24-hour immunity is kept under in the aura ledger (AIService.GrantAuraSaveImmunity).</summary>
    public const string LedgerName = "Stench";

    /// <summary>A non-stench condition a stench failure relabelled (ConditionService keeps one instance per type): put back by <see cref="RemoveStenchSickness"/> while it lasts.</summary>
    private sealed class HeldCondition
    {
        public CharacterController Source;
        public string SourceName;
        public string SourceCategory;
        public string SourceId;
        public object Data;
        public int UntilRound;
    }

    /// <summary>(creature, bearer) -> the round the bearer's stench sickness lasts until (a failed save's round + its rounds).</summary>
    private static readonly Dictionary<(CharacterController target, CharacterController bearer), int> _sickUntil =
        new Dictionary<(CharacterController target, CharacterController bearer), int>();

    /// <summary>creature -> the non-stench condition of the same type it had when a stench relabelled it.</summary>
    private static readonly Dictionary<CharacterController, HeldCondition> _heldOther = new Dictionary<CharacterController, HeldCondition>();

    /// <summary>Clears the stench ledger (with AIService.ClearAuraSaveImmunities: a new encounter or scene).</summary>
    public static void ClearAll()
    {
        _sickUntil.Clear();
        _heldOther.Clear();
    }

    /// <summary>Drops every record in which <paramref name="c"/> is the creature or the bearer (with AIService.ForgetAuraSaveImmunities: a reused slot, CRE-046).</summary>
    public static void Forget(CharacterController c)
    {
        if (ReferenceEquals(c, null))
            return;
        if (_sickUntil.Count > 0)
        {
            var drop = new List<(CharacterController target, CharacterController bearer)>();
            foreach (var key in _sickUntil.Keys)
                if (ReferenceEquals(key.target, c) || ReferenceEquals(key.bearer, c))
                    drop.Add(key);
            for (int i = 0; i < drop.Count; i++)
                _sickUntil.Remove(drop[i]);
        }
        _heldOther.Remove(c);
    }

    /// <summary>
    /// Whether <paramref name="target"/> is still under <paramref name="bearer"/>'s stench at <paramref name="round"/>:
    /// a failed save's record that has not run out, and the condition still on it (a cure ended it otherwise).
    /// </summary>
    public static bool IsUnderStenchOf(CharacterController target, CharacterController bearer, StenchDefinition stench, int round)
        => target != null && bearer != null && stench != null
           && _sickUntil.TryGetValue((target, bearer), out int until) && round < until
           && target.HasCondition(stench.Condition);

    /// <summary>
    /// <paramref name="bearer"/>'s stench DC: 10 + half its racial Hit Dice + the modifier of the entry's ability
    /// (<see cref="StenchDefinition.DcAbility"/>; MM p.7), or the printed <see cref="StenchDefinition.SaveDC"/> when the
    /// entry names no ability or the bearer has no such score.
    /// </summary>
    public static int SaveDC(CharacterController bearer, StenchDefinition stench)
    {
        if (stench == null)
            return 0;
        CharacterStats st = bearer != null ? bearer.Stats : null;
        if (st == null || stench.DcAbility == AbilityType.None || !st.HasAbilityScore(stench.DcAbility))
            return stench.SaveDC;
        int mod;
        switch (stench.DcAbility)
        {
            case AbilityType.STR: mod = st.STRMod; break;
            case AbilityType.DEX: mod = st.DEXMod; break;
            case AbilityType.CON: mod = st.CONMod; break;
            case AbilityType.INT: mod = st.INTMod; break;
            case AbilityType.WIS: mod = st.WISMod; break;
            case AbilityType.CHA: mod = st.CHAMod; break;
            default: return stench.SaveDC;
        }
        return 10 + Mathf.Max(0, st.RacialHitDice) / 2 + mod;
    }

    /// <summary><paramref name="c"/>'s stench, or null when it has none.</summary>
    public static StenchDefinition StenchOf(CharacterController c)
        => c != null ? c.GetStenchDefinition() : null;

    /// <summary>The stench's range in squares (10 ft. = 2), at least 1.</summary>
    public static int RangeSquares(StenchDefinition stench)
        => stench != null ? Mathf.Max(1, stench.RangeFeet / 5) : 0;

    /// <summary>Whether <paramref name="target"/> is within <paramref name="bearer"/>'s stench (the creature distance from the bearer's space, in three dimensions, as an aura's).</summary>
    public static bool InRange(CharacterController bearer, CharacterController target, StenchDefinition stench)
        => bearer != null && target != null && stench != null
           && bearer.GetMinimumDistanceToTarget(target, chebyshev: false) <= RangeSquares(stench);

    /// <summary>Whether <paramref name="c"/> is a living creature for a stench (neither undead nor construct, MM p.317, p.307).</summary>
    public static bool IsLiving(CharacterController c)
        => c != null && c.Stats != null && SpellCaster.IsLivingCreature(c.Stats);

    /// <summary>
    /// Why <paramref name="target"/> makes no save against <paramref name="bearer"/>'s stench, or null when it saves (see
    /// the class summary). <paramref name="round"/> is the current round for the still-sickened test
    /// (<see cref="IsUnderStenchOf"/>), or negative to skip it. Pure: rolls nothing.
    /// </summary>
    public static string Immunity(CharacterController target, CharacterController bearer, StenchDefinition stench, int round = -1)
    {
        if (target == null || target.Stats == null || stench == null)
            return "no effect";
        if (target == bearer)
            return "its own stench";
        if (stench.LivingOnly && !IsLiving(target))
            return "not a living creature (MM p.307, p.317)";
        if (stench.OwnKindExempt && GazeRules.SameKind(target, bearer))
            return "the bearer's own kind is unaffected (MM p.247)";
        if (stench.PoisonEffect && (target.Stats.IsImmuneToPoison() || target.Stats.NeutralizePoisonImmunityActive))
            return "immune to poison: unaffected (MM p.119, p.247)";
        if (stench.Save == SavingThrowType.Fortitude && !target.Stats.HasConstitution())
            return "no Constitution score: immune to effects that require a Fortitude save (MM p.312)";
        if (AIService.HasAuraSaveImmunity(target, bearer, LedgerName))
            return "saved against this creature's stench: immune for 24 hours";
        if (round >= 0 && IsUnderStenchOf(target, bearer, stench, round))
            return "already " + stench.Condition.ToString().ToLowerInvariant() + " by this stench";
        return null;
    }

    /// <summary>
    /// The rounds a failed save leaves a creature under <paramref name="stench"/>: (the dice + the bonus) units of
    /// <see cref="StenchDefinition.RoundsPerUnit"/> rounds, at least one unit (the ghast's 1d6+4 minutes, the
    /// troglodyte's 10 rounds).
    /// </summary>
    public static int RollDurationRounds(StenchDefinition stench, string diceContext = DurationDiceContext)
    {
        if (stench == null)
            return 0;
        int units = stench.DurationBonus;
        if (stench.DurationDiceCount > 0 && stench.DurationDieSides > 0)
            units += DiceService.RollMultiple(stench.DurationDiceCount, stench.DurationDieSides, diceContext);
        return Mathf.Max(1, units) * Mathf.Max(1, stench.RoundsPerUnit);
    }

    /// <summary>The save context of a stench: a poison effect of <paramref name="bearer"/> (both entries; SaveRules).</summary>
    public static SaveContext SaveContextFor(CharacterController bearer, StenchDefinition stench)
    {
        string bearerName = bearer != null && bearer.Stats != null ? bearer.Stats.CharacterName : "a creature";
        return new SaveContext(poison: stench == null || stench.PoisonEffect,
            label: bearerName + "'s " + (stench != null ? stench.Name : "stench").ToLowerInvariant(), sourceCaster: bearer);
    }

    /// <summary>
    /// <paramref name="bearer"/>'s stench at the start of its acting turn (DR6; see the class summary): every creature of
    /// <paramref name="all"/> within its range that is not immune saves; a success records the 24-hour immunity, a
    /// failure applies the condition. The same for every bearer and creature, PC or NPC. Returns true when any creature
    /// gained the condition (the caller refreshes the panels).
    /// </summary>
    public static bool SaveAtBearerTurnStart(CharacterController bearer, IList<CharacterController> all, GameManager gm)
    {
        StenchDefinition stench = StenchOf(bearer);
        if (stench == null || bearer.Stats == null || all == null || gm == null || gm.CurrentPhase == GameManager.TurnPhase.CombatOver)
            return false;
        if (CombatEndRules.IsOutOfFight(bearer))
            return false;

        string bearerName = bearer.Stats.CharacterName;
        int dc = SaveDC(bearer, stench);
        int round = Mathf.Max(0, gm.CurrentRound);
        string saveName = stench.Save == SavingThrowType.Fortitude ? "Fort" : stench.Save == SavingThrowType.Reflex ? "Ref" : "Will";
        bool header = false, affected = false;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController target = all[i];
            // Every living creature, conscious or not (MM p.119, p.247: "living creatures"); the dead are not.
            if (target == null || target == bearer || target.Stats == null || target.IsDead || target.IsRemovedFromPlay)
                continue;
            if (!InRange(bearer, target, stench))
                continue;

            string targetName = target.Stats.CharacterName;
            string immune = Immunity(target, bearer, stench, round);
            if (immune != null)
            {
                Debug.Log($"[Stench] {targetName} vs {bearerName}'s {stench.Name}: no save, {immune}");
                continue;
            }

            if (!header)
            {
                header = true;
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Special("🤢", $"{PartyLog.Who(bearer, bearerName)}'s {stench.Name.ToLowerInvariant()} fills the air ({stench.RangeFeet} ft., {saveName} DC {dc})."));
            }

            SaveRoll save = SaveRollRules.Roll(target.Stats, stench.Save, dc, SaveContextFor(bearer, stench), SaveDiceContext);
            string roll = $"{saveName}{PartyLog.Save(target, $"{save.Roll}+{save.Modifier}=", save.Total, save.NaturalSuffix)} vs DC {dc}{save.NaturalSuffix}";
            if (ScenarioHooks.Special != null)
                SpecialTrace.Mark(SpecialTrace.StenchSave, target, bearerName + "|" + stench.Name + "|"
                    + (TeamUtility.IsEnemy(bearer, target) ? "opponent" : "ally") + "|" + PartyLog.Plain(roll) + "|" + (save.Succeeded ? "saved" : "failed"));

            if (save.Succeeded)
            {
                AIService.GrantAuraSaveImmunity(target, bearer, LedgerName);
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Success("💪", $"  {PartyLog.Who(target, targetName)} resists the stench ({roll}) and is immune to {PartyLog.Who(bearer, bearerName)}'s stench for 24 hours."));
                continue;
            }

            int rounds = RollDurationRounds(stench);
            RememberHeldCondition(target, stench, gm, round);
            gm.ApplyCondition(target, stench.Condition, rounds, source: bearer, sourceNameOverride: bearerName,
                sourceCategory: SourceCategory, sourceId: stench.Name);
            _sickUntil[(target, bearer)] = round + rounds;
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🤢", $"  {PartyLog.Who(target, targetName)} is {stench.Condition.ToString().ToLowerInvariant()} by the stench for {rounds} rounds ({roll})!"));
            affected = true;
        }
        return affected;
    }

    /// <summary>
    /// Before a stench failure applies its condition over the same condition from another source (one instance per type:
    /// the stench's application relabels it), remembers that source and how long it still lasts, so a cure of the stench
    /// can put it back (<see cref="RemoveStenchSickness"/>).
    /// </summary>
    private static void RememberHeldCondition(CharacterController target, StenchDefinition stench, GameManager gm, int round)
    {
        ConditionService.ActiveCondition held = FindTracked(target, stench.Condition, gm);
        if (held == null)
        {
            _heldOther.Remove(target);
            return;
        }
        if (string.Equals(held.SourceCategory, SourceCategory, System.StringComparison.Ordinal))
            return; // already a stench's: an earlier record (if any) stands
        _heldOther[target] = new HeldCondition
        {
            Source = held.Source,
            SourceName = held.SourceName,
            SourceCategory = held.SourceCategory,
            SourceId = held.SourceId,
            Data = held.Data,
            UntilRound = held.RemainingRounds < 0 ? int.MaxValue : round + held.RemainingRounds
        };
    }

    private static ConditionService.ActiveCondition FindTracked(CharacterController target, CombatConditionType type, GameManager gm)
    {
        List<ConditionService.ActiveCondition> active = gm.GetActiveConditions(target);
        if (active == null)
            return null;
        for (int i = 0; i < active.Count; i++)
            if (active[i] != null && active[i].Type == type)
                return active[i];
        return null;
    }

    /// <summary>
    /// Ends the stench's sickness on <paramref name="target"/> (both entries: a neutralize poison spell removes the effect;
    /// GameManager.TryResolveNeutralizePoisonSpellEffect), and only the stench's: the target's stench records are cleared;
    /// the condition is removed when the stench holds it; when another source holds it now (its tracked source is not a
    /// stench: a later Ghoul Touch relabelled it) it stays; when the stench relabelled another source's condition that
    /// still lasts, that source's condition is put back for its remaining rounds. True when a stench's effect ended.
    /// </summary>
    public static bool RemoveStenchSickness(CharacterController target, GameManager gm)
    {
        if (target == null || target.Stats == null || gm == null)
            return false;
        int round = Mathf.Max(0, gm.CurrentRound);

        bool hadRecord = false;
        CombatConditionType type = CombatConditionType.Sickened;
        var drop = new List<(CharacterController target, CharacterController bearer)>();
        foreach (var kv in _sickUntil)
        {
            if (!ReferenceEquals(kv.Key.target, target))
                continue;
            drop.Add(kv.Key);
            StenchDefinition s = StenchOf(kv.Key.bearer);
            if (s != null && round < kv.Value && target.HasCondition(s.Condition))
            {
                hadRecord = true;
                type = s.Condition;
            }
        }
        for (int i = 0; i < drop.Count; i++)
            _sickUntil.Remove(drop[i]);
        _heldOther.TryGetValue(target, out HeldCondition other);
        _heldOther.Remove(target);

        ConditionService.ActiveCondition tracked = FindTracked(target, type, gm);
        if (tracked == null)
            return false;
        if (!string.Equals(tracked.SourceCategory, SourceCategory, System.StringComparison.Ordinal))
            return hadRecord; // another source holds the condition now: it stays; the stench's part is over

        gm.RemoveCondition(target, type);
        if (other != null && other.UntilRound > round)
        {
            int rounds = other.UntilRound == int.MaxValue ? -1 : other.UntilRound - round;
            gm.ApplyCondition(target, type, rounds, source: other.Source, data: other.Data, sourceNameOverride: other.SourceName,
                sourceCategory: other.SourceCategory, sourceId: other.SourceId);
        }
        return true;
    }
}
