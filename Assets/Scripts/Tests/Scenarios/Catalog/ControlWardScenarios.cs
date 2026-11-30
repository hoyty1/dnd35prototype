#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 15 step 17 (docs/designs/npc_spellcasting_batch15.md; SPL-137, SPL-140, R15, DC5): a ward against control
    /// (Protection from Evil) suppresses a control effect from any source while it lasts, and the effect takes hold again
    /// when the ward ends before it (explicit RAW, PHB p.266). Once in force, the dominated hero keeps its side and only
    /// refuses to attack its controller (DC5). One rule for both sides (PC_NPC_PARITY): the Ui variant runs the PC
    /// callbacks, the AI variant the NPC turn path.
    /// </summary>
    public static class ControlWardScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("prot-evil-suppresses-dominate-ui", () => ProtEvilSuppressesDominate(ai: false));
            yield return S("prot-evil-suppresses-dominate-ai", () => ProtEvilSuppressesDominate(ai: true));
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("ControlWardScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title) => Scenario.Define(id, title).Tags("rules");

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(300);
            c.Stats.CurrentHP += 300;
        }

        /// <summary>
        /// The enchanter (evil_enchanter_test, a 10th-level wizard) made neutral, so the ward's alignment bonuses do not
        /// apply to it and only the control block, which works regardless of alignment, is at work (PHB p.266); one of its
        /// 5th-level slots holds Dominate Person (PHB p.224), in its spellbook too.
        /// </summary>
        private static void NeutralDominator(CharacterController c)
        {
            Sturdy(c);
            // No attacks of opportunity (a fixture): the dominated hero's own moves would otherwise provoke one from its
            // controller, which as a threatening act ends the link today (SPL-350).
            c.Stats.CanMakeAttacksOfOpportunity = false;
            c.Stats.CharacterAlignment = Alignment.TrueNeutral;
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                return;
            SpellData dominate = SpellDatabase.GetSpell(SpellNames.DOMINATE_PERSON);
            if (sc.KnownSpells != null && !sc.KnownSpells.Exists(s => s != null && s.SpellId == SpellNames.DOMINATE_PERSON))
                sc.KnownSpells.Add(dominate.Clone());
            foreach (SpellSlot slot in sc.SpellSlots)
                if (slot != null && slot.Level >= 5 && !slot.IsDomainSlot)
                {
                    slot.PreparedSpell = dominate.Clone();
                    slot.IsUsed = false;
                    break;
                }
        }

        /// <summary>
        /// The neutral enchanter (Scripted, the NPC cast path) casts Dominate Person on the hero, who is warded by an ally's
        /// Protection from Evil with one round left (a fixture applied on the enchanter's count, so the ward ends at that
        /// count in round 2, PHB p.138); the hero's Will save is forced to a natural 1. Round 1: the domination takes hold
        /// suppressed (logged), so the hero still counts for the party and attacks the enchanter (Ui: the player's Attack;
        /// AI: the hero's own choice, the enchanter being the only foe). Round 2: the ward ends before the domination (1
        /// day per level, PHB p.224), the domination takes hold again (logged, R15), the hero keeps its side and makes no
        /// attack on its controller (Ui: the Attack chooses no target; AI: the enchanter is no target). The hero acts after
        /// the enchanter in round 1 and is still flat-footed, so the cast provokes no attack of opportunity (PHB p.137). An
        /// ally that does nothing keeps the party in the fight once the hero is out of the party side (CORE-038).
        /// </summary>
        private static ScenarioDef ProtEvilSuppressesDominate(bool ai)
        {
            string id = ai ? "rules/prot-evil-suppresses-dominate-ai" : "rules/prot-evil-suppresses-dominate-ui";
            string title = ai
                ? "Protection from Evil suppresses a neutral caster's Dominate Person on an AI-run hero until the ward ends; then the hero spares its controller (PHB p.266, p.224; R15, SPL-137, SPL-140, DC5)"
                : "Protection from Evil suppresses a neutral caster's Dominate Person on a player-run hero until the ward ends; then the hero spares its controller (PHB p.266, p.224; R15, SPL-137, SPL-140, DC5)";
            ScenarioBuilder b = Rules(id, title)
                .Covers("SPL-137", "SPL-140", "R15", "DC5", "PHB p.266", "PHB p.224", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Npc("enchanter", "evil_enchanter_test", 11, 10, Control.Scripted)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 10, 10, ai ? Control.Ai : Control.Ui)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 1)), 2, 2, Control.Scripted)
                .Tweak("enchanter", NeutralDominator)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Force(20, 1, SpellCaster.SavingThrowContext)
                .Initiative("enchanter", "hero", "ally")
                .Turn("enchanter", 1,
                    Step.Assert("an ally's Protection from Evil wards the hero, one round left (fixture)", ctx =>
                    {
                        CharacterController hero = ctx.Get("hero");
                        ActiveSpellEffect ward = hero.StatusEffectManager != null
                            ? hero.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.PROTECTION_FROM_EVIL), "Ally Cleric", 1, 1)
                            : null;
                        return ward != null && ControlWardRules.IsWardedAgainstControl(hero);
                    }),
                    Step.Cast(SpellNames.DOMINATE_PERSON, "hero"),
                    Step.EndTurn())
                .Turn("enchanter", 2, Step.Pass());

            Step checkSuppressed = Step.Assert("the domination took hold suppressed: the hero is warded, still on the party side", ctx =>
            {
                CharacterController hero = ctx.Get("hero"), enchanter = ctx.Get("enchanter");
                bool linked = hero.ActiveCommandUndeadEffect != null && hero.ActiveCommandUndeadEffect.IsActive
                    && hero.ActiveCommandUndeadEffect.Caster == enchanter;
                bool suppressed = ControlWardRules.HasSuppressedControlLink(hero) && ControlWardRules.ActiveController(hero) == null;
                bool inParty = !CombatEndRules.IsControlledByTeam(hero, CharacterTeam.Enemy, ctx.Gm.GetActiveConditions(hero));
                ctx.Note("b15s17 round1 linked=" + linked + " suppressed=" + suppressed + " inParty=" + inParty);
                return linked && suppressed && inParty && !CharmRules.RefusesToHarm(hero, enchanter);
            });
            Step checkResumed = Step.Assert("the ward is gone and the domination holds: out of the party side, same team", ctx =>
            {
                CharacterController hero = ctx.Get("hero"), enchanter = ctx.Get("enchanter");
                bool wardGone = !ControlWardRules.IsWardedAgainstControl(hero);
                bool controlled = ControlWardRules.ActiveController(hero) == enchanter && CharmRules.RefusesToHarm(hero, enchanter);
                bool outOfParty = CombatEndRules.IsControlledByTeam(hero, CharacterTeam.Enemy, ctx.Gm.GetActiveConditions(hero));
                ctx.Note("b15s17 round2 wardGone=" + wardGone + " controlled=" + controlled + " outOfParty=" + outOfParty + " team=" + hero.Team);
                return wardGone && controlled && outOfParty && hero.Team == CharacterTeam.Player;
            });

            if (ai)
            {
                // The AI-run hero's turns are its own; the ally's empty turns carry the checks (they run after the hero's).
                b = b.Turn("ally", 1, checkSuppressed, Step.Pass())
                    .Turn("ally", 2, checkResumed, Step.Pass());
            }
            else
            {
                b = b.Turn("hero", 1, checkSuppressed, Step.Attack("enchanter"))
                    .Turn("hero", 2, checkResumed, Step.Attack("enchanter"), Step.EndTurn());
            }

            b = b.Expect("The ward, the suppressed domination and its return check out", Expect.AssertsPass())
                .Expect("The enchanter casts Dominate Person and it takes hold suppressed, and says so", v =>
                    v.Log("casts Dominate Person").Count > 0 && v.Log("dominates Hero").Count > 0 && v.Log("is suppressed while the ward lasts").Count > 0
                        ? ExpectResult.Pass("cast, domination and suppression logged")
                        : ExpectResult.Fail("cast " + v.Log("casts Dominate Person").Count + ", domination " + v.Log("dominates Hero").Count
                            + ", suppression " + v.Log("is suppressed while the ward lasts").Count))
                .Expect("The ward ends in round 2 and the domination takes hold again, and says so", v =>
                    v.Log("Protection from Evil has expired").Count > 0 && v.Log("takes hold again").Count > 0
                        ? ExpectResult.Pass("expiry and return logged")
                        : ExpectResult.Fail("expiry " + v.Log("Protection from Evil has expired").Count + ", return " + v.Log("takes hold again").Count))
                .Expect("While suppressed, the hero attacks the would-be controller in round 1", v =>
                    v.Attacks("hero", "enchanter", null, 1).Count > 0
                        ? ExpectResult.Pass(v.Attacks("hero", "enchanter", null, 1).Count + " attack(s)")
                        : ExpectResult.Fail("no attack by the hero on the enchanter in round 1"))
                .Expect("Once the domination holds, the hero makes no attack on its controller (DC5)",
                    Expect.None("attack", e => e.Round == 2 && e.Str("attacker") == "hero" && e.Str("target") == "enchanter"))
                .Expect("The fight goes on: the ally keeps the party side in", v =>
                    v.Log("DEFEAT!").Count == 0 ? ExpectResult.Pass("no defeat") : ExpectResult.Fail("the game declared a defeat"));

            if (!ai)
                b = b.Expect("The player's Attack on the controller chooses no target in round 2",
                    Expect.StepStatus("hero", 2, "Attack(enchanter)", 0, "done", "refused"));

            return b.Build();
        }
    }
}
#endif
