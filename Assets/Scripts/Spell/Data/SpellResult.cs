using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Holds the result of casting a spell, analogous to CombatResult for attacks.
/// Tracks all rolls, saves, damage/healing, and provides formatted combat log output.
/// </summary>
public class SpellResult
{
    public SpellData Spell;
    public string CasterName;
    public string TargetName;
    /// <summary>Who <see cref="TargetName"/> is, for the player's log (PartyLog); null when the cast was made without controllers.</summary>
    public CharacterController Target;
    /// <summary>
    /// The caster's and the target's names as the log writes them (<see cref="PartyLog.Who(CharacterController)"/>), taken as the spell is
    /// cast: one that it hides was still seen. Null: the plain names.
    /// </summary>
    internal string CasterInLog, TargetInLog;

    /// <summary>Whether the spell succeeded overall (e.g., touch attack hit).</summary>
    public bool Success = true;

    // ========== ATTACK (for spells requiring attack rolls) ==========
    public bool RequiredAttackRoll;
    public bool IsRangedTouch;          // True for ranged touch, false for melee touch
    public int AttackRoll;              // Natural d20
    public int AttackBonus;             // Modifier added to roll
    public int AttackTotal;             // d20 + modifier
    public int TouchAC;                 // Target's touch AC
    public bool AttackHit;              // Whether the touch attack hit
    public int FightingDefensivelyAttackPenalty; // -4 while caster fights defensively
    public int ShootingIntoMeleePenalty;         // -4 when shooting into melee (unless negated)
    public bool PreciseShotNegated;
    public int TargetFightingDefensivelyACBonus; // +2 dodge AC on touch AC if active (+3 with 5 Tumble ranks, CMB-204)
    public int SituationalAttackBonus;           // e.g., Shocking Grasp +3 vs metal
    public string SituationalAttackBonusSource;
    public int RangeIncrementNumber;
    public int RangeIncrementPenalty;
    /// <summary>The situational terms inside <see cref="AttackBonus"/> (TouchAttackTerms.DescribeSituational: flanking, morale, prone...), or empty.</summary>
    public string AttackTermsNote;
    /// <summary>The per-attacker terms inside <see cref="TouchAC"/> (TouchArmorClassTerms.DescribeSituational: prone, DEX denied...), or empty.</summary>
    public string TouchACTermsNote;

    // ========== SAVING THROW ==========
    public bool RequiredSave;
    public string SaveType;             // "Reflex", "Will", "Fortitude"
    public int SaveDC;
    public int SaveRoll;                // Target's d20 roll
    public int SaveMod;                 // Target's save modifier
    public int SaveTotal;               // d20 + save modifier
    public bool SaveSucceeded;
    /// <summary>" (natural 1)" or " (natural 20)" when the natural roll decided the save (SaveRoll.NaturalSuffix), else empty or null.</summary>
    public string SaveNaturalSuffix;
    public int SituationalSaveBonus;
    public string SituationalSaveBonusSource;

    // ========== SPELL RESISTANCE / IMMUNITY ==========
    public bool SpellResistanceChecked;
    public int SpellResistanceValue;
    public int SpellResistanceRoll;
    public int SpellResistanceTotal;
    public bool SpellResistancePassed = true;
    public bool MindAffectingImmunityBlocked;
    /// <summary>
    /// The spell grants ongoing control and the target is under a ward against it (Protection from Evil, Good, Law or
    /// Chaos, or a Magic Circle): if it takes hold, its control is suppressed while the ward lasts (PHB p.266; R15,
    /// batch 15 step 17). The spell is not blocked.
    /// </summary>
    public bool ControlSuppressedByWard;
    public bool SummonedContactBlockedByProtection;
    public int ProtectionAcBonus;
    public int ProtectionSaveBonus;
    public string ProtectionSourceName;
    public string NoEffectReason;
    /// <summary>
    /// The square a touch or a ray went to when the caster does not see its target (AttackAim.Where), else null: a miss is then told as
    /// a miss alone (DMG p.295; batch 17 steps 8 and 9, DR11).
    /// </summary>
    public string AimedAt;
    /// <summary>A melee touch landed on a creature inside a globe of invulnerability that excludes the spell (PHB p.236; SPL-141).</summary>
    public bool BlockedByGlobe;
    /// <summary>
    /// A melee touch (or a held charge's delivering touch) landed on a swarm immune to the spell: the spell is discharged
    /// with no effect (MM p.316, PHB p.141; batch 15 step 13, R10).
    /// </summary>
    public bool BlockedBySwarmImmunity;
    /// <summary>A sonic spell had no effect on a creature under a Silence (PHB p.279).</summary>
    public bool SonicBlockedBySilence;
    /// <summary>
    /// A language-dependent spell had no effect: the target cannot understand the caster (Int 2 or less, deafened, or a
    /// Silence on either; PHB p.174; LanguageDependentRules, batch 16 step 8c, SPL-334). No spell resistance or save is rolled.
    /// </summary>
    public bool LanguageNotUnderstood;
    /// <summary>Which of the reasons of LanguageDependentRules it was; null when the words were understood.</summary>
    public string LanguageProblem;

    // ========== DAMAGE ==========
    public int DamageDealt;             // Final damage applied after save and mitigation
    public int DamageRolled;            // Raw damage before save reduction
    public int[] DamageRolls;           // Individual dice results (e.g., [5,2,6,3,4,1] for 6d6)
    public string DamageType;           // Legacy display string ("cold", "acid", "force", etc.)
    public string DamageTypeSummary;    // Canonical typed summary used by mitigation model
    public int ResistancePrevented;
    public int DRPrevented;
    public bool ImmunityPrevented;
    public string MitigationSummary;
    // ========== HEALING ==========
    public int HealingDone;             // Lethal HP restored
    public int NonlethalHealed;         // Nonlethal damage removed
    public int HealRolled;              // Raw healing dice roll
    public int[] HealRolls;             // Individual healing dice results

    // ========== DICE AND ENERGY (SpellDiceRules, SPL-005) ==========
    public int CasterLevel;             // Caster level the dice were rolled at
    public int DiceCount;               // Dice rolled by the generic branch (0 when none)
    public int DiceSides;
    public int DiceBonus;               // Flat bonus, caster-level part included
    public bool SaveHalves;             // A successful save halves (else negates) this cast's damage
    /// <summary>The target's Evasion or Improved Evasion changed the damage (PHB p.50, p.42; batch 11 step 20, SPL-090): the log line, else null.</summary>
    public string EvasionNote;
    /// <summary>The damage after the save and Evasion, before mitigation, when <see cref="EvasionNote"/> is set (the log's raw damage line).</summary>
    public int DamageAfterEvasion;
    /// <summary>Cure on an undead (damage) or Inflict on an undead (healing), or no effect on a construct.</summary>
    public SpellEnergyOutcome EnergyOutcome;

    /// <summary>The cast deals damage: a Damage spell (not curing an undead) or a cure harming an undead.</summary>
    public bool IsDamageEffect => EnergyOutcome == SpellEnergyOutcome.HarmsUndead
        || (Spell != null && Spell.EffectType == SpellEffectType.Damage && EnergyOutcome != SpellEnergyOutcome.HealsUndead);

    /// <summary>The cast cures: a Healing spell (not harming an undead) or an inflict spell curing an undead.</summary>
    public bool IsHealingEffect => EnergyOutcome == SpellEnergyOutcome.HealsUndead
        || (Spell != null && Spell.EffectType == SpellEffectType.Healing && EnergyOutcome != SpellEnergyOutcome.HarmsUndead);

    // ========== BUFF ==========
    public bool BuffApplied;
    public string BuffDescription;

    // ========== MAGIC MISSILE (special) ==========
    public int MissileCount;
    public int[] MissileDamages;        // Damage per missile
    public bool MagicMissileBlockedByShield;

    // ========== METAMAGIC ==========
    public MetamagicData Metamagic;       // Applied metamagic (null if none)
    public int EmpowerBonus;              // Extra damage/healing from Empower

    // ========== HP TRACKING ==========
    public int TargetHPBefore;
    public int TargetHPAfter;
    public bool TargetKilled;

    /// <summary>
    /// Generate a formatted combat log string for display in the UI.
    /// Alias for GetDetailedSummary().
    /// </summary>
    public string GetFormattedLog() => GetDetailedSummary();

    /// <summary>A miss at an unseen foe's square, <see cref="AimedAt"/>: its line names the square only, whoever was or was not there.</summary>
    private bool MissedAtSquare => AimedAt != null && RequiredAttackRoll && !AttackHit;

    /// <summary>The result of a ray or a touch that struck nobody in <paramref name="where"/> (AttackAim.Where; batch 17 step 9).</summary>
    internal static SpellResult MissedSquare(CharacterController caster, SpellData spell, MetamagicData metamagic, string where)
        => new SpellResult
        {
            Spell = spell,
            CasterName = caster.Stats.CharacterName,
            CasterInLog = PartyLog.Who(caster),
            TargetName = where,
            Metamagic = SpellDiceRules.MetamagicOf(spell, metamagic),
            Success = false,
            RequiredAttackRoll = true,
            IsRangedTouch = !spell.IsMeleeTouchSpell(),
            AimedAt = where
        };

    /// <summary>
    /// Generate a detailed combat log for this spell cast.
    /// </summary>
    public string GetDetailedSummary()
    {
        var sb = new StringBuilder();

        sb.AppendLine($"═══════════════════════════════════");
        sb.AppendLine($"✨ {CasterInLog ?? CasterName} casts {Spell.Name}! - SPELL CAST!");

        // Spell info
        string levelStr = Spell.SpellLevel == 0 ? "Cantrip" : $"Level {Spell.SpellLevel}";
        sb.AppendLine($"  [{levelStr}] {Spell.School}");

        // Metamagic info
        if (Metamagic != null && Metamagic.HasAnyMetamagic)
        {
            string mmSummary = Metamagic.GetSummary(Spell.SpellLevel);
            sb.AppendLine($"  ⚡ {mmSummary}");
        }

        // Target
        if (Spell.TargetType == SpellTargetType.Self)
            sb.AppendLine($"  Target: Self");
        else
            sb.AppendLine($"  Target: {(MissedAtSquare ? AimedAt : TargetInLog ?? TargetName)}");

        sb.AppendLine();

        if (MissedAtSquare)
        {
            sb.AppendLine($"  {(IsRangedTouch ? "Ranged" : "Melee")} touch attack on {AimedAt}: miss.");
            sb.Append($"═══════════════════════════════════");
            return sb.ToString();
        }

        // ========== MIND-AFFECTING IMMUNITY ==========
        if (MindAffectingImmunityBlocked)
        {
            if (!string.IsNullOrWhiteSpace(NoEffectReason))
                sb.AppendLine($"  {NoEffectReason}");
            else
                sb.AppendLine(PartyLog.Defense(Target, "  Mind-affecting immunity: target is immune — spell has no effect."));

            sb.AppendLine("  Spell has no effect.");
            sb.Append($"═══════════════════════════════════");
            return sb.ToString();
        }

        if (!string.IsNullOrWhiteSpace(NoEffectReason))
        {
            sb.AppendLine($"  {NoEffectReason}");
            if (SummonedContactBlockedByProtection)
                sb.AppendLine("  Protection from alignment barrier: summoned creature cannot make bodily contact.");
            sb.Append($"═══════════════════════════════════");
            return sb.ToString();
        }

        // ========== SPELL RESISTANCE ==========
        if (SpellResistanceChecked)
        {
            string srResult = SpellResistancePassed ? "PASSED" : "BLOCKED";
            sb.AppendLine($"  Spell Resistance: d20 {SpellResistanceRoll} + CL = {SpellResistanceTotal}{PartyLog.Defense(Target, $" vs SR {SpellResistanceValue}")} — {srResult}");
            sb.AppendLine();

            if (!SpellResistancePassed)
            {
                sb.Append($"═══════════════════════════════════");
                return sb.ToString();
            }
        }

        // ========== ATTACK ROLL (if required) ==========
        if (RequiredAttackRoll)
        {
            string touchType = IsRangedTouch ? "Ranged Touch Attack" : "Melee Touch Attack";
            sb.AppendLine($"  {touchType}:");
            sb.AppendLine($"    Roll: d20 = {AttackRoll}");
            if (AttackBonus != 0)
                sb.AppendLine($"    {FormatModLine(AttackBonus, string.IsNullOrEmpty(AttackTermsNote) ? "attack modifier" : $"attack modifier, incl. {AttackTermsNote}")}");
            if (FightingDefensivelyAttackPenalty != 0)
                sb.AppendLine($"    {FormatModLine(FightingDefensivelyAttackPenalty, "Fighting Defensively")}");
            if (ShootingIntoMeleePenalty != 0)
                sb.AppendLine($"    {FormatModLine(ShootingIntoMeleePenalty, "shooting into melee")}");
            else if (PreciseShotNegated)
                sb.AppendLine("    + 0 (Precise Shot negates shooting into melee penalty)");
            if (SituationalAttackBonus != 0)
            {
                string source = string.IsNullOrWhiteSpace(SituationalAttackBonusSource)
                    ? "situational spell modifier"
                    : SituationalAttackBonusSource;
                sb.AppendLine($"    {FormatModLine(SituationalAttackBonus, source)}");
            }
            if (RangeIncrementNumber > 0)
            {
                string label = RangeIncrementPenalty < 0
                    ? $"range increment {RangeIncrementNumber}"
                    : $"range increment {RangeIncrementNumber} (no penalty)";
                if (RangeIncrementPenalty != 0)
                    sb.AppendLine($"    {FormatModLine(RangeIncrementPenalty, label)}");
                else
                    sb.AppendLine($"    + 0 ({label})");
            }
            if (TargetFightingDefensivelyACBonus > 0)
                sb.AppendLine(PartyLog.Ac(Target, $"    Defender stance: +{TargetFightingDefensivelyACBonus} Touch AC (Fighting Defensively)"));
            if (ProtectionAcBonus > 0)
            {
                string source = string.IsNullOrEmpty(ProtectionSourceName) ? "Protection from Alignment" : ProtectionSourceName;
                sb.AppendLine(PartyLog.Ac(Target, $"    Defender ward: +{ProtectionAcBonus} Touch AC ({source})"));
            }
            if (!string.IsNullOrEmpty(TouchACTermsNote))
                sb.AppendLine(PartyLog.Ac(Target, $"    Defender: Touch AC incl. {TouchACTermsNote}"));
            string hitMiss = AttackHit ? "HIT!" : "MISS!";
            string natNote = AttackRoll == 20 ? " (NATURAL 20!)" : AttackRoll == 1 ? " (NATURAL 1!)" : "";
            sb.AppendLine($"    = {AttackTotal}{PartyLog.Ac(Target, $" vs Touch AC {TouchAC}")} - {hitMiss}{natNote}");
            sb.AppendLine();
        }

        // ========== SAVING THROW ==========
        if (RequiredSave && AttackHit)
        {
            int baseSaveMod = SaveMod - ProtectionSaveBonus - SituationalSaveBonus;
            sb.AppendLine($"  {SaveType} Save:");
            sb.AppendLine(PartyLog.Bonus(Target, $"    Base: {CharacterStats.FormatMod(baseSaveMod)}"));

            if (ProtectionSaveBonus > 0)
            {
                string source = string.IsNullOrEmpty(ProtectionSourceName) ? "Protection from Alignment" : ProtectionSourceName;
                sb.AppendLine(PartyLog.Bonus(Target, $"    {FormatModLine(ProtectionSaveBonus, $"{source} (vs aligned source)")}"));
            }
            else if (!string.IsNullOrWhiteSpace(ProtectionSourceName))
            {
                sb.AppendLine(PartyLog.Bonus(Target, "    (No protection bonus - caster not aligned against the ward)"));
            }

            if (SituationalSaveBonus != 0)
            {
                string source = string.IsNullOrWhiteSpace(SituationalSaveBonusSource)
                    ? "situational modifier"
                    : SituationalSaveBonusSource;
                sb.AppendLine(PartyLog.Bonus(Target, $"    {FormatModLine(SituationalSaveBonus, source)}"));
            }

            sb.AppendLine(PartyLog.Bonus(Target, $"    Total: {CharacterStats.FormatMod(SaveMod)}"));
            string saveResult = SaveSucceeded ? "SUCCESS" : "FAIL";
            sb.AppendLine($"    Roll:{PartyLog.Save(Target, $"{SaveRoll} + {SaveMod} = ", SaveTotal, SaveNaturalSuffix)} vs DC {SaveDC}: {saveResult}{SaveNaturalSuffix}");

            if (ProtectionSaveBonus > 0)
                sb.AppendLine(PartyLog.Bonus(Target, "    COMPARISON: A non-opposed caster using the same spell would not grant this +2 save bonus."));

            sb.AppendLine();
        }

        if (MagicMissileBlockedByShield)
        {
            sb.AppendLine("  Shield negates Magic Missile: all missiles are blocked.");
            sb.AppendLine("  " + PartyLog.HpChange(Target, TargetName, TargetHPBefore, TargetHPAfter));
            sb.Append($"═══════════════════════════════════");
            return sb.ToString();
        }

        // ========== DAMAGE ==========
        if (EnergyOutcome == SpellEnergyOutcome.HarmsUndead)
            sb.AppendLine("  Positive energy harms the undead (PHB p.215).");
        else if (EnergyOutcome == SpellEnergyOutcome.HealsUndead)
            sb.AppendLine("  Negative energy cures the undead (PHB p.244).");

        // A spell whose ApplySpellBuff or custom handler deals the damage logs it there; the cast dealt none (SPL-037, SPL-124).
        if (IsDamageEffect && (AttackHit || !RequiredAttackRoll) && !(Spell != null && Spell.DamageResolvedByHandler))
        {
            if (MissileCount > 0 && MissileDamages != null)
            {
                sb.AppendLine($"  Damage ({MissileCount} missiles):");
                for (int i = 0; i < MissileDamages.Length; i++)
                    sb.AppendLine($"    Missile {i + 1}: 1d{Spell.DamageDice}+{Spell.BonusDamage} = {MissileDamages[i]} {DamageType}");
                if (EmpowerBonus > 0)
                    sb.AppendLine($"    Empower: +{EmpowerBonus} (×1.5)");
                string dmgType = !string.IsNullOrEmpty(DamageTypeSummary) ? DamageTypeSummary : DamageType;
                sb.AppendLine($"    = {DamageRolled} raw {dmgType} damage");
                if (!string.IsNullOrEmpty(MitigationSummary))
                    sb.AppendLine("    " + PartyLog.Mitigation(Target, MitigationSummary, DamageRolled, DamageDealt));
                sb.AppendLine($"    = {DamageDealt} final damage");
            }
            else if (DamageDealt > 0 || DamageRolled > 0)
            {
                sb.AppendLine($"  Damage:");
                if (DiceCount > 0 && DiceSides > 0 && !Spell.DamageResolvedByHandler)
                {
                    string diceStr = FormatDiceRolls(DamageRolls);
                    int diceTotal = 0;
                    if (DamageRolls != null)
                        foreach (int r in DamageRolls) diceTotal += r;
                    string clNote = CasterLevel > 0 ? $" (CL {CasterLevel})" : "";
                    if (!string.IsNullOrEmpty(diceStr))
                        sb.AppendLine($"    {DiceCount}d{DiceSides} {diceStr} = {diceTotal}{clNote}");
                    else
                        sb.AppendLine($"    {DiceCount}d{DiceSides} = {diceTotal}{clNote}");
                }
                if (DiceBonus > 0 && DiceCount > 0)
                    sb.AppendLine($"    + {DiceBonus} bonus");

                if (EmpowerBonus > 0)
                    sb.AppendLine($"    Empower: +{EmpowerBonus} (×1.5)");
                int postSaveDamage = DamageRolled;
                if (RequiredSave && SaveSucceeded && SaveHalves)
                {
                    postSaveDamage = SpellSaveResolver.HalveDamage(DamageRolled);
                    sb.AppendLine($"    Save halves: {DamageRolled} → {postSaveDamage}");
                }
                if (!string.IsNullOrEmpty(EvasionNote))
                {
                    sb.AppendLine($"    {EvasionNote}");
                    postSaveDamage = DamageAfterEvasion;
                }
                string dmgType = !string.IsNullOrEmpty(DamageTypeSummary) ? DamageTypeSummary : DamageType;
                sb.AppendLine($"    = {postSaveDamage} raw {dmgType} damage");
                if (!string.IsNullOrEmpty(MitigationSummary))
                    sb.AppendLine("    " + PartyLog.Mitigation(Target, MitigationSummary, postSaveDamage, DamageDealt));
                sb.AppendLine($"    = {DamageDealt} final damage");
            }
            else if (Spell.BonusDamage > 0 && Spell.DamageCount == 0)
            {
                string dmgType = !string.IsNullOrEmpty(DamageTypeSummary) ? DamageTypeSummary : DamageType;
                sb.AppendLine($"  Damage: {DamageRolled} raw {dmgType}");
                if (!string.IsNullOrEmpty(MitigationSummary))
                    sb.AppendLine("    " + PartyLog.Mitigation(Target, MitigationSummary, DamageRolled, DamageDealt));
                sb.AppendLine($"    = {DamageDealt} final damage");
            }

            sb.AppendLine("  " + PartyLog.HpChange(Target, TargetName, TargetHPBefore, TargetHPAfter));
            if (TargetKilled)
                sb.AppendLine($"  {TargetInLog ?? TargetName} has been slain!");
        }

        // ========== HEALING ==========
        if (IsHealingEffect && (AttackHit || !RequiredAttackRoll) && !(Spell != null && Spell.HealingResolvedByHandler))
        {
            sb.AppendLine($"  Healing: healed!");
            if (DiceCount > 0 && DiceSides > 0)
            {
                string healDiceStr = FormatDiceRolls(HealRolls);
                string clNote = CasterLevel > 0 ? $" (CL {CasterLevel})" : "";
                if (!string.IsNullOrEmpty(healDiceStr))
                    sb.AppendLine($"    {DiceCount}d{DiceSides} {healDiceStr} = {HealRolled}{clNote}");
                else
                    sb.AppendLine($"    {DiceCount}d{DiceSides} = {HealRolled}{clNote}");
            }
            if (DiceBonus > 0)
                sb.AppendLine($"    + {DiceBonus}{(Spell.LevelBonusPerLevels > 0 ? " (caster level)" : "")}");
            if (EmpowerBonus > 0)
                sb.AppendLine($"    Empower: +{EmpowerBonus} (×1.5)");
            // What was really restored tells how much was missing, so it goes with the hit points; the roll above stays.
            sb.AppendLine(PartyLog.Hp(Target, $"    = {HealingDone} HP restored"));
            if (NonlethalHealed > 0)
                sb.AppendLine(PartyLog.Hp(Target, $"    + {NonlethalHealed} nonlethal removed"));
            sb.AppendLine("  " + PartyLog.HpChange(Target, TargetName, TargetHPBefore, TargetHPAfter));
        }

        // ========== BUFF ==========
        if (BuffApplied)
        {
            bool isDebuffLog = !string.IsNullOrEmpty(BuffDescription) && BuffDescription.StartsWith("Debuff:");
            string label = isDebuffLog ? "DEBUFF APPLIED" : "BUFF APPLIED";
            sb.AppendLine($"  {label}! {BuffDescription}");
        }

        sb.Append($"═══════════════════════════════════");
        return sb.ToString();
    }

    private static string FormatModLine(int value, string label)
    {
        if (value >= 0)
            return $"+ {value} ({label})";
        else
            return $"- {-value} ({label})";
    }

    /// <summary>
    /// Format individual dice results for display, e.g. "[5, 2, 6, 3, 4, 1]".
    /// Returns empty string if rolls array is null or empty.
    /// </summary>
    public static string FormatDiceRolls(int[] rolls)
    {
        if (rolls == null || rolls.Length == 0) return "";
        var sb = new StringBuilder("[");
        for (int i = 0; i < rolls.Length; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(rolls[i]);
        }
        sb.Append(']');
        return sb.ToString();
    }
}