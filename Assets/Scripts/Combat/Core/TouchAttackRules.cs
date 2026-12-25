using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Whether the attacker of one attack is unseen by its target, and what that gives: +2 on the attack roll for an invisible or
/// blinking attacker (PHB p.151 Table 8-5 and note 2, p.206; DR13), and the target's lost Dexterity bonus to AC for any
/// attacker it cannot see, one in fog included (PHB p.136; CMB-350). One answer for every attack (batch 17 step 3b; CMB-167,
/// CMB-372). Captured before the attack ends the attacker's invisibility (PHB p.245): by the weapon attack core
/// (CharacterController.PerformSingleAttackWithCritCore), by the cast core at its InvisibilityBreak stage
/// (CastContext.UnseenAttackerAtBreak), by the maneuver resolver and the death touch before their own break (combat basics
/// step 7, CMB-235, CMB-172). The default value is an attacker in plain view.
/// </summary>
public struct UnseenAttacker
{
    /// <summary>+2 on attack rolls against a target that cannot see an invisible or blinking attacker.</summary>
    public const int InvisibleAttackBonus = 2;

    private int _attackBonus;
    private bool _deniesDex;
    private bool _blindFightHelps;

    /// <summary>
    /// The target does not see the attacker (SightRules), so it is not aware of the attack: no Deflect Arrows (PHB p.93,
    /// DR42; CHR-212). A blinking attacker is seen (DR16), though it strikes as an invisible one.
    /// </summary>
    public bool NotPerceived { get; private set; }

    /// <summary>What the attacker is, for the log: "Invisible attacker", "Blinking attacker" or "Unseen attacker (Fog Cloud)".</summary>
    public string Label { get; private set; }

    /// <summary>
    /// The attack roll bonus: <see cref="InvisibleAttackBonus"/> once, whether the attacker is invisible, blinks or both, and
    /// 0 against a target that is blinded or has no eyes (PHB p.151 note 2, p.309) or whose blindsight reaches the attacker, or in melee against one that Blind-Fight helps
    /// (PHB p.89). Uncanny dodge does not take it away.
    /// </summary>
    public int AttackBonus(bool isRanged) => _blindFightHelps && !isRanged ? 0 : _attackBonus;

    /// <summary>
    /// The target loses its Dexterity bonus to AC (and its dodge bonuses with it) against this attack. Uncanny dodge keeps it
    /// (PHB p.26, p.50; DR25), and so does Blind-Fight in melee (PHB p.89). Neither helps a creature that is itself blinded.
    /// </summary>
    public bool DeniesTargetDex(bool isRanged) => _deniesDex && !(_blindFightHelps && !isRanged);

    /// <summary>
    /// The state of <paramref name="attacker"/> against <paramref name="target"/> now (null: anybody with ordinary eyes). Pure.
    /// </summary>
    public static UnseenAttacker Capture(CharacterController attacker, CharacterController target)
    {
        var u = new UnseenAttacker { Label = string.Empty };
        if (attacker == null)
            return u;

        bool invisible = SightRules.IsInvisibleTo(target, attacker);
        // The blinking creature strikes as an invisible one, unless the target sees the invisible (PHB p.206) or needs no eyes to
        // perceive it (DMG p.290).
        bool blinks = attacker.HasActiveBlinkEffect
            && (target == null || (!target.CanSeeInvisible(attacker) && !OtherSenses.PerceivesByBlindsight(target, attacker)));
        bool unseen = invisible;
        string why = string.Empty;
        if (target != null)
        {
            SightCause cause = SightRules.WhyUnseen(target, attacker, out why);
            if (cause != SightCause.NotInPlay)
                unseen = cause != SightCause.None;
            u.NotPerceived = unseen;
        }
        if (!unseen && !blinks)
            return u;

        u.Label = invisible ? "Invisible attacker" : blinks ? "Blinking attacker" : "Unseen attacker (" + why + ")";
        bool blinded = SightRules.IsBlindOrInTheDark(target);
        // To a creature without eyes an invisible attacker is no harder to notice than another (PHB p.309): no +2. But one beyond
        // its blindsight it does not perceive at all, so it loses its Dexterity bonus (batch 17 step 7, R17).
        if ((invisible || blinks) && !blinded && !SightRules.HasNoEyes(target))
            u._attackBonus = InvisibleAttackBonus;
        u._deniesDex = blinded || target == null || target.Stats == null || !target.Stats.HasUncannyDodge;
        u._blindFightHelps = !blinded && BlindFightRules.Helps(target, attacker);
        return u;
    }
}

/// <summary>The terms of one touch attack roll (<see cref="TouchAttackRules.Attack"/>).</summary>
public struct TouchAttackTerms
{
    public bool IsRanged;
    public int BaseAttackBonus;
    public int AbilityModifier;
    public string AbilityName;
    public int SizeModifier;
    /// <summary>The racial bonus against the target's kind (PHB p.15, p.17; CHR-019).</summary>
    public int RacialBonus;
    /// <summary>The flurry of blows penalty while the creature flurries (PHB p.40; CHR-003).</summary>
    public int FlurryPenalty;
    /// <summary>The typed attack-roll bonuses of CharacterStats.Bonuses (bless, prayer, ...; PHB p.205, p.264).</summary>
    public int TypedBonus;
    /// <summary>CharacterStats.ConditionAttackPenalty: shaken, sickened, dazzled, entangled, Haste, Slow (DMG p.300-301).</summary>
    public int ConditionModifier;
    /// <summary>-4 for a prone attacker's melee touch (PHB p.151 Table 8-5).</summary>
    public int PronePenalty;
    /// <summary>-4 while the attacker fights defensively (PHB p.140).</summary>
    public int FightingDefensivelyPenalty;
    /// <summary>The armor check penalty of armor the attacker is not proficient with (PHB p.122).</summary>
    public int ArmorNonProficiencyPenalty;
    /// <summary>Solid Fog's -2 on melee attack rolls (PHB p.281).</summary>
    public int SolidFogPenalty;
    /// <summary>
    /// The Power Attack number the attacker has declared, off a melee touch as off every melee attack roll until its next
    /// turn (PHB p.98: the penalty applies even when no damage bonus does).
    /// </summary>
    public int PowerAttackPenalty;
    /// <summary>+1 on a melee touch from higher ground (PHB p.151; delegated RAW reading DR14, batch 16 step 4).</summary>
    public int HigherGroundBonus;
    /// <summary>+2 for flanking on a melee touch (PHB p.153; CMB-081).</summary>
    public int FlankingBonus;
    public CharacterController FlankingPartner;
    /// <summary>+4 on a melee touch against a helpless target (DMG p.301; PHB p.153; CMB-249).</summary>
    public int HelplessBonus;
    /// <summary>+2 for an attacker its target cannot see (PHB p.151 Table 8-5; <see cref="UnseenAttacker"/>).</summary>
    public int UnseenAttackerBonus;
    /// <summary>-4 for a ranged touch at a target engaged in melee with a friend of the attacker (PHB p.140; ShootingIntoMeleeRules).</summary>
    public int ShootingIntoMeleePenalty;
    public bool PreciseShotNegated;

    /// <summary>Every term: the touch attack's whole modifier.</summary>
    public int Total => BaseAttackBonus + AbilityModifier + SizeModifier + RacialBonus + FlurryPenalty + TypedBonus
        + ConditionModifier + PronePenalty + FightingDefensivelyPenalty + ArmorNonProficiencyPenalty + SolidFogPenalty
        + PowerAttackPenalty + HigherGroundBonus + FlankingBonus + HelplessBonus + UnseenAttackerBonus + ShootingIntoMeleePenalty;

    /// <summary>The situational terms, those beyond BAB, ability, size, racial, fighting defensively and shooting into melee.</summary>
    public int SituationalTotal => FlurryPenalty + TypedBonus + ConditionModifier + PronePenalty + ArmorNonProficiencyPenalty
        + SolidFogPenalty + PowerAttackPenalty + HigherGroundBonus + FlankingBonus + HelplessBonus + UnseenAttackerBonus;

    /// <summary>
    /// The nonzero situational terms (<see cref="SituationalTotal"/>) as "flanking +2, morale +1", or an empty string when
    /// none applies (so a log line that appends it keeps its old text for an ordinary touch).
    /// </summary>
    public string DescribeSituational()
    {
        var parts = new List<string>();
        Add(parts, FlurryPenalty, "flurry");
        Add(parts, TypedBonus, "typed bonuses");
        Add(parts, ConditionModifier, "conditions");
        Add(parts, PronePenalty, "prone");
        Add(parts, ArmorNonProficiencyPenalty, "armor nonproficiency");
        Add(parts, SolidFogPenalty, "solid fog");
        Add(parts, PowerAttackPenalty, "Power Attack");
        Add(parts, HigherGroundBonus, "higher ground");
        Add(parts, FlankingBonus, FlankingPartner != null && FlankingPartner.Stats != null ? "flanking with " + FlankingPartner.Stats.CharacterName : "flanking");
        Add(parts, HelplessBonus, "helpless target");
        Add(parts, UnseenAttackerBonus, "unseen attacker");
        return string.Join(", ", parts);
    }

    internal static void Add(List<string> parts, int value, string label)
    {
        if (value != 0)
            parts.Add(label + " " + CharacterStats.FormatMod(value));
    }
}

/// <summary>The touch AC one touch attack is rolled against (<see cref="TouchAttackRules.ArmorClass"/>).</summary>
public struct TouchArmorClassTerms
{
    /// <summary>CharacterStats.TouchArmorClass: Dexterity (0 for a helpless creature), size, deflection, dodge, monk, the condition terms (the pinned row's -4 once, CMB-234).</summary>
    public int TouchArmorClass;
    /// <summary>+2 dodge while the target fights defensively (PHB p.140).</summary>
    public int FightingDefensivelyBonus;
    /// <summary>The dwarf's and gnome's dodge bonus against the attacker's kind (PHB p.15, p.17; CHR-019).</summary>
    public int KindDodgeBonus;
    /// <summary>-4 against a melee touch, +4 against a ranged touch, for a prone target (PHB p.151 Table 8-6; DMG p.301).</summary>
    public int ProneModifier;
    /// <summary>The Dexterity bonus this attack alone denies (an unseen attacker, a grappled target's non-opponent), as a negative term.</summary>
    public int DexDenied;
    /// <summary>The dodge bonuses lost with that Dexterity bonus (PHB p.136), as a negative term.</summary>
    public int DodgeLost;
    /// <summary>The mounted defender's +1 against a creature on foot (PHB p.157; nobody is mounted yet, CMB-031).</summary>
    public int MountedBonus;
    /// <summary>The excess of a protection ward's deflection over the target's own (PHB p.266).</summary>
    public int ProtectionDeflection;
    /// <summary>
    /// +4 for cover against this attack, soft or not (PHB p.151 Table 8-6: cover applies to every attack, a touch
    /// included); 0 for a ranged touch by a creature with Improved Precise Shot (PHB p.98). CoverRules, combat basics step 10.
    /// </summary>
    public int CoverBonus;
    public CoverKind Cover;

    public int Total => TouchArmorClass + FightingDefensivelyBonus + KindDodgeBonus + ProneModifier + DexDenied + DodgeLost
        + MountedBonus + ProtectionDeflection + CoverBonus;

    /// <summary>The nonzero per-attacker terms (prone, Dexterity denied, dodge lost), or an empty string.</summary>
    public string DescribeSituational()
    {
        var parts = new List<string>();
        TouchAttackTerms.Add(parts, ProneModifier, "prone");
        TouchAttackTerms.Add(parts, DexDenied, "DEX denied");
        TouchAttackTerms.Add(parts, DodgeLost, "dodge lost");
        TouchAttackTerms.Add(parts, MountedBonus, "mounted");
        TouchAttackTerms.Add(parts, CoverBonus, Cover == CoverKind.Soft ? "soft cover" : "cover");
        return string.Join(", ", parts);
    }
}

/// <summary>
/// The one touch attack roll (combat basics step 7, CMB-235, CMB-172, CMB-081, CMB-249): every touch attack (a spell's
/// melee touch and ray, a monster's ranged touch, the Death domain's touch, Produce Flame, the trip and grapple touch
/// attacks, Lay on Hands on an undead) builds its modifier with <see cref="Attack"/> (CharacterController.BuildAttackBonus's
/// terms without the weapon terms: BAB, Strength for melee or Dexterity for ranged, size, the racial bonus, the flurry
/// penalty, the typed attack bonuses, the condition terms, the prone attacker, fighting defensively, armor nonproficiency,
/// Solid Fog, and for a melee touch Power Attack's declared penalty, higher ground, flanking and the helpless target, for
/// a ranged touch shooting into melee, and the unseen attacker), rolls it against one per-attacker touch AC
/// (<see cref="ArmorClass"/>: touch AC with the defender's situational terms), a natural 20 hitting and a natural 1
/// missing (PHB p.134), and meets the concealment miss chance on a hit (<see cref="MissesByConcealment"/>, PHB p.152) and,
/// for a nonspell touch, the blinking attacker's own 20% (<see cref="NonspellTouchMissesAfterHit"/>, PHB p.206). PHB p.151 Tables 8-5 and 8-6 apply
/// to every attack roll, touch attacks included; PHB p.141 has touch spells use the attack rules. One rule for PCs and
/// NPCs, and for the AI's estimates (TargetNumbers, ManeuverOdds), which read the same members without side effects.
/// </summary>
public static class TouchAttackRules
{
    /// <summary>
    /// The terms of a touch attack by <paramref name="attacker"/> (its stats <paramref name="attackerStats"/>; the
    /// controller may be null in a stats-only test, which leaves out the terms that need a position or a state) on
    /// <paramref name="target"/> (null: the terms that do not depend on the target). <paramref name="baseAttackBonusOverride"/>:
    /// an iterative step's BAB, or a secondary natural attack's. <paramref name="unseen"/>: the state captured before the
    /// attack broke the attacker's invisibility (null: read it now). <paramref name="againstImage"/>: the roll is against a
    /// Mirror Image figure, which is never helpless.
    /// </summary>
    public static TouchAttackTerms Attack(CharacterController attacker, CharacterStats attackerStats,
        CharacterController target, CharacterStats targetStats, bool isRanged,
        int? baseAttackBonusOverride = null, UnseenAttacker? unseen = null, bool againstImage = false)
    {
        var t = new TouchAttackTerms { IsRanged = isRanged, AbilityName = isRanged ? "DEX" : "STR" };
        if (attackerStats == null)
            return t;
        if (targetStats == null && target != null)
            targetStats = target.Stats;

        bool melee = !isRanged;
        t.BaseAttackBonus = baseAttackBonusOverride ?? attackerStats.BaseAttackBonus;
        if (isRanged)
        {
            t.AbilityModifier = attackerStats.DEXMod;
        }
        else
        {
            // Strength, or Dexterity without a Strength score (MM p.312; CRE-044).
            t.AbilityModifier = attackerStats.MeleeAttackAbilityModifier;
            t.AbilityName = attackerStats.MeleeAttackAbilityName;
        }
        t.SizeModifier = attackerStats.SizeModifier;
        t.RacialBonus = targetStats != null ? RacialTraitRules.AttackBonusAgainst(attackerStats, targetStats) : 0;
        t.TypedBonus = attackerStats.EffectAttackBonus;
        t.ConditionModifier = attackerStats.ConditionAttackPenalty;
        t.ArmorNonProficiencyPenalty = attackerStats.GetArmorNonProficiencyAttackPenalty();
        t.SolidFogPenalty = melee ? attackerStats.SolidFogMeleeAttackPenalty : 0;

        if (attacker != null)
        {
            t.FlurryPenalty = attacker.FlurryAttackRollPenalty;
            t.PronePenalty = melee && attacker.HasCondition(CombatConditionType.Prone) ? -4 : 0;
            t.FightingDefensivelyPenalty = attacker.IsFightingDefensively ? CombatCalculationService.FightingDefensivelyAttackPenalty : 0;
            if (melee)
            {
                // The declared Power Attack number comes off every melee attack roll (PHB p.98), the touch included; the
                // weapon flags only shape the damage, which a touch does not take, so none is passed.
                AttackCalculator.CalculatePowerAttack(attackerStats, attacker.PowerAttackValue, isMelee: true,
                    isTwoHanded: false, weaponDisablesStrDmg: false, out int powerAttackPenalty, out _);
                t.PowerAttackPenalty = powerAttackPenalty;
            }
        }

        if (attacker != null && target != null && target.Stats != null)
        {
            if (melee)
            {
                t.HigherGroundBonus = VerticalGeometry.MeleeHigherGroundBonus(attacker, target);
                if (!againstImage)
                    t.HelplessBonus = CharacterController.HelplessMeleeAttackBonusAgainst(target);
                GameManager gm = GameManager.Instance;
                List<CharacterController> combatants = gm != null ? gm.GetAllCharactersForAI() : null;
                if (combatants != null
                    && CombatUtils.IsTouchAttackerFlanking(attacker, target, combatants, out CharacterController partner))
                {
                    t.FlankingBonus = CombatUtils.FlankingAttackBonus;
                    t.FlankingPartner = partner;
                }
            }
            else
            {
                // The one shooting-into-melee predicate (PHB p.140; ShootingIntoMeleeRules, combat basics step 10).
                t.ShootingIntoMeleePenalty = ShootingIntoMeleeRules.Modifier(attacker, target, isRanged: true, out t.PreciseShotNegated);
            }

            UnseenAttacker u = unseen ?? UnseenAttacker.Capture(attacker, target);
            t.UnseenAttackerBonus = Mathf.Max(0, u.AttackBonus(isRanged));
        }

        return t;
    }

    /// <summary>
    /// <paramref name="target"/>'s touch AC against this touch attack by <paramref name="attacker"/>: its touch AC
    /// (PHB p.136), +2 dodge while it fights defensively (PHB p.140), its racial dodge against the attacker's kind
    /// (CHR-019), the prone target's -4 against a melee touch or +4 against a ranged one (PHB p.151 Table 8-6), the
    /// Dexterity bonus (and the dodge bonuses with it, PHB p.136) it loses against an unseen attacker (Table 8-5 note 2)
    /// or, while grappled or pinned, against anyone but its grapple opponent (PHB p.156), the mounted defender's +1, and
    /// the excess of a protection ward's deflection (PHB p.266; <paramref name="protection"/>, null: read it now). The
    /// pinned -4 is the condition row's, in the touch AC once (CMB-234 is the weapon path's double count; not copied).
    /// Cover's +4 too (PHB p.151; CoverRules, combat basics step 10).
    /// </summary>
    public static TouchArmorClassTerms ArmorClass(CharacterController target, CharacterStats targetStats,
        CharacterController attacker, CharacterStats attackerStats, bool isRanged,
        UnseenAttacker? unseen = null, AlignmentProtectionBenefits? protection = null)
    {
        var ac = new TouchArmorClassTerms();
        if (targetStats == null && target != null)
            targetStats = target.Stats;
        if (targetStats == null)
            return ac;
        if (attackerStats == null && attacker != null)
            attackerStats = attacker.Stats;

        ac.TouchArmorClass = targetStats.TouchArmorClass;
        ac.KindDodgeBonus = RacialTraitRules.KindDodgeACBonusAgainst(targetStats, attackerStats);

        if (target != null)
        {
            ac.FightingDefensivelyBonus = TotalDefenseRules.FightingDefensivelyACBonusOf(target); // +3 with 5 Tumble ranks (CMB-204)
            if (target.HasCondition(CombatConditionType.Prone))
                ac.ProneModifier = CombatCalculationService.ProneACModifier(isRanged);

            if (attacker != null)
            {
                UnseenAttacker u = unseen ?? UnseenAttacker.Capture(attacker, target);
                int dexBonus = CharacterController.DexBonusAppliedToArmorClass(target);
                // A grappled or pinned creature keeps its Dexterity bonus against its grapple opponent only (PHB p.156).
                // The Pinned condition row still denies it against everyone, the pinner included: CMB-234's deviation,
                // left to that issue's fix; this rule copies none of it.
                bool opponentIsAttacker = target.IsGrapplingWith(attacker);
                bool grappledByAnother = target.HasCondition(CombatConditionType.Grappled) && !opponentIsAttacker;
                bool pinnedByAnother = target.HasCondition(CombatConditionType.Pinned) && !opponentIsAttacker;
                bool deniesDex = u.DeniesTargetDex(isRanged) || grappledByAnother || pinnedByAnother;
                // One Dexterity bonus to lose, whatever denies it.
                if (deniesDex && dexBonus > 0)
                    ac.DexDenied = -dexBonus;
                if (deniesDex)
                {
                    int dodge = RacialTraitRules.DodgeACBonusAgainst(targetStats, attackerStats) + targetStats.DodgeACBonus;
                    if (dodge > 0)
                        ac.DodgeLost = -dodge;
                }

                int mounted = MountSystem.GetMountedACBonus(target, attacker);
                ac.MountedBonus = mounted > 0 ? mounted : 0;

                // Cover (PHB p.150-151; CoverRules, combat basics step 10): a melee touch on an adjacent target only from a
                // wall, a ray or a reach touch also from a creature between (soft cover, R2).
                ac.CoverBonus = CoverRules.AttackArmorClassBonus(attacker, target, isRanged, out ac.Cover, out _);
            }
        }

        AlignmentProtectionBenefits ward = protection
            ?? AlignmentProtectionRules.GetBenefitsAgainst(target, attackerStats != null ? attackerStats.CharacterAlignment : Alignment.None);
        int deflection = AlignmentProtectionRules.DeflectionAcIncrease(ward, targetStats);
        ac.ProtectionDeflection = deflection > 0 ? deflection : 0;
        return ac;
    }

    /// <summary>A natural 20 always hits and a natural 1 always misses (PHB p.134); otherwise the total meets the touch AC.</summary>
    public static bool IsHit(int naturalRoll, int total, int touchArmorClass)
        => CombatCalculationService.IsHit(naturalRoll, total, touchArmorClass);

    /// <summary>
    /// The miss chance of a touch attack that hit (PHB p.152): the target's concealment against the attacker, or 50% for a
    /// blinded attacker, whichever is higher, or a higher chance that is no concealment, rolled on d100
    /// (<paramref name="roll"/>; no roll and false when there is no miss chance or either creature is unknown). In melee
    /// Blind-Fight rolls a miss that concealment caused once more (PHB p.89; <see cref="MissChanceRoll"/>), and Improved
    /// Precise Shot drops a ranged touch's concealment short of total (PHB p.96; CHR-210).
    /// <paramref name="blinkAlreadyRolled"/>: the spell passed its 50% roll against this blinking target, so Blink is left out
    /// (PHB p.206; batch 17 step 3). True when the attack misses.
    /// </summary>
    public static bool MissesByConcealment(CharacterController attacker, CharacterController target, bool isRanged,
        out int roll, out int missChance, bool blinkAlreadyRolled = false)
    {
        roll = 0;
        missChance = 0;
        if (attacker == null || target == null)
            return false;
        int concealment = target.GetConcealmentMissChance(attacker, isRanged, blinkAlreadyRolled);
        int other = target.GetNonConcealmentMissChance(attacker, isRanged, blinkAlreadyRolled);
        if (isRanged && FeatManager.ShouldIgnoreConcealment(attacker.Stats, concealment))
            concealment = 0;
        MissChanceRoll r = MissChanceRoll.Resolve(attacker, target, isRanged, concealment, other, untold: !SightRules.Sees(attacker, target));
        roll = r.Roll;
        missChance = r.Chance;
        return r.Misses;
    }

    /// <summary>The dice of a melee touch into a square where nobody is (batch 17 step 8): the same two as at somebody, for nothing.</summary>
    public static void RollAtEmptySquare()
    {
        DiceService.D20("Touch attack");
        DiceService.Percentile("Concealment miss chance");
    }

    /// <summary>
    /// The log of a held charge's touch that missed at an unseen foe's square (<paramref name="where"/>, AttackAim.Where): the same
    /// words whether the foe dodged it, was lost to its concealment or was not there at all (batch 17 step 8, DR11).
    /// </summary>
    internal static string MissedHeldTouchText(CharacterController caster, string where, SpellData spell)
        => CombatLogHelper.Info("✋", $"{caster.Stats.CharacterName} reaches for {where} with the held {spell?.Name ?? "charge"}: miss. The charge is still held.");

    /// <summary>The words a touch log line appends for a hit lost to concealment (<see cref="MissesByConcealment"/>).</summary>
    public static string ConcealmentNote(int roll, int missChance)
        => $" but misses due to concealment ({roll} ≤ {missChance}%)";

    /// <summary>
    /// The blinking attacker's own 20% miss chance (PHB p.206: it sometimes goes ethereal just as it strikes), rolled on
    /// d100 after the concealment check of a nonspell touch attack that hit (the trip and grapple touch attacks, the Death
    /// domain's touch, Lay on Hands, a monster's ranged touch), as the weapon core rolls it (the same dice label). A
    /// spell's touch or ray does not roll it: the spell's own 20% chance to activate on the Ethereal Plane, rolled once per
    /// casting by the cast core (BlinkCastRules.TryCasterFailure), is Blink's rule for the caster's spells (delegated RAW
    /// reading 2026-12-19, RULES_COVERAGE 4.1). No roll and false when the attacker does not blink. True when it misses.
    /// </summary>
    public static bool MissesByAttackerBlink(CharacterController attacker, out int roll, out int missChance)
    {
        roll = 0;
        missChance = attacker != null ? attacker.GetBlinkAttackerMissChance() : 0;
        if (missChance <= 0)
            return false;
        roll = DiceService.Percentile("Blink attacker miss chance");
        return roll <= missChance;
    }

    /// <summary>The words a touch log line appends for a hit lost to the blinking attacker's own miss chance (<see cref="MissesByAttackerBlink"/>).</summary>
    public static string BlinkMissNote(int roll, int missChance)
        => $" but misses: the blinking attacker was ethereal as it struck ({roll} ≤ {missChance}%)";

    /// <summary>
    /// The miss chances a nonspell touch attack that hit still meets (and a disarm or sunder that won its opposed attack
    /// rolls, both melee attacks, PHB p.155, p.158; CMB-382), in the weapon core's order: concealment
    /// (<see cref="MissesByConcealment"/>), then the blinking attacker's own 20% (<see cref="MissesByAttackerBlink"/>).
    /// <paramref name="note"/>: the words the log line appends when the hit is lost (else empty). True when it misses.
    /// </summary>
    public static bool NonspellTouchMissesAfterHit(CharacterController attacker, CharacterController target, bool isRanged, out string note)
    {
        note = string.Empty;
        if (MissesByConcealment(attacker, target, isRanged, out int roll, out int missChance))
        {
            note = ConcealmentNote(roll, missChance);
            return true;
        }
        if (MissesByAttackerBlink(attacker, out roll, out missChance))
        {
            note = BlinkMissNote(roll, missChance);
            return true;
        }
        return false;
    }
}
