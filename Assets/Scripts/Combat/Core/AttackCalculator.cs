using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// Per-attack modifier breakdown shared by every weapon attack path (CMB-043)
// ============================================================================

/// <summary>
/// Every term of one weapon attack roll's modifier, built by
/// CharacterController.BuildAttackBonus and used by Attack, FullAttack (iterative and
/// natural; a flurry of blows is a FullAttack with the flurry steps; an off-hand step is an Attack), and since CMB-087 PerformRakeAttacks,
/// ResolveAttackWhileGrappling and ResolveUseOpponentWeapon, so all of them add the same terms.
/// Terms resolved inside PerformSingleAttackWithCrit (weapon enhancement or masterwork,
/// True Strike, invisible attacker, helpless or blinded target, bane, Destruction smite)
/// are not part of this struct. The damage roll's terms are <see cref="WeaponDamageBreakdown"/> (CMB-003).
/// </summary>
public struct AttackBonusBreakdown
{
    /// <summary>Base attack bonus step for this attack (BAB, an iterative step or a progressive-pool override).</summary>
    public int BaseAttackBonus;
    /// <summary>Penalty tied to the attack's place in a sequence: two-weapon fighting, secondary natural attack, Manyshot, Mobility AoO (the flurry penalty is <see cref="FlurryPenalty"/>).</summary>
    public int SequenceModifier;
    /// <summary>Combat-log label for SequenceModifier (empty when the caller shows it another way).</summary>
    public string SequenceLabel;
    /// <summary>
    /// The flurry of blows penalty (PHB p.40): on every attack of the round the monk flurries, and on her attacks of
    /// opportunity until her next turn (CharacterStats.FlurryOfBlowsAttackPenalty while AttackPool.IsFlurryOfBlows; CHR-003).
    /// </summary>
    public int FlurryPenalty;
    /// <summary>Ability modifier on the attack roll: DEX for ranged attacks and Weapon Finesse, otherwise STR (PHB p.134, p.102).</summary>
    public int AbilityMod;
    public string AbilityName;
    public int SizeModifier;
    public int FlankingBonus;
    public int RacialBonus;
    public int RangePenalty;
    public int MountedRangedPenalty;
    /// <summary>Feat terms (Power Attack, Point Blank Shot, Weapon Focus, Combat Expertise, Rapid Shot) plus Improved Critical.</summary>
    public AttackCalculator.FeatModifiers Feats;
    public int PronePenalty;
    public int FightingDefensivelyPenalty;
    public int ShootingIntoMeleePenalty;
    public bool PreciseShotNegated;
    public int WeaponNonProficiencyPenalty;
    public int ArmorNonProficiencyPenalty;
    /// <summary>
    /// CharacterStats.EffectAttackBonus: the typed effect bonuses and penalties on attack rolls (Bless, Heroism, Divine
    /// Favor, Prayer, Inspire Courage, the charge's +2 on a pounce, Bane), stacked by the PHB rules (BonusStacking).
    /// </summary>
    public int MoraleBonus;
    /// <summary>CharacterStats.ConditionAttackPenalty (Shaken, Sickened, Haste, Slow and other conditions).</summary>
    public int ConditionModifier;
    public int AidAnotherBonus;
    public int DamageModePenalty;
    public int SolidFogPenalty;
    public int WondrousBowAttackBonus;
    public int MagicStoneBonus;
    /// <summary>
    /// +1 on a melee attack from higher ground (PHB p.151, R14): the bottom of the attacker's space is above the bottom of
    /// its target's (delegated RAW reading DR14, batch 16 step 4; <see cref="VerticalGeometry.MeleeHigherGroundBonus"/>).
    /// </summary>
    public int HigherGroundBonus;
    /// <summary>A bonus for this one attack only, such as a template smite's attack bonus; listed under <see cref="SituationalLabel"/>.</summary>
    public int SituationalBonus;
    public string SituationalLabel;
    /// <summary>Weapon threat range after Improved Critical.</summary>
    public int CritThreatMin;
    public int CritMultiplier;

    /// <summary>The modifier passed to the attack roll.</summary>
    public int Total =>
        BaseAttackBonus + SequenceModifier + FlurryPenalty + AbilityMod + SizeModifier + FlankingBonus + RacialBonus
        + RangePenalty + MountedRangedPenalty + Feats.TotalFeatAttackModifier
        + PronePenalty + FightingDefensivelyPenalty + ShootingIntoMeleePenalty
        + WeaponNonProficiencyPenalty + ArmorNonProficiencyPenalty + MoraleBonus + ConditionModifier
        + AidAnotherBonus + DamageModePenalty + SolidFogPenalty + WondrousBowAttackBonus + MagicStoneBonus
        + HigherGroundBonus + SituationalBonus;

    /// <summary>BAB step + ability + size + sequence and flurry penalties: the figure shown in attack labels such as "Attack 2 (+6)".</summary>
    public int LabelBonus => BaseAttackBonus + SequenceModifier + FlurryPenalty + AbilityMod + SizeModifier;

    /// <summary>
    /// Copies the terms onto a CombatResult so its attack breakdown lists exactly what was added.
    /// Morale and condition terms are listed by PerformSingleAttackWithCrit (AttachAttackBuffDebuffBreakdown).
    /// Call after PerformSingleAttackWithCrit. Callers that show SequenceModifier as the
    /// dual-wield/off-hand entry set SequenceLabel empty and fill BreakdownDualWieldPenalty themselves.
    /// </summary>
    public void ApplyToResult(CombatResult result, RangeInfo rangeInfo)
    {
        if (result == null)
            return;

        result.BreakdownBAB = BaseAttackBonus;
        result.BreakdownAbilityMod = AbilityMod;
        result.BreakdownAbilityName = AbilityName;
        result.SizeAttackBonus = SizeModifier;
        result.RacialAttackBonus = RacialBonus;
        result.PowerAttackValue = Feats.PowerAttackPenalty != 0 ? -Feats.PowerAttackPenalty : 0;
        result.RapidShotActive = Feats.RapidShotActive;
        result.PointBlankShotActive = Feats.PointBlankShotActive;
        result.WeaponFocusBonus = Feats.WeaponFocusBonus;
        result.CombatExpertisePenalty = Feats.CombatExpertisePenalty;
        result.FightingDefensivelyAttackPenalty = FightingDefensivelyPenalty;
        result.ShootingIntoMeleePenalty = ShootingIntoMeleePenalty;
        result.PreciseShotNegated = PreciseShotNegated;
        result.AidAnotherAttackBonus = AidAnotherBonus;
        result.WeaponNonProficiencyPenalty = WeaponNonProficiencyPenalty;
        result.ArmorNonProficiencyPenalty = ArmorNonProficiencyPenalty;
        // The damage terms (Power Attack, Weapon Specialization, ...) are set by PerformSingleAttackWithCrit from
        // the attack's WeaponDamageBreakdown (CMB-003).

        if (rangeInfo != null && !rangeInfo.IsMelee && rangeInfo.IsInRange)
        {
            result.IsRangedAttack = true;
            result.RangeDistanceFeet = rangeInfo.DistanceFeet;
            result.RangeDistanceSquares = rangeInfo.SquareDistance;
            result.RangeIncrementNumber = rangeInfo.IncrementNumber;
            result.RangePenalty = rangeInfo.Penalty;
        }

        // Terms CombatResult has no dedicated field for.
        if (SequenceModifier != 0 && !string.IsNullOrEmpty(SequenceLabel))
            result.AddAttackBuffDebuffModifier(SequenceLabel, SequenceModifier);
        result.AddAttackBuffDebuffModifier("Flurry of Blows", FlurryPenalty);
        result.AddAttackBuffDebuffModifier("prone", PronePenalty);
        result.AddAttackBuffDebuffModifier("mounted ranged", MountedRangedPenalty);
        result.AddAttackBuffDebuffModifier("Solid Fog", SolidFogPenalty);
        result.AddAttackBuffDebuffModifier("Bracers of Archery", WondrousBowAttackBonus);
        result.AddAttackBuffDebuffModifier("Magic Stone", MagicStoneBonus);
        result.AddAttackBuffDebuffModifier("higher ground", HigherGroundBonus);
        if (SituationalBonus != 0)
            result.AddAttackBuffDebuffModifier(string.IsNullOrWhiteSpace(SituationalLabel) ? "situational" : SituationalLabel, SituationalBonus);
    }
}

// ============================================================================
// Per-hit weapon damage modifier shared by every weapon damage roll (CMB-003)
// ============================================================================

/// <summary>
/// Every static term of one weapon, natural or unarmed damage roll, built by
/// CharacterController.BuildWeaponDamageBonus and added by PerformSingleAttackWithCrit (every weapon
/// attack path: Attack (the off-hand step too), FullAttack, FlurryOfBlows, rake, the grapple weapon attacks),
/// coup de grace, sunder and grapple damage, so they all add the same terms (CMB-003; the attack
/// roll's counterpart is <see cref="AttackBonusBreakdown"/>, CMB-043). The weapon dice and the extra
/// dice that are never multiplied (sneak attack, energy, alignment and bane riders, specific-item
/// effects) stay with the caller. The weapon dice and these terms are rolled together by
/// <see cref="WeaponDamageRoll"/>, once on a normal hit and the critical multiplier number of times on
/// a confirmed critical (PHB p.134 and p.140; CMB-004). Mount attacks and the Confused self-attack
/// still roll their own damage without it (CMB-162).
/// Rules applied: PHB p.134 (Strength to melee, thrown and sling damage; 1/2 in the off hand,
/// 1-1/2 two-handed, a penalty applied in full and never halved or multiplied, owner interpretation 2026-10-11,
/// CMB-161; a bow takes only a penalty, a composite bow its rating), PHB p.41 (full Strength in a flurry), MM p.312 (a
/// natural attack's Strength share, with the same penalty rule),
/// PHB p.98 (Power Attack, Point Blank Shot), p.102 (Weapon Specialization), p.29 (Inspire Courage),
/// p.264 (Prayer), p.224 (Divine Favor), p.250 (Magic Fang), p.186 (Destruction domain smite, melee
/// only), p.47 (a ranger's favored enemy bonus), DMG p.224 (bane: +2 enhancement against its foe), DMG p.301 (Sickened: -2 weapon damage),
/// DMG p.250 (Bracers of Archery), PHB p.281 (Solid Fog), DMG p.283 (alchemical silver -1).
/// Effect bonuses of every type are in MoraleBonus, already stacked by type (CharacterStats.EffectWeaponDamageBonus).
/// </summary>
public struct WeaponDamageBreakdown
{
    /// <summary>Strength share (or none) by the weapon's hand rule or the natural attack's (MM p.312).</summary>
    public int StrengthBonus;
    /// <summary>"STR", "1.5× STR", "0.5× STR", "composite +2", "no STR modifier", ... (CharacterStats.GetDamageModifierDescription).</summary>
    public string StrengthLabel;
    /// <summary>The weapon adds no Strength or Power Attack to damage (torch, ItemData.NoStrengthToDamage).</summary>
    public bool StrengthSuppressed;
    /// <summary>The attack profile's own flat damage (ItemData.BonusDamage, Magic Stone's +1, a sunder's natural bonus).</summary>
    public int WeaponBonus;
    public string WeaponBonusLabel;
    /// <summary>The weapon's enhancement bonus to damage (ItemData.GetEnhancementDamageBonus).</summary>
    public int EnhancementBonus;
    /// <summary>A bane weapon's +2 effective enhancement against its designated foe (DMG p.224); set by PerformSingleAttackWithCrit, which knows the target.</summary>
    public int BaneBonus;
    /// <summary>Special material modifier (alchemical silver -1; ItemData.MaterialDamageModifier).</summary>
    public int MaterialModifier;
    public int PowerAttackBonus;
    public int PointBlankShotBonus;
    public int WeaponSpecializationBonus;
    /// <summary>
    /// CharacterStats.EffectWeaponDamageBonus: Inspire Courage, Prayer, Divine Favor, Magic Fang and other effects,
    /// stacked by type (two luck bonuses give the better one). The term is labelled by the sources that count
    /// ("Divine Favor, Inspire Courage"), since the types differ.
    /// </summary>
    public int MoraleBonus;
    public string MoraleLabel;
    /// <summary>Conditions that change weapon damage rolls (Sickened -2; CharacterStats.ConditionWeaponDamageModifier).</summary>
    public int ConditionModifier;
    public string ConditionLabel;
    /// <summary>Solid Fog's melee damage penalty.</summary>
    public int SolidFogPenalty;
    /// <summary>Bracers of Archery competence bonus, bows only.</summary>
    public int BracersOfArcheryBonus;
    /// <summary>Destruction domain smite (cleric level); set by PerformSingleAttackWithCrit for the smiting attack only.</summary>
    public int DestructionSmiteBonus;
    /// <summary>
    /// A paladin's Smite Evil (paladin level) or a template smite (Hit Dice, up to +20) against a smite foe; set by
    /// PerformSingleAttackWithCrit for the smiting attack only (SmiteRules; PHB p.44, MM p.31, p.107; CHR-020).
    /// </summary>
    public int SmiteBonus;
    /// <summary>"Smite Evil" or "Smite Good".</summary>
    public string SmiteLabel;
    /// <summary>
    /// A ranger's favored enemy bonus against this target (PHB p.47; RangerRules.FavoredEnemyDamageBonus, CHR-020): set
    /// by PerformSingleAttackWithCrit, coup de grace and grapple damage, which know the target. A flat bonus, so a
    /// critical hit multiplies it.
    /// </summary>
    public int FavoredEnemyBonus;
    /// <summary>A bonus for this one attack only, such as a template smite's damage; listed under <see cref="SituationalLabel"/>.</summary>
    public int SituationalBonus;
    public string SituationalLabel;
    /// <summary>The attack is a ranged attack (the path's own reading, not the weapon's range increment): no Solid Fog penalty, no Destruction smite (PHB p.186: a melee attack).</summary>
    public bool IsRangedAttack;
    /// <summary>
    /// A natural attack's physical damage types (NaturalAttackDefinition.GetPhysicalDamageTypes, MM p.312: a bite is
    /// bludgeoning, piercing and slashing, a claw piercing and slashing, a gore or sting piercing, a slam bludgeoning), set
    /// by CharacterController.BuildWeaponDamageBonus for a natural attack; None for a weapon or an unarmed strike. The hit's
    /// damage packet reads it (CharacterController.BuildWeaponHitPacket; combat basics step 6, CMB-140). Not a damage term.
    /// </summary>
    public DamageBypassTag NaturalDamageTypes;
    /// <summary>The attack is a natural attack (set with <see cref="NaturalDamageTypes"/>): not an unarmed attack for Stunning Fist (StunningFistRules; combat basics step 19). Not a damage term.</summary>
    public bool IsNaturalAttack;

    /// <summary>Power Attack, Point Blank Shot and Weapon Specialization.</summary>
    public int FeatBonus => PowerAttackBonus + PointBlankShotBonus + WeaponSpecializationBonus;

    /// <summary>The whole static modifier added to the damage roll.</summary>
    public int Total =>
        StrengthBonus + WeaponBonus + EnhancementBonus + BaneBonus + MaterialModifier + FeatBonus + MoraleBonus
        + ConditionModifier + SolidFogPenalty + BracersOfArcheryBonus + DestructionSmiteBonus + SmiteBonus + FavoredEnemyBonus
        + SituationalBonus;

    /// <summary>
    /// The non-zero terms in a fixed order, labelled for the combat log; their values add up to <see cref="Total"/>
    /// (minus the Strength term when <paramref name="includeStrength"/> is false). A suppressed Strength term is
    /// listed as "no STR modifier" with value 0.
    /// </summary>
    public List<AttackModifierBreakdownEntry> GetTerms(bool includeStrength = true)
    {
        var terms = new List<AttackModifierBreakdownEntry>();
        if (includeStrength)
        {
            if (StrengthBonus != 0)
                terms.Add(new AttackModifierBreakdownEntry(string.IsNullOrWhiteSpace(StrengthLabel) ? "STR" : StrengthLabel, StrengthBonus));
            else if (StrengthSuppressed)
                terms.Add(new AttackModifierBreakdownEntry("no STR modifier", 0));
        }
        AddTerm(terms, string.IsNullOrWhiteSpace(WeaponBonusLabel) ? "weapon" : WeaponBonusLabel, WeaponBonus);
        AddTerm(terms, "enhancement", EnhancementBonus);
        AddTerm(terms, "bane", BaneBonus);
        AddTerm(terms, "material", MaterialModifier);
        AddTerm(terms, "Power Attack", PowerAttackBonus);
        AddTerm(terms, "Point Blank Shot", PointBlankShotBonus);
        AddTerm(terms, "Weapon Specialization", WeaponSpecializationBonus);
        AddTerm(terms, string.IsNullOrWhiteSpace(MoraleLabel) ? "spell and morale bonuses" : MoraleLabel, MoraleBonus);
        AddTerm(terms, string.IsNullOrWhiteSpace(ConditionLabel) ? "conditions" : ConditionLabel, ConditionModifier);
        AddTerm(terms, "Solid Fog", SolidFogPenalty);
        AddTerm(terms, "Bracers of Archery", BracersOfArcheryBonus);
        AddTerm(terms, "Destruction smite", DestructionSmiteBonus);
        AddTerm(terms, string.IsNullOrWhiteSpace(SmiteLabel) ? "Smite" : SmiteLabel, SmiteBonus);
        AddTerm(terms, RangerRules.FavoredEnemyDamageLabel, FavoredEnemyBonus);
        AddTerm(terms, string.IsNullOrWhiteSpace(SituationalLabel) ? "situational" : SituationalLabel, SituationalBonus);
        return terms;
    }

    /// <summary>One line for logs, e.g. "STR +3, enhancement +1, Inspire Courage +1 = +5".</summary>
    public string Describe()
    {
        List<AttackModifierBreakdownEntry> terms = GetTerms();
        var parts = new List<string>(terms.Count);
        for (int i = 0; i < terms.Count; i++)
            parts.Add(terms[i].Label + " " + CharacterStats.FormatMod(terms[i].Value));
        string sum = CharacterStats.FormatMod(Total);
        return parts.Count == 0 ? sum : string.Join(", ", parts) + " = " + sum;
    }

    private static void AddTerm(List<AttackModifierBreakdownEntry> terms, string label, int value)
    {
        if (value != 0)
            terms.Add(new AttackModifierBreakdownEntry(label, value));
    }
}

// ============================================================================
// One hit's weapon damage roll, normal or critical (CMB-004)
// ============================================================================

/// <summary>
/// The weapon damage of one hit: the weapon dice plus the static modifier (<see cref="WeaponDamageBreakdown.Total"/>),
/// rolled once on a normal hit and <see cref="Multiplier"/> times on a confirmed critical hit, the rolls added
/// together (PHB p.134 "Multiplying Damage" and p.140 "Critical Hits": a x3 greataxe with +4 deals 1d12+4 three
/// times, the same as 3d12+12). Extra dice over and above the weapon's normal damage (sneak attack, flaming, holy,
/// bane and other special-ability dice) are never multiplied, so the caller adds them once after this roll. A coup de
/// grace (PHB p.153) is an automatic critical hit and uses this roll too. Owner ruling 2026-10-08: follow RAW. Every
/// weapon attack path (CharacterController.PerformSingleAttackWithCrit) and the coup de grace roll through
/// <see cref="Roll"/>, for PCs and NPCs alike. The damage dice pass the scenario dice filter with
/// <see cref="DiceContext"/>; the RNG draws are the same as rolling all the dice in one go.
/// The minimum of 1 damage for a hit (PHB p.134) applies to the summed total, not to each roll.
/// </summary>
public struct WeaponDamageRoll
{
    /// <summary>The dice-filter context of every weapon damage die (ScenarioHooks.FilterRoll).</summary>
    public const string DiceContext = "Weapon damage";

    /// <summary>Weapon dice per roll (the 1 of 1d12).</summary>
    public int DiceCount;
    /// <summary>Sides of each weapon die (the 12 of 1d12).</summary>
    public int DiceSides;
    /// <summary>How many times the damage was rolled: 1 on a normal hit, the critical multiplier on a confirmed critical.</summary>
    public int Multiplier;
    /// <summary>The static modifier added to each roll (WeaponDamageBreakdown.Total).</summary>
    public int StaticPerRoll;
    /// <summary>The weapon dice total of each roll, <see cref="Multiplier"/> entries.</summary>
    public int[] DicePerRoll;
    /// <summary>All weapon dice of every roll added together.</summary>
    public int DiceTotal;

    /// <summary>The static modifier over every roll: <see cref="StaticPerRoll"/> x <see cref="Multiplier"/>.</summary>
    public int StaticTotal => StaticPerRoll * Mathf.Max(1, Multiplier);
    /// <summary>The rolls added together before the minimum of 1.</summary>
    public int Unclamped => DiceTotal + StaticTotal;
    /// <summary>The weapon damage of the hit: the rolls added together, at least 1 (PHB p.134).</summary>
    public int Total => Mathf.Max(1, Unclamped);
    public bool IsCritical => Multiplier > 1;
    /// <summary>Every weapon die rolled, e.g. "3d12" for 1d12 on a x3 critical.</summary>
    public string DiceLabel => (DiceCount * Mathf.Max(1, Multiplier)) + "d" + DiceSides;
    /// <summary>The dice of one roll, e.g. "1d12".</summary>
    public string DicePerRollLabel => DiceCount + "d" + DiceSides;

    /// <summary>
    /// Rolls <paramref name="diceCount"/>d<paramref name="diceSides"/> + <paramref name="staticPerRoll"/>
    /// <paramref name="multiplier"/> times (at least once). <paramref name="rollDice"/> (count, sides) replaces the
    /// dice for a test; by default every die is drawn from UnityEngine.Random and passes the scenario dice filter.
    /// </summary>
    public static WeaponDamageRoll Roll(int diceCount, int diceSides, int staticPerRoll, int multiplier,
        System.Func<int, int, int> rollDice = null)
    {
        int rolls = Mathf.Max(1, multiplier);
        var r = new WeaponDamageRoll
        {
            DiceCount = Mathf.Max(0, diceCount),
            DiceSides = Mathf.Max(0, diceSides),
            Multiplier = rolls,
            StaticPerRoll = staticPerRoll,
            DicePerRoll = new int[rolls],
        };
        for (int i = 0; i < rolls; i++)
        {
            int dice = 0;
            if (r.DiceCount > 0 && r.DiceSides > 0)
                dice = rollDice != null ? rollDice(r.DiceCount, r.DiceSides) : RollDice(r.DiceCount, r.DiceSides);
            r.DicePerRoll[i] = dice;
            r.DiceTotal += dice;
        }
        return r;
    }

    private static int RollDice(int count, int sides)
    {
        int total = 0;
        for (int i = 0; i < count; i++)
            total += ScenarioHooks.FilterRoll(sides, DiceContext, Random.Range(1, sides + 1));
        return total;
    }

    /// <summary>
    /// The roll for logs, adding up to <see cref="Total"/>: "1d8(5) + 4 = 9" on a normal hit, and on a critical
    /// "x3: [1d12(7) + 4] + [1d12(3) + 4] + [1d12(10) + 4] = 32" (each roll with the whole static modifier).
    /// </summary>
    public string Describe()
    {
        string mod = StaticPerRoll == 0 ? string.Empty : (StaticPerRoll > 0 ? " + " + StaticPerRoll : " - " + (-StaticPerRoll));
        string minimum = Unclamped < 1 ? " (minimum 1)" : string.Empty;
        if (!IsCritical)
            return DicePerRollLabel + "(" + (DicePerRoll != null && DicePerRoll.Length > 0 ? DicePerRoll[0] : DiceTotal) + ")" + mod + " = " + Total + minimum;

        var parts = new List<string>(Multiplier);
        for (int i = 0; i < Multiplier; i++)
        {
            int dice = DicePerRoll != null && i < DicePerRoll.Length ? DicePerRoll[i] : 0;
            parts.Add("[" + DicePerRollLabel + "(" + dice + ")" + mod + "]");
        }
        return "x" + Multiplier + ": " + string.Join(" + ", parts) + " = " + Total + minimum;
    }
}

// ============================================================================
// D&D 3.5 Attack Calculator - Centralized feat-based attack modifier logic
// ============================================================================

/// <summary>
/// Centralized calculator for feat-based attack and damage modifiers.
/// Extracts duplicated feat calculation logic from CharacterController's
/// attack methods (single attack, full attack, dual-wield) into a
/// single authoritative source.
/// </summary>
public static class AttackCalculator
{
    // ========================================================================
    // RESULT STRUCTURES
    // ========================================================================

    /// <summary>
    /// Complete set of feat-derived attack and damage modifiers for a single attack.
    /// </summary>
    public struct FeatModifiers
    {
        /// <summary>Power Attack penalty to attack rolls (negative value).</summary>
        public int PowerAttackPenalty;
        /// <summary>Power Attack bonus to damage rolls (positive value).</summary>
        public int PowerAttackDamageBonus;
        /// <summary>Whether Point Blank Shot is active.</summary>
        public bool PointBlankShotActive;
        /// <summary>Point Blank Shot attack bonus (+1).</summary>
        public int PointBlankShotAttackBonus;
        /// <summary>Point Blank Shot damage bonus (+1).</summary>
        public int PointBlankShotDamageBonus;
        /// <summary>Weapon Focus / Greater Weapon Focus attack bonus.</summary>
        public int WeaponFocusBonus;
        /// <summary>Weapon Specialization / Greater Weapon Spec damage bonus.</summary>
        public int WeaponSpecDamageBonus;
        /// <summary>Ability modifier for attack rolls (STR or DEX with Finesse).</summary>
        public int AbilityMod;
        /// <summary>Name of the ability used for attack rolls (STR, DEX, DEX(Finesse)).</summary>
        public string AbilityName;
        /// <summary>Combat Expertise penalty to attack rolls (negative value).</summary>
        public int CombatExpertisePenalty;
        /// <summary>Critical threat minimum after Improved Critical adjustment.</summary>
        public int CritThreatMin;
        /// <summary>Whether Rapid Shot is active (ranged full attack only).</summary>
        public bool RapidShotActive;
        /// <summary>Rapid Shot penalty to all attack rolls (-2).</summary>
        public int RapidShotPenalty;

        /// <summary>Total feat attack modifier (sum of all feat-related attack bonuses/penalties).</summary>
        public int TotalFeatAttackModifier =>
            PowerAttackPenalty + PointBlankShotAttackBonus + WeaponFocusBonus
            + CombatExpertisePenalty + RapidShotPenalty;

        /// <summary>Total feat damage modifier (sum of all feat-related damage bonuses).</summary>
        public int TotalFeatDamageBonus =>
            PowerAttackDamageBonus + PointBlankShotDamageBonus + WeaponSpecDamageBonus;
    }

    // ========================================================================
    // POWER ATTACK
    // ========================================================================

    /// <summary>
    /// Calculate Power Attack modifiers for a melee attack (PHB p.98; combat basics step 2): subtract the number from the
    /// melee attack roll and add it to melee damage. The number may not exceed the base attack bonus, so 0 at +0 (CHR-127);
    /// a light weapon gets no damage (unarmed strikes and natural weapons excepted: <paramref name="weapon"/> null), and a
    /// two-handed weapon or a one-handed weapon wielded in two hands (<paramref name="isTwoHanded"/>, the attacker's grip:
    /// CharacterController.WieldsInTwoHands) gets twice the number (CMB-088).
    /// </summary>
    /// <param name="stats">Character's stats (must have Power Attack feat).</param>
    /// <param name="powerAttackValue">Current Power Attack setting (0 to BAB; a larger stored value is capped here).</param>
    /// <param name="isMelee">Whether this is a melee attack.</param>
    /// <param name="isTwoHanded">Whether the weapon is wielded in two hands (a two-handed weapon, or a one-handed one with
    /// the off hand empty, PHB p.98, p.113).</param>
    /// <param name="weaponDisablesStrDmg">Whether the weapon prevents STR damage (e.g. ray).</param>
    /// <param name="penalty">Output: attack penalty (negative).</param>
    /// <param name="damageBonus">Output: damage bonus (positive).</param>
    /// <param name="weapon">The weapon used (null: an unarmed strike or a natural attack, which keep the damage).</param>
    public static void CalculatePowerAttack(
        CharacterStats stats, int powerAttackValue,
        bool isMelee, bool isTwoHanded, bool weaponDisablesStrDmg,
        out int penalty, out int damageBonus, ItemData weapon = null)
    {
        penalty = 0;
        damageBonus = 0;

        if (!isMelee || stats == null || !stats.HasFeat("Power Attack") || weaponDisablesStrDmg)
            return;

        int value = Mathf.Min(powerAttackValue, MaxPowerAttack(stats));
        if (value <= 0)
            return;

        penalty = -value;
        damageBonus = PowerAttackDamageBonus(value, weapon, isTwoHanded);
    }

    /// <summary>The largest number Power Attack may take: the base attack bonus, never below 0 (PHB p.98; CHR-127).</summary>
    public static int MaxPowerAttack(CharacterStats stats)
        => stats != null ? Mathf.Max(0, stats.BaseAttackBonus) : 0;

    /// <summary>
    /// Power Attack's damage for the number <paramref name="value"/> (PHB p.98): 0 with a light weapon (the attack penalty
    /// still applies), except an unarmed strike or a natural weapon (<paramref name="weapon"/> null, or the unarmed strike
    /// item); twice the number with two hands (<paramref name="twoHands"/>); else the number (CMB-088). The attack path
    /// and the PC's Power Attack label read it.
    /// </summary>
    public static int PowerAttackDamageBonus(int value, ItemData weapon, bool twoHands)
    {
        if (value <= 0)
            return 0;
        bool unarmedItem = weapon != null && string.Equals(weapon.Id, DND35e.Identifiers.ItemIDs.UNARMED_STRIKE, System.StringComparison.OrdinalIgnoreCase);
        if (weapon != null && weapon.IsLightWeapon && !unarmedItem)
            return 0;
        return twoHands ? value * 2 : value;
    }

    // ========================================================================
    // POINT BLANK SHOT
    // ========================================================================

    /// <summary>
    /// Calculate Point Blank Shot modifiers for a ranged attack.
    /// D&amp;D 3.5e PHB p.98: +1 attack and damage for ranged attacks within 30 feet.
    /// </summary>
    /// <param name="stats">Character's stats.</param>
    /// <param name="isRanged">Whether this is a ranged attack.</param>
    /// <param name="distanceFeet">Distance to target in feet.</param>
    /// <param name="isActive">Output: whether PBS is active.</param>
    /// <param name="attackBonus">Output: attack bonus (+1 or 0).</param>
    /// <param name="damageBonus">Output: damage bonus (+1 or 0).</param>
    public static void CalculatePointBlankShot(
        CharacterStats stats, bool isRanged, int distanceFeet,
        out bool isActive, out int attackBonus, out int damageBonus)
    {
        isActive = false;
        attackBonus = 0;
        damageBonus = 0;

        if (!isRanged || !stats.HasFeat("Point Blank Shot") || distanceFeet > 30)
            return;

        isActive = true;
        attackBonus = 1;
        damageBonus = 1;
    }

    // ========================================================================
    // WEAPON FOCUS / GREATER WEAPON FOCUS
    // ========================================================================

    /// <summary>
    /// Get the Weapon Focus attack bonus for a specific weapon.
    /// D&D 3.5e: Weapon Focus only applies when attacking with the chosen weapon.
    /// </summary>
    /// <param name="stats">Character's stats.</param>
    /// <param name="weapon">The weapon being used for the attack (null for unarmed).</param>
    /// <returns>Total Weapon Focus attack bonus (0 if wrong weapon).</returns>
    public static int GetWeaponFocusBonus(CharacterStats stats, ItemData weapon = null)
    {
        return FeatManager.GetWeaponFocusBonus(stats, weapon);
    }

    // ========================================================================
    // WEAPON SPECIALIZATION / GREATER WEAPON SPEC
    // ========================================================================

    /// <summary>
    /// Get the Weapon Specialization damage bonus for a specific weapon.
    /// D&D 3.5e: Weapon Specialization only applies when attacking with the chosen weapon.
    /// </summary>
    /// <param name="stats">Character's stats.</param>
    /// <param name="weapon">The weapon being used for the attack (null for unarmed).</param>
    /// <returns>Total Weapon Specialization damage bonus (0 if wrong weapon).</returns>
    public static int GetWeaponSpecBonus(CharacterStats stats, ItemData weapon = null)
    {
        return FeatManager.GetWeaponSpecializationBonus(stats, weapon);
    }

    // ========================================================================
    // WEAPON FINESSE
    // ========================================================================

    /// <summary>
    /// Determine the ability modifier and name for attack rolls,
    /// accounting for Weapon Finesse (DEX for light melee weapons).
    /// D&amp;D 3.5e PHB p.102: DEX instead of STR for attack with light/finesse weapons.
    /// </summary>
    /// <param name="stats">Character's stats.</param>
    /// <param name="weapon">The weapon being used (null = unarmed).</param>
    /// <param name="isRanged">Whether this is a ranged attack.</param>
    /// <param name="abilityMod">Output: the ability modifier to use.</param>
    /// <param name="abilityName">Output: label for the ability (STR, DEX, DEX(Finesse)).</param>
    public static void GetAttackAbilityModifier(
        CharacterStats stats, ItemData weapon, bool isRanged,
        out int abilityMod, out string abilityName)
    {
        if (isRanged)
        {
            abilityMod = stats.DEXMod;
            abilityName = "DEX";
        }
        else if (FeatManager.ShouldUseWeaponFinesse(stats, weapon))
        {
            abilityMod = stats.DEXMod;
            abilityName = "DEX(Finesse)";
        }
        else
        {
            // Strength, or Dexterity for a creature without a Strength score (MM p.312, p.311; CRE-044).
            abilityMod = stats.MeleeAttackAbilityModifier;
            abilityName = stats.MeleeAttackAbilityName;
        }
    }

    // ========================================================================
    // COMBAT EXPERTISE
    // ========================================================================

    /// <summary>
    /// Calculate Combat Expertise attack penalty.
    /// D&amp;D 3.5e PHB p.92: Trade melee attack bonus for AC (up to 5 or BAB).
    /// </summary>
    /// <param name="stats">Character's stats.</param>
    /// <param name="isMelee">Whether this is a melee attack.</param>
    /// <returns>Attack penalty (negative value, or 0 if not active).</returns>
    public static int CalculateCombatExpertisePenalty(CharacterStats stats, bool isMelee)
    {
        if (!isMelee || !stats.HasFeat("Combat Expertise") || stats.CombatExpertiseValue <= 0)
            return 0;

        int maxCE = FeatManager.GetMaxCombatExpertise(stats);
        return -Mathf.Min(stats.CombatExpertiseValue, maxCE);
    }

    // ========================================================================
    // IMPROVED CRITICAL
    // ========================================================================

    /// <summary>
    /// Get the adjusted critical threat range minimum after Improved Critical.
    /// D&amp;D 3.5e PHB p.95: doubles the threat range of the weapon the feat names, not stacking with keen or Keen Edge
    /// (FeatManager.GetAdjustedCritThreatMin; combat basics step 4, CMB-010).
    /// </summary>
    /// <param name="stats">Character's stats.</param>
    /// <param name="threatMin">The weapon's critical threat minimum, keen and Keen Edge included.</param>
    /// <param name="weaponName">The weapon attacked with (an item's name, a natural attack's name, "Unarmed Strike").</param>
    /// <param name="unexpandedThreatMin">The weapon's own threat minimum before keen or Keen Edge (0: <paramref name="threatMin"/>).</param>
    /// <returns>Adjusted threat minimum (may be lower = wider range).</returns>
    public static int GetAdjustedCritThreatMin(CharacterStats stats, int threatMin, string weaponName, int unexpandedThreatMin = 0)
    {
        return FeatManager.GetAdjustedCritThreatMin(stats, threatMin, weaponName, unexpandedThreatMin);
    }

    // ========================================================================
    // RAPID SHOT
    // ========================================================================

    /// <summary>
    /// Calculate Rapid Shot status for a full attack with a ranged weapon.
    /// D&amp;D 3.5e PHB p.99: Extra attack at highest BAB, -2 to all ranged attacks.
    /// </summary>
    /// <param name="stats">Character's stats.</param>
    /// <param name="isRanged">Whether this is a ranged attack.</param>
    /// <param name="rapidShotEnabled">Whether the player has toggled Rapid Shot on.</param>
    /// <param name="isActive">Output: whether Rapid Shot is active for this attack sequence.</param>
    /// <param name="penalty">Output: -2 penalty to all attacks if active, 0 otherwise.</param>
    public static void CalculateRapidShot(
        CharacterStats stats, bool isRanged, bool rapidShotEnabled,
        out bool isActive, out int penalty)
    {
        bool hasFeat = stats.HasFeat("Rapid Shot");
        isActive = isRanged && hasFeat && rapidShotEnabled;
        penalty = isActive ? -2 : 0;
    }

    // ========================================================================
    // DEXTERITY DENIAL
    // ========================================================================

    /// <summary>
    /// Determine if a target should be denied their Dexterity bonus to AC.
    /// Checks for conditions like Blink, invisibility, flat-footed, etc.
    /// </summary>
    /// <param name="attacker">The attacking character.</param>
    /// <param name="target">The target character.</param>
    /// <param name="isFlanking">Whether the attacker is flanking.</param>
    /// <returns>True if the target is denied DEX to AC.</returns>
    public static bool ShouldDenyDexToAC(CharacterController attacker, CharacterController target, bool isFlanking)
    {
        if (target == null || target.Stats == null)
            return false;

        // Flanking denies DEX
        if (isFlanking)
            return true;

        // Flat-footed denies DEX, unless the target has uncanny dodge (PHB p.137; CMB-028)
        if (target.Stats.IsDexDeniedByFlatFooted)
            return true;

        // Blink can deny DEX if target can't see invisible
        if (attacker != null && attacker.HasActiveBlinkEffect && attacker.BlinkDeniesDexToAC(target))
            return true;

        // Invisible attacker denies DEX (unless target can see invisible, or a Glitterdust or Faerie Fire outline shows
        // where the attacker is: CharacterController.IsVisiblyOutlined, batch 16 step 8b)
        if (attacker != null && attacker.HasActiveInvisibilityEffect && !attacker.IsVisiblyOutlined && !target.CanSeeInvisible())
            return true;

        return false;
    }

    // ========================================================================
    // COMPLETE FEAT MODIFIER CALCULATION
    // ========================================================================

    /// <summary>
    /// Calculate all feat-based modifiers for a standard (non-dual-wield) attack.
    /// This is the primary entry point that replaces the duplicated feat blocks
    /// in CharacterController's attack methods.
    /// </summary>
    /// <param name="stats">Character's stats.</param>
    /// <param name="weapon">The weapon being used.</param>
    /// <param name="isRanged">Whether this is a ranged attack.</param>
    /// <param name="isMelee">Whether this is a melee attack.</param>
    /// <param name="isTwoHanded">Whether the weapon is wielded two-handed.</param>
    /// <param name="powerAttackValue">Current Power Attack setting.</param>
    /// <param name="distanceFeet">Distance to target in feet (for Point Blank Shot).</param>
    /// <param name="hasValidRange">Whether range info is available.</param>
    /// <param name="weaponDisablesStrDmg">Whether the weapon prevents STR damage bonuses.</param>
    /// <param name="baseCritThreatMin">Base critical threat minimum from weapon stats.</param>
    /// <param name="rapidShotEnabled">Whether Rapid Shot is toggled on (for full attacks).</param>
    /// <param name="naturalAttack">A natural attack made with no weapon: Weapon Focus, Weapon Specialization and Improved
    /// Critical read its name (the wolf's Weapon Focus (bite), MM p.283; PHB p.102), and its threat range is 20.</param>
    /// <param name="unexpandedThreatMin">The weapon's own threat minimum before keen or Keen Edge (0: <paramref name="baseCritThreatMin"/>), so
    /// Improved Critical does not stack with them (PHB p.95, CMB-010).</param>
    /// <returns>Complete set of feat modifiers.</returns>
    public static FeatModifiers CalculateAllFeatModifiers(
        CharacterStats stats,
        ItemData weapon,
        bool isRanged,
        bool isMelee,
        bool isTwoHanded,
        int powerAttackValue,
        int distanceFeet,
        bool hasValidRange,
        bool weaponDisablesStrDmg,
        int baseCritThreatMin,
        bool rapidShotEnabled = false,
        NaturalAttackDefinition naturalAttack = null,
        int unexpandedThreatMin = 0)
    {
        var result = new FeatModifiers();

        // Power Attack (PHB p.98: capped at BAB, none with a light weapon, doubled with two hands; CMB-088, CHR-127)
        CalculatePowerAttack(stats, powerAttackValue, isMelee, isTwoHanded, weaponDisablesStrDmg,
            out result.PowerAttackPenalty, out result.PowerAttackDamageBonus, weapon);

        // Point Blank Shot
        CalculatePointBlankShot(stats, isRanged, distanceFeet,
            out result.PointBlankShotActive, out result.PointBlankShotAttackBonus, out result.PointBlankShotDamageBonus);

        // Weapon Focus, Weapon Specialization and Improved Critical: each with the weapon it names, a natural weapon
        // included (combat basics step 4, CHR-008, CMB-010)
        ApplyWeaponChoiceFeats(ref result, stats, weapon, naturalAttack, baseCritThreatMin, unexpandedThreatMin);

        // Weapon Finesse
        GetAttackAbilityModifier(stats, weapon, isRanged, out result.AbilityMod, out result.AbilityName);

        // Combat Expertise
        result.CombatExpertisePenalty = CalculateCombatExpertisePenalty(stats, isMelee);

        // Rapid Shot
        CalculateRapidShot(stats, isRanged, rapidShotEnabled, out result.RapidShotActive, out result.RapidShotPenalty);

        return result;
    }

    /// <summary>
    /// Sets the weapon-choice feat terms of <paramref name="feats"/> for one attack (combat basics step 4, CHR-008,
    /// CMB-010): Weapon Focus and Greater Weapon Focus (+1 each on the attack), Weapon Specialization and Greater Weapon
    /// Specialization (+2 each on damage) and Improved Critical (the threat range doubled, not stacking with keen), each
    /// only with the weapon it names (PHB p.94-95, p.102). The weapon is <paramref name="weapon"/>, else the natural attack
    /// <paramref name="naturalAttack"/> by its name (threat range 20), else the unarmed strike. The natural sequence of a
    /// full attack calls this for each natural attack, so a wolf's bite takes its Weapon Focus (bite) (MM p.283).
    /// </summary>
    public static void ApplyWeaponChoiceFeats(ref FeatModifiers feats, CharacterStats stats, ItemData weapon,
        NaturalAttackDefinition naturalAttack, int threatMin, int unexpandedThreatMin = 0)
    {
        if (weapon == null && naturalAttack != null && !string.IsNullOrWhiteSpace(naturalAttack.Name))
        {
            string natural = naturalAttack.Name;
            feats.WeaponFocusBonus = FeatManager.GetWeaponFocusBonus(stats, natural);
            feats.WeaponSpecDamageBonus = FeatManager.GetWeaponSpecializationBonus(stats, natural);
            feats.CritThreatMin = FeatManager.GetAdjustedCritThreatMin(stats, 20, natural);
            return;
        }

        feats.WeaponFocusBonus = GetWeaponFocusBonus(stats, weapon);
        feats.WeaponSpecDamageBonus = GetWeaponSpecBonus(stats, weapon);
        feats.CritThreatMin = FeatManager.GetAdjustedCritThreatMin(stats, threatMin, FeatManager.WeaponChoiceName(weapon), unexpandedThreatMin);
        if (feats.CritThreatMin == threatMin && weapon != null && !string.IsNullOrEmpty(weapon.Id))
            feats.CritThreatMin = FeatManager.GetAdjustedCritThreatMin(stats, threatMin, weapon.Id, unexpandedThreatMin);
    }
}
