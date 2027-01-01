using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The per-bearer immunities to a frightful presence (MM p.309: a creature that saves is immune to that same creature's
/// frightful presence for 24 hours; delegated RAW reading 2026-10-29, decision D12: kept for the encounter, since no
/// encounter lasts 24 hours). Cleared at the end of an encounter with the aura immunities and, for one controller, when its
/// slot gets a new creature (CRE-046, <see cref="GameManager.ResetCharacterSlotForSpawn"/>).
/// </summary>
public static class FrightfulPresenceLedger
{
    private static readonly HashSet<(CharacterController Target, CharacterController Bearer)> _immune
        = new HashSet<(CharacterController Target, CharacterController Bearer)>();

    /// <summary>Whether <paramref name="target"/> saved against <paramref name="bearer"/>'s presence this encounter.</summary>
    public static bool IsImmune(CharacterController target, CharacterController bearer)
        => target != null && bearer != null && _immune.Contains((target, bearer));

    /// <summary>Records <paramref name="target"/>'s successful save against <paramref name="bearer"/>'s presence.</summary>
    public static void GrantImmunity(CharacterController target, CharacterController bearer)
    {
        if (target != null && bearer != null)
            _immune.Add((target, bearer));
    }

    /// <summary>Drops every immunity (the end of an encounter, a new party).</summary>
    public static void Clear() => _immune.Clear();

    /// <summary>
    /// Drops every immunity in which <paramref name="character"/> is the bearer or the creature that saved: used when the
    /// controller is reused for a different creature (CRE-046), the twin of <see cref="AIService.ForgetAuraSaveImmunities"/>.
    /// </summary>
    public static void Forget(CharacterController character)
    {
        if (character == null || _immune.Count == 0)
            return;
        _immune.RemoveWhere(k => ReferenceEquals(k.Target, character) || ReferenceEquals(k.Bearer, character));
    }

    /// <summary>The number of recorded immunities (tests).</summary>
    public static int Count => _immune.Count;
}

/// <summary>
/// GameManager partial class: the monster triggers every bearer fires, PC or NPC (batch 13 step 19,
/// docs/designs/action_catalog_batch13.md; AI-041, CRE-039, AI-053; decisions D12 and D13).
/// - <see cref="TriggerFrightfulPresence"/>: frightful presence (MM p.69, p.309), fired by the attack-sequence executor
///   (<c>RunAttackSequence</c>, attacks of opportunity included), a charge's declaration (<c>ExecuteCharge</c>) and a
///   breath (the breath core).
/// - <see cref="ProcessTurnStartAura"/>: a supernatural aura (gibbering, babble, moan), fired once per round at the start
///   of the bearer's acting turn (<c>BeginActingTurn</c>), compelled turns included. A gaze is not an aura here since
///   batch 16 step 12: each looker saves at its own turn start (<see cref="GazeRules.SaveAtTurnStart"/>, MM p.309).
/// - <see cref="ApplyAuraEffect"/>: the one applier of an aura's or a gaze's effect on a creature that failed its save.
/// </summary>
public partial class GameManager
{
    /// <summary>The dice context of a frightful presence's duration roll (DiceService; a test can force it by this label).</summary>
    public const string FrightfulPresenceDurationContext = "Frightful presence duration";

    /// <summary>The source id of the fear a frightful presence applies (the no-re-roll test reads it with the bearer).</summary>
    public const string FrightfulPresenceSourceId = "FrightfulPresence";

    /// <summary>The dice context of each creature's save against an aura (SaveRollRules; a test can force it by this label).</summary>
    public const string AuraSaveDiceContext = "Aura save";

    /// <summary>The dice context of an aura's random duration (DiceService; a test can force it by this label).</summary>
    public const string AuraDurationContext = "Aura duration";

    /// <summary>
    /// Fires <paramref name="bearer"/>'s frightful presence for one action (<paramref name="action"/>: "attacks", "charges",
    /// "breathes"), the same for every bearer, PC or NPC. Explicit RAW (MM p.69 for dragons, MM p.309 for every bearer;
    /// decision D12): it affects only opponents with fewer Hit Dice than the bearer (<c>GetHitDice</c>) within its radius
    /// (the entry's: 30 ft x the age category for a dragon), and a dragon ignores another dragon's presence; it is a
    /// mind-affecting fear effect, so a creature immune to either is unaffected (MM p.309, PHB p.44); each makes a Will save
    /// at the entry's DC; a success makes it immune to this bearer's presence for 24 hours, a failure panics a creature with
    /// HD at or below the entry's threshold and shakes any other, for the entry's dice of rounds (4d6 for a dragon).
    /// Delegated RAW readings (2026-10-29, D12, docs/systems/RULES_COVERAGE.md 4.1): it fires once per attack sequence,
    /// charge or breath, not once per attack roll; an attack of opportunity is an attack and fires it; the witnesses are the
    /// opponents in the radius that can see the bearer (<c>CanVisuallyPerceive</c>, the sight test) and are still in the
    /// fight; a creature still shaken, frightened or panicked by this bearer is not asked again; the immunity lasts the
    /// encounter (<see cref="FrightfulPresenceLedger"/>). Synchronous: the attack sequence of an attack of opportunity
    /// calls it inline.
    /// </summary>
    internal void TriggerFrightfulPresence(CharacterController bearer, string action)
    {
        if (bearer == null || bearer.Stats == null || !bearer.HasFrightfulPresence || CurrentPhase == TurnPhase.CombatOver)
            return;
        FrightfulPresenceDefinition fp = bearer.GetFrightfulPresenceDefinition();
        if (fp == null)
            return;

        int bearerHD = bearer.Stats.GetHitDice();
        int radiusSquares = Mathf.Max(1, fp.RangeFeet / 5);
        bool bearerIsDragon = IsDragonForFrightfulPresence(bearer);

        var witnesses = new List<CharacterController>();
        List<CharacterController> all = GetAllCharacters();
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (IsFrightfulPresenceWitness(bearer, c, bearerHD, radiusSquares, bearerIsDragon))
                witnesses.Add(c);
        }

        string bearerName = bearer.Stats.CharacterName;
        if (witnesses.Count == 0)
        {
            Debug.Log($"[FrightfulPresence] {bearerName} {action}: no opponent in {fp.RangeFeet} ft can be affected.");
            return;
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("😱", $"<b>{PartyLog.Who(bearer, bearerName)}</b> {action}: its Frightful Presence unsettles its foes! (Will DC {fp.SaveDC}, {fp.RangeFeet} ft.)"));

        for (int i = 0; i < witnesses.Count; i++)
        {
            CharacterController target = witnesses[i];
            string targetName = target.Stats.CharacterName;
            int targetHD = target.Stats.GetHitDice();

            // A Will save against a fear effect (SaveRules: morale against fear, CHR-018), through the one save roll
            // (SaveRollRules); the context names the bearer, so a bonus against the creature causing the fear applies
            // (an alignment ward, PHB p.266).
            SaveRoll fearSave = SaveRollRules.Roll(target.Stats, SavingThrowType.Will, fp.SaveDC,
                SaveContext.FearFrom(bearerName + "'s frightful presence", bearer), FrightfulPresenceSaveContext);

            if (fearSave.Succeeded)
            {
                FrightfulPresenceLedger.GrantImmunity(target, bearer);
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("✅", $"  {PartyLog.Who(target, targetName)} resists the Frightful Presence (Will{PartyLog.Save(target, $"{fearSave.Roll}+{fearSave.Modifier}=", fearSave.Total, fearSave.NaturalSuffix)} vs DC {fp.SaveDC}{fearSave.NaturalSuffix}) and is immune to {PartyLog.Who(bearer, bearerName)}'s for 24 hours."));
                continue;
            }

            int rounds = Mathf.Max(1, DiceService.RollMultiple(Mathf.Max(1, fp.DurationDice), Mathf.Max(1, fp.DurationDieSides), FrightfulPresenceDurationContext));
            bool panicked = targetHD <= fp.HDThresholdForPanic;
            CombatConditionType fear = panicked ? CombatConditionType.Panicked : CombatConditionType.Shaken;
            ApplyCondition(target, fear, rounds, source: bearer, sourceNameOverride: bearerName,
                sourceCategory: "Frightful presence", sourceId: FrightfulPresenceSourceId);
            CombatUI?.ShowCombatLog(CombatLogHelper.Info(panicked ? "😱" : "😰",
                $"  {PartyLog.Who(target, targetName)} is <b>{(panicked ? "Panicked" : "Shaken")}</b> for {rounds} rounds! (Will{PartyLog.Save(target, $"{fearSave.Roll}+{fearSave.Modifier}=", fearSave.Total, fearSave.NaturalSuffix)} vs DC {fp.SaveDC}{fearSave.NaturalSuffix}{PartyLog.Hd(target, $", {targetHD} HD")})"));
        }

        UpdateAllStatsUI();
    }

    /// <summary>
    /// Whether <paramref name="c"/> witnesses <paramref name="bearer"/>'s action and may be affected by its frightful
    /// presence now (D12; see <see cref="TriggerFrightfulPresence"/>). Pure: rolls nothing.
    /// </summary>
    internal bool IsFrightfulPresenceWitness(CharacterController bearer, CharacterController c, int bearerHD, int radiusSquares, bool bearerIsDragon)
    {
        if (c == null || c == bearer || c.Stats == null || CombatEndRules.IsOutOfFight(c))
            return false;
        // Opponents only (MM p.309).
        if (!TeamUtility.IsEnemy(bearer, c))
            return false;
        // Only opponents with fewer Hit Dice than the bearer (MM p.309, p.69).
        if (c.Stats.GetHitDice() >= bearerHD)
            return false;
        // Dragons ignore the frightful presence of other dragons (MM p.69).
        if (bearerIsDragon && IsDragonForFrightfulPresence(c))
            return false;
        // A mind-affecting fear effect (MM p.309): immunity to either keeps a creature out (an undead, a paladin's aura of
        // courage, PHB p.44).
        if (SpellUtilities.IsImmuneToMindAffecting(c) || c.Stats.IsImmuneToFear)
            return false;
        // In the radius, measured from the bearer's space (PHB p.147 count).
        if (bearer.GetMinimumDistanceToTarget(c, chebyshev: false) > radiusSquares)
            return false;
        // A witness sees the bearer (delegated RAW reading, D12), with its eyes, as for a gaze or the mummy's despair: blindsight
        // shows no frightful sight (batch 17 step 7).
        if (!SightRules.SeesWithEyes(c, bearer))
            return false;
        // Immune for 24 hours after a save (MM p.309), kept for the encounter.
        if (FrightfulPresenceLedger.IsImmune(c, bearer))
            return false;
        // Still shaken, frightened or panicked by this bearer: not asked again (delegated RAW reading, D12).
        return !IsAfraidOf(c, bearer);
    }

    private static bool IsDragonForFrightfulPresence(CharacterController c)
        => c != null && c.Stats != null && string.Equals(c.Stats.CreatureType, "Dragon", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether <paramref name="c"/> is shaken, frightened or panicked with <paramref name="source"/> as the condition's source.</summary>
    private bool IsAfraidOf(CharacterController c, CharacterController source)
    {
        List<ConditionService.ActiveCondition> active = GetActiveConditions(c);
        if (active == null)
            return false;
        for (int i = 0; i < active.Count; i++)
        {
            ConditionService.ActiveCondition cond = active[i];
            if (cond == null || cond.Source != source)
                continue;
            CombatConditionType t = ConditionRules.Normalize(cond.Type);
            if (t == CombatConditionType.Shaken || t == CombatConditionType.Frightened || t == CombatConditionType.Panicked)
                return true;
        }
        return false;
    }

    /// <summary>
    /// <paramref name="bearer"/>'s supernatural aura at the start of its acting turn (moved from the AI turn in batch 13
    /// step 19; delegated RAW reading 2026-10-29, decision D13, docs/systems/RULES_COVERAGE.md 4.1: the MM is silent on the
    /// timing, so an aura fires once per round, at the start of the bearer's acting turn, for every bearer, AI-run,
    /// controllable or compelled, and each creature in range saves at most once per round against it, since this runs once
    /// per acting turn). The creatures in range (the aura's radius from the bearer's square) make the aura's save; a
    /// mind-affecting aura spares the creatures immune to mind-affecting effects; a creature already under the aura's
    /// condition is not asked again, nor one that saved against this bearer's aura when the aura grants immunity on a save
    /// (24 hours, MM; kept for the encounter, AIService's aura ledger). An aura that affects all creatures
    /// (<see cref="AuraAbilityDefinition.AffectsAllCreatures"/>: gibbering, MM p.126) spares only the creatures with an aura
    /// of the same name (the other mouthers), allies included; any other aura affects opponents only. Since batch 16 step 12
    /// a gaze (<see cref="AuraAbilityDefinition.IsGaze"/>) is skipped: its lookers save at their own turn start
    /// (<see cref="GazeRules.SaveAtTurnStart"/>, MM p.309); the immunities that go with the aura's effect id are the ones a
    /// gaze reads (<see cref="AuraEffectRules.Immunity"/>: no Constitution against a Fortitude save; the mind-affecting,
    /// death, stun and paralysis immunities; a sonic aura that is not heard; the Hit Dice cap and the immunity after any
    /// save, which no turn-start aura sets: the scare, the despair and the bay do, resolved in AuraTriggerRules), and the
    /// bearer is the save's source (an alignment ward applies). A silenced bearer's sonic aura makes no sound (PHB p.279),
    /// and a sonic aura spreads round a wall or is stopped by a sealed barrier (MM p.315; AuraTriggerRules.SpreadSquares).
    /// Returns true when it affected any creature.
    /// </summary>
    internal bool ProcessTurnStartAura(CharacterController bearer)
    {
        if (bearer == null || bearer.Stats == null || !bearer.HasAuraAbility || CurrentPhase == TurnPhase.CombatOver)
            return false;

        AuraAbilityDefinition aura = bearer.GetAuraAbilityDefinition();
        // A gaze has its own rule (GazeRules), and since batch 16 step 18 (CRE-079) a sight-triggered aura (the mummy's
        // despair: each viewer saves at its own turn start, AuraTriggerRules.SightSaveAtTurnStart) and an ability used as a
        // standard action (the krenshar's scare, the cloaker's moan, the shadow mastiff's bay: the sonic-attack entry) do
        // not fire here.
        if (aura == null || aura.IsGaze || aura.Trigger != AuraTrigger.BearerTurnStart)
            return false;

        string bearerName = bearer.Stats.CharacterName;
        if (aura.IsSonic && AuraEffectRules.IsSilenced(bearer))
        {
            Debug.Log($"[Aura] {bearerName} is silenced: its {aura.Name} makes no sound (PHB p.279)");
            return false;
        }
        int rangeSquares = aura.RangeFeet / 5;
        SaveType saveType = aura.IsWillSave ? SaveType.Will : SaveType.Fortitude;
        string saveTypeName = aura.IsWillSave ? "Will" : "Fort";
        CombatConditionType? effectCondition = AuraEffectRules.ConditionFor(aura.Effect);
        CombatConditionType conditionType = effectCondition ?? CombatConditionType.Confused; // the save context's fear flag

        Debug.Log($"[Aura] {bearerName} activating {aura.Name} (DC {aura.SaveDC}, {saveTypeName}, range {aura.RangeFeet} ft, effect {aura.Effect}, mind-affecting={aura.IsMindAffecting}, all creatures={aura.AffectsAllCreatures})");

        CombatUI?.ShowCombatLog(CombatLogHelper.Special("🔊", $"{PartyLog.Who(bearer, bearerName)}'s {aura.Name} echoes across the battlefield!"));

        List<CharacterController> all = GetAllCharacters();
        HashSet<Vector2Int> spread = aura.IsSonic ? AuraTriggerRules.SpreadSquares(bearer, rangeSquares) : null;
        int affected = 0;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController candidate = all[i];
            if (candidate == null || candidate == bearer || candidate.Stats == null || CombatEndRules.IsOutOfFight(candidate))
                continue;

            if (aura.AffectsAllCreatures)
            {
                // Every creature but the bearer's kind (MM p.126: all creatures other than mouthers).
                AuraAbilityDefinition own = candidate.HasAuraAbility ? candidate.GetAuraAbilityDefinition() : null;
                if (own != null && string.Equals(own.Name, aura.Name, System.StringComparison.Ordinal))
                    continue;
            }
            else if (!TeamUtility.IsEnemy(bearer, candidate))
            {
                continue;
            }

            // In range, measured from the bearer's space (PHB p.147 count), as for the frightful presence.
            if (bearer.GetMinimumDistanceToTarget(candidate, chebyshev: false) > rangeSquares
                || !AuraTriggerRules.SpreadReaches(spread, bearer, candidate))
                continue;

            // The immunities every aura and gaze share (AuraEffectRules.Immunity, batch 16 step 12 review): the Hit Dice
            // cap (no turn-start aura sets it; the lich's aura, MM p.167, is sight-triggered), no Constitution score against a Fortitude save (MM p.312),
            // the full mind-affecting immunity (PHB p.309, the same test as the frightful presence's), the death, stun and
            // paralysis immunities by type and death ward, and the 24-hour immunity after a save.
            string immune = AuraEffectRules.Immunity(candidate, bearer, aura);
            if (immune != null)
            {
                Debug.Log($"[Aura] {candidate.Stats.CharacterName}: no save against {bearerName}'s {aura.Name}, {immune}");
                continue;
            }

            if (effectCondition.HasValue && candidate.HasCondition(effectCondition.Value))
            {
                Debug.Log($"[Aura] {candidate.Stats.CharacterName} already has {conditionType}, skipping");
                continue;
            }

            // The bearer is the save's source, as for a gaze: an alignment ward's bonus applies against an evil bearer
            // (protection from evil, PHB p.266; batch 16 step 12 review).
            SaveResult saveResult = SpellSaveResolver.RollSave(candidate, saveType, aura.SaveDC, AIService.AuraSaveContext(aura, conditionType, bearer), AuraSaveDiceContext);
            // Every aura save is marked (outside the hashed trace; batch 16 step 18): the bearer, the aura, the trigger.
            if (ScenarioHooks.Special != null)
                SpecialTrace.Mark(SpecialTrace.AuraSave, candidate, bearerName + "|" + aura.FullName + "|turn start|"
                    + saveTypeName + " " + saveResult.Total + " vs DC " + aura.SaveDC + "|" + (saveResult.Saved ? "saved" : "failed"));
            // Immune after any save, whether or not it succeeds: no turn-start aura sets it (the mummy's despair and the
            // shadow mastiff's bay do, resolved in AuraTriggerRules).
            if (aura.ImmuneAfterAnySave)
                AIService.GrantAuraSaveImmunity(candidate, bearer, aura.FullName);
            if (saveResult.Saved)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Success("💪", $"{PartyLog.Who(candidate)} resists {aura.Name} ({saveTypeName} {saveResult.Total} vs DC {aura.SaveDC})."));
                if (aura.GrantsImmunityOnSave && !aura.ImmuneAfterAnySave)
                {
                    AIService.GrantAuraSaveImmunity(candidate, bearer, aura.FullName);
                    CombatUI?.ShowCombatLog(CombatLogHelper.Info("🛡", $"{PartyLog.Who(candidate)} is now immune to {PartyLog.Who(bearer, bearerName)}'s {aura.Name} for 24 hours."));
                }
                continue;
            }

            int duration = AuraEffectRules.RollDurationRounds(aura, AuraDurationContext); // NdS + bonus (the babble's 2d4), else DurationRounds
            // Through the one applier (the condition entry, with the bearer as the source; CORE-017: no lookup by name).
            ApplyAuraEffect(bearer, candidate, aura, duration, "Aura");
            CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{PartyLog.Who(candidate)} succumbs to {aura.Name}! ({saveTypeName} {saveResult.Total} vs DC {aura.SaveDC}) — {aura.Effect} for {duration} round(s)!"));
            affected++;
        }

        if (affected > 0)
        {
            Debug.Log($"[Aura] {bearerName}'s {aura.Name} affected {affected} creature(s)");
            UpdateAllStatsUI();
        }
        return affected > 0;
    }
    /// <summary>
    /// Applies <paramref name="aura"/>'s effect (its effect id, <see cref="AuraEffectType"/>) to <paramref name="target"/>,
    /// which failed its save against <paramref name="bearer"/>'s aura or gaze, for <paramref name="rounds"/> rounds, and
    /// returns the log line's text (the turn-start aura keeps its own line). One applier for the aura
    /// (<see cref="ProcessTurnStartAura"/>, <paramref name="sourceCategory"/> "Aura") and the gaze
    /// (<see cref="GazeRules.SaveAtTurnStart"/>, "Gaze"), PC or NPC (batch 16 step 12):
    /// - petrified: <see cref="CharacterController.ApplyPetrification"/>, permanently (the basilisk and the medusa, MM p.24,
    ///   p.180), the applier of the cockatrice and the gorgon;
    /// - death: <see cref="SlayByDeathEffect"/> (the bodak, MM p.28);
    /// - paralyzed: the Paralyzed condition with Helpless, as Hold Person and the paralyzing breath;
    /// - charm person (the spirit naga's gaze, MM p.193; batch 16 step 19): the spell's own Charmed condition
    ///   (<see cref="ApplyCharmPersonCondition"/>), logged here with a ward's suppression note, so null is returned;
    /// - any other: its condition (<see cref="AuraEffectRules.ConditionFor"/>) through <see cref="ApplyCondition"/>, with
    ///   the bearer as the source and the aura's name as the source id (confused as the spell, the Unnerved -2 on attack
    ///   rolls, stunned; and the aura conditions).
    /// The caller refreshes the stats panels once its pass is over (UpdateAllStatsUI also refreshes the flanked badges).
    /// </summary>
    internal string ApplyAuraEffect(CharacterController bearer, CharacterController target, AuraAbilityDefinition aura, int rounds, string sourceCategory)
    {
        if (target == null || target.Stats == null || aura == null)
            return null;
        string who = target.Stats.CharacterName;
        string bearerName = bearer != null && bearer.Stats != null ? bearer.Stats.CharacterName : aura.Name;
        switch (aura.Effect)
        {
            case AuraEffectType.Petrified:
                target.ApplyPetrification(bearer, bearerName, sourceCategory, aura.Name);
                return $"🗿 {who} is turned to stone!";
            case AuraEffectType.Death:
                SlayByDeathEffect(target);
                return $"💀 {who} dies!";
            case AuraEffectType.Paralyzed:
                ApplyCondition(target, CombatConditionType.Paralyzed, rounds, source: bearer, sourceNameOverride: bearerName, sourceCategory: sourceCategory, sourceId: aura.FullName);
                ApplyCondition(target, CombatConditionType.Helpless, rounds, source: bearer, sourceNameOverride: bearerName, sourceCategory: sourceCategory, sourceId: aura.FullName);
                return $"⛓ {who} is paralyzed for {rounds} round(s)!";
            case AuraEffectType.CharmPerson:
                SpellData charm = AuraEffectRules.CharmPersonSpell;
                ApplyCharmPersonCondition(bearer, target, charm, rounds, aura.Name, sourceCategory);
                CombatUI?.ShowCombatLog(CombatLogHelper.Buff("💞", $"{PartyLog.Who(target, who)} is charmed by {PartyLog.Who(bearer, bearerName)} for {rounds} round(s)!"));
                LogControlSuppressedByWard(target, charm);
                return null;
        }

        CombatConditionType condition = AuraEffectRules.ConditionFor(aura.Effect) ?? CombatConditionType.Confused;
        ApplyCondition(target, condition, rounds, source: bearer, sourceNameOverride: bearerName, sourceCategory: sourceCategory, sourceId: aura.FullName);
        string what = aura.Effect == AuraEffectType.AttackPenalty ? "unnerved: -2 on attack rolls"
            : aura.Effect == AuraEffectType.AttackDamagePenalty ? "unnerved by the moan: -2 on attack and damage rolls"
            : aura.Effect == AuraEffectType.Confused && aura.EffectCasterLevel > 0 ? "confused (as the spell, caster level " + aura.EffectCasterLevel + ")"
            : aura.Effect == AuraEffectType.Panicked && aura.EffectCasterLevel > 0 ? "panicked (as the fear spell, caster level " + aura.EffectCasterLevel + ")"
            : condition.ToString().ToLowerInvariant();
        return $"{who} is {what} for {rounds} round(s)!";
    }

    /// <summary>
    /// A death effect slays <paramref name="target"/> outright (the bodak's death gaze, MM p.28; batch 16 step 12): its hit
    /// points drop to -10 (PHB p.145, dead), as a vorpal beheading's and a failed coup de grace's do, and the death runs its
    /// cleanup (OnDeath, the conditions, a summon's removal). The caller has checked the immunities (undead and constructs,
    /// death ward); the combat-end check and the stats panels' refresh are the caller's.
    /// </summary>
    internal void SlayByDeathEffect(CharacterController target)
    {
        if (target == null || target.Stats == null || target.Stats.IsDead)
            return;
        target.Stats.DeathCause = "a death effect";
        target.Stats.CurrentHP = Mathf.Min(target.Stats.CurrentHP, -10);
        target.SyncHPStateFromCurrentHP(emitLog: false);
        target.OnDeath();
        NoteEnemyTurnedToStone(target);
        _conditionService?.CleanupOnDeath(target);
        HandleSummonDeathCleanup(target);
    }
}
