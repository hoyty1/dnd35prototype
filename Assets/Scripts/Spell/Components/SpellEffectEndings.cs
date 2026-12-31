using System;
using System.Collections.Generic;
using DND35e.Identifiers;
using UnityEngine;

/// <summary>
/// What a spell keeps beside its tracked effect, and how that ends: one row for each spell whose handler sets flags or numbers on
/// the subject's <see cref="CharacterStats"/>, a record on its <see cref="CharacterController"/>, a link or an emanation.
/// <see cref="StatusEffectManager.RemoveEffect"/> runs the row when the spell's last copy leaves the subject, whatever ended it:
/// its time, a dispel (which ends a spell as if its time had run out, PHB p.223), concentration, a dismissal or the rest
/// (SPL-058). So nothing stays behind that no effect holds.
///
/// Not here: the bonuses <see cref="StatusEffectManager.AddEffect"/> applies by itself, which RemoveEffect takes back by itself
/// (the ledger, sizes, Fly, Rage, the records of invisibility, an attribute enhancement with its hit points). Spells without a row
/// and the reason for each are listed in Tests.Magic.SpellEffectEndingsTests, which fails on a new field nobody ends.
///
/// Rules for a row: it writes no line in the combat log (the callers do), it may run when there is nothing left to end, and it
/// takes back an amount only while its flag stands. A handler adds the tracked effect first and sets its fields after that:
/// a new casting that replaces a running one ends the old one's fields on the way in. A caller that adds the effect without
/// the handler (a potion, a staff) sets no fields and says so (AddEffect's sideStateGoesOn), so the running ones stay.
/// </summary>
public static class SpellEffectEndings
{
    private static readonly Dictionary<string, Action<CharacterController>> Rows = new Dictionary<string, Action<CharacterController>>(StringComparer.Ordinal)
    {
        // Speed, and what goes with it
        [SpellNames.HASTE] = EndHaste,
        [SpellNames.SLOW] = EndSlow,
        [SpellNames.EXPEDITIOUS_RETREAT] = c => c.ClearExpeditiousRetreatEffect(),

        // Wards of the subject
        [SpellNames.MAGE_ARMOR] = EndMageArmor,
        [SpellNames.MAGIC_VESTMENT] = c => c.Stats.MagicVestmentACBonus = 0,
        [SpellNames.PROTECTION_FROM_ARROWS] = c => c.Stats.ActiveProtectionFromArrowsEffect = null,
        [SpellNames.STONESKIN] = c => c.Stats.ActiveStoneskinEffect = null,
        [SpellNames.ENTROPIC_SHIELD] = EndEntropicShield,
        [SpellNames.FIRE_SHIELD] = EndFireShield,
        [SpellNames.SANCTUARY] = EndSanctuary,
        [SpellNames.HIDE_FROM_UNDEAD] = EndHideFromUndead,
        [SpellNames.REMOVE_FEAR] = c => c.Stats.RemoveFearMoraleBonus = 0,
        [SpellNames.SHIELD_OTHER] = EndShieldOther,
        [SpellNames.DIMENSIONAL_ANCHOR] = c => c.Stats.ActiveDimensionalAnchorEffect = null,

        // Temporary hit points and hit points lent to the spell
        [SpellNames.FALSE_LIFE] = EndFalseLife,
        [SpellNames.SPECTRAL_HAND] = c => c.RemoveSpectralHandEffect(),

        // The cleric's flags with a counter of their own (EffectService.TickClericSpell2/3/4Durations)
        [SpellNames.DEATH_KNELL] = c => EffectService.ClearClericSpell2Flags(c.Stats, SpellNames.DEATH_KNELL, reverseDeathKnellStr: false), // its Strength is the effect's own
        [SpellNames.SILENCE] = c => EffectService.ClearClericSpell2Flags(c.Stats, SpellNames.SILENCE, reverseDeathKnellStr: false),
        [SpellNames.ALIGN_WEAPON] = c => EffectService.ClearClericSpell2Flags(c.Stats, SpellNames.ALIGN_WEAPON, reverseDeathKnellStr: false),
        [SpellNames.PRAYER] = EndPrayer,
        [SpellNames.DEATH_WARD] = EndDeathWard,
        [SpellNames.DIVINE_POWER] = EndDivinePower,
        [SpellNames.FREEDOM_OF_MOVEMENT] = EndFreedomOfMovement,
        [SpellNames.SPELL_IMMUNITY] = EndSpellImmunity,
        [SpellNames.REPEL_VERMIN] = EndRepelVermin,
        [SpellNames.NEUTRALIZE_POISON] = EndNeutralizePoison,

        // Weapons
        [SpellNames.MAGIC_STONE] = EndMagicStone,
        [SpellNames.SPIRITUAL_WEAPON] = EndSpiritualWeapon,

        // Shape, sight and light
        [SpellNames.DISGUISE_SELF] = c => c.ClearDisguiseSelfEffect(),
        [SpellNames.ALTER_SELF] = c => AlterSelfRules.End(c), // the caster's own physical qualities come back (PHB p.197; SPL-135)
        [SpellNames.SEE_INVISIBLE] = c => c.ClearSeeInvisibilityEffect(),
        [SpellNames.GLITTERDUST] = c => c.ClearGlitterdustEffect(),
        [SpellNames.DETECT_CHAOS] = c => EndDetection(c, SpellNames.DETECT_CHAOS),
        [SpellNames.DETECT_EVIL] = c => EndDetection(c, SpellNames.DETECT_EVIL),
        [SpellNames.DETECT_GOOD] = c => EndDetection(c, SpellNames.DETECT_GOOD),
        [SpellNames.DETECT_LAW] = c => EndDetection(c, SpellNames.DETECT_LAW),
        [SpellNames.DETECT_UNDEAD] = c => EndDetection(c, SpellNames.DETECT_UNDEAD),

        // Areas around the creature that bears the tracked effect
        [SpellNames.GLOBE_OF_INVULNERABILITY] = c => LesserGlobeOfInvulnerabilityAreaEffect.EndGlobesOf(c, SpellNames.GLOBE_OF_INVULNERABILITY), // PHB p.236; SPL-037
        [SpellNames.INVISIBILITY_PURGE] = InvisibilityPurgeEffect.EndFor,
        [SpellNames.INVISIBILITY_SPHERE] = c => InvisibilitySphereEffect.EndFor(c, "spell ended"), // for every member (PHB p.245)
        [SpellNames.MAGIC_CIRCLE_AGAINST_CHAOS] = c => EffectService.RemoveMagicCircle(c, SpellNames.MAGIC_CIRCLE_AGAINST_CHAOS),
        [SpellNames.MAGIC_CIRCLE_AGAINST_EVIL] = c => EffectService.RemoveMagicCircle(c, SpellNames.MAGIC_CIRCLE_AGAINST_EVIL),
        [SpellNames.MAGIC_CIRCLE_AGAINST_GOOD] = c => EffectService.RemoveMagicCircle(c, SpellNames.MAGIC_CIRCLE_AGAINST_GOOD),
        [SpellNames.MAGIC_CIRCLE_AGAINST_LAW] = c => EffectService.RemoveMagicCircle(c, SpellNames.MAGIC_CIRCLE_AGAINST_LAW),
    };

    /// <summary>The spells that have a row.</summary>
    public static IReadOnlyCollection<string> SpellIds => Rows.Keys;

    /// <summary>Ends what the spell <paramref name="spellId"/> keeps on <paramref name="subject"/> beside its tracked effect; nothing for a spell without a row.</summary>
    public static void End(string spellId, CharacterController subject)
    {
        if (string.IsNullOrEmpty(spellId) || subject == null || subject.Stats == null)
            return;
        if (Rows.TryGetValue(spellId, out Action<CharacterController> end))
            end(subject);
    }

    // ── The rows with more than one line ────────────────────────────────

    private static void EndHaste(CharacterController c)
    {
        c.ClearHasteEffect();
        c.Stats.HasteAttackBonus = 0;
        c.Stats.HasteACBonus = 0;
        c.Stats.HasteReflexBonus = 0;
    }

    private static void EndSlow(CharacterController c)
    {
        c.ClearSlowEffect();
        c.Stats.SlowAttackPenalty = 0;
        c.Stats.SlowACPenalty = 0;
        c.Stats.SlowReflexPenalty = 0;
        c.Stats.SlowSpeedMultiplier = 1f;
    }

    /// <summary>The caster's own fields; the armor bonus itself is the effect's (StatusEffectManager.RecomputeSpellArmor).</summary>
    private static void EndMageArmor(CharacterController c)
    {
        SpellcastingComponent spells = c.Spellcasting;
        if (spells == null)
            return;
        spells.MageArmorActive = false;
        spells.MageArmorACBonus = 0;
    }

    private static void EndEntropicShield(CharacterController c)
    {
        c.Stats.EntropicShieldActive = false;
        c.Stats.EntropicShieldCasterLevel = 0;
    }

    private static void EndFireShield(CharacterController c)
    {
        c.Stats.FireShieldActive = false;
        c.Stats.FireShieldIsWarm = false;
        c.Stats.FireShieldCasterLevel = 0;
        c.Stats.FireShieldDurationRounds = 0;
    }

    private static void EndSanctuary(CharacterController c)
    {
        CharacterStats stats = c.Stats;
        // The attackers' saves against this casting end with it (D6; a flag-only fixture keys on the stats).
        WardSaveLedger.ForgetWard(stats.ActiveSanctuaryEffect);
        WardSaveLedger.ForgetWard(stats);
        stats.SanctuaryActive = false;
        stats.SanctuaryDC = 0;
        stats.SanctuaryCasterLevel = 0;
        stats.ActiveSanctuaryEffect = null;
    }

    private static void EndHideFromUndead(CharacterController c)
    {
        CharacterStats stats = c.Stats;
        WardSaveLedger.ForgetWard(stats.ActiveHideFromUndeadEffect);
        WardSaveLedger.ForgetWard(stats);
        stats.HideFromUndeadActive = false;
        stats.HideFromUndeadDC = 0;
        stats.HideFromUndeadCasterLevel = 0;
        stats.ActiveHideFromUndeadEffect = null;
    }

    /// <summary>The link that shares the damage (PHB p.278) ends on both sides.</summary>
    private static void EndShieldOther(CharacterController c)
    {
        CharacterStats subject = c.Stats;
        if (!subject.ShieldOtherProtectedActive)
            return;

        CharacterStats protector = subject.ShieldOtherProtector != null ? subject.ShieldOtherProtector.Stats : null;
        if (protector != null && protector.ShieldOtherProtected != null && protector.ShieldOtherProtected.Stats == subject)
        {
            protector.ShieldOtherProtectorActive = false;
            protector.ShieldOtherProtected = null;
        }

        subject.ShieldOtherProtectedActive = false;
        subject.ShieldOtherProtector = null;
    }

    /// <summary>False Life's own record. Vampiric Touch keeps its points in the same place, and they last their own hour (PHB p.298; SPL-484).</summary>
    private static void EndFalseLife(CharacterController c)
    {
        if (c.ActiveFalseLifeEffect != null && c.ActiveFalseLifeEffect.SourceSpellId == SpellNames.FALSE_LIFE)
            c.RemoveFalseLifeEffect();
    }

    /// <summary>The flag stands for an ally's share. A foe's penalty is the same spell (PHB p.264), so its end leaves the flag while a bonus copy runs.</summary>
    private static void EndPrayer(CharacterController c)
    {
        StatusEffectManager effects = c.StatusEffectManager;
        if (effects != null && effects.ActiveEffects.Exists(e => e != null && e.Spell != null && e.Spell.SpellId == SpellNames.PRAYER && e.AppliedAttackBonus > 0))
            return;
        c.Stats.PrayerActive = false;
        c.Stats.PrayerRoundsRemaining = 0;
    }

    private static void EndDeathWard(CharacterController c)
    {
        c.Stats.DeathWardActive = false;
        c.Stats.DeathWardRoundsRemaining = 0;
    }

    /// <summary>Takes back what the casting added: the Strength, the temporary hit points (SPL-371) and the base attack bonus (PHB p.224).</summary>
    private static void EndDivinePower(CharacterController c)
    {
        CharacterStats stats = c.Stats;
        if (stats.DivinePowerActive)
        {
            stats.STR -= stats.DivinePowerStrBonus;
            stats.TempHP = Mathf.Max(0, stats.TempHP - stats.DivinePowerTempHP);
            stats.BaseAttackBonus -= stats.DivinePowerBABBonus;
        }
        stats.DivinePowerActive = false;
        stats.DivinePowerRoundsRemaining = 0;
        stats.DivinePowerStrBonus = 0;
        stats.DivinePowerTempHP = 0;
        stats.DivinePowerBABBonus = 0;
    }

    /// <summary>A worn ring of freedom of movement sets the same flag and keeps it (Inventory).</summary>
    private static void EndFreedomOfMovement(CharacterController c)
    {
        c.Stats.FreedomOfMovementActive = c.Stats.RingGrantsFreedomOfMovement;
        c.Stats.FreedomOfMovementRoundsRemaining = 0;
    }

    private static void EndSpellImmunity(CharacterController c)
    {
        c.Stats.SpellImmunityActive = false;
        c.Stats.SpellImmunityRoundsRemaining = 0;
        c.Stats.SpellImmunitySpellId = null;
    }

    private static void EndRepelVermin(CharacterController c)
    {
        c.Stats.RepelVerminActive = false;
        c.Stats.RepelVerminRoundsRemaining = 0;
    }

    private static void EndNeutralizePoison(CharacterController c)
    {
        c.Stats.NeutralizePoisonImmunityActive = false;
        c.Stats.NeutralizePoisonImmunityRoundsRemaining = 0;
    }

    private static void EndMagicStone(CharacterController c)
    {
        c.Stats.MagicStoneActive = false;
        c.Stats.MagicStoneCharges = 0;
        c.Stats.MagicStoneCasterLevel = 0;
    }

    private static void EndSpiritualWeapon(CharacterController c)
    {
        c.Stats.SpiritualWeaponActive = false;
        c.Stats.SpiritualWeaponTarget = null;
        c.Stats.SpiritualWeaponCasterLevel = 0;
        c.Stats.SpiritualWeaponRoundsRemaining = 0;
    }

    /// <summary>The record of this spell, and the squares it lit; a newer detection of another kind stays.</summary>
    private static void EndDetection(CharacterController c, string spellId)
    {
        if (c.ActiveAlignmentDetectionEffect == null || c.ActiveAlignmentDetectionEffect.SourceSpellId != spellId)
            return;
        c.RemoveAlignmentDetectionEffect();
        GameManager.Instance?.ClearDetectionHighlights();
    }
}
