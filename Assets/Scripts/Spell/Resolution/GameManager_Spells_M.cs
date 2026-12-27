// ============================================================================
// GameManager_Spells_M.cs — Spell resolution methods starting with "M".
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
    //  MASS ENLARGE/REDUCE PERSON — Transmutation Size Change (PHB p.226/269)
    // ================================================================

    /// <summary>
    /// Applies Mass Enlarge Person or Mass Reduce Person.
    /// Targets one humanoid creature per caster level; no two more than 30 ft apart.
    /// Each target gets a Fort save (willing allies auto-fail) and SR check.
    /// Duration: 1 min/level.
    /// </summary>
    private ActiveSpellEffect ApplyMassSizeChangeBuff(CharacterController caster, CharacterController primaryTarget, SpellData spell, SpellcastingComponent spellComp)
    {
        if (caster == null || spell == null)
            return null;

        bool isEnlarge = spell.SpellId == SpellNames.MASS_ENLARGE_PERSON;
        string spellName = isEnlarge ? "Mass Enlarge Person" : "Mass Reduce Person";
        string casterName = caster.Stats != null ? caster.Stats.CharacterName : "Caster";
        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        int maxTargets = casterLevel; // One creature per caster level
        int saveDc = GetSpellSaveDC(caster, spell);

        CombatUI?.ShowCombatLog(CombatLogHelper.Buff("📏", $"{PartyLog.Who(caster, casterName)} casts {spellName}!"));

        // Gather valid humanoid targets near the primary target.
        // "No two of which can be more than 30 ft. apart" — we use the primary target as anchor
        // and gather all valid humanoids within 30 ft (6 squares).
        List<CharacterController> candidates = new List<CharacterController>();

        // Always include the primary target first
        if (SpellTargetingService.IsValidPersonSpellTarget(primaryTarget))
        {
            candidates.Add(primaryTarget);
        }

        // Find additional valid targets within 30 ft of the primary target
        List<CharacterController> allCharacters = GetAllCharacters();
        foreach (var candidate in allCharacters)
        {
            if (candidate == primaryTarget) continue;
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead) continue;
            if (!SpellTargetingService.IsHumanoid(candidate)) continue;

            // Must be an ally of the caster (or the caster themselves)
            if (candidate != caster && !TeamUtility.IsAlly(caster, candidate)) continue;

            // Must be within 30 ft (6 squares) of the primary target
            if (primaryTarget != null)
            {
                // Anchor to anchor, with DR10's vertical term across heights (batch 16 step 4; 0 on the ground).
                int distSquares = VerticalGeometry.AnchorDistanceSquares(candidate, primaryTarget);
                if (distSquares > 6) continue; // > 30 ft
            }

            candidates.Add(candidate);
        }

        // Cap at max targets
        if (candidates.Count > maxTargets)
            candidates.RemoveRange(maxTargets, candidates.Count - maxTargets);

        if (candidates.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("", $" No valid humanoid targets found for {spellName}."));
            return null;
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Buff("", $"  Targeting {candidates.Count} humanoid creature(s) (max {maxTargets} at CL {casterLevel})"));

        ActiveSpellEffect firstEffect = null;
        int affectedCount = 0;

        foreach (var target in candidates)
        {
            bool isAlly = target == caster || TeamUtility.IsAlly(caster, target);

            // Spell Resistance check
            if (spell.SpellResistanceApplies && target.Stats.SpellResistance > 0)
            {
                // Harmless SR — allies can voluntarily lower SR
                if (!isAlly)
                {
                    var srResult = SpellSaveResolver.RollSpellResistance(caster, target, casterLevel);
                    // Log SR check via CombatUI (no sb in this method)
                    if (!srResult.Skipped)
                    {
                        string srLog = $"  SR Check ({PartyLog.Who(target)}): d20({srResult.Roll}) + {srResult.CasterLevel}{(srResult.PenetrationBonus > 0 ? $"+{srResult.PenetrationBonus}" : "")} = {srResult.Total}{PartyLog.Defense(target, $" vs SR {srResult.TargetSR}")} → {(srResult.Overcame ? "OVERCAME SR" : "BLOCKED by SR")}";
                        CombatUI?.ShowCombatLog(srLog);
                    }

                    if (!srResult.Overcame)
                    {
                        CombatUI?.ShowCombatLog(CombatLogHelper.SpellResistance("", $" {PartyLog.Who(target)} resists {spellName} via Spell Resistance!"));
                        continue;
                    }
                }
            }

            // Fort save: a willing creature of the caster's side gives up its save against this buff (PHB p.177; its own
            // decider answers, SpellSaveRules.TargetForgoesSave, batch 11 step 18); any other rolls it to negate.
            if (spell.AllowsSavingThrow)
            {
                var saveResult = RollSpellSave(caster, target, spell, SaveType.Fortitude, saveDc);
                if (saveResult.Forgone)
                {
                    CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"  {PartyLog.Who(target)}: willing target, auto-accepts {spellName}."));
                }
                else
                {
                    CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"  Fort Save ({PartyLog.Who(target)}):{PartyLog.Save(target, $"d20({saveResult.Roll}) + {saveResult.Modifier} = ", saveResult.Total, saveResult.NaturalSuffix)} vs DC {saveDc} → {(saveResult.Saved ? "SAVED" : "FAILED")}"));

                    if (saveResult.Saved)
                    {
                        CombatUI?.ShowCombatLog(CombatLogHelper.SpellResisted(PartyLog.Who(target), spellName));
                        continue;
                    }
                }
            }

            // Apply the size change via StatusEffectManager (same path as base Enlarge/Reduce Person)
            StatusEffectManager targetStatusMgr = target.StatusEffectManager;
            if (targetStatusMgr == null)
                targetStatusMgr = target.gameObject.AddComponent<StatusEffectManager>();
            targetStatusMgr.Init(target.Stats);

            ActiveSpellEffect effect = targetStatusMgr.AddEffect(
                spell,
                casterName,
                casterLevel);

            if (effect != null)
            {
                SpellcastingComponent targetSpellComp = target.Spellcasting;
                if (targetSpellComp != null)
                    targetSpellComp.ActiveBuffs[spell.SpellId] = effect.RemainingRounds;

                affectedCount++;
                if (firstEffect == null) firstEffect = effect;

                string sizeChangeDesc = isEnlarge
                    ? "+2 STR, -2 DEX, -1 size penalty to AC/attack"
                    : "-2 STR, +2 DEX, +1 size bonus to AC/attack";

                CombatUI?.ShowCombatLog(CombatLogHelper.Buff("", $"  📏 {PartyLog.Who(target)} is {(isEnlarge ? "enlarged" : "reduced")}! {sizeChangeDesc}"));
            }
        }

        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        CombatUI?.ShowCombatLog(CombatLogHelper.Buff("", $"  {spellName}: {affectedCount} creature(s) affected. Duration: {durationRounds} rounds (CL {casterLevel})"));

        UpdateAllStatsUI();
        return firstEffect;
    }

    /// <summary>
    /// Checks if Haste/Slow have active effects and whether they should be cleared.
    /// Called by HasActiveHaste/HasActiveSlow public accessors.
    /// </summary>
    public bool HasActiveHaste(CharacterController character)
    {
        if (character == null)
            return false;
        return character.HasActiveHasteEffect;
    }

    public bool HasActiveSlow(CharacterController character)
    {
        if (character == null)
            return false;
        return character.HasActiveSlowEffect;
    }

    // ================================================================
    //  MAGIC VESTMENT — PHB p.251
    //  Transmutation
    //  +1 enhancement bonus to armor/shield per 4 caster levels (max +5)
    //  Duration: 1 hour/level
    // ================================================================

    /// <summary>
    /// Resolves Magic Vestment: grants +1 armor enhancement bonus per 4 caster levels
    /// (max +5 at CL 20). Applied as a tracked buff via the StatusEffectManager and
    /// stored in MagicVestmentACBonus on the target's stats.
    /// </summary>
    private bool TryResolveMagicVestmentSpellEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellResult result)
    {
        if (spell == null || !string.Equals(spell.SpellId, SpellNames.MAGIC_VESTMENT, StringComparison.Ordinal))
            return false;

        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveMagicVestmentSpellEffect));

        CharacterController recipient = target ?? caster;
        if (recipient == null || recipient.Stats == null)
            return true; // Handled but nothing to apply

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        int enhBonus = Mathf.Clamp(casterLevel / 4, 1, 5);

        // Track effect via StatusEffectManager for proper duration/dispel
        StatusEffectManager recipientStatusMgr = recipient.StatusEffectManager;
        if (recipientStatusMgr == null)
            recipientStatusMgr = recipient.gameObject.AddComponent<StatusEffectManager>();
        recipientStatusMgr.Init(recipient.Stats);

        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        ActiveSpellEffect effect = recipientStatusMgr.AddEffect(
            spell,
            caster != null && caster.Stats != null ? caster.Stats.CharacterName : spell.Name,
            casterLevel);

        if (effect != null)
        {
            // Apply armor enhancement bonus directly to stats
            recipient.Stats.MagicVestmentACBonus = enhBonus;
            effect.CustomTag = "MagicVestment";

            SpellcastingComponent recipientSpellComp = recipient.Spellcasting;
            if (recipientSpellComp != null)
                recipientSpellComp.ActiveBuffs[spell.SpellId] = effect.RemainingRounds;
        }

        string casterName = caster != null && caster.Stats != null ? caster.Stats.CharacterName : "Caster";
        bool selfCast = recipient == caster;
        string targetName = selfCast ? "self" : recipient.Stats.CharacterName;

        CombatUI?.ShowCombatLog(CombatLogHelper.Success("🛡", $"{PartyLog.Who(caster, casterName)} casts Magic Vestment on {PartyLog.Who(recipient, targetName)}!"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Success("", $"   {PartyLog.Ac(recipient, $"+{enhBonus} ")}enhancement bonus to armor (CL {casterLevel})"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Success("", $"   Duration: {durationRounds} rounds ({durationRounds / 600} hours)"));

        UpdateAllStatsUI();
        return true;
    }

}
