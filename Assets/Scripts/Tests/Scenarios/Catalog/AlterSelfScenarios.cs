#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 15 step 19 (b15-alter-self, R16, DC7; SPL-135; docs/designs/npc_spellcasting_batch15.md): Alter Self (PHB
    /// p.197) gives its caster the chosen form's natural armor, natural weapons, size and land speed while it keeps its own
    /// ability scores and base attack bonus; one rule for every caster (AlterSelfRules, GameManager.ApplyAlterSelfEffect).
    /// <para>rules/alter-self-natural-attacks-ui: an unarmed human wizard 5 (Ui) picks the lizardfolk from the form list;
    /// natural armor +5, two claws and a bite, Medium, 30 ft.; the next round its full attack is two claws at its own melee
    /// bonus and the bite 5 lower (secondary, MM p.312), 1d4 each.</para>
    /// <para>rules/alter-self-natural-attacks-ai: the same wizard on the NPC cast path (Scripted: the AI decider names the
    /// form): it takes the troglodyte, whose claws and bite are worth more than the lizardfolk's against the orc (its racial
    /// bonus feat Multiattack, MM p.246, which the caster gains, puts the bite 2 lower, not 5; DC7), natural armor +6, and
    /// full-attacks with them the next round.</para>
    /// </summary>
    public static class AlterSelfScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return ScenarioCatalog.Safe("AlterSelfScenarios rules/alter-self-natural-attacks-ui", () => NaturalAttacks(ai: false));
            yield return ScenarioCatalog.Safe("AlterSelfScenarios rules/alter-self-natural-attacks-ai", () => NaturalAttacks(ai: true));
        }

        /// <summary>A Human wizard 5: Str 10, Dex 12, Con 12, Int 16; BAB +2.</summary>
        private static CharacterStats Wizard(string name)
        {
            var s = new CharacterStats(
                name: name, level: 5, characterClass: "Wizard",
                str: 10, dex: 12, con: 12, wis: 10, intelligence: 16, cha: 10,
                bab: 0, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 30, raceName: "Human");
            s.CharacterAlignment = Alignment.TrueNeutral;
            s.EnsureMulticlassDataInitialized();
            return s;
        }

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(200);
            c.Stats.CurrentHP += 200;
        }

        /// <summary>
        /// The wizard 5 at (5,10), unarmed, with Alter Self in a 2nd-level slot; an idle orc warrior at (6,10) that acts
        /// after it, so it is flat-footed and threatens no attack of opportunity on the round-1 cast (PHB p.137). Round 1:
        /// the cast (Ui: the lizardfolk from the list; AI: the decider's pick). Round 2: a full attack on the orc.
        /// </summary>
        private static ScenarioDef NaturalAttacks(bool ai)
        {
            NPCDatabase.Init();
            string formId = ai ? "troglodyte" : "lizardfolk";
            int naturalArmor = ai ? 6 : 5;
            // The bite's modifier: BAB +2, Str 10, secondary -5 (MM p.312), or -2 with the troglodyte's racial Multiattack.
            int biteMod = ai ? 0 : -3;
            string id = ai ? "rules/alter-self-natural-attacks-ai" : "rules/alter-self-natural-attacks-ui";
            string title = ai
                ? "Alter Self on the NPC path: the AI decider takes the troglodyte (best natural attacks, its racial Multiattack gained) and the caster full-attacks with them (PHB p.197; SPL-135, DC7)"
                : "Alter Self: the player picks the lizardfolk; natural armor, claws and bite, the caster's own scores (PHB p.197; SPL-135)";
            string label = NPCDatabase.Get("lizardfolk").Name + " (";
            int acBefore = 0;

            Step cast = ai
                ? Step.Cast(SpellNames.ALTER_SELF, "wizard")
                : Step.CastChoosing(SpellNames.ALTER_SELF, "wizard", label);

            return Scenario.Define(id, title).Tags("rules")
                .Covers("SPL-135", "R16", "DC7", "PHB p.197", "MM p.312", "batch 15 step 19", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("wizard", ActorSource.Stats(() => Wizard(ai ? "Shifting Wizard" : "Changing Wizard")), 5, 10, ai ? Control.Scripted : Control.Ui)
                .Npc("foe", "orc_warrior", 6, 10, Control.Idle)
                .Tweak("wizard", c =>
                {
                    RulesScenarios.StripAllWeapons(c);
                    Sturdy(c);
                    CastPipelineScenarios.AddWizardSlot(c, 2, SpellNames.ALTER_SELF);
                })
                .Tweak("foe", Sturdy)
                .Initiative("wizard", "foe")
                .Turn("wizard", 1,
                    Step.Assert("before the cast: its own form, no natural armor or natural weapons", ctx =>
                    {
                        CharacterStats s = ctx.Get("wizard").Stats;
                        acBefore = s.ArmorClass;
                        ctx.Note("b15s19 before AC=" + s.ArmorClass + " NA=" + s.NaturalArmorBonus + " attacks=" + s.GetValidNaturalAttacks().Count);
                        return !AlterSelfRules.IsAltered(s) && s.NaturalArmorBonus == 0 && s.GetValidNaturalAttacks().Count == 0;
                    }),
                    cast,
                    Step.Assert("after the cast: the " + formId + "'s natural armor, natural weapons, size and speed; its own scores", ctx =>
                    {
                        CharacterController w = ctx.Get("wizard");
                        CharacterStats s = w.Stats;
                        bool form = AlterSelfRules.IsAltered(s) && s.ActiveAlterSelf.FormId == formId;
                        List<NaturalAttackDefinition> attacks = s.GetValidNaturalAttacks();
                        bool weapons = attacks.Count == 2 && attacks.Exists(a => a.Name == "Claw" && a.Count == 2 && a.IsPrimary)
                            && attacks.Exists(a => a.Name == "Bite" && !a.IsPrimary);
                        bool tracked = w.StatusEffectManager != null && w.StatusEffectManager.HasEffect(SpellNames.ALTER_SELF);
                        ctx.Note("b15s19 after form=" + (s.ActiveAlterSelf != null ? s.ActiveAlterSelf.FormId : "none") + " AC=" + s.ArmorClass
                            + " NA=" + s.NaturalArmorBonus + " attacks=" + attacks.Count + " size=" + s.CurrentSizeCategory + " speed=" + s.BaseSpeed
                            + " STR=" + s.STR + " BAB=" + s.BaseAttackBonus);
                        bool multiattack = s.HasFeat("Multiattack") == ai;
                        return form && tracked && weapons && multiattack && s.NaturalArmorBonus == naturalArmor && s.ArmorClass == acBefore + naturalArmor
                            && s.CurrentSizeCategory == SizeCategory.Medium && s.BaseSpeed == 6 && s.STR == 10 && s.BaseAttackBonus == 2;
                    }),
                    Step.EndTurn())
                .Turn("wizard", 2, Step.FullAttack("foe"), Step.EndTurn())
                .Expect("The form, its natural armor and natural weapons check out", Expect.AssertsPass())
                .Expect("The cast logs the form taken", v =>
                    v.Log("takes the form of a " + NPCDatabase.Get(formId).Name).Count > 0
                        ? ExpectResult.Pass("logged") : ExpectResult.Fail("no 'takes the form of' line"))
                .Expect("Round 2: a full attack of two claws and a bite on the orc, 1d4 each, the bite " + (ai ? "2 lower (secondary with the form's Multiattack" : "5 lower (secondary") + ", MM p.312)", v =>
                {
                    // The trace's "weapon" field of a natural attack reads "Unarmed strike": the scenario hook fires inside
                    // PerformSingleAttackWithCrit, before the natural sequence names the attack (TST-053). The sequence is
                    // checked by its modifiers and dice instead: claw, claw at the caster's own melee bonus (BAB +2, Str 10),
                    // the bite 5 lower, or 2 lower in troglodyte form (its racial bonus feat Multiattack, MM p.246).
                    List<TraceEvent> hits = v.Attacks("wizard", "foe", false, 2);
                    string detail = string.Join("; ", hits.Select(e => e.Str("weapon") + " mod " + e.Int("mod") + " " + e.Str("dice")));
                    if (hits.Count != 3)
                        return ExpectResult.Fail(hits.Count + " attacks: " + (detail.Length > 0 ? detail : "none"));
                    bool secondary = hits[0].Int("mod") == 2 && hits[1].Int("mod") == 2 && hits[2].Int("mod") == biteMod;
                    bool dice = hits.All(e => (e.Str("dice") ?? "").StartsWith("1d4", StringComparison.Ordinal));
                    return secondary && dice ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Build();
        }
    }
}
#endif
