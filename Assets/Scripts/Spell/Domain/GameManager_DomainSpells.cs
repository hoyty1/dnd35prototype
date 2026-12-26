// ============================================================================
// GameManager_DomainSpells.cs — Domain spell resolution methods.
//
// Part of the GameManager partial class.
// D&D 3.5e PHB rules.
//
// Spells implemented here:
//   • Hold Animal (Animal 2)       — Paralysis, creature-type-gated Hold Person
//   • Calm Animals (Animal 1)      — HD-budget pacification of animals
//   • Calm Emotions (Law 2)        — AoE suppression of morale/emotion effects
//   • Produce Flame (Fire 2)       — 1d6+CL/2 fire ranged touch attack
//   • Heat Metal (Sun 2)           — Escalating fire over 7 rounds
//   • Dominate Animal (Animal 3)   — Mind-control one animal
//   • Command Plants (Plant 4)     — Mind-control plant creatures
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
    //  HOLD ANIMAL — PHB p.241
    //  Identical to Hold Person, but only works on Animal creature type.
    //  Duration: 1 round/level. Will negates. New save each round.
    // ================================================================

    /// <summary>
    /// Resolves Hold Animal: paralyze one animal. Uses Hold Person mechanics
    /// but checks for Animal creature type first.
    /// </summary>
    private bool TryResolveHoldAnimalSpellEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellResult result)
    {
        if (spell == null || !string.Equals(spell.SpellId, SpellNames.HOLD_ANIMAL, StringComparison.Ordinal))
            return false;

        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveHoldAnimalSpellEffect));

        if (target == null || target.Stats == null)
            return true;

        // Must be an Animal creature type (PHB p.238)
        if (!SpellTargetingService.IsAnimal(target))
        {
            string casterName = caster?.Stats?.CharacterName ?? "Caster";
            CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("⛓", $"{casterName} casts Hold Animal on {target.Stats.CharacterName} — no effect (not an animal, creature type: {SpellTargetingService.GetCreatureType(target)})!"));
            return true;
        }

        // Apply Hold Person–style paralysis
        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        int holdRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        string sourceName = spell.Name;

        if (_conditionService != null)
        {
            _conditionService.ApplyCondition(
                target,
                CombatConditionType.Paralyzed,
                holdRounds,
                source: caster,
                sourceNameOverride: sourceName,
                sourceCategory: "Spell",
                sourceId: spell.SpellId);

            _conditionService.ApplyCondition(
                target,
                CombatConditionType.Helpless,
                holdRounds,
                source: caster,
                sourceNameOverride: sourceName,
                sourceCategory: "Spell",
                sourceId: spell.SpellId);
        }
        else
        {
            string fallbackSource = caster?.Stats?.CharacterName ?? sourceName;
            target.ApplyCondition(CombatConditionType.Paralyzed, holdRounds, fallbackSource);
            target.ApplyCondition(CombatConditionType.Helpless, holdRounds, fallbackSource);
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("⛓", $"{target.Stats.CharacterName} is paralyzed by Hold Animal for {holdRounds} round(s)! (Will save each round with cumulative +2 to break free)"));
        Debug.Log($"[GameManager] Hold Animal applied Paralyzed+Helpless to {target.Stats.CharacterName} for {holdRounds} rounds (CL {casterLevel})");
        return true;
    }

    // ================================================================
    //  CALM ANIMALS — PHB p.207
    //  AoE: Calms 2d4+CL HD of animals. Will negates. Breaks on threat.
    // ================================================================

    /// <summary>
    /// Resolves Calm Animals AoE: calms 2d4+CL HD of animals in the area (the hostile animals in a 15-ft.-radius burst at
    /// Close range, a delegated RAW reading 2026-10-14 of "animals within 30 ft. of each other", PHB p.207; reachable since
    /// batch 11 step 23, SPL-042). The 2d4 + caster level Hit Dice cap which animals are the spell's subjects, chosen in
    /// the aim's order before any roll, so an animal that resists or saves still uses its Hit Dice (delegated RAW reading
    /// 2026-10-14, RULES_COVERAGE 4.1: PHB p.207 makes Calm Animals a Targets spell whose subjects are the animals "you can
    /// affect" within that total). Each subject rolls the caster's spell resistance check (PHB p.207: SR yes) and a Will
    /// save. Calmed animals won't attack. Who may save, the same-kind rule and the threat that breaks the calm are SPL-187.
    /// </summary>
    private bool TryResolveCalmAnimalsSpell(
        CharacterController caster,
        SpellData spell,
        List<CharacterController> targets,
        HashSet<Vector2Int> aoeCells,
        out string log)
    {
        log = string.Empty;
        if (spell == null || !string.Equals(spell.SpellId, SpellNames.CALM_ANIMALS, StringComparison.Ordinal))
            return false;

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        int saveDc = GetSpellSaveDC(caster, spell);

        // Roll 2d4 + caster level for HD budget, a variable effect the cast's Empower and Maximize change (PHB p.93, p.97;
        // the whole 2d4 + caster level is the result, as PHB p.93 multiplies a magic missile's 1d4+1; batch 11 step 19)
        int hdBudget = SpellDiceRules.RollFor(spell, CustomSpellDice.CalmAnimalsHitDice(casterLevel));

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"🐾 {caster?.Stats?.CharacterName ?? "Caster"} casts Calm Animals!");
        sb.AppendLine($"  HD Budget: 2d4+{casterLevel} = {hdBudget} HD");
        sb.AppendLine($"  Will DC {saveDc} | SR: Yes");
        sb.AppendLine();

        // Filter to animals only
        List<CharacterController> animalTargets = new List<CharacterController>();
        if (targets != null)
        {
            foreach (var t in targets)
            {
                if (t == null || t.Stats == null || t.Stats.IsDead) continue;
                if (SpellTargetingService.IsAnimal(t))
                    animalTargets.Add(t);
            }
        }

        if (animalTargets.Count == 0)
        {
            sb.AppendLine("  No animals in area — spell has no effect.");
            sb.Append("═══════════════════════════════════");
            log = sb.ToString();
            return true;
        }

        int hdSpent = 0;
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);

        foreach (var target in animalTargets)
        {
            int targetHD = target.Stats.GetHitDice();
            if (hdSpent + targetHD > hdBudget)
            {
                sb.AppendLine($"  {target.Stats.CharacterName}{PartyLog.Hd(target, $" ({targetHD} HD)")} — skipped (insufficient HD budget{PartyLog.Hd(null, $" remaining: {hdBudget - hdSpent}")})");
                continue;
            }
            // The animal is one of the subjects: its Hit Dice count against the total whether or not it resists or saves
            // (delegated RAW reading 2026-10-14, RULES_COVERAGE 4.1; review of batch 11 step 23).
            hdSpent += targetHD;

            // Spell resistance (PHB p.207: Spell Resistance: Yes; batch 11 step 23): a resisting animal is not calmed.
            SRResult sr = SpellSaveResolver.RollSpellResistance(caster, target, casterLevel);
            sr.AppendToLog(sb);
            if (!sr.Overcame)
            {
                sb.AppendLine($"  {target.Stats.CharacterName} resists Calm Animals via Spell Resistance.");
                sb.AppendLine();
                continue;
            }

            // Will save: the spell save (RollSpellSave: the voluntary save, PHB p.177, and the spell-and-caster bonuses, SPL-018)
            SaveResult will = RollSpellSave(caster, target, spell, SaveType.Will, saveDc);
            bool savePassed = will.Saved;

            sb.AppendLine(will.Forgone
                ? $"  {target.Stats.CharacterName}{PartyLog.Hd(target, $" ({targetHD} HD)")}: gives up its Will save (PHB p.177) → FAILED"
                : $"  {target.Stats.CharacterName}{PartyLog.Hd(target, $" ({targetHD} HD)")}: Will{PartyLog.Save(target, $"d20({will.Roll})+{will.Modifier}=", will.Total, will.NaturalSuffix)} vs DC {saveDc} → {(savePassed ? "SAVED" : "FAILED")}");

            if (!savePassed)
            {
                // Apply calmed condition — target won't attack
                if (_conditionService != null)
                {
                    _conditionService.ApplyCondition(
                        target,
                        CombatConditionType.Fascinated,
                        durationRounds,
                        source: caster,
                        sourceNameOverride: spell.Name,
                        sourceCategory: "Spell",
                        sourceId: spell.SpellId);
                }
                else
                {
                    target.ApplyCondition(CombatConditionType.Fascinated, durationRounds, caster?.Stats?.CharacterName ?? "Calm Animals");
                }

                sb.AppendLine($"    🐾 {target.Stats.CharacterName} is calmed for {durationRounds} rounds!{PartyLog.Hd(null, $" (HD spent: {hdSpent}/{hdBudget})")}");
            }
            sb.AppendLine();
        }

        sb.Append("═══════════════════════════════════");
        log = sb.ToString();
        return true;
    }

    // ================================================================
    //  CALM EMOTIONS — PHB p.207
    //  AoE: Suppresses morale bonuses, rage, fear, confusion.
    //  Duration: Concentration + 1 round/level. Will negates.
    // ================================================================

    /// <summary>
    /// Resolves Calm Emotions AoE: suppresses morale bonuses, rage, fear, and
    /// confusion effects on all creatures in 20-ft radius.
    /// </summary>
    private bool TryResolveCalmEmotionsSpell(
        CharacterController caster,
        SpellData spell,
        List<CharacterController> targets,
        HashSet<Vector2Int> aoeCells,
        out string log)
    {
        log = string.Empty;
        if (spell == null || !string.Equals(spell.SpellId, SpellNames.CALM_EMOTIONS, StringComparison.Ordinal))
            return false;

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        int saveDc = GetSpellSaveDC(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"☮ {caster?.Stats?.CharacterName ?? "Caster"} casts Calm Emotions!");
        sb.AppendLine($"  Area: 20-ft radius | Will DC {saveDc} | Duration: {durationRounds} rounds (concentration)");
        sb.AppendLine();

        if (targets == null || targets.Count == 0)
        {
            sb.AppendLine("  No creatures in area.");
            sb.Append("═══════════════════════════════════");
            log = sb.ToString();
            return true;
        }

        foreach (var target in targets)
        {
            if (target == null || target.Stats == null || target.Stats.IsDead) continue;

            // Will save: the spell save (RollSpellSave: the voluntary save, PHB p.177, and the spell-and-caster bonuses, SPL-018)
            SaveResult will = RollSpellSave(caster, target, spell, SaveType.Will, saveDc);
            bool savePassed = will.Saved;

            sb.AppendLine(will.Forgone
                ? $"  {target.Stats.CharacterName}: gives up its Will save (PHB p.177) → FAILED"
                : $"  {target.Stats.CharacterName}: Will{PartyLog.Save(target, $"d20({will.Roll})+{will.Modifier}=", will.Total, will.NaturalSuffix)} vs DC {saveDc} → {(savePassed ? "SAVED" : "FAILED")}");

            if (!savePassed)
            {
                // Suppress rage effects
                if (target.Stats.SpellRageACPenalty != 0 || target.Stats.RageACPenalty != 0)
                {
                    target.Stats.SpellRageACPenalty = 0;
                    // RageACPenalty is computed from IsRaging state
                    sb.AppendLine($"    ☮ Rage suppressed on {target.Stats.CharacterName}!");
                }

                // Suppress fear (remove Frightened/Shaken)
                target.RemoveCondition(CombatConditionType.Frightened);
                target.RemoveCondition(CombatConditionType.Shaken);
                target.RemoveCondition(CombatConditionType.Panicked);

                // Apply Calm Emotions marker as Fascinated for tracking
                if (_conditionService != null)
                {
                    _conditionService.ApplyCondition(
                        target,
                        CombatConditionType.Fascinated,
                        durationRounds,
                        source: caster,
                        sourceNameOverride: spell.Name,
                        sourceCategory: "Spell",
                        sourceId: spell.SpellId);
                }
                else
                {
                    target.ApplyCondition(CombatConditionType.Fascinated, durationRounds, caster?.Stats?.CharacterName ?? "Calm Emotions");
                }

                sb.AppendLine($"    ☮ {target.Stats.CharacterName} is calmed: morale bonuses, rage, and fear suppressed for {durationRounds} rounds!");
            }
            sb.AppendLine();
        }

        sb.Append("═══════════════════════════════════");
        log = sb.ToString();
        return true;
    }

    // ================================================================
    //  PRODUCE FLAME — PHB p.265
    //  1d6 + min(CL,5) fire damage as ranged touch attack.
    //  Duration: 1 min/level but we resolve as single attack.
    // ================================================================

    /// <summary>
    /// Resolves Produce Flame: deals 1d6 + min(CL,5) fire damage via
    /// ranged touch attack to a single target.
    /// </summary>
    private bool TryResolveProduceFlameSpellEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellResult result)
    {
        if (spell == null || !string.Equals(spell.SpellId, SpellNames.PRODUCE_FLAME, StringComparison.Ordinal))
            return false;

        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveProduceFlameSpellEffect));

        if (target == null || target.Stats == null || caster == null || caster.Stats == null)
            return true;

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int bonusDamage = Mathf.Min(casterLevel, 5); // +1 per CL, max +5

        // Ranged touch attack: the one touch attack roll (TouchAttackRules; combat basics step 7, CMB-172, CMB-235): the
        // shared attack terms (typed bonuses, conditions, shooting into melee, the unseen caster captured before the cast
        // core's InvisibilityBreak stage...) against the one per-attacker touch AC (a prone target's +4 against a ranged
        // touch), then the concealment miss chance (PHB p.152).
        UnseenAttacker? unseen = CurrentCast != null ? CurrentCast.UnseenAttackerAtBreak : null;
        TouchAttackTerms touchTerms = TouchAttackRules.Attack(caster, caster.Stats, target, target.Stats, isRanged: true, unseen: unseen);
        int attackMod = touchTerms.Total;

        // Mirror Image (PHB p.254; decision D7 (2), batch 11 step 26): the flame's attack picks a figure; an image is rolled
        // against 10 + size + Dex and vanishes on a hit, and the caster takes nothing.
        // The images share the target's cover against the thrown flame (PHB p.151, p.254; CoverRules, combat basics step 10).
        if (MirrorImageRules.TryStrikeImageWithEffectAttack(caster, target, attackMod, SpellCaster.TouchAttackContext, $"{caster.Stats.CharacterName}'s Produce Flame", out string imageNote,
                CoverRules.AttackArmorClassBonus(caster, target, isRanged: true)))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Color($"🔥 {imageNote}", "B7A8FF"));
            UpdateAllStatsUI();
            return true;
        }

        int attackRoll = DiceRoller.D20();
        int attackTotal = attackRoll + attackMod;
        int targetTouchAC = TouchAttackRules.ArmorClass(target, target.Stats, caster, caster.Stats, isRanged: true, unseen).Total;
        bool hit = CombatCalculationService.IsHit(attackRoll, attackTotal, targetTouchAC);
        string concealment = string.Empty;
        if (hit && TouchAttackRules.MissesByConcealment(caster, target, true, out int missRoll, out int missChance, CurrentCast != null && CurrentCast.TargetBlinkRolled))
        {
            hit = false;
            concealment = TouchAttackRules.ConcealmentNote(missRoll, missChance);
        }
        else if (!hit && CurrentCast?.SquareAim != null)
        {
            DiceService.Percentile("Concealment miss chance"); // both dice, whatever the first shows (batch 17 step 8, R11)
        }
        // A miss at a foe the caster does not see is told by the cast's own result, as at an empty square (batch 17 step 9).
        if (!hit && CurrentCast?.SquareAim != null && result != null)
        {
            result.Success = false;
            result.RequiredAttackRoll = true;
            result.AttackHit = false;
            result.IsRangedTouch = true;
            result.AimedAt = CurrentCast.SquareAim.Where;
            UpdateAllStatsUI();
            return true;
        }

        string casterName = caster.Stats.CharacterName;
        var sb = new StringBuilder();
        sb.AppendLine($"<color=#FF6600>🔥 {casterName} hurls Produce Flame at {target.Stats.CharacterName}!</color>");
        sb.AppendLine($"<color=#FFCC66>  Ranged Touch: d20({attackRoll})+{attackMod}={attackTotal}{PartyLog.Ac(target, $" vs Touch AC {targetTouchAC}")} → {(hit ? "HIT" : string.IsNullOrEmpty(concealment) ? "MISS" : "HIT" + concealment)}</color>");

        if (hit)
        {
            NoticeRules.OnStruck(target, caster, ranged: true, this); // its own roll, which the cast core does not see
            int damage = SpellDiceRules.RollFor(spell, CustomSpellDice.ProduceFlame(casterLevel)); // 1d6 + min(CL,5), the cast's metamagic (batch 11 step 19)
            damage = Mathf.Max(1, damage);

            int hpBefore = target.Stats.CurrentHP;
            DamageResolutionResult dealt = DealDamage(target, damage, DamagePackets.Spell(spell.Name, DamageType.Fire, false, true));
            int hpAfter = target.Stats.CurrentHP;

            sb.AppendLine($"<color=#FF4444>  Fire Damage: 1d6+{bonusDamage} = {damage}{(dealt.FinalDamage != damage ? $" → {dealt.FinalDamage}{DescribeMitigation(dealt)}" : "")}</color>");
            sb.AppendLine($"<color=#FF4444>  {PartyLog.HpChange(target, target.Stats.CharacterName, hpBefore, hpAfter)}</color>");

            if (target.Stats.IsDead)
                sb.AppendLine($"<color=#FF0000>  💀 {target.Stats.CharacterName} has been slain!</color>");

            // A hit on the real figure of a Mirror Image creature shows who is real (decision D7 (6)).
            if (MirrorImageRules.HasImages(target))
                MirrorImageRules.RevealRealFigure(target, caster);
        }

        CombatUI?.ShowCombatLog(sb.ToString());
        UpdateAllStatsUI();
        return true;
    }

    // ================================================================
    //  HEAT METAL — PHB p.239
    //  7-round escalating fire damage:
    //  Rd1: warm (0), Rd2: hot (1d4), Rd3-5: searing (2d4),
    //  Rd6: hot (1d4), Rd7: warm (0)
    // ================================================================

    /// <summary>
    /// Resolves Heat Metal: applies a tracked debuff that deals escalating
    /// fire damage each round for 7 rounds.
    /// </summary>
    private bool TryResolveHeatMetalSpellEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellResult result)
    {
        if (spell == null || !string.Equals(spell.SpellId, SpellNames.HEAT_METAL, StringComparison.Ordinal))
            return false;

        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveHeatMetalSpellEffect));

        if (target == null || target.Stats == null)
            return true;

        int casterLevel = CasterLevelRules.ForCaster(caster, spell);
        string casterName = caster?.Stats?.CharacterName ?? "Caster";

        // Track the effect via StatusEffectManager for duration/dispel
        StatusEffectManager targetStatusMgr = target.StatusEffectManager;
        if (targetStatusMgr == null)
            targetStatusMgr = target.gameObject.AddComponent<StatusEffectManager>();
        targetStatusMgr.Init(target.Stats);

        ActiveSpellEffect effect = targetStatusMgr.AddEffect(
            spell, casterName, casterLevel);

        if (effect != null)
        {
            effect.CustomTag = "HeatMetal";
            effect.RemainingRounds = 7;
        }

        // Immediate round 1 = warm, no damage yet
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("🔥", $"{casterName} casts Heat Metal on {target.Stats.CharacterName}!"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Buff("", "  Metal equipment begins to warm. Escalating fire damage over 7 rounds."));
        CombatUI?.ShowCombatLog(CombatLogHelper.Buff("", "  Round pattern: warm(0)/hot(1d4)/searing(2d4)/searing(2d4)/searing(2d4)/hot(1d4)/warm(0)"));

        Debug.Log($"[GameManager] Heat Metal applied to {target.Stats.CharacterName} for 7 rounds (CL {casterLevel})");
        return true;
    }

    /// <summary>
    /// Called each round to process Heat Metal escalating damage.
    /// Round schedule (1-indexed, PHB p.239): 1=0 (warm), 2=1d4 (hot), 3-5=2d4 (searing), 6=1d4 (hot), 7=0 (warm)
    /// </summary>
    public void ProcessHeatMetalTick(CharacterController target, int roundsElapsed)
    {
        if (target == null || target.Stats == null || target.Stats.IsDead) return;

        int diceCount = 0;
        string phase = "";
        switch (roundsElapsed)
        {
            case 1: phase = "warm"; diceCount = 0; break;
            case 2: phase = "hot"; diceCount = 1; break;
            case 3: phase = "searing"; diceCount = 2; break;
            case 4: phase = "searing"; diceCount = 2; break;
            case 5: phase = "searing"; diceCount = 2; break;
            case 6: phase = "hot"; diceCount = 1; break;
            case 7: phase = "warm"; diceCount = 0; break;
            default: return;
        }

        if (diceCount == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Buff("🔥", $"Heat Metal on {target.Stats.CharacterName}: {phase} — no damage this round."));
            return;
        }

        // With the metamagic the Heat Metal effect was cast with (GameManager.ActiveSpellMetamagic; batch 11 step 19). The
        // tick has no caller yet (SPL-109).
        int totalDamage = SpellDiceRules.Roll(CustomSpellDice.HeatMetalRound(roundsElapsed), ActiveSpellMetamagic(target, SpellNames.HEAT_METAL), null);

        int hpBefore = target.Stats.CurrentHP;
        DamageResolutionResult dealt = DealDamage(target, totalDamage, DamagePackets.Spell("Heat Metal", DamageType.Fire));
        int hpAfter = target.Stats.CurrentHP;

        CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("🔥", $"Heat Metal on {target.Stats.CharacterName}: {phase} — {diceCount}d4 = {totalDamage} fire{(dealt.FinalDamage != totalDamage ? $" → {dealt.FinalDamage}{DescribeMitigation(dealt)}" : "")}{PartyLog.Hp(target, $" [{hpBefore}→{hpAfter} HP]")}"));

        if (target.Stats.IsDead)
            CombatUI?.ShowCombatLog(CombatLogHelper.Death("💀", $"{target.Stats.CharacterName} has been slain by Heat Metal!"));

        UpdateAllStatsUI();
    }

    // ================================================================
    //  DOMINATE ANIMAL — PHB p.224
    //  Control one animal. Will negates. 1 round/level.
    // ================================================================

    /// <summary>
    /// Resolves Dominate Animal: grants telepathic control over one animal.
    /// Must be Animal creature type. Will negates.
    /// </summary>
    private bool TryResolveDominateAnimalSpellEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellResult result)
    {
        if (spell == null || !string.Equals(spell.SpellId, SpellNames.DOMINATE_ANIMAL, StringComparison.Ordinal))
            return false;

        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveDominateAnimalSpellEffect));

        if (target == null || target.Stats == null || caster == null || caster.Stats == null)
            return true;

        // Must be Animal creature type (PHB p.224)
        if (!SpellTargetingService.IsAnimal(target))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🧠", $"{caster.Stats.CharacterName} casts Dominate Animal on {target.Stats.CharacterName} — no effect (not an animal, type: {SpellTargetingService.GetCreatureType(target)})!"));
            return true;
        }

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);

        // Apply domination — reuse Command Undead pattern for side-switching
        var effectData = new CommandUndeadEffectData
        {
            IsActive = true,
            IsIntelligent = false, // Animals are generally non-intelligent in D&D context
            DurationRemainingRounds = durationRounds,
            CasterLevel = casterLevel,
            SourceSpellId = SpellNames.DOMINATE_ANIMAL,
            SourceName = "Dominate Animal"
        };
        effectData.SetCaster(caster);
        effectData.SetControlledUndead(target); // Reuse the field for "controlled creature"

        target.ApplyCommandUndeadEffect(effectData);

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("🧠", $"{caster.Stats.CharacterName} dominates {target.Stats.CharacterName}!"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"   The animal is now under {caster.Stats.CharacterName}'s telepathic control for {durationRounds} rounds."));
        LogControlSuppressedByWard(target, spell);

        Debug.Log($"[GameManager] Dominate Animal: {target.Stats.CharacterName} controlled by {caster.Stats.CharacterName} for {durationRounds} rounds");
        return true;
    }

    // ================================================================
    //  COMMAND PLANTS — PHB p.211
    //  Control plant creatures. Will negates. 1 day/level.
    //  HD budget: 2 HD per caster level.
    // ================================================================

    /// <summary>
    /// Resolves Command Plants: commands one plant creature.
    /// Must be Plant creature type. Will negates.
    /// </summary>
    private bool TryResolveCommandPlantsSpellEffect(
        CharacterController caster,
        CharacterController target,
        SpellData spell,
        SpellResult result)
    {
        if (spell == null || !string.Equals(spell.SpellId, SpellNames.COMMAND_PLANTS, StringComparison.Ordinal))
            return false;

        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveCommandPlantsSpellEffect));

        if (target == null || target.Stats == null || caster == null || caster.Stats == null)
            return true;

        // Must be Plant creature type (PHB p.211)
        if (!SpellTargetingService.IsPlant(target))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌿", $"{caster.Stats.CharacterName} casts Command Plants on {target.Stats.CharacterName} — no effect (not a plant creature, type: {SpellTargetingService.GetCreatureType(target)})!"));
            return true;
        }

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int maxHD = casterLevel * 2; // 2 HD per caster level
        int targetHD = target.Stats.GetHitDice();

        if (targetHD > maxHD)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌿", $"{caster.Stats.CharacterName} casts Command Plants on {target.Stats.CharacterName} — no effect{PartyLog.Hd(target, $" ({targetHD} HD exceeds budget of {maxHD} HD)")}!"));
            return true;
        }

        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);

        // Apply domination — reuse Command Undead pattern
        var effectData = new CommandUndeadEffectData
        {
            IsActive = true,
            IsIntelligent = false,
            DurationRemainingRounds = durationRounds,
            CasterLevel = casterLevel,
            SourceSpellId = SpellNames.COMMAND_PLANTS,
            SourceName = "Command Plants"
        };
        effectData.SetCaster(caster);
        effectData.SetControlledUndead(target);

        target.ApplyCommandUndeadEffect(effectData);

        CombatUI?.ShowCombatLog(CombatLogHelper.Immune("🌿", $"{caster.Stats.CharacterName} commands {target.Stats.CharacterName}!"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"   The plant creature{PartyLog.Hd(target, $" ({targetHD} HD)")} obeys for {durationRounds} rounds (~{durationRounds / 14400} days)."));
        LogControlSuppressedByWard(target, spell);

        Debug.Log($"[GameManager] Command Plants: {target.Stats.CharacterName} ({targetHD} HD) controlled by {caster.Stats.CharacterName} for {durationRounds} rounds");
        return true;
    }

}
