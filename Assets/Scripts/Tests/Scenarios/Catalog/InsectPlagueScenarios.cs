#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 15 step 18 (b15-insect-plague-swarms, R16; SPL-136; docs/designs/npc_spellcasting_batch15.md): Insect Plague
    /// (PHB p.244-245) summons real locust swarms (MM p.239), one per three caster levels, in one contiguous group that may
    /// share other creatures' squares; they stay where they appear for 1 min./level and, on each of their turns, deal their
    /// swarm damage (2d6 for 6 HD, a nonmagical swarm attack that damage reduction reduces, MM p.316; owner interpretation
    /// 2026-10-11, SPL-004) and distraction to every creature in their squares. One rule for every caster
    /// (GameManager.TryResolveInsectPlagueSpell, InsectPlagueRules).
    /// <para>rules/insect-plague-swarms-persist: a PC druid 9 (Ui) aims the spell at a goblin's square; three swarms fill
    /// that square and the two nearest open ones, leaving out its ally's square; the goblins in the swarms are hit in each
    /// of rounds 1-3, the one with DR 5/magic for 5 less, the one that withdraws in round 1 is not pursued, and nobody
    /// outside a swarm is hit.</para>
    /// <para>rules/insect-plague-swarms-persist-npc: the same spell cast through the NPC cast path (a Scripted druid 9, the
    /// AI decider and its area aim) summons its three swarms on the fighter's square and the fighter is hit again in round 2.</para>
    /// <para>rules/insect-plague-hidden-large (the step's review): an invisible PC druid aims the spell at a non-anchor
    /// square of an invisible Large ogre and stays invisible (PHB p.245); the swarms, whose only foe is unseen, never search
    /// or move and hit the ogre through each of the three squares of its space they fill (MM p.316); a second druid's aim at
    /// a swarm's square is refused before its slot is spent, for the AI's aim filter and the PC's click alike.</para>
    /// </summary>
    public static class InsectPlagueScenarios
    {
        private const string FactPrefix = "ipl ";

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return ScenarioCatalog.Safe("InsectPlagueScenarios rules/insect-plague-swarms-persist", SwarmsPersistUi);
            yield return ScenarioCatalog.Safe("InsectPlagueScenarios rules/insect-plague-swarms-persist-npc", SwarmsPersistNpc);
            yield return ScenarioCatalog.Safe("InsectPlagueScenarios rules/insect-plague-hidden-large", HiddenLarge);
        }

        private static ScenarioBuilder Rules(string id, string title) => Scenario.Define(id, title).Tags("rules");

        private static readonly string[] Tracked = { "gob1", "gobDr", "runner", "gobFar", "ally" };

        /// <summary>
        /// A PC druid 9 (Ui, WIS 16) at (3,10) with only Insect Plague prepared aims it at (12,10), the square of an idle
        /// goblin. Its ally, an idle fighter, stands at (12,9); an idle goblin with DR 5/magic at (11,10); a scripted goblin
        /// at (13,10) that withdraws to (17,13) on its round-1 turn; an idle goblin at (16,10). Caster level 9 gives three
        /// swarms (PHB p.244): (12,10), then the nearest open squares that are not the ally's, (11,10) and (13,10). Every
        /// swarm die is forced to 6 (12 a hit). The swarms act after the druid each round: the goblin at (12,10) loses 12 in
        /// each of rounds 1-3 and the DR goblin 7, the runner is hit in round 1 only, the far goblin and the ally never.
        /// </summary>
        private static ScenarioDef SwarmsPersistUi()
        {
            return Rules("rules/insect-plague-swarms-persist", "Insect Plague summons stationary locust swarms that attack every round (PHB p.244; SPL-136)")
                .Covers("SPL-136", "R16", "PHB p.244", "PHB p.245", "MM p.239", "MM p.316", "SPL-004", "batch 15 step 18", "PC_NPC_PARITY")
                .MaxRounds(4)
                .Pc("druid", ActorSource.Stats(() => DruidScenarios.Druid("Plague Druid", 9)), 3, 10, Control.Ui)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Plague Ally", 3)), 12, 9, Control.Idle)
                .Npc("gob1", "goblin", 12, 10, Control.Idle)
                .Npc("gobDr", "goblin", 11, 10, Control.Idle)
                .Npc("runner", "goblin", 13, 10, Control.Scripted)
                .Npc("gobFar", "goblin", 16, 10, Control.Idle)
                .Tweak("druid", c => { PrepareAt(c, 5, SpellNames.INSECT_PLAGUE); Sturdy(c); })
                .Tweak("ally", c => { Rename(c, "Plague Ally"); Sturdy(c); })
                .Tweak("gob1", c => { Rename(c, "Plague Goblin"); Sturdy(c); })
                .Tweak("gobDr", c => { Rename(c, "Warded Goblin"); Sturdy(c); c.Stats.AddDamageReduction(5, DamageBypassTag.Magic); })
                // It makes its distraction save (+30), so it is not nauseated and may withdraw (PHB p.310: a nauseated creature has a move action only).
                .Tweak("runner", c => { Rename(c, "Runner Goblin"); Sturdy(c); c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, 30, "scenario save tweak"); })
                .Tweak("gobFar", c => { Rename(c, "Far Goblin"); Sturdy(c); })
                .Initiative("druid", "ally", "gob1", "gobDr", "runner", "gobFar")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Turn("druid", 1,
                    Step.Assert("before the cast", ctx => Record(ctx, "r1.before")),
                    Step.CastAt(SpellNames.INSECT_PLAGUE, 12, 10),
                    Step.Assert("after the cast", ctx => Record(ctx, "r1.after")))
                .Turn("runner", 1, Step.Withdraw(17, 13))
                .Turn("druid", 2, Step.Assert("round 2", ctx => Record(ctx, "r2")))
                .Turn("druid", 3, Step.Assert("round 3", ctx => Record(ctx, "r3")))
                .Turn("druid", 4, Step.Assert("round 4", ctx => Record(ctx, "r4")))
                .Expect("The cast spends the druid's 5th-level slot", Fact("r1.before.slots", "1", "r1.after.slots", "0"))
                .Expect("Caster level 9 summons three locust swarms (PHB p.244)", Fact("r1.after.swarms", "3"))
                .Expect("The swarms fill the aimed square, then the nearest open squares that are not the ally's", Fact("r1.after.squares", "(11,10) (12,10) (13,10)"))
                .Expect("The swarms form one contiguous area (PHB p.244)", Fact("r1.after.contiguous", "True"))
                .Expect("Each swarm lasts 1 min./level: 90 rounds (PHB p.244)", Fact("r1.after.durations", "90 90 90"))
                .Expect("The swarms are uncontrolled and on the caster's side", Fact("r1.after.control", "Player/False Player/False Player/False"))
                .Expect("The spell deals no damage when it is cast", Fact("r1.after.lost", "gob1:0 gobDr:0 runner:0 gobFar:0 ally:0"))
                .Expect("Round 1: the swarms hit the goblins in their squares, DR 5/magic taking 5 (MM p.316)", Fact("r2.lost", "gob1:12 gobDr:7 runner:12 gobFar:0 ally:0"))
                .Expect("Round 2: they hit again; the goblin that withdrew is not pursued", Fact("r3.lost", "gob1:24 gobDr:14 runner:12 gobFar:0 ally:0"))
                .Expect("Round 3: they hit again (1 min./level)", Fact("r4.lost", "gob1:36 gobDr:21 runner:12 gobFar:0 ally:0"))
                .Expect("The swarms never move (PHB p.244)", Fact("r4.squares", "(11,10) (12,10) (13,10)"))
                .Expect("Each round each swarm stays put on its own turn", v => PerRound(v, "stays where it was summoned", 3, 3))
                .Expect("Each round the two goblins that stay make a distraction save (MM p.239)", v => PerRound(v, "distraction save|resists distraction", 2, 3, roundOne: 3))
                .Expect("The runner is hit in round 1 only", v =>
                {
                    List<TraceEvent> hits = v.Log("swarm damage: .* to Runner Goblin");
                    string detail = hits.Count + " hit(s), rounds " + string.Join(",", hits.Select(e => e.Round));
                    return hits.Count == 1 && hits[0].Round == 1 ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Build();
        }

        /// <summary>
        /// The NPC cast path (the AI decider, its area aim, TryNPCPerformAreaSpellCastForAI): a Scripted druid 9 of the
        /// party side at (3,10) casts Insect Plague at an idle enemy fighter at (12,10). Three swarms appear, the first on
        /// the fighter's square, and the fighter loses 12 in round 1 and 12 more in round 2 (every swarm die forced to 6).
        /// </summary>
        private static ScenarioDef SwarmsPersistNpc()
        {
            return Rules("rules/insect-plague-swarms-persist-npc", "Insect Plague cast through the NPC path summons the same stationary swarms (PHB p.244; SPL-136)")
                .Covers("SPL-136", "R16", "PHB p.244", "MM p.239", "batch 15 step 18", "PC_NPC_PARITY")
                .MaxRounds(3)
                .Pc("druid", ActorSource.Stats(() => DruidScenarios.Druid("Plague Druid", 9)), 3, 10, Control.Scripted)
                .Npc("gob1", "orc_warrior", 12, 10, Control.Idle)
                .Tweak("druid", c => { PrepareAt(c, 5, SpellNames.INSECT_PLAGUE); Sturdy(c); })
                .Tweak("gob1", c => { Rename(c, "Plague Orc"); Sturdy(c); })
                .Initiative("druid", "gob1")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Turn("druid", 1,
                    Step.Assert("before the cast", ctx => Record(ctx, "r1.before")),
                    Step.Cast(SpellNames.INSECT_PLAGUE, "gob1"),
                    Step.Assert("after the cast", ctx => Record(ctx, "r1.after")))
                .Turn("druid", 2, Step.Assert("round 2", ctx => Record(ctx, "r2")))
                .Turn("druid", 3, Step.Assert("round 3", ctx => Record(ctx, "r3")))
                .Expect("The NPC cast spends the 5th-level slot", Fact("r1.before.slots", "1", "r1.after.slots", "0"))
                .Expect("Caster level 9 summons three contiguous locust swarms, the first on the orc's square", v =>
                {
                    string swarms = FactOf(v, "r1.after.swarms"), squares = FactOf(v, "r1.after.squares"), contiguous = FactOf(v, "r1.after.contiguous");
                    if (swarms == null)
                        return ExpectResult.Inconclusive("the record step did not run");
                    string detail = swarms + " swarm(s) at " + squares + ", contiguous " + contiguous;
                    return swarms == "3" && contiguous == "True" && squares != null && squares.Contains("(12,10)")
                        ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect("The spell deals no damage when it is cast; the swarms hit the orc in rounds 1 and 2", v =>
                {
                    string at = FactOf(v, "r1.after.lost"), r2 = FactOf(v, "r2.lost"), r3 = FactOf(v, "r3.lost");
                    if (r3 == null)
                        return ExpectResult.Inconclusive("the record steps did not run");
                    string detail = "after the cast " + at + ", round 2 " + r2 + ", round 3 " + r3;
                    return at == "gob1:0" && r2 == "gob1:12" && r3 == "gob1:24" ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect("The swarms never move", v =>
                {
                    string a = FactOf(v, "r1.after.squares"), b = FactOf(v, "r3.squares");
                    if (b == null)
                        return ExpectResult.Inconclusive("the record steps did not run");
                    return a == b ? ExpectResult.Pass(b) : ExpectResult.Fail(a + " -> " + b);
                })
                .Build();
        }

        private static readonly string[] TrackedHiddenLarge = { "ogre", "druid2" };

        /// <summary>
        /// Batch 15 step 18 review. A Ui druid 9 at (3,10), made invisible, aims Insect Plague at (13,11), the upper-right
        /// square of an idle Large ogre (anchor (12,10), space (12-13, 10-11)) that is invisible too. Three swarms fill
        /// (13,11), then (13,10) and (12,11) (nearest, by row then column), never the ogre's anchor square. The druid stays
        /// invisible: summoning creatures that then attack is indirect harm (PHB p.245). On their turns the swarms, whose
        /// only foe is unseen, stay put (no search, no move) and each hits the ogre, whose space holds all three squares:
        /// 36 a round (every die forced to 6; MM p.316: automatic, no attack roll). A second Ui druid 9 at (3,12): the AI's
        /// area legality filter refuses (13,11) ("summon-square-holds-swarm") and allows the open (14,11); its click on
        /// (13,11) is refused at the Legality stage and its slot stays unspent.
        /// </summary>
        private static ScenarioDef HiddenLarge()
        {
            return Rules("rules/insect-plague-hidden-large", "Insect Plague's swarms stay put against an unseen foe, hit a Large creature through any square, and a swarm's square is refused before the slot (SPL-136)")
                .Covers("SPL-136", "R16", "PHB p.244", "PHB p.245", "MM p.239", "MM p.316", "batch 15 step 18", "PC_NPC_PARITY")
                .MaxRounds(3)
                .Pc("druid", ActorSource.Stats(() => DruidScenarios.Druid("Hidden Plague Druid", 9)), 3, 10, Control.Ui)
                .Pc("druid2", ActorSource.Stats(() => DruidScenarios.Druid("Second Plague Druid", 9)), 3, 12, Control.Ui)
                .Npc("ogre", "ogre", 12, 10, Control.Idle)
                .Tweak("druid", c => { PrepareAt(c, 5, SpellNames.INSECT_PLAGUE); Sturdy(c); })
                .Tweak("druid2", c => { PrepareAt(c, 5, SpellNames.INSECT_PLAGUE); Sturdy(c); })
                .Tweak("ogre", c => { Rename(c, "Unseen Ogre"); Sturdy(c); })
                .Initiative("druid", "druid2", "ogre")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Turn("druid", 1,
                    Step.Assert("the druid and the ogre become invisible", ctx =>
                    {
                        foreach (string key in new[] { "druid", "ogre" })
                        {
                            CharacterController c = ctx.Get(key);
                            ActiveSpellEffect effect = c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.INVISIBILITY).Clone(), c.Stats.CharacterName, 9);
                            if (effect != null)
                                c.ApplyInvisibilityEffect(effect.RemainingRounds, c, isMoving: false);
                            Fact(ctx, "invisible.before." + key, c.HasActiveInvisibilityEffect);
                        }
                        Fact(ctx, "ogre.space", string.Join(" ", ctx.Get("ogre").GetOccupiedSquares().OrderBy(q => q.x).ThenBy(q => q.y).Select(q => "(" + q.x + "," + q.y + ")")));
                        return Record(ctx, "r1.before", TrackedHiddenLarge);
                    }),
                    Step.CastAt(SpellNames.INSECT_PLAGUE, 13, 11),
                    Step.Assert("after the cast", ctx =>
                    {
                        Fact(ctx, "invisible.after.druid", ctx.Get("druid").HasActiveInvisibilityEffect);
                        return Record(ctx, "r1.after", TrackedHiddenLarge);
                    }))
                .Turn("druid2", 1,
                    Step.Assert("the shared legality of a swarm's square", ctx =>
                    {
                        CharacterController d2 = ctx.Get("druid2");
                        SpellData plague = SpellDatabase.GetSpell(SpellNames.INSECT_PLAGUE).Clone();
                        CastOutcome onSwarm = ctx.Gm.CheckAreaLegalityForAI(d2, plague, new AreaPlacement { Cells = new HashSet<Vector2Int> { new Vector2Int(13, 11) } });
                        CastOutcome open = ctx.Gm.CheckAreaLegalityForAI(d2, plague, new AreaPlacement { Cells = new HashSet<Vector2Int> { new Vector2Int(14, 11) } });
                        Fact(ctx, "legal.swarm", onSwarm.Kind + "/" + onSwarm.Reason);
                        Fact(ctx, "legal.open", open.Kind + "/" + open.Reason);
                        Fact(ctx, "d2.slots.before", UnusedSlots(d2, SpellNames.INSECT_PLAGUE));
                        return true;
                    }),
                    Step.CastAt(SpellNames.INSECT_PLAGUE, 13, 11),
                    Step.Assert("after the refused cast", ctx =>
                    {
                        Fact(ctx, "d2.slots.after", UnusedSlots(ctx.Get("druid2"), SpellNames.INSECT_PLAGUE));
                        return Record(ctx, "r1.d2", TrackedHiddenLarge);
                    }))
                .Turn("druid", 2, Step.Assert("round 2", ctx => Record(ctx, "r2", TrackedHiddenLarge)))
                .Turn("druid", 3, Step.Assert("round 3", ctx => Record(ctx, "r3", TrackedHiddenLarge)))
                .Expect("The druid and the ogre are invisible; the ogre is Large, anchored at (12,10)",
                    v => All(v, ("invisible.before.druid", "True"), ("invisible.before.ogre", "True"), ("ogre.space", "(12,10) (12,11) (13,10) (13,11)")))
                .Expect("Three swarms fill the aimed square and the two nearest, not the ogre's anchor square", Fact("r1.after.squares", "(12,11) (13,10) (13,11)"))
                .Expect("The swarms form one contiguous area (PHB p.244)", Fact("r1.after.contiguous", "True"))
                .Expect("Casting Insect Plague does not end the druid's invisibility (PHB p.245: indirect harm)", Fact("invisible.after.druid", "True"))
                .Expect("The spell deals no damage when it is cast", Fact("r1.after.lost", "ogre:0 druid2:0"))
                .Expect("The AI's area legality refuses a swarm's square and allows an open one",
                    v => All(v, ("legal.swarm", "Refused/" + InsectPlagueRules.ReasonSquareHoldsSwarm), ("legal.open", "Resolved/ok")))
                .Expect("The second druid's click on a swarm's square is refused before its slot is spent",
                    v => All(v, ("d2.slots.before", "1"), ("d2.slots.after", "1"), ("r1.d2.swarms", "3")))
                .Expect("The refusal names the swarm", v =>
                {
                    List<TraceEvent> lines = v.Log("Cannot summon there: a swarm already fills that square");
                    return lines.Count == 1 ? ExpectResult.Pass("1 line") : ExpectResult.Fail(lines.Count + " line(s)");
                })
                .Expect("Round 1: each swarm hits the unseen ogre through its own square of the ogre's space (MM p.316)", Fact("r2.lost", "ogre:36 druid2:0"))
                .Expect("Round 2: they hit it again", Fact("r3.lost", "ogre:72 druid2:0"))
                .Expect("The swarms never search or move", Fact("r3.squares", "(12,11) (13,10) (13,11)"))
                .Expect("Each round each swarm stays put on its own turn, with no search", v =>
                {
                    List<TraceEvent> searches = v.Log("cannot find a target|spots .* after searching");
                    if (searches.Count > 0)
                        return ExpectResult.Fail(searches.Count + " search line(s)");
                    return PerRound(v, "stays where it was summoned", 3, 2);
                })
                .Build();
        }

        /// <summary>Every fact of <paramref name="wants"/> has its value.</summary>
        private static ExpectResult All(TraceView v, params (string key, string want)[] wants)
        {
            var parts = new List<string>();
            bool ok = true;
            foreach ((string key, string want) in wants)
            {
                string got = FactOf(v, key);
                if (got == null)
                    return ExpectResult.Inconclusive(key + ": the record step did not run");
                parts.Add(key + "=" + got);
                ok &= got == want;
            }
            string detail = string.Join(", ", parts);
            return ok ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
        }

        // ── Records ─────────────────────────────────────────────────

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ScenarioContext, Dictionary<string, int>> _startHp
            = new System.Runtime.CompilerServices.ConditionalWeakTable<ScenarioContext, Dictionary<string, int>>();

        /// <summary>
        /// Notes, under <paramref name="label"/>: the druid's unused Insect Plague slots, the summoned locust swarms (count,
        /// sorted squares, contiguity, total durations, team and control) and the hit points each tracked actor has lost
        /// since the first record.
        /// </summary>
        private static bool Record(ScenarioContext ctx, string label) => Record(ctx, label, Tracked);

        private static bool Record(ScenarioContext ctx, string label, string[] tracked)
        {
            GameManager gm = ctx.Gm;
            Dictionary<string, int> start = _startHp.GetOrCreateValue(ctx);
            CharacterController druid = ctx.Get("druid");
            Fact(ctx, label + ".slots", UnusedSlots(druid, SpellNames.INSECT_PLAGUE));

            List<CharacterController> swarms = gm.NPCs
                .Where(c => c != null && c.Stats != null && !c.IsRemovedFromPlay && c.Stats.IsSwarm && gm.IsSummonedCreature(c))
                .OrderBy(c => c.GridPosition.x).ThenBy(c => c.GridPosition.y).ToList();
            Fact(ctx, label + ".swarms", swarms.Count);
            Fact(ctx, label + ".squares", string.Join(" ", swarms.Select(c => "(" + c.GridPosition.x + "," + c.GridPosition.y + ")")));
            Fact(ctx, label + ".contiguous", InsectPlagueRules.AreContiguous(swarms.Select(c => c.GridPosition).ToList()));
            Fact(ctx, label + ".durations", string.Join(" ", swarms.Select(c => gm.TryGetSummonRemainingRounds(c, out _, out int total) ? total : -1)));
            Fact(ctx, label + ".control", string.Join(" ", swarms.Select(c => c.Team + "/" + c.IsControllable)));

            var lost = new List<string>();
            foreach (string key in tracked)
            {
                CharacterController c = ctx.Get(key);
                if (c == null || c.Stats == null)
                    continue;
                if (!start.ContainsKey(key))
                    start[key] = c.Stats.CurrentHP;
                lost.Add(key + ":" + (start[key] - c.Stats.CurrentHP));
            }
            Fact(ctx, label + ".lost", string.Join(" ", lost));
            return true;
        }

        /// <summary>
        /// Lines matching <paramref name="regex"/> number exactly <paramref name="perRound"/> in each of rounds 1 to
        /// <paramref name="rounds"/> (<paramref name="roundOne"/> in round 1 when given).
        /// </summary>
        private static ExpectResult PerRound(TraceView v, string regex, int perRound, int rounds, int roundOne = -1)
        {
            List<TraceEvent> lines = v.Log(regex);
            var counts = new List<string>();
            bool ok = true;
            for (int r = 1; r <= rounds; r++)
            {
                int n = lines.Count(e => e.Round == r);
                int want = r == 1 && roundOne >= 0 ? roundOne : perRound;
                counts.Add("r" + r + ":" + n);
                ok &= n == want;
            }
            string detail = string.Join(" ", counts);
            return ok ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
        }

        // ── Helpers ─────────────────────────────────────────────────

        private static void Rename(CharacterController c, string name) => c.Stats.CharacterName = name;

        /// <summary>Spends every slot of <paramref name="c"/>, then prepares <paramref name="spellId"/> unused in a regular slot of <paramref name="level"/> (a clone).</summary>
        internal static void PrepareAt(CharacterController c, int level, string spellId)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no spellcasting");
            foreach (SpellSlot slot in sc.SpellSlots)
                if (slot != null)
                    slot.IsUsed = true;
            SpellSlot free = sc.SpellSlots.FirstOrDefault(slot => slot != null && slot.Level == level && !slot.IsDomainSlot);
            if (free == null)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no regular slot of level " + level);
            free.PreparedSpell = SpellDatabase.GetSpell(spellId).Clone();
            free.IsUsed = false;
            sc.SyncPreparedSpellsFromSlots();
        }

        private static int UnusedSlots(CharacterController c, string spellId)
        {
            SpellcastingComponent sc = c != null ? c.Spellcasting : null;
            if (sc == null || sc.SpellSlots == null)
                return -1;
            return sc.SpellSlots.Count(slot => slot != null && !slot.IsUsed && slot.PreparedSpell != null && slot.PreparedSpell.SpellId == spellId);
        }

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(300);
            c.Stats.CurrentHP += 300;
        }

        private static void Fact(ScenarioContext ctx, string key, object value)
            => ctx.Note(FactPrefix + key + "=" + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));

        private static string FactOf(TraceView v, string key)
        {
            string prefix = FactPrefix + key + "=";
            TraceEvent note = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
            return note != null ? note.Str("text").Substring(prefix.Length) : null;
        }

        private static Func<TraceView, ExpectResult> Fact(string key, string want)
            => v =>
            {
                string got = FactOf(v, key);
                if (got == null)
                    return ExpectResult.Inconclusive("the record step did not run");
                return got == want ? ExpectResult.Pass(key + "=" + got) : ExpectResult.Fail(key + "=" + got + ", expected " + want);
            };

        private static Func<TraceView, ExpectResult> Fact(string key1, string want1, string key2, string want2)
            => v =>
            {
                string a = FactOf(v, key1), b = FactOf(v, key2);
                if (a == null || b == null)
                    return ExpectResult.Inconclusive("the record steps did not run");
                string detail = key1 + "=" + a + ", " + key2 + "=" + b;
                return a == want1 && b == want2 ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail + ", expected " + want1 + " and " + want2);
            };
    }
}
#endif
