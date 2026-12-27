using System;
using System.Collections.Generic;
using System.Linq;
using DND35.Magic;
using DND35e.Identifiers;
using UnityEngine;

// ============================================================================
// DispelMagicService — Centralized Dispel Magic & Counterspell system.
//
// Extracted from GameManager.DispelCounterspell.cs to decouple dispel/counterspell
// logic from the GameManager God Object.
//
// Contains:
//   PURE STATIC section — no state required:
//     PerformDispelCheck, RollDispelCheck, GetDispelDC, PerformCounterspellDispelCheck
//
//   INSTANCE section — requires Initialize() with dependency injection:
//     PerformTargetedDispel, PerformAreaDispel, DispelSingleEffect,
//     HandleDispelSpecialCleanup, TryResolveCounterspell,
//     ResolveSameSpellCounterspell, ResolveDesignatedCounterspell,
//     ResolveDispelMagicCounterspell, ExpireReadiedCounterspell
//
// D&D 3.5e PHB p.223: Dispel Magic rules and Counterspell flow.
//
// PATTERN:
//   1. MonoBehaviour attached to GameManager GameObject.
//   2. Initialize() called by GameManager after Awake().
//   3. CombatUI accessed via injected Func<CombatUI> provider.
//   4. GameManager retains thin delegate wrappers for backward compatibility.
// ============================================================================

/// <summary>
/// Service for all Dispel Magic and Counterspell mechanics.
/// Handles targeted dispel, area dispel, counterspell resolution, and special
/// cleanup when specific spell effects are removed.
/// </summary>
public class DispelMagicService : MonoBehaviour
{
    // ==================== INJECTED DEPENDENCIES ====================

    private Func<CombatUI> _combatUIProvider;
    private Func<List<CharacterController>> _getAllCharacters;
    private Action _updateAllStatsUI;
    private Action<CharacterController> _clearResilientSphereState;
    private Action<CharacterController> _handleSummonDeathCleanup;

    private CombatUI CombatUI => _combatUIProvider?.Invoke();

    // ==================== LIFECYCLE ====================

    /// <summary>
    /// Called by GameManager after Awake() to inject dependencies.
    /// </summary>
    /// <param name="combatUIProvider">Provides the active CombatUI reference.</param>
    /// <param name="getAllCharacters">Returns all active combatants.</param>
    /// <param name="updateAllStatsUI">Callback to refresh all stat UIs after dispel.</param>
    /// <param name="clearResilientSphereState">Callback to clear Resilient Sphere state.</param>
    /// <param name="handleSummonDeathCleanup">Callback to handle summon death cleanup.</param>
    public void Initialize(
        Func<CombatUI> combatUIProvider,
        Func<List<CharacterController>> getAllCharacters,
        Action updateAllStatsUI,
        Action<CharacterController> clearResilientSphereState,
        Action<CharacterController> handleSummonDeathCleanup)
    {
        _combatUIProvider = combatUIProvider;
        _getAllCharacters = getAllCharacters;
        _updateAllStatsUI = updateAllStatsUI;
        _clearResilientSphereState = clearResilientSphereState;
        _handleSummonDeathCleanup = handleSummonDeathCleanup;
        Debug.Log("[DispelMagicService] Initialized");
    }

    // ═══════════════════════════════════════════════════════════════════
    //  PURE STATIC — Dispel Check Formulas (D&D 3.5e PHB p.223)
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Perform the D&D 3.5e dispel check.
    /// Formula: 1d20 + min(casterLevel, 10) vs DC 11 + targetSpellCasterLevel.
    /// Auto-succeeds against own spells.
    /// Returns true if the check succeeds.
    /// </summary>
    public static bool PerformDispelCheck(int casterLevel, int targetSpellCasterLevel, bool isOwnSpell)
    {
        if (isOwnSpell) return true;

        int clampedCL = Mathf.Min(casterLevel, 10);
        int roll = DiceService.D20("Counterspell dispel check"); // 1d20
        int total = roll + clampedCL;
        int dc = 11 + targetSpellCasterLevel;

        Debug.Log($"[DispelMagic] Dispel check: 1d20({roll}) + CL({clampedCL}) = {total} vs DC {dc} (11 + {targetSpellCasterLevel})");
        return total >= dc;
    }

    /// <summary>
    /// Perform the D&D 3.5e dispel check and return the total roll (for comparing against multiple DCs).
    /// Formula: 1d20 + min(casterLevel, 10).
    /// </summary>
    public static int RollDispelCheck(int casterLevel)
    {
        int clampedCL = Mathf.Min(casterLevel, 10);
        int roll = DiceService.D20("Counterspell Dispel Magic check"); // 1d20
        int total = roll + clampedCL;
        Debug.Log($"[DispelMagic] Dispel roll: 1d20({roll}) + CL({clampedCL}) = {total}");
        return total;
    }

    /// <summary>
    /// Calculate the DC to dispel a spell effect.
    /// DC = 11 + target spell's caster level.
    /// </summary>
    public static int GetDispelDC(int targetSpellCasterLevel)
    {
        return 11 + targetSpellCasterLevel;
    }

    /// <summary>
    /// Static helper: Perform a counterspell dispel check (for testing).
    /// Same formula as PerformDispelCheck but specifically for counterspell context.
    /// 1d20 + CL (max +10 for Dispel, +20 for Greater Dispel) vs DC 11 + enemy CL.
    /// </summary>
    public static bool PerformCounterspellDispelCheck(int counterCL, int enemyCL, int maxCLBonus = 10)
    {
        int clCapped = Mathf.Min(counterCL, maxCLBonus);
        int roll = DiceService.D20("NPC Dispel Magic counterspell check");
        int total = roll + clCapped;
        int dc = 11 + enemyCL;
        bool success = total >= dc;
        Debug.Log($"[Counterspell] Dispel check: d20({roll}) + CL({clCapped}) = {total} vs DC {dc} (11 + {enemyCL}) → {(success ? "SUCCESS" : "FAIL")}");
        return success;
    }

    // ═══════════════════════════════════════════════════════════════════
    //  TARGETED AND AREA DISPEL — D&D 3.5e PHB p.223 (printed)
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>The dice context of one dispel check (1d20 + caster level), so a test or scenario can force it.</summary>
    public const string DispelCheckContext = "Dispel check";

    /// <summary>
    /// Targeted dispel on one creature (PHB p.223): a separate dispel check (1d20 + caster level, max +10) against
    /// each ongoing spell on it, DC 11 + that spell's caster level; every check that succeeds dispels its spell.
    /// The caster automatically succeeds against its own spells (PHB p.223 lets it choose to).
    /// <paramref name="casterLevel"/> is the dispelling cast's caster level; 0 or less uses the caster's
    /// <c>GetCasterLevel()</c> (callers without a cast, such as the Holy Avenger).
    /// </summary>
    public void PerformTargetedDispel(CharacterController caster, CharacterController target, int casterLevel = 0)
    {
        ResolveDispelChecks(caster, target, casterLevel, DispelMode.Targeted);
    }

    /// <summary>
    /// A targeted Dispel Magic aimed at <paramref name="target"/>, a creature inside <paramref name="globe"/>, a globe of
    /// invulnerability that excludes Dispel Magic: PHB p.236 lets a targeted dispel bring the globe down, while the spell
    /// still fails to affect the creature inside, so the one dispel check (1d20 + caster level, max +10, PHB p.223) is
    /// made against the globe alone, DC 11 + its caster level; the globe's own caster succeeds automatically. A success
    /// ends the globe (with a Globe of Invulnerability's tracked effect on its caster). Delegated RAW reading 2026-10-14
    /// (SPL-141); PCs and NPCs alike, through the cast core's single-target path.
    /// </summary>
    public void PerformGlobeDispel(CharacterController caster, CharacterController target, LesserGlobeOfInvulnerabilityAreaEffect globe, int casterLevel = 0)
    {
        if (caster == null || globe == null)
            return;

        string casterName = caster.Stats != null ? caster.Stats.CharacterName : "Unknown";
        string targetName = target != null && target.Stats != null ? target.Stats.CharacterName : "the target";
        if (casterLevel <= 0)
            casterLevel = caster.Stats != null ? Mathf.Max(1, caster.Stats.GetCasterLevel()) : 1;
        int checkBonus = Mathf.Min(casterLevel, 10);
        int globeCasterLevel = Mathf.Max(1, globe.CasterLevel);
        int dc = GetDispelDC(globeCasterLevel);

        CombatUI?.ShowCombatLog(CombatLogHelper.SpellResistance("🔮",
            $"{PartyLog.Who(caster, casterName)} casts Dispel Magic at {PartyLog.Who(target, targetName)}, inside {LesserGlobeOfInvulnerabilityAreaEffect.DescribeBlock(globe)}: the dispel can reach only the globe (PHB p.236)."));

        bool success;
        string detail;
        if (globe.Caster == caster)
        {
            success = true;
            detail = "(auto-success, own spell)";
        }
        else
        {
            int roll = DiceService.D20(DispelCheckContext);
            int total = roll + checkBonus;
            success = total >= dc;
            detail = $"(1d20 {roll} + {checkBonus} = {total} vs DC {dc})";
        }

        if (success)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("✅", $"Dispel Magic succeeds — {globe.EffectName} is brought down {detail}"));
            Debug.Log($"[DispelMagic] Dispelled {globe.EffectName} (CL {globeCasterLevel}) around {targetName} {detail}");
            LesserGlobeOfInvulnerabilityAreaEffect.EndGlobe(globe);
        }
        else
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("❌", $"Dispel Magic fails against {globe.EffectName} {detail}"));
            Debug.Log($"[DispelMagic] Failed to dispel {globe.EffectName} (CL {globeCasterLevel}) {detail}");
        }

        _updateAllStatsUI?.Invoke();
    }

    /// <summary>
    /// A targeted Dispel Magic aimed at <paramref name="target"/>, a creature inside <paramref name="sphere"/>, by a caster
    /// outside every sphere: the sphere is subject to a targeted dispel magic (PHB p.258) and nothing else passes its
    /// boundary, so the one dispel check (1d20 + caster level, max +10, PHB p.223) is made against the sphere alone, DC 11
    /// + its caster level; the sphere's own caster succeeds automatically. A success ends the sphere. Delegated RAW
    /// reading 2026-10-28 (batch 12 step 12, as <see cref="PerformGlobeDispel"/>); PCs and NPCs alike, through the cast
    /// core's single-target path.
    /// </summary>
    public void PerformSphereDispel(CharacterController caster, CharacterController target, ResilientSphereAreaEffect sphere, int casterLevel = 0)
    {
        if (caster == null || sphere == null)
            return;

        string casterName = caster.Stats != null ? caster.Stats.CharacterName : "Unknown";
        string targetName = target != null && target.Stats != null ? target.Stats.CharacterName : "the target";
        if (casterLevel <= 0)
            casterLevel = caster.Stats != null ? Mathf.Max(1, caster.Stats.GetCasterLevel()) : 1;
        int checkBonus = Mathf.Min(casterLevel, 10);
        int sphereCasterLevel = Mathf.Max(1, sphere.CasterLevel);
        int dc = GetDispelDC(sphereCasterLevel);

        CombatUI?.ShowCombatLog(CombatLogHelper.SpellResistance("🔮",
            $"{PartyLog.Who(caster, casterName)} casts Dispel Magic at {PartyLog.Who(target, targetName)}, inside a Resilient Sphere: the dispel can reach only the sphere (PHB p.258)."));

        bool success;
        string detail;
        if (sphere.Caster == caster)
        {
            success = true;
            detail = "(auto-success, own spell)";
        }
        else
        {
            int roll = DiceService.D20(DispelCheckContext);
            int total = roll + checkBonus;
            success = total >= dc;
            detail = $"(1d20 {roll} + {checkBonus} = {total} vs DC {dc})";
        }

        if (success)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("✅", $"Dispel Magic succeeds — the Resilient Sphere around {PartyLog.Who(target, targetName)} is dispelled {detail}"));
            Debug.Log($"[DispelMagic] Dispelled Resilient Sphere (CL {sphereCasterLevel}) around {targetName} {detail}");
            sphere.ExpireEffect();
        }
        else
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("❌", $"Dispel Magic fails against the Resilient Sphere around {PartyLog.Who(target, targetName)} {detail}"));
            Debug.Log($"[DispelMagic] Failed to dispel Resilient Sphere (CL {sphereCasterLevel}) {detail}");
        }

        _updateAllStatsUI?.Invoke();
    }

    /// <summary>
    /// A targeted Dispel Magic whose Mirror Image figure pick named one of <paramref name="target"/>'s images (PHB p.254;
    /// batch 11 step 26): the dispel was aimed at a figment, which is part of the Mirror Image spell's effect, and a
    /// targeted dispel may target a spell (PHB p.223), so its one dispel check is made against the Mirror Image on the
    /// creature alone (1d20 + caster level, max +10, DC 11 + its caster level; the spell's own caster succeeds
    /// automatically). A success ends every image (<see cref="HandleDispelSpecialCleanup"/>); no other spell on the
    /// creature is checked. Delegated RAW reading 2026-10-14 (the specific targeted-dispel text over decision D7 (3)'s
    /// general rule for a spell with no attack roll); PCs and NPCs alike, through the cast core's MirrorImage stage.
    /// </summary>
    public void PerformMirrorImageDispel(CharacterController caster, CharacterController target, int casterLevel = 0)
    {
        ResolveDispelChecks(caster, target, casterLevel, DispelMode.Targeted,
            effect => string.Equals(effect.Spell.SpellId, SpellNames.MIRROR_IMAGE, StringComparison.Ordinal));
    }

    /// <summary>
    /// Break Enchantment on one creature (PHB p.207): a caster level check (1d20 + caster level, max +15) against
    /// each enchantment, transmutation or curse on it, DC 11 + that effect's caster level; each success frees the
    /// creature of that effect. Only the effects that victimize it are checked (Debuff or Control spells, and
    /// Bestow Curse), so its own beneficial transmutations such as Haste stay. No automatic success.
    /// </summary>
    public void PerformBreakEnchantment(CharacterController caster, CharacterController target, int casterLevel = 0)
    {
        ResolveDispelChecks(caster, target, casterLevel, DispelMode.BreakEnchantment);
    }

    /// <summary>
    /// Area dispel (PHB p.223): for each creature, a dispel check against its spell with the highest caster level,
    /// then against progressively weaker spells until one is dispelled (which ends the dispel for that creature) or
    /// every check fails. Magic items are not affected.
    /// </summary>
    public void PerformAreaDispel(CharacterController caster, List<CharacterController> targets, int casterLevel = 0)
    {
        if (caster == null || targets == null || targets.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Dispel Magic (area): No targets in range."));
            return;
        }

        string casterName = caster.Stats != null ? caster.Stats.CharacterName : "Unknown";
        CombatUI?.ShowCombatLog(CombatLogHelper.SpellResistance("🔮", $"{PartyLog.Who(caster, casterName)} casts Dispel Magic (area dispel) — targeting {PartyLog.Count(targets)} creature(s)"));

        foreach (var target in targets)
        {
            if (target == null || target.Stats == null || target.Stats.IsDead)
                continue;

            ResolveDispelChecks(caster, target, casterLevel, DispelMode.Area);
        }
    }

    private enum DispelMode { Targeted, Area, BreakEnchantment }

    /// <summary>True when Break Enchantment can free the subject of this effect (PHB p.207).</summary>
    public static bool IsBreakEnchantmentEffect(ActiveSpellEffect effect)
    {
        if (effect == null || effect.Spell == null)
            return false;
        SpellData spell = effect.Spell;
        if (spell.SpellId == SpellNames.BESTOW_CURSE)
            return true;
        bool schoolMatches = !string.IsNullOrEmpty(spell.School)
            && (spell.School.StartsWith("Enchantment", StringComparison.OrdinalIgnoreCase)
                || spell.School.StartsWith("Transmutation", StringComparison.OrdinalIgnoreCase));
        bool victimizes = spell.EffectType == SpellEffectType.Debuff || spell.EffectType == SpellEffectType.Control;
        return schoolMatches && victimizes;
    }

    /// <summary>
    /// The shared dispel loop: one check per eligible effect, highest caster level first. Targeted and Break
    /// Enchantment remove every effect whose check succeeds; Area stops after the first success.
    /// </summary>
    private void ResolveDispelChecks(CharacterController caster, CharacterController target, int casterLevel, DispelMode mode,
        Func<ActiveSpellEffect, bool> onlyEffects = null)
    {
        string spellLabel = mode == DispelMode.BreakEnchantment ? "Break Enchantment" : "Dispel Magic";
        if (caster == null || target == null || target.Stats == null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{spellLabel}: Invalid target."));
            return;
        }

        string casterName = caster.Stats != null ? caster.Stats.CharacterName : "Unknown";
        string targetName = target.Stats.CharacterName;
        if (casterLevel <= 0)
            casterLevel = caster.Stats != null ? Mathf.Max(1, caster.Stats.GetCasterLevel()) : 1;
        int maxBonus = mode == DispelMode.BreakEnchantment ? 15 : 10;
        int checkBonus = Mathf.Min(casterLevel, maxBonus);

        StatusEffectManager targetStatusMgr = target.StatusEffectManager;
        var eligible = new List<ActiveSpellEffect>();
        if (targetStatusMgr != null && targetStatusMgr.ActiveEffects != null)
        {
            foreach (var effect in targetStatusMgr.ActiveEffects)
            {
                if (effect == null || effect.Spell == null)
                    continue;
                // Cannot dispel instantaneous effects (they already happened)
                if (effect.Spell.DurationType == DurationType.Instantaneous)
                    continue;
                if (mode == DispelMode.BreakEnchantment && !IsBreakEnchantmentEffect(effect))
                    continue;
                if (onlyEffects != null && !onlyEffects(effect))
                    continue;
                eligible.Add(effect);
            }
        }

        if (eligible.Count == 0)
        {
            string none = mode == DispelMode.BreakEnchantment ? "no enchantment, transmutation or curse to break" : "no dispellable spell effects";
            CombatUI?.ShowCombatLog(CombatLogHelper.SpellResistance("🔮", $"{PartyLog.Who(caster, casterName)} casts {spellLabel} on {PartyLog.Who(target, targetName)} — {none}."));
            Debug.Log($"[DispelMagic] {casterName} {spellLabel} on {targetName}: nothing eligible");
            return;
        }

        // Highest caster level first (the area order, PHB p.223), longer remaining duration as the tiebreaker.
        eligible.Sort((a, b) =>
        {
            int clCompare = b.CasterLevel.CompareTo(a.CasterLevel);
            if (clCompare != 0) return clCompare;
            return b.RemainingRounds.CompareTo(a.RemainingRounds);
        });

        CombatUI?.ShowCombatLog(CombatLogHelper.SpellResistance("🔮",
            $"{PartyLog.Who(caster, casterName)} casts {spellLabel} on {PartyLog.Who(target, targetName)}: a check (1d20 + {checkBonus}) against each of {eligible.Count} effect(s)"
            + (mode == DispelMode.Area ? " until one is dispelled" : "")));

        int dispelled = 0;
        foreach (var effect in eligible)
        {
            bool isOwnSpell = mode != DispelMode.BreakEnchantment
                              && !string.IsNullOrEmpty(effect.CasterName)
                              && string.Equals(effect.CasterName, casterName, StringComparison.OrdinalIgnoreCase);

            bool success;
            string detail;
            int dc = GetDispelDC(effect.CasterLevel);
            if (isOwnSpell)
            {
                success = true;
                detail = "(auto-success, own spell)";
            }
            else
            {
                int roll = DiceService.D20(DispelCheckContext);
                int total = roll + checkBonus;
                success = total >= dc;
                detail = $"(1d20 {roll} + {checkBonus} = {total} vs DC {dc})";
            }

            if (success)
            {
                DispelSingleEffect(target, targetStatusMgr, effect, casterName, detail, spellLabel);
                dispelled++;
                if (mode == DispelMode.Area)
                    break;
            }
            else
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Damage("❌", $"{spellLabel} fails against {effect.Spell.Name} on {PartyLog.Who(target, targetName)} {detail}"));
                Debug.Log($"[DispelMagic] Failed to dispel {effect.Spell.Name} (CL {effect.CasterLevel}) {detail}");
            }
        }

        if (dispelled == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("❌", $"{spellLabel} fails — could not overcome any spell on {PartyLog.Who(target, targetName)}."));
            Debug.Log($"[DispelMagic] All dispel checks failed on {targetName}");
        }

        _updateAllStatsUI?.Invoke();
    }

    // ═══════════════════════════════════════════════════════════════════
    //  DISPEL EFFECT — Single effect removal + special cleanup
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Remove a single spell effect from a target and handle special cleanup.
    /// Called when a dispel check succeeds against a specific effect.
    /// </summary>
    private void DispelSingleEffect(CharacterController target, StatusEffectManager statusMgr, ActiveSpellEffect effect, string casterName, string checkDetail, string spellLabel = "Dispel Magic")
    {
        if (effect == null || effect.Spell == null) return;

        string spellName = effect.Spell.Name;
        string spellId = effect.Spell.SpellId;
        string targetName = target.Stats != null ? target.Stats.CharacterName : "Unknown";

        CombatUI?.ShowCombatLog(CombatLogHelper.Success("✅", $"{spellLabel} succeeds — {spellName} ended on {PartyLog.Who(target, targetName)} {checkDetail}"));
        Debug.Log($"[DispelMagic] Dispelled {spellName} (CL {effect.CasterLevel}) from {targetName} {checkDetail}");

        // Handle special effect cleanup before removing the tracked effect
        HandleDispelSpecialCleanup(target, spellId, effect);

        // Remove the effect from StatusEffectManager (handles stat reversal)
        statusMgr.RemoveEffect(effect);
    }

    /// <summary>
    /// Handle special cleanup when specific spells are dispelled.
    /// Some spells have side effects on removal (e.g., Bear's Endurance can kill from HP loss).
    /// </summary>
    private void HandleDispelSpecialCleanup(CharacterController target, string spellId, ActiveSpellEffect effect)
    {
        if (target == null || string.IsNullOrEmpty(spellId)) return;

        // --- Bear's Endurance / attribute enhancements ---
        // Removing CON enhancement reduces max HP, which can kill the target
        if (spellId == SpellNames.BEARS_ENDURANCE || spellId == SpellNames.BULLS_STRENGTH ||
            spellId == SpellNames.CATS_GRACE || spellId == SpellNames.EAGLES_SPLENDOR ||
            spellId == SpellNames.FOXS_CUNNING || spellId == SpellNames.OWLS_WISDOM)
        {
            // The attribute enhancement system handles HP adjustments on removal
            string abilityName = "";
            AbilityType ability = AbilityType.STR;
            switch (spellId)
            {
                case SpellNames.BEARS_ENDURANCE: ability = AbilityType.CON; abilityName = "CON"; break;
                case SpellNames.BULLS_STRENGTH: ability = AbilityType.STR; abilityName = "STR"; break;
                case SpellNames.CATS_GRACE: ability = AbilityType.DEX; abilityName = "DEX"; break;
                case SpellNames.EAGLES_SPLENDOR: ability = AbilityType.CHA; abilityName = "CHA"; break;
                case SpellNames.FOXS_CUNNING: ability = AbilityType.INT; abilityName = "INT"; break;
                case SpellNames.OWLS_WISDOM: ability = AbilityType.WIS; abilityName = "WIS"; break;
            }

            bool causedDeath = target.RemoveAttributeEnhancement(ability);
            if (causedDeath && target.Stats != null)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("💀", $"Dispelling {effect.Spell.Name} killed {PartyLog.Who(target)}! (HP loss from {abilityName} reduction)"));
                target.OnDeath();
                _handleSummonDeathCleanup?.Invoke(target);
            }
            return;
        }

        // --- Mirror Image ---
        // The images live on the caster (MirrorImageRules), not in the tracked effect: a dispelled Mirror Image ends them
        // all (PHB p.254, p.223; batch 11 step 26). The tracked effect itself is removed by DispelSingleEffect.
        if (spellId == SpellNames.MIRROR_IMAGE)
        {
            target.Spellcasting?.ActiveBuffs?.Remove(SpellNames.MIRROR_IMAGE);
            MirrorImageRules.End(target, "dispelled", removeStatusEffect: false, log: true);
            return;
        }

        // --- Spectral Hand ---
        // Dispelling Spectral Hand: caster regains HP (hand wasn't destroyed, it was dispelled)
        if (spellId == SpellNames.SPECTRAL_HAND)
        {
            target.RemoveSpectralHandEffect(); // This restores HP to caster
            Debug.Log($"[DispelMagic] Spectral Hand dispelled — caster regains lost HP");
            return;
        }

        // --- Invisibility ---
        if (spellId == SpellNames.INVISIBILITY)
        {
            target.ForceEndInvisibility("dispelled", SpellNames.INVISIBILITY); // no other source (SPL-418)
            return;
        }

        // --- See Invisibility ---
        if (spellId == SpellNames.SEE_INVISIBLE || spellId == SpellNames.SEE_INVISIBILITY_LEGACY)
        {
            target.ClearSeeInvisibilityEffect();
            return;
        }

        // --- Command Undead ---
        if (spellId == SpellNames.COMMAND_UNDEAD)
        {
            if (target.ActiveCommandUndeadEffect != null)
            {
                target.RemoveCommandUndeadEffect();
                CombatUI?.ShowCombatLog(CombatLogHelper.Damage("💀", $"Command Undead control broken on {PartyLog.Who(target, target.Stats?.CharacterName)}!"));
            }
            return;
        }

        // --- False Life ---
        if (spellId == SpellNames.FALSE_LIFE)
        {
            target.RemoveFalseLifeEffect();
            return;
        }

        // --- Disguise Self ---
        if (spellId == SpellNames.DISGUISE_SELF)
        {
            target.ClearDisguiseSelfEffect();
            return;
        }

        // --- Expeditious Retreat ---
        if (spellId == SpellNames.EXPEDITIOUS_RETREAT)
        {
            target.ClearExpeditiousRetreatEffect();
            return;
        }

        // --- Haste ---
        if (spellId == SpellNames.HASTE)
        {
            target.ClearHasteEffect();
            if (target.Stats != null)
            {
                target.Stats.HasteAttackBonus = 0;
                target.Stats.HasteACBonus = 0;
                target.Stats.HasteReflexBonus = 0;
            }
            return;
        }

        // --- Slow ---
        if (spellId == SpellNames.SLOW)
        {
            target.ClearSlowEffect();
            if (target.Stats != null)
            {
                target.Stats.SlowAttackPenalty = 0;
                target.Stats.SlowACPenalty = 0;
                target.Stats.SlowReflexPenalty = 0;
                target.Stats.SlowSpeedMultiplier = 1f;
            }
            return;
        }

        // --- Fire Shield ---
        if (spellId == SpellNames.FIRE_SHIELD)
        {
            if (target.Stats != null)
            {
                target.Stats.FireShieldActive = false;
                target.Stats.FireShieldIsWarm = false;
                target.Stats.FireShieldCasterLevel = 0;
                target.Stats.FireShieldDurationRounds = 0;
            }
            return;
        }

        // --- Resilient Sphere (PHB p.263) ---
        // Now handled as area effect. If dispel target is inside a sphere, remove that sphere.
        if (spellId == SpellNames.RESILIENT_SPHERE)
        {
            _clearResilientSphereState?.Invoke(target);
            return;
        }

        // --- Blur ---
        // Blur is handled by StatusEffectManager.RemoveEffect() reversing the concealment stats.
        // No dedicated cleanup method needed.

        // --- Blindness/Deafness ---
        if (spellId == SpellNames.BLINDNESS_DEAFNESS)
        {
            target.RemoveBlindnessDeafnessEffect();
            return;
        }

        // --- Imbue with Spell Ability ---
        if (spellId == SpellNames.IMBUE_WITH_SPELL_ABILITY)
        {
            // If dispelled from the caster, end the entire imbue link
            if (target.Stats.ImbueWithSpellAbilityCasterActive)
            {
                ImbueWithSpellAbilityManager.EndImbueEffect(target, target.Stats.ImbueTarget, "dispelled from caster");
                CombatUI?.ShowCombatLog(CombatLogHelper.Damage("✨", $"Imbue with Spell Ability dispelled — {PartyLog.Who(target, target.Stats?.CharacterName)}'s locked spell slots freed."));
            }
            // If dispelled from the target, end the entire imbue link
            else if (target.Stats.ImbueWithSpellAbilityTargetActive)
            {
                ImbueWithSpellAbilityManager.EndImbueEffect(target.Stats.ImbueCaster, target, "dispelled from target");
                CombatUI?.ShowCombatLog(CombatLogHelper.Damage("✨", "Imbue with Spell Ability dispelled — imbued spells lost."));
            }
            return;
        }

        // For other spells, StatusEffectManager.RemoveEffect() handles the stat reversal
    }

    // ═══════════════════════════════════════════════════════════════════
    //  COUNTERSPELL SYSTEM — D&D 3.5e PHB Counterspell Flow
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Check all characters for readied counterspells that should trigger when a given caster
    /// begins casting a spell. Returns the result of the first successful counterspell attempt,
    /// or null if no counterspell was attempted or all failed.
    /// 
    /// D&D 3.5e PHB Counterspell Flow:
    /// 1. Caster begins casting → triggers readied counterspell actions
    /// 2. Counterspeller identifies spell via Spellcraft (DC 15 + spell level)
    /// 3. Counterspeller uses same spell (auto-success) or Dispel Magic (dispel check)
    /// 4. Both sides expend spell slots regardless of outcome
    /// </summary>
    /// <param name="caster">The character casting the spell.</param>
    /// <param name="spell">The spell being cast.</param>
    /// <param name="isSpellLikeAbility">True if this is an SLA (cannot be counterspelled).</param>
    /// <param name="onlyCounterspeller">When given, only this creature's readied counterspell may trigger (the readied
    /// actions of one trigger fire in initiative order; combat basics step 16, GameManager.FireReadiedOnCast).</param>
    /// <param name="skipReadiedActionHolders">Skip every counterspeller whose counterspell is a ReadiedAction (combat
    /// basics step 17): GameManager.FireReadiedOnCast already considered each of those at its place in the initiative order
    /// (a player-run one may have declined it), so its fallback for counterspells readied without one passes true.</param>
    /// <param name="cast">The casting, for its metamagic and its source; null for a plain cast of <paramref name="spell"/>.</param>
    /// <returns>CounterspellResult if a counterspell was attempted, null otherwise.</returns>
    public CounterspellResult TryResolveCounterspell(CharacterController caster, SpellData spell, bool isSpellLikeAbility = false,
        CharacterController onlyCounterspeller = null, bool skipReadiedActionHolders = false, SpellCastRequest cast = null)
    {
        if (caster == null || spell == null) return null;

        // SLAs, supernatural, and extraordinary abilities cannot be counterspelled (PHB)
        if (isSpellLikeAbility)
        {
            Debug.Log($"[Counterspell] {spell.Name} is a spell-like ability — cannot be counterspelled.");
            return null;
        }

        // Find all characters with active counterspells that should trigger
        List<CharacterController> allChars = _getAllCharacters?.Invoke();
        if (allChars == null) return null;

        CounterspellData triggeringCounterspell = null;
        CharacterController counterspeller = null;

        foreach (var c in allChars)
        {
            if (c == null || c.Stats == null || c.Stats.IsDead) continue;
            if (onlyCounterspeller != null && !ReferenceEquals(c, onlyCounterspeller)) continue;
            if (!c.HasReadiedCounterspell) continue;
            if (skipReadiedActionHolders && c.ReadiedAction != null && c.ReadiedAction.Kind == ReadiedActionKind.Counterspell) continue;
            // A counterspeller that can no longer act or cast (dying, unconscious, paralyzed, stunned, nauseated, confused)
            // takes no readied action (PHB p.160; combat basics step 16, ReadyRules.CanTakeReadiedKind).
            if (!ReadyRules.CanTakeReadiedKind(c, ReadiedActionKind.Counterspell)) continue;
            if (!c.ReadiedCounterspell.ShouldTriggerFor(caster)) continue;

            // The shared test: range (the rough check of SPL-367), sight and line of effect.
            if (!CounterspellRange.CanCounter(c, caster))
            {
                Debug.Log($"[Counterspell] {c.Stats.CharacterName}: out of range, sight or line of effect to counterspell {caster.Stats.CharacterName} (distance {VerticalGeometry.AnchorDistanceSquares(c, caster) * 5}ft).");
                continue;
            }

            triggeringCounterspell = c.ReadiedCounterspell;
            counterspeller = c;
            break; // Only one counterspell triggers at a time
        }

        if (triggeringCounterspell == null || counterspeller == null)
            return null;

        // Mark the readied action as triggered
        triggeringCounterspell.MarkTriggered();

        string casterName = caster.Stats.CharacterName;
        string counterName = counterspeller.Stats.CharacterName;

        CombatUI?.ShowCombatLog(CombatLogHelper.Special("⚡", $"{PartyLog.Who(counterspeller, counterName)}'s readied counterspell triggers against {PartyLog.Who(caster, casterName)}!"));
        Debug.Log($"[Counterspell] {counterName}'s readied counterspell triggers! {casterName} is casting {spell.Name}.");

        // Step 1: Try to identify the spell via Spellcraft (free action), if its words are heard or its gestures seen (PHB p.82)
        int scTotal = 0, scDC = 15 + spell.SpellLevel;
        bool perceived = CastComponentRules.CanBeIdentifiedBy(counterspeller, caster, spell, cast?.Metamagic, cast?.Source);
        bool spellIdentified = perceived && counterspeller.RollSpellcraftIdentification(spell.SpellLevel, out _, out scTotal, out scDC);

        CounterspellResult result = new CounterspellResult
        {
            Counterspeller = counterspeller,
            OriginalCaster = caster,
            EnemySpell = spell,
            SpellIdentified = spellIdentified,
            SpellcraftRoll = scTotal,
            SpellcraftDC = scDC
        };

        if (spellIdentified)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("", $"🔍 {PartyLog.Who(counterspeller, counterName)} identifies {spell.Name}! (Spellcraft {scTotal} vs DC {scDC})"));
        }
        else if (!perceived)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("❌", $"{PartyLog.Who(counterspeller, counterName)} hears no words and sees no gestures, so it cannot identify the spell."));
        }
        else
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("❌", $"{PartyLog.Who(counterspeller, counterName)} fails to identify the spell. (Spellcraft {scTotal} vs DC {scDC})"));
        }

        // Step 2: Try same-spell counter (requires identification)
        if (spellIdentified)
        {
            // Check for designated counter pairs first (Haste/Slow, Bless/Bane, etc.)
            string designatedCounter = DesignatedCounterPairs.GetDesignatedCounter(spell.SpellId);
            if (designatedCounter != null && counterspeller.HasSpellAvailableForCounter(designatedCounter))
            {
                return ResolveDesignatedCounterspell(counterspeller, caster, spell, designatedCounter, result);
            }

            // Check for same spell
            if (counterspeller.HasSpellAvailableForCounter(spell.SpellId))
            {
                return ResolveSameSpellCounterspell(counterspeller, caster, spell, result);
            }
        }

        // Step 3: Fall back to Dispel Magic (doesn't require identification)
        if (counterspeller.HasDispelMagicAvailable())
        {
            return ResolveDispelMagicCounterspell(counterspeller, caster, spell, result);
        }

        // No counter method available
        result.Success = false;
        result.Method = "None";
        result.LogMessage = $"⚠ {counterName} cannot counter {spell.Name} — no suitable spell available.";
        CombatUI?.ShowCombatLog(result.LogMessage);
        Debug.Log($"[Counterspell] {counterName}: No counter method available for {spell.Name}.");

        // Clear the readied counterspell since it was triggered but couldn't be used
        counterspeller.ClearReadiedCounterspell();

        return result;
    }

    /// <summary>
    /// Resolve a same-spell counterspell attempt.
    /// PHB: Automatic success, no check needed. Both spells negate each other.
    /// </summary>
    private CounterspellResult ResolveSameSpellCounterspell(
        CharacterController counterspeller, CharacterController caster,
        SpellData enemySpell, CounterspellResult result)
    {
        string counterName = counterspeller.Stats.CharacterName;
        string casterName = caster.Stats.CharacterName;

        // Consume counterspeller's spell slot
        bool consumed = counterspeller.ConsumeSpellSlotForCounter(enemySpell.SpellId);

        result.Success = true;
        result.Method = "SameSpell";
        result.CounterSpellUsed = enemySpell;
        result.LogMessage = $"<color=#00FF00>✨ {counterName} counters {casterName}'s {enemySpell.Name} with their own {enemySpell.Name}! Both spells are negated.</color>";

        CombatUI?.ShowCombatLog(result.LogMessage);
        Debug.Log($"[Counterspell] SAME SPELL COUNTER: {counterName} uses {enemySpell.Name} to counter {casterName}'s {enemySpell.Name}. Automatic success!");

        counterspeller.ClearReadiedCounterspell();
        return result;
    }

    /// <summary>
    /// Resolve a designated counter pair counterspell (e.g., Haste vs Slow).
    /// PHB: Works like same-spell counter — automatic negation.
    /// </summary>
    private CounterspellResult ResolveDesignatedCounterspell(
        CharacterController counterspeller, CharacterController caster,
        SpellData enemySpell, string counterSpellId, CounterspellResult result)
    {
        string counterName = counterspeller.Stats.CharacterName;
        string casterName = caster.Stats.CharacterName;

        SpellData counterSpell = SpellDatabase.GetSpell(counterSpellId);
        string counterSpellName = counterSpell != null ? counterSpell.Name : counterSpellId;

        // Consume counterspeller's spell slot
        bool consumed = counterspeller.ConsumeSpellSlotForCounter(counterSpellId);

        result.Success = true;
        result.Method = "DesignatedCounter";
        result.CounterSpellUsed = counterSpell;
        result.LogMessage = $"<color=#00FF00>✨ {counterName} counters {casterName}'s {enemySpell.Name} with {counterSpellName}! Both spells are negated.</color>";

        CombatUI?.ShowCombatLog(result.LogMessage);
        Debug.Log($"[Counterspell] DESIGNATED COUNTER: {counterName} uses {counterSpellName} to counter {casterName}'s {enemySpell.Name}. Automatic success!");

        counterspeller.ClearReadiedCounterspell();
        return result;
    }

    /// <summary>
    /// Resolve a Dispel Magic counterspell attempt.
    /// PHB: Requires a dispel check (1d20 + CL, max +10) vs DC (11 + enemy CL).
    /// Not automatic — can fail.
    /// </summary>
    private CounterspellResult ResolveDispelMagicCounterspell(
        CharacterController counterspeller, CharacterController caster,
        SpellData enemySpell, CounterspellResult result)
    {
        string counterName = counterspeller.Stats.CharacterName;
        string casterName = caster.Stats.CharacterName;

        int counterCL = Mathf.Max(1, counterspeller.Stats.GetCasterLevel());
        int enemyCL = Mathf.Max(1, caster.Stats.GetCasterLevel());

        // Consume Dispel Magic spell slot regardless of success/failure
        bool consumed = counterspeller.ConsumeSpellSlotForCounter(SpellNames.DISPEL_MAGIC);

        // Dispel check: 1d20 + CL (max +10 for Dispel Magic) vs DC 11 + enemy CL
        int clCapped = Mathf.Min(counterCL, 10);
        int d20Roll = DiceService.D20("NPC counterspell dispel check");
        int dispelTotal = d20Roll + clCapped;
        int dispelDC = 11 + enemyCL;

        result.DispelCheckTotal = dispelTotal;
        result.DispelCheckDC = dispelDC;

        SpellData dispelSpell = SpellDatabase.GetSpell(SpellNames.DISPEL_MAGIC);
        result.CounterSpellUsed = dispelSpell;
        result.Method = "DispelMagic";

        bool success = dispelTotal >= dispelDC;
        result.Success = success;

        if (success)
        {
            result.LogMessage = $"<color=#00FF00>✨ {counterName} counters {casterName}'s {enemySpell.Name} with Dispel Magic! " +
                               $"(d20({d20Roll}) + CL {clCapped} = {dispelTotal} vs DC {dispelDC})</color>";
            Debug.Log($"[Counterspell] DISPEL COUNTER SUCCESS: {counterName} dispel check {dispelTotal} >= DC {dispelDC}. {enemySpell.Name} countered!");
        }
        else
        {
            result.LogMessage = $"<color=#FF6666>❌ {counterName} fails to counter {casterName}'s {enemySpell.Name} with Dispel Magic. " +
                               $"(d20({d20Roll}) + CL {clCapped} = {dispelTotal} vs DC {dispelDC})</color>";
            Debug.Log($"[Counterspell] DISPEL COUNTER FAILED: {counterName} dispel check {dispelTotal} < DC {dispelDC}. {enemySpell.Name} resolves normally.");
        }

        CombatUI?.ShowCombatLog(result.LogMessage);
        counterspeller.ClearReadiedCounterspell();
        return result;
    }

    /// <summary>
    /// Expire all readied counterspells for a character (called at start of their turn).
    /// PHB: "Readied action expires at start of your next turn if not used."
    /// </summary>
    public void ExpireReadiedCounterspell(CharacterController character)
    {
        if (character != null && character.HasReadiedCounterspell)
        {
            Debug.Log($"[Counterspell] {character.Stats.CharacterName}: Readied counterspell expired (start of turn).");
            CombatUI?.ShowCombatLog(CombatLogHelper.Expired("⏰", $"{PartyLog.Who(character)}'s readied counterspell expires."));
            character.ClearReadiedCounterspell();
        }
    }
}
