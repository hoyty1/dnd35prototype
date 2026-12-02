#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 3 (docs/designs/mm_specials_batch16.md: delegated RAW readings DR7 and DR10, design choice DC7;
    /// GRID-027): every creature has an elevation (CharacterController.ElevationFeet, written by SetElevation), and its
    /// token shows its flight and elevation (ElevationBadge on the token's view, read from TokenPicture while held). In
    /// play every creature stays at elevation 0 in this step; these scenarios place creatures at a height through the
    /// scenario seam (ScenarioBuilder.Elevation).
    /// <list type="bullet">
    /// <item>rules/elevation-badge-flier: an AI-run lantern archon (MM p.16, fly 60 ft. perfect) shows the flight marker
    /// and "0 ft"; a Scripted eagle placed at 15 ft shows "FLY 15 ft"; an orc placed at 10 ft, which cannot fly and
    /// levitates (since batch 16 step 6 a creature aloft that cannot fly falls, R13, DR13, unless it levitates), shows
    /// "10 ft"; a fighter on the ground shows nothing; an idle janni (MM p.116, land 30 ft., fly 20 ft.) placed at 10 ft
    /// shows "FLY 10 ft" (DR7 as amended 2026-12-02: aloft, a creature that can fly is flying, whatever its faster mode); the eagle measures DR10's three-dimensional distance to the fighter
    /// (H 4, V 3: 5 squares in both metrics; batch 16 step 4's review fixed GRID-008's vertical half, so the Chebyshev
    /// metric takes the larger count across a height only up to 2 squares and the 5-10-5 count beyond).</item>
    /// <item>rules/elevation-badge-flier-ui: a Ui fighter given a fly speed of 60 ft. (good) and placed at 10 ft shows
    /// "FLY 10 ft"; in its turn it is raised to 15 ft through SetElevation, which marks the change
    /// (SpecialTrace.ElevationChange) and refreshes its live token at once; the PC panel's speed line names the fly speed,
    /// the maneuverability and the elevation (DC7; the panel must be reached, panelChecked); with its fly speed cut to 20
    /// ft. under its land 30 ft. it still shows "FLY 15 ft" aloft (DR7 amended); the AI-run lantern archon shows "FLY 0
    /// ft".</item>
    /// </list>
    /// The facts come from the token picture (TokenPicture.Capture, which reads the model), so they are the same with
    /// grouping on and off; the drawn badge is checked only while the token's view is live (a held view shows the next
    /// keyframe, DC7).
    /// </summary>
    public static class ElevationScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("elevation-badge-flier", () => ElevationBadgeFlier(ui: false));
            yield return S("elevation-badge-flier-ui", () => ElevationBadgeFlier(ui: true));
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("ElevationScenarios rules/" + name, build);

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

        /// <summary>The badge text the token picture of <paramref name="key"/> gives ("" for none): the model's values.</summary>
        private static string PictureBadge(ScenarioContext ctx, string key)
        {
            CharacterController c = ctx.Get(key);
            TokenPicture pic = c != null ? TokenPicture.Capture(c.View) : null;
            return pic != null ? ElevationBadge.TextFor(pic.ElevationFeet, pic.IsFlying) : "(no picture)";
        }

        /// <summary>
        /// True when <paramref name="key"/>'s token, if its view is live (not held by a group's playback), draws the badge
        /// its picture gives; a held view is skipped (it shows the next keyframe), so the result is the same either way.
        /// </summary>
        private static bool LiveBadgeMatches(ScenarioContext ctx, string key)
        {
            CharacterController c = ctx.Get(key);
            TokenView view = c != null ? c.View : null;
            if (view == null || view.IsHeld || view.IsHiddenUntilSpawn)
                return true;
            view.SyncFromModel();
            string drawn = view.ElevationBadge != null ? view.ElevationBadge.ShownText : string.Empty;
            string want = PictureBadge(ctx, key);
            if (drawn != want)
                Debug.LogWarning("[ElevationScenarios] " + key + " draws '" + drawn + "', its picture gives '" + want + "'");
            return drawn == want;
        }

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(200);
            c.Stats.CurrentHP += 200;
        }

        /// <summary>Gives <paramref name="c"/> a fly speed of 60 ft. (good), as a fly spell's would be (PHB p.232), unarmored and with one weapon.</summary>
        private static void MakeFlier(CharacterController c)
        {
            RulesScenarios.StripOffHand(c);
            RulesScenarios.StripArmor(c);
            c.Stats.FlySpeedFeet = 60;
            c.Stats.FlyManeuverability = FlyManeuverability.Good;
            Sturdy(c);
        }

        /// <summary>Puts Levitate (PHB p.248) on <paramref name="c"/>, so it stays at a placed height without flying (batch 16 step 6).</summary>
        private static void Levitating(CharacterController c)
        {
            StatusEffectManager m = c.StatusEffectManager != null ? c.StatusEffectManager : c.gameObject.AddComponent<StatusEffectManager>();
            m.Init(c.Stats);
            m.AddEffect(SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.LEVITATE), "Scenario", 5);
        }

        // -- rules/elevation-badge-flier, -ui --

        /// <summary>
        /// DC7 and DR10 (see the class summary). AI: the Scripted eagle (MM p.272: Small, fly 80 ft. average) at (8,10), placed
        /// at 15 ft, checks every token in its turn; the lantern archon (MM p.16) at (12,10) then acts under the AI; the
        /// fighter at (4,10) and the orc (placed at 10 ft) at (16,16) are idle. Ui: the hero (a fighter 2 given a fly speed,
        /// placed at 10 ft) at (4,10) checks the tokens and its panel in its own Ui turn, is raised to 15 ft, and ends its
        /// turn; the archon acts under the AI. One round.
        /// </summary>
        private static ScenarioDef ElevationBadgeFlier(bool ui)
        {
            string id = ui ? "rules/elevation-badge-flier-ui" : "rules/elevation-badge-flier";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui flier's" : "An AI-run and a Scripted flier's") + " token shows its flight and elevation; DR10 measures a placed height (DC7; DR7, DR10)")
                .Tags("rules", "movement", "flight", "elevation", "presentation")
                .Covers("GRID-027", "batch 16 step 3", "DC7", "DR7", "DR10", "MM p.16", "PHB p.147", "PHB p.149")
                .MaxRounds(1)
                .Npc("archon", "lantern_archon", 12, 10, Control.Ai)
                .Tweak("archon", Sturdy);
            if (ui)
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 4, 10, Control.Ui)
                    .Tweak("hero", MakeFlier)
                    .Elevation("hero", 10)
                    .Initiative("hero", "archon")
                    .Turn("hero", 1,
                        Step.Assert("the tokens' pictures: the hero flies at 10 ft, the archon at the ground", ctx =>
                        {
                            Fact(ctx, "hero", PictureBadge(ctx, "hero"));
                            Fact(ctx, "archon", PictureBadge(ctx, "archon"));
                            return true;
                        }),
                        Step.Assert("the hero's live token draws its picture's badge", ctx => LiveBadgeMatches(ctx, "hero")),
                        Step.Assert("the PC panel names the fly speed, the maneuverability and the elevation (DC7)", ctx =>
                        {
                            CombatUI combatUi = ctx.Gm.CombatUI;
                            string detail = ElevationBadge.DetailText(ctx.Get("hero"));
                            Fact(ctx, "detail", detail);
                            bool reachable = combatUi != null && combatUi.PC1SpeedText != null;
                            Fact(ctx, "panelChecked", reachable);
                            if (!reachable)
                                return false;
                            combatUi.UpdateAllStats4PC(ctx.Gm.PCs, ctx.Gm.NPCs);
                            string shown = combatUi.PC1SpeedText.text ?? "";
                            Fact(ctx, "panelHasDetail", detail.Length > 0 && shown.Contains(detail));
                            return shown.Contains(detail);
                        }),
                        Step.Assert("raised to 15 ft through SetElevation, the hero's picture and live badge follow at once", ctx =>
                        {
                            ctx.Get("hero").SetElevation(15, "scenario");
                            Fact(ctx, "raised", PictureBadge(ctx, "hero"));
                            return LiveBadgeMatches(ctx, "hero");
                        }),
                        Step.Assert("DR7 amended: with fly 20 ft. under its land 30 ft., the hero aloft still flies", ctx =>
                        {
                            CharacterController hero = ctx.Get("hero");
                            hero.Stats.FlySpeedFeet = 20;
                            Fact(ctx, "slowFlier", PictureBadge(ctx, "hero") + "|" + ElevationBadge.DetailText(hero));
                            bool live = LiveBadgeMatches(ctx, "hero");
                            hero.Stats.FlySpeedFeet = 60;
                            return live;
                        }))
                    .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                    .Expect("The placed flier shows the flight marker and 10 ft (DC7)", FactIs("hero", "FLY 10 ft"))
                    .Expect("Raised, it shows 15 ft (DC7)", FactIs("raised", "FLY 15 ft"))
                    .Expect("The panel detail names the fly speed, the maneuverability and the elevation (DC7)", FactIs("detail", "fly 60 ft. (good), flying, elevation 10 ft"))
                    .Expect("The PC panel was reached (MainScene's CombatUI.PC1SpeedText)", FactIs("panelChecked", true))
                    .Expect("The PC panel's speed line contains the detail (DC7)", FactIs("panelHasDetail", true))
                    .Expect("DR7 amended: a flier aloft whose land speed is higher flies (DMG p.20, MM p.311-312)", FactIs("slowFlier", "FLY 15 ft|fly 20 ft. (good), flying, elevation 15 ft"))
                    .Expect("SetElevation marks the change once (SpecialTrace.ElevationChange)", v =>
                    {
                        List<ScenarioTrace.SpecialRecord> marks = v.Specials(SpecialTrace.ElevationChange, "hero");
                        return marks.Count == 1 ? ExpectResult.Pass("1 elevation-change mark", marks[0].AfterSeq) : ExpectResult.Fail(marks.Count + " elevation-change marks by hero");
                    });
            }
            else
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 4, 10, Control.Idle)
                    .Npc("eagle", "eagle", 8, 10, Control.Scripted)
                    .Npc("orc", "orc_warrior", 16, 16, Control.Idle)
                    .Npc("janni", "janni", 16, 4, Control.Idle)
                    .Tweak("hero", Sturdy)
                    .Elevation("eagle", 15)
                    .Tweak("orc", Levitating)
                    .Elevation("orc", 10)
                    .Elevation("janni", 10)
                    .Initiative("eagle", "archon", "hero", "orc", "janni")
                    .Turn("eagle", 1,
                        Step.Assert("the tokens' pictures", ctx =>
                        {
                            foreach (string key in new[] { "eagle", "archon", "orc", "hero", "janni" })
                                Fact(ctx, key, PictureBadge(ctx, key));
                            return true;
                        }),
                        Step.Assert("DR10: the eagle at 15 ft and the fighter on the ground, 4 squares apart on the grid", ctx =>
                        {
                            CharacterController eagle = ctx.Get("eagle"), hero = ctx.Get("hero");
                            Fact(ctx, "gap", VerticalGeometry.VerticalGapSquares(eagle, hero));
                            Fact(ctx, "distance", eagle.GetMinimumDistanceToTarget(hero, chebyshev: true) + "|" + eagle.GetMinimumDistanceToTarget(hero, chebyshev: false));
                            return true;
                        }),
                        Step.Assert("every live token draws its picture's badge", ctx =>
                            LiveBadgeMatches(ctx, "eagle") && LiveBadgeMatches(ctx, "archon") && LiveBadgeMatches(ctx, "orc") && LiveBadgeMatches(ctx, "hero")
                            && LiveBadgeMatches(ctx, "janni")))
                    .Expect("The eagle's turn is a scripted turn", Expect.Controller("eagle", "scripted"))
                    .Expect("The placed eagle shows the flight marker and 15 ft (DC7)", FactIs("eagle", "FLY 15 ft"))
                    .Expect("The orc, levitating at 10 ft without a fly speed, shows 10 ft without the marker (DC7)", FactIs("orc", "10 ft"))
                    .Expect("The fighter on the ground shows nothing (DC7)", FactIs("hero", ""))
                    .Expect("DR7 amended: the janni (land 30 ft., fly 20 ft.) placed at 10 ft flies, FLY 10 ft (DMG p.20, MM p.116)", FactIs("janni", "FLY 10 ft"))
                    .Expect("DR10: V = 3 (a 5-ft gap is 2, a 10-ft gap 3)", FactIs("gap", 3))
                    .Expect("DR10: 5 squares in both metrics (H 4, V 3; the Chebyshev metric beyond 2 squares across a height is 5-10-5, GRID-008)", FactIs("distance", "5|5"));
            }

            return b
                .Expect("The lantern archon shows the flight marker and 0 ft (DC7)", FactIs("archon", "FLY 0 ft"))
                .Expect("The archon's turn is an AI turn", Expect.Controller("archon", "ai"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }
    }
}
#endif
