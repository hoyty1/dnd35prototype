// ============================================================================
// GameManager_Spells_N.cs — Spell resolution methods starting with "N".
//
// Part of the GameManager partial class.
// D&D 3.5e PHB rules.
// ============================================================================
using DND35e.Identifiers;
using Random = UnityEngine.Random;
using System.Collections.Generic;
using System.Text;
using System;
using UnityEngine;

public partial class GameManager
{
    // ================================================================
    //  NEUTRALIZE POISON  (PHB p.257)
    // ================================================================
    // Touch. Instantaneous cure + 10 min/level immunity.
    // Cures existing poison and grants temporary immunity.

    private bool TryResolveNeutralizePoisonSpellEffect(
        CharacterController caster, CharacterController target,
        SpellData spell, SpellResult result)
    {
        if (spell == null || spell.SpellId != SpellNames.NEUTRALIZE_POISON) return false;
        if (caster == null || caster.Stats == null || target == null || target.Stats == null) return false;
        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveNeutralizePoisonSpellEffect));
        if (!result.Success) return true;

        string casterName = caster.Stats.CharacterName ?? "Unknown";
        string targetName = target.Stats.CharacterName ?? "Unknown";
        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel); // SpellDurationRules (SPL-002)

        // Cure existing poison
        bool wasPoisoned = target.HasCondition(CombatConditionType.Poisoned);
        if (wasPoisoned)
            target.RemoveCondition(CombatConditionType.Poisoned);
        // A ghast's or troglodyte's stench sickness ends too (MM p.119, p.247; StenchRules, batch 16 step 14).
        if (StenchRules.RemoveStenchSickness(target, this))
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("🌿", $"The stench's sickness on {PartyLog.Who(target, targetName)} ends."));

        var statusMgr = target.StatusEffectManager;
        if (statusMgr != null)
        {
            var effect = statusMgr.AddEffect(spell, casterName, casterLevel);
            if (effect != null) effect.RemainingRounds = durationRounds;
        }

        // Grant immunity
        target.Stats.NeutralizePoisonImmunityActive = true;
        target.Stats.NeutralizePoisonImmunityRoundsRemaining = EffectService.TrackedRoundsLeft(statusMgr, SpellNames.NEUTRALIZE_POISON, durationRounds); // a running copy that lasts longer is kept

        string curedMsg = wasPoisoned ? " Poison cured!" : "";
        CombatUI?.ShowCombatLog(CombatLogHelper.Success("🌿✨", $"Neutralize Poison! {PartyLog.Who(caster, casterName)} neutralizes poison on {PartyLog.Who(target, targetName)}.{curedMsg} Poison immunity for {durationRounds} rounds."));
        Debug.Log($"[NeutralizePoison] {casterName} -> {targetName}: cured={wasPoisoned}, immunity {durationRounds} rounds");

        result.BuffApplied = true;
        result.BuffDescription = $"Neutralize Poison{(wasPoisoned ? " (cured)" : "")} + immunity ({durationRounds} rounds)";
        return true;
    }

}
