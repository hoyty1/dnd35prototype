// ============================================================================
// GameManager_Spells_Phase1.cs — Phase 1 Staff Spell Resolution Methods
//
// Part of the GameManager partial class.
// Implements 18 spells required for Phase 1 staff completion.
// All spells follow D&D 3.5e PHB/DMG/MM core rules ONLY.
// ============================================================================
using DND35.AI.Profiles;
using DND35e.Identifiers;
using System.Collections.Generic;
using System.Text;
using System;
using UnityEngine;

public partial class GameManager
{
    // ================================================================
    //  CONE OF COLD — PHB p.212
    //  Evocation [Cold]. 60-ft cone, 1d6/CL cold (max 15d6), Reflex half.
    //  SR: Yes.
    // ================================================================

    private bool TryResolveConeOfColdSpell(
        CharacterController caster,
        SpellData spell,
        List<CharacterController> targets,
        HashSet<Vector2Int> aoeCells,
        out string log)
    {
        log = string.Empty;
        if (caster == null || caster.Stats == null || spell == null)
            return false;
        if (!string.Equals(spell.SpellId, SpellNames.CONE_OF_COLD, StringComparison.Ordinal))
            return false;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        SpellDice coneDice = CustomSpellDice.ConeOfCold(casterLevel); // 1d6/CL, max 15d6
        int diceCount = coneDice.Count;
        int saveDc = GetSpellSaveDC(caster, spell);

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"❄ {PartyLog.Who(caster)} casts Cone of Cold!");
        sb.AppendLine($"  School: Evocation [Cold] | Level: 5 | 60-ft Cone");
        sb.AppendLine($"  Damage: {diceCount}d6 cold | Reflex DC {saveDc} half | SR: Yes");
        sb.AppendLine($"  Targets: {PartyLog.Count(targets)} creature(s)");
        sb.AppendLine();

        // One damage roll for the whole cone, shared by every creature in it (AreaDamageRoll, decision D6; delegated RAW
        // reading 2026-10-14, batch 11 step 20, SPL-180)
        var areaRoll = new AreaDamageRoll();

        if (targets == null || targets.Count == 0)
        {
            sb.AppendLine($"  No valid targets in area!");
        }
        else
        {
            int targetIndex = 0;
            foreach (CharacterController target in targets)
            {
                if (target == null || target.Stats == null || target.Stats.IsDead) continue;
                targetIndex++;
                sb.AppendLine($"  --- Target {targetIndex}: {PartyLog.Who(target)} ---");

                // Spell Resistance check
                var srResult = SpellSaveResolver.RollSpellResistance(caster, target, casterLevel);
                srResult.AppendToLog(sb);
                if (!srResult.Overcame)
                {
                    sb.AppendLine($"  {PartyLog.Who(target)} resists Cone of Cold via Spell Resistance!");
                    sb.AppendLine();
                    continue;
                }

                // The cone's one damage total, with the cast's metamagic (SpellDiceRules; batch 11 step 19, SPL-038),
                // logged once when it is rolled
                int damage = areaRoll.RollAndLog(spell, coneDice, sb);

                // Reflex save (half, rounded down) + Blink + Evasion, logged in that order
                var saveResult = RollSpellSave(caster, target, spell, SaveType.Reflex, saveDc);
                saveResult.AppendHalfDamageLog(sb);
                if (saveResult.Saved)
                    damage = SpellSaveResolver.HalveDamage(damage);
                damage = SpellSaveResolver.ApplyBlinkHalving(damage, target, sb);
                damage = SpellSaveResolver.ApplyEvasion(damage, target, saveResult.Saved, sb);

                int hpBefore = target.Stats.CurrentHP;
                DamageResolutionResult dealt = DealDamage(target, damage, DamagePackets.Spell(spell.Name, DamageType.Cold, saveResult.Saved));
                int hpAfter = target.Stats.CurrentHP;

                sb.AppendLine($"  Damage: {dealt.FinalDamage} cold{DescribeMitigation(dealt)}");
                sb.AppendLine("  " + PartyLog.HpChange(target, target.Stats.CharacterName, hpBefore, hpAfter));

                if (target.Stats.IsDead)
                    sb.AppendLine($"  💀 {PartyLog.Who(target)} has been slain!");
                sb.AppendLine();
            }
        }

        sb.Append("═══════════════════════════════════");
        log = sb.ToString();
        return true;
    }

    // ================================================================
    //  CHAIN LIGHTNING — PHB p.208
    //  Evocation [Electricity]. Primary: 1d6/CL (max 20d6).
    //  Secondary: one per CL (max 20), half primary damage.
    //  Reflex half for both. SR: Yes.
    // ================================================================

    private bool TryResolveChainLightningSpell(
        CharacterController caster,
        SpellData spell,
        List<CharacterController> targets,
        HashSet<Vector2Int> aoeCells,
        out string log)
    {
        log = string.Empty;
        if (caster == null || caster.Stats == null || spell == null)
            return false;
        if (!string.Equals(spell.SpellId, SpellNames.CHAIN_LIGHTNING, StringComparison.Ordinal))
            return false;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        SpellDice chainDice = CustomSpellDice.ChainLightning(casterLevel); // 1d6/CL, max 20d6
        int diceCount = chainDice.Count;
        int saveDc = GetSpellSaveDC(caster, spell);
        int maxSecondary = Mathf.Min(casterLevel, 20);

        // Roll primary damage once, with the cast's metamagic (SpellDiceRules; batch 11 step 19, SPL-038)
        int primaryDamage = SpellDiceRules.RollFor(spell, chainDice);
        int secondaryDamage = SpellSaveResolver.HalveDamage(primaryDamage);

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"⚡ {PartyLog.Who(caster)} casts Chain Lightning!");
        sb.AppendLine($"  School: Evocation [Electricity] | Level: 6 | Range: Long");
        sb.AppendLine($"  Primary: {diceCount}d6 = {primaryDamage} electricity | Secondary: {secondaryDamage}");
        sb.AppendLine($"  Reflex DC {saveDc} half | SR: Yes | Up to {maxSecondary} secondary targets");
        sb.AppendLine($"  Targets: {PartyLog.Count(targets)} creature(s)");
        sb.AppendLine();

        if (targets == null || targets.Count == 0)
        {
            sb.AppendLine($"  No valid targets!");
        }
        else
        {
            int targetIndex = 0;
            foreach (CharacterController target in targets)
            {
                if (target == null || target.Stats == null || target.Stats.IsDead) continue;
                targetIndex++;
                bool isPrimary = targetIndex == 1;
                int baseDmg = isPrimary ? primaryDamage : secondaryDamage;

                if (!isPrimary && targetIndex > maxSecondary + 1) break;

                sb.AppendLine($"  --- {(isPrimary ? "PRIMARY" : "Secondary")} Target {targetIndex}: {PartyLog.Who(target)} ---");

                // SR check
                var srResult = SpellSaveResolver.RollSpellResistance(caster, target, casterLevel);
                srResult.AppendToLog(sb);
                if (!srResult.Overcame) { sb.AppendLine(); continue; }

                // Roll individual damage for this target based on primary/secondary
                int damage = baseDmg;

                // Reflex save + Evasion + Blink
                var saveResult = RollSpellSave(caster, target, spell, SaveType.Reflex, saveDc);
                if (saveResult.Saved)
                    damage = SpellSaveResolver.HalveDamage(damage);
                damage = SpellSaveResolver.ApplyBlinkHalving(damage, target, sb);
                damage = SpellSaveResolver.ApplyEvasion(damage, target, saveResult.Saved, sb);
                damage = Mathf.Max(damage > 0 ? 1 : 0, damage);
                saveResult.AppendHalfDamageLog(sb);

                int hpBefore = target.Stats.CurrentHP;
                DamageResolutionResult dealt = DealDamage(target, damage, DamagePackets.Spell(spell.Name, DamageType.Electricity, saveResult.Saved, true));
                int hpAfter = target.Stats.CurrentHP;

                sb.AppendLine($"  Damage: {dealt.FinalDamage} electricity{DescribeMitigation(dealt)}");
                sb.AppendLine("  " + PartyLog.HpChange(target, target.Stats.CharacterName, hpBefore, hpAfter));

                if (target.Stats.IsDead)
                    sb.AppendLine($"  💀 {PartyLog.Who(target)} has been slain!");
                sb.AppendLine();
            }
        }

        sb.Append("═══════════════════════════════════");
        log = sb.ToString();
        return true;
    }

    // ================================================================
    //  CIRCLE OF DEATH — PHB p.210
    //  Necromancy [Death]. 40-ft-radius burst.
    //  Kills 1d4 HD/CL (max 20d4) of living creatures, lowest HD first.
    //  Fort negates. SR: Yes.
    // ================================================================

    private bool TryResolveCircleOfDeathSpell(
        CharacterController caster,
        SpellData spell,
        List<CharacterController> targets,
        HashSet<Vector2Int> aoeCells,
        out string log)
    {
        log = string.Empty;
        if (caster == null || caster.Stats == null || spell == null)
            return false;
        if (!string.Equals(spell.SpellId, SpellNames.CIRCLE_OF_DEATH, StringComparison.Ordinal))
            return false;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        SpellDice hdDice = CustomSpellDice.CircleOfDeathHitDice(casterLevel);
        int hdDiceCount = hdDice.Count;
        int saveDc = GetSpellSaveDC(caster, spell);

        // Roll total HD pool (1d4 per CL), a variable effect Empower and Maximize change (PHB p.93: "affects half again
        // as many targets"; SpellDiceRules, batch 11 step 19)
        int hdPool = SpellDiceRules.RollFor(spell, hdDice);

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"💀 {PartyLog.Who(caster)} casts Circle of Death!");
        sb.AppendLine($"  School: Necromancy [Death] | Level: 6 | 40-ft radius burst");
        sb.AppendLine($"  HD Pool: {hdDiceCount}d4 = {hdPool} HD worth of creatures");
        sb.AppendLine($"  Fort DC {saveDc} negates | SR: Yes | Lowest HD first");
        sb.AppendLine($"  Targets: {PartyLog.Count(targets)} creature(s)");
        sb.AppendLine();

        if (targets == null || targets.Count == 0)
        {
            sb.AppendLine($"  No living targets in area.");
        }
        else
        {
            // Sort by HD ascending (lowest HD killed first per PHB)
            var sortedTargets = new List<CharacterController>(targets);
            sortedTargets.Sort((a, b) =>
            {
                int hdA = a != null && a.Stats != null ? a.Stats.GetHitDice() : 999;
                int hdB = b != null && b.Stats != null ? b.Stats.GetHitDice() : 999;
                return hdA.CompareTo(hdB);
            });

            int remainingHd = hdPool;
            foreach (CharacterController target in sortedTargets)
            {
                if (target == null || target.Stats == null || target.Stats.IsDead) continue;
                if (remainingHd <= 0) break;

                int targetHd = target.Stats.GetHitDice();
                sb.AppendLine($"  --- {PartyLog.Who(target)}{PartyLog.Hd(target, $" ({targetHd} HD)")} ---");

                if (targetHd > remainingHd)
                {
                    sb.AppendLine($"  Not enough HD remaining in pool{PartyLog.Hd(null, $" ({remainingHd})")} — skipped.");
                    sb.AppendLine();
                    continue;
                }

                // Undead, constructs immune to death effects
                if (target.CanBeCommandedAsUndead())
                {
                    sb.AppendLine($"  Immune to [Death] effects (undead).");
                    sb.AppendLine();
                    continue;
                }

                // SR check + Fort save
                var srResult = SpellSaveResolver.RollSpellResistance(caster, target, casterLevel);
                srResult.AppendToLog(sb);
                if (!srResult.Overcame) { sb.AppendLine(); continue; }

                var saveResult = RollSpellSave(caster, target, spell, SaveType.Fortitude, saveDc);
                saveResult.AppendToLog(sb, "SAVED (negated)", "FAILED");

                if (saveResult.Saved)
                {
                    sb.AppendLine($"  {PartyLog.Who(target)} survives Circle of Death.");
                    sb.AppendLine();
                    continue;
                }

                // Killed — deduct HD from pool
                remainingHd -= targetHd;
                target.Stats.CurrentHP = -11;
                target.OnDeath();
                HandleSummonDeathCleanup(target);
                sb.AppendLine($"  ☠ {PartyLog.Who(target)} is slain by Circle of Death!{PartyLog.Hd(null, $" (HD pool remaining: {remainingHd})")}");
                sb.AppendLine();
            }
        }

        sb.Append("═══════════════════════════════════");
        log = sb.ToString();
        return true;
    }

    // ================================================================
    //  CRUSHING DESPAIR — PHB p.215
    //  Enchantment (Compulsion) [Mind-Affecting]. 30-ft cone.
    //  -2 penalty on attacks, saves, ability checks, skill checks, damage.
    //  Will negates. SR: Yes. Duration: 1 min/level.
    // ================================================================

    private bool TryResolveCrushingDespairSpell(
        CharacterController caster,
        SpellData spell,
        List<CharacterController> targets,
        HashSet<Vector2Int> aoeCells,
        out string log)
    {
        log = string.Empty;
        if (caster == null || caster.Stats == null || spell == null)
            return false;
        if (!string.Equals(spell.SpellId, SpellNames.CRUSHING_DESPAIR, StringComparison.Ordinal))
            return false;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        int saveDc = GetSpellSaveDC(caster, spell);

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"😢 {PartyLog.Who(caster)} casts Crushing Despair!");
        sb.AppendLine($"  School: Enchantment [Mind-Affecting] | Level: 4 | 30-ft Cone");
        sb.AppendLine($"  Effect: -2 attacks, saves, checks, damage | Duration: {durationRounds} rounds");
        sb.AppendLine($"  Will DC {saveDc} negates | SR: Yes");
        sb.AppendLine();

        if (targets == null || targets.Count == 0)
        {
            sb.AppendLine($"  No targets in cone.");
        }
        else
        {
            foreach (CharacterController target in targets)
            {
                if (target == null || target.Stats == null || target.Stats.IsDead) continue;
                sb.AppendLine($"  --- {PartyLog.Who(target)} ---");

                if (SpellUtilities.IsImmuneToMindAffecting(target))
                {
                    sb.AppendLine($"  {PartyLog.Unaffected(target, "Immune to mind-affecting effects")}!");
                    sb.AppendLine();
                    continue;
                }

                // SR check + Will save
                var srResult = SpellSaveResolver.RollSpellResistance(caster, target, casterLevel);
                srResult.AppendToLog(sb);
                if (!srResult.Overcame) { sb.AppendLine(); continue; }

                var saveResult = RollSpellSave(caster, target, spell, SaveType.Will, saveDc);
                saveResult.AppendToLog(sb, "SAVED (negated)", "FAILED");
                if (saveResult.Saved) { sb.AppendLine(); continue; }

                // Apply Shaken condition as mechanical proxy for -2 attacks/saves/checks
                string sourceName = spell.Name;
                if (_conditionService != null)
                {
                    _conditionService.ApplyCondition(
                        target,
                        CombatConditionType.Shaken,
                        durationRounds,
                        source: caster,
                        sourceNameOverride: sourceName,
                        sourceCategory: "Spell",
                        sourceId: spell.SpellId);
                }
                else
                {
                    target.ApplyCondition(CombatConditionType.Shaken, durationRounds, caster.Stats.CharacterName);
                }

                sb.AppendLine($"  😢 {PartyLog.Who(target)} is crushed by despair for {durationRounds} rounds! (-2 attacks/saves/checks/damage)");
                sb.AppendLine();
            }
        }

        sb.Append("═══════════════════════════════════");
        log = sb.ToString();
        return true;
    }

    // ================================================================
    //  MIND FOG — PHB p.253
    //  Enchantment (Compulsion) [Mind-Affecting]. 20-ft-radius spread.
    //  -10 competence penalty on Wis checks and Will saves.
    //  Will negates. SR: Yes. Fog: 30 min. Debuff persists 2d6 rds after.
    // ================================================================

    private bool TryResolveMindFogSpell(
        CharacterController caster,
        SpellData spell,
        List<CharacterController> targets,
        HashSet<Vector2Int> aoeCells,
        out string log)
    {
        log = string.Empty;
        if (caster == null || caster.Stats == null || spell == null)
            return false;
        if (!string.Equals(spell.SpellId, SpellNames.MIND_FOG, StringComparison.Ordinal))
            return false;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int saveDc = GetSpellSaveDC(caster, spell);
        int fogDurationRounds = 300; // 30 minutes = 300 rounds

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"🌫 {PartyLog.Who(caster)} casts Mind Fog!");
        sb.AppendLine($"  School: Enchantment [Mind-Affecting] | Level: 5 | 20-ft radius");
        sb.AppendLine($"  Effect: -10 penalty on Wis checks and Will saves");
        sb.AppendLine($"  Will DC {saveDc} negates | SR: Yes | Fog duration: 30 min");
        sb.AppendLine();

        if (targets == null || targets.Count == 0)
        {
            sb.AppendLine($"  No targets in area.");
        }
        else
        {
            foreach (CharacterController target in targets)
            {
                if (target == null || target.Stats == null || target.Stats.IsDead) continue;
                sb.AppendLine($"  --- {PartyLog.Who(target)} ---");

                if (SpellUtilities.IsImmuneToMindAffecting(target))
                {
                    sb.AppendLine($"  {PartyLog.Unaffected(target, "Immune to mind-affecting effects")}!");
                    sb.AppendLine();
                    continue;
                }

                // SR check + Will save
                var srResult = SpellSaveResolver.RollSpellResistance(caster, target, casterLevel);
                srResult.AppendToLog(sb);
                if (!srResult.Overcame) { sb.AppendLine(); continue; }

                var saveResult = RollSpellSave(caster, target, spell, SaveType.Will, saveDc);
                saveResult.AppendToLog(sb, "SAVED (negated)", "FAILED");
                if (saveResult.Saved) { sb.AppendLine(); continue; }

                // Apply Frightened as mechanical proxy for -10 Will save penalty
                if (_conditionService != null)
                {
                    _conditionService.ApplyCondition(
                        target,
                        CombatConditionType.Frightened,
                        fogDurationRounds,
                        source: caster,
                        sourceNameOverride: spell.Name,
                        sourceCategory: "Spell",
                        sourceId: spell.SpellId);
                }
                else
                {
                    target.ApplyCondition(CombatConditionType.Frightened, fogDurationRounds, caster.Stats.CharacterName);
                }

                sb.AppendLine($"  🌫 {PartyLog.Who(target)}'s mind is fogged! -10 Wis checks and Will saves!");
                sb.AppendLine();
            }
        }

        sb.Append("═══════════════════════════════════");
        log = sb.ToString();
        return true;
    }

    // ================================================================
    //  MASS SUGGESTION — PHB p.285
    //  Enchantment (Compulsion) [Mind-Affecting, Language-Dependent].
    //  One subject/CL within 30 ft of each other.
    //  Will negates. SR: Yes. Duration: 1 hour/level.
    // ================================================================

    private bool TryResolveMassSuggestionSpell(
        CharacterController caster,
        SpellData spell,
        List<CharacterController> targets,
        HashSet<Vector2Int> aoeCells,
        out string log)
    {
        log = string.Empty;
        if (caster == null || caster.Stats == null || spell == null)
            return false;
        if (!string.Equals(spell.SpellId, SpellNames.MASS_SUGGESTION, StringComparison.Ordinal))
            return false;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int maxTargets = casterLevel;
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        int saveDc = GetSpellSaveDC(caster, spell);

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"💬 {PartyLog.Who(caster)} casts Mass Suggestion!");
        sb.AppendLine($"  School: Enchantment [Mind-Affecting] | Level: 6 | Up to {maxTargets} targets");
        sb.AppendLine($"  Duration: {durationRounds} rounds | Will DC {saveDc} negates | SR: Yes");
        sb.AppendLine();

        if (targets == null || targets.Count == 0)
        {
            sb.AppendLine($"  No targets.");
        }
        else
        {
            int affected = 0;
            foreach (CharacterController target in targets)
            {
                if (target == null || target.Stats == null || target.Stats.IsDead) continue;
                if (affected >= maxTargets) break;

                sb.AppendLine($"  --- {PartyLog.Who(target)} ---");

                if (SpellUtilities.IsImmuneToMindAffecting(target))
                {
                    sb.AppendLine($"  {PartyLog.Unaffected(target, "Immune to mind-affecting")}!");
                    sb.AppendLine();
                    continue;
                }

                // Language-dependent (PHB p.174; batch 16 step 8c, SPL-334): no effect on a creature that cannot
                // understand the caster; no spell resistance or save is rolled.
                string languageProblem = LanguageDependentRules.SpellProblem(spell, caster, target);
                if (languageProblem != null)
                {
                    sb.AppendLine($"  {PartyLog.Who(target)} {languageProblem}: no effect.");
                    sb.AppendLine();
                    continue;
                }

                // SR check + Will save
                var srResult = SpellSaveResolver.RollSpellResistance(caster, target, casterLevel);
                srResult.AppendToLog(sb);
                if (!srResult.Overcame) { sb.AppendLine(); continue; }

                var saveResult = RollSpellSave(caster, target, spell, SaveType.Will, saveDc);
                saveResult.AppendToLog(sb, "SAVED (negated)", "FAILED");

                if (!saveResult.Saved)
                {
                    affected++;
                    if (_conditionService != null)
                    {
                        _conditionService.ApplyCondition(
                            target,
                            CombatConditionType.Charmed,
                            durationRounds,
                            source: caster,
                            sourceNameOverride: spell.Name,
                            sourceCategory: "Spell",
                            sourceId: spell.SpellId);
                    }
                    else
                    {
                        target.ApplyCondition(CombatConditionType.Charmed, durationRounds, caster.Stats.CharacterName);
                    }
                    sb.AppendLine($"  💬 {PartyLog.Who(target)} is compelled by Mass Suggestion for {durationRounds} rounds!");
                }
                sb.AppendLine();
            }
            sb.AppendLine($"  Total affected: {affected}");
        }

        sb.Append("═══════════════════════════════════");
        log = sb.ToString();
        return true;
    }

    // ================================================================
    //  INSECT PLAGUE — PHB p.244-245 (Conjuration (Summoning); Saving Throw
    //  None, SR No). Summons one locust swarm (MM p.239) per three caster
    //  levels, at most six, in one contiguous group that may share other
    //  creatures' squares; the swarms stay put for 1 min./level and attack
    //  any creature in their squares (batch 15 step 18, R16, SPL-136).
    // ================================================================

    /// <summary>
    /// Insect Plague (PHB p.244-245; batch 15 step 18, R16, SPL-136), the area handler of every cast of it, PC or NPC:
    /// summons <see cref="InsectPlagueRules.SwarmCount"/> real locust swarms (MM p.239) on the squares
    /// <see cref="InsectPlagueRules.SwarmSquares"/> gives from the aimed square (the aim's one square: the spell is a
    /// one-square placement, the first swarm's square), each within the spell's range and the caster's line of effect at
    /// the cast's caster level (<see cref="SummonPlacementRefusal"/>; a swarm may share a creature's square, MM p.315).
    /// Each swarm is spawned as a summon spell's creature (<see cref="SpawnSummonedCreature"/>: the caster's side, its
    /// Augment Summoning as Summon Swarm's swarm takes it), uncontrolled (<c>IndiscriminateSwarmAI</c>: it attacks any
    /// creature in its square, friend or foe), joins the initiative after the caster and lasts 1 min./level (the summon
    /// tracker). On its turn it stays where it is (<see cref="InsectPlagueRules.IsStationarySwarmSpell"/>) and deals its
    /// swarm damage and distraction to the creatures in its square (AIService.ApplySwarmDamageToOccupants, MM p.316), so a
    /// creature that stays in a swarm is attacked every round and one that leaves is not pursued. The spell itself deals
    /// no damage. Delegated RAW reading 2026-11-30 (RULES_COVERAGE 4.1, R16): the swarms act on their own turns right
    /// after the caster, as every summoned creature does, and the caster's Augment Summoning applies to them (PHB p.89:
    /// any summon spell; Insect Plague is Conjuration (Summoning)). Before batch 15 step 18 the handler dealt one 2d6 and one distraction save to each creature in a 40-ft.
    /// burst at casting and created no swarm (SPL-136). The swarms' arrangement beyond the first square is fixed
    /// (SPL-353).
    /// </summary>
    private bool TryResolveInsectPlagueSpell(SpellCastRequest req, out string log)
    {
        log = string.Empty;
        CharacterController caster = req != null ? req.Caster : null;
        SpellData spell = req != null ? req.Spell : null;
        if (caster == null || caster.Stats == null || spell == null)
            return false;
        if (!string.Equals(spell.SpellId, SpellNames.INSECT_PLAGUE, StringComparison.Ordinal))
            return false;

        int casterLevel = CasterLevelRules.For(req);
        int numSwarms = InsectPlagueRules.SwarmCount(casterLevel);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        int rangeSquares = Mathf.Max(1, CasterLevelRules.RangeSquares(req));

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"🦗 {PartyLog.Who(caster)} casts Insect Plague!");
        sb.AppendLine($"  School: Conjuration (Summoning) | Level: {spell.SpellLevel} | Caster level {casterLevel}: {numSwarms} locust swarm(s)");
        sb.AppendLine($"  Duration: {durationRounds} rounds | The swarms stay where they appear and attack any creature in their squares");

        Vector2Int? aimed = null;
        if (req.Aim != null && req.Aim.Cells != null)
        {
            foreach (Vector2Int cell in req.Aim.Cells)
            {
                aimed = cell;
                break;
            }
        }

        List<Vector2Int> squares = aimed.HasValue
            ? InsectPlagueRules.SwarmSquares(aimed.Value, numSwarms,
                sq => CanHoldInsectPlagueSwarm(caster, sq, rangeSquares),
                sq => IsHeldByCasterSide(caster, sq))
            : new List<Vector2Int>();

        if (squares.Count == 0)
        {
            // The Legality stage refuses such an aim before the slot is spent (CheckSummonPlacementLegality); this is a
            // safety net for a square that changed between the legality test and the resolution.
            string why = aimed.HasValue
                ? DescribeSummonPlacementRefusal(InsectPlagueSquareRefusal(caster, aimed.Value, rangeSquares) ?? "summon-out-of-range")
                : "no square was aimed";
            sb.AppendLine($"  No swarm can appear there ({why}): the spell is spent.");
            sb.Append("═══════════════════════════════════");
            log = sb.ToString();
            return true;
        }

        NPCDefinition baseDef = NPCDatabase.Get(InsectPlagueRules.LocustSwarmNpcId);
        if (baseDef == null)
        {
            Debug.LogError($"[InsectPlague] Missing NPC definition '{InsectPlagueRules.LocustSwarmNpcId}'.");
            sb.AppendLine("  The locust swarm could not be summoned.");
            sb.Append("═══════════════════════════════════");
            log = sb.ToString();
            return true;
        }

        int placed = 0;
        for (int i = 0; i < squares.Count; i++)
        {
            var option = new SummonMonsterOption
            {
                DisplayName = squares.Count > 1 ? $"{baseDef.Name} {i + 1}" : baseDef.Name,
                NpcDefinitionId = InsectPlagueRules.LocustSwarmNpcId,
                TemplateId = null
            };
            CharacterController swarm = SpawnSummonedCreature(caster, squares[i], option);
            if (swarm == null)
                continue;

            ReplaceRuntimeAIProfile(swarm, CreateRuntimeAIProfile<IndiscriminateSwarmAI>());
            swarm.EnemyUseCoupDeGraceOverride = false;
            // Uncontrolled: it attacks any creature in its square, the caster's side included (PHB p.244).
            swarm.SetControllable(false);
            InsertIntoInitiative(swarm, caster);
            RegisterActiveSummon(swarm, caster, spell.SpellId, durationRoundsOverride: durationRounds);
            placed++;
            sb.AppendLine($"  🦗 {PartyLog.Who(swarm)} appears{PartyLog.Place(swarm, $" at ({squares[i].x}, {squares[i].y})")}{DescribeSwarmSquareOccupants(swarm, squares[i])}");
        }

        if (placed < numSwarms)
            sb.AppendLine($"  Only {placed} of {numSwarms} swarm(s) found a square in range and in line of effect.");
        UpdateAllStatsUI();

        sb.Append("═══════════════════════════════════");
        log = sb.ToString();
        return true;
    }

    /// <summary>
    /// Whether an Insect Plague swarm of <paramref name="caster"/> may appear on <paramref name="square"/>
    /// (<see cref="InsectPlagueSquareRefusal"/> is null).
    /// </summary>
    private bool CanHoldInsectPlagueSwarm(CharacterController caster, Vector2Int square, int rangeSquares)
        => InsectPlagueSquareRefusal(caster, square, rangeSquares) == null;

    /// <summary>
    /// Why an Insect Plague swarm of <paramref name="caster"/> may not appear on <paramref name="square"/>, or null: off the
    /// grid, beyond <paramref name="rangeSquares"/> or out of the caster's line of effect (<see cref="SummonPlacementRefusal"/>
    /// with no room test: a swarm may share a creature's square, MM p.315), or already a living swarm's square
    /// (<see cref="InsectPlagueRules.ReasonSquareHoldsSwarm"/>: the game puts one swarm on a square). The cast core's
    /// Legality stage tests the aimed square with it (CheckSummonPlacementLegality, for the PC's click and the AI's aim
    /// alike, before the slot is spent) and the handler every square it fills.
    /// </summary>
    internal string InsectPlagueSquareRefusal(CharacterController caster, Vector2Int square, int rangeSquares)
    {
        string reason = SummonPlacementRefusal(caster, square, rangeSquares, 0);
        if (reason != null)
            return reason;
        SquareCell cell = Grid != null ? Grid.GetCell(square) : null;
        if (cell == null)
            return "summon-out-of-range";
        IReadOnlyList<CharacterController> occupants = cell.Occupants;
        for (int i = 0; i < occupants.Count; i++)
        {
            CharacterController o = occupants[i];
            if (o != null && o.Stats != null && !o.Stats.IsDead && o.Stats.IsSwarm)
                return InsectPlagueRules.ReasonSquareHoldsSwarm;
        }
        return null;
    }

    /// <summary>Whether a living creature of <paramref name="caster"/>'s side (the caster or an ally) stands on <paramref name="square"/>.</summary>
    private bool IsHeldByCasterSide(CharacterController caster, Vector2Int square)
    {
        SquareCell cell = Grid != null ? Grid.GetCell(square) : null;
        if (cell == null)
            return false;
        IReadOnlyList<CharacterController> occupants = cell.Occupants;
        for (int i = 0; i < occupants.Count; i++)
        {
            CharacterController o = occupants[i];
            if (o == null || o.Stats == null || o.Stats.IsDead)
                continue;
            if (o == caster || TeamUtility.IsAlly(caster, o))
                return true;
        }
        return false;
    }

    /// <summary>The " on X, Y" note of the other creatures sharing a new swarm's square, or empty.</summary>
    private string DescribeSwarmSquareOccupants(CharacterController swarm, Vector2Int square)
    {
        SquareCell cell = Grid != null ? Grid.GetCell(square) : null;
        if (cell == null)
            return string.Empty;
        var names = new List<string>();
        IReadOnlyList<CharacterController> occupants = cell.Occupants;
        for (int i = 0; i < occupants.Count; i++)
        {
            CharacterController o = occupants[i];
            if (o != null && o != swarm && o.Stats != null && !o.Stats.IsDead)
                names.Add(o.Stats.CharacterName);
        }
        return names.Count > 0 ? " on " + string.Join(", ", names) : string.Empty;
    }

    // ================================================================
    //  WALL OF THORNS — PHB p.300
    //  Conjuration (Creation). A creature in the area when the wall
    //  appears is caught inside and takes slashing damage equal to 25
    //  minus its AC without Dexterity and dodge bonuses (none at 25 or
    //  more); a creature that moves through undergrowth unhindered
    //  (Woodland Stride; delegated RAW reading 2026-10-14, RULES_COVERAGE
    //  4.1) takes none. Duration: 10 min/level. Reachable
    //  since batch 11 step 23 (SPL-042); the wall's later rounds (moving
    //  through it, forcing a way out) and its other cubes are SPL-188.
    // ================================================================

    /// <summary>
    /// The slashing damage a wall of thorns deals a creature caught in it (PHB p.300): 25 minus its AC without Dexterity and
    /// dodge bonuses (<see cref="CharacterStats.ArmorClassWithoutDexAndDodge"/>), 0 at an AC of 25 or more; 0 for a creature
    /// with Woodland Stride, which passes through overgrown areas unhindered (PHB p.300, p.36, p.48). Delegated RAW reading
    /// 2026-10-14 (RULES_COVERAGE 4.1): Woodland Stride excepts magically manipulated thorns, but Wall of Thorns' own clause
    /// is the specific rule for this exact case, and the wall is conjured brush, not manipulated undergrowth.
    /// </summary>
    internal static int WallOfThornsDamage(CharacterStats stats)
    {
        if (stats == null || stats.HasWoodlandStride)
            return 0;
        return Mathf.Max(0, 25 - stats.ArmorClassWithoutDexAndDodge);
    }

    private bool TryResolveWallOfThornsSpell(
        CharacterController caster,
        SpellData spell,
        List<CharacterController> targets,
        HashSet<Vector2Int> aoeCells,
        out string log)
    {
        log = string.Empty;
        if (caster == null || caster.Stats == null || spell == null)
            return false;
        if (!string.Equals(spell.SpellId, SpellNames.WALL_OF_THORNS, StringComparison.Ordinal))
            return false;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"🌿 {PartyLog.Who(caster)} casts Wall of Thorns!");
        sb.AppendLine($"  School: Conjuration (Creation) | Level: 5 | Duration: {durationRounds} rounds");
        sb.AppendLine($"  Creatures caught in it take 25 - AC (without Dexterity and dodge bonuses) slashing damage.");
        sb.AppendLine();

        if (targets != null)
        {
            foreach (CharacterController target in targets)
            {
                if (target == null || target.Stats == null || target.Stats.IsDead) continue;

                int thornAc = target.Stats.ArmorClassWithoutDexAndDodge;
                int thornDmg = WallOfThornsDamage(target.Stats);
                if (thornDmg <= 0)
                {
                    // Woodland Stride passes through unhurt: delegated RAW reading 2026-10-14 (RULES_COVERAGE 4.1).
                    sb.AppendLine(target.Stats.HasWoodlandStride
                        ? $"  🌿 {PartyLog.Who(target)} moves through the thorns unhindered (Woodland Stride): no damage."
                        : $"  🌿 {PartyLog.Who(target)} is caught in the thorns{PartyLog.Ac(target, $", but its AC {thornAc} (without Dexterity and dodge) is 25 or more")}: no damage.");
                    sb.AppendLine();
                    continue;
                }

                int hpBefore = target.Stats.CurrentHP;
                DamageResolutionResult dealt = DealDamage(target, thornDmg, DamagePackets.Spell(spell.Name, DamageType.Slashing)); // slashing, PHB p.300
                int hpAfter = target.Stats.CurrentHP;

                sb.AppendLine($"  🌿 {PartyLog.Who(target)} caught in thorns!{PartyLog.Ac(target, $" 25 - AC({thornAc}, without Dexterity and dodge) =")} {thornDmg} slashing damage{DescribeMitigation(dealt)}.");
                sb.AppendLine("  " + PartyLog.HpChange(target, target.Stats.CharacterName, hpBefore, hpAfter));

                if (target.Stats.IsDead)
                    sb.AppendLine($"  💀 {PartyLog.Who(target)} has been slain!");
                sb.AppendLine();
            }
        }

        sb.Append("═══════════════════════════════════");
        log = sb.ToString();
        return true;
    }

    // ================================================================
    //  PERSISTENT IMAGE — PHB p.260
    //  Illusion (Figment). No concentration. 1 min/level (D).
    //  Will disbelief on interaction.
    // ================================================================

    private bool TryResolvePersistentImageSpell(
        CharacterController caster,
        SpellData spell,
        List<CharacterController> targets,
        HashSet<Vector2Int> aoeCells,
        out string log)
    {
        log = string.Empty;
        if (caster == null || caster.Stats == null || spell == null)
            return false;
        if (!string.Equals(spell.SpellId, SpellNames.PERSISTENT_IMAGE, StringComparison.Ordinal))
            return false;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"🎭 {PartyLog.Who(caster)} casts Persistent Image!");
        sb.AppendLine($"  School: Illusion (Figment) | Level: 5 | Range: Long");
        sb.AppendLine($"  Creates a visual, auditory, olfactory, and thermal illusion.");
        sb.AppendLine($"  No concentration required. Will disbelief on interaction.");
        sb.AppendLine($"  Duration: {durationRounds} rounds (Dismissible) | CL {casterLevel}");
        sb.Append("═══════════════════════════════════");

        log = sb.ToString();
        return true;
    }

    // ================================================================
    //  HOLD MONSTER — PHB p.241
    //  As Hold Person but affects ANY living creature.
    //  Single target. Will negates. SR: Yes. 1 round/level (D).
    // ================================================================

    private ActiveSpellEffect ApplyHoldMonsterEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellcastingComponent spellComp)
    {
        if (target == null || target.Stats == null || spell == null)
            return null;

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        int holdRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        string sourceName = spell.Name;

        if (_conditionService != null)
        {
            _conditionService.ApplyCondition(
                target, CombatConditionType.Paralyzed, holdRounds,
                source: caster, sourceNameOverride: sourceName,
                sourceCategory: "Spell", sourceId: spell.SpellId);
            _conditionService.ApplyCondition(
                target, CombatConditionType.Helpless, holdRounds,
                source: caster, sourceNameOverride: sourceName,
                sourceCategory: "Spell", sourceId: spell.SpellId);
        }
        else
        {
            string fallback = caster != null && caster.Stats != null ? caster.Stats.CharacterName : sourceName;
            target.ApplyCondition(CombatConditionType.Paralyzed, holdRounds, fallback);
            target.ApplyCondition(CombatConditionType.Helpless, holdRounds, fallback);
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("⛓", $"{PartyLog.Who(target)} is paralyzed by Hold Monster for {holdRounds} round(s)! (Will save each round with cumulative +2 to break free)"));
        Debug.Log($"[GameManager] Hold Monster: Paralyzed+Helpless on {target.Stats.CharacterName} for {holdRounds} rounds (CL {casterLevel})");
        return null;
    }

    // ================================================================
    //  CHARM MONSTER — PHB p.209
    //  As Charm Person but affects ANY living creature (no HD limit).
    //  Single target. Will negates. SR: Yes. 1 day/level.
    // ================================================================

    private ActiveSpellEffect ApplyCharmMonsterEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellcastingComponent spellComp)
    {
        if (target == null || target.Stats == null || spell == null)
            return null;

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        int charmRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        string sourceName = spell.Name;

        var charmData = new CharmedConditionData
        {
            Caster = caster,
            CasterName = caster != null && caster.Stats != null ? caster.Stats.CharacterName : sourceName,
            RemainingRounds = charmRounds,
            SourceSpellId = spell.SpellId,
            SourceEffectName = spell.Name
        };

        if (_conditionService != null)
        {
            _conditionService.ApplyCondition(
                target, CombatConditionType.Charmed, charmRounds,
                source: caster, data: charmData, sourceNameOverride: sourceName,
                sourceCategory: "Spell", sourceId: spell.SpellId);
        }
        else
        {
            string fallback = caster != null && caster.Stats != null ? caster.Stats.CharacterName : sourceName;
            target.ApplyCondition(CombatConditionType.Charmed, charmRounds, fallback);
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Buff("💞", $"{PartyLog.Who(target)} is charmed by {spell.Name} for {charmRounds} round(s)! (No HD/type limit)"));
        LogControlSuppressedByWard(target, spell);
        Debug.Log($"[GameManager] Charm Monster: Charmed on {target.Stats.CharacterName} for {charmRounds} rounds (CL {casterLevel})");
        return null;
    }

    // ================================================================
    //  GLOBE OF INVULNERABILITY — PHB p.236
    //  Abjuration. 10-ft-radius emanation. Blocks spells ≤ 4th level.
    //  1 round/level (D). Extends LesserGlobe with MaxBlockedSpellLevel = 4.
    //  The emanation lasts durationRounds, the caster's tracked effect's
    //  duration, and ends with that effect (ApplySpellBuff, SPL-037).
    // ================================================================

    private bool TryResolveGlobeOfInvulnerabilitySpell(
        CharacterController caster,
        SpellData spell,
        int durationRounds,
        out string log)
    {
        log = string.Empty;
        if (caster == null || caster.Stats == null || spell == null)
            return false;
        if (!string.Equals(spell.SpellId, SpellNames.GLOBE_OF_INVULNERABILITY, StringComparison.Ordinal))
            return false;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);

        // Create globe area effect (reusing Lesser Globe class with MaxBlockedSpellLevel = 4)
        var globeObj = new GameObject("GlobeOfInvulnerability");
        var globe = globeObj.AddComponent<LesserGlobeOfInvulnerabilityAreaEffect>();
        globe.MaxBlockedSpellLevel = 4;
        globe.EffectName = "Globe of Invulnerability";
        globe.SpellId = SpellNames.GLOBE_OF_INVULNERABILITY;
        globe.CasterLevel = casterLevel;
        globe.RoundsRemaining = durationRounds;
        globe.Caster = caster;
        globe.CenterPosition = LesserGlobeOfInvulnerabilityAreaEffect.CasterCenter(caster); // the caster's space on the grid when cast (grouped AI turns step 4); immobile after that (PHB p.236, SPL-335)
        globe.Vertical = LesserGlobeOfInvulnerabilityAreaEffect.SphereAround(caster, 2); // a 10-ft. sphere at the caster's height (batch 16 step 5 review)

        if (AreaEffectManager.HasInstance)
            AreaEffectManager.Instance.RegisterAreaEffect(globe);

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"🔮 {PartyLog.Who(caster)} casts Globe of Invulnerability!");
        sb.AppendLine($"  School: Abjuration | Level: 6 | 10-ft radius emanation");
        sb.AppendLine($"  Blocks all spell effects of 4th level or lower");
        sb.AppendLine($"  Duration: {durationRounds} rounds (Dismissible) | CL {casterLevel}");
        sb.Append("═══════════════════════════════════");

        log = sb.ToString();
        return true;
    }

    // ================================================================
    //  CONTINUAL FLAME — PHB p.213
    //  Evocation [Light]. Permanent magical light on touched object.
    //  Utility — applies a light marker status effect.
    // ================================================================

    internal ActiveSpellEffect ApplyContinualFlameEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellcastingComponent spellComp)
    {
        CharacterController recipient = target ?? caster;
        if (recipient == null || recipient.Stats == null || spell == null)
            return null;

        StatusEffectManager statusMgr = recipient.StatusEffectManager;
        if (statusMgr == null)
            statusMgr = recipient.gameObject.AddComponent<StatusEffectManager>();
        statusMgr.Init(recipient.Stats);

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        // Clr 3, Sor/Wiz 2 (PHB p.213): the level the cast has on its class's list decides whether it shines in a magical
        // darkness (LightAgainstDarkness). An item's counts as the listed one.
        SpellCastRequest open = OpenCastRequestFor(caster, spell);
        int castSpellLevel = open != null && (open.Source == null || !open.Source.IsItem) ? GetEntangledCastingSpellLevel(caster, spell, open.Metamagic) : 0;

        ActiveSpellEffect effect = statusMgr.AddEffect(
            spell,
            caster != null && caster.Stats != null ? caster.Stats.CharacterName : spell.Name,
            casterLevel, castSpellLevel: castSpellLevel);

        string casterName = caster != null && caster.Stats != null ? caster.Stats.CharacterName : "Caster";
        // The 50 gp ruby dust is tested at the cast core's Legality stage and spent with the slot, which logs it
        // (SpellComponentRules; batch 11 step 17).
        CombatUI?.ShowCombatLog(CombatLogHelper.Buff("🔥", $"{PartyLog.Who(caster, casterName)} casts Continual Flame! A permanent, heatless flame springs forth."));
        Debug.Log($"[GameManager] Continual Flame: permanent light effect applied (CL {casterLevel})");

        return effect;
    }

    // ================================================================
    //  LEVITATE — PHB p.248
    //  Transmutation. Vertical movement buff. 1 min/level (D).
    // ================================================================

    private ActiveSpellEffect ApplyLevitateEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellcastingComponent spellComp)
    {
        CharacterController recipient = target ?? caster;
        if (recipient == null || recipient.Stats == null || spell == null)
            return null;

        StatusEffectManager statusMgr = recipient.StatusEffectManager;
        if (statusMgr == null)
            statusMgr = recipient.gameObject.AddComponent<StatusEffectManager>();
        statusMgr.Init(recipient.Stats);

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);

        ActiveSpellEffect effect = statusMgr.AddEffect(
            spell,
            caster != null && caster.Stats != null ? caster.Stats.CharacterName : spell.Name,
            casterLevel);

        if (effect != null)
        {
            SpellcastingComponent recipientSpellComp = recipient.Spellcasting;
            if (recipientSpellComp != null)
                recipientSpellComp.ActiveBuffs[spell.SpellId] = effect.RemainingRounds;
        }

        string casterName = caster != null && caster.Stats != null ? caster.Stats.CharacterName : "Caster";
        bool selfCast = recipient == caster;
        string castLine = selfCast
            ? $"<color=#88CCFF>🪶 {casterName} casts Levitate on self!</color>"
            : $"<color=#88CCFF>🪶 {casterName} casts Levitate on {recipient.Stats.CharacterName}!</color>";

        CombatUI?.ShowCombatLog(castLine);
        CombatUI?.ShowCombatLog(CombatLogHelper.PaleBlue("", $"   Vertical movement 20 ft/round. Duration: {durationRounds} rounds (CL {casterLevel})"));

        return effect;
    }

    // ================================================================
    //  SHRINK ITEM — PHB p.279
    //  Transmutation. Utility — shrinks one nonmagical item.
    //  In combat, just log the effect.
    // ================================================================

    private ActiveSpellEffect ApplyShrinkItemEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellcastingComponent spellComp)
    {
        if (caster == null || caster.Stats == null || spell == null)
            return null;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"📦 {PartyLog.Who(caster)} casts Shrink Item! An item is reduced to 1/16 its normal size. Duration: {casterLevel} day(s)."));
        Debug.Log($"[GameManager] Shrink Item cast (CL {casterLevel}, duration {casterLevel} days)");

        return null;
    }

    // ================================================================
    //  BARKSKIN — PHB p.203 (printed)
    //  Transmutation. +2 enhancement bonus to natural armor, +1 per three
    //  caster levels above 3rd (max +5 at CL 12). 10 min/level. It stacks
    //  with the creature's natural armor but not with other enhancement
    //  bonuses to natural armor (an amulet of natural armor): the higher
    //  applies (CharacterStats.SpellNaturalArmorEnhancementBonus, SPL-037).
    // ================================================================

    /// <summary>Barkskin's enhancement bonus to natural armor at a caster level (PHB p.203): +2, +3 at 6, +4 at 9, +5 at 12+.</summary>
    public static int BarkskinNaturalArmorBonus(int casterLevel)
    {
        if (casterLevel >= 12) return 5;
        if (casterLevel >= 9) return 4;
        if (casterLevel >= 6) return 3;
        return 2;
    }

    private ActiveSpellEffect ApplyBarkskinEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellcastingComponent spellComp)
    {
        CharacterController recipient = target ?? caster;
        if (recipient == null || recipient.Stats == null || spell == null)
            return null;

        StatusEffectManager statusMgr = recipient.StatusEffectManager;
        if (statusMgr == null)
            statusMgr = recipient.gameObject.AddComponent<StatusEffectManager>();
        statusMgr.Init(recipient.Stats);

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);

        // StatusEffectManager.AddEffect scales the bonus by the effect's caster level (the same rule for staffs, scrolls
        // and potions), applies it as an enhancement bonus to natural armor and removes it when the spell ends.
        ActiveSpellEffect effect = statusMgr.AddEffect(
            spell,
            caster != null && caster.Stats != null ? caster.Stats.CharacterName : spell.Name,
            casterLevel);
        int natArmorBonus = effect != null ? effect.AppliedNaturalArmorEnhancementBonus : BarkskinNaturalArmorBonus(casterLevel);

        int durationRounds = effect != null ? effect.RemainingRounds : SpellCastingHelper.CalculateDuration(spell, casterLevel);
        if (effect != null)
        {
            SpellcastingComponent recipientSpellComp = recipient.Spellcasting;
            if (recipientSpellComp != null)
                recipientSpellComp.ActiveBuffs[spell.SpellId] = durationRounds;
        }

        string casterName = caster != null && caster.Stats != null ? caster.Stats.CharacterName : "Caster";
        string amuletNote = effect != null && recipient.Stats.WondrousNaturalArmorBonus >= natArmorBonus
            ? $" (no AC gain: an amulet's +{recipient.Stats.WondrousNaturalArmorBonus} natural armor enhancement is as high)"
            : "";
        CombatUI?.ShowCombatLog(CombatLogHelper.Success("", $"🌿 {PartyLog.Who(caster, casterName)} casts Barkskin on {PartyLog.Who(recipient)}! {PartyLog.Ac(recipient, $"+{natArmorBonus} ")}enhancement to natural armor for {durationRounds} rounds (CL {casterLevel}){PartyLog.Ac(recipient, amuletNote)}"));

        UpdateAllStatsUI();
        return effect;
    }

    // ================================================================
    //  PASSWALL — PHB p.259
    //  Transmutation. Creates passage through walls. Utility.
    // ================================================================

    private ActiveSpellEffect ApplyPasswallEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellcastingComponent spellComp)
    {
        if (caster == null || caster.Stats == null || spell == null)
            return null;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        int depthFt = 10 + (Mathf.Max(0, (casterLevel - 9)) / 3) * 5;

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"🚪 {PartyLog.Who(caster)} casts Passwall! A passage (5 ft × 8 ft × {depthFt} ft deep) opens through the wall. Duration: {durationRounds} rounds."));
        Debug.Log($"[GameManager] Passwall cast (CL {casterLevel}, depth {depthFt} ft, duration {durationRounds} rounds)");

        return null;
    }

    // ================================================================
    //  TELEKINESIS — PHB p.292 (printed), combat maneuver version
    //  Transmutation. Sor/Wiz 5. Once per round the caster may bull rush,
    //  disarm, grapple or trip with telekinetic force. The attempt is
    //  resolved as normal, except that it provokes no attacks of opportunity,
    //  the caster's Intelligence (wizard) or Charisma (sorcerer) modifier
    //  replaces Strength, and a failed attempt allows no reactive attempt.
    //  No save; spell resistance applies normally.
    //
    //  Implemented (SPL-037): the first round's bull rush, an opposed check
    //  (PHB p.154): d20 + key ability modifier + the caster's special size
    //  modifier against the defender's Strength check (Strength, special size,
    //  +4 stability). A win pushes the defender 5 ft straight away from the
    //  caster; the caster does not move with it, so it earns no extra 5 ft
    //  (owner interpretation 2026-10-11, SPL-037: PHB p.154's extra push needs
    //  the bull rusher to move with the defender, and PHB p.292 is silent).
    //  Not implemented: the later rounds (concentration), disarm, grapple,
    //  trip, sustained force and violent thrust (SPL-130).
    // ================================================================

    /// <summary>Dice context of the caster's telekinetic bull rush roll (scenario dice forcing).</summary>
    public const string TelekinesisBullRushContext = "Telekinesis bull rush";

    private ActiveSpellEffect ApplyTelekinesisEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellcastingComponent spellComp,
        SpellResult castResult = null)
    {
        if (target == null || target.Stats == null || spell == null || caster == null || caster.Stats == null)
            return null;

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        string casterName = caster.Stats.CharacterName;
        string targetName = target.Stats.CharacterName;

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"🫳 {PartyLog.Who(caster, casterName)} casts Telekinesis (combat maneuver: bull rush)!");
        sb.AppendLine($"  School: Transmutation | Level: 5 | No save | SR: Yes | No attacks of opportunity");
        sb.AppendLine($"  Target: {PartyLog.Who(target, targetName)}");

        // The landed cast already checked spell resistance (SpellCaster.Cast); roll it only without one (harness).
        if (castResult == null)
        {
            var srResult = SpellSaveResolver.RollSpellResistance(caster, target, casterLevel);
            srResult.AppendToLog(sb);
            if (!srResult.Overcame)
            {
                sb.AppendLine($"  ✦ {PartyLog.Who(target, targetName)} resists (Spell Resistance)!");
                sb.Append("═══════════════════════════════════");
                CombatUI?.ShowCombatLog(sb.ToString());
                return null;
            }
        }

        // Bull rush as normal (PHB p.154): the defender may be at most one size category larger than the bull rusher.
        if ((int)target.GetCurrentSizeCategory() - (int)caster.GetCurrentSizeCategory() > 1)
        {
            sb.AppendLine($"  ✘ {PartyLog.Who(target, targetName)} is more than one size category larger than {PartyLog.Who(caster, casterName)}: no bull rush.");
            sb.Append("═══════════════════════════════════");
            CombatUI?.ShowCombatLog(sb.ToString());
            return null;
        }

        string castingClass = SpellSaveDCRules.ResolveCastingClass(caster.Stats, spell);
        int abilityMod = SpellSaveDCRules.GetKeyAbilityModifier(caster.Stats, castingClass, out string abilityName);
        int sizeMod = caster.GetSpecialSizeModifier();
        int attackMod = abilityMod + sizeMod;
        int attackRoll = DiceService.D20(TelekinesisBullRushContext);
        int attackTotal = attackRoll + attackMod;
        sb.AppendLine($"  Telekinetic bull rush: {PartyLog.Bonus(caster, $"d20({attackRoll}) + {abilityName}({abilityMod:+#;-#;+0}) + size({sizeMod:+#;-#;+0}) = ")}{attackTotal}");

        BullRushCheckResult defense = target.RollBullRushDefenderCheck();
        int defenseMod = defense.Total - defense.BaseRoll;
        sb.AppendLine($"  {PartyLog.Who(target, targetName)} resists: " + PartyLog.Bonus(target, $"d20({defense.BaseRoll}) + STR({defense.StrengthModifier:+#;-#;+0}) + size({defense.SizeModifier:+#;-#;+0})"
            + (defense.StabilityBonus != 0 ? $" + stability({defense.StabilityBonus:+#;-#;+0})" : "")
            + (defense.MiscModifier != 0 ? $" + other({defense.MiscModifier:+#;-#;+0})" : "")
            + " = ") + defense.Total);

        bool success = CharacterController.DoesAttackerWinOpposedCheck(attackTotal, attackMod, defense.Total, defenseMod);
        if (success)
            sb.AppendLine($"  ✦ SUCCESS! The telekinetic force shoves {PartyLog.Who(target, targetName)} 5 ft away from {PartyLog.Who(caster, casterName)}.");
        else
            sb.AppendLine($"  ✘ FAILED! {PartyLog.Who(target, targetName)} holds its ground (no reactive attempt).");

        sb.Append("═══════════════════════════════════");
        CombatUI?.ShowCombatLog(sb.ToString());

        // The caster stays where it is, so the push is the base 5 ft (one square); owner interpretation 2026-10-11 (SPL-037).
        if (success)
            TryPushTargetAway(caster, target, 1, allowAttackerFollow: false);

        UpdateAllStatsUI();
        return null;
    }
}
