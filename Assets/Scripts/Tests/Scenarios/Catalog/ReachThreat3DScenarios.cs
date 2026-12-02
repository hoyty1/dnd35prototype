#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 4 (docs/designs/mm_specials_batch16.md: delegated RAW readings DR10, DR14 and DR15, R14; GRID-027):
    /// reach, threat and range are measured in three dimensions. Every creature is still on the ground in play, so these
    /// scenarios place creatures at a height through the scenario seam (ScenarioBuilder.Elevation, step 3).
    /// <list type="bullet">
    /// <item>rules/reach-flier-above-ai: a Scripted flier placed at 10 ft beside two AI-run orcs. The orc with its greataxe
    /// (reach 5 ft) cannot reach it (DR10: H 1, V 2), so it declares no melee attack on it (owner rule 2026-10-29); the orc
    /// given a longspear (reach 10 ft) two squares away reaches it (H 2, V 2) and attacks it.</item>
    /// <item>rules/reach-flier-above-ui: the same through the PC buttons: a Ui fighter with a longsword clicks Attack on an
    /// orc flier at 10 ft beside it and is refused (the target is not highlighted); a Ui fighter with a longspear two
    /// squares away attacks it.</item>
    /// <item>rules/aoo-flier-passes-over (Scripted movers, the NPC move path) and -ui (Ui movers, the PC move path and its
    /// AoO prompt): two fliers leave a swordsman's side; the one at 10 ft is out of its reach and provokes nothing, the one at
    /// 5 ft provokes once (PHB p.137; DR10). Shared squares at different heights are step 7, so the movers pass beside the
    /// orc, not over its square.</item>
    /// <item>rules/higher-ground-plus-one (Scripted) and -ui: two identical fighters attack the same orc from the same side,
    /// one on the ground and one placed at 5 ft; the higher one's attack modifier is the lower one's + 1 (PHB p.151, R14;
    /// DR14), and they do not flank (DR15: the same side).</item>
    /// </list>
    /// </summary>
    public static class ReachThreat3DScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("reach-flier-above-ai", () => ReachFlierAbove(ui: false));
            yield return S("reach-flier-above-ui", () => ReachFlierAbove(ui: true));
            yield return S("aoo-flier-passes-over", () => AoOFlierPassesOver(ui: false));
            yield return S("aoo-flier-passes-over-ui", () => AoOFlierPassesOver(ui: true));
            yield return S("higher-ground-plus-one", () => HigherGroundPlusOne(ui: false));
            yield return S("higher-ground-plus-one-ui", () => HigherGroundPlusOne(ui: true));
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("ReachThreat3DScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "elevation", "reach").Covers("GRID-027", "batch 16 step 4", "DR10", "PHB p.147");

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(200);
            c.Stats.CurrentHP += 200;
        }

        /// <summary>A fly speed of 60 ft. (good), as a fly spell's would be (PHB p.232), so a creature placed aloft is flying (DR7); sturdy.</summary>
        private static void MakeFlier(CharacterController c)
        {
            c.Stats.FlySpeedFeet = 60;
            c.Stats.FlyManeuverability = FlyManeuverability.Good;
            Sturdy(c);
        }

        private static void EquipRight(CharacterController c, string itemId)
        {
            InventoryComponent inv = c.GetComponent<InventoryComponent>();
            if (inv == null || inv.CharacterInventory == null)
                return;
#pragma warning disable CS0618 // the longspear has no ItemID
            ItemData item = ItemDatabase.CloneItem(itemId);
#pragma warning restore CS0618
            inv.CharacterInventory.LeftHandSlot = null;
            inv.CharacterInventory.HandsSlot = null;
            inv.CharacterInventory.DirectEquip(item, EquipSlot.RightHand);
            inv.CharacterInventory.RecalculateStats();
        }

        private static void Longspear(CharacterController c) => EquipRight(c, ItemIDs.LONGSPEAR);

        private static void Longsword(CharacterController c)
        {
            RulesScenarios.StripArmor(c);
            EquipRight(c, ItemIDs.LONGSWORD);
        }

        private static Func<TraceView, ExpectResult> MeleeAttacks(string by, string target, int min, int max)
            => v =>
            {
                int n = v.Attacks(by, target, aoo: false).Count(e => !e.Bool("ranged"));
                return n >= min && n <= max
                    ? ExpectResult.Pass(by + " made " + n + " melee attack(s) on " + target)
                    : ExpectResult.Fail(by + " made " + n + " melee attack(s) on " + target + ", expected " + min + "-" + (max == int.MaxValue ? "any" : max.ToString()));
            };

        // -- rules/reach-flier-above-ai, -ui --

        /// <summary>DR10's reach (see the class summary). One round; the flier is sturdy and passes.</summary>
        private static ScenarioDef ReachFlierAbove(bool ui)
        {
            string id = ui ? "rules/reach-flier-above-ui" : "rules/reach-flier-above-ai";
            ScenarioBuilder b = Rules(id, (ui ? "A Ui" : "An AI-run") + " swordsman cannot reach a flier 10 ft up beside it; a longspear can (DR10)")
                .Covers("PHB p.113", "PHB p.137", "owner rule 2026-10-29", "PC_NPC_PARITY")
                .MaxRounds(1);
            string sword, spear, flier;
            if (ui)
            {
                sword = "swordhero";
                spear = "spearhero";
                flier = "flier";
                b = b.Pc(sword, ActorSource.Stats(() => RulesScenarios.Fighter("Swordhero", 3)), 11, 10, Control.Ui)
                    .Pc(spear, ActorSource.Stats(() => RulesScenarios.Fighter("Spearhero", 3)), 12, 10, Control.Ui)
                    .Npc(flier, "orc_berserker", 10, 10, Control.Scripted)
                    .Tweak(sword, c => { RulesScenarios.StripOffHand(c); Longsword(c); Sturdy(c); })
                    .Tweak(spear, c => { RulesScenarios.StripOffHand(c); RulesScenarios.StripArmor(c); Longspear(c); Sturdy(c); })
                    .Tweak(flier, MakeFlier)
                    .Elevation(flier, 10)
                    .Initiative(flier, sword, spear)
                    .Turn(sword, 1, Step.Attack(flier))
                    .Turn(spear, 1, Step.Attack(flier))
                    .Expect("The heroes' turns are Ui turns", Expect.All(Expect.Controller(sword, "ui"), Expect.Controller(spear, "ui")))
                    // The click on the flier selects nothing (it is not a highlighted target), so the selection is cancelled.
                    .Expect("The longsword's click on the flier selects nothing (out of reach; DR10)", v =>
                    {
                        List<TraceEvent> steps = v.Steps(sword, "Attack", 1);
                        if (steps.Count == 0)
                            return ExpectResult.Fail("no Attack step");
                        string note = steps[0].Str("note") ?? "";
                        return note.Contains("the click chose nothing")
                            ? ExpectResult.Pass(steps[0].Str("step") + " " + steps[0].Str("status") + " (" + note + ")", steps[0].Seq)
                            : ExpectResult.Fail(steps[0].Str("step") + " " + steps[0].Str("status") + " (" + note + "), expected the click to choose nothing", steps[0].Seq);
                    })
                    .Expect("The longspear's attack is made (PHB p.113)", Expect.StepStatus(spear, 1, "Attack", 0, "done"));
            }
            else
            {
                sword = "axe";
                spear = "spear";
                flier = "flier";
                b = b.Pc(flier, ActorSource.Stats(() => RulesScenarios.Fighter("Flier", 3)), 10, 10, Control.Scripted)
                    .Npc(sword, "orc_berserker", 11, 10, Control.Ai)
                    .Npc(spear, "orc_berserker", 12, 10, Control.Ai)
                    .Tweak(flier, c => { RulesScenarios.StripOffHand(c); MakeFlier(c); })
                    .Tweak(sword, Sturdy)
                    .Tweak(spear, c => { Longspear(c); Sturdy(c); })
                    .Elevation(flier, 10)
                    .Initiative(flier, sword, spear);
            }

            b = b.Expect("Fixture and legality: the reach-5 weapon cannot reach the flier at 10 ft, the longspear can (DR10)", v =>
                {
                    string a = FactOf(v, "swordReach");
                    string s = FactOf(v, "spearReach");
                    if (a == null || s == null)
                        return ExpectResult.Inconclusive("no reach facts");
                    return a == "False" && s == "True" ? ExpectResult.Pass("sword " + a + ", spear " + s) : ExpectResult.Fail("sword " + a + ", spear " + s);
                })
                .Expect("No melee attack on the flier by the reach-5 attacker (owner rule 2026-10-29)", MeleeAttacks(sword, flier, 0, 0))
                .Expect("The longspear wielder attacks the flier in melee", MeleeAttacks(spear, flier, 1, int.MaxValue))
                .Expect("The asserts pass", Expect.AssertsPass());
            // The facts, read at the flier's turn (both attackers have had no turn yet).
            return b.Turn(flier, 1, Step.Assert("record the reach facts", ctx =>
                {
                    CharacterController f = ctx.Get(flier);
                    CharacterController a = ctx.Get(sword);
                    CharacterController s = ctx.Get(spear);
                    // The weapon's reach, and the AI's melee guard (no throw) the legal set reads (AI-080).
                    Fact(ctx, "swordReach", a.IsTargetInCurrentWeaponRange(f) || AiAttackGuard.Check(a, f, allowThrow: false).Ok);
                    Fact(ctx, "spearReach", s.IsTargetInCurrentWeaponRange(f) && AiAttackGuard.Check(s, f, allowThrow: false).Ok);
                    Fact(ctx, "flierElevation", f.ElevationFeet);
                    return f.ElevationFeet == 10;
                }), Step.Pass())
                .Build();
        }

        // -- rules/aoo-flier-passes-over, -ui --

        /// <summary>DR10's threat at a height for movement (see the class summary). One round.</summary>
        private static ScenarioDef AoOFlierPassesOver(bool ui)
        {
            string id = ui ? "rules/aoo-flier-passes-over-ui" : "rules/aoo-flier-passes-over";
            Control mc = ui ? Control.Ui : Control.Scripted;
            ScenarioBuilder b = Rules(id, (ui ? "Ui" : "Scripted") + " fliers leave a swordsman's side: at 10 ft no AoO, at 5 ft one (PHB p.137; DR10)")
                .Covers("PHB p.137", "CMB-005", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Npc("orc", "orc_berserker", 10, 10, Control.Scripted)
                .Pc("high", ActorSource.Stats(() => RulesScenarios.Fighter("High", 3)), 9, 10, mc)
                .Pc("low", ActorSource.Stats(() => RulesScenarios.Fighter("Low", 3)), 9, 11, mc)
                .Tweak("orc", Sturdy)
                .Tweak("high", c => { RulesScenarios.StripOffHand(c); RulesScenarios.StripArmor(c); MakeFlier(c); })
                .Tweak("low", c => { RulesScenarios.StripOffHand(c); RulesScenarios.StripArmor(c); MakeFlier(c); })
                .Elevation("high", 10)
                .Elevation("low", 5)
                .Initiative("orc", "high", "low")
                .Turn("orc", 1, Step.Pass());

            Step fixture = Step.Assert("fixture: the orc threatens the low flier's square, not the high one's, and has an AoO", ctx =>
            {
                CharacterController orc = ctx.Get("orc");
                CharacterController high = ctx.Get("high");
                CharacterController low = ctx.Get("low");
                var all = new List<CharacterController> { orc, high, low };
                bool highThreatened = ThreatSystem.IsSquareThreatened(high.GridPosition, high, all);
                bool lowThreatened = ThreatSystem.IsSquareThreatened(low.GridPosition, low, all);
                Fact(ctx, "highThreatened", highThreatened);
                Fact(ctx, "lowThreatened", lowThreatened);
                return !highThreatened && lowThreatened && orc.Stats.MaxAttacksOfOpportunity > orc.Stats.AttacksOfOpportunityUsed;
            });
            if (ui)
                b = b.Turn("high", 1, fixture, Step.Move(13, 10))
                    .Turn("low", 1, Step.Move(13, 12), Step.AnswerAoO(AoOAnswer.Proceed))
                    .Expect("The movers' turns are Ui turns", Expect.All(Expect.Controller("high", "ui"), Expect.Controller("low", "ui")));
            else
                b = b.Turn("high", 1, fixture, Step.Move(13, 10))
                    .Turn("low", 1, Step.Move(13, 12));

            return b
                .Expect("Both moves are done", Expect.All(Expect.StepStatus("high", 1, "Move", 0, "done"), Expect.StepStatus("low", 1, "Move", 0, "done"), Expect.AssertsPass()))
                .Expect("The flier at 10 ft provokes nothing: it is out of the orc's reach (DR10)", Expect.None("aoo", e => e.Str("target") == "high"))
                .Expect("The flier at 5 ft provokes once (PHB p.137)", Expect.Count("aoo", e => e.Str("by") == "orc" && e.Str("target") == "low" && e.Str("trigger") == "movement", 1, 1))
                .Build();
        }

        // -- rules/higher-ground-plus-one, -ui --

        /// <summary>R14 and DR14 (see the class summary). One round.</summary>
        private static ScenarioDef HigherGroundPlusOne(bool ui)
        {
            string id = ui ? "rules/higher-ground-plus-one-ui" : "rules/higher-ground-plus-one";
            Control mc = ui ? Control.Ui : Control.Scripted;
            ScenarioBuilder b = Rules(id, (ui ? "A Ui" : "A Scripted") + " attacker above its target gets +1 on its melee attack (PHB p.151, R14; DR14)")
                .Covers("PHB p.151", "R14", "DR14", "DR15", "CMB-043", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Npc("orc", "orc_berserker", 10, 10, Control.Scripted)
                .Pc("low", ActorSource.Stats(() => RulesScenarios.Fighter("Low", 3)), 9, 10, mc)
                .Pc("high", ActorSource.Stats(() => RulesScenarios.Fighter("High", 3)), 9, 11, mc)
                .Tweak("orc", Sturdy)
                .Tweak("low", c => { RulesScenarios.StripOffHand(c); Longsword(c); Sturdy(c); })
                .Tweak("high", c => { RulesScenarios.StripOffHand(c); Longsword(c); MakeFlier(c); })
                .Elevation("high", 5)
                .Initiative("orc", "low", "high")
                .Turn("orc", 1, Step.Assert("fixture: the high fighter is on higher ground, the low one is not, and neither flanks", ctx =>
                {
                    CharacterController orc = ctx.Get("orc");
                    CharacterController low = ctx.Get("low");
                    CharacterController high = ctx.Get("high");
                    var all = new List<CharacterController> { orc, low, high };
                    bool highOn = VerticalGeometry.IsOnHigherGround(high, orc);
                    bool lowOn = VerticalGeometry.IsOnHigherGround(low, orc);
                    bool flank = CombatUtils.IsAttackerFlanking(high, orc, all, out _) || CombatUtils.IsAttackerFlanking(low, orc, all, out _);
                    Fact(ctx, "highOnHigherGround", highOn);
                    Fact(ctx, "lowOnHigherGround", lowOn);
                    Fact(ctx, "flank", flank);
                    return highOn && !lowOn && !flank && high.ThreatensWith(orc);
                }), Step.Pass())
                .Turn("low", 1, Step.Attack("orc"))
                .Turn("high", 1, Step.Attack("orc"));
            if (ui)
                b = b.Expect("The fighters' turns are Ui turns", Expect.All(Expect.Controller("low", "ui"), Expect.Controller("high", "ui")));
            return b
                .Expect("Both attacks are made", Expect.All(Expect.StepStatus("low", 1, "Attack", 0, "done"), Expect.StepStatus("high", 1, "Attack", 0, "done"), Expect.AssertsPass()))
                .Expect("The higher attacker's modifier is the lower one's + 1 (PHB p.151; DR14), and neither flanks (DR15)", v =>
                {
                    List<TraceEvent> lowAtk = v.Attacks("low", "orc", aoo: false);
                    List<TraceEvent> highAtk = v.Attacks("high", "orc", aoo: false);
                    if (lowAtk.Count != 1 || highAtk.Count != 1)
                        return ExpectResult.Fail("attacks: low " + lowAtk.Count + ", high " + highAtk.Count);
                    int lm = lowAtk[0].Int("mod"), hm = highAtk[0].Int("mod");
                    bool flank = lowAtk[0].Bool("flank") || highAtk[0].Bool("flank");
                    return hm == lm + 1 && !flank
                        ? ExpectResult.Pass("low +" + lm + ", high +" + hm)
                        : ExpectResult.Fail("low +" + lm + ", high +" + hm + (flank ? ", flanking" : ""));
                })
                .Build();
        }

        // -- Facts --

        private const string FactPrefix = "fact:";

        private static void Fact(ScenarioContext ctx, string key, object value)
            => ctx.Note(FactPrefix + key + "=" + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));

        private static string FactOf(TraceView v, string key)
        {
            string prefix = FactPrefix + key + "=";
            TraceEvent note = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
            return note != null ? note.Str("text").Substring(prefix.Length) : null;
        }
    }
}
#endif
