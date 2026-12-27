// ============================================================================
//  GameManager_Spells_R.cs  —  Spell resolution: 'R' spells
//  (partial class GameManager)
// ============================================================================

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DND35e.Identifiers;
using Random = UnityEngine.Random;

public partial class GameManager
{

    // ================================================================
    //  REMOVE DISEASE  (PHB p.271)
    // ================================================================
    // Cures all diseases on the subject. Requires caster level check
    // (1d20 + CL) vs each disease's DC. Instantaneous.
    // Since the disease subsystem uses CombatConditionType, we remove
    // any Diseased condition on the target.

    private bool TryResolveRemoveDiseaseSpellEffect(
        CharacterController caster, CharacterController target,
        SpellData spell, SpellResult result)
    {
        if (spell == null || spell.SpellId != SpellNames.REMOVE_DISEASE)
            return false;

        if (caster == null || caster.Stats == null || target == null || target.Stats == null)
            return false;

        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveRemoveDiseaseSpellEffect));

        if (!result.Success)
            return true;

        string casterName = caster.Stats.CharacterName ?? "Unknown";
        string targetName = target.Stats.CharacterName ?? "Unknown";
        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);

        // Diseases are tracked via target.ActiveDiseases (populated by Contagion, etc.)
        if (target.ActiveDiseases == null || target.ActiveDiseases.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("✦", $"{PartyLog.Who(caster, casterName)} casts Remove Disease on {PartyLog.Who(target, targetName)}, but no diseases are found."));
            result.BuffApplied = true;
            result.BuffDescription = "No diseases to remove.";
            return true;
        }

        // Remove each disease with a caster level check (1d20 + CL vs disease Fort DC)
        int removedCount = 0;
        StringBuilder removedList = new StringBuilder();

        // Iterate backward so removals don't shift indices
        for (int i = target.ActiveDiseases.Count - 1; i >= 0; i--)
        {
            var disease = target.ActiveDiseases[i];
            int diseaseDC = disease.DiseaseData != null ? disease.DiseaseData.FortitudeDC : 14;
            int check = DiceRoller.D20() + casterLevel;

            string diseaseName = disease.DiseaseData != null ? disease.DiseaseData.Name : "Unknown Disease";

            if (check >= diseaseDC)
            {
                target.ActiveDiseases.RemoveAt(i);
                removedCount++;
                if (removedList.Length > 0) removedList.Append(", ");
                removedList.Append(diseaseName);
                Debug.Log($"[RemoveDisease] Removed {diseaseName} from {targetName} (check {check} vs DC {diseaseDC})");
            }
            else
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Damage("", $" Failed to remove {diseaseName} (check {check} vs DC {diseaseDC})"));
                Debug.Log($"[RemoveDisease] Failed to remove {diseaseName} from {targetName} (check {check} vs DC {diseaseDC})");
            }
        }

        if (removedCount > 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("🌿", $"Remove Disease! {PartyLog.Who(caster, casterName)} cures {PartyLog.Who(target, targetName)} of {removedCount} disease(s): {removedList}"));
        }
        else
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("🌿", $"Remove Disease: {PartyLog.Who(caster, casterName)} attempts to cure {PartyLog.Who(target, targetName)} but all caster level checks fail!"));
        }

        result.BuffApplied = true;
        result.BuffDescription = removedCount > 0
            ? $"Removed {removedCount} disease(s)"
            : "All disease removal checks failed";

        return true;
    }

    // ================================================================
    //  REMOVE BLINDNESS / DEAFNESS  (PHB p.270)
    // ================================================================
    // Touch. Instantaneous. Removes Blinded or Deafened condition.
    // No saving throw. SR: Yes (harmless).

    private bool TryResolveRemoveBlindnessDeafnessSpellEffect(
        CharacterController caster, CharacterController target,
        SpellData spell, SpellResult result)
    {
        if (spell == null || spell.SpellId != SpellNames.REMOVE_BLINDNESS_DEAFNESS)
            return false;

        if (caster == null || caster.Stats == null || target == null || target.Stats == null)
            return false;

        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveRemoveBlindnessDeafnessSpellEffect));

        if (!result.Success)
            return true;

        string casterName = caster.Stats.CharacterName ?? "Unknown";
        string targetName = target.Stats.CharacterName ?? "Unknown";

        bool wasBlinded = target.HasCondition(CombatConditionType.Blinded);
        bool wasDeafened = target.HasCondition(CombatConditionType.Deafened);

        if (!wasBlinded && !wasDeafened)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("✦", $"{PartyLog.Who(caster, casterName)} casts Remove Blindness/Deafness on {PartyLog.Who(target, targetName)}, but they are neither blind nor deaf."));
            result.BuffApplied = true;
            result.BuffDescription = "No blindness or deafness to remove.";
            return true;
        }

        StringBuilder removedList = new StringBuilder();

        if (wasBlinded)
        {
            target.RemoveCondition(CombatConditionType.Blinded);
            removedList.Append("Blindness");
        }

        if (wasDeafened)
        {
            target.RemoveCondition(CombatConditionType.Deafened);
            if (removedList.Length > 0) removedList.Append(" and ");
            removedList.Append("Deafness");
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Success("👁✨", $"Remove Blindness/Deafness! {PartyLog.Who(caster, casterName)} cures {PartyLog.Who(target, targetName)}'s {removedList}!"));
        Debug.Log($"[RemoveBlindnessDeafness] {casterName} -> {targetName}: removed {removedList}");

        result.BuffApplied = true;
        result.BuffDescription = $"Removed {removedList}";

        return true;
    }

    // ================================================================
    //  REPEL VERMIN  (PHB p.271)
    // ================================================================
    // Personal emanation. 10 min/level. 10 ft/level radius.
    // Keeps vermin out. Sets flag for AI/movement checks.

    private bool TryResolveRepelVerminSpellEffect(
        CharacterController caster, CharacterController target,
        SpellData spell, SpellResult result)
    {
        if (spell == null || spell.SpellId != SpellNames.REPEL_VERMIN) return false;
        if (caster == null || caster.Stats == null) return false;
        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveRepelVerminSpellEffect));
        if (!result.Success) return true;

        // Personal spell
        target = caster;
        string casterName = caster.Stats.CharacterName ?? "Unknown";
        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel); // SpellDurationRules (SPL-002)
        int radiusFeet = casterLevel * 10; // 10 ft/level

        target.Stats.RepelVerminActive = true;
        target.Stats.RepelVerminRoundsRemaining = durationRounds;

        var statusMgr = target.StatusEffectManager;
        if (statusMgr != null)
        {
            var effect = statusMgr.AddEffect(spell, casterName, casterLevel);
            if (effect != null) effect.RemainingRounds = durationRounds;
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"🐛🚫 Repel Vermin! {PartyLog.Who(caster, casterName)} creates a {radiusFeet}-ft anti-vermin emanation for {durationRounds} rounds."));
        Debug.Log($"[RepelVermin] {casterName}: radius {radiusFeet} ft, duration {durationRounds} rounds");

        result.BuffApplied = true;
        result.BuffDescription = $"Repel Vermin ({radiusFeet} ft, {durationRounds} rounds)";
        return true;
    }

    // ================================================================
    //  RAGE — Spell-Based Rage Buff
    // ================================================================

    /// <summary>
    /// Applies the Rage spell effect to a target (PHB p.268): +2 morale bonus to Strength and Constitution, +1 morale
    /// bonus on Will saves, -2 penalty to AC. The effect goes through <see cref="StatusEffectManager.AddEffect"/>, which
    /// registers the ability and Will bonuses in the ledger with the morale type and takes them back when the effect
    /// ends, and applies the same-spell rule (a second Rage does not add another +2, PHB p.171-172; CHR-010).
    /// Called from ApplySpellBuff when the spell matches.
    /// </summary>
    private ActiveSpellEffect ApplyRageSpellBuff(CharacterController caster, CharacterController target, SpellData spell, SpellcastingComponent spellComp)
    {
        if (target == null || target.Stats == null || spell == null)
            return null;

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);

        // Rage duration: Concentration + 1 round/level (max 10 rounds after concentration ends)
        // For simplicity in combat, we use caster level rounds (max 10)
        // Extend doubles the rounds after concentration (SpellDurationRules.Extended; delegated RAW reading 2026-10-14, batch 11 step 19).
        int rageRounds = SpellDurationRules.Extended(spell, Mathf.Clamp(casterLevel, 1, 10));

        StatusEffectManager statusMgr = target.StatusEffectManager;
        if (statusMgr == null)
            statusMgr = target.gameObject.AddComponent<StatusEffectManager>();
        statusMgr.Init(target.Stats);

        string casterName = caster != null && caster.Stats != null ? caster.Stats.CharacterName : "Unknown";
        ActiveSpellEffect effect = statusMgr.AddEffect(spell, casterName, casterLevel, rageRounds);
        if (effect == null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🔥", $"{PartyLog.Who(target)} is already raging; the second Rage adds nothing (the same spell does not stack with itself)."));
            return null;
        }
        // Tracked as a plain count of rounds, as before (the concentration part is not modelled).
        effect.DurationType = DurationType.Rounds;

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("🔥", $"{PartyLog.Who(target)} is filled with magical rage! (+2 Str, +2 Con, +1 Will, -2 AC) for {rageRounds} round(s)!"));
        Debug.Log($"[GameManager] Rage spell applied to {target.Stats.CharacterName} for {rageRounds} rounds");

        return effect;
    }

    // ================================================================
    //  RAY OF EXHAUSTION — PHB p.269
    //  Ranged touch attack. On hit: target Exhausted for 1 min/level
    //  (-6 STR, -6 DEX, half speed, no run/charge).
    //  Successful Fort save → Fatigued instead. SR: Yes.
    // ================================================================

    private static bool IsRayOfExhaustionSpell(SpellData spell)
    {
        return spell != null && string.Equals(spell.SpellId, SpellNames.RAY_OF_EXHAUSTION, StringComparison.Ordinal);
    }

    /// <summary>
    /// Resolves Ray of Exhaustion. The ray must hit (ranged touch attack).
    /// On hit: applies Exhausted for 1 min/level. A successful Fort save
    /// reduces the effect to Fatigued instead.
    /// Called from the touch/ray spell pipeline in PC and NPC casts.
    /// </summary>
    private bool TryResolveRayOfExhaustionSpellEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellResult result)
    {
        if (!IsRayOfExhaustionSpell(spell) || target == null || target.Stats == null)
            return false;

        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveRayOfExhaustionSpellEffect));

        if (result == null)
            return true;

        // Ranged touch missed → no effect
        if (result.RequiredAttackRoll && !result.AttackHit)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("❌", $"Ray of Exhaustion misses {PartyLog.Who(target)}."));
            return true;
        }

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);

        // PHB: Fortitude partial. Failed save = Exhausted. Successful save = Fatigued.
        bool savePassed = result.RequiredSave && result.SaveSucceeded;
        CombatConditionType conditionToApply = savePassed
            ? CombatConditionType.Fatigued
            : CombatConditionType.Exhausted;
        string conditionName = savePassed ? "Fatigued" : "Exhausted";
        string sourceName = spell.Name;

        if (_conditionService != null)
        {
            _conditionService.ApplyCondition(
                target,
                conditionToApply,
                durationRounds,
                source: caster,
                sourceNameOverride: sourceName,
                sourceCategory: "Spell",
                sourceId: spell.SpellId);
        }
        else
        {
            string fallbackSource = caster != null && caster.Stats != null ? caster.Stats.CharacterName : sourceName;
            target.ApplyCondition(conditionToApply, durationRounds, fallbackSource);
        }

        result.BuffApplied = true;
        result.BuffDescription = savePassed
            ? $"Debuff: Fatigued for {durationRounds} round(s) (Fort save reduced)."
            : $"Debuff: Exhausted (-6 STR/DEX, half speed) for {durationRounds} round(s).";

        if (savePassed)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🩸", $"{PartyLog.Who(target)} resists the worst of the ray with a Fort save — only Fatigued for {durationRounds} round(s)."));
        }
        else
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🩸", $"{PartyLog.Who(target)} is Exhausted by Ray of Exhaustion! (-6 STR, -6 DEX, half speed) for {durationRounds} round(s)."));
        }

        Debug.Log($"[GameManager] Ray of Exhaustion applied {conditionName} to {target.Stats.CharacterName} for {durationRounds} rounds (CL {casterLevel}, savePassed={savePassed})");
        return true;
    }

    // ================================================================
    //  RAINBOW PATTERN — PHB p.268
    //  Illusion (Pattern) [Mind-Affecting]. Brd 4, Sor/Wiz 4.
    //  Will negates. SR: Yes.
    //  Fascinates creatures within 20-ft radius (up to 24 HD total).
    //  Duration: Concentration + 1 round/level (D).
    //  Fascinated creatures stand still, -4 to reaction skill checks.
    // ================================================================

    private static bool IsRainbowPatternSpell(SpellData spell)
    {
        return spell != null && string.Equals(spell.SpellId, SpellNames.RAINBOW_PATTERN, System.StringComparison.Ordinal);
    }

    /// <summary>
    /// Resolves Rainbow Pattern as an AoE fascination spell.
    /// Fascinates creatures up to 24 HD total. Will negates. SR: Yes.
    /// Mind-affecting — undead/constructs/mindless immune.
    /// </summary>
    private bool TryResolveRainbowPatternAoE(
        CharacterController caster,
        SpellData spell,
        List<CharacterController> targets,
        HashSet<Vector2Int> aoeCells,
        out string log)
    {
        log = string.Empty;
        if (caster == null || caster.Stats == null || spell == null)
            return false;

        if (!IsRainbowPatternSpell(spell))
            return false;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int saveDc = GetSpellSaveDC(caster, spell);
        int maxHDTotal = 24;
        int hdAffected = 0;

        string casterName = caster.Stats.CharacterName ?? "Unknown";
        // 1 round/level after concentration ends, from the cast's clone so Extend doubles it (ConcentrationRules.TailRounds;
        // delegated RAW reading 2026-10-14, batch 11 step 19).
        int durationRounds = Mathf.Max(1, ConcentrationRules.TailRounds(spell, casterLevel));

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"✨ {PartyLog.Who(caster, casterName)} casts Rainbow Pattern! (20-ft radius)");
        sb.AppendLine($"  [Level {spell.SpellLevel}] {spell.School} [Mind-Affecting]");
        sb.AppendLine($"  Will DC {saveDc} negates | Up to {maxHDTotal} HD total");
        sb.AppendLine($"  Targets: {PartyLog.Count(targets)} creature(s) in area");
        sb.AppendLine();

        if (targets == null || targets.Count == 0)
        {
            sb.AppendLine("  No valid targets in area!");
            log = sb.ToString();
            return true;
        }

        // Sort targets by HD ascending (lower HD are affected first per PHB)
        var sortedTargets = new List<CharacterController>(targets);
        sortedTargets.Sort((a, b) =>
        {
            int aHd = a != null && a.Stats != null ? Mathf.Max(1, TeamUtility.GetHitDice(a)) : 0;
            int bHd = b != null && b.Stats != null ? Mathf.Max(1, TeamUtility.GetHitDice(b)) : 0;
            return aHd.CompareTo(bHd);
        });

        int targetIndex = 0;
        foreach (CharacterController target in sortedTargets)
        {
            if (target == null || target.Stats == null || target.Stats.IsDead)
                continue;

            targetIndex++;
            int targetHd = Mathf.Max(1, TeamUtility.GetHitDice(target));
            string targetName = target.Stats.CharacterName ?? "Unknown";

            sb.AppendLine($"  --- Target {targetIndex}: {PartyLog.Who(target, targetName)}{PartyLog.Hd(target, $" ({targetHd} HD)")} ---");

            // Check HD cap
            if (hdAffected + targetHd > maxHDTotal)
            {
                sb.AppendLine($"  {PartyLog.Who(target, targetName)}: Exceeds 24 HD cap{PartyLog.Hd(null, $" ({hdAffected}/{maxHDTotal} HD used)")}. Skipped.");
                sb.AppendLine();
                continue;
            }

            // Mind-affecting immunity check
            if (target.Stats.IsImmuneToMindAffecting())
            {
                sb.AppendLine($"  🛡 {PartyLog.Who(target, targetName)} is {PartyLog.Unaffected(target, "immune to mind-affecting effects")}!");
                sb.AppendLine();
                continue;
            }

            // SR check + Will save
            var srResult = SpellSaveResolver.RollSpellResistance(caster, target, casterLevel);
            srResult.AppendToLog(sb);
            if (!srResult.Overcame)
            {
                sb.AppendLine($"  {PartyLog.Who(target, targetName)} resists Rainbow Pattern via Spell Resistance!");
                sb.AppendLine();
                continue;
            }

            // Will save negates
            var saveResult = RollSpellSave(caster, target, spell, SaveType.Will, saveDc);
            string saveStr = $"{PartyLog.Save(target, $"d20({saveResult.Roll}) + {saveResult.Modifier} = ", saveResult.Total, saveResult.NaturalSuffix)} vs DC {saveDc}";

            if (saveResult.Saved)
            {
                sb.AppendLine($"  Will save:{saveStr} → SUCCESS! Not fascinated.");
                sb.AppendLine();
                continue;
            }

            // Failed save — target is fascinated!
            hdAffected += targetHd;
            target.ApplyCondition(CombatConditionType.Fascinated, durationRounds, "Rainbow Pattern");

            // Track via StatusEffectManager
            if (target.StatusEffectManager != null)
            {
                target.StatusEffectManager.AddEffect(spell, casterName, casterLevel);
            }

            sb.AppendLine($"  Will save:{saveStr} → FAILED!");
            sb.AppendLine($"  🌈 {PartyLog.Who(target, targetName)} is fascinated by the rainbow pattern! ({durationRounds} rounds)");
            sb.AppendLine(PartyLog.Hd(null, $"  (HD used: {hdAffected}/{maxHDTotal})"));
            sb.AppendLine();
        }

        if (hdAffected > 0)
        {
            sb.AppendLine(PartyLog.Hd(null, $"  Total HD fascinated: {hdAffected}/{maxHDTotal}"));
        }
        else
        {
            sb.AppendLine("  No creatures were fascinated.");
        }

        log = sb.ToString();
        Debug.Log($"[RainbowPattern] {casterName}: {hdAffected} HD fascinated out of {maxHDTotal} max, {durationRounds} rounds duration");
        return true;
    }

    // ================================================================
    //  REMOVE CURSE — PHB p.270
    //  Abjuration. Cleric 3, Paladin 3, Sor/Wiz 4.
    //  V, S (no material component).
    //  Range: Touch. Duration: Instantaneous.
    //  Will negates (harmless). SR: Yes (harmless).
    //  Removes all curses on a creature or object.
    //  Counters and dispels Bestow Curse.
    // ================================================================

    private static bool IsRemoveCurseSpell(SpellData spell)
    {
        return spell != null && string.Equals(spell.SpellId, SpellNames.REMOVE_CURSE, System.StringComparison.Ordinal);
    }

    /// <summary>
    /// Resolves Remove Curse: touch spell, removes all curse effects from target.
    /// Reverses Bestow Curse ability penalties, general penalties, and action loss.
    /// Uses CurseTracker for centralized curse management.
    /// </summary>
    private bool TryResolveRemoveCurseSpellEffect(
        CharacterController caster, CharacterController target,
        SpellData spell, SpellResult result)
    {
        if (!IsRemoveCurseSpell(spell) || target == null || target.Stats == null)
            return false;

        if (caster == null || caster.Stats == null)
            return false;

        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveRemoveCurseSpellEffect));

        if (result == null)
            return true;

        string casterName = caster.Stats.CharacterName ?? "Unknown";
        string targetName = target.Stats.CharacterName ?? "Unknown";

        // Check if target has any curses to remove
        bool hasCurseTracker = CurseTracker.IsCursed(target);
        bool hasBestowCurseConditionGP = target.HasCondition(CombatConditionType.BestowCurseGeneralPenalty);
        bool hasBestowCurseConditionAL = target.HasCondition(CombatConditionType.BestowCurseActionLoss);
        StatusEffectManager statusMgr = target.StatusEffectManager;
        bool hasBestowCurseStatusEffect = statusMgr != null && statusMgr.HasEffect(SpellNames.BESTOW_CURSE);

        bool hasAnyCurse = hasCurseTracker || hasBestowCurseConditionGP || hasBestowCurseConditionAL || hasBestowCurseStatusEffect;

        if (!hasAnyCurse)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("✦", $"{PartyLog.Who(caster, casterName)} casts Remove Curse on {PartyLog.Who(target, targetName)}, but no curses are found."));
            result.BuffApplied = true;
            result.BuffDescription = "No curses to remove.";
            return true;
        }

        int cursesRemoved = 0;
        var removedDescriptions = new System.Collections.Generic.List<string>();

        // 1. Remove all curses tracked by CurseTracker
        if (hasCurseTracker)
        {
            System.Collections.Generic.List<CurseEffectData> removedCurses;
            int trackerRemoved = CurseTracker.RemoveAllCurses(target, out removedCurses);

            foreach (var curse in removedCurses)
            {
                // Reverse ability damage from ability penalty curses
                if (curse.Type == CurseType.BestowCurseAbilityPenalty && !string.IsNullOrEmpty(curse.AffectedAbility))
                {
                    AbilityType ability;
                    if (System.Enum.TryParse(curse.AffectedAbility, out ability))
                    {
                        int healed = target.HealAbilityDamage(ability, curse.PenaltyAmount, "Remove Curse");
                        if (healed > 0)
                        {
                            removedDescriptions.Add($"+{healed} {ability} restored");
                        }
                    }
                }
                else
                {
                    removedDescriptions.Add(curse.Description ?? curse.Type.ToString());
                }

                cursesRemoved++;
            }
        }

        // 2. Remove Bestow Curse conditions
        if (hasBestowCurseConditionGP)
        {
            target.RemoveCondition(CombatConditionType.BestowCurseGeneralPenalty);
            if (!removedDescriptions.Exists(d => d.Contains("General Penalty")))
                removedDescriptions.Add("Bestow Curse (-4 penalty) removed");
            cursesRemoved++;
        }

        if (hasBestowCurseConditionAL)
        {
            target.RemoveCondition(CombatConditionType.BestowCurseActionLoss);
            if (!removedDescriptions.Exists(d => d.Contains("Action Loss")))
                removedDescriptions.Add("Bestow Curse (action loss) removed");
            cursesRemoved++;
        }

        // 3. Remove Bestow Curse from StatusEffectManager
        if (hasBestowCurseStatusEffect && statusMgr != null)
        {
            statusMgr.RemoveEffectsBySpellId(SpellNames.BESTOW_CURSE);
        }

        // Combat log
        string removedSummary = string.Join(", ", removedDescriptions);
        CombatUI?.ShowCombatLog(CombatLogHelper.Special("✦", $"{PartyLog.Who(caster, casterName)} casts Remove Curse on {PartyLog.Who(target, targetName)}!"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Special("", $"   {(cursesRemoved > 0 ? $"{cursesRemoved} curse(s) removed: {removedSummary}" : "Curses lifted!")}."));

        result.BuffApplied = true;
        result.BuffDescription = $"Remove Curse: {cursesRemoved} curse(s) removed from {targetName}.";

        Debug.Log($"[RemoveCurse] {casterName} -> {targetName}: {cursesRemoved} curses removed. {removedSummary}");

        UpdateAllStatsUI();
        return true;
    }

}
