using System.Text;
using UnityEngine;

// ============================================================================
// SpellSaveResolver — Unified saving throw and spell resistance resolution
// for D&D 3.5e spell effects.
//
// Replaces duplicated 5-8 line save-resolution blocks across 20+ spell files.
// All saving throw resolution should go through this utility.
//
// Usage:
//   // Simple save check
//   var result = SpellSaveResolver.RollSave(target, SaveType.Will, dc);
//   result.AppendToLog(sb);
//   if (result.Saved) { /* reduce/negate effect */ }
//
//   // SR check
//   var srResult = SpellSaveResolver.RollSpellResistance(caster, target, casterLevel);
//   srResult.AppendToLog(sb);
//   if (!srResult.Overcame) { /* spell blocked */ }
//
//   // Combined: SR + Save in one call
//   var combo = SpellSaveResolver.ResolveSpellDefenses(caster, target, casterLevel, SaveType.Reflex, dc);
//   combo.AppendToLog(sb);
//   if (combo.BlockedBySR) { continue; }
//   if (combo.Saved) { damage = HalveDamage(damage); }
// ============================================================================

/// <summary>
/// Types of saving throws in D&D 3.5e.
/// </summary>
public enum SaveType
{
    Fortitude,
    Reflex,
    Will
}

/// <summary>
/// Result of a saving throw roll, with logging support.
/// </summary>
public struct SaveResult
{
    /// <summary>The type of save rolled (Fort/Ref/Will).</summary>
    public SaveType Type;

    /// <summary>The raw d20 roll result.</summary>
    public int Roll;

    /// <summary>The save modifier applied (e.g., target's Will save bonus).</summary>
    public int Modifier;

    /// <summary>Roll + Modifier.</summary>
    public int Total;

    /// <summary>The DC that needed to be met or exceeded.</summary>
    public int DC;

    /// <summary>True if the save succeeded: a natural 20 always, a natural 1 never, else Total >= DC (PHB p.177; SaveRollRules).</summary>
    public bool Saved;

    /// <summary>The d20 came up 1.</summary>
    public bool NaturalOne;

    /// <summary>The d20 came up 20.</summary>
    public bool NaturalTwenty;

    /// <summary>" (natural 1)" or " (natural 20)" when the natural roll decided the save (SaveRoll.NaturalSuffix), else empty or null.</summary>
    public string NaturalSuffix;

    /// <summary>Who made the save, for the player's log (PartyLog.Save); null for bare stats.</summary>
    public CharacterController Owner;

    /// <summary>
    /// True when the target gave up its save (PHB p.177; SpellSaveRules.TargetForgoesSave): no die was rolled, and the
    /// save counts as failed.
    /// </summary>
    public bool Forgone;

    /// <summary>Short display name for the save type ("Fort", "Reflex", "Will").</summary>
    public string TypeName => Type switch
    {
        SaveType.Fortitude => "Fort",
        SaveType.Reflex => "Reflex",
        SaveType.Will => "Will",
        _ => "Save"
    };

    /// <summary>
    /// Append a standard save result line to the combat log.
    /// Format: "  Will: d20(14) + 5 = 19 vs DC 17 → SAVED (negated)"
    /// </summary>
    /// <param name="sb">StringBuilder to append to.</param>
    /// <param name="successText">Text shown on success (default: "SAVED").</param>
    /// <param name="failText">Text shown on failure (default: "FAILED").</param>
    public void AppendToLog(StringBuilder sb, string successText = null, string failText = null)
    {
        if (sb == null) return;
        string success = successText ?? "SAVED";
        string fail = failText ?? "FAILED";
        if (Forgone)
        {
            sb.AppendLine($"  {TypeName}: save forgone (willing) vs DC {DC} → {fail}");
            return;
        }
        sb.AppendLine($"  {TypeName}:{PartyLog.Save(Owner, $"d20({Roll}) + {Modifier} = ", Total, NaturalSuffix)} vs DC {DC} → {(Saved ? success : fail)}{NaturalSuffix}");
    }

    /// <summary>
    /// Append a save result line with standard "half" / "full" descriptors for Reflex-for-half spells.
    /// Format: "  Reflex save: d20(14) + 5 = 19 vs DC 17 → SAVED (half)"
    /// </summary>
    public void AppendHalfDamageLog(StringBuilder sb)
    {
        if (sb == null) return;
        if (Forgone)
        {
            sb.AppendLine($"  {TypeName} save: forgone (willing) vs DC {DC} → FAILED (full)");
            return;
        }
        sb.AppendLine($"  {TypeName} save:{PartyLog.Save(Owner, $"d20({Roll}) + {Modifier} = ", Total, NaturalSuffix)} vs DC {DC} → {(Saved ? "SAVED (half)" : "FAILED (full)")}{NaturalSuffix}");
    }
}

/// <summary>
/// Result of a Spell Resistance check.
/// </summary>
public struct SRResult
{
    /// <summary>The raw d20 roll for the caster's SR check.</summary>
    public int Roll;

    /// <summary>The caster level used for the check.</summary>
    public int CasterLevel;

    /// <summary>Any bonus from Spell Penetration feats.</summary>
    public int PenetrationBonus;

    /// <summary>Roll + CasterLevel + PenetrationBonus.</summary>
    public int Total;

    /// <summary>The target's Spell Resistance value.</summary>
    public int TargetSR;

    /// <summary>True if Total >= TargetSR (spell gets through).</summary>
    public bool Overcame;

    /// <summary>True if the target had no SR and the check was skipped.</summary>
    public bool Skipped;

    /// <summary>Whose spell resistance it is, for the player's log (PartyLog); null when the check was rolled without controllers.</summary>
    public CharacterController Target;

    /// <summary>
    /// Append a standard SR check line to the combat log.
    /// Format: "  SR Check: d20(14) + 7 = 21 vs SR 18 → OVERCAME SR"
    /// If skipped (no SR), appends nothing.
    /// </summary>
    public void AppendToLog(StringBuilder sb)
    {
        if (sb == null || Skipped) return;
        sb.AppendLine($"  SR Check: d20({Roll}) + {CasterLevel}{(PenetrationBonus > 0 ? $"+{PenetrationBonus}" : "")} = {Total}{PartyLog.Defense(Target, $" vs SR {TargetSR}")} → {(Overcame ? "OVERCAME SR" : "BLOCKED by SR")}");
    }
}

/// <summary>
/// Combined result of SR check + saving throw for a spell targeting a creature.
/// </summary>
public struct SpellDefenseResult
{
    /// <summary>The spell resistance check result (may be skipped if target has no SR).</summary>
    public SRResult SR;

    /// <summary>The saving throw result (only valid if not blocked by SR).</summary>
    public SaveResult Save;

    /// <summary>True if spell was blocked by Spell Resistance.</summary>
    public bool BlockedBySR;

    /// <summary>True if target saved against the spell effect.</summary>
    public bool Saved => !BlockedBySR && Save.Saved;

    /// <summary>True if the spell got through all defenses (passed SR and target failed save).</summary>
    public bool FullEffect => !BlockedBySR && !Save.Saved;

    /// <summary>
    /// Append both SR and save results to the combat log.
    /// </summary>
    public void AppendToLog(StringBuilder sb, string saveSuccessText = null, string saveFailText = null)
    {
        SR.AppendToLog(sb);
        if (!BlockedBySR)
            Save.AppendToLog(sb, saveSuccessText, saveFailText);
    }

    /// <summary>
    /// Append for Reflex-for-half spells (uses "SAVED (half)" / "FAILED (full)" format).
    /// </summary>
    public void AppendHalfDamageLog(StringBuilder sb)
    {
        SR.AppendToLog(sb);
        if (!BlockedBySR)
            Save.AppendHalfDamageLog(sb);
    }
}

/// <summary>
/// Centralized saving throw and spell resistance resolution for D&D 3.5e spells.
/// Eliminates duplicated save-resolution blocks across spell implementation files.
/// </summary>
public static class SpellSaveResolver
{
    // ════════════════════════════════════════════════════════════
    //  Saving Throw Resolution
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Roll a saving throw for a target against a spell DC, with the shared save modifier (SaveRules, CHR-018), through
    /// the one save roll (SaveRollRules: the Luck reroll, the countersong, natural 1 and 20; D13).
    /// </summary>
    /// <param name="target">The character making the save.</param>
    /// <param name="type">Fort, Reflex, or Will.</param>
    /// <param name="dc">The spell DC to meet or exceed.</param>
    /// <param name="context">What the save is against (usually SaveContext.ForSpell(spell, caster)); null gives only
    /// the bonuses that apply to every save.</param>
    /// <param name="diceContext">The d20's label (DiceService), or null; the label never changes the roll.</param>
    /// <param name="extraModifier">A modifier of this one effect that no SaveContext describes (Hypnotism's combat
    /// and single-target terms, PHB p.242), added to the save modifier.</param>
    /// <returns>A SaveResult with all roll details.</returns>
    public static SaveResult RollSave(CharacterController target, SaveType type, int dc, SaveContext context = null,
        string diceContext = null, int extraModifier = 0)
    {
        CharacterStats stats = target != null ? target.Stats : null;
        // The one save roll (SaveRollRules, D13): the Luck reroll, the countersong (PHB p.29), natural 1 and 20 (PHB p.177).
        SaveRoll save = SaveRollRules.RollWithModifier(stats, target,
            SaveRules.Modifier(stats, type, context) + extraModifier, dc, context, diceContext, LuckLabel(type));
        return FromRoll(type, save);
    }

    /// <summary>
    /// Roll a saving throw using CharacterStats directly (for cases where CharacterController is unavailable).
    /// </summary>
    public static SaveResult RollSave(CharacterStats stats, SaveType type, int dc, SaveContext context = null)
    {
        return FromRoll(type, SaveRollRules.Roll(stats, type, dc, context, null));
    }

    /// <summary>This resolver's result for one <see cref="SaveRollRules"/> roll.</summary>
    public static SaveResult FromRoll(SaveType type, SaveRoll save)
    {
        return new SaveResult
        {
            Type = type,
            Roll = save.Roll,
            Modifier = save.Modifier,
            Total = save.Total,
            DC = save.DC,
            Saved = save.Succeeded,
            NaturalOne = save.NaturalOne,
            NaturalTwenty = save.NaturalTwenty,
            NaturalSuffix = save.NaturalSuffix,
            Owner = save.Owner
        };
    }

    private static string LuckLabel(SaveType type)
        => SaveRollRules.SaveName(SaveRules.ToSavingThrowType(type)) + " saving throw";

    // ════════════════════════════════════════════════════════════
    //  Spell Resistance Resolution
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Roll a Spell Resistance check: d20 + caster level + spell penetration vs target SR.
    /// Returns a skipped result if the target has no SR.
    /// </summary>
    /// <param name="caster">The spellcaster.</param>
    /// <param name="target">The target with potential SR.</param>
    /// <param name="casterLevel">The effective caster level for this spell.</param>
    /// <param name="diceContext">The d20's label (DiceService), or null; the label never changes the roll.</param>
    /// <returns>An SRResult with all details. Check Skipped or Overcame.</returns>
    public static SRResult RollSpellResistance(CharacterController caster, CharacterController target, int casterLevel,
        string diceContext = null)
    {
        int targetSR = target != null && target.Stats != null ? target.Stats.SpellResistance : 0;
        SRResult check = RollSpellResistance(casterLevel, FeatManager.GetSpellPenetrationBonus(caster?.Stats), targetSR, diceContext);
        check.Target = target;
        OutcomeRecorder.OnSpellResistance(target, check);
        return check;
    }

    /// <summary>
    /// The one spell resistance check (PHB p.177; batch 11 step 18, SPL-122): the caster level check d20 +
    /// <paramref name="casterLevel"/> + <paramref name="penetrationBonus"/> (Spell Penetration and Greater Spell
    /// Penetration, PHB p.100, p.94) against <paramref name="spellResistance"/>. One d20, under
    /// <paramref name="diceContext"/>; a target with no SR is skipped with no roll.
    /// </summary>
    public static SRResult RollSpellResistance(int casterLevel, int penetrationBonus, int spellResistance, string diceContext = null)
    {
        if (spellResistance <= 0)
            return new SRResult { Skipped = true, Overcame = true };

        int roll = DiceService.D20(diceContext);
        int total = roll + casterLevel + penetrationBonus;
        return new SRResult
        {
            Roll = roll,
            CasterLevel = casterLevel,
            PenetrationBonus = penetrationBonus,
            Total = total,
            TargetSR = spellResistance,
            Overcame = total >= spellResistance,
            Skipped = false
        };
    }

    // ════════════════════════════════════════════════════════════
    //  Combined Defense Resolution (SR + Save)
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Resolve both Spell Resistance and a saving throw in one call.
    /// If SR blocks the spell, the save is not rolled.
    /// </summary>
    /// <param name="caster">The spellcaster.</param>
    /// <param name="target">The target.</param>
    /// <param name="casterLevel">Effective caster level.</param>
    /// <param name="saveType">Type of saving throw (Fort/Ref/Will).</param>
    /// <param name="saveDC">The save DC.</param>
    /// <param name="spellAllowsSR">Whether the spell allows SR (default true).</param>
    /// <returns>A SpellDefenseResult with SR and save details.</returns>
    public static SpellDefenseResult ResolveSpellDefenses(
        CharacterController caster, CharacterController target,
        int casterLevel, SaveType saveType, int saveDC,
        bool spellAllowsSR = true, SaveContext context = null)
    {
        var result = new SpellDefenseResult();

        // SR check
        if (spellAllowsSR)
        {
            result.SR = RollSpellResistance(caster, target, casterLevel);
            result.BlockedBySR = !result.SR.Overcame;
        }
        else
        {
            result.SR = new SRResult { Skipped = true, Overcame = true };
            result.BlockedBySR = false;
        }

        // Save (only if SR didn't block)
        if (!result.BlockedBySR)
        {
            result.Save = RollSave(target, saveType, saveDC, context ?? SaveContext.ForSpell(null, caster != null ? caster.Stats : null));
        }

        return result;
    }

    // ════════════════════════════════════════════════════════════
    //  Evasion / Improved Evasion Helpers
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Half of <paramref name="damage"/>, rounded down but at least 1 when there was any (PHB p.304: fractions round down,
    /// and damage has a minimum of 1). A creature that takes none (Evasion, a save that negates) is not a halving.
    /// </summary>
    public static int HalveDamage(int damage) => damage <= 0 ? 0 : Mathf.Max(1, damage / 2);

    /// <summary>
    /// Apply Evasion/Improved Evasion to a Reflex-for-half damage result: the one Evasion rule.
    /// D&D 3.5e PHB p.50 (rogue), p.41-42 (monk): Evasion = no damage on a successful Reflex save; Improved Evasion = also
    /// half damage on a failed one (<see cref="HalveDamage"/>), so 1 stays 1.
    /// Every Reflex-half damage path calls it: the area damage handlers (Fireball, Lightning Bolt, Call Lightning, Cone of
    /// Cold, Chain Lightning, Sunburst) through the controller overload and SpellCaster.Cast (single-target casts and the
    /// generic area loop) directly (batch 11 step 20, SPL-090); the armor and helpless limits are CHR-081.
    /// </summary>
    /// <param name="damage">The current damage value (already halved if the save succeeded).</param>
    /// <param name="stats">The creature that may have Evasion.</param>
    /// <param name="saved">Whether the Reflex save was successful.</param>
    /// <param name="note">The log line when Evasion or Improved Evasion changed the damage, else null.</param>
    /// <returns>The adjusted damage after Evasion/Improved Evasion.</returns>
    public static int ApplyEvasion(int damage, CharacterStats stats, bool saved, out string note)
    {
        note = null;
        if (stats == null) return damage;

        if (saved && stats.HasEvasion)
        {
            note = "Evasion: no damage on successful save!";
            OutcomeRecorder.OnEvasion(stats.OwnerCharacter, saved: true);
            return 0;
        }

        // Improved Evasion: half damage on a failed save
        if (!saved && stats.HasImprovedEvasion && damage > 0)
        {
            int reduced = HalveDamage(damage);
            note = $"Improved Evasion: damage halved ({damage} → {reduced})!";
            OutcomeRecorder.OnEvasion(stats.OwnerCharacter, saved: false);
            return reduced;
        }

        return damage;
    }

    /// <summary>
    /// <see cref="ApplyEvasion(int, CharacterStats, bool, out string)"/> for a creature, with the note appended to
    /// <paramref name="sb"/> (optional).
    /// </summary>
    public static int ApplyEvasion(int damage, CharacterController target, bool saved, StringBuilder sb = null)
    {
        int adjusted = ApplyEvasion(damage, target?.Stats, saved, out string note);
        if (note != null)
            sb?.AppendLine($"  {note}");
        return adjusted;
    }

    /// <summary>
    /// Apply Blink damage halving for area spells. PHB p.206.
    /// </summary>
    public static int ApplyBlinkHalving(int damage, CharacterController target, StringBuilder sb = null)
    {
        if (target != null && target.HasActiveBlinkEffect)
        {
            damage = HalveDamage(damage);
            sb?.AppendLine($"  Blink: area damage halved (target partially ethereal)");
        }
        return damage;
    }

    // ════════════════════════════════════════════════════════════
    //  DC Calculation Helper
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Calculate a standard spell save DC: 10 + spell level + ability modifier.
    /// </summary>
    public static int CalculateDC(int spellLevel, int abilityModifier)
    {
        return 10 + spellLevel + abilityModifier;
    }

    // ════════════════════════════════════════════════════════════
    //  Internal Helpers
    // ════════════════════════════════════════════════════════════

    // The save modifier is SaveRules.Modifier (CHR-018): one computation for every save roll.
}
