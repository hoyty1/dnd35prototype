using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Individual attack-roll modifier entry used for detailed combat log breakdowns.
/// </summary>
public struct AttackModifierBreakdownEntry
{
    public string Label;
    public int Value;

    public AttackModifierBreakdownEntry(string label, int value)
    {
        Label = label;
        Value = value;
    }
}

/// <summary>
/// Structured attack-roll breakdown used for compact combat-log formula output.
/// </summary>
public sealed class AttackRollBreakdown
{
    public int D20Roll;
    public int Total;
    public int TargetArmorClass;
    public bool Hit;
    public readonly List<AttackModifierBreakdownEntry> Modifiers = new List<AttackModifierBreakdownEntry>();
}

/// <summary>
/// Structured damage breakdown used for compact combat-log formula output.
/// </summary>
public sealed class DamageBreakdown
{
    public string SourceName = string.Empty;
    public string BaseDice = string.Empty;
    public int BaseRoll;
    public int AbilityModifier;
    public string AbilityLabel = string.Empty;
    public int EnhancementBonus;
    public int PowerAttackBonus;
    public int SneakAttackDice;
    public int SneakAttackRoll;
    public int CriticalMultiplier = 1;
    public int OtherBonus;
    public readonly List<AttackModifierBreakdownEntry> OtherBonuses = new List<AttackModifierBreakdownEntry>();
}

/// <summary>
/// Holds the result of a single attack action using D&D 3.5 mechanics.
/// </summary>
public class CombatResult
{
    public CharacterController Attacker;
    public CharacterController Defender;
    public int DieRoll;
    public int TotalRoll;
    public int TargetAC;
    public bool Hit;
    public int Damage;
    public bool TargetKilled;
    public bool IsAttackOfOpportunity;

    public bool NaturalTwenty;
    public bool NaturalOne;

    public bool IsFlanking;
    public int FlankingBonus;
    public string FlankingPartnerName;

    public bool SneakAttackApplied;
    public int SneakAttackDice;
    public int SneakAttackDamage;
    public bool SneakAttackByFlanking;
    public bool SneakAttackByDexDenied;
    public string SneakAttackTriggerReason = "";

    public bool IsCritThreat;
    public bool CritConfirmed;
    public int ConfirmationRoll;
    public int ConfirmationTotal;
    public int CritMultiplier;
    public int CritThreatMin;
    public string CritDamageDice;

    public int RacialAttackBonus;
    public int SizeAttackBonus;

    public int DamageModifier;
    public string DamageModifierDesc;

    public bool IsRangedAttack;

    /// <summary>
    /// The attack was never made: CharacterController.Attack refused it before any roll (an invalid target, a weapon it
    /// cannot attack with, the target out of range) and returned this placeholder miss. The post-attack hook skips it: no
    /// ammunition spent, no thrown drop, no AttackResolvedEvent (GameManager.OnAttackResolved).
    /// </summary>
    public bool NotMade;
    public int RangeDistanceFeet;
    public int RangeDistanceSquares;
    public int RangeIncrementNumber;
    public int RangePenalty;
    public string WeaponName;

    public int PowerAttackValue;
    public int PowerAttackDamageBonus;
    public bool RapidShotActive;
    public bool PointBlankShotActive;
    public int WeaponFocusBonus;
    public int WeaponSpecBonus;
    public int WeaponEnhancementAttackBonus;
    public int WeaponEnhancementDamageBonus;
    public int CombatExpertisePenalty;
    public int FightingDefensivelyAttackPenalty;
    public int ShootingIntoMeleePenalty;
    public bool PreciseShotNegated;
    public int FightingDefensivelyACBonus;
    public int AidAnotherAttackBonus;
    public int AidAnotherTargetAcBonus;

    public AttackDamageMode AttackDamageMode = AttackDamageMode.Lethal;
    public int DamageModeAttackPenalty;
    public string DamageModePenaltySource = "";

    public int GrappleDexDeniedToAc;
    public string GrappleDexRuleNote = "";

    public int FeintDexDeniedToAc;
    public string FeintWindowNote = "";

    public int ProtectionDeflectionBonusToAc;
    public string ProtectionSourceName = "";

    /// <summary>The target's cover bonus to AC against this attack, in <see cref="TargetAC"/> (PHB p.151; CoverRules, combat basics step 10).</summary>
    public int CoverBonusToAc;
    /// <summary>The armor, shield and natural armor a brilliant energy weapon went through (DMG p.224), already off <see cref="TargetAC"/>.</summary>
    public int ArmorIgnoredByBrilliantEnergy;
    public bool ProtectionSummonedBarrierBlocked;
    public string ProtectionBarrierNote = "";

    public int ConcealmentMissChance;
    public int ConcealmentRoll;
    /// <summary>The missed d% that Blind-Fight rerolled into <see cref="ConcealmentRoll"/>, 0 without a reroll (PHB p.89; MissChanceRoll).</summary>
    public int ConcealmentRerolledFrom;
    public bool MissedDueToConcealment;
    /// <summary>
    /// The attacker did not see whom it attacked (PHB p.152): <see cref="AimedAt"/> names the square, both dice were rolled whatever
    /// the first one showed, and a miss is told as a miss and no more (DMG p.295; <see cref="IsPlainMiss"/>; batch 17 step 8).
    /// </summary>
    public bool AtUnseenSquare;
    /// <summary>Nobody was in the square. <see cref="Defender"/> is the foe the attacker believed to be there.</summary>
    public bool StruckEmptySquare;
    /// <summary>The square as the log names it (AttackAim.Where).</summary>
    public string AimedAt;
    /// <summary>Snatch Arrows sent the missile back (PHB p.101): the shooter learns what became of it.</summary>
    public bool ThrownBack;

    /// <summary>A miss at a foe the attacker does not see: the log says that it missed, never why, nor whether anybody was there (DR11).</summary>
    public bool IsPlainMiss => AtUnseenSquare && !Hit && !ThrownBack;

    private string PlainMissText()
        => $"{(Attacker != null && Attacker.Stats != null ? PartyLog.Who(Attacker) : "The attacker")} attacks {AimedAt}{(string.IsNullOrEmpty(WeaponName) ? string.Empty : $" with {WeaponName}")}: miss.";
    /// <summary>" vs AC 15", tagged for the player's log (PartyLog).</summary>
    private string VsAc => PartyLog.Ac(Defender, $" vs AC {TargetAC}");
    private string ConcealmentRollText => ConcealmentRerolledFrom > 0 ? $"{ConcealmentRerolledFrom}, Blind-Fight reroll {ConcealmentRoll}" : ConcealmentRoll.ToString();
    public string ConcealmentDescription = "";

    public string SpecialAttackNote = "";

    /// <summary>
    /// The random figure pick sent this attack at one of the defender's Mirror Image images (PHB p.254; MirrorImageRules,
    /// batch 11 step 26): the roll is against the image's AC (<see cref="TargetAC"/>), <see cref="Hit"/> stays false
    /// because the defender itself is not hit, and <see cref="MirrorImageFigureHit"/> says whether the image was struck
    /// (and destroyed).
    /// </summary>
    public bool MirrorImageFigure;
    /// <summary>With <see cref="MirrorImageFigure"/>: the attack hit the image's AC, so the image vanished.</summary>
    public bool MirrorImageFigureHit;

    /// <summary>The target deflected this ranged attack with Deflect Arrows (PHB p.93): <see cref="Hit"/> is false though the roll hit.</summary>
    public bool ArrowDeflected;
    /// <summary>A Manyshot arrow's place in the volley, 1 for the first (the attack roll's own), 0 for any other attack (PHB p.97; combat basics step 19).</summary>
    public int ManyshotArrowIndex;
    /// <summary>This unarmed attack carried a declared Stunning Fist attempt, spent hit or miss (PHB p.101; StunningFistRules).</summary>
    public bool StunningFistAttempted;
    /// <summary>The Stunning Fist attempt stunned the target (its Fortitude save failed).</summary>
    public bool StunningFistStunned;

    public int BreakdownBAB;
    public int BreakdownAbilityMod;
    public string BreakdownAbilityName;
    public int BreakdownDualWieldPenalty;
    public bool IsDualWieldAttack;
    public bool IsOffHandAttack;
    /// <summary>A main-hand step of a two-weapon attack: the main weapon was wielded in one hand (PHB p.160; CMB-312), which its Cleave attack repeats.</summary>
    public bool IsTwoWeaponMainHandAttack;
    public int WeaponNonProficiencyPenalty;
    public int ArmorNonProficiencyPenalty;
    public List<AttackModifierBreakdownEntry> AttackBuffDebuffModifiers = new List<AttackModifierBreakdownEntry>();

    /// <summary>Structured attack-roll data for compact formula-style combat log output.</summary>
    public AttackRollBreakdown AttackRollBreakdown = new AttackRollBreakdown();

    /// <summary>Structured damage-roll data for compact formula-style combat log output.</summary>
    public DamageBreakdown DamageRollBreakdown = new DamageBreakdown();

    public int BaseDamageRoll;
    public string BaseDamageDiceStr;
    /// <summary>Power Attack, Point Blank Shot and Weapon Specialization damage (part of <see cref="WeaponDamageBonus"/>).</summary>
    public int FeatDamageBonus;

    /// <summary>
    /// Every static term this hit's damage roll added, from CharacterController.BuildWeaponDamageBonus (CMB-003); valid
    /// when <see cref="HasWeaponDamageBonus"/>. A confirmed critical adds it once per roll, so
    /// <see cref="DamageRollCount"/> times (PHB p.134, p.140; CMB-004).
    /// </summary>
    public WeaponDamageBreakdown WeaponDamageBonus;
    public bool HasWeaponDamageBonus;
    /// <summary>
    /// The weapon damage roll of a hit (dice and static modifier, rolled the critical multiplier number of times on a
    /// confirmed critical; CMB-004); valid when <see cref="HasWeaponDamageRoll"/>. Its total is <see cref="Damage"/>
    /// before specific-item adjustments.
    /// </summary>
    public WeaponDamageRoll WeaponDamageRoll;
    public bool HasWeaponDamageRoll;

    /// <summary>
    /// A threat against a creature immune to critical hits: the confirmation is rolled, but the damage is never
    /// multiplied (CMB-064).
    /// </summary>
    public bool CritImmunityPrevented;
    /// <summary>
    /// That threat was confirmed: the weapon's critical-hit effects (burst dice, specific-item OnCriticalHit) apply, the
    /// multiplied damage does not (DMG p.222, "Magic Weapons and Critical Hits").
    /// </summary>
    public bool CritEffectsOnly;

    /// <summary>
    /// How many times the weapon damage (dice and static modifier) was rolled: read from <see cref="WeaponDamageRoll"/>
    /// when the hit made one, so the log, trace and tests describe the roll that was made; otherwise the multiplier on a
    /// confirmed critical, else 1.
    /// </summary>
    public int DamageRollCount => HasWeaponDamageRoll
        ? Math.Max(1, WeaponDamageRoll.Multiplier)
        : (CritConfirmed ? Math.Max(2, CritMultiplier) : 1);

    /// <summary>The weapon dice this hit rolled in all: the multiplied dice of a confirmed critical (e.g. 3d12), else the base dice.</summary>
    public string DamageDiceShown => CritConfirmed && !string.IsNullOrWhiteSpace(CritDamageDice) ? CritDamageDice : BaseDamageDiceStr;

    public string DamageTypeSummary = "";
    public int RawTotalDamage;
    public int FinalDamageDealt;
    public int ResistancePrevented;
    public int DRPrevented;
    public bool ImmunityPrevented;
    public string MitigationSummary = "";

    public int DefenderHPBefore;
    public int DefenderHPAfter;

    /// <summary>
    /// The defender was already out of the fight (dead, dying, stable or unconscious) before this attack's roll, set by
    /// every weapon attack's core (CharacterController.PerformSingleAttackWithCrit). Cleave reads it: only damage that
    /// knocks a creature unconscious drops it (PHB p.92, D7; <see cref="CleaveRules.DroppedTarget"/>).
    /// </summary>
    public bool DefenderDownBefore;

    /// <summary>
    /// The defender was out of the fight (dead, dying, stable or unconscious) right after this attack's roll and damage,
    /// set next to <see cref="DefenderDownBefore"/>. Cleave reads the pair per result, never the live target, so a step
    /// with several results (a two-weapon batch) finds the one that dropped the foe (<see cref="CleaveRules.DroppedTarget"/>).
    /// </summary>
    public bool DefenderDownAfter;

    /// <summary>
    /// The one-attack bonus the caller passed to CharacterController.Attack (the charge's +2, PHB p.154) and its label.
    /// A Cleave attack repeats it: it is made "at the same bonus" as the attack that dropped the foe (PHB p.92, D7).
    /// </summary>
    public int SituationalAttackBonus;
    public string SituationalAttackLabel;

    public int TotalDamage => FinalDamageDealt > 0 || ImmunityPrevented || ResistancePrevented > 0 || DRPrevented > 0
        ? FinalDamageDealt
        : Damage + SneakAttackDamage;

    public string GetSummary() => GetDetailedSummary();

    public void AddAttackBuffDebuffModifier(string label, int value)
    {
        if (string.IsNullOrWhiteSpace(label) || value == 0)
            return;

        AttackBuffDebuffModifiers.Add(new AttackModifierBreakdownEntry(label.Trim(), value));
    }

    /// <summary>
    /// Rebuilds compact attack/damage breakdown objects from the canonical combat-result fields.
    /// </summary>
    public void RebuildBreakdownsFromComputedValues()
    {
        if (AttackRollBreakdown == null)
            AttackRollBreakdown = new AttackRollBreakdown();
        if (DamageRollBreakdown == null)
            DamageRollBreakdown = new DamageBreakdown();

        AttackRollBreakdown.D20Roll = DieRoll;
        AttackRollBreakdown.Total = TotalRoll;
        AttackRollBreakdown.TargetArmorClass = TargetAC;
        AttackRollBreakdown.Hit = Hit;
        AttackRollBreakdown.Modifiers.Clear();

        if (BreakdownBAB != 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("BAB", BreakdownBAB));
        if (BreakdownAbilityMod != 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry(string.IsNullOrWhiteSpace(BreakdownAbilityName) ? "STR" : BreakdownAbilityName, BreakdownAbilityMod));
        if (SizeAttackBonus != 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("size", SizeAttackBonus));
        if (IsFlanking && FlankingBonus != 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("flanking", FlankingBonus));
        if (RacialAttackBonus != 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("racial", RacialAttackBonus));
        if (PowerAttackValue > 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("Power Attack", -PowerAttackValue));
        if (RapidShotActive)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("Rapid Shot", -2));
        if (PointBlankShotActive)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("Point Blank Shot", 1));
        if (WeaponFocusBonus > 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("Weapon Focus", WeaponFocusBonus));
        if (WeaponEnhancementAttackBonus > 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("enhancement", WeaponEnhancementAttackBonus));
        if (CombatExpertisePenalty != 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("Combat Expertise", CombatExpertisePenalty));
        if (FightingDefensivelyAttackPenalty != 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("Fighting Defensively", FightingDefensivelyAttackPenalty));
        if (ShootingIntoMeleePenalty != 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("shooting into melee", ShootingIntoMeleePenalty));
        if (AidAnotherAttackBonus > 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("Aid Another", AidAnotherAttackBonus));
        if (DamageModeAttackPenalty != 0)
        {
            string sourceLabel = string.IsNullOrEmpty(DamageModePenaltySource) ? "damage mode" : DamageModePenaltySource;
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry(sourceLabel, DamageModeAttackPenalty));
        }
        if (IsRangedAttack && RangePenalty != 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("range", RangePenalty));
        if (IsDualWieldAttack && BreakdownDualWieldPenalty != 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry(IsOffHandAttack ? "off-hand" : "dual wield", BreakdownDualWieldPenalty));
        if (WeaponNonProficiencyPenalty != 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("weapon non-proficiency", WeaponNonProficiencyPenalty));
        if (ArmorNonProficiencyPenalty != 0)
            AttackRollBreakdown.Modifiers.Add(new AttackModifierBreakdownEntry("armor/shield non-proficiency", ArmorNonProficiencyPenalty));
        if (AttackBuffDebuffModifiers != null)
        {
            for (int i = 0; i < AttackBuffDebuffModifiers.Count; i++)
                AttackRollBreakdown.Modifiers.Add(AttackBuffDebuffModifiers[i]);
        }

        DamageRollBreakdown.SourceName = string.IsNullOrWhiteSpace(WeaponName) ? "Attack" : WeaponName;
        DamageRollBreakdown.BaseDice = string.IsNullOrWhiteSpace(BaseDamageDiceStr) ? "?" : BaseDamageDiceStr;
        DamageRollBreakdown.BaseRoll = BaseDamageRoll;
        DamageRollBreakdown.AbilityModifier = DamageModifier;
        DamageRollBreakdown.AbilityLabel = ResolveDamageAbilityLabel();
        DamageRollBreakdown.EnhancementBonus = WeaponEnhancementDamageBonus;
        DamageRollBreakdown.PowerAttackBonus = PowerAttackDamageBonus;
        DamageRollBreakdown.SneakAttackDice = SneakAttackDice;
        DamageRollBreakdown.SneakAttackRoll = SneakAttackDamage;
        DamageRollBreakdown.CriticalMultiplier = DamageRollCount;
        DamageRollBreakdown.OtherBonuses.Clear();
        DamageRollBreakdown.OtherBonus = 0;

        int known;
        if (HasWeaponDamageBonus)
        {
            // The shared damage terms (CMB-003): Strength, enhancement and Power Attack have their own slots above.
            List<AttackModifierBreakdownEntry> terms = WeaponDamageBonus.GetTerms(includeStrength: false);
            for (int i = 0; i < terms.Count; i++)
            {
                if (terms[i].Label == "enhancement" || terms[i].Label == "Power Attack")
                    continue;
                DamageRollBreakdown.OtherBonuses.Add(terms[i]);
            }
            // On a confirmed critical every term is added once per roll (CMB-004); the compact formula shows them
            // multiplied as a group.
            known = BaseDamageRoll + WeaponDamageBonus.Total * DamageRollCount + SneakAttackDamage;
        }
        else
        {
            if (PointBlankShotActive)
                DamageRollBreakdown.OtherBonuses.Add(new AttackModifierBreakdownEntry("Point Blank Shot", 1));
            if (WeaponSpecBonus > 0)
                DamageRollBreakdown.OtherBonuses.Add(new AttackModifierBreakdownEntry("Weapon Spec", WeaponSpecBonus));
            known = BaseDamageRoll + DamageModifier + WeaponEnhancementDamageBonus + PowerAttackDamageBonus + SneakAttackDamage;
            if (PointBlankShotActive)
                known += 1;
            if (WeaponSpecBonus > 0)
                known += WeaponSpecBonus;
        }

        int subtotalRaw = RawTotalDamage > 0 ? RawTotalDamage : (Damage + SneakAttackDamage);

        int remainingOtherBonus = subtotalRaw - known;
        if (remainingOtherBonus != 0)
            DamageRollBreakdown.OtherBonuses.Add(new AttackModifierBreakdownEntry("other bonuses", remainingOtherBonus));

        for (int i = 0; i < DamageRollBreakdown.OtherBonuses.Count; i++)
            DamageRollBreakdown.OtherBonus += DamageRollBreakdown.OtherBonuses[i].Value;
    }

    private string ResolveDamageAbilityLabel()
    {
        string desc = DamageModifierDesc ?? string.Empty;
        if (desc.Contains("1.5× STR")) return "Str×1.5";
        if (desc.Contains("0.5× STR")) return "Str×0.5";
        if (desc.Contains("DEX")) return "Dex";
        if (desc.Contains("STR")) return "Str";
        return string.IsNullOrWhiteSpace(desc) ? "ability" : desc;
    }

    private static string FormatSignedLabel(int value, string label)
    {
        if (value == 0)
            return string.Empty;

        return value > 0
            ? $"+ {value} {label}"
            : $"- {-value} {label}";
    }

    private string BuildCompactAttackRollFormula()
    {
        RebuildBreakdownsFromComputedValues();

        var pieces = new List<string>
        {
            $"1d20({AttackRollBreakdown.D20Roll})"
        };

        for (int i = 0; i < AttackRollBreakdown.Modifiers.Count; i++)
        {
            AttackModifierBreakdownEntry mod = AttackRollBreakdown.Modifiers[i];
            if (mod.Value == 0)
                continue;

            pieces.Add(FormatSignedLabel(mod.Value, mod.Label));
        }

        string critSuffix = NaturalTwenty ? " (NAT 20)" : NaturalOne ? " (NAT 1)" : string.Empty;
        string actorPrefix = Attacker != null && Attacker.Stats != null && Defender != null && Defender.Stats != null
            ? $"{PartyLog.Who(Attacker)} attacks {PartyLog.Who(Defender)}: "
            : string.Empty;

        string summary = actorPrefix
            + string.Join(" ", pieces)
            + (MirrorImageFigure
                ? $" = {AttackRollBreakdown.Total}{PartyLog.Ac(Defender, $" vs image AC {AttackRollBreakdown.TargetArmorClass}")} - {(MirrorImageFigureHit ? "IMAGE STRUCK!" : "MISS!")}{critSuffix}"
                : $" = {AttackRollBreakdown.Total}{PartyLog.Ac(Defender, $" vs AC {AttackRollBreakdown.TargetArmorClass}")} - {(AttackRollBreakdown.Hit ? "HIT!" : "MISS!")}{critSuffix}");
        return summary.Trim();
    }

    private string BuildCompactDamageFormula()
    {
        RebuildBreakdownsFromComputedValues();

        // A confirmed critical's roll is already of the multiplied dice (CritDamageDice); the static terms after it are
        // added once per roll, so they are shown as a group times the multiplier (CMB-004).
        string diceShown = CritConfirmed && !string.IsNullOrWhiteSpace(CritDamageDice) ? CritDamageDice : DamageRollBreakdown.BaseDice;
        string dicePiece = $"{diceShown}({DamageRollBreakdown.BaseRoll})";
        var pieces = new List<string>();

        bool showZeroAbilityLine = DamageRollBreakdown.AbilityModifier == 0
            && !string.IsNullOrWhiteSpace(DamageModifierDesc)
            && DamageModifierDesc.IndexOf("no STR", StringComparison.OrdinalIgnoreCase) >= 0;

        if (DamageRollBreakdown.AbilityModifier != 0)
            pieces.Add(FormatSignedLabel(DamageRollBreakdown.AbilityModifier, DamageRollBreakdown.AbilityLabel));
        else if (showZeroAbilityLine)
            pieces.Add("+ 0 no STR modifier");
        if (DamageRollBreakdown.EnhancementBonus != 0)
            pieces.Add(FormatSignedLabel(DamageRollBreakdown.EnhancementBonus, "enhancement"));
        if (DamageRollBreakdown.PowerAttackBonus != 0)
            pieces.Add(FormatSignedLabel(DamageRollBreakdown.PowerAttackBonus, "Power Attack"));

        for (int i = 0; i < DamageRollBreakdown.OtherBonuses.Count; i++)
        {
            AttackModifierBreakdownEntry other = DamageRollBreakdown.OtherBonuses[i];
            pieces.Add(FormatSignedLabel(other.Value, other.Label));
        }

        string sneakSuffix = string.Empty;
        if (DamageRollBreakdown.SneakAttackDice > 0 && DamageRollBreakdown.SneakAttackRoll > 0)
            sneakSuffix = $" + {DamageRollBreakdown.SneakAttackDice}d6({DamageRollBreakdown.SneakAttackRoll}) sneak attack";

        int shownDamage = TotalDamage;

        if (CritConfirmed)
        {
            // Every static term except the "other bonuses" remainder (riders, specific-item damage) is added once per
            // roll; the remainder is listed last and is never multiplied.
            int mult = DamageRollBreakdown.CriticalMultiplier;
            var perRoll = new List<string>();
            string remainder = string.Empty;
            for (int i = 0; i < pieces.Count; i++)
            {
                if (string.IsNullOrEmpty(pieces[i]))
                    continue;
                if (pieces[i].EndsWith(" other bonuses", StringComparison.Ordinal))
                    remainder = " " + pieces[i];
                else
                    perRoll.Add(pieces[i]);
            }
            string joined = string.Join(" ", perRoll).Trim();
            if (joined.StartsWith("+ ", StringComparison.Ordinal))
                joined = joined.Substring(2);
            else if (joined.StartsWith("- ", StringComparison.Ordinal))
                joined = "-" + joined.Substring(2);
            string group = perRoll.Count == 0 ? string.Empty : $" + {mult} × ({joined})";
            return $"CRITICAL ×{mult}! {DamageRollBreakdown.SourceName}: {dicePiece}{group}{remainder}{sneakSuffix} = {shownDamage} damage";
        }

        string coreExpression = (dicePiece + " " + string.Join(" ", pieces)).Trim();
        return $"{DamageRollBreakdown.SourceName}: {coreExpression}{sneakSuffix} = {shownDamage} damage";
    }

    public string GetDetailedSummary()
    {
        if (IsPlainMiss)
            return PlainMissText();
        var sb = new StringBuilder();
        string attackerName = Attacker.Stats.CharacterName;
        string defenderName = Defender.Stats.CharacterName;

        string weaponNote = !string.IsNullOrEmpty(WeaponName) ? $" with {WeaponName}" : "";
        string attackType = IsRangedAttack ? "ranged" : "melee";
        string aooNote = IsAttackOfOpportunity ? " [ATTACK OF OPPORTUNITY]" : "";

        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"{PartyLog.Who(Attacker, attackerName)} attacks {PartyLog.Who(Defender, defenderName)}{weaponNote} ({attackType}){aooNote}");

        if (!string.IsNullOrEmpty(WeaponName))
            sb.AppendLine($"  Weapon: {WeaponName} ({attackType})");

        string damageModeLabel = AttackDamageMode == AttackDamageMode.Nonlethal ? "Nonlethal" : "Lethal";
        sb.AppendLine($"  Damage Mode: {damageModeLabel}");
        if (DamageModeAttackPenalty != 0)
        {
            string sourceLabel = string.IsNullOrEmpty(DamageModePenaltySource) ? "damage mode" : DamageModePenaltySource;
            sb.AppendLine($"  Damage Mode Penalty: {FormatModLine(DamageModeAttackPenalty, sourceLabel)}");
        }

        if (IsRangedAttack)
        {
            string penaltyStr = RangePenalty == 0 ? "no penalty" : $"{RangePenalty} penalty";
            sb.AppendLine($"  Range: {RangeDistanceFeet} ft ({RangeDistanceSquares} squares) - Increment {RangeIncrementNumber}, {penaltyStr}");
        }

        var activeFeats = new List<string>();
        if (PowerAttackValue > 0) activeFeats.Add($"Power Attack (-{PowerAttackValue} atk/+{PowerAttackDamageBonus} dmg)");
        if (RapidShotActive) activeFeats.Add("Rapid Shot (-2 all attacks)");
        if (PointBlankShotActive) activeFeats.Add("Point Blank Shot (+1 atk/+1 dmg)");
        if (WeaponFocusBonus > 0) activeFeats.Add($"Weapon Focus (+{WeaponFocusBonus} atk)");
        if (WeaponSpecBonus > 0) activeFeats.Add($"Weapon Spec (+{WeaponSpecBonus} dmg)");
        if (WeaponEnhancementAttackBonus > 0 || WeaponEnhancementDamageBonus > 0)
        {
            string attackText = WeaponEnhancementAttackBonus > 0 ? $"+{WeaponEnhancementAttackBonus} atk" : null;
            string damageText = WeaponEnhancementDamageBonus > 0 ? $"+{WeaponEnhancementDamageBonus} dmg" : null;
            string combined = attackText;
            if (!string.IsNullOrEmpty(damageText))
                combined = string.IsNullOrEmpty(combined) ? damageText : $"{combined}/{damageText}";
            activeFeats.Add($"Weapon Enhancement ({combined})");
        }
        if (CombatExpertisePenalty != 0) activeFeats.Add($"Combat Expertise ({CombatExpertisePenalty} atk{PartyLog.Ac(Attacker, $"/+{-CombatExpertisePenalty} AC")})");
        if (FightingDefensivelyAttackPenalty != 0) activeFeats.Add($"Fighting Defensively ({FightingDefensivelyAttackPenalty} atk{PartyLog.Ac(Attacker, $"/+{TotalDefenseRules.FightingDefensivelyDodgeBonus(Attacker != null ? Attacker.Stats : null)} AC")})"); // +3 with 5 Tumble ranks (CMB-204)
        if (ShootingIntoMeleePenalty != 0) activeFeats.Add($"Shooting into melee ({ShootingIntoMeleePenalty} atk)");
        if (PreciseShotNegated) activeFeats.Add("Precise Shot (no shooting-into-melee penalty)");
        if (AidAnotherAttackBonus > 0) activeFeats.Add($"Aid Another (+{AidAnotherAttackBonus} atk)");
        if (AidAnotherTargetAcBonus > 0) activeFeats.Add($"Target Aided{PartyLog.Ac(Defender, $" (+{AidAnotherTargetAcBonus} AC)")}");
        if (AttackDamageMode == AttackDamageMode.Nonlethal) activeFeats.Add("Nonlethal attack mode");
        if (activeFeats.Count > 0)
            sb.AppendLine($"  Active Feats: {string.Join(", ", activeFeats)}");

        if (IsFlanking)
            sb.AppendLine($"  Flanking: Yes (with {FlankingPartnerName}, +{FlankingBonus})");
        if (FightingDefensivelyACBonus != 0)
            sb.AppendLine($"  Defender stance: Fighting Defensively{PartyLog.Ac(Defender, $" (+{FightingDefensivelyACBonus} AC)")}");
        if (AidAnotherTargetAcBonus > 0)
            sb.AppendLine($"  Defender aided{PartyLog.Ac(Defender, $": +{AidAnotherTargetAcBonus} AC vs this attack")}");
        if (GrappleDexDeniedToAc > 0)
            sb.AppendLine($"  Grapple: defender loses {PartyLog.Ac(Defender, $"+{GrappleDexDeniedToAc} ")}DEX bonus to AC vs non-grappled attacker");
        else if (!string.IsNullOrEmpty(GrappleDexRuleNote))
            sb.AppendLine($"  Grapple: {GrappleDexRuleNote}");
        if (FeintDexDeniedToAc > 0)
            sb.AppendLine($"  Feint: defender loses {PartyLog.Ac(Defender, $"+{FeintDexDeniedToAc} ")}DEX bonus to AC");
        else if (!string.IsNullOrEmpty(FeintWindowNote))
            sb.AppendLine($"  Feint: {FeintWindowNote}");
        if (ProtectionDeflectionBonusToAc > 0)
        {
            string sourceName = string.IsNullOrEmpty(ProtectionSourceName) ? "Protection from Alignment" : ProtectionSourceName;
            sb.AppendLine("  " + PartyLog.Ac(Defender, $"{sourceName}: +{ProtectionDeflectionBonusToAc} deflection AC vs this attacker"));
            sb.AppendLine("  " + PartyLog.Ac(Defender, "COMPARISON: A non-opposed attacker making the same roll would target the defender's normal AC."));
        }
        if (ProtectionSummonedBarrierBlocked && !string.IsNullOrEmpty(ProtectionBarrierNote))
            sb.AppendLine($"  Barrier: {ProtectionBarrierNote}");
        if (!string.IsNullOrEmpty(SpecialAttackNote))
            sb.AppendLine($"  Special: {SpecialAttackNote}");

        sb.AppendLine();
        sb.AppendLine("  Attack Roll:");
        sb.AppendLine($"    <color=#8FD3FF>{BuildCompactAttackRollFormula()}</color>");
        sb.AppendLine($"    Roll: d20 = {DieRoll}");

        string abilityName = !string.IsNullOrEmpty(BreakdownAbilityName) ? BreakdownAbilityName : "STR";
        if (BreakdownBAB != 0) sb.AppendLine($"    {FormatModLine(BreakdownBAB, "base attack bonus")}");
        if (BreakdownAbilityMod != 0) sb.AppendLine($"    {FormatModLine(BreakdownAbilityMod, abilityName)}");
        if (SizeAttackBonus != 0) sb.AppendLine($"    {FormatModLine(SizeAttackBonus, "size")}");
        if (IsFlanking && FlankingBonus != 0) sb.AppendLine($"    {FormatModLine(FlankingBonus, "flanking")}");
        if (RacialAttackBonus != 0) sb.AppendLine($"    {FormatModLine(RacialAttackBonus, "racial")}");
        if (PowerAttackValue > 0) sb.AppendLine($"    {FormatModLine(-PowerAttackValue, "Power Attack")}");
        if (RapidShotActive) sb.AppendLine($"    {FormatModLine(-2, "Rapid Shot")}");
        if (PointBlankShotActive) sb.AppendLine($"    {FormatModLine(1, "Point Blank Shot")}");
        if (WeaponFocusBonus > 0) sb.AppendLine($"    {FormatModLine(WeaponFocusBonus, "Weapon Focus")}");
        if (WeaponEnhancementAttackBonus > 0) sb.AppendLine($"    {FormatModLine(WeaponEnhancementAttackBonus, "weapon enhancement")}");
        if (CombatExpertisePenalty != 0) sb.AppendLine($"    {FormatModLine(CombatExpertisePenalty, "Combat Expertise")}");
        if (FightingDefensivelyAttackPenalty != 0) sb.AppendLine($"    {FormatModLine(FightingDefensivelyAttackPenalty, "Fighting Defensively")}");
        if (ShootingIntoMeleePenalty != 0) sb.AppendLine($"    {FormatModLine(ShootingIntoMeleePenalty, "shooting into melee")}");
        if (PreciseShotNegated) sb.AppendLine("    + 0 (Precise Shot negates shooting into melee penalty)");
        if (AidAnotherAttackBonus > 0) sb.AppendLine($"    {FormatModLine(AidAnotherAttackBonus, "Aid Another")}");
        if (DamageModeAttackPenalty != 0)
        {
            string sourceLabel = string.IsNullOrEmpty(DamageModePenaltySource) ? "damage mode" : DamageModePenaltySource;
            sb.AppendLine($"    {FormatModLine(DamageModeAttackPenalty, sourceLabel)}");
        }
        if (IsRangedAttack && RangePenalty != 0) sb.AppendLine($"    {FormatModLine(RangePenalty, "range")}");
        if (IsDualWieldAttack && BreakdownDualWieldPenalty != 0)
            sb.AppendLine($"    {FormatModLine(BreakdownDualWieldPenalty, IsOffHandAttack ? "off-hand penalty" : "dual wield penalty")}");
        if (WeaponNonProficiencyPenalty != 0)
            sb.AppendLine($"    {FormatModLine(WeaponNonProficiencyPenalty, "weapon non-proficiency")}");
        if (ArmorNonProficiencyPenalty != 0)
            sb.AppendLine($"    {FormatModLine(ArmorNonProficiencyPenalty, "armor/shield non-proficiency")}");

        if (AttackBuffDebuffModifiers != null && AttackBuffDebuffModifiers.Count > 0)
        {
            sb.AppendLine("    Buffs/Debuffs:");
            for (int i = 0; i < AttackBuffDebuffModifiers.Count; i++)
            {
                AttackModifierBreakdownEntry entry = AttackBuffDebuffModifiers[i];
                sb.AppendLine($"      {FormatModLine(entry.Value, entry.Label)}");
            }
        }

        string critNote = NaturalTwenty ? " (NATURAL 20!)" : NaturalOne ? " (NATURAL 1!)" : "";
        sb.AppendLine($"    = {TotalRoll}{VsAc} - {(Hit ? "HIT!" : "MISS!")}{critNote}");

        if (ConcealmentMissChance > 0)
        {
            string concealDesc = string.IsNullOrWhiteSpace(ConcealmentDescription)
                ? "Concealment"
                : ConcealmentDescription;
            string concealmentOutcome = MissedDueToConcealment ? "MISS!" : "HIT!";
            sb.AppendLine($"  Concealment check: 1d100({ConcealmentRollText}) - {concealmentOutcome} ({concealDesc})");
        }

        if (IsCritThreat)
        {
            string threatRange = CritThreatMin < 20 ? $"{CritThreatMin}-20" : "20";
            string confModStr = CharacterStats.FormatMod(ConfirmationTotal - ConfirmationRoll);
            if (CritImmunityPrevented)
                sb.AppendLine($"  Confirmation: d20 = {ConfirmationRoll} {confModStr} = {ConfirmationTotal}{VsAc} - "
                    + (CritEffectsOnly
                        ? "confirmed, but the target is immune to critical hits: normal damage, critical-hit weapon effects only"
                        : "not confirmed" + PartyLog.Hide(Defender, PartyLog.Kind.Defense, "; the target is immune to critical hits: normal damage"))); // it did not show
            else if (CritConfirmed)
                sb.AppendLine($"  Confirmation: d20 = {ConfirmationRoll} {confModStr} = {ConfirmationTotal}{VsAc} - CONFIRMED! (×{CritMultiplier})");
            else
                sb.AppendLine($"  Confirmation: d20 = {ConfirmationRoll} {confModStr} = {ConfirmationTotal}{VsAc} - Not confirmed");
        }

        if (Hit)
        {
            sb.AppendLine();
            sb.AppendLine("  Damage:");
            sb.AppendLine($"    <b><color=#FFF29A>{BuildCompactDamageFormula()}</color></b>");
            string diceStr = !string.IsNullOrEmpty(BaseDamageDiceStr) ? BaseDamageDiceStr : "?";

            AppendDamageTermLines(sb, "    ", diceStr, abilityName);

            if (SneakAttackApplied)
            {
                string trigger = string.IsNullOrEmpty(SneakAttackTriggerReason) ? "" : $" [{SneakAttackTriggerReason}]";
                sb.AppendLine($"    Includes sneak attack: +{SneakAttackDamage} ({SneakAttackDice}d6){trigger}");
            }
            int rawSubtotal = RawTotalDamage > 0 ? RawTotalDamage : (Damage + SneakAttackDamage);
            sb.AppendLine($"    = {rawSubtotal} raw damage{(string.IsNullOrEmpty(DamageTypeSummary) ? "" : $" ({DamageTypeSummary})")}");
            if (!string.IsNullOrEmpty(MitigationSummary)) sb.AppendLine("    " + PartyLog.Mitigation(Defender, MitigationSummary, rawSubtotal, TotalDamage));
            sb.AppendLine($"    = {TotalDamage} final damage");

            if (DefenderHPBefore > 0 || DefenderHPAfter >= 0)
                sb.AppendLine("  " + PartyLog.HpChange(Defender, Defender.Stats.CharacterName, DefenderHPBefore, DefenderHPAfter));
            if (TargetKilled)
                sb.AppendLine($"  {PartyLog.Who(Defender)} has been slain!");
        }

        sb.Append("═══════════════════════════════════");
        return sb.ToString();
    }

    public string GetAttackBreakdown(string label)
    {
        if (IsPlainMiss)
            return $"  {label}: {PlainMissText()}";
        var sb = new StringBuilder();
        sb.AppendLine($"  {label}:");
        sb.AppendLine($"    <color=#8FD3FF>{BuildCompactAttackRollFormula()}</color>");
        sb.AppendLine($"    Roll: d20 = {DieRoll}");
        sb.AppendLine($"      Damage mode: {(AttackDamageMode == AttackDamageMode.Nonlethal ? "Nonlethal" : "Lethal")}");
        if (GrappleDexDeniedToAc > 0)
            sb.AppendLine($"      Defender grappled{PartyLog.Ac(Defender, $": -{GrappleDexDeniedToAc} DEX to AC vs this attacker")}");
        else if (!string.IsNullOrEmpty(GrappleDexRuleNote))
            sb.AppendLine($"      {GrappleDexRuleNote}");
        if (ProtectionDeflectionBonusToAc > 0)
        {
            string sourceName = string.IsNullOrEmpty(ProtectionSourceName) ? "Protection from Alignment" : ProtectionSourceName;
            sb.AppendLine("      " + PartyLog.Ac(Defender, $"{sourceName}: +{ProtectionDeflectionBonusToAc} deflection AC"));
        }
        if (ProtectionSummonedBarrierBlocked && !string.IsNullOrEmpty(ProtectionBarrierNote))
            sb.AppendLine($"      Barrier: {ProtectionBarrierNote}");
        if (!string.IsNullOrEmpty(SpecialAttackNote))
            sb.AppendLine($"      Special: {SpecialAttackNote}");

        if (BreakdownBAB != 0) sb.AppendLine($"      {FormatModLine(BreakdownBAB, "BAB")}");
        if (BreakdownAbilityMod != 0) sb.AppendLine($"      {FormatModLine(BreakdownAbilityMod, string.IsNullOrEmpty(BreakdownAbilityName) ? "STR" : BreakdownAbilityName)}");
        if (SizeAttackBonus != 0) sb.AppendLine($"      {FormatModLine(SizeAttackBonus, "size")}");
        if (IsFlanking && FlankingBonus != 0) sb.AppendLine($"      {FormatModLine(FlankingBonus, "flanking")}");
        if (RacialAttackBonus != 0) sb.AppendLine($"      {FormatModLine(RacialAttackBonus, "racial")}");
        if (PowerAttackValue > 0) sb.AppendLine($"      {FormatModLine(-PowerAttackValue, "Power Attack")}");
        if (RapidShotActive) sb.AppendLine($"      {FormatModLine(-2, "Rapid Shot")}");
        if (PointBlankShotActive) sb.AppendLine($"      {FormatModLine(1, "Point Blank Shot")}");
        if (WeaponFocusBonus > 0) sb.AppendLine($"      {FormatModLine(WeaponFocusBonus, "Weapon Focus")}");
        if (WeaponEnhancementAttackBonus > 0) sb.AppendLine($"      {FormatModLine(WeaponEnhancementAttackBonus, "weapon enhancement")}");
        if (CombatExpertisePenalty != 0) sb.AppendLine($"      {FormatModLine(CombatExpertisePenalty, "Combat Expertise")}");
        if (FightingDefensivelyAttackPenalty != 0) sb.AppendLine($"      {FormatModLine(FightingDefensivelyAttackPenalty, "Fighting Defensively")}");
        if (ShootingIntoMeleePenalty != 0) sb.AppendLine($"      {FormatModLine(ShootingIntoMeleePenalty, "shooting into melee")}");
        if (PreciseShotNegated) sb.AppendLine("      + 0 (Precise Shot negates shooting into melee penalty)");
        if (AidAnotherAttackBonus > 0) sb.AppendLine($"      {FormatModLine(AidAnotherAttackBonus, "Aid Another")}");
        if (DamageModeAttackPenalty != 0)
        {
            string sourceLabel = string.IsNullOrEmpty(DamageModePenaltySource) ? "damage mode" : DamageModePenaltySource;
            sb.AppendLine($"      {FormatModLine(DamageModeAttackPenalty, sourceLabel)}");
        }
        if (IsRangedAttack && RangePenalty != 0) sb.AppendLine($"      {FormatModLine(RangePenalty, "range")}");
        if (IsDualWieldAttack && BreakdownDualWieldPenalty != 0)
            sb.AppendLine($"      {FormatModLine(BreakdownDualWieldPenalty, IsOffHandAttack ? "off-hand penalty" : "dual wield penalty")}");
        if (WeaponNonProficiencyPenalty != 0)
            sb.AppendLine($"      {FormatModLine(WeaponNonProficiencyPenalty, "weapon non-proficiency")}");
        if (ArmorNonProficiencyPenalty != 0)
            sb.AppendLine($"      {FormatModLine(ArmorNonProficiencyPenalty, "armor/shield non-proficiency")}");

        if (AttackBuffDebuffModifiers != null && AttackBuffDebuffModifiers.Count > 0)
        {
            sb.AppendLine("      Buffs/Debuffs:");
            for (int i = 0; i < AttackBuffDebuffModifiers.Count; i++)
            {
                AttackModifierBreakdownEntry entry = AttackBuffDebuffModifiers[i];
                sb.AppendLine($"        {FormatModLine(entry.Value, entry.Label)}");
            }
        }

        string critNote = NaturalTwenty ? " (NATURAL 20!)" : NaturalOne ? " (NATURAL 1!)" : "";
        sb.AppendLine($"      = {TotalRoll}{VsAc} - {(Hit ? "HIT!" : "MISS!")}{critNote}");

        if (ConcealmentMissChance > 0)
        {
            string concealDesc = string.IsNullOrWhiteSpace(ConcealmentDescription) ? "Concealment" : ConcealmentDescription;
            string concealmentOutcome = MissedDueToConcealment ? "MISS!" : "HIT!";
            sb.AppendLine($"      Concealment check: 1d100({ConcealmentRollText}) - {concealmentOutcome} ({concealDesc})");
        }

        if (Hit)
        {
            sb.AppendLine();
            sb.AppendLine($"    <b><color=#FFF29A>{BuildCompactDamageFormula()}</color></b>");
            sb.AppendLine("    Damage:");
            AppendDamageTermLines(sb, "      ", !string.IsNullOrEmpty(BaseDamageDiceStr) ? BaseDamageDiceStr : "?", "ability");

            if (SneakAttackApplied)
            {
                string trigger = string.IsNullOrEmpty(SneakAttackTriggerReason) ? "" : $" [{SneakAttackTriggerReason}]";
                sb.AppendLine($"      Includes sneak attack: +{SneakAttackDamage} ({SneakAttackDice}d6){trigger}");
            }

            int rawSubtotal = RawTotalDamage > 0 ? RawTotalDamage : (Damage + SneakAttackDamage);
            sb.AppendLine($"      = {rawSubtotal} raw damage{(string.IsNullOrEmpty(DamageTypeSummary) ? "" : $" ({DamageTypeSummary})")}");
            if (!string.IsNullOrEmpty(MitigationSummary)) sb.AppendLine("      " + PartyLog.Mitigation(Defender, MitigationSummary, rawSubtotal, TotalDamage));
            sb.AppendLine($"      = {TotalDamage} final damage");
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// The weapon dice line and one line per static damage term (CMB-003), so the listed lines add up to the weapon
    /// damage before riders. A confirmed critical rolls the dice and every term the multiplier number of times
    /// (PHB p.134, p.140; CMB-004): it lists each roll's dice, then each term times the multiplier.
    /// </summary>
    private void AppendDamageTermLines(StringBuilder sb, string indent, string diceStr, string abilityName)
    {
        int rolls = DamageRollCount;
        if (CritConfirmed)
        {
            sb.AppendLine($"{indent}Critical ×{rolls}: weapon damage rolled {rolls} times, every modifier on each roll");
            if (HasWeaponDamageRoll && WeaponDamageRoll.DicePerRoll != null && WeaponDamageRoll.DicePerRoll.Length == rolls)
            {
                var each = new List<string>(rolls);
                for (int i = 0; i < rolls; i++)
                    each.Add($"{WeaponDamageRoll.DicePerRollLabel}({WeaponDamageRoll.DicePerRoll[i]})");
                sb.AppendLine($"{indent}{string.Join(" + ", each)} = {BaseDamageRoll} ({DamageDiceShown})");
            }
            else
            {
                sb.AppendLine($"{indent}{(string.IsNullOrWhiteSpace(CritDamageDice) ? diceStr : CritDamageDice)} = {BaseDamageRoll}");
            }
        }
        else
        {
            sb.AppendLine($"{indent}{diceStr} = {BaseDamageRoll}");
        }

        if (HasWeaponDamageBonus)
        {
            List<AttackModifierBreakdownEntry> terms = WeaponDamageBonus.GetTerms();
            for (int i = 0; i < terms.Count; i++)
            {
                if (rolls > 1)
                    sb.AppendLine($"{indent}{FormatModLine(terms[i].Value * rolls, terms[i].Label + " " + CharacterStats.FormatMod(terms[i].Value) + " ×" + rolls)}");
                else
                    sb.AppendLine($"{indent}{FormatModLine(terms[i].Value, terms[i].Label)}");
            }
            int weaponTotal = BaseDamageRoll + WeaponDamageBonus.Total * rolls;
            if (weaponTotal != Damage)
                sb.AppendLine($"{indent}= {Damage} weapon damage ({(weaponTotal < 1 ? "minimum 1" : "other effects")})");
            return;
        }

        if (DamageModifier != 0)
            sb.AppendLine($"{indent}{FormatModLine(DamageModifier, string.IsNullOrEmpty(DamageModifierDesc) ? abilityName : DamageModifierDesc)}");
        else if (!string.IsNullOrWhiteSpace(DamageModifierDesc) && DamageModifierDesc.IndexOf("no STR", StringComparison.OrdinalIgnoreCase) >= 0)
            sb.AppendLine($"{indent}+ 0 (no STR modifier)");
        if (PowerAttackDamageBonus > 0) sb.AppendLine($"{indent}{FormatModLine(PowerAttackDamageBonus, "Power Attack")}");
        if (PointBlankShotActive) sb.AppendLine($"{indent}{FormatModLine(1, "Point Blank Shot")}");
        if (WeaponSpecBonus > 0) sb.AppendLine($"{indent}{FormatModLine(WeaponSpecBonus, "Weapon Spec")}");
        if (WeaponEnhancementDamageBonus > 0) sb.AppendLine($"{indent}{FormatModLine(WeaponEnhancementDamageBonus, "weapon enhancement")}");
    }

    private static string FormatModLine(int value, string label)
    {
        return value >= 0 ? $"+ {value} ({label})" : $"- {-value} ({label})";
    }
}