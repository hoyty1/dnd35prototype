#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 12 step 21 (docs/designs/pc_npc_parity_batch12.md; CMB-018, CMB-108, CMB-013; decision D2): one charge core
    /// for PCs and NPCs (GameManager.ExecuteCharge(ChargeRequest, ChargeOutcome), Combat/Maneuvers/ChargeCore.cs). A
    /// creature limited to one action makes a partial charge, a standard action moving up to its speed (PHB p.154, p.280;
    /// D2): a disabled PC through the Charge button, a slowed AI orc on its own. Spirited Charge multiplies the weapon damage
    /// roll, so damage reduction applies once (PHB p.100, p.134; CMB-013). An AI charge that ends opposite an ally flanks
    /// (PHB p.153), as the PC's does (rules/charge-flanking-ui). A charge needs a clear line (PHB p.154; CMB-132, CMB-199):
    /// no charge through an ally's square, for a Ui PC or an AI creature (rules/charge-blocked-by-ally, -ai), and a charge
    /// passes a helpless creature's square (rules/charge-past-helpless, -ai); a charge ends in the closest space from which
    /// the charger can attack, and an ally there bars it (rules/charge-closest-space-taken).
    /// </summary>
    public static class ChargeCoreScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("charge-partial-disabled", ChargePartialDisabled);
            yield return S("charge-partial-slowed-ai", ChargePartialSlowedAi);
            yield return S("charge-partial-bullrush", ChargePartialBullRush);
            yield return S("spirited-charge-dr", () => SpiritedChargeDr(false));
            yield return S("spirited-charge-crit", () => SpiritedChargeDr(true));
            yield return S("charge-flanking-ai", ChargeFlankingAi);
            yield return S("charge-blocked-by-ally", ChargeBlockedByAllyUi);
            yield return S("charge-blocked-by-ally-ai", ChargeBlockedByAllyAi);
            yield return S("charge-past-helpless", ChargePastHelplessUi);
            yield return S("charge-past-helpless-ai", ChargePastHelplessAi);
            yield return S("charge-closest-space-taken", ChargeClosestSpaceTaken);
            yield return S("charge-under-flier-ui", ChargeUnderFlierUi);
            yield return S("charge-under-flier-ai", ChargeUnderFlierAi);
            yield return S("charge-blocked-by-low-flier-ui", ChargeBlockedByLowFlierUi);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("ChargeCoreScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "charge").Covers("PC_NPC_PARITY", "batch 12 step 21", "PHB p.154");

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(200);
            c.Stats.CurrentHP += 200;
        }

        private static void SturdyNoAoO(CharacterController c)
        {
            Sturdy(c);
            c.Stats.CanMakeAttacksOfOpportunity = false;
        }

        /// <summary>Squares <paramref name="key"/> moved in <paramref name="round"/> (every move event's "sq").</summary>
        private static int SquaresMoved(TraceView v, string key, int round) => v.Moves(key, round).Sum(e => e.Int("sq"));

        /// <summary>The Slow spell's effect as its apply site sets it (GameManager_Spells_S: the penalties and half speed, then ApplySlowEffect).</summary>
        private static void Slow(CharacterController c)
        {
            c.Stats.SlowAttackPenalty = -1;
            c.Stats.SlowACPenalty = -1;
            c.Stats.SlowReflexPenalty = -1;
            c.Stats.SlowSpeedMultiplier = 0.5f;
            c.ApplySlowEffect(10, null);
        }

        private static Vector2Int? Pos(JsonObj snap) => snap != null && snap.Get("pos") is Vector2Int p ? p : (Vector2Int?)null;

        /// <summary>The HP <paramref name="key"/> lost in <paramref name="round"/> (the 'hp' events).</summary>
        private static int HpLost(TraceView v, string key, int round)
            => v.Of("hp").Where(e => e.Round == round && e.Str("actor") == key).Sum(e => e.Int("old") - e.Int("new"));

        // ── D2: the partial charge ─────────────────────────────────────

        /// <summary>
        /// CMB-108, D2 (PHB p.154, p.145): a disabled Ui fighter 4 (0 hp: one move or standard action) charges a sturdy dummy
        /// four squares away (a 3-square path) with the Charge button. It is a partial charge: a standard action, so the
        /// charge path may be at most the speed (6 squares), and a second dummy seven squares away, in reach of a full
        /// charge (12) but not of a partial one, cannot be charged. The attack carries the charge's +2 (every d20 a 19:
        /// a hit), and the act is strenuous, so once it is complete the hero is at -1 hp and dying (PHB p.145). An idle
        /// ally far off keeps the party in the fight, so the hero's turn end is traced.
        /// </summary>
        private static ScenarioDef ChargePartialDisabled()
        {
            return Rules("rules/charge-partial-disabled", "A disabled PC makes a partial charge: a standard action, up to its speed, then the strenuous 1 hp (PHB p.154, p.145; CMB-108, D2)")
                .Covers("CMB-108", "D2", "PHB p.145")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 10, 10, Control.Ui)
                .Npc("dummy", "target_dummy", 14, 10, Control.Idle)
                .Npc("far", "target_dummy", 10, 18, Control.Idle)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 1)), 2, 2, Control.Idle)
                .Hp("hero", 0)
                .Tweak("hero", RulesScenarios.StripOffHand)
                .Tweak("dummy", SturdyNoAoO)
                .Tweak("far", SturdyNoAoO)
                .Force(20, 19, null, -1)
                .Initiative("hero", "dummy", "far", "ally")
                .Turn("hero", 1,
                    Step.Assert("the disabled hero is limited to one action and may only make a partial charge", ctx =>
                        ctx.Get("hero").Actions.SingleActionOnly && !ctx.Get("hero").Actions.HasFullRoundAction
                        && ChargeRules.HasChargeAction(ctx.Get("hero"), out bool partial, out _) && partial),
                    Step.Assert("the near dummy can be charged, the far one (7 squares, beyond the speed) cannot", ctx =>
                        ctx.Gm.CanChargeTargetForAI(ctx.Get("hero"), ctx.Get("dummy"))
                        && !ctx.Gm.CanChargeTargetForAI(ctx.Get("hero"), ctx.Get("far"))),
                    Step.Charge("dummy"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The Charge step is done", Expect.StepStatus("hero", 1, "Charge", 0, "done"))
                .Expect("It is logged as a partial charge", v =>
                    v.Log("Hero makes a partial charge at").Count == 1 ? ExpectResult.Pass("logged") : ExpectResult.Fail("no partial-charge line"))
                .Expect("The hero moves 3 squares and makes one charge attack with the +2 (BAB 4, Str 3, charge 2: at least +9)", v =>
                {
                    List<TraceEvent> attacks = v.Attacks("hero", "dummy", false, 1);
                    int moved = SquaresMoved(v, "hero", 1);
                    if (attacks.Count != 1)
                        return ExpectResult.Fail(attacks.Count + " attack(s), moved " + moved);
                    return moved == 3 && attacks[0].Int("mod") >= 9
                        ? ExpectResult.Pass("moved 3, mod " + attacks[0].Int("mod"), attacks[0].Seq)
                        : ExpectResult.Fail("moved " + moved + ", mod " + attacks[0].Int("mod"), attacks[0].Seq);
                })
                // The single-action limit itself is asserted before the charge: by the turn end the 1 hp has left the hero
                // dying, which lifts the limit (RefreshActionLimits).
                .Expect("The partial charge spent the standard action, not a full-round action", v =>
                {
                    TraceEvent te = v.Of("turn_end").FirstOrDefault(e => e.Str("actor") == "hero");
                    if (te == null || !(te.Get("econ") is JsonObj econ))
                        return ExpectResult.Fail("no turn end");
                    bool std = econ.Get("std") is bool su && su;
                    bool full = econ.Get("full") is bool fu && fu;
                    return std && !full ? ExpectResult.Pass("standard spent, no full-round") : ExpectResult.Fail("std " + std + ", full " + full);
                })
                .Expect("The strenuous act drops it to -1 hp once it is complete (PHB p.145)", v =>
                    v.Log(@"Hero takes 1 damage for acting while disabled \(0 → -1 HP\)").Count == 1
                        ? ExpectResult.Pass("logged once")
                        : ExpectResult.Fail(v.Log(@"Hero takes 1 damage for acting while disabled").Count + " log line(s)"))
                .Expect("The hero ends dying, out of the fight (-1 hp after the act, then the dying loss)", v =>
                {
                    JsonObj hero = v.Final("hero");
                    int hp = hero != null && hero.Get("hp") is int h ? h : int.MinValue;
                    return hp <= -1 && hp > -10 && ScenarioChecks.IsDownSnapshot(hero) ? ExpectResult.Pass("hp " + hp + ", down") : ExpectResult.Fail("hp " + hp);
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// CMB-108, D2 (PHB p.280, p.154): an AI orc warrior slowed by the tweak (<see cref="Slow"/>, what the Slow spell's
        /// apply site sets) is limited to one action and has half its speed (3 squares). Four squares from an idle hero
        /// it charges on its own: a partial charge (the AI's charge choice, AIService.ShouldNPCCharge, reads the charge
        /// core's legality), a 3-square move and one attack with the charge's +2 (BAB 1, Str 3, charge 2, Slow -1: at least +5;
        /// every d20 a 19).
        /// </summary>
        private static ScenarioDef ChargePartialSlowedAi()
        {
            return Rules("rules/charge-partial-slowed-ai", "A slowed AI creature makes a partial charge: a standard action, up to its halved speed (PHB p.280, p.154; CMB-108, D2)")
                .Covers("CMB-108", "D2", "PHB p.280")
                .MaxRounds(1)
                .Npc("orc", "orc_warrior", 14, 10, Control.Ai)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 10, 10, Control.Idle)
                .Tweak("orc", c => { Sturdy(c); Slow(c); })
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); SturdyNoAoO(c); })
                .Force(20, 19, null, -1)
                .Initiative("orc", "hero")
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("The slowed orc charges: a partial charge (log)", v =>
                    v.Log("Orc Warrior makes a partial charge at Hero").Count == 1
                        ? ExpectResult.Pass("logged")
                        : ExpectResult.Fail("no partial-charge line"))
                .Expect("It moves at most its halved speed (3 squares) and makes one attack with the charge's +2 and the Slow -1 (at least +5)", v =>
                {
                    List<TraceEvent> attacks = v.Attacks("orc", "hero", false, 1);
                    int moved = SquaresMoved(v, "orc", 1);
                    if (attacks.Count != 1)
                        return ExpectResult.Fail(attacks.Count + " attack(s), moved " + moved);
                    return moved >= 2 && moved <= 3 && attacks[0].Int("mod") >= 5
                        ? ExpectResult.Pass("moved " + moved + ", mod " + attacks[0].Int("mod"), attacks[0].Seq)
                        : ExpectResult.Fail("moved " + moved + ", mod " + attacks[0].Int("mod"), attacks[0].Seq);
                })
                .Expect("The turn ends under the single-action limit with the standard action spent", v =>
                {
                    TraceEvent te = v.Of("turn_end").FirstOrDefault(e => e.Str("actor") == "orc");
                    if (te == null || !(te.Get("econ") is JsonObj econ))
                        return ExpectResult.Fail("no turn end");
                    bool single = econ.Get("single") is bool s && s;
                    bool std = econ.Get("std") is bool su && su;
                    bool full = econ.Get("full") is bool fu && fu;
                    return single && std && !full ? ExpectResult.Pass("single, standard spent, no full-round") : ExpectResult.Fail("single " + single + ", std " + std + ", full " + full);
                })
                .Build();
        }

        /// <summary>
        /// D2 (PHB p.154-155): a slowed Scripted fighter 6 (the NPC turn path; speed 6 squares halved to 3, one action) makes
        /// a bull rush on a partial charge against a sturdy orc three squares east: a 2-square charge (the path picked ends
        /// diagonally next to the orc, 5 + 5 ft). The charge's movement budget is the speed, so the follow limit is 3 - 2 = 1
        /// square (BullRushRules.GetMovementLimitSquares): with a forced margin of at least 15 the orc is pushed one square
        /// (5 ft and stay, or one square followed) and the fighter ends at most 3 squares from its start. Before the fix the
        /// follow limit was twice the speed less the charge (4 squares), so the orc was pushed two squares or more.
        /// </summary>
        private static ScenarioDef ChargePartialBullRush()
        {
            return Rules("rules/charge-partial-bullrush", "A bull rush on a partial charge follows the push only up to the speed less the charge distance (PHB p.154-155, D2)")
                .Covers("D2", "PHB p.155", "CMB-108")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => RulesScenarios.Fighter("Fighter", 6)), 7, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 10, 10, Control.Idle)
                // Unarmored: its 30-ft speed halves to 3 squares (the kit's scale mail would make it 20 ft, PHB p.123; ITM-010).
                .Tweak("fighter", c => { RulesScenarios.StripArmor(c); Sturdy(c); Slow(c); })
                .Tweak("orc", SturdyNoAoO)
                .Initiative("fighter", "orc")
                .Force(20, 20, "Bull rush check")
                .Force(20, 1, "Bull rush defense")
                .Turn("fighter", 1,
                    Step.Assert("the slowed fighter is limited to one action with a 3-square speed", ctx =>
                        ctx.Get("fighter").Actions.SingleActionOnly && ctx.Gm.GetCurrentMoveRangeSquares(ctx.Get("fighter")) == 3),
                    Step.Charge("orc", bullRush: true))
                .Expect("The Charge step is done", Expect.StepStatus("fighter", 1, "Charge", 0, "done"))
                .Expect("It is logged as a partial charge", v =>
                    v.Log("Fighter makes a partial charge and attempts a bull rush on").Count == 1 ? ExpectResult.Pass("logged") : ExpectResult.Fail("no partial-charge line"))
                .Expect("The bull rush succeeds, and the push and follow stop at the partial charge's budget: the orc pushed one square, the fighter at most 3 squares from its start", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.BullRushCharge).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    if (!m.Bool("success")) return ExpectResult.Fail("bull rush failed with forced dice", m.Seq);
                    Vector2Int? o = Pos(v.Final("orc")), f = Pos(v.Final("fighter"));
                    if (o == null || f == null) return ExpectResult.Fail("no final positions");
                    int orcPushed = Math.Max(Math.Abs(o.Value.x - 10), Math.Abs(o.Value.y - 10));
                    int fighterMoved = Math.Max(Math.Abs(f.Value.x - 7), Math.Abs(f.Value.y - 10));
                    return orcPushed == 1 && fighterMoved <= 3
                        ? ExpectResult.Pass("orc at " + o + ", fighter at " + f, m.Seq)
                        : ExpectResult.Fail("orc at " + o + ", fighter at " + f, m.Seq);
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // ── CMB-013: Spirited Charge in the weapon damage roll ─────────

        /// <summary>
        /// CMB-013, CMB-018 (PHB p.100, p.134): a Ui fighter 4 with Mounted Combat, Ride-By Attack and Spirited Charge, mounted
        /// on a heavy warhorse by the tweak (MountSystem.TryMount; mounted combat is otherwise unreachable, CMB-031), charges a
        /// sturdy dummy with damage reduction 5/adamantine. Every d20 is 15: a hit and no threat. Spirited Charge doubles the
        /// weapon damage, so the weapon damage is two rolls of the weapon's dice and static modifier (dmgRolls 2), and the
        /// dummy's damage reduction comes off once: it loses the weapon damage less 5. Before the charge core the doubled part
        /// was dealt after mitigation as a second, unmitigated hit. With <paramref name="crit"/> (rules/spirited-charge-crit)
        /// every d20 is 20: a confirmed critical with the x2 longsword, and the multipliers add (PHB p.134: x2 and x2 are x3),
        /// so the weapon damage is three rolls, and damage reduction still comes off once.
        /// </summary>
        private static ScenarioDef SpiritedChargeDr(bool crit)
        {
            int rolls = crit ? 3 : 2;
            return Rules(crit ? "rules/spirited-charge-crit" : "rules/spirited-charge-dr", crit
                    ? "Spirited Charge and a x2 critical add to three weapon damage rolls, and damage reduction applies once (PHB p.100, p.134; CMB-013)"
                    : "Spirited Charge doubles the weapon damage roll, and damage reduction applies once (PHB p.100, p.134; CMB-013)")
                .Covers("CMB-013", "CMB-018", "PHB p.100", "PHB p.134")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Rider", 4, "Mounted Combat", "Ride-By Attack", "Spirited Charge")), 10, 10, Control.Ui)
                .Npc("dummy", "target_dummy", 14, 10, Control.Idle)
                .Tweak("hero", c =>
                {
                    RulesScenarios.StripOffHand(c);
                    MountSystem.TryMount(c, MountSystem.CreateMount(MountType.HeavyWarhorse));
                })
                .Tweak("dummy", c => { SturdyNoAoO(c); c.Stats.AddDamageReduction(5, DamageBypassTag.Adamantine); })
                .Force(20, crit ? 20 : 15, null, -1)
                .Initiative("hero", "dummy")
                .Turn("hero", 1,
                    Step.Assert("the hero is mounted", ctx => MountSystem.IsMounted(ctx.Get("hero"))),
                    Step.Assert("the hero's weapon is a x2 critical weapon", ctx =>
                        ctx.Get("hero").GetEquippedMainWeapon() != null && ctx.Get("hero").GetEquippedMainWeapon().CritMultiplier == 2),
                    Step.Charge("dummy"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The Charge step is done", Expect.StepStatus("hero", 1, "Charge", 0, "done"))
                .Expect(crit
                    ? "The charge attack is a confirmed critical with three weapon damage rolls (x2 critical + x2 Spirited Charge = x3, PHB p.134)"
                    : "The charge attack hits with two weapon damage rolls and no critical (Spirited Charge x2, PHB p.100)", v =>
                {
                    TraceEvent atk = v.Attacks("hero", "dummy", false, 1).FirstOrDefault();
                    if (atk == null)
                        return ExpectResult.Fail("no charge attack");
                    bool ok = atk.Bool("hit") && atk.Bool("confirmed") == crit && atk.Int("dmgRolls") == rolls
                        && atk.Int("weaponDmg") == Math.Max(1, atk.Int("baseRoll") + rolls * atk.Int("dmgMod"));
                    return ok
                        ? ExpectResult.Pass("rolls " + rolls + ", dice " + atk.Int("baseRoll") + ", mod " + atk.Int("dmgMod") + ", weapon damage " + atk.Int("weaponDmg"), atk.Seq)
                        : ExpectResult.Fail("hit " + atk.Bool("hit") + ", confirmed " + atk.Bool("confirmed") + ", rolls " + atk.Int("dmgRolls")
                            + ", dice " + atk.Int("baseRoll") + ", mod " + atk.Int("dmgMod") + ", weapon damage " + atk.Int("weaponDmg"), atk.Seq);
                })
                .Expect("Damage reduction 5 comes off the multiplied damage once", v =>
                {
                    TraceEvent atk = v.Attacks("hero", "dummy", false, 1).FirstOrDefault();
                    if (atk == null)
                        return ExpectResult.Fail("no charge attack");
                    int expected = Math.Max(0, atk.Int("weaponDmg") + atk.Int("sneakDmg") - 5);
                    int lost = HpLost(v, "dummy", 1);
                    return lost == expected
                        ? ExpectResult.Pass("lost " + lost + " = " + atk.Int("weaponDmg") + " - 5")
                        : ExpectResult.Fail("lost " + lost + ", expected " + expected);
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // ── CMB-018: the AI's charge flanks ────────────────────────────

        /// <summary>
        /// CMB-018 (PHB p.153-154): the AI side of rules/charge-flanking-ui, the same squares. An AI orc warrior charges an
        /// idle hero from three squares away and ends opposite an idle orc ally that threatens the hero: the charge attack
        /// gets the flanking +2 as well as the charge's +2 (BAB 1, Str 3, charge 2, flanking 2: at least +8). Both sides'
        /// charges compute flanking from the square where the charge ends (the charge core's attack sequence).
        /// </summary>
        private static ScenarioDef ChargeFlankingAi()
        {
            return Rules("rules/charge-flanking-ai", "An AI charge that ends opposite an ally gets the flanking +2 on top of the charge's +2 (PHB p.153-154, CMB-018)")
                .Covers("CMB-018", "PHB p.153")
                .MaxRounds(1)
                .Npc("orc", "orc_warrior", 10, 10, Control.Ai)
                .Npc("ally", "orc_warrior", 14, 10, Control.Idle)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 13, 10, Control.Idle)
                .Tweak("orc", Sturdy)
                .Tweak("ally", Sturdy)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); SturdyNoAoO(c); })
                .Initiative("orc", "ally", "hero")
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("The orc charges the hero (log)", v =>
                    v.Log("Orc Warrior charges Hero!").Count >= 1 ? ExpectResult.Pass("logged") : ExpectResult.Fail("no charge line"))
                .Expect("The charge attack flanks the hero with the ally: +2 flanking (PHB p.153)", v =>
                {
                    TraceEvent atk = v.Attacks("orc", "hero", false, 1).FirstOrDefault();
                    if (atk == null)
                        return ExpectResult.Fail("no charge attack");
                    return atk.Bool("flank") && atk.Int("flankBonus") == 2 && atk.Int("mod") >= 8
                        ? ExpectResult.Pass("flank true, flankBonus 2, mod " + atk.Int("mod"), atk.Seq)
                        : ExpectResult.Fail("flank " + atk.Bool("flank") + ", flankBonus " + atk.Int("flankBonus") + ", mod " + atk.Int("mod"), atk.Seq);
                })
                .Build();
        }

        // ── CMB-132, CMB-199: the clear path ───────────────────────────

        private static bool MovedInto(TraceView v, string key, int round, Vector2Int square)
            => v.Moves(key, round).Any(e => e.Get("to") is Vector2Int t && t == square);

        /// <summary>A good flier with a fly speed of 60 ft. (batch 16 step 8 review's charge scenarios).</summary>
        private static void GoodFlier(CharacterController c)
        {
            c.Stats.FlySpeedFeet = 60;
            c.Stats.FlyManeuverability = FlyManeuverability.Good;
        }

        /// <summary>
        /// Batch 16 step 8 review (DR7: the charge line keeps the charger's height; PHB p.154): a Ui fighter 4 at (8,10)
        /// charges a sturdy dummy at (13,10) along row 10, under an idle ally given a fly speed of 60 ft. (good) 15 ft. above
        /// (10,10), whose space does not meet the hero's. Dummies at (12,9) and (12,11) hold the diagonal end spaces, so the
        /// line is the row. The planner lets the line pass under the flier (step 7, FindChargeLineBlocker), and the executed
        /// charge now does too (ChargeCore.ChargeStepCanPass reads SquareGrid.SpacesMeetInHeight): it steps through (10,10),
        /// ends at (12,10) and makes its one charge attack (every d20 a 19). Before the fix it stopped under the flier
        /// ("stopped on the way"). The PC side of the shared charge core; -ai is the AI side.
        /// </summary>
        private static ScenarioDef ChargeUnderFlierUi()
        {
            return Rules("rules/charge-under-flier-ui", "A Ui PC's charge passes under an ally flying 15 ft. up and hits (PHB p.154; DR7; batch 16 step 8 review)")
                .Covers("PHB p.154", "DR7", "batch 16 step 8")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 8, 10, Control.Ui)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 1)), 10, 10, Control.Idle)
                .Elevation("ally", 15)
                .Npc("dummy", "target_dummy", 13, 10, Control.Idle)
                .Npc("north", "target_dummy", 12, 9, Control.Idle)
                .Npc("south", "target_dummy", 12, 11, Control.Idle)
                .Tweak("hero", RulesScenarios.StripOffHand)
                .Tweak("ally", c => { GoodFlier(c); SturdyNoAoO(c); })
                .Tweak("dummy", SturdyNoAoO)
                .Tweak("north", SturdyNoAoO)
                .Tweak("south", SturdyNoAoO)
                .Force(20, 19, null, -1)
                .Initiative("hero", "ally", "dummy", "north", "south")
                .Turn("hero", 1,
                    Step.Assert("the ally's space 15 ft. up does not meet the hero's, and the charge under it is legal", ctx =>
                        !SquareGrid.SpacesMeetInHeight(ctx.Get("hero"), null, ctx.Get("ally"))
                        && ctx.Gm.CanChargeTargetForAI(ctx.Get("hero"), ctx.Get("dummy"))),
                    Step.Assert("the charge path runs along the row under the ally to (12,10)", ctx =>
                    {
                        List<Vector2Int> path = ctx.Gm.GetChargePath(ctx.Get("hero"), ctx.Get("dummy"));
                        return path.Count == 4 && path.Contains(new Vector2Int(10, 10)) && path[3] == new Vector2Int(12, 10);
                    }),
                    Step.Charge("dummy"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The Charge step is done", Expect.StepStatus("hero", 1, "Charge", 0, "done"))
                .Expect("The charge passes under the ally and is not interrupted", v =>
                    MovedInto(v, "hero", 1, new Vector2Int(10, 10)) && v.Log("charge is interrupted").Count == 0
                        ? ExpectResult.Pass("passed (10,10)")
                        : ExpectResult.Fail("under the flier " + MovedInto(v, "hero", 1, new Vector2Int(10, 10)) + ", interrupted " + v.Log("charge is interrupted").Count))
                .Expect("The charge ends at (12,10)", v =>
                {
                    Vector2Int? p = Pos(v.Final("hero"));
                    return p == new Vector2Int(12, 10) ? ExpectResult.Pass("at (12,10)") : ExpectResult.Fail("at " + p);
                })
                .Expect("One charge attack on the dummy, a hit", v =>
                {
                    List<TraceEvent> attacks = v.Attacks("hero", "dummy", false, 1);
                    return attacks.Count == 1 && attacks[0].Bool("hit")
                        ? ExpectResult.Pass("one hit, mod " + attacks[0].Int("mod"), attacks[0].Seq)
                        : ExpectResult.Fail(attacks.Count + " attack(s)");
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// Batch 16 step 8 review (DR7, PHB p.154): the AI side of rules/charge-under-flier-ui. An AI orc warrior at (8,10)
        /// charges an idle hero at (13,10) along row 10, under an idle goblin of its own side given a fly speed of 60 ft.
        /// (good) 15 ft. above (10,10); idle goblins at (12,9) and (12,11) hold the diagonal end spaces. The orc steps through
        /// (10,10) under the flier, ends at (12,10) and hits (every d20 a 19).
        /// </summary>
        private static ScenarioDef ChargeUnderFlierAi()
        {
            return Rules("rules/charge-under-flier-ai", "An AI creature's charge passes under an ally flying 15 ft. up and hits (PHB p.154; DR7; batch 16 step 8 review)")
                .Covers("PHB p.154", "DR7", "batch 16 step 8")
                .MaxRounds(1)
                .Npc("orc", "orc_warrior", 8, 10, Control.Ai)
                .Npc("flyer", "goblin", 10, 10, Control.Idle)
                .Elevation("flyer", 15)
                .Npc("north", "goblin", 12, 9, Control.Idle)
                .Npc("south", "goblin", 12, 11, Control.Idle)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 13, 10, Control.Idle)
                .Tweak("orc", Sturdy)
                .Tweak("flyer", c => { GoodFlier(c); Sturdy(c); })
                .Tweak("north", Sturdy)
                .Tweak("south", Sturdy)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); SturdyNoAoO(c); })
                .Force(20, 19, null, -1)
                .Initiative("orc", "flyer", "north", "south", "hero")
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("The orc charges the hero (log)", v =>
                    v.Log("Orc Warrior charges Hero!").Count == 1 ? ExpectResult.Pass("logged") : ExpectResult.Fail(v.Log("Orc Warrior charges Hero!").Count + " charge line(s)"))
                .Expect("The charge passes under the flier and is not interrupted", v =>
                    MovedInto(v, "orc", 1, new Vector2Int(10, 10)) && v.Log("charge is interrupted").Count == 0
                        ? ExpectResult.Pass("passed (10,10)")
                        : ExpectResult.Fail("under the flier " + MovedInto(v, "orc", 1, new Vector2Int(10, 10)) + ", interrupted " + v.Log("charge is interrupted").Count))
                .Expect("The charge ends at (12,10)", v =>
                {
                    Vector2Int? p = Pos(v.Final("orc"));
                    return p == new Vector2Int(12, 10) ? ExpectResult.Pass("at (12,10)") : ExpectResult.Fail("at " + p);
                })
                .Expect("One charge attack on the hero, a hit", v =>
                {
                    List<TraceEvent> attacks = v.Attacks("orc", "hero", false, 1);
                    return attacks.Count == 1 && attacks[0].Bool("hit")
                        ? ExpectResult.Pass("one hit, mod " + attacks[0].Int("mod"), attacks[0].Seq)
                        : ExpectResult.Fail(attacks.Count + " attack(s)");
                })
                .Build();
        }

        /// <summary>
        /// Batch 16 step 8 review (DR7: a flier at 0 ft. flies low, and its space meets a creature's on the ground; PHB
        /// p.154): rules/charge-blocked-by-ally with the ally given a fly speed of 60 ft. (good) at 0 ft. at (11,10). Its
        /// space meets the hero's, so every line still passes through it: the planner refuses the charge, naming the ally,
        /// the Charge step is refused with nothing spent, and the hero moves and attacks.
        /// </summary>
        private static ScenarioDef ChargeBlockedByLowFlierUi()
        {
            return Rules("rules/charge-blocked-by-low-flier-ui", "A Ui PC cannot charge through an ally flying low at 0 ft.: refused with nothing spent (PHB p.154; DR7; batch 16 step 8 review)")
                .Covers("PHB p.154", "DR7", "batch 16 step 8", "CMB-132")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 10, 10, Control.Ui)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 1)), 11, 10, Control.Idle)
                .Npc("dummy", "target_dummy", 13, 10, Control.Idle)
                .Tweak("hero", RulesScenarios.StripOffHand)
                .Tweak("ally", GoodFlier)
                .Tweak("dummy", SturdyNoAoO)
                .Force(20, 19, null, -1)
                .Initiative("hero", "ally", "dummy")
                .Turn("hero", 1,
                    Step.Assert("the ally flies low (0 ft.): its space meets the hero's, so the charge is refused naming it", ctx =>
                    {
                        CharacterController ally = ctx.Get("ally");
                        Legality l = ctx.Gm.CanCharge(ctx.Gm.ChargeRequestForUi(ctx.Get("hero"), ctx.Get("dummy"), false));
                        return AerialMovementRules.IsFlying(ally) && ally.ElevationFeet == 0
                            && SquareGrid.SpacesMeetInHeight(ctx.Get("hero"), null, ally)
                            && !ctx.Gm.CanChargeTargetForAI(ctx.Get("hero"), ctx.Get("dummy"))
                            && !l.Ok && l.Reason.Contains("Ally is in the way");
                    }),
                    Step.Charge("dummy"),
                    Step.Assert("nothing was spent: the full-round action is left and the hero has not moved", ctx =>
                        ctx.Get("hero").Actions.HasFullRoundAction && ctx.Get("hero").GridPosition == new Vector2Int(10, 10)),
                    Step.Move(12, 9),
                    Step.Attack("dummy"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The Charge step is refused", Expect.StepStatus("hero", 1, "Charge", 0, "refused"))
                .Expect("No charge is made or interrupted", v =>
                    v.Log("Hero charges").Count == 0 && v.Log("charge is interrupted").Count == 0
                        ? ExpectResult.Pass("no charge")
                        : ExpectResult.Fail(v.Log("Hero charges").Count + " charge line(s), " + v.Log("charge is interrupted").Count + " interrupted"))
                .Expect("The hero moves and then attacks the dummy", v =>
                {
                    List<TraceEvent> attacks = v.Attacks("hero", "dummy", false, 1);
                    return attacks.Count == 1 && MovedInto(v, "hero", 1, new Vector2Int(12, 9))
                        ? ExpectResult.Pass("moved to (12,9), one attack", attacks[0].Seq)
                        : ExpectResult.Fail(attacks.Count + " attack(s), moves " + v.Moves("hero", 1).Count);
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// CMB-132, CMB-199 (PHB p.154): a Ui fighter 4 at (10,10) and a sturdy dummy at (13,10) with an idle ally at
        /// (11,10) between them. Every line from the hero's space to a space from which it could attack the dummy passes
        /// through the ally's square (the two diagonal end spaces cross it too), so the charge has no clear path: the
        /// planner refuses it, the Charge highlight has no target, the refusal names the ally, and the Charge button's
        /// step is refused with nothing spent. The hero then moves (a move may pass an ally) and attacks: its full turn was
        /// still there. Before the fix the planner accepted the path through the ally, and since batch 12 step 23 the charge
        /// stopped at the ally's square after paying the full-round action.
        /// </summary>
        private static ScenarioDef ChargeBlockedByAllyUi()
        {
            return Rules("rules/charge-blocked-by-ally", "A Ui PC cannot charge through an ally's square: refused with nothing spent, and the turn goes on (PHB p.154; CMB-132, CMB-199)")
                .Covers("CMB-132", "CMB-199", "PHB p.154")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 10, 10, Control.Ui)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 1)), 11, 10, Control.Idle)
                .Npc("dummy", "target_dummy", 13, 10, Control.Idle)
                .Tweak("hero", RulesScenarios.StripOffHand)
                .Tweak("dummy", SturdyNoAoO)
                .Force(20, 19, null, -1)
                .Initiative("hero", "ally", "dummy")
                .Turn("hero", 1,
                    Step.Assert("the line to every end space passes through the ally: no charge, and the Charge highlight has no target", ctx =>
                        !ctx.Gm.CanChargeTargetForAI(ctx.Get("hero"), ctx.Get("dummy"))
                        && !ctx.Gm.HasAnyValidChargeTarget(ctx.Get("hero"))),
                    Step.Assert("the refusal names the ally in the way (PHB p.154)", ctx =>
                    {
                        Legality l = ctx.Gm.CanCharge(ctx.Gm.ChargeRequestForUi(ctx.Get("hero"), ctx.Get("dummy"), false));
                        return !l.Ok && l.Reason.Contains("Ally is in the way");
                    }),
                    Step.Charge("dummy"),
                    Step.Assert("nothing was spent: the full-round action is left and the hero has not moved", ctx =>
                        ctx.Get("hero").Actions.HasFullRoundAction && ctx.Get("hero").GridPosition == new Vector2Int(10, 10)),
                    Step.Move(12, 9),
                    Step.Attack("dummy"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The Charge step is refused", Expect.StepStatus("hero", 1, "Charge", 0, "refused"))
                .Expect("No charge is made or interrupted", v =>
                    v.Log("Hero charges").Count == 0 && v.Log("charge is interrupted").Count == 0
                        ? ExpectResult.Pass("no charge")
                        : ExpectResult.Fail(v.Log("Hero charges").Count + " charge line(s), " + v.Log("charge is interrupted").Count + " interrupted"))
                .Expect("The hero moves and then attacks the dummy (a move and a standard action: the turn was still whole)", v =>
                {
                    List<TraceEvent> attacks = v.Attacks("hero", "dummy", false, 1);
                    return attacks.Count == 1 && MovedInto(v, "hero", 1, new Vector2Int(12, 9))
                        ? ExpectResult.Pass("moved to (12,9), one attack", attacks[0].Seq)
                        : ExpectResult.Fail(attacks.Count + " attack(s), moves " + v.Moves("hero", 1).Count);
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// CMB-132, CMB-199 (PHB p.154): the AI side of rules/charge-blocked-by-ally. An AI orc warrior at (10,10), an idle
        /// goblin of its own side at (11,10) and an idle hero at (13,10): every charge line passes through the goblin, so
        /// the AI's charge check (CanChargeTargetForAI, the same planner) refuses it, and the orc does something else (it
        /// moves up and attacks or makes a maneuver; seeds 1-5: a move and a trip) instead of losing its turn at the goblin's
        /// square, as it did after batch 12 step 23.
        /// </summary>
        private static ScenarioDef ChargeBlockedByAllyAi()
        {
            return Rules("rules/charge-blocked-by-ally-ai", "An AI creature cannot charge through an ally's square: it picks another action (PHB p.154; CMB-132, CMB-199)")
                .Covers("CMB-132", "CMB-199", "PHB p.154")
                .MaxRounds(1)
                .Npc("orc", "orc_warrior", 10, 10, Control.Ai)
                .Npc("goblin", "goblin", 11, 10, Control.Idle)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 13, 10, Control.Idle)
                .Tweak("orc", Sturdy)
                .Tweak("goblin", Sturdy)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); SturdyNoAoO(c); })
                .Initiative("orc", "goblin", "hero")
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("The orc makes no charge, and none is interrupted", v =>
                    v.Log("Orc Warrior charges").Count == 0 && v.Log("charge is interrupted").Count == 0
                        ? ExpectResult.Pass("no charge")
                        : ExpectResult.Fail(v.Log("Orc Warrior charges").Count + " charge line(s), " + v.Log("charge is interrupted").Count + " interrupted"))
                .Expect("The orc does something else with its turn: it moves or attacks", v =>
                {
                    int moves = v.Moves("orc", 1).Count;
                    int attacks = v.Attacks("orc", null, false, 1).Count;
                    return moves + attacks > 0
                        ? ExpectResult.Pass(moves + " move(s), " + attacks + " attack(s)")
                        : ExpectResult.Fail("the orc neither moved nor attacked");
                })
                .Build();
        }

        /// <summary>
        /// CMB-132, CMB-199 (PHB p.154: helpless creatures do not stop a charge): a Ui fighter 4 at (8,10) charges a sturdy
        /// dummy at (13,10) along row 10, past a paralyzed (helpless) goblin at (10,10). Two more dummies at (12,9) and
        /// (12,11) hold the diagonal end spaces, so the nearest end space is (12,10) and the line is the row: the charge
        /// steps through the goblin's square, ends at (12,10) (not in the goblin's square) and hits (every d20 a 19).
        /// Before the fix the planner refused a path past a helpless opponent's square.
        /// </summary>
        private static ScenarioDef ChargePastHelplessUi()
        {
            return Rules("rules/charge-past-helpless", "A Ui PC's charge passes through a helpless creature's square and hits (PHB p.154; CMB-132, CMB-199)")
                .Covers("CMB-132", "CMB-199", "PHB p.154")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 8, 10, Control.Ui)
                .Npc("goblin", "goblin", 10, 10, Control.Idle)
                .Npc("dummy", "target_dummy", 13, 10, Control.Idle)
                .Npc("north", "target_dummy", 12, 9, Control.Idle)
                .Npc("south", "target_dummy", 12, 11, Control.Idle)
                .Tweak("hero", RulesScenarios.StripOffHand)
                .Tweak("goblin", c => { Sturdy(c); c.ApplyCondition(CombatConditionType.Paralyzed, 100, "scenario"); })
                .Tweak("dummy", SturdyNoAoO)
                .Tweak("north", SturdyNoAoO)
                .Tweak("south", SturdyNoAoO)
                .Force(20, 19, null, -1)
                .Initiative("hero", "goblin", "dummy", "north", "south")
                .Turn("hero", 1,
                    Step.Assert("the paralyzed goblin is helpless, and the charge past it is legal", ctx =>
                        ChargeRules.LetsChargePass(ctx.Get("goblin")) && ctx.Gm.CanChargeTargetForAI(ctx.Get("hero"), ctx.Get("dummy"))),
                    Step.Assert("the charge path runs straight along the row through the goblin's square to (12,10)", ctx =>
                    {
                        List<Vector2Int> path = ctx.Gm.GetChargePath(ctx.Get("hero"), ctx.Get("dummy"));
                        return path.Count == 4 && path.Contains(new Vector2Int(10, 10)) && path[3] == new Vector2Int(12, 10);
                    }),
                    Step.Charge("dummy"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The Charge step is done", Expect.StepStatus("hero", 1, "Charge", 0, "done"))
                .Expect("The charge passes through the goblin's square and is not interrupted", v =>
                    MovedInto(v, "hero", 1, new Vector2Int(10, 10)) && v.Log("charge is interrupted").Count == 0
                        ? ExpectResult.Pass("stepped through (10,10)")
                        : ExpectResult.Fail("through the goblin " + MovedInto(v, "hero", 1, new Vector2Int(10, 10)) + ", interrupted " + v.Log("charge is interrupted").Count))
                .Expect("The charge ends at (12,10), not in the goblin's square", v =>
                {
                    Vector2Int? p = Pos(v.Final("hero"));
                    return p == new Vector2Int(12, 10) ? ExpectResult.Pass("at (12,10)") : ExpectResult.Fail("at " + p);
                })
                .Expect("The charge attack hits the dummy", v =>
                {
                    TraceEvent atk = v.Attacks("hero", "dummy", false, 1).FirstOrDefault();
                    return atk != null && atk.Bool("hit") ? ExpectResult.Pass("hit, mod " + atk.Int("mod"), atk.Seq) : ExpectResult.Fail(atk == null ? "no charge attack" : "missed");
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// CMB-132, CMB-199 (PHB p.154): the AI side of rules/charge-past-helpless, the soak's case. An AI orc warrior at
        /// (8,10) charges an idle hero at (13,10) along row 10 past a dying goblin of its own side at (10,10) (dying is
        /// unconscious, so helpless); idle goblins at (12,9) and (12,11) hold the diagonal end spaces. The orc steps through
        /// the dying goblin's square, ends at (12,10) and hits (every d20 a 19). After batch 12 step 23 such a charge stopped
        /// behind the dying ally and cost the turn, every round.
        /// </summary>
        private static ScenarioDef ChargePastHelplessAi()
        {
            return Rules("rules/charge-past-helpless-ai", "An AI creature's charge passes through a dying ally's square and hits (PHB p.154; CMB-132, CMB-199)")
                .Covers("CMB-132", "CMB-199", "PHB p.154")
                .MaxRounds(1)
                .Npc("orc", "orc_warrior", 8, 10, Control.Ai)
                .Npc("dying", "goblin", 10, 10, Control.Idle)
                .Npc("north", "goblin", 12, 9, Control.Idle)
                .Npc("south", "goblin", 12, 11, Control.Idle)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 13, 10, Control.Idle)
                .Hp("dying", -3)
                .Tweak("orc", Sturdy)
                .Tweak("north", Sturdy)
                .Tweak("south", Sturdy)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); SturdyNoAoO(c); })
                .Force(20, 19, null, -1)
                .Initiative("orc", "north", "south", "hero")
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("The orc charges the hero (log)", v =>
                    v.Log("Orc Warrior charges Hero!").Count == 1 ? ExpectResult.Pass("logged") : ExpectResult.Fail(v.Log("Orc Warrior charges Hero!").Count + " charge line(s)"))
                .Expect("The charge passes through the dying goblin's square and is not interrupted", v =>
                    MovedInto(v, "orc", 1, new Vector2Int(10, 10)) && v.Log("charge is interrupted").Count == 0
                        ? ExpectResult.Pass("stepped through (10,10)")
                        : ExpectResult.Fail("through the goblin " + MovedInto(v, "orc", 1, new Vector2Int(10, 10)) + ", interrupted " + v.Log("charge is interrupted").Count))
                .Expect("The charge ends at (12,10), not in the dying goblin's square", v =>
                {
                    Vector2Int? p = Pos(v.Final("orc"));
                    return p == new Vector2Int(12, 10) ? ExpectResult.Pass("at (12,10)") : ExpectResult.Fail("at " + p);
                })
                .Expect("The charge attack hits the hero", v =>
                {
                    TraceEvent atk = v.Attacks("orc", "hero", false, 1).FirstOrDefault();
                    return atk != null && atk.Bool("hit") ? ExpectResult.Pass("hit, mod " + atk.Int("mod"), atk.Seq) : ExpectResult.Fail(atk == null ? "no charge attack" : "missed");
                })
                .Build();
        }

        /// <summary>
        /// PHB p.154 (the charge ends in the closest space from which the charger can attack; if that space is occupied, no
        /// charge; CMB-132 review, 2026-10-29): a Ui fighter 4 at (10,10), a sturdy dummy at (14,12) and an idle ally at
        /// (13,11), the one closest attack space (20 ft; every other one is farther). The space (13,13) beyond it, 20 ft by
        /// another route, has a clear line, and before the review the planner charged there; now the planner refuses for the
        /// PC and the AI alike, naming the ally in the closest space, and the Charge step is refused with nothing spent. The
        /// hero then moves to (13,13) and attacks.
        /// </summary>
        private static ScenarioDef ChargeClosestSpaceTaken()
        {
            return Rules("rules/charge-closest-space-taken", "A charge whose closest attack space holds an ally is refused, not sent to another space (PHB p.154)")
                .Covers("CMB-132", "PHB p.154")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 10, 10, Control.Ui)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 1)), 13, 11, Control.Idle)
                .Npc("dummy", "target_dummy", 14, 12, Control.Idle)
                .Tweak("hero", RulesScenarios.StripOffHand)
                .Tweak("dummy", SturdyNoAoO)
                .Force(20, 19, null, -1)
                .Initiative("hero", "ally", "dummy")
                .Turn("hero", 1,
                    Step.Assert("the closest attack space holds the ally: no charge for the PC or the AI query, no Charge highlight", ctx =>
                        !ctx.Gm.CanChargeTargetForAI(ctx.Get("hero"), ctx.Get("dummy"))
                        && !ctx.Gm.HasAnyValidChargeTarget(ctx.Get("hero"))
                        && ctx.Gm.GetChargePath(ctx.Get("hero"), ctx.Get("dummy")).Count == 0),
                    Step.Assert("the refusal names the ally in the closest space (PHB p.154)", ctx =>
                    {
                        Legality l = ctx.Gm.CanCharge(ctx.Gm.ChargeRequestForUi(ctx.Get("hero"), ctx.Get("dummy"), false));
                        return !l.Ok && l.Reason.Contains("Ally occupies the closest space");
                    }),
                    Step.Charge("dummy"),
                    Step.Assert("nothing was spent: the full-round action is left and the hero has not moved", ctx =>
                        ctx.Get("hero").Actions.HasFullRoundAction && ctx.Get("hero").GridPosition == new Vector2Int(10, 10)),
                    Step.Move(13, 13),
                    Step.Attack("dummy"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The Charge step is refused", Expect.StepStatus("hero", 1, "Charge", 0, "refused"))
                .Expect("No charge is made", v =>
                    v.Log("Hero charges").Count == 0 ? ExpectResult.Pass("no charge") : ExpectResult.Fail(v.Log("Hero charges").Count + " charge line(s)"))
                .Expect("The hero moves to (13,13) and then attacks the dummy", v =>
                {
                    List<TraceEvent> attacks = v.Attacks("hero", "dummy", false, 1);
                    return attacks.Count == 1 && MovedInto(v, "hero", 1, new Vector2Int(13, 13))
                        ? ExpectResult.Pass("moved to (13,13), one attack", attacks[0].Seq)
                        : ExpectResult.Fail(attacks.Count + " attack(s), moves " + v.Moves("hero", 1).Count);
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }
    }
}
#endif
