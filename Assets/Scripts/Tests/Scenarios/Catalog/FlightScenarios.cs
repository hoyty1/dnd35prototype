#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 2 (docs/designs/mm_specials_batch16.md: rule R10, delegated RAW reading DR7, design choice DC6;
    /// GRID-027, SPL-252, CMB-111): flight as a movement mode at elevation 0. A creature with a fly speed flies while it
    /// carries a light load and is neither prone nor helpless (MM p.312), in its faster mode (DR7); it flies low, so the
    /// ground zones and difficult terrain do not hamper it (PHB p.148), it moves at its fly speed, and it is not standing
    /// firmly on the ground (PHB p.15).
    /// <list type="bullet">
    /// <item>rules/flier-ignores-grease-ai, -ui: an AI-path eagle (MM p.272) and a Ui fighter given a fly speed cross a grease
    /// band with no Balance check at full speed (PHB p.237, p.148).</item>
    /// <item>rules/flier-charges-over-entangle, -ui: a Scripted flier, and a Ui flier through the PC Charge button, charge
    /// over an Entangle band with no Reflex save; made grounded inside one check the charge is refused (PHB p.154, p.227).</item>
    /// <item>rules/gust-of-wind-flier, -cast: Gust of Wind's flier table by size (PHB p.238; SPL-252) on a hawk, an eagle, a
    /// harpy and a hippogriff from the MM, and an eagle grounded by a medium load takes the ground table; the first resolves
    /// the effect directly, -cast casts the spell from the Ui spell menu through the cast core.</item>
    /// <item>rules/stability-lost-while-flying, -ui: a flying brass wyrmling, exceptionally stable on the ground (MM p.68),
    /// gets no stability bonus against a trip by a Scripted or a Ui fighter (PHB p.15, p.158; CMB-111).</item>
    /// </list>
    /// </summary>
    public static class FlightScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("flier-ignores-grease-ai", () => FlierIgnoresGrease(ui: false));
            yield return S("flier-ignores-grease-ui", () => FlierIgnoresGrease(ui: true));
            yield return S("flier-charges-over-entangle", () => FlierChargesOverEntangle(ui: false));
            yield return S("flier-charges-over-entangle-ui", () => FlierChargesOverEntangle(ui: true));
            yield return S("gust-of-wind-flier", () => GustOfWindFlier(cast: false));
            yield return S("gust-of-wind-flier-cast", () => GustOfWindFlier(cast: true));
            yield return S("stability-lost-while-flying", () => StabilityLostWhileFlying(ui: false));
            yield return S("stability-lost-while-flying-ui", () => StabilityLostWhileFlying(ui: true));
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("FlightScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "movement", "flight").Covers("GRID-027", "batch 16 step 2", "DR7", "MM p.312");

        private const string FactPrefix = "fact:";

        private static void Fact(ScenarioContext ctx, string key, object value)
            => ctx.Note(FactPrefix + key + "=" + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));

        private static string FactOf(TraceView v, string key)
        {
            string prefix = FactPrefix + key + "=";
            TraceEvent note = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
            return note != null ? note.Str("text").Substring(prefix.Length) : null;
        }

        private static Func<TraceView, ExpectResult> FactIs(string key, object want)
            => v =>
            {
                string got = FactOf(v, key);
                string w = Convert.ToString(want, System.Globalization.CultureInfo.InvariantCulture);
                if (got == null)
                    return ExpectResult.Inconclusive("no fact " + key);
                return got == w ? ExpectResult.Pass(key + "=" + got) : ExpectResult.Fail(key + "=" + got + ", expected " + w);
            };

        private static Func<TraceView, ExpectResult> FactsAre(params (string key, object want)[] facts)
            => Expect.All(facts.Select(f => FactIs(f.key, f.want)).ToArray());

        private static List<TraceEvent> Dice(TraceView v, string ctx)
            => v.Of("dice").Where(e => (e.Str("ctx") ?? "").Contains(ctx)).ToList();

        private static bool MovedInto(TraceView v, string key, int round, Vector2Int square)
            => v.Moves(key, round).Any(e => e.Get("to") is Vector2Int t && t == square);

        private static Vector2Int? Pos(JsonObj snap) => snap != null && snap.Get("pos") is Vector2Int p ? p : (Vector2Int?)null;

        private static string P(Vector2Int p) => p.x + "," + p.y;

        private static HashSet<Vector2Int> Rect(int x0, int x1, int y0, int y1)
        {
            var cells = new HashSet<Vector2Int>();
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    cells.Add(new Vector2Int(x, y));
            return cells;
        }

        /// <summary>A Human wizard 3: the owner of the scenario's grease and the gust's caster.</summary>
        private static CharacterStats Wizard(string name)
        {
            var s = new CharacterStats(
                name: name, level: 3, characterClass: "Wizard",
                str: 10, dex: 12, con: 12, wis: 10, intelligence: 16, cha: 10,
                bab: 0, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 18, raceName: "Human");
            s.CharacterAlignment = Alignment.TrueNeutral;
            s.EnsureMulticlassDataInitialized();
            return s;
        }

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

        /// <summary>Gives <paramref name="c"/> a fly speed of 60 ft. (good), as a fly spell's would be (PHB p.232), unarmored and with one weapon.</summary>
        private static void MakeFlier(CharacterController c)
        {
            RulesScenarios.StripOffHand(c);
            RulesScenarios.StripArmor(c);
            c.Stats.FlySpeedFeet = 60;
            c.Stats.FlyManeuverability = FlyManeuverability.Good;
        }

        /// <summary>Runs <paramref name="check"/> with <paramref name="c"/>'s fly speed taken away, then gives it back.</summary>
        private static bool Grounded(CharacterController c, Func<bool> check)
        {
            int fly = c.Stats.FlySpeedFeet;
            FlyManeuverability man = c.Stats.FlyManeuverability;
            c.Stats.FlySpeedFeet = 0;
            c.Stats.FlyManeuverability = FlyManeuverability.None;
            try { return check(); }
            finally
            {
                c.Stats.FlySpeedFeet = fly;
                c.Stats.FlyManeuverability = man;
            }
        }

        private static Func<TraceView, ExpectResult> FlightMarks(string key)
            => v =>
            {
                List<ScenarioTrace.SpecialRecord> marks = v.Specials(SpecialTrace.FlightMove, key);
                return marks.Count > 0 ? ExpectResult.Pass(marks.Count + " flight-move mark(s)", marks[0].AfterSeq) : ExpectResult.Fail("no flight-move mark by " + key);
            };

        // ── rules/flier-ignores-grease-ai, -ui ─────────────────────────

        /// <summary>
        /// DR7 (PHB p.148: flying creatures are not hampered by difficult terrain; p.237: Grease's Balance check is for a
        /// creature walking within or through the area): a grease band at x 12-13, y 8-13 lies across row 10. AI path: an
        /// eagle (MM p.272: 10 ft., fly 80 ft. average), Scripted, moves from (10,10) to (15,10). Ui: a fighter 2 given a fly
        /// speed of 60 ft. clicks (15,10). Either way the mover flies (AerialMovementRules.IsFlying), its single move is its
        /// fly speed (16 or 12 squares), the greased squares are not difficult terrain for it (a path cost of 5, against 7
        /// for a walker), and it crosses with no Balance check (every d20 a 1, which would fell a walker) to (15,10),
        /// standing. Grounded inside one check, the same mover would find the grease difficult terrain. Before step 2 a flier
        /// walked: the eagle's 80 ft. fly speed was its land speed, and the grease's Balance check stopped it.
        /// </summary>
        private static ScenarioDef FlierIgnoresGrease(bool ui)
        {
            string id = ui ? "rules/flier-ignores-grease-ui" : "rules/flier-ignores-grease-ai";
            string key = ui ? "hero" : "eagle";
            int budget = ui ? 12 : 16;
            ScenarioBuilder b = Rules(id, (ui ? "A Ui PC with a fly speed" : "An AI-path eagle") + " flies over grease with no Balance check at its full fly speed (PHB p.148, p.237; DR7)")
                .Covers("PHB p.148", "PHB p.237", ui ? "PHB p.232" : "MM p.272")
                .MaxRounds(1)
                .RecordDice()
                .Pc("wiz", ActorSource.Stats(() => Wizard("Grease Wizard")), 2, 2, Control.Idle)
                .Force(20, 1, null, -1);
            if (ui)
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 2, 18, Control.Idle)
                    .Tweak("hero", MakeFlier)
                    .Initiative("wiz", "hero", "orc");
            else
                b = b.Npc("eagle", "eagle", 10, 10, Control.Scripted)
                    .Initiative("wiz", "eagle");

            return b.Turn(key, 1,
                    Step.Assert("the grease band is laid", ctx =>
                    {
                        ctx.Gm.CreateGreaseArea(SquareGridUtils.GridToWorld(new Vector2Int(12, 10)), 10, 11, ctx.Get("wiz"),
                            SpellDatabase.GetSpell(SpellNames.GREASE), Rect(12, 13, 8, 13));
                        return true;
                    }),
                    Step.Wait(3),
                    Step.Assert("the grease band is in force and difficult terrain for a walker", ctx =>
                        AreaEffectManager.Instance.GetEffectsOfType<GreaseAreaEffect>().Any(g => g != null && g.IsCellInArea(new Vector2Int(12, 10)) && g.IsCellInArea(new Vector2Int(13, 10)))
                        && ctx.Gm.IsDifficultTerrain(new Vector2Int(12, 10))),
                    Step.Assert("the mover flies, at its fly speed", ctx =>
                    {
                        CharacterController c = ctx.Get(key);
                        Fact(ctx, "flying", AerialMovementRules.IsFlying(c));
                        Fact(ctx, "budget", MovementService.SingleMoveBudgetSquares(c));
                        return AerialMovementRules.IsFlying(c);
                    }),
                    Step.Assert("the greased squares do not hamper the flier (path cost 5); grounded, it would find them difficult (path cost 7)", ctx =>
                    {
                        CharacterController c = ctx.Get(key);
                        var path = new List<Vector2Int> { new Vector2Int(11, 10), new Vector2Int(12, 10), new Vector2Int(13, 10), new Vector2Int(14, 10), new Vector2Int(15, 10) };
                        int flying = SquareGridUtils.CalculatePathCost(c, new Vector2Int(10, 10), path);
                        int grounded = 0;
                        bool groundedSlowed = Grounded(c, () =>
                        {
                            grounded = SquareGridUtils.CalculatePathCost(c, new Vector2Int(10, 10), path);
                            return MovementTerrain.IsDifficultTerrain(c, new Vector2Int(12, 10));
                        });
                        Fact(ctx, "cost", flying + "|" + grounded);
                        return !MovementTerrain.IsDifficultTerrain(c, new Vector2Int(12, 10)) && groundedSlowed;
                    }),
                    Step.Move(15, 10),
                    Step.Assert("after the move", ctx =>
                    {
                        CharacterController c = ctx.Get(key);
                        Fact(ctx, "pos", P(c.GridPosition));
                        Fact(ctx, "prone", c.HasCondition(CombatConditionType.Prone));
                        return true;
                    }))
                .Expect("The mover's turn is " + (ui ? "a Ui turn" : "a scripted turn"), Expect.Controller(key, ui ? "ui" : "scripted"))
                .Expect("The mover flies, and its single move is its fly speed (" + budget + " squares; MM p.312, DC6)", FactsAre(("flying", true), ("budget", budget)))
                .Expect("The greased squares cost a flier 1 each, a walker 2 (PHB p.148)", FactIs("cost", "5|7"))
                .Expect("It crosses the grease to (15,10) and stands", FactsAre(("pos", "15,10"), ("prone", false)))
                .Expect("No Balance check and no Reflex save: grease does not hamper a flier (PHB p.237; DR7)", v =>
                {
                    int balance = Dice(v, GreaseAreaEffect.BalanceDiceContext).Count, reflex = Dice(v, GreaseAreaEffect.ReflexDiceContext).Count;
                    return balance == 0 && reflex == 0 ? ExpectResult.Pass("no grease roll") : ExpectResult.Fail(balance + " Balance check(s), " + reflex + " Reflex save(s)");
                })
                .Expect("The move is marked a flying move (SpecialTrace.FlightMove)", FlightMarks(key))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // ── rules/flier-charges-over-entangle ──────────────────────────

        /// <summary>
        /// DR7 (PHB p.148; p.154: a charge line may not pass a square that slows movement; p.227: Entangle's plants grasp
        /// creatures in the area): an Entangle band at x 10-11, y 8-12 lies across the line from (8,10) to a sturdy dummy at
        /// (14,10); dummies at (13,9) and (13,11) hold the diagonal end spaces. A fighter 4 given a fly speed of 60 ft. charges,
        /// Scripted (the NPC path) or Ui (-ui: the Charge button, the target and the path confirmation through the PC
        /// callbacks): the planner allows it (the plants do not hamper a flier), and the executor agrees,
        /// because the plants ask the same exemption (MovementTerrain.ZoneHindersMovement), so the charger makes no Reflex
        /// save on entering (every d20 a 2, which would fail it), is not entangled and ends at (13,10) with its attack.
        /// Grounded inside one check, the charge is refused (difficult terrain on the line).
        /// </summary>
        private static ScenarioDef FlierChargesOverEntangle(bool ui)
        {
            string id = ui ? "rules/flier-charges-over-entangle-ui" : "rules/flier-charges-over-entangle";
            return Rules(id, (ui ? "A Ui flier" : "An AI-path flier") + " charges over an Entangle area with no Reflex save and is not stopped (PHB p.148, p.154, p.227; DR7)")
                .Covers("PHB p.148", "PHB p.154", "PHB p.227")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 8, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("dummy", "target_dummy", 14, 10, Control.Idle)
                .Npc("north", "target_dummy", 13, 9, Control.Idle)
                .Npc("south", "target_dummy", 13, 11, Control.Idle)
                .Tweak("hero", MakeFlier)
                .Tweak("dummy", SturdyNoAoO)
                .Tweak("north", SturdyNoAoO)
                .Tweak("south", SturdyNoAoO)
                .Force(20, 2, null, -1)
                .Initiative("hero", "dummy", "north", "south")
                .Turn("hero", 1,
                    Step.Assert("the entangle band is laid", ctx =>
                    {
                        ctx.Gm.CreateEntangleArea(SquareGridUtils.GridToWorld(new Vector2Int(10, 10)), 10, 14, 1, Rect(10, 11, 8, 12));
                        return true;
                    }),
                    Step.Wait(3),
                    Step.Assert("the band is entangling difficult terrain on the line", ctx =>
                        AreaEffectManager.Instance.GetEffectsOfType<EntangleAreaEffect>().Any(z => z != null && z.IsCellInArea(new Vector2Int(10, 10)) && z.IsCellInArea(new Vector2Int(11, 10)))
                        && ctx.Gm.IsDifficultTerrain(new Vector2Int(10, 10)) && ctx.Gm.IsDifficultTerrain(new Vector2Int(11, 10))),
                    Step.Assert("the charger flies", ctx => AerialMovementRules.IsFlying(ctx.Get("hero"))),
                    Step.Assert("grounded, the charger is refused (difficult terrain on the line)", ctx =>
                        Grounded(ctx.Get("hero"), () => !ctx.Gm.CanChargeTargetForAI(ctx.Get("hero"), ctx.Get("dummy")))),
                    Step.Assert("the flying charge over the plants is legal, straight along row 10 to (13,10)", ctx =>
                    {
                        if (!ctx.Gm.CanChargeTargetForAI(ctx.Get("hero"), ctx.Get("dummy")))
                            return false;
                        List<Vector2Int> path = ctx.Gm.GetChargePath(ctx.Get("hero"), ctx.Get("dummy"));
                        return path.Count == 5 && path.Contains(new Vector2Int(10, 10)) && path.Contains(new Vector2Int(11, 10)) && path[4] == new Vector2Int(13, 10);
                    }),
                    Step.Charge("dummy"))
                .Expect("The charger's turn is " + (ui ? "a Ui turn" : "a scripted turn"), Expect.Controller("hero", ui ? "ui" : "scripted"))
                .Expect("The Charge step is done", Expect.StepStatus("hero", 1, "Charge", 0, "done"))
                .Expect("The charge crosses both entangling squares and is not interrupted", v =>
                    MovedInto(v, "hero", 1, new Vector2Int(10, 10)) && MovedInto(v, "hero", 1, new Vector2Int(11, 10)) && v.Log("charge is interrupted").Count == 0
                        ? ExpectResult.Pass("stepped through (10,10) and (11,10)")
                        : ExpectResult.Fail("(10,10) " + MovedInto(v, "hero", 1, new Vector2Int(10, 10)) + ", (11,10) " + MovedInto(v, "hero", 1, new Vector2Int(11, 10)) + ", interrupted " + v.Log("charge is interrupted").Count))
                .Expect("No Entangle save and no entanglement: the plants do not grasp a flier (DR7)", v =>
                {
                    int saves = v.Log("Hero enters Entangle").Count + v.Log("Hero is in Entangle").Count;
                    int caught = v.Log("Hero is entangled").Count;
                    return saves == 0 && caught == 0 ? ExpectResult.Pass("no save, not entangled") : ExpectResult.Fail(saves + " save(s), " + caught + " entanglement(s)");
                })
                .Expect("The charge ends at (13,10) and makes its attack", v =>
                {
                    Vector2Int? p = Pos(v.Final("hero"));
                    TraceEvent atk = v.Attacks("hero", "dummy", false, 1).FirstOrDefault();
                    return p == new Vector2Int(13, 10) && atk != null
                        ? ExpectResult.Pass("at (13,10), attack " + (atk.Bool("hit") ? "hit" : "miss"), atk.Seq)
                        : ExpectResult.Fail("at " + p + ", attack " + (atk != null));
                })
                .Expect("The charge is marked a flying move (SpecialTrace.FlightMove)", FlightMarks("hero"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        // ── rules/gust-of-wind-flier ───────────────────────────────────

        private static readonly string[] GustKeys = { "hawk", "eagle", "harpy", "hippogriff", "grounded" };

        /// <summary>
        /// SPL-252 (PHB p.238): a flier that fails its Fortitude save against Gust of Wind is blown back by its size: Tiny or
        /// smaller 2d6 x 10 ft. and 2d6 nonlethal, Small 1d6 x 10 ft., Medium 1d6 x 5 ft., Large or larger moves normally. A
        /// Ui wizard 3 at (2,10) resolves a gust east along row 10 (GustOfWindEffect, the spell's handler; every d20 a 1, so
        /// every save fails) on idle MM fliers: a hawk (Tiny, MM p.273) at (4,10), an eagle (Small, MM p.272) at (6,10), a
        /// harpy (Medium, MM p.151) at (8,10), a hippogriff (Large, MM p.152) at (10,10); and a second eagle at (14,10)
        /// grounded by a medium load (MM p.312), which takes the ground table: a Small creature is knocked prone. Before step
        /// 2 no MM creature was a flier, and every flier blown back took the Tiny row.
        /// </summary>
        private static ScenarioDef GustOfWindFlier(bool cast)
        {
            string id = cast ? "rules/gust-of-wind-flier-cast" : "rules/gust-of-wind-flier";
            ScenarioBuilder b = Rules(id, "Gust of Wind blows a flier back by its size, and a grounded flier takes the ground table (PHB p.238; SPL-252)"
                    + (cast ? ": cast from the Ui spell menu" : string.Empty))
                .Covers("SPL-252", "PHB p.238", "MM p.272", "MM p.273", "MM p.151", "MM p.152")
                .MaxRounds(1)
                .RecordDice()
                .Pc("wiz", ActorSource.Stats(() => Wizard("Gust Wizard")), 2, 10, Control.Ui)
                .Npc("hawk", "hawk", 4, 10, Control.Idle)
                .Npc("eagle", "eagle", 6, 10, Control.Idle)
                .Npc("harpy", "harpy", 8, 10, Control.Idle)
                .Npc("hippogriff", "hippogriff", 10, 10, Control.Idle)
                .Npc("grounded", "eagle", 14, 10, Control.Idle)
                .Tweak("hawk", c => { Sturdy(c); c.Stats.CharacterName = "Gust Hawk"; })
                .Tweak("eagle", c => { Sturdy(c); c.Stats.CharacterName = "Gust Eagle"; })
                .Tweak("harpy", c => { Sturdy(c); c.Stats.CharacterName = "Gust Harpy"; })
                .Tweak("hippogriff", c => { Sturdy(c); c.Stats.CharacterName = "Gust Hippogriff"; })
                .Tweak("grounded", c => { Sturdy(c); c.Stats.CharacterName = "Grounded Eagle"; })
                .Force(20, 1, null, -1)
                .Initiative("wiz", "hawk", "eagle", "harpy", "hippogriff", "grounded");
            if (cast)
                b = b.Tweak("wiz", c => PrepareSpell(c, 2, SpellNames.GUST_OF_WIND));
            Step gust = cast
                ? Step.Cast(SpellNames.GUST_OF_WIND, "grounded")
                : Step.Assert("the gust resolves east along row 10", ctx =>
                {
                    CharacterController wiz = ctx.Get("wiz");
                    var targets = GustKeys.Select(k => ctx.Get(k)).ToList();
                    var effect = new GustOfWindEffect();
                    effect.Initialize(wiz, SpellDatabase.GetSpell(SpellNames.GUST_OF_WIND).Clone(), Rect(3, 14, 10, 10), targets, 14, 3);
                    string log = effect.ResolveEffect() ?? string.Empty;
                    foreach (string k in GustKeys)
                        Fact(ctx, k + ".outcome", Outcome(log, ctx.Get(k).Stats.CharacterName));
                    return log.Length > 0;
                });
            b = b.Turn("wiz", 1,
                    Step.Assert("the fliers fly and the grounded eagle does not", ctx =>
                    {
                        ctx.Get("grounded").Stats.CurrentEncumbrance = EncumbranceLevel.Medium;
                        foreach (string k in GustKeys)
                        {
                            CharacterController c = ctx.Get(k);
                            Fact(ctx, k + ".flying", AerialMovementRules.IsFlying(c));
                            Fact(ctx, k + ".size", c.Stats.CurrentSizeCategory);
                            Fact(ctx, k + ".start", P(c.GridPosition));
                        }
                        return true;
                    }),
                    gust,
                    Step.Assert("after the gust", ctx =>
                    {
                        foreach (string k in GustKeys)
                        {
                            CharacterController c = ctx.Get(k);
                            Fact(ctx, k + ".nonlethal", c.Stats.NonlethalDamage > 0);
                            Fact(ctx, k + ".prone", c.HasCondition(CombatConditionType.Prone));
                        }
                        return true;
                    }));
            if (cast)
                b = b.Expect("The Ui cast ran through the spell menu", Expect.StepStatus("wiz", 1, "Cast", 0, "done"));
            return b.Expect("The hawk, eagle, harpy and hippogriff fly; the eagle under a medium load does not (MM p.312)", FactsAre(
                    ("hawk.flying", true), ("eagle.flying", true), ("harpy.flying", true), ("hippogriff.flying", true), ("grounded.flying", false)))
                .Expect("Their sizes are the MM's: Tiny, Small, Medium, Large", FactsAre(
                    ("hawk.size", SizeCategory.Tiny), ("eagle.size", SizeCategory.Small), ("harpy.size", SizeCategory.Medium), ("hippogriff.size", SizeCategory.Large)))
                .Expect("The Tiny hawk is blown back 2d6 x 10 ft. and battered for nonlethal damage (PHB p.238)", v => Blowback(v, "hawk", 2, 10, true))
                .Expect("The Small eagle is blown back 1d6 x 10 ft. with no damage", v => Blowback(v, "eagle", 1, 10, false))
                .Expect("The Medium harpy is blown back 1d6 x 5 ft. with no damage", v => Blowback(v, "harpy", 1, 5, false))
                .Expect("The Large hippogriff flies on through the wind", Expect.All(v => OutcomeIs(v, "hippogriff", "flies on"), FactsAre(("hippogriff.nonlethal", false), ("hippogriff.prone", false))))
                .Expect("The grounded Small eagle takes the ground table: knocked prone, not blown back", Expect.All(v => OutcomeIs(v, "grounded", "prone"), FactIs("grounded.prone", true)))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// What the gust's log says happened to the creature named <paramref name="name"/>: "blown N" (the rolled distance in
        /// feet), "flies on", "prone", "holds" or "none".
        /// </summary>
        private static string Outcome(string log, string name)
        {
            string marker = "→ " + name;
            int start = log.IndexOf(marker, StringComparison.Ordinal);
            if (start < 0)
                return "none";
            int end = log.IndexOf("→ ", start + marker.Length, StringComparison.Ordinal);
            string part = end < 0 ? log.Substring(start) : log.Substring(start, end - start);
            var rolled = System.Text.RegularExpressions.Regex.Match(part, @"blown back \d+ ft \(rolled (\d+) ft\)");
            if (rolled.Success)
                return "blown " + rolled.Groups[1].Value;
            if (part.Contains("flies on through the wind"))
                return "flies on";
            if (part.Contains("knocked prone"))
                return "prone";
            if (part.Contains("Holds position"))
                return "holds";
            return "none";
        }

        /// <summary>Gust creature names, by scenario key (the Tweaks set them; the gust's log names them).</summary>
        private static readonly Dictionary<string, string> GustNames = new Dictionary<string, string>
        {
            { "hawk", "Gust Hawk" }, { "eagle", "Gust Eagle" }, { "harpy", "Gust Harpy" }, { "hippogriff", "Gust Hippogriff" }, { "grounded", "Grounded Eagle" },
        };

        /// <summary>
        /// The gust's outcome for <paramref name="key"/>: the fact the direct resolution noted, or, for the Ui cast, read from
        /// the cast's combat log (the area handler shows the effect's log in one message).
        /// </summary>
        private static string GustOutcome(TraceView v, string key)
        {
            string fact = FactOf(v, key + ".outcome");
            if (fact != null)
                return fact;
            string log = string.Join("\n", v.Of("log").Select(e => e.Str("text") ?? string.Empty).Where(t => t.Contains("casts Gust of Wind")));
            return log.Length == 0 ? null : Outcome(log, GustNames[key]);
        }

        private static ExpectResult OutcomeIs(TraceView v, string key, string want)
        {
            string got = GustOutcome(v, key);
            if (got == null)
                return ExpectResult.Inconclusive("no gust outcome for " + key);
            return got == want ? ExpectResult.Pass(key + ": " + got) : ExpectResult.Fail(key + ": " + got + ", expected " + want);
        }

        /// <summary>Prepares <paramref name="spellId"/> in a free regular slot of <paramref name="level"/> (a clone, never the template).</summary>
        private static void PrepareSpell(CharacterController c, int level, string spellId)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no spellcasting to prepare " + spellId + " in");
            foreach (SpellSlot slot in sc.SpellSlots)
            {
                if (slot == null || slot.Level != level || slot.IsDomainSlot || slot.IsUsed)
                    continue;
                slot.PreparedSpell = SpellDatabase.GetSpell(spellId).Clone();
                sc.SyncPreparedSpellsFromSlots();
                return;
            }
            throw new InvalidOperationException(c.Stats.CharacterName + " has no free level-" + level + " slot for " + spellId);
        }

        private static ExpectResult Blowback(TraceView v, string key, int dice, int feetPerPoint, bool battered)
        {
            string outcome = GustOutcome(v, key), hurt = FactOf(v, key + ".nonlethal");
            if (outcome == null)
                return ExpectResult.Inconclusive("no outcome for " + key);
            if (!outcome.StartsWith("blown ", StringComparison.Ordinal) || !int.TryParse(outcome.Substring(6), out int feet))
                return ExpectResult.Fail(key + ": " + outcome);
            bool inRange = feet % feetPerPoint == 0 && feet >= dice * feetPerPoint && feet <= dice * 6 * feetPerPoint;
            bool damageOk = (hurt == "True") == battered;
            string detail = key + " rolled " + feet + " ft (" + dice + "d6 x " + feetPerPoint + "), nonlethal " + hurt;
            return inRange && damageOk ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
        }

        // ── rules/stability-lost-while-flying ──────────────────────────

        /// <summary>
        /// CMB-111 (PHB p.15: the stability bonus is not for a creature that is climbing, flying, riding or otherwise not
        /// standing firmly on the ground; p.158): a brass wyrmling (MM p.68: true dragons are exceptionally stable; MM p.80:
        /// 60 ft., fly 150 ft. average) flies, so a 6th-level fighter with Improved Trip trips it with forced dice (touch
        /// attack 20, attacker 20, defender 1) and the defender's modifier (opposed total minus its d20) is the better of its
        /// Strength and Dexterity modifiers plus the special size modifier, with no +4. Before step 2 the wyrmling walked and
        /// added +4 (rules/stability-trip shows the bonus on a four-legged formian, which does not fly).
        /// </summary>
        private static ScenarioDef StabilityLostWhileFlying(bool ui)
        {
            const string npcId = "dragon_brass_wyrmling";
            string id = ui ? "rules/stability-lost-while-flying-ui" : "rules/stability-lost-while-flying";
            return Rules(id, "A flying brass wyrmling, stable on the ground, gets no stability bonus against a " + (ui ? "Ui " : string.Empty) + "trip (PHB p.15, p.158; CMB-111)")
                .Covers("CMB-111", "CMB-085", "PHB p.15", "PHB p.158", "MM p.68")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => RulesScenarios.Fighter("Fighter", 6, "Improved Trip", "Improved Bull Rush")), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("foe", npcId, 11, 10, Control.Scripted)
                .Tweak("foe", SturdyNoAoO)
                .Initiative("fighter", "foe")
                .Force(20, 20, "Trip touch attack")
                .Force(20, 20, "Trip Strength check")
                .Force(20, 1, "Trip defense check")
                .Turn("fighter", 1,
                    Step.Assert("the wyrmling is exceptionally stable and flies, so its stability bonus is 0; grounded it would be 4", ctx =>
                    {
                        CharacterController foe = ctx.Get("foe");
                        Fact(ctx, "stable", foe.Stats.IsExceptionallyStable);
                        Fact(ctx, "flying", AerialMovementRules.IsFlying(foe));
                        int grounded = 0;
                        Grounded(foe, () => { grounded = foe.GetManeuverStabilityBonus(); return true; });
                        Fact(ctx, "bonus", foe.GetManeuverStabilityBonus() + "|" + grounded);
                        return true;
                    }),
                    Step.Maneuver(SpecialAttackType.Trip, "foe"))
                .Turn("foe", 1, Step.Pass())
                .Expect("The fighter's turn is " + (ui ? "a Ui turn" : "a scripted turn"), Expect.Controller("fighter", ui ? "ui" : "scripted"))
                .Expect("The wyrmling is exceptionally stable (MM p.68) and flies (MM p.80)", FactsAre(("stable", true), ("flying", true)))
                .Expect("Its stability bonus is 0 while it flies and 4 on the ground (PHB p.15)", FactIs("bonus", "0|4"))
                .Expect("The maneuver step is done", Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"))
                .Expect("The defender's trip check has no stability bonus", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Trip).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no trip");
                    NPCDefinition def = NPCDatabase.Get(npcId);
                    if (def == null) return ExpectResult.Fail("no NPC entry " + npcId);
                    int strMod = Mathf.FloorToInt((def.STR - 10) / 2f);
                    int dexMod = Mathf.FloorToInt((def.DEX - 10) / 2f);
                    int expected = Math.Max(strMod, dexMod) + def.SizeCategory.GetGrappleModifier();
                    int actual = m.Int("opposed") - m.Int("opposedRoll");
                    if (m.Int("opposedRoll") != 1)
                        return ExpectResult.Inconclusive("defender d20 " + m.Int("opposedRoll") + " (a tie reroll?)");
                    return actual == expected
                        ? ExpectResult.Pass("defender modifier " + actual + ", no stability", m.Seq)
                        : ExpectResult.Fail("defender modifier " + actual + ", expected " + expected, m.Seq);
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }
    }
}
#endif
