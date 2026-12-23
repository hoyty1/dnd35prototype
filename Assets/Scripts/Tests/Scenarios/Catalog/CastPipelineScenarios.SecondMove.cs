#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35.AI;
using DND35.AI.Profiles;
using UnityEngine;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// The AI's second move of a turn (AI-122; PHB p.135-136: two move actions in place of a standard and a move action;
    /// AIService.TrySecondApproach): an AI-run creature whose approach reached no foe gives up its standard action and moves
    /// again, in the aggressive, defensive, Dragon, swarm and summoned creature's routines and in the approach of the
    /// out-of-reach list (AiOutOfReach), for an NPC and an AI-run party member alike; not when the first move opened a
    /// spell, not when the creature is limited to one action, not when a swarm already covers a foe, and not after an undead
    /// the creature turned. The foes idle.
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> SecondMove()
        {
            yield return S("ai-second-move-aggressive", () => AiSecondMove("rules/ai-second-move-aggressive", "aggressive melee routine",
                b => b.Npc("mover", "wolf", 1, 10, Control.Ai)));
            yield return S("ai-second-move-party", () => AiSecondMove("rules/ai-second-move-party", "aggressive melee routine, a party member",
                b => b.Pc("mover", ActorSource.Stats(() => RulesScenarios.Fighter("AI Fighter", 3)), 1, 10, Control.Ai)
                    .Profile("mover", () => AIProfile.CreateRuntime<HumanoidAIProfile>()), partyMover: true));
            yield return S("ai-second-move-defensive", () => AiSecondMove("rules/ai-second-move-defensive", "defensive melee routine",
                b => b.Npc("mover", "human_cleric", 1, 10, Control.Ai), RulesScenarios.StripScrolls));
            yield return S("ai-second-move-dragon", () => AiSecondMove("rules/ai-second-move-dragon", "Dragon routine",
                b => b.Npc("mover", "hell_hound", 1, 10, Control.Ai)));
            yield return S("ai-second-move-swarm", AiSecondMoveSwarm);
            yield return S("ai-second-move-swarm-stays-on-prey", AiSecondMoveSwarmStaysOnPrey);
            yield return S("ai-second-move-summon", AiSecondMoveSummon);
            yield return S("ai-second-move-after-standing", AiSecondMoveAfterStanding);
            yield return S("ai-second-move-yields-to-spell", AiSecondMoveYieldsToSpell);
            yield return S("ai-second-move-not-single-action", AiSecondMoveNotSingleAction);
            yield return S("ai-second-move-keeps-turning", AiSecondMoveKeepsTurning);
        }

        /// <summary>The turn's action economy of <paramref name="key"/> in <paramref name="round"/> has the standard action converted (or not).</summary>
        private static Func<TraceView, ExpectResult> Converted(string key, int round, bool want)
            => v =>
            {
                TraceEvent end = v.Of("turn_end").FirstOrDefault(e => e.Str("actor") == key && e.Round == round);
                if (end == null || !(end.Get("econ") is JsonObj econ))
                    return ExpectResult.Inconclusive("no round-" + round + " action economy of " + key);
                bool conv = econ.Get("conv") is bool c && c;
                return conv == want ? ExpectResult.Pass("converted " + conv, end.Seq) : ExpectResult.Fail("converted " + conv, end.Seq);
            };

        /// <summary>
        /// A mover at base speed 20 ft. (15 ft. in medium armor) starts 65 ft. from an idle foe, out of its charge. Round 1:
        /// two moves and no attack; round 2: the foe is within its charge, or its move and attack.
        /// </summary>
        private static ScenarioDef AiSecondMove(string id, string routine, Func<ScenarioBuilder, ScenarioBuilder> mover,
            Action<CharacterController> tweak = null, bool partyMover = false)
        {
            ScenarioBuilder b = mover(Rules(id, "Out of reach after its move, an AI creature moves again with its standard action (" + routine + "; PHB p.135-136)")
                .Covers("AI-122", "PHB p.135", "PHB p.136", "PC_NPC_PARITY")
                .MaxRounds(2));
            b = partyMover
                ? b.Npc("foe", "orc_warrior", 14, 10, Control.Idle)
                : b.Pc("foe", ActorSource.Stats(() => RulesScenarios.Fighter("Foe", 3)), 14, 10, Control.Idle);
            return b
                .Tweak("mover", c =>
                {
                    tweak?.Invoke(c);
                    if (c.Spellcasting != null && c.Spellcasting.SpellSlots != null)
                    {
                        foreach (SpellSlot slot in c.Spellcasting.SpellSlots)
                            if (slot != null)
                                slot.IsUsed = true;
                        c.Spellcasting.SyncPreparedSpellsFromSlots();
                    }
                    c.Stats.BaseSpeed = 4;
                    Sturdy(c);
                })
                .Tweak("foe", Sturdy)
                .Initiative("mover", "foe")
                .Expect("Round 1: it gives up its standard action for a second move (PHB p.135)", Converted("mover", 1, true))
                .Expect("Round 1: it covers two moves, more than its speed, and makes no attack", v =>
                {
                    Vector2Int? from = Pos(v.Snapshot("mover", 1, "mover")), to = Pos(v.Snapshot("mover", 1, "foe"));
                    TraceEvent actor = v.Of("actor").FirstOrDefault(e => e.Str("key") == "mover");
                    if (from == null || to == null || actor == null)
                        return ExpectResult.Inconclusive("no positions");
                    int moved = to.Value.x - from.Value.x, speed = actor.Int("speed") / 5;
                    int attacks = v.Attacks("mover", null, aoo: false, round: 1).Count;
                    return speed > 0 && moved > speed && moved <= 2 * speed && attacks == 0
                        ? ExpectResult.Pass(moved + " squares at speed " + speed) : ExpectResult.Fail(moved + " squares at speed " + speed + ", " + attacks + " attack(s)");
                })
                .Expect("Round 2: it reaches the foe and attacks (the hell hound may breathe instead)", v =>
                    v.Attacks("mover", "foe", aoo: false, round: 2).Count > 0 || v.Log("unleashes a").Any(e => e.Round == 2)
                        ? ExpectResult.Pass("attacks in round 2") : ExpectResult.Fail("no attack in round 2"))
                .Build();
        }

        /// <summary>The square of a snapshot, or null.</summary>
        private static Vector2Int? Pos(JsonObj snap) => snap != null && snap.Get("pos") is Vector2Int p ? p : (Vector2Int?)null;

        /// <summary>
        /// A rat swarm (speed 15 ft., MM p.239) 30 ft. from an idle fighter: two moves bring it over the fighter in round 1,
        /// and its damage falls at the end of its move without an action (MM p.316).
        /// </summary>
        private static ScenarioDef AiSecondMoveSwarm()
        {
            return Rules("rules/ai-second-move-swarm", "A swarm short of its prey moves again with its standard action and still deals its damage (PHB p.135-136, MM p.316)")
                .Covers("AI-122", "PHB p.135", "MM p.316")
                .MaxRounds(1)
                .Npc("swarm", "rat_swarm", 4, 10, Control.Ai)
                .Pc("foe", ActorSource.Stats(() => RulesScenarios.Fighter("Foe", 3)), 10, 10, Control.Scripted)
                .Tweak("foe", c => { Sturdy(c); })
                .Tweak("swarm", Sturdy)
                .Initiative("swarm", "foe")
                .Turn("foe", 1, Step.Assert("after the swarm's turn", ctx =>
                {
                    Fact(ctx, "covers", ctx.Get("swarm").IsTargetInCurrentWeaponRange(ctx.Get("foe")));
                    Fact(ctx, "hurt", ctx.Get("foe").Stats.CurrentHP < ctx.Get("foe").Stats.TotalMaxHP);
                    return true;
                }), Step.Pass())
                .Expect("It gives up its standard action for a second move", Converted("swarm", 1, true))
                .Expect("It covers the fighter and hurts it in the same round", FactsAre(("covers", true), ("hurt", true)))
                .Build();
        }

        /// <summary>
        /// A rat swarm locked on a fighter far off (its target of round 1) whose first move of round 2 ends over another foe
        /// put in its way, exactly one move ahead: it stays there and hurts that foe (MM p.316) instead of giving up its
        /// standard action to go on after the first, still out of reach of two moves.
        /// </summary>
        private static ScenarioDef AiSecondMoveSwarmStaysOnPrey()
        {
            return Rules("rules/ai-second-move-swarm-stays-on-prey", "A swarm that ends its move over a foe stays on it and makes no second move toward its first target (PHB p.135-136, MM p.316)")
                .Covers("AI-122", "PHB p.135", "MM p.316")
                .MaxRounds(2)
                .Npc("swarm", "rat_swarm", 1, 10, Control.Ai)
                .Pc("near", ActorSource.Stats(() => RulesScenarios.Fighter("In The Way", 3)), 19, 10, Control.Scripted)
                .Pc("far", ActorSource.Stats(() => RulesScenarios.Fighter("First Target", 3)), 16, 10, Control.Idle)
                .Tweak("near", Sturdy)
                .Tweak("far", Sturdy)
                .Tweak("swarm", Sturdy)
                .Initiative("swarm", "near", "far")
                .Turn("near", 1, Step.Assert("the second foe is put one move ahead of the swarm", ctx =>
                {
                    CharacterController swarm = ctx.Get("swarm");
                    int speed = MovementService.SingleMoveBudgetSquares(swarm);
                    Vector2Int cell = swarm.GridPosition + new Vector2Int(speed, 0);
                    ctx.Get("near").MoveToCell(ctx.Gm.Grid.GetCell(cell), markAsMoved: false, forced: true);
                    Fact(ctx, "inTheWay", ctx.Get("far").GridPosition.x - swarm.GridPosition.x > 2 * speed && ctx.Get("far").GridPosition.y == cell.y);
                    return true;
                }), Step.Pass())
                .Turn("near", 2, Step.Assert("after the swarm's second turn", ctx =>
                {
                    Fact(ctx, "covers", ctx.Get("swarm").GridPosition == ctx.Get("near").GridPosition);
                    Fact(ctx, "hurt", ctx.Get("near").Stats.CurrentHP < ctx.Get("near").Stats.TotalMaxHP);
                    return true;
                }), Step.Pass())
                .Expect("The first target is on the same line, out of reach of two moves", FactIs("inTheWay", true))
                .Expect("Round 1: over no creature, it moves twice", Converted("swarm", 1, true))
                .Expect("Round 2: it keeps its standard action", Converted("swarm", 2, false))
                .Expect("Round 2: it covers the foe in its way and hurts it", FactsAre(("covers", true), ("hurt", true)))
                .Build();
        }

        /// <summary>
        /// An AI-run cleric with no spells left turns a skeleton, which flees. In round 2 the skeleton, its only foe, is more
        /// than a move away: the cleric makes no second move after it, since coming within 10 feet of an undead it turned
        /// ends the turning (PHB p.159).
        /// </summary>
        private static ScenarioDef AiSecondMoveKeepsTurning()
        {
            return Rules("rules/ai-second-move-keeps-turning", "An AI cleric gives up no standard action to run after an undead it turned (PHB p.135-136, p.159)")
                .Covers("AI-122", "PHB p.135", "PHB p.159")
                .MaxRounds(2)
                .Npc("cleric", "human_cleric", 3, 10, Control.Ai, CharacterTeam.Player)
                .Npc("skel", "skeleton_warrior", 8, 10, Control.Ai)
                .Tweak("cleric", c =>
                {
                    RulesScenarios.StripScrolls(c);
                    if (c.Spellcasting != null && c.Spellcasting.SpellSlots != null)
                    {
                        foreach (SpellSlot slot in c.Spellcasting.SpellSlots)
                            if (slot != null)
                                slot.IsUsed = true;
                        c.Spellcasting.SyncPreparedSpellsFromSlots();
                    }
                    Sturdy(c);
                })
                .Initiative("cleric", "skel")
                .Force(20, 20, "Turning check").Force(6, 1, "Turning damage", 2)
                .Expect("Round 1: the skeleton is turned", v =>
                    v.Conds("skel", CombatConditionType.Turned).Any(e => e.Bool("added") && e.Round == 1)
                        ? ExpectResult.Pass("turned") : ExpectResult.Fail("not turned"))
                .Expect("Round 2: the cleric moves no more than once", Converted("cleric", 2, false))
                .Expect("The turning holds", v =>
                {
                    TraceEvent ended = v.Conds("skel", CombatConditionType.Turned).FirstOrDefault(e => !e.Bool("added"));
                    return ended == null ? ExpectResult.Pass("the turning holds") : ExpectResult.Fail("the turning ended", ended.Seq);
                })
                .Build();
        }

        /// <summary>
        /// The Scripted cleric's Summon Monster II creature, its speed set to 20 ft. and the wizard put 75 ft. away: the
        /// summon's own routine (GameManager.AI_SummonedCreature) moves twice toward it.
        /// </summary>
        private static ScenarioDef AiSecondMoveSummon()
        {
            return Rules("rules/ai-second-move-summon", "A summoned creature short of its target moves again with its standard action (PHB p.135-136)")
                .Covers("AI-122", "PHB p.135")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard("Summon Target", 1)), 6, 10, Control.Scripted)
                .Npc("cleric", "human_cleric", 2, 10, Control.Scripted)
                .Tweak("cleric", c => Prepare(c, 2, SpellNames.SUMMON_MONSTER_2))
                .Tweak("hero", Sturdy)
                .Initiative("cleric", "hero")
                .Turn("cleric", 1,
                    Step.Cast(SpellNames.SUMMON_MONSTER_2, "hero"),
                    Step.Assert("the wizard is put out of reach", ctx =>
                    {
                        CharacterController m = LivingSummons().FirstOrDefault();
                        if (m == null)
                            return true;
                        m.Stats.BaseSpeed = 4;
                        ctx.Get("hero").MoveToCell(ctx.Gm.Grid.GetCell(new Vector2Int(19, 10)), markAsMoved: false, forced: true);
                        Numbers(ctx)["d0"] = CasterLevelRules.DistanceToTarget(m, ctx.Get("hero"));
                        Fact(ctx, "far", Numbers(ctx)["d0"] >= 10);
                        return true;
                    }))
                .Turn("hero", 1, Step.Assert("after the summon's turn", ctx =>
                {
                    CharacterController m = LivingSummons().FirstOrDefault();
                    if (m == null)
                        return true;
                    int closed = Numbers(ctx)["d0"] - CasterLevelRules.DistanceToTarget(m, ctx.Get("hero"));
                    Fact(ctx, "converted", m.Actions.StandardConvertedToMove);
                    Fact(ctx, "closedMoreThanOneMove", closed > 4);
                    return true;
                }))
                .Expect("The summon starts its turn at least 50 ft. from the wizard", FactIs("far", true))
                .Expect("It gives up its standard action and closes by more than its speed", FactsAre(("converted", true), ("closedMoreThanOneMove", true)))
                .Build();
        }

        /// <summary>
        /// A prone dwarf warrior 40 ft. from an idle fighter: standing up takes its move action (PHB p.141), so the approach
        /// of its out-of-reach list (AiOutOfReach) takes the standard action.
        /// </summary>
        private static ScenarioDef AiSecondMoveAfterStanding()
        {
            return Rules("rules/ai-second-move-after-standing", "An AI creature that stood up approaches with its standard action (PHB p.135-136, p.141)")
                .Covers("AI-122", "PHB p.135", "PHB p.141")
                .MaxRounds(1)
                .Npc("mover", "dwarf_warrior", 5, 10, Control.Ai)
                .Pc("foe", ActorSource.Stats(() => RulesScenarios.Fighter("Foe", 3)), 13, 10, Control.Idle)
                .StartCondition("mover", CombatConditionType.Prone, -1)
                .Tweak("mover", Sturdy)
                .Tweak("foe", Sturdy)
                .Initiative("mover", "foe")
                .Expect("It stands up and gives up its standard action for a move", Converted("mover", 1, true))
                .Expect("It moves toward the fighter", v =>
                    v.Moves("mover", 1).Count > 0 ? ExpectResult.Pass("moved") : ExpectResult.Fail("no move"))
                .Build();
        }

        /// <summary>
        /// An AI-run party wizard 1 on the melee routine, its one unspent spell a Ray of Enfeeblement (25 ft. + 5 ft. per 2
        /// levels, PHB p.269), 45 ft. from an orc: out of range before its move, in range after it, so it casts and keeps
        /// the standard action for that instead of moving again.
        /// </summary>
        private static ScenarioDef AiSecondMoveYieldsToSpell()
        {
            return Rules("rules/ai-second-move-yields-to-spell", "A spell the first move opened comes before a second move (AI-122; PHB p.135)")
                .Covers("AI-122", "PHB p.135")
                .MaxRounds(1)
                .Pc("mover", ActorSource.Stats(() => Wizard("Melee Wizard", 1)), 3, 10, Control.Ai)
                .Profile("mover", () => AIProfile.CreateRuntime<HumanoidAIProfile>())
                .Npc("foe", "orc_warrior", 12, 10, Control.Idle)
                .Tweak("mover", c =>
                {
                    Prepare(c, 1, SpellNames.RAY_OF_ENFEEBLEMENT);
                    SpendAllBut(c, SpellNames.RAY_OF_ENFEEBLEMENT);
                    c.Stats.IsFatigued = true; // no charge (PHB p.308): the scenario sees the move
                    Sturdy(c);
                })
                .Tweak("foe", Sturdy)
                .Initiative("mover", "foe")
                .Expect("It moves, then casts the ray", v =>
                {
                    TraceEvent move = v.Moves("mover", 1).FirstOrDefault();
                    TraceEvent cast = v.Of("cast").FirstOrDefault(e => e.Str("by") == "mover" && e.Round == 1);
                    return move != null && cast != null && move.Seq < cast.Seq
                        ? ExpectResult.Pass("move #" + move.Seq + ", cast #" + cast.Seq) : ExpectResult.Fail("move " + (move != null) + ", cast " + (cast != null));
                })
                .Expect("It does not give up its standard action", Converted("mover", 1, false))
                .Build();
        }

        /// <summary>
        /// A slowed wolf at base speed 20 ft. (PHB p.280: one standard or move action a turn, half speed: 10 ft.)
        /// 75 ft. from an idle fighter: its one move is all it takes.
        /// </summary>
        private static ScenarioDef AiSecondMoveNotSingleAction()
        {
            return Rules("rules/ai-second-move-not-single-action", "A creature limited to one action makes no second move (PHB p.135, p.280)")
                .Covers("AI-122", "PHB p.280")
                .MaxRounds(1)
                .Npc("mover", "wolf", 1, 10, Control.Ai)
                .Pc("foe", ActorSource.Stats(() => RulesScenarios.Fighter("Foe", 3)), 16, 10, Control.Idle)
                .Tweak("mover", c => { c.Stats.BaseSpeed = 4; Sturdy(c); c.Stats.SlowSpeedMultiplier = 0.5f; c.ApplySlowEffect(5, null); })
                .Tweak("foe", Sturdy)
                .Initiative("mover", "foe")
                .Expect("It moves no more than its speed", v =>
                {
                    int sq = v.Moves("mover", 1).Sum(e => e.Int("sq"));
                    return sq > 0 && sq <= 2 ? ExpectResult.Pass(sq + " squares") : ExpectResult.Fail(sq + " squares");
                })
                .Expect("No log line of a second move", v =>
                    v.Log("gives up its standard action to move").Count == 0 ? ExpectResult.Pass("none") : ExpectResult.Fail("a second move"))
                .Build();
        }
    }
}
#endif
