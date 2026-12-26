#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// The swarm rules of MM p.237-240 and p.316 on every square of the swarm's space (SwarmRules, BleedingRules,
    /// AIService.ExecuteSwarmTurn, SquareGrid.CanTraversePathNode):
    /// <list type="bullet">
    /// <item>rules/swarm-harms-whole-space: a rat swarm harms the creature on each of its four squares, not only on its first
    /// (CRE-353); distraction needs a living creature it can hurt (CRE-060); its disease follows its damage (CRE-443).</item>
    /// <item>rules/swarm-spares-friend, rules/swarm-harms-friend: it goes where it harms no friend, and harms the one it cannot
    /// spare (CRE-353).</item>
    /// <item>rules/swarm-two-on-one-foe: two swarms share one fighter's space, and each other's (GRID-052).</item>
    /// <item>rules/swarm-skips-immune-prey, rules/swarm-warded-prey: a swarm hunts no creature its attack cannot harm, and a
    /// summoned swarm's attack does not pass a ward against summoned creatures (PHB p.266).</item>
    /// <item>rules/swarm-hellwasp-magic: the hellwasp swarm's attack counts as magic and evil-aligned (MM p.238).</item>
    /// <item>rules/swarm-behind-wall, rules/swarm-friend-under-flier: it takes a space it can get to, and stops short of one where
    /// it would lie on a friend without reaching its prey.</item>
    /// <item>rules/swarm-overrun-past: an overrun passes a swarm with no attempt and meets the foe behind it (MM p.316).</item>
    /// <item>rules/swarm-walk-through(-ui): a foe walks through a swarm's squares but may not stop there (GRID-052).</item>
    /// <item>rules/swarm-under-flier, rules/swarm-flies-to-flier: a ground swarm does not harm a creature in the air above it, and
    /// a flying one goes up to it (CRE-441).</item>
    /// <item>rules/swarm-poison: the spider swarm's poison takes effect (CRE-014).</item>
    /// <item>rules/swarm-wounding, rules/swarm-bleeding-first-aid(-ui, -ai), rules/swarm-bleeding-cure: the bat swarm's wound costs
    /// 1 hit point a round, not cumulative, until a DC 10 Heal check or healing magic (CRE-352).</item>
    /// <item>rules/swarm-bleeding-reopens-ai: an AI healer does not tend an ally the bats still lie on.</item>
    /// </list>
    /// </summary>
    public static class SwarmScenarios
    {
        private const string FactPrefix = "swm ";

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("swarm-harms-whole-space", HarmsWholeSpace);
            yield return S("swarm-spares-friend", SparesFriend);
            yield return S("swarm-harms-friend", HarmsFriend);
            yield return S("swarm-two-on-one-foe", TwoOnOneFoe);
            yield return S("swarm-skips-immune-prey", SkipsImmunePrey);
            yield return S("swarm-warded-prey", WardedPrey);
            yield return S("swarm-hellwasp-magic", HellwaspMagic);
            yield return S("swarm-behind-wall", BehindWall);
            yield return S("swarm-friend-under-flier", FriendUnderFlier);
            yield return S("swarm-overrun-past", OverrunPast);
            yield return S("swarm-walk-through", () => WalkThrough(ui: false));
            yield return S("swarm-walk-through-ui", () => WalkThrough(ui: true));
            yield return S("swarm-under-flier", UnderFlier);
            yield return S("swarm-flies-to-flier", FliesToFlier);
            yield return S("swarm-poison", Poison);
            yield return S("swarm-wounding", Wounding);
            yield return S("swarm-bleeding-first-aid", () => BleedingFirstAid(ui: false));
            yield return S("swarm-bleeding-first-aid-ui", () => BleedingFirstAid(ui: true));
            yield return S("swarm-bleeding-first-aid-ai", BleedingFirstAidAi);
            yield return S("swarm-bleeding-reopens-ai", BleedingReopensAi);
            yield return S("swarm-bleeding-cure", BleedingCure);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("SwarmScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title, params string[] covers)
            => Scenario.Define(id, title).Tags("rules", "swarm").Covers(covers).Covers("PC_NPC_PARITY");

        private static ActorSource Fighter(string name) => ActorSource.Stats(() => RulesScenarios.Fighter(name, 3));

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(100);
            c.Stats.CurrentHP += 100;
        }

        /// <summary>Puts <paramref name="key"/>'s space at a square, shared or not.</summary>
        internal static void Put(ScenarioContext ctx, string key, int x, int y)
        {
            CharacterController c = ctx.Get(key);
            ctx.Gm.Grid.ClearCreatureOccupancy(c);
            c.GridPosition = new Vector2Int(x, y);
            ctx.Gm.Grid.SetCreatureOccupancy(c, c.GridPosition, c.GetVisualSquaresOccupied());
        }

        private static void Fact(ScenarioContext ctx, string key, object value)
            => ctx.Note(FactPrefix + key + "=" + Convert.ToString(value, CultureInfo.InvariantCulture));

        private static Func<TraceView, ExpectResult> FactIs(string key, object want)
            => v =>
            {
                string prefix = FactPrefix + key + "=";
                TraceEvent note = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
                if (note == null)
                    return ExpectResult.Inconclusive("no fact " + key);
                string got = note.Str("text").Substring(prefix.Length), w = Convert.ToString(want, CultureInfo.InvariantCulture);
                return got == w ? ExpectResult.Pass(key + "=" + got) : ExpectResult.Fail(key + "=" + got + ", expected " + w);
            };

        private static Func<TraceView, ExpectResult> Lines(string regex, int count)
            => v =>
            {
                int n = v.Log(regex).Count;
                return n == count ? ExpectResult.Pass(n + " line(s)") : ExpectResult.Fail(n + " line(s) of '" + regex + "', expected " + count);
            };

        /// <summary>Notes the hit points <paramref name="key"/> is short of its maximum.</summary>
        private static bool Lost(ScenarioContext ctx, string label, string key)
        {
            CharacterStats s = ctx.Get(key).Stats;
            Fact(ctx, label, s.TotalMaxHP - s.CurrentHP);
            return true;
        }

        private static Step LostStep(string label, string key) => Step.Assert(label, ctx => Lost(ctx, label, key));

        private static bool StartBleeding(ScenarioContext ctx, params string[] keys)
            => keys.All(k => BleedingRules.Start(ctx.Get(k), null, ctx.Gm));

        // ── The swarm's space ─────────────────────────────────────────

        /// <summary>
        /// A rat swarm (4 HD, 1d6 forced to 6) with its first square at (9,9) shares its four squares with a fighter at
        /// (10,10), one with damage reduction 10/magic at (10,9), an incorporeal one at (9,10) and an undead of the party's
        /// side at (9,9). The fighter loses 6, makes the distraction save and catches filth fever (its save forced to 1); the
        /// other three neither save nor are exposed.
        /// </summary>
        private static ScenarioDef HarmsWholeSpace()
        {
            return Rules("rules/swarm-harms-whole-space", "A swarm harms creatures on every square of its space; distraction and disease only where its damage could hurt or did (MM p.239, p.316)",
                    "CRE-353", "CRE-443", "CRE-060", "MM p.239", "MM p.316")
                .MaxRounds(1)
                .Pc("foe", Fighter("Bitten"), 14, 10, Control.Scripted)
                .Pc("warded", Fighter("Warded"), 14, 9, Control.Scripted)
                .Pc("ghostly", Fighter("Ghostly"), 14, 12, Control.Scripted)
                .Npc("undead", "zombie_shambler", 14, 14, Control.Scripted, CharacterTeam.Player)
                .Npc("swarm", "rat_swarm", 4, 4, Control.Ai)
                .Tweak("foe", Sturdy)
                .Tweak("warded", c => { Sturdy(c); c.Stats.AddDamageReduction(10, DamageBypassTag.Magic); })
                .Tweak("ghostly", c => { Sturdy(c); c.ConfigureIncorporeal(true); })
                .Tweak("undead", Sturdy)
                .Initiative("foe", "swarm", "warded", "ghostly", "undead")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Force(20, 1, "Disease exposure Fort save", -1)
                .Turn("foe", 1, Step.Assert("the swarm is on all four", ctx =>
                {
                    Put(ctx, "foe", 10, 10);
                    Put(ctx, "warded", 10, 9);
                    Put(ctx, "ghostly", 9, 10);
                    Put(ctx, "undead", 9, 9);
                    Put(ctx, "swarm", 9, 9);
                    return new[] { "foe", "warded", "ghostly", "undead" }.All(k => SwarmRules.Covers(ctx.Get("swarm"), ctx.Get(k)));
                }), Step.EndTurn())
                .Turn("warded", 1, LostStep("foe", "foe"), LostStep("warded", "warded"), LostStep("ghostly", "ghostly"),
                    Step.Assert("the diseases", ctx =>
                    {
                        foreach (string k in new[] { "foe", "warded", "ghostly", "undead" })
                            Fact(ctx, "ill." + k, ctx.Get(k).ActiveDiseases.Count);
                        return true;
                    }))
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The fighter off the swarm's first square loses 6 (CRE-353)", FactIs("foe", 6))
                .Expect("Damage reduction 10 stops it all, an incorporeal creature is not harmed (MM p.316)", Expect.All(FactIs("warded", 0), FactIs("ghostly", 0)))
                .Expect("The damage falls on the undead too", Lines("swarm damage: .* to Zombie", 1))
                .Expect("One distraction save: the fighter's (CRE-060)", Lines("distraction save|resists distraction|is nauseated by", 1))
                .Expect("Only the damaged living fighter catches filth fever (CRE-443)",
                    Expect.All(FactIs("ill.foe", 1), FactIs("ill.warded", 0), FactIs("ill.ghostly", 0), FactIs("ill.undead", 0)))
                .Build();
        }

        /// <summary>
        /// A rat swarm two squares off a fighter at (10,10) whose neighbour at (11,10) is an orc of the swarm's side: with its
        /// first square on the fighter it would lie on the orc too, so it takes a space that covers only the fighter.
        /// </summary>
        private static ScenarioDef SparesFriend()
        {
            return Rules("rules/swarm-spares-friend", "A swarm goes over its foe where it harms no creature of its own side (MM p.316)", "CRE-353", "MM p.316")
                .MaxRounds(1)
                .Pc("foe", Fighter("Foe"), 10, 10, Control.Scripted)
                .Npc("friend", "orc_warrior", 11, 10, Control.Idle)
                .Npc("swarm", "rat_swarm", 6, 10, Control.Ai)
                .Tweak("foe", Sturdy).Tweak("friend", Sturdy)
                .Initiative("swarm", "foe", "friend")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Turn("foe", 1, LostStep("foe", "foe"), LostStep("friend", "friend"))
                .Expect("The foe loses 6, the friend nothing", Expect.All(FactIs("foe", 6), FactIs("friend", 0)))
                .Build();
        }

        /// <summary>
        /// The same with orcs at the fighter's four corners: every space over the fighter lies on one of them, so exactly one
        /// loses 6 with the fighter (a swarm harms any creature in its space, MM p.316).
        /// </summary>
        private static ScenarioDef HarmsFriend()
        {
            return Rules("rules/swarm-harms-friend", "A swarm harms the creature of its own side in its space (MM p.316)", "CRE-353", "MM p.316")
                .MaxRounds(1)
                .Pc("foe", Fighter("Foe"), 10, 10, Control.Scripted)
                .Npc("f1", "orc_warrior", 9, 9, Control.Idle)
                .Npc("f2", "orc_warrior", 11, 9, Control.Idle)
                .Npc("f3", "orc_warrior", 9, 11, Control.Idle)
                .Npc("f4", "orc_warrior", 11, 11, Control.Idle)
                .Npc("swarm", "rat_swarm", 6, 10, Control.Ai)
                .Tweak("foe", Sturdy).Tweak("f1", Sturdy).Tweak("f2", Sturdy).Tweak("f3", Sturdy).Tweak("f4", Sturdy)
                .Initiative("swarm", "foe", "f1", "f2", "f3", "f4")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Turn("foe", 1, LostStep("foe", "foe"), Step.Assert("the friends' loss", ctx =>
                {
                    Fact(ctx, "friends", new[] { "f1", "f2", "f3", "f4" }.Sum(k => ctx.Get(k).Stats.TotalMaxHP - ctx.Get(k).Stats.CurrentHP));
                    return true;
                }))
                .Expect("The foe loses 6 and one friend 6", Expect.All(FactIs("foe", 6), FactIs("friends", 6)))
                .Build();
        }

        /// <summary>Two rat swarms from either side of an idle fighter: both end over it in round 1 (MM p.316: a swarm shares any creature's space).</summary>
        private static ScenarioDef TwoOnOneFoe()
        {
            return Rules("rules/swarm-two-on-one-foe", "Two swarms share one creature's space (MM p.316)", "GRID-052", "MM p.316")
                .MaxRounds(1)
                .Pc("foe", Fighter("Foe"), 10, 10, Control.Scripted)
                .Npc("s1", "rat_swarm", 6, 10, Control.Ai)
                .Npc("s2", "rat_swarm", 13, 10, Control.Ai)
                .Tweak("foe", Sturdy).Tweak("s1", Sturdy).Tweak("s2", Sturdy)
                .Initiative("s1", "s2", "foe")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Turn("foe", 1, LostStep("foe", "foe"), Step.Assert("both cover it", ctx =>
                    SwarmRules.Covers(ctx.Get("s1"), ctx.Get("foe")) && SwarmRules.Covers(ctx.Get("s2"), ctx.Get("foe"))))
                .Expect("Both swarms are on the fighter", Expect.AssertsPass())
                .Expect("It loses 6 to each", FactIs("foe", 12))
                .Build();
        }

        /// <summary>
        /// A rat swarm with a bat swarm (immune to weapon damage) and an incorporeal fighter of the other side near it and a
        /// fighter farther off: it goes over the fighter, the only one its attack can harm (SwarmRules.CanHarm).
        /// </summary>
        private static ScenarioDef SkipsImmunePrey()
        {
            return Rules("rules/swarm-skips-immune-prey", "A swarm does not settle on prey its attack cannot harm (MM p.316)", "CRE-353", "MM p.316")
                .Information(InformationMode.Open) // under fair information it learns this by trying: rules/fs-ai-swarm-learns-prey
                .MaxRounds(1)
                .Pc("foe", Fighter("Foe"), 12, 10, Control.Scripted)
                .Pc("ghostly", Fighter("Ghostly"), 8, 13, Control.Scripted)
                .Npc("bats", "bat_swarm", 8, 6, Control.Idle, CharacterTeam.Player)
                .Npc("swarm", "rat_swarm", 7, 10, Control.Ai)
                .Tweak("foe", Sturdy)
                .Tweak("ghostly", c => { Sturdy(c); c.ConfigureIncorporeal(true); })
                .Tweak("bats", Sturdy)
                .Initiative("swarm", "foe", "ghostly", "bats")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Turn("foe", 1, LostStep("foe", "foe"), LostStep("ghostly", "ghostly"), LostStep("bats", "bats"),
                    Step.Assert("the immune ones are nearer", ctx => !SwarmRules.CanHurt(ctx.Get("bats")) && !SwarmRules.CanHurt(ctx.Get("ghostly"))))
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The fighter farther off loses 6, the immune ones nothing", Expect.All(FactIs("foe", 6), FactIs("ghostly", 0), FactIs("bats", 0)))
                .Build();
        }

        /// <summary>
        /// Insect Plague's summoned locust swarms (neutral) on two orcs, one under Protection from Evil: only the other is
        /// harmed and distracted (PHB p.266: no bodily contact by summoned creatures that are not good).
        /// </summary>
        private static ScenarioDef WardedPrey()
        {
            return Rules("rules/swarm-warded-prey", "A ward against summoned creatures keeps a summoned swarm's attack off (PHB p.266, MM p.316)", "PHB p.266", "MM p.316")
                .MaxRounds(2)
                .Pc("druid", ActorSource.Stats(() => DruidScenarios.Druid("Plague Druid", 9)), 3, 10, Control.Ui)
                .Npc("open", "orc_warrior", 12, 10, Control.Idle)
                .Npc("warded", "orc_warrior", 16, 10, Control.Idle)
                .Tweak("druid", c => { InsectPlagueScenarios.PrepareAt(c, 5, SpellNames.INSECT_PLAGUE); Sturdy(c); })
                .Tweak("open", Sturdy)
                .Tweak("warded", c => { c.Stats.CharacterName = "Warded Orc"; Sturdy(c); })
                .Initiative("druid", "open", "warded")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Turn("druid", 1,
                    Step.Assert("the ward", ctx => ctx.Get("warded").StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.PROTECTION_FROM_EVIL), "Orc Cleric", 5, 50) != null),
                    Step.CastAt(SpellNames.INSECT_PLAGUE, 12, 10),
                    Step.Assert("the warded orc is under the second swarm", ctx =>
                    {
                        CharacterController other = ctx.Gm.GetCombatantsForRules().FirstOrDefault(s => s.Stats.IsSwarm && !SwarmRules.Covers(s, ctx.Get("open")));
                        if (other != null)
                            Put(ctx, "warded", other.GridPosition.x, other.GridPosition.y);
                        return other != null;
                    }),
                    Step.Assert("a swarm on each", ctx => new[] { "open", "warded" }.All(k => ctx.Gm.GetCombatantsForRules().Exists(s => s.Stats.IsSwarm && SwarmRules.Covers(s, ctx.Get(k))))))
                .Turn("druid", 2, LostStep("open", "open"), LostStep("warded", "warded"))
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The open orc loses 12, the warded one nothing", Expect.All(FactIs("open", 12), FactIs("warded", 0)))
                .Expect("The ward is named each round, and the warded orc makes no distraction save",
                    Expect.All(Lines("Warded Orc's protection barrier keeps out bodily contact", 2), Lines("Warded Orc (resists|fails) distraction", 0)))
                .Build();
        }

        /// <summary>A hellwasp swarm (12 HD, 3d6 forced to 18) on a fighter with damage reduction 10/magic: all 18 get through, with its poison (MM p.238).</summary>
        private static ScenarioDef HellwaspMagic()
        {
            return Rules("rules/swarm-hellwasp-magic", "The hellwasp swarm's attack passes damage reduction as a magic weapon does (MM p.238)", "CRE-144", "CRE-014", "MM p.238")
                .MaxRounds(1)
                .Pc("foe", Fighter("Foe"), 10, 10, Control.Scripted)
                .Npc("swarm", "hellwasp_swarm", 7, 10, Control.Ai)
                .Tweak("foe", c => { Sturdy(c); c.Stats.AddDamageReduction(10, DamageBypassTag.Magic); })
                .Initiative("swarm", "foe")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Force(20, 1, "Poison initial Fort save", 1)
                .Turn("foe", 1, LostStep("foe", "foe"), Step.Assert("poisoned", ctx => { Fact(ctx, "poisons", ctx.Get("foe").ActivePoisons.Count); return true; }))
                .Expect("18 damage and the poison", Expect.All(FactIs("foe", 18), FactIs("poisons", 1)))
                .Build();
        }

        /// <summary>
        /// A rat swarm at (6,10), a fighter at (10,10), a Wall of Force up column 9 and orcs of the swarm's side on the
        /// fighter's far side: every space over the fighter without an orc in it lies on the wall, which ends at row 12. The
        /// swarm goes round its end and over the fighter within three rounds, harming the one orc it must.
        /// </summary>
        private static ScenarioDef BehindWall()
        {
            return Rules("rules/swarm-behind-wall", "A swarm passes over a space a wall bars and takes one it can get to (MM p.316)", "CRE-353", "MM p.316")
                .MaxRounds(4)
                .Pc("foe", Fighter("Foe"), 10, 10, Control.Scripted)
                .Npc("f1", "orc_warrior", 11, 9, Control.Idle)
                .Npc("f2", "orc_warrior", 11, 11, Control.Idle)
                .Npc("swarm", "rat_swarm", 6, 10, Control.Ai)
                .Tweak("foe", Sturdy).Tweak("f1", Sturdy).Tweak("f2", Sturdy).Tweak("swarm", Sturdy)
                .Initiative("foe", "swarm", "f1", "f2")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Turn("foe", 1, Step.Assert("the wall rises", ctx =>
                {
                    CombatBasicsScenarios.RaiseWallOfForce(Enumerable.Range(0, 13).Select(y => new Vector2Int(9, y)), 0);
                    return true;
                }))
                .Turn("foe", 4, Step.Assert("the wall stood", ctx => WallOfForceAreaEffect.DoesCellBlockMovement(new Vector2Int(9, 10))),
                    Step.Assert("it is on the fighter", ctx => SwarmRules.Covers(ctx.Get("swarm"), ctx.Get("foe"))))
                .Expect("It reaches the fighter round the wall", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// A bat swarm 16 squares from a giant bee 15 ft up, an orc of the swarm's side on the ground right under the bee. The
        /// first move and the second (the standard action given up) bring it near, but no climb to the bee fits: it does not end on the orc.
        /// </summary>
        private static ScenarioDef FriendUnderFlier()
        {
            return Rules("rules/swarm-friend-under-flier", "A flying swarm that cannot climb to its prey yet does not end on the friend below it (MM p.316)", "CRE-441", "MM p.316")
                .MaxRounds(2)
                .Pc("watch", Fighter("Watch"), 1, 18, Control.Scripted)
                .Npc("bee", "giant_bee", 17, 12, Control.Scripted, CharacterTeam.Player)
                .Npc("orc", "orc_warrior", 17, 8, Control.Idle)
                .Npc("swarm", "bat_swarm", 1, 10, Control.Ai)
                .Tweak("watch", c => { Sturdy(c); c.ConfigureIncorporeal(true); }).Tweak("bee", Sturdy).Tweak("orc", Sturdy)
                .Elevation("bee", 15)
                .Initiative("watch", "swarm", "bee", "orc")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Turn("watch", 1, Step.Assert("the orc is under the bee", ctx =>
                {
                    Put(ctx, "bee", 17, 10);
                    Put(ctx, "orc", 17, 10);
                    return ctx.Get("bee").ElevationFeet == 15;
                }))
                .Turn("bee", 1, LostStep("bee1", "bee"), LostStep("orc1", "orc"), Step.Assert("near, not on the orc", ctx => !SwarmRules.Covers(ctx.Get("swarm"), ctx.Get("orc")) && ctx.Get("swarm").GridPosition.x >= 13))
                .Turn("bee", 2, LostStep("bee2", "bee"), LostStep("orc2", "orc"))
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("Round 1: nobody is harmed", Expect.All(FactIs("bee1", 0), FactIs("orc1", 0)))
                .Expect("Round 2: the bee is (6, and 1 for the wound), the orc is not", Expect.All(FactIs("bee2", 7), FactIs("orc2", 0)))
                .Build();
        }

        /// <summary>
        /// An orc overruns from (6,10) straight along row 10, through an idle rat swarm on (8,9)-(9,10) and a fighter at (10,10), to (11,10):
        /// the swarm is no opponent to overrun, so the one attempt meets the fighter (checks forced 20 against 1). The swarm
        /// itself is refused as the overrun's target.
        /// </summary>
        private static ScenarioDef OverrunPast()
        {
            return Rules("rules/swarm-overrun-past", "An overrun passes through a swarm and meets the foe behind it (MM p.316, PHB p.157)", "GRID-052", "MM p.316", "PHB p.157")
                .MaxRounds(1)
                .Npc("orc", "orc_berserker", 7, 10, Control.Scripted)
                .Npc("swarm", "rat_swarm", 8, 9, Control.Idle, CharacterTeam.Player)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 6)), 10, 10, Control.Scripted)
                .Tweak("orc", Sturdy).Tweak("swarm", Sturdy)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("orc", "hero", "swarm")
                .Force(20, 20, "Overrun attack roll")
                .Force(20, 1, "Overrun defense roll")
                .Turn("orc", 1,
                    Step.Assert("no overrun of the swarm", ctx => !ctx.Gm.TryPlanOverrunPathForAI(ctx.Get("orc"), ctx.Get("swarm"), out _)),
                    Step.OverrunTo(11, 10))
                .Turn("hero", 1, Step.Assert("the ends", ctx =>
                {
                    Fact(ctx, "orc", ctx.Get("orc").GridPosition);
                    Fact(ctx, "prone", ctx.Get("hero").HasCondition(CombatConditionType.Prone));
                    return true;
                }), Step.Pass())
                .Expect("The swarm is no overrun target", Expect.AssertsPass())
                .Expect("One attempt, on the fighter", v =>
                {
                    List<string> met = v.Maneuvers("orc", SpecialAttackType.Overrun).Select(m => m.Str("target")).ToList();
                    return met.Count == 1 && met[0] == "hero" ? ExpectResult.Pass("hero") : ExpectResult.Fail("attempts: " + string.Join(",", met));
                })
                .Expect("The orc ends past the fighter, who is prone", Expect.All(FactIs("orc", new Vector2Int(11, 10)), FactIs("prone", true)))
                .Build();
        }

        /// <summary>
        /// A fighter walks from (6,10) through an idle rat swarm on (8,9)-(9,10) to (10,10): the straight way, its 4 squares of speed. The
        /// swarm's squares are no legal end of a move for it.
        /// </summary>
        private static ScenarioDef WalkThrough(bool ui)
        {
            return Rules(ui ? "rules/swarm-walk-through-ui" : "rules/swarm-walk-through", (ui ? "A Ui" : "A Scripted") + " fighter walks through a swarm's squares (MM p.316)", "GRID-052", "MM p.316")
                .MaxRounds(1)
                .Pc("walker", Fighter("Walker"), 6, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("swarm", "rat_swarm", 8, 9, Control.Idle)
                .Tweak("walker", Sturdy)
                .Initiative("walker", "swarm")
                .Turn("walker", 1,
                    Step.Assert("the path", ctx =>
                    {
                        CharacterController w = ctx.Get("walker");
                        MovementService m = ctx.Gm.GetComponent<MovementService>();
                        List<Vector2Int> path = m.FindPath(w, new Vector2Int(10, 10), avoidThreats: false, maxRangeOverride: 4)?.Path;
                        Fact(ctx, "through", path != null && path.Contains(new Vector2Int(8, 10)) && path.Contains(new Vector2Int(9, 10)));
                        Fact(ctx, "stopInside", m.IsValidMoveDestination(w, new Vector2Int(9, 10)));
                        return true;
                    }),
                    Step.Move(10, 10),
                    Step.Assert("the end", ctx => { Fact(ctx, "end", ctx.Get("walker").GridPosition); return true; }),
                    Step.EndTurn())
                .Expect("The straight way leads through the swarm (GRID-052)", FactIs("through", true))
                .Expect("It may not stop in the swarm's squares", FactIs("stopInside", false))
                .Expect("It arrives", FactIs("end", new Vector2Int(10, 10)))
                .Build();
        }

        // ── Heights ─────────────────────────────────────────────────

        /// <summary>A rat swarm on the ground right under a giant bee of the party's side 20 ft up: it harms nobody and hunts nobody.</summary>
        private static ScenarioDef UnderFlier()
        {
            return Rules("rules/swarm-under-flier", "A swarm on the ground does not harm a creature in the air above it (MM p.316)", "CRE-441", "MM p.316")
                .MaxRounds(1)
                .Npc("bee", "giant_bee", 10, 10, Control.Scripted, CharacterTeam.Player)
                .Npc("swarm", "rat_swarm", 13, 10, Control.Ai)
                .Tweak("bee", Sturdy)
                .Elevation("bee", 20)
                .Initiative("swarm", "bee")
                .Turn("bee", 1, LostStep("bee", "bee"), Step.Assert("still in the air", ctx => ctx.Get("bee").ElevationFeet == 20))
                .Expect("The bee is in the air", Expect.AssertsPass())
                .Expect("It loses nothing", FactIs("bee", 0))
                .Expect("No swarm damage", Lines("swarm damage", 0))
                .Build();
        }

        /// <summary>A bat swarm (fly 40 ft. good, 3 HD, 1d6 forced to 6) at the ground goes up to the same bee and harms it.</summary>
        private static ScenarioDef FliesToFlier()
        {
            return Rules("rules/swarm-flies-to-flier", "A flying swarm goes to its prey's height (MM p.237, p.316)", "CRE-441", "MM p.237", "MM p.316")
                .MaxRounds(1)
                .Npc("bee", "giant_bee", 10, 10, Control.Scripted, CharacterTeam.Player)
                .Npc("swarm", "bat_swarm", 13, 10, Control.Ai)
                .Tweak("bee", Sturdy)
                .Elevation("bee", 10)
                .Initiative("swarm", "bee")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Turn("bee", 1, Step.Assert("the swarm is on it", ctx => SwarmRules.Covers(ctx.Get("swarm"), ctx.Get("bee")) && ctx.Get("swarm").ElevationFeet >= 5),
                    Step.Assert("it bleeds", ctx => BleedingRules.IsBleeding(ctx.Get("bee"))))
                .Expect("The swarm is at its height", Expect.AssertsPass())
                .Expect("Swarm damage once", Lines("swarm damage: 6", 1))
                .Build();
        }

        // ── Riders ─────────────────────────────────────────────────

        /// <summary>A spider swarm over a fighter whose initial poison save is forced to 1: the poison takes Strength (1d3, MM p.240).</summary>
        private static ScenarioDef Poison()
        {
            return Rules("rules/swarm-poison", "The spider swarm's poison takes effect with its damage (MM p.240)", "CRE-014", "MM p.240")
                .MaxRounds(1)
                .Pc("foe", Fighter("Foe"), 10, 10, Control.Scripted)
                .Npc("swarm", "spider_swarm", 7, 10, Control.Ai)
                .Tweak("foe", Sturdy)
                .Initiative("swarm", "foe")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Force(20, 1, "Poison initial Fort save", 1)
                .Turn("foe", 1, Step.Assert("poisoned", ctx =>
                {
                    Fact(ctx, "poisons", ctx.Get("foe").ActivePoisons.Count);
                    return true;
                }))
                .Expect("One poison, its Strength damage dealt", Expect.All(FactIs("poisons", 1), Lines("Foe takes [1-3] Strength damage from Spider Swarm Poison", 1)))
                .Build();
        }

        /// <summary>
        /// A bat swarm (1d6 forced to 6) on a fighter for three rounds, the swarm before it in the order: 6, and 1 at the
        /// fighter's own turn, each round, so 7, 14 and 21 (a wound counted twice would give 15 in round 2). A zombie it lies
        /// on too does not bleed.
        /// </summary>
        private static ScenarioDef Wounding()
        {
            return Rules("rules/swarm-wounding", "The bat swarm's wound bleeds 1 hit point a round, not cumulative, a living creature only (MM p.238)", "CRE-352", "MM p.238")
                .MaxRounds(3)
                .Pc("foe", Fighter("Foe"), 14, 10, Control.Scripted)
                .Npc("undead", "zombie_shambler", 14, 14, Control.Scripted, CharacterTeam.Player)
                .Pc("watch", Fighter("Watch"), 2, 18, Control.Scripted)
                .Npc("swarm", "bat_swarm", 5, 5, Control.Ai)
                .Tweak("foe", Sturdy).Tweak("undead", Sturdy).Tweak("swarm", Sturdy)
                .Initiative("watch", "swarm", "foe", "undead")
                .Force(6, 6, SwarmRules.DamageDieContext, -1)
                .Turn("watch", 1, Step.Assert("the swarm is on both", ctx =>
                {
                    Put(ctx, "foe", 10, 10);
                    Put(ctx, "undead", 9, 10);
                    Put(ctx, "swarm", 9, 9);
                    return true;
                }))
                .Turn("foe", 1, LostStep("r1", "foe"))
                .Turn("foe", 2, LostStep("r2", "foe"))
                .Turn("foe", 3, LostStep("r3", "foe"))
                .Turn("undead", 3, Step.Assert("the undead", ctx => { Fact(ctx, "undead", BleedingRules.IsBleeding(ctx.Get("undead"))); return true; }))
                .Expect("6 and 1 each round", Expect.All(FactIs("r1", 7), FactIs("r2", 14), FactIs("r3", 21)))
                .Expect("It starts to bleed once", Lines("Foe is bleeding", 1))
                .Expect("The undead does not bleed", FactIs("undead", false))
                .Build();
        }

        /// <summary>
        /// A fighter and its ally beside it both bleed. Round 1: it tends the ally (Heal d20 18): the bleeding stops. Round 2:
        /// its own wound, d20 1: it bleeds on. Round 3: d20 18, stopped. So the ally loses nothing and the fighter 1 hit point
        /// at the start of rounds 2 and 3, none in round 4. A Ui fighter takes the First Aid button and its patient list.
        /// </summary>
        private static ScenarioDef BleedingFirstAid(bool ui)
        {
            return Rules(ui ? "rules/swarm-bleeding-first-aid-ui" : "rules/swarm-bleeding-first-aid", (ui ? "A Ui" : "A Scripted") + " fighter stops an ally's and its own bleeding with a DC 10 Heal check (MM p.238)", "CRE-352", "MM p.238", "PHB p.75")
                .MaxRounds(4)
                .Pc("medic", Fighter("Medic"), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", Fighter("Wounded"), 11, 10, Control.Idle)
                .Npc("orc", "orc_warrior", 18, 18, Control.Idle)
                .Tweak("medic", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Tweak("ally", Sturdy).Tweak("orc", Sturdy)
                .Force(20, 18, GameManager.FirstAidCheckContext, 1)
                .Force(20, 1, GameManager.FirstAidCheckContext, 1)
                .Force(20, 18, GameManager.FirstAidCheckContext, 1)
                .Initiative("medic", "ally", "orc")
                .Turn("medic", 1, Step.Assert("both bleed", ctx => StartBleeding(ctx, "medic", "ally") && ctx.Gm.GetFirstAidPatients(ctx.Get("medic")).Count == 2),
                    Step.FirstAid("ally"), Step.EndTurn())
                .Turn("medic", 2, Step.Assert("the ally is tended", ctx => !BleedingRules.IsBleeding(ctx.Get("ally")) && BleedingRules.IsBleeding(ctx.Get("medic"))),
                    Step.FirstAid("medic"), Step.EndTurn())
                .Turn("medic", 3, Step.Assert("the failed check left its wound", ctx => BleedingRules.IsBleeding(ctx.Get("medic"))),
                    Step.FirstAid("medic"), Step.EndTurn())
                .Turn("medic", 4, LostStep("medic", "medic"), LostStep("ally", "ally"),
                    Step.Assert("nothing left to tend", ctx => ctx.Gm.GetFirstAidPatients(ctx.Get("medic")).Count == 0), Step.EndTurn())
                .Expect("The medic's turn is a " + (ui ? "Ui" : "scripted") + " turn", Expect.Controller("medic", ui ? "ui" : "scripted"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("Two checks succeed against DC 10, one fails", Expect.All(Lines("bleeding wound: Heal .* vs DC 10, success", 2), Lines("bleeding wound: Heal .* vs DC 10, failure", 1)))
                .Expect("The medic bled twice, the ally never", Expect.All(FactIs("medic", 2), FactIs("ally", 0)))
                .Build();
        }

        /// <summary>An AI-run goblin adept with no spell left moves beside its bleeding ally 3 squares off and stops the bleeding (the layout of rules/cb-first-aid-ai-healer).</summary>
        private static ScenarioDef BleedingFirstAidAi()
        {
            return Rules("rules/swarm-bleeding-first-aid-ai", "An AI healer with no castable cure stops its ally's bleeding with first aid (MM p.238)", "CRE-352", "MM p.238", "AI-063")
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero"), 10, 16, Control.Scripted)
                .Npc("adept", "goblin_adept", 10, 10, Control.Ai)
                .Npc("gob", "goblin_warrior", 10, 7, Control.Idle)
                .Tweak("adept", c =>
                {
                    Sturdy(c);
                    foreach (SpellSlot slot in c.Spellcasting.SpellSlots)
                        if (slot != null)
                            slot.IsUsed = true;
                    c.Spellcasting.SyncPreparedSpellsFromSlots();
                })
                .Tweak("hero", Sturdy).Tweak("gob", Sturdy)
                .Force(20, 18, GameManager.FirstAidCheckContext, 1)
                .Initiative("hero", "adept", "gob")
                .Turn("hero", 1, Step.Assert("the goblin bleeds", ctx => StartBleeding(ctx, "gob")))
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The adept stops the bleeding", Lines("bleeding wound: Heal .* vs DC 10, success", 1))
                .Build();
        }

        /// <summary>
        /// The same adept beside an ally that a bat swarm lies on: round 1 it leaves the wound, which would open again, and takes its
        /// normal turn; once the bats are gone it tends the ally (round 2).
        /// </summary>
        private static ScenarioDef BleedingReopensAi()
        {
            return Rules("rules/swarm-bleeding-reopens-ai", "An AI healer does not tend a wound the bat swarm would open again (MM p.238)", "CRE-352", "MM p.238", "AI-063")
                .MaxRounds(2)
                .Pc("hero", Fighter("Hero"), 10, 17, Control.Scripted)
                .Npc("adept", "goblin_adept", 10, 10, Control.Ai)
                .Npc("gob", "goblin_warrior", 10, 7, Control.Idle)
                .Npc("bats", "bat_swarm", 3, 3, Control.Idle, CharacterTeam.Player)
                .Tweak("adept", c =>
                {
                    Sturdy(c);
                    foreach (SpellSlot slot in c.Spellcasting.SpellSlots)
                        if (slot != null)
                            slot.IsUsed = true;
                    c.Spellcasting.SyncPreparedSpellsFromSlots();
                })
                .Tweak("hero", Sturdy).Tweak("gob", Sturdy)
                .Force(20, 18, GameManager.FirstAidCheckContext, 1)
                .Initiative("hero", "adept", "gob", "bats")
                .Turn("hero", 1, Step.Assert("the goblin bleeds under the bats", ctx =>
                {
                    Put(ctx, "bats", 10, 6);
                    return StartBleeding(ctx, "gob") && SwarmRules.Covers(ctx.Get("bats"), ctx.Get("gob"));
                }))
                .Turn("hero", 2, Step.Assert("it still bleeds, untended", ctx =>
                {
                    bool bleeds = BleedingRules.IsBleeding(ctx.Get("gob"));
                    Put(ctx, "bats", 1, 1);
                    Put(ctx, "adept", 10, 10); // it kept its distance from the bats
                    return bleeds;
                }))
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("One check, in round 2", v =>
                {
                    List<TraceEvent> tended = v.Log("bleeding wound: Heal .* vs DC 10, success");
                    return tended.Count == 1 && tended[0].Round == 2 ? ExpectResult.Pass("round 2") : ExpectResult.Fail("rounds " + string.Join(",", tended.Select(e => e.Round)));
                })
                .Build();
        }

        /// <summary>A cleric's Cure Light Wounds on a bleeding ally with its full hit points stops the bleeding (any healing magic, MM p.238).</summary>
        private static ScenarioDef BleedingCure()
        {
            return Rules("rules/swarm-bleeding-cure", "Healing magic stops the bleeding (MM p.238)", "CRE-352", "MM p.238")
                .MaxRounds(2)
                .Pc("cleric", ActorSource.Stats(() => CastPipelineScenarios.Cleric("Cleric", 3)), 10, 10, Control.Scripted)
                .Pc("ally", Fighter("Wounded"), 11, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 18, 18, Control.Idle)
                .Tweak("cleric", c => { CastPipelineScenarios.Prepare(c, 1, SpellNames.CURE_LIGHT_WOUNDS); Sturdy(c); })
                .Tweak("ally", Sturdy).Tweak("orc", Sturdy)
                .Initiative("ally", "cleric", "orc")
                .Turn("ally", 1, Step.Assert("it bleeds", ctx => StartBleeding(ctx, "ally") && Hurt(ctx, "ally", 1)))
                .Turn("cleric", 1, Step.Cast(SpellNames.CURE_LIGHT_WOUNDS, "ally"))
                .Turn("ally", 2, Step.Assert("the bleeding stopped", ctx => !BleedingRules.IsBleeding(ctx.Get("ally"))), LostStep("ally", "ally"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("It lost nothing more", FactIs("ally", 0))
                .Build();
        }

        private static bool Hurt(ScenarioContext ctx, string key, int hp)
        {
            ctx.Get(key).Stats.CurrentHP -= hp;
            return true;
        }
    }
}
#endif
