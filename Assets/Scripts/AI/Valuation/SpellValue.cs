using DND35.AI.Knowledge;
using System;
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

namespace DND35.AI.Valuation
{
    /// <summary>
    /// The AI's estimate of what a spell's effect is worth, in expected hit points: the unit of <see cref="AttackValue"/>
    /// (batch 15 step 12, docs/designs/npc_spellcasting_batch15.md: AI-022, AI-069). Damage is the expected damage dealt;
    /// healing the expected hit points restored that the subject has lost; a protective buff the foes' expected damage it
    /// prevents; an offensive buff the subject's expected damage it adds; control the expected damage the affected foes do
    /// not deal while it lasts; a summon a creature's expected damage. Each is counted over at most
    /// <see cref="HorizonRounds"/> rounds. An estimate for choosing, never a rule: the cast core resolves the real spell.
    /// AISpellcastingStrategist.ScoreSpellComprehensive adds it as the score's "effect" term. Its reads of other creatures
    /// go through TargetNumbers with the caster as the observer; the long reasons (damage, buff, control, summon) are built
    /// only while a SpellScoreTerms collector is open. Known estimate gaps (AI-096): hit-die limits (Sleep's 4 HD, Color
    /// Spray's effects by HD, Daze's 4 HD) are not applied to the foes counted.
    /// </summary>
    public static class SpellValue
    {
        /// <summary>The rounds a lasting effect is counted for: an AI estimate of what is left of a fight at levels 1-8.</summary>
        public const int HorizonRounds = 3;

        /// <summary>The worth of one round of a foe's actions when it deals no expected damage (it still acts): 1 hit point.</summary>
        public const float MinimumFoeRound = 1f;

        /// <summary>A debuff (a penalty, not a lost turn) is counted at this share of a control effect on the same foe.</summary>
        public const float DebuffShare = 0.5f;

        /// <summary>
        /// The worth of a buff whose bonus is not modelled here (no AC, attack, damage, save, temporary hit point or
        /// reduction field): 1 + 1.5 per spell level hit points. Small, but above doing nothing.
        /// </summary>
        public static float UnmodelledBuffValue(int spellLevel) => 1f + 1.5f * Mathf.Max(0, spellLevel);

        /// <summary>A summoned creature's expected damage per round, by the summon spell's level: 1.5 + 2.5 per level.</summary>
        public static float SummonRoundDamage(int spellLevel) => 1.5f + 2.5f * Mathf.Max(0, spellLevel);

        /// <summary>
        /// Whether <see cref="Effect"/> values spells of <paramref name="type"/> (damage, healing, buffs, illusions,
        /// control, debuffs, summons); a dispel, wall, escape, divination or utility spell is valued by its situational
        /// terms only, so an effect of 0 says nothing about it.
        /// </summary>
        public static bool ValuesEffectType(SpellEffectType type)
            => type == SpellEffectType.Damage || type == SpellEffectType.Healing || type == SpellEffectType.Buff
               || type == SpellEffectType.Illusion || type == SpellEffectType.Control || type == SpellEffectType.Debuff
               || type == SpellEffectType.Summon;

        /// <summary>
        /// The expected-hit-point worth of <paramref name="spell"/> cast by <paramref name="caster"/> (see the class
        /// summary). <paramref name="target"/> is the turn's target (an enemy for a harmful spell, else the nearest enemy
        /// is read; an ally or the caster for a helpful one, else the caster); <paramref name="placement"/>, when the spell
        /// is an area the AI aimed, gives the number of creatures it reaches. 0 for an effect this estimate does not value
        /// (dispel, wall, escape, divination, utility: their situational terms value them). <paramref name="reason"/> says how.
        /// </summary>
        public static float Effect(SpellData spell, CharacterController caster, CharacterController target,
            List<CharacterController> allCombatants, AreaPlacement placement, out string reason)
        {
            reason = null;
            if (spell == null)
                return 0f;

            // Darkness, Deeper Darkness, Daylight and Faerie Fire change concealment (batch 16 step 8b): their worth is the
            // aim's, scored in expected hit points by ConcealmentValue (AreaAimSearch); none without an aim worth casting.
            if (ConcealmentValue.ValuesZone(spell) || ConcealmentValue.ValuesOutline(spell))
            {
                if (placement == null)
                {
                    reason = "no aim changes concealment for the better";
                    return 0f;
                }
                reason = placement.ValueReason;
                return placement.Value;
            }

            switch (spell.EffectType)
            {
                case SpellEffectType.Damage:
                    // An inflict spell on the healer's patient, a wounded undead ally, cures it (PHB p.244; AI-062).
                    if (placement == null && IsFriend(caster, target) && TargetNumbers.HealedBy(caster, spell, target))
                        return RestoreValue(spell, caster, target, out reason);
                    return DamageValue(spell, caster, target, allCombatants, placement, out reason);
                case SpellEffectType.Healing:
                {
                    float heal = HealingValue(spell, caster, target, allCombatants, out reason);
                    // A cure with nobody of its side to cure harms an undead foe (PHB p.215; batch 15 step 13, AI-062): the
                    // target choice then aims it at one (AISpellcastingStrategist.SelectBestSpellTarget).
                    if (heal <= 0f && SpellDiceRules.CuresHitPoints(spell))
                    {
                        float harm = HarmUndeadValue(spell, caster, target, allCombatants, out string harmReason);
                        if (harm > 0f)
                        {
                            reason = harmReason;
                            return harm;
                        }
                    }
                    return heal;
                }
                case SpellEffectType.Buff:
                    return BuffValue(spell, caster, target, allCombatants, placement, out reason);
                case SpellEffectType.Illusion:
                    return IllusionValue(spell, caster, target, allCombatants, out reason);
                case SpellEffectType.Control:
                    return ControlValue(spell, caster, target, allCombatants, placement, 1f, out reason);
                case SpellEffectType.Debuff:
                {
                    float control = ControlValue(spell, caster, target, allCombatants, placement, DebuffShare, out string controlReason);
                    float damage = spell.DamageCount > 0 || spell.MissileCount > 0
                        ? DamageValue(spell, caster, target, allCombatants, placement, out string damageReason) : 0f;
                    reason = damage > 0f && controlReason != null ? controlReason + "; damage " + Fmt(damage) : controlReason;
                    return control + damage;
                }
                case SpellEffectType.Summon:
                {
                    int level = Mathf.Max(1, CastingLevel(caster, spell));
                    float v = (HorizonRounds - 1) * SummonRoundDamage(level);
                    reason = SpellScoreTerms.Current == null ? null
                        : "summon " + Fmt(SummonRoundDamage(level)) + "/round x " + (HorizonRounds - 1) + " rounds";
                    return v;
                }
                default:
                    reason = spell.EffectType + " valued by its situational terms";
                    return 0f;
            }
        }

        // ── Damage ──

        /// <summary>
        /// Expected damage: the average at the caster's caster level (<see cref="AverageDamage"/>) less the foe's energy
        /// resistance, 0 against an immunity or a creature the energy does not harm (SpellDiceRules.Harms), times the
        /// chance the spell gets past spell resistance and the save's share (a damage spell's save halves it, the AI's
        /// estimate), times the foes an aimed area reaches.
        /// </summary>
        public static float DamageValue(SpellData spell, CharacterController caster, CharacterController target,
            List<CharacterController> allCombatants, AreaPlacement placement, out string reason)
        {
            CharacterController foe = FoeFor(spell, caster, target, allCombatants, placement, out string noFoe);
            if (noFoe != null)
            {
                reason = noFoe;
                return 0f;
            }
            float average = AverageDamage(spell, caster);
            float perFoe = average;
            string mitigation = null;
            if (foe != null)
            {
                if (spell.Energy != SpellEnergy.None && !TargetNumbers.HarmedBy(caster, spell, foe))
                {
                    reason = "its energy does not harm " + TargetNumbers.NameOf(caster, foe);
                    return 0f;
                }
                perFoe = Mathf.Max(0f, average - ResistanceAgainst(caster, foe, spell, out mitigation));
            }
            float save = SaveShare(spell, caster, foe, halfOnSave: true);
            float sr = SpellResistanceShare(spell, caster, foe);
            int count = placement != null ? Mathf.Max(1, placement.EnemiesHit) : 1;
            float value = perFoe * save * sr * count;
            reason = SpellScoreTerms.Current == null ? null
                : "damage " + Fmt(average) + (mitigation != null ? " " + mitigation : "")
                  + (save < 1f ? " x save " + Fmt(save) : "") + (sr < 1f ? " x SR " + Fmt(sr) : "")
                  + (count > 1 ? " x " + count + " foes" : "");
            return value;
        }

        /// <summary>
        /// The expected damage of one ram of a directed spell effect on <paramref name="foe"/> (batch 15 step 14, R12): a
        /// Flaming Sphere's 2d6 fire at the cast's metamagic (<see cref="AverageDamage"/> on the sphere's cast clone), less
        /// the foe's fire resistance, 0 against an immunity or a foe the energy does not harm, times the chance it gets past
        /// spell resistance and the save's share by the spell's own rule (Reflex negates, PHB p.232: SpellData.SaveHalves
        /// false). AIService.PlanDirectEffect reads it; an estimate for choosing, never a rule.
        /// </summary>
        public static float DirectedRamValue(SpellData spell, CharacterController caster, CharacterController foe)
        {
            if (spell == null || foe == null || !TargetNumbers.Alive(caster, foe))
                return 0f;
            if (spell.Energy != SpellEnergy.None && !TargetNumbers.HarmedBy(caster, spell, foe))
                return 0f;
            float perFoe = Mathf.Max(0f, AverageDamage(spell, caster) - ResistanceAgainst(caster, foe, spell, out _));
            return perFoe * SaveShare(spell, caster, foe, halfOnSave: spell.SaveHalves) * SpellResistanceShare(spell, caster, foe);
        }

        /// <summary>
        /// Average damage at the caster's caster level (SpellDiceRules, SPL-005); a custom resolver's dice where the
        /// spell's data dice are a placeholder (CustomSpellDice.TryDamageEstimate: Fireball's 1d6 per level); Magic
        /// Missile counts the caster's missiles. The AI's one damage estimate (the strategist and the profile read it).
        /// </summary>
        public static float AverageDamage(SpellData spell, CharacterController caster)
        {
            if (spell == null)
                return 0f;
            int casterLevel = DiceCasterLevel(caster, spell);
            SpellDice damage = CustomSpellDice.TryDamageEstimate(spell, casterLevel, out SpellDice custom) ? custom : SpellDiceRules.Damage(spell, casterLevel);
            int missiles = 0;
            if (spell.AutoHit && spell.MissileCount > 0)
            {
                // The caster's own missiles (PHB p.251: 1 + 1 per two caster levels above 1st, at most 5; SpellCaster.MissileCountFor,
                // the count the cast resolves; batch 15 step 12 review), each 1d4+1 on average 3.5.
                // A spell-like candidate's at its ability's caster level (MM p.315), as the cast core's open request gives it
                // (batch 16 step 16 review): MissileCountFor reads the class level or Hit Dice while no cast is open.
                missiles = AiSpellLikeCandidates.IsSpellLikeCandidate(spell)
                    ? MissilesAt(casterLevel)
                    : caster != null ? SpellCaster.MissileCountFor(caster, caster.Stats, spell) : spell.MissileCount;
            }
            return Mathf.Max(damage.Average, missiles * ((spell.DamageDice + 1) / 2f + spell.BonusDamage));
        }

        private static int MissilesAt(int casterLevel) => Mathf.Clamp(1 + (casterLevel - 1) / 2, 1, 5);

        /// <summary>
        /// What a foe's <paramref name="spell"/> is taken to be worth to it when all that is known is the spell and a guess at the
        /// caster level (batch 17 step 20; <see cref="EstimatedNumbers"/>): its dice, three quarters of them for damage that a save
        /// may halve; for the rest the plain value of its level. The same effect types as <see cref="Effect"/> values, 0 for the others.
        /// </summary>
        public static float WorthToExpect(SpellData spell, int casterLevel)
        {
            if (spell == null || ConcealmentValue.ValuesZone(spell) || ConcealmentValue.ValuesOutline(spell))
                return 0f;
            switch (spell.EffectType)
            {
                case SpellEffectType.Damage:
                {
                    SpellDice dice = CustomSpellDice.TryDamageEstimate(spell, casterLevel, out SpellDice custom) ? custom : SpellDiceRules.Damage(spell, casterLevel);
                    int missiles = spell.AutoHit && spell.MissileCount > 0 ? MissilesAt(casterLevel) : 0;
                    float average = Mathf.Max(dice.Average, missiles * ((spell.DamageDice + 1) / 2f + spell.BonusDamage));
                    return spell.AllowsSavingThrow ? 0.75f * average : average;
                }
                case SpellEffectType.Healing:
                    return SpellDiceRules.Healing(spell, casterLevel).Average;
                case SpellEffectType.Summon:
                    return (HorizonRounds - 1) * SummonRoundDamage(Mathf.Max(1, spell.SpellLevel));
                case SpellEffectType.Control: // a creature of its level held for the horizon, half the time
                    return 0.5f * HorizonRounds * SummonRoundDamage(spell.SpellLevel);
                case SpellEffectType.Debuff:
                    return DebuffShare * 0.5f * HorizonRounds * SummonRoundDamage(spell.SpellLevel);
                case SpellEffectType.Buff:
                case SpellEffectType.Illusion:
                    return UnmodelledBuffValue(spell.SpellLevel);
                default:
                    return 0f;
            }
        }

        /// <summary>
        /// The caster level the AI sizes a spell's dice and caster-level terms at: a spell-like candidate's ability caster
        /// level (MM p.315: the stated one, else the Hit Dice; AiItemCastCandidates.CasterLevelFor), which the cast core reads
        /// from the request (batch 16 step 16 review), else SpellDiceRules.CasterLevelFor (the class level or Hit Dice). A
        /// scroll's or wand's plain dice are baked at its caster level (BakeForCasterLevel); its custom dice and missile count
        /// are not yet valued at it (AI-107).
        /// </summary>
        private static int DiceCasterLevel(CharacterController caster, SpellData spell)
            => AiSpellLikeCandidates.IsSpellLikeCandidate(spell)
                ? AiItemCastCandidates.CasterLevelFor(caster, spell)
                : SpellDiceRules.CasterLevelFor(caster != null ? caster.Stats : null, spell);

        /// <summary>The foe's resistance to the spell's damage type: its amount, or a large number for an immunity; 0 without one.</summary>
        private static float ResistanceAgainst(CharacterController caster, CharacterController foe, SpellData spell, out string note)
        {
            note = null;
            if (foe == null || string.IsNullOrEmpty(spell.DamageType))
                return 0f;
            DamageType type = DamageTextUtils.ParseSingleDamageType(spell.DamageType);
            if (type == DamageType.Untyped || type == DamageType.Force)
                return 0f;
            int resistance = TargetNumbers.EnergyResistance(caster, foe, type);
            if (resistance < 0)
            {
                note = "(immune)";
                return 10000f;
            }
            if (resistance > 0)
            {
                note = "- resist " + resistance;
                return resistance;
            }
            return 0f;
        }

        // ── Healing ──

        /// <summary>
        /// Expected hit points restored: the cure's average at the caster's caster level, up to what the subject has lost
        /// (the turn's target when it is an ally or the caster, else the most wounded ally the cure heals). 0 when no one it
        /// heals is hurt, or for a Healing spell that restores no hit points.
        /// </summary>
        public static float HealingValue(SpellData spell, CharacterController caster, CharacterController target,
            List<CharacterController> allCombatants, out string reason)
        {
            int casterLevel = DiceCasterLevel(caster, spell);
            float heal = SpellDiceRules.Healing(spell, casterLevel).Average;
            if (heal <= 0f)
            {
                reason = "restores no hit points";
                return 0f;
            }
            CharacterController subject = IsFriend(caster, target) && Wounded(caster, target) > 0 && TargetNumbers.HealedBy(caster, spell, target)
                ? target : MostWoundedFriend(caster, spell, allCombatants);
            if (subject == null)
            {
                reason = "heal " + Fmt(heal) + ", nobody it heals is hurt";
                return 0f;
            }
            float value = Mathf.Min(heal, Wounded(caster, subject));
            reason = "heal " + Fmt(heal) + " of " + Wounded(caster, subject) + " lost by " + TargetNumbers.NameOf(caster, subject);
            return value;
        }

        private static int Wounded(CharacterController caster, CharacterController c) => TargetNumbers.HitPointsLost(caster, c);

        /// <summary>
        /// An inflict spell cast to cure <paramref name="patient"/>, a wounded undead ally (PHB p.244; batch 15 step 13,
        /// AI-062): the spell's average dice at the caster's caster level, up to what the patient has lost, as a cure is
        /// valued (<see cref="HealingValue"/>).
        /// </summary>
        public static float RestoreValue(SpellData spell, CharacterController caster, CharacterController patient, out string reason)
        {
            int casterLevel = DiceCasterLevel(caster, spell);
            float heal = SpellDiceRules.Damage(spell, casterLevel).Average;
            int lost = Wounded(caster, patient);
            float value = Mathf.Min(heal, lost);
            reason = "negative energy cures " + Fmt(heal) + " of " + lost + " lost by " + TargetNumbers.NameOf(caster, patient);
            return Mathf.Max(0f, value);
        }

        /// <summary>
        /// A cure cast on an undead foe, which it harms (PHB p.215; batch 15 step 13, AI-062): the cure's average at the
        /// caster's caster level, times the foe's Will save share (half on a success) and the chance to beat its spell
        /// resistance, which applies to a cure on an undead (the cast's rule, SpellCaster.Cast). The foe is the turn's target
        /// when the cure harms it, else the nearest foe it harms; 0 with none.
        /// </summary>
        public static float HarmUndeadValue(SpellData spell, CharacterController caster, CharacterController target,
            List<CharacterController> allCombatants, out string reason)
        {
            reason = null;
            CharacterController foe = target != null && TargetNumbers.Alive(caster, target) && caster != null && TeamUtility.IsEnemy(caster, target)
                                      && TargetNumbers.HarmedBy(caster, spell, target) && !TargetNumbers.SwarmImmuneTo(caster, spell, target)
                ? target
                : NearestEnemyWhere(caster, allCombatants, c => TargetNumbers.HarmedBy(caster, spell, c) && !TargetNumbers.SwarmImmuneTo(caster, spell, c));
            if (foe == null)
                return 0f;
            int casterLevel = DiceCasterLevel(caster, spell);
            float average = SpellDiceRules.Healing(spell, casterLevel).Average;
            float save = 0.75f;
            int? bonus = TargetNumbers.SaveBonusAgainst(caster, foe, "Will");
            if (bonus != null && caster != null && caster.Stats != null)
            {
                float success = Mathf.Clamp((21f + bonus.Value - SpellUtilities.GetSpellSaveDC(caster, spell)) / 20f, 0.05f, 0.95f);
                save = (1f - success) + 0.5f * success;
            }
            float sr = 1f;
            int resistance = TargetNumbers.SpellResistanceOf(caster, foe);
            if (resistance > 0 && caster != null && caster.Stats != null)
                sr = AISpellcastingStrategist.SpellResistanceSuccessChance(
                    AiItemCastCandidates.CasterLevelFor(caster, spell) + FeatManager.GetSpellPenetrationBonus(caster.Stats), resistance);
            float value = average * save * sr;
            reason = SpellScoreTerms.Current == null ? null
                : "positive energy harms " + TargetNumbers.NameOf(caster, foe) + " " + Fmt(average) + " x Will half " + Fmt(save) + (sr < 1f ? " x SR " + Fmt(sr) : "");
            return value;
        }

        private static CharacterController MostWoundedFriend(CharacterController caster, SpellData spell, List<CharacterController> all)
        {
            CharacterController best = null;
            int bestLost = 0;
            if (caster != null && caster.Stats != null && !caster.Stats.IsDead && SpellDiceRules.Heals(spell, caster.Stats) && Wounded(caster, caster) > bestLost)
            {
                best = caster;
                bestLost = Wounded(caster, caster);
            }
            if (all == null)
                return best;
            for (int i = 0; i < all.Count; i++)
            {
                CharacterController c = all[i];
                if (c == null || c == caster || !TargetNumbers.Alive(caster, c) || !TeamUtility.IsAlly(caster, c))
                    continue;
                if (!TargetNumbers.HealedBy(caster, spell, c))
                    continue;
                int lost = Wounded(caster, c);
                if (lost > bestLost)
                {
                    best = c;
                    bestLost = lost;
                }
            }
            return best;
        }

        // ── Buffs and illusions ──

        /// <summary>
        /// A buff's expected worth to its subject (the turn's target when it is an ally or the caster, else the caster)
        /// over its rounds, at most <see cref="HorizonRounds"/>:
        /// <list type="bullet">
        /// <item>the AC it adds, net of the subject's bonuses of the same type (PHB p.171: armor, shield, deflection and
        /// natural armor enhancement bonuses do not stack; <see cref="TargetNumbers.ArmorClassGain"/>), and a Dexterity
        /// buff's +1 per 2 points, as the nearest foe's expected round damage it prevents (AttackValue.ExpectedRoundDamage
        /// at the subject's AC and at the higher AC);</item>
        /// <item>its attack and damage bonus, and a Strength buff's +1 per 2 points to both (PHB p.8: Strength adds to
        /// melee attack and damage), as the subject's expected round damage it adds against that foe;</item>
        /// <item>damage reduction or resistance at half its amount a round; a bonus on every save at half a point a round,
        /// on one save (a Dexterity, Constitution or Wisdom buff's +1 per 2 points: Reflex, Fortitude, Will, PHB p.8-9) at
        /// a third of that;</item>
        /// <item>temporary hit points once, and a Constitution buff's +1 hit point per 2 points per hit die once (PHB p.8);</item>
        /// <item>Enlarge and Reduce Person (<see cref="SizeChangeShift"/>): their Strength and Dexterity changes, the new
        /// size's attack and AC modifier and the weapon's dice one size up or down (<see cref="TargetNumbers.SizeStepHitChange"/>),
        /// so either can be worth less than nothing on a subject it does not suit (reach is not counted);</item>
        /// <item>an Intelligence or Charisma buff, or a buff with none of these fields, <see cref="UnmodelledBuffValue"/>
        /// (its skill and spell-DC worth is not modelled; batch 15 step 12 review).</item>
        /// </list>
        /// An aimed area buff counts each ally it reaches. The reason is built only while a SpellScoreTerms collector is open.
        /// </summary>
        public static float BuffValue(SpellData spell, CharacterController caster, CharacterController target,
            List<CharacterController> allCombatants, AreaPlacement placement, out string reason)
        {
            if (spell.SpellId == SpellNames.ALTER_SELF)
                return AlterSelfValue(spell, caster, allCombatants, out reason);
            bool trace = SpellScoreTerms.Current != null;
            CharacterController subject = IsFriend(caster, target) ? target : caster;
            CharacterController foe = NearestEnemy(subject ?? caster, caster, allCombatants);
            int rounds = LastingRounds(spell, caster);
            float perRound = 0f;
            float once = 0f;
            bool modelled = false;
            List<string> parts = trace ? new List<string>() : null;

            // An ability buff's modifier change (an enhancement bonus of +4 is +2 to the modifier, PHB p.8), by ability.
            string stat = string.IsNullOrEmpty(spell.BuffStatName) ? null : spell.BuffStatName.Trim().ToUpperInvariant();
            int statMod = spell.BuffStatBonus > 0 && stat != null ? spell.BuffStatBonus / 2 : 0;
            int strMod = stat == "STR" ? statMod : 0;
            int dexMod = stat == "DEX" ? statMod : 0;
            int conMod = stat == "CON" ? statMod : 0;
            int wisMod = stat == "WIS" ? statMod : 0;

            // Enlarge and Reduce Person (PHB p.226, p.269; StatusEffectManager's size shift): one size step, +2 or -2
            // Strength and the opposite Dexterity change, the new size's attack and AC modifier (PHB p.134), and the
            // weapon's dice at the new size (DMG p.28).
            int sizeShift = SizeChangeShift(spell);
            int sizeMod = 0;
            float diceChange = 0f;
            if (sizeShift != 0)
            {
                strMod = sizeShift;
                dexMod = -sizeShift;
                sizeMod = -sizeShift;
                diceChange = TargetNumbers.SizeStepHitChange(caster, subject, sizeShift);
            }

            int armor = spell.BuffACBonus;
            int natural = 0;
            if (string.Equals(spell.BuffType, SpellData.NaturalArmorBuffType, StringComparison.OrdinalIgnoreCase))
            {
                natural = string.Equals(spell.SpellId, SpellNames.BARKSKIN, StringComparison.Ordinal)
                    ? GameManager.BarkskinNaturalArmorBonus(DiceCasterLevel(caster, spell))
                    : spell.BuffACBonus;
                armor = 0;
            }
            int typedAC = armor + spell.BuffShieldBonus + spell.BuffDeflectionBonus + natural;
            if (typedAC > 0 || dexMod != 0 || sizeMod != 0)
            {
                modelled = true;
                int ac = (typedAC > 0 ? TargetNumbers.ArmorClassGain(caster, subject, armor, spell.BuffShieldBonus, spell.BuffDeflectionBonus, natural) : 0)
                    + dexMod + sizeMod;
                if (ac != 0 && subject != null && foe != null)
                {
                    // Negative for a lower AC (Enlarge Person): the extra damage the subject takes.
                    int subjectAC = TargetNumbers.ArmorClassOf(caster, subject);
                    float prevented = AttackValue.ExpectedRoundDamage(foe, subjectAC, subject, observer: caster)
                        - AttackValue.ExpectedRoundDamage(foe, subjectAC + ac, subject, observer: caster);
                    perRound += prevented;
                    parts?.Add(ac.ToString("+0;-0") + " AC saves " + Fmt(prevented) + "/round");
                }
                else
                {
                    parts?.Add(ac == 0 ? "its AC bonus does not stack" : "no foe");
                }
            }

            int attack = spell.BuffAttackBonus + strMod + sizeMod;
            int damage = spell.BuffDamageBonus + strMod;
            if (attack != 0 || damage != 0 || diceChange != 0f)
            {
                modelled = true;
                if (subject != null && foe != null)
                {
                    int foeAC = TargetNumbers.ArmorClassOf(caster, foe);
                    float now = AttackValue.ExpectedRoundDamage(subject, foeAC, foe, observer: caster);
                    float withAttack = AttackValue.ExpectedRoundDamage(subject, foeAC - attack, foe, observer: caster);
                    float hits = now / Mathf.Max(1f, AttackValue.AverageMeleeDamage(subject, caster));
                    float added = (withAttack - now) + (damage + diceChange) * hits;
                    perRound += added;
                    parts?.Add(attack.ToString("+0;-0") + "/" + Fmt(damage + diceChange) + " damage adds " + Fmt(added) + "/round");
                }
            }

            int reduction = spell.BuffDamageReductionAmount + spell.BuffDamageResistanceAmount;
            if (reduction > 0)
            {
                modelled = true;
                perRound += 0.5f * reduction;
                parts?.Add("reduction " + reduction);
            }
            if (spell.BuffSaveBonus > 0)
            {
                modelled = true;
                perRound += 0.5f * spell.BuffSaveBonus;
                parts?.Add("+" + spell.BuffSaveBonus + " saves");
            }
            int oneSave = dexMod + conMod + wisMod;
            if (oneSave != 0)
            {
                modelled = true;
                perRound += 0.5f * oneSave / 3f;
                parts?.Add(oneSave.ToString("+0;-0") + " " + (dexMod != 0 ? "Reflex" : conMod > 0 ? "Fortitude" : "Will"));
            }

            if (spell.BuffTempHP > 0)
            {
                modelled = true;
                once += spell.BuffTempHP;
                parts?.Add(spell.BuffTempHP + " temp HP");
            }
            if (conMod > 0)
            {
                int hp = conMod * Mathf.Max(1, TargetNumbers.HitDiceOf(caster, subject));
                once += hp;
                parts?.Add(hp + " hit points");
            }

            float value = perRound * rounds + once;
            if (!modelled)
            {
                value = UnmodelledBuffValue(CastingLevel(caster, spell));
                parts?.Add(statMod > 0 ? stat + " bonus not modelled" : "bonus not modelled");
            }
            else if (perRound > 0f)
            {
                parts?.Add("x " + rounds + " rounds");
            }

            int count = 1;
            if (placement != null)
            {
                AreaAimPolarity polarity = AreaAimSearch.PolarityOf(spell);
                count = Mathf.Max(1, placement.AlliesBenefited + (polarity == AreaAimPolarity.Mixed ? placement.EnemiesHit : 0));
                if (count > 1)
                    parts?.Add("x " + count + " creatures");
            }
            reason = parts != null ? string.Join(", ", parts) : null;
            return value * count;
        }

        /// <summary>
        /// Alter Self's worth (PHB p.197; batch 15 step 19, SPL-135, DC7) for the form the AI decider would take
        /// (AlterSelfRules.ChooseFormForAI against the nearest foe), over its rounds: the natural weapons' expected round
        /// damage above the caster's present attack (only with no weapon in hand; beside a held weapon the form's natural
        /// attacks join the full attack, combat basics step 6, but this value does not count them yet, AI-109), plus the nearest foe's expected round damage the form's natural armor and size change prevent (less
        /// when the form lowers the caster's AC). Never below 0; 0 when the caster has no form or no foe is near.
        /// </summary>
        public static float AlterSelfValue(SpellData spell, CharacterController caster, List<CharacterController> allCombatants, out string reason)
        {
            reason = null;
            if (caster == null || caster.Stats == null)
                return 0f;
            CharacterController foe = NearestEnemy(caster, caster, allCombatants);
            // The form pool at the cast's caster level: a scroll's or wand's own for an item candidate (DMG p.238, p.245), as
            // AiCastDecider.FillAiChoices and the Legality stage read it from the request (CasterLevelRules.For).
            int casterLevel = AiItemCastCandidates.CasterLevelFor(caster, spell);
            NPCDefinition form = AlterSelfRules.ChooseFormForAI(caster, casterLevel, foe, out float formAttack);
            if (form == null || foe == null)
            {
                reason = form == null ? "no form to take" : "no foe";
                return 0f;
            }
            CharacterStats st = caster.Stats;
            int foeAC = TargetNumbers.ArmorClassOf(caster, foe);
            float perRound = 0f;
            float attackGain = 0f;
            if (caster.GetEquippedMainWeapon() == null)
                attackGain = Mathf.Max(0f, formAttack - AttackValue.ExpectedRoundDamage(caster, foeAC, foe, observer: caster));
            perRound += attackGain;
            int ac = (form.NaturalArmorBonus - st.NaturalArmorBonus) + (form.SizeCategory.GetAttackAndAcModifier() - st.BaseSizeCategory.GetAttackAndAcModifier());
            float prevented = 0f;
            if (ac != 0)
            {
                int subjectAC = TargetNumbers.ArmorClassOf(caster, caster);
                prevented = AttackValue.ExpectedRoundDamage(foe, subjectAC, caster, observer: caster) - AttackValue.ExpectedRoundDamage(foe, subjectAC + ac, caster, observer: caster);
                perRound += prevented;
            }
            int rounds = LastingRounds(spell, caster);
            if (SpellScoreTerms.Current != null)
                reason = form.Name + ": attacks +" + Fmt(attackGain) + "/round, " + ac.ToString("+0;-0") + " AC saves " + Fmt(prevented) + "/round x " + rounds + " rounds";
            return Mathf.Max(0f, perRound) * rounds;
        }

        /// <summary>+1 for Enlarge Person (one size larger), -1 for Reduce Person (one smaller), their mass forms included; else 0.</summary>
        public static int SizeChangeShift(SpellData spell)
        {
            if (spell == null)
                return 0;
            if (spell.SpellId == SpellNames.ENLARGE_PERSON || spell.SpellId == SpellNames.MASS_ENLARGE_PERSON)
                return 1;
            if (spell.SpellId == SpellNames.REDUCE_PERSON || spell.SpellId == SpellNames.MASS_REDUCE_PERSON)
                return -1;
            return 0;
        }

        /// <summary>
        /// An illusion that hides or doubles its subject (Invisibility, Mirror Image, Displacement): half the nearest foe's
        /// expected round damage against the subject, over its rounds; an illusion with no subject to protect, its
        /// unmodelled worth.
        /// </summary>
        public static float IllusionValue(SpellData spell, CharacterController caster, CharacterController target,
            List<CharacterController> allCombatants, out string reason)
        {
            CharacterController subject = IsFriend(caster, target) ? target : caster;
            CharacterController foe = NearestEnemy(subject ?? caster, caster, allCombatants);
            if (subject == null || foe == null)
            {
                reason = "no foe to hide from";
                return UnmodelledBuffValue(CastingLevel(caster, spell));
            }
            int rounds = LastingRounds(spell, caster);
            float perRound = 0.5f * Mathf.Max(MinimumFoeRound, AttackValue.ExpectedRoundDamage(foe, TargetNumbers.ArmorClassOf(caster, subject), subject, observer: caster));
            reason = "misses half of " + Fmt(perRound * 2f) + "/round x " + rounds + " rounds";
            return perRound * rounds;
        }

        // ── Control and debuffs ──

        /// <summary>
        /// Control: the chance each foe is affected (past spell resistance and its save; 0 for a mind-affecting spell on
        /// an immune foe) times the foe's expected round damage against the caster (at least <see cref="MinimumFoeRound"/>)
        /// times the effect's rounds, at most <see cref="HorizonRounds"/>; times the foes an aimed area reaches; times
        /// <paramref name="share"/> (a debuff counts <see cref="DebuffShare"/>).
        /// </summary>
        public static float ControlValue(SpellData spell, CharacterController caster, CharacterController target,
            List<CharacterController> allCombatants, AreaPlacement placement, float share, out string reason)
        {
            CharacterController foe = FoeFor(spell, caster, target, allCombatants, placement, out string noFoe);
            if (noFoe != null)
            {
                reason = noFoe;
                return 0f;
            }
            if (foe != null && spell.IsMindAffecting && TargetNumbers.ImmuneToMindAffecting(caster, foe))
            {
                reason = TargetNumbers.NameOf(caster, foe) + " is immune to mind-affecting effects";
                return 0f;
            }
            // A foe that cannot understand a language-dependent spell (PHB p.174) or already follows a suggestion from this
            // caster's side is never the foe valued: FoeFor takes the nearest other one, or none (batch 16 step 8c).
            float affected = SaveShare(spell, caster, foe, halfOnSave: false) * SpellResistanceShare(spell, caster, foe);
            float foeRound = MinimumFoeRound;
            if (foe != null && caster != null && caster.Stats != null)
                foeRound = Mathf.Max(MinimumFoeRound, AttackValue.ExpectedRoundDamage(foe, caster.Stats.ArmorClass, caster, observer: caster));
            int rounds = LastingRounds(spell, caster);
            int count = placement != null ? Mathf.Max(1, placement.EnemiesHit) : 1;
            float value = affected * foeRound * rounds * count * share;
            reason = SpellScoreTerms.Current == null ? null
                : (share < 1f ? "debuff " + Fmt(share) + " x " : "") + "denies " + Fmt(foeRound) + "/round x " + rounds
                  + " rounds x affected " + Fmt(affected) + (count > 1 ? " x " + count + " foes" : "");
            return value;
        }

        // ── Shared estimates ──

        /// <summary>
        /// The share of the spell's effect a foe takes after its save: 1 with no save; else the chance it fails (d20 + its
        /// save bonus against the spell's DC, SpellUtilities.GetSpellSaveDC; a natural 1 fails and a 20 succeeds, PHB p.177)
        /// plus, when <paramref name="halfOnSave"/>, half the chance it succeeds. Without a foe or a caster, an even chance.
        /// </summary>
        public static float SaveShare(SpellData spell, CharacterController caster, CharacterController foe, bool halfOnSave)
        {
            if (spell == null || !spell.AllowsSavingThrow || string.IsNullOrEmpty(spell.SavingThrowType)
                || spell.SavingThrowType.IndexOf("None", StringComparison.OrdinalIgnoreCase) >= 0)
                return 1f;
            float success = 0.5f;
            if (foe != null && caster != null && caster.Stats != null)
            {
                int? bonus = TargetNumbers.SaveBonusAgainst(caster, foe, spell.SavingThrowType);
                if (bonus == null)
                    return 1f;
                int dc = SpellUtilities.GetSpellSaveDC(caster, spell);
                success = Mathf.Clamp((21f + bonus.Value - dc) / 20f, 0.05f, 0.95f);
            }
            return (1f - success) + (halfOnSave ? 0.5f * success : 0f);
        }

        /// <summary>The chance the spell gets past the foe's spell resistance (PHB p.177; Spell Penetration counted); 1 without it.</summary>
        public static float SpellResistanceShare(SpellData spell, CharacterController caster, CharacterController foe)
        {
            int resistance = TargetNumbers.SpellResistanceOf(caster, foe);
            if (spell == null || !spell.SpellResistanceApplies || resistance <= 0 || caster == null || caster.Stats == null)
                return 1f;
            int effective = AiItemCastCandidates.CasterLevelFor(caster, spell) + FeatManager.GetSpellPenetrationBonus(caster.Stats);
            return AISpellcastingStrategist.SpellResistanceSuccessChance(effective, resistance);
        }

        /// <summary>The rounds a lasting effect is counted for: its duration at the caster's level, 1 to <see cref="HorizonRounds"/>.</summary>
        public static int LastingRounds(SpellData spell, CharacterController caster)
        {
            // A scroll or wand candidate lasts by its item's caster level (DMG p.238, p.245; batch 15 step 16).
            // A spell-like candidate by its ability's caster level (MM p.315; batch 16 step 16).
            int casterLevel = AiItemCastCandidates.IsItemCandidate(spell) || AiSpellLikeCandidates.IsSpellLikeCandidate(spell)
                ? AiItemCastCandidates.CasterLevelFor(caster, spell)
                : DiceCasterLevel(caster, spell);
            int rounds = SpellDurationRules.Rounds(spell, casterLevel);
            if (rounds == SpellDurationRules.PermanentRounds || rounds == SpellDurationRules.ConcentrationRounds)
                return HorizonRounds;
            return Mathf.Clamp(rounds, 1, HorizonRounds);
        }

        /// <summary>The spell's level for the caster's casting class (R5), else its listed level.</summary>
        public static int CastingLevel(CharacterController caster, SpellData spell)
            // A spell-like candidate's clone carries the MM p.315 level (SpellLikeAbilityRules.BuildSpell; batch 16 step 16).
            => AiSpellLikeCandidates.IsSpellLikeCandidate(spell) ? spell.SpellLevel
                : caster != null && caster.Spellcasting != null ? caster.Spellcasting.GetCastingSpellLevel(spell) : spell != null ? spell.SpellLevel : 0;

        private static bool IsFriend(CharacterController caster, CharacterController c)
            => c != null && TargetNumbers.Alive(caster, c) && (c == caster || (caster != null && TeamUtility.IsAlly(caster, c)));

        /// <summary>
        /// The foe a harmful spell is valued against: <see cref="EnemyFor"/>, except that a single-target spell (no aimed
        /// area) is never valued against a foe the aim (AISpellcastingStrategist.SelectBestEnemyTarget) refuses: a swarm it
        /// cannot affect (MM p.316; TargetNumbers.SwarmImmuneTo; batch 15 step 13, AI-059), a foe that cannot understand a
        /// language-dependent spell (PHB p.174; TargetNumbers.LanguageProblem) or one already following a suggestion from
        /// the caster's side (TargetNumbers.SuggestedBySide; batch 16 step 8c review): then the nearest foe it can affect.
        /// When every foe is refused, <paramref name="noFoe"/> says why for the first and the spell is worth nothing; else
        /// it is null.
        /// </summary>
        public static CharacterController FoeFor(SpellData spell, CharacterController caster, CharacterController target,
            List<CharacterController> all, AreaPlacement placement, out string noFoe)
        {
            noFoe = null;
            CharacterController foe = EnemyFor(caster, target, all);
            if (placement != null || foe == null)
                return foe;
            string refusal = SingleTargetRefusal(spell, caster, foe);
            if (refusal == null)
                return foe;
            CharacterController other = NearestEnemyWhere(caster, all, c => SingleTargetRefusal(spell, caster, c) == null);
            if (other == null)
                noFoe = TargetNumbers.NameOf(caster, foe) + " " + refusal;
            return other;
        }

        /// <summary>
        /// Why a single-target <paramref name="spell"/> would do nothing to <paramref name="foe"/> (see <see cref="FoeFor"/>),
        /// or null.
        /// </summary>
        private static string SingleTargetRefusal(SpellData spell, CharacterController caster, CharacterController foe)
        {
            if (TargetNumbers.SwarmImmuneTo(caster, spell, foe))
                return "is a swarm, immune to a spell that targets creatures";
            string language = TargetNumbers.LanguageProblem(caster, spell, caster, foe);
            if (language != null)
                return language;
            if (spell != null && spell.SpellId == SpellNames.SUGGESTION && TargetNumbers.SuggestedBySide(caster, foe, caster))
                return "already follows a suggestion from this caster's side";
            return null;
        }

        /// <summary>The living enemy of <paramref name="caster"/> nearest to it that passes <paramref name="where"/>; null without one.</summary>
        private static CharacterController NearestEnemyWhere(CharacterController caster, List<CharacterController> all, Func<CharacterController, bool> where)
        {
            if (caster == null || all == null)
                return null;
            CharacterController best = null;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                CharacterController c = all[i];
                if (c == null || !TargetNumbers.Alive(caster, c) || !TeamUtility.IsEnemy(caster, c) || !where(c))
                    continue;
                int d = KnownPlace.AnchorDistance(caster, c);
                if (d < bestDistance)
                {
                    best = c;
                    bestDistance = d;
                }
            }
            return best;
        }

        /// <summary>The turn's target when it is a living enemy of the caster, else the caster's nearest enemy.</summary>
        public static CharacterController EnemyFor(CharacterController caster, CharacterController target, List<CharacterController> all)
        {
            if (target != null && TargetNumbers.Alive(caster, target) && caster != null && TeamUtility.IsEnemy(caster, target))
                return target;
            return NearestEnemy(caster, caster, all);
        }

        /// <summary>The living enemy of <paramref name="side"/> nearest to <paramref name="from"/>; null without one.</summary>
        private static CharacterController NearestEnemy(CharacterController from, CharacterController side, List<CharacterController> all)
        {
            if (from == null || side == null || all == null)
                return null;
            CharacterController best = null;
            int bestDistance = int.MaxValue;
            UnityEngine.Vector2Int near = KnownPlace.SquareOf(side, from) ?? KnownPlace.Of(side, side).Square; // an ally out of sight has none
            for (int i = 0; i < all.Count; i++)
            {
                CharacterController c = all[i];
                if (c == null || !TargetNumbers.Alive(side, c) || !TeamUtility.IsEnemy(side, c))
                    continue;
                int d = KnownPlace.AnchorDistance(side, near, c);
                if (d < bestDistance)
                {
                    best = c;
                    bestDistance = d;
                }
            }
            return best;
        }

        internal static string Fmt(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }
}
