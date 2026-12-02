#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 8b (docs/designs/mm_specials_batch16.md, on the owner's answer to Q3): Faerie Fire, Deeper Darkness
    /// and light against darkness (LightAgainstDarkness, a delegated RAW reading of 2026-12-02).
    /// <list type="bullet">
    /// <item>rules/faerie-fire-strips-concealment-ui: a Ui druid's Faerie Fire (PHB p.229) on a blurred dummy and an
    /// invisible one beside it: both are outlined and lose their concealment (Blur 20%, invisibility 50% to 0).</item>
    /// <item>rules/faerie-fire-strips-concealment-ai: an AI-run druid whose only spell is Faerie Fire, an invisible orc it
    /// last saw beside its fighter ally: it aims the burst at the orc's last-known square (LastKnownPositionTracker) and the
    /// orc loses its invisibility's concealment against the fighter.</item>
    /// <item>rules/faerie-fire-darkness-stays: a dummy in a Scripted wizard's Darkness (PHB p.216) is outlined by a Ui
    /// druid: the outline takes its Blur away, but the darkness's 20% stays (magical darkness of 2nd level or higher).</item>
    /// <item>rules/deeper-darkness-area-and-duration: a Scripted cleric's Deeper Darkness (PHB p.217) is a 60-ft. radius
    /// zone (a dummy 10 squares from the cleric is in it) of one day per level (cleric 5: 72,000 rounds), and a cleric's
    /// 3rd-level slot is spent.</item>
    /// <item>rules/deeper-darkness-meets-daylight and rules/daylight-meets-darkness: a Deeper Darkness or a Darkness, then a
    /// Daylight (PHB p.216) that overlaps it: the shared squares are not magically dark, the darkness's other squares are,
    /// and both zones stay (until batch 16 step 8b any overlap ended the whole Darkness zone).</item>
    /// <item>rules/darkness-cast-by-ai: an AI-run wizard whose only spell is Darkness, three squares from (outside the reach
    /// of) an ogre that hits much harder than it does: it casts Darkness (ConcealmentValue.ZoneValue: the ogre's lost damage outweighs its own), which it
    /// never did before (AreaAimSearch gave a light or darkness zone no aim).</item>
    /// </list>
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> LightDarknessStep8b()
        {
            yield return S("faerie-fire-strips-concealment-ui", FaerieFireStripsConcealmentUi);
            yield return S("faerie-fire-strips-concealment-ai", FaerieFireStripsConcealmentAi);
            yield return S("faerie-fire-darkness-stays", FaerieFireDarknessStays);
            yield return S("deeper-darkness-area-and-duration", DeeperDarknessAreaAndDuration);
            yield return S("deeper-darkness-meets-daylight", () => DaylightMeetsDarkness(deeper: true));
            yield return S("daylight-meets-darkness", () => DaylightMeetsDarkness(deeper: false));
            yield return S("darkness-cast-by-ai", DarknessCastByAi);
        }

        private static ScenarioBuilder LightRules(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "cast-pipeline", "concealment").Covers("batch 16 step 8b", "PC_NPC_PARITY");

        /// <summary>A Human neutral druid: WIS 16 (+3); Druid kit.</summary>
        private static CharacterStats Druid(string name, int level) => Caster(name, "Druid", level, wis: 16, intelligence: 10);

        /// <summary>A Human fighter 11: STR 36, DEX 12, CON 14; BAB 11 (three attacks): its hard blows are what the outline is worth.</summary>
        private static CharacterStats LightFighter(string name)
        {
            var s = new CharacterStats(name: name, level: 11, characterClass: "Fighter", str: 36, dex: 12, con: 14, wis: 10, intelligence: 10,
                cha: 10, bab: 11, armorBonus: 0, shieldBonus: 0, damageDice: 8, damageCount: 1, bonusDamage: 0, baseSpeed: 6, atkRange: 1,
                baseHitDieHP: 50, raceName: "Human");
            s.CharacterAlignment = Alignment.TrueNeutral;
            s.EnsureMulticlassDataInitialized();
            return s;
        }

        private static void GiveSpellEffect(CharacterController c, string spellId)
        {
            StatusEffectManager sem = c.StatusEffectManager;
            if (sem == null)
            {
                sem = c.gameObject.AddComponent<StatusEffectManager>();
                sem.Init(c.Stats);
            }
            sem.AddEffect(SpellDatabase.GetSpell(spellId).Clone(), "Scenario", 5);
        }

        private static void MakeInvisible(CharacterController c)
        {
            GiveSpellEffect(c, SpellNames.INVISIBILITY);
            c.ApplyInvisibilityEffect(50, c);
        }

        /// <summary>The magical-darkness zone of <paramref name="spellId"/> in play, or null.</summary>
        private static DarknessAreaEffect DarknessZone(string spellId)
        {
            if (!AreaEffectManager.HasInstance)
                return null;
            return AreaEffectManager.Instance.GetEffectsOfType<DarknessAreaEffect>().FirstOrDefault(z => z != null && z.SpellId == spellId);
        }

        // -- rules/faerie-fire-strips-concealment-ui --

        private static ScenarioDef FaerieFireStripsConcealmentUi()
        {
            return LightRules("rules/faerie-fire-strips-concealment-ui", "A Ui druid's Faerie Fire outlines a blurred and an invisible dummy and takes their concealment (PHB p.229)")
                .Covers("PHB p.229", "SPL-347")
                .MaxRounds(1)
                .Pc("druid", ActorSource.Stats(() => Druid("Outline Druid", 3)), 2, 10, Control.Ui)
                .Npc("blurred", "target_dummy", 10, 10, Control.Idle)
                .Npc("ghost", "target_dummy", 11, 10, Control.Idle)
                .Tweak("druid", c => Prepare(c, 1, SpellNames.FAERIE_FIRE))
                .Tweak("blurred", c => { Sturdy(c); GiveSpellEffect(c, SpellNames.BLUR); })
                .Tweak("ghost", c => { Sturdy(c); MakeInvisible(c); })
                .Initiative("druid", "blurred", "ghost")
                .Turn("druid", 1,
                    Step.Assert("before", ctx =>
                    {
                        CharacterController d = ctx.Get("druid");
                        Fact(ctx, "before", ctx.Get("blurred").GetMissChance(d, true) + "/" + ctx.Get("ghost").GetMissChance(d, true));
                        return true;
                    }),
                    Step.Cast(SpellNames.FAERIE_FIRE, "blurred"),
                    Step.Assert("after", ctx =>
                    {
                        CharacterController d = ctx.Get("druid");
                        CharacterController b = ctx.Get("blurred"), g = ctx.Get("ghost");
                        Fact(ctx, "outlined", b.IsOutlinedByFaerieFire + "/" + g.IsOutlinedByFaerieFire);
                        Fact(ctx, "after", b.GetMissChance(d, true) + "/" + g.GetMissChance(d, true));
                        Fact(ctx, "seen", d.CanVisuallyPerceive(g));
                        return true;
                    }))
                .Expect("The druid casts Faerie Fire once", CastEvents("druid", SpellNames.FAERIE_FIRE, 1))
                .Expect("Before: Blur 20%, invisibility 50%", FactIs("before", "20/50"))
                .Expect("Both dummies are outlined", FactIs("outlined", "True/True"))
                .Expect("After: neither keeps its concealment (PHB p.229)", FactIs("after", "0/0"))
                .Expect("The outlined invisible dummy is seen", FactIs("seen", true))
                .Build();
        }

        // -- rules/faerie-fire-strips-concealment-ai --

        private static ScenarioDef FaerieFireStripsConcealmentAi()
        {
            return LightRules("rules/faerie-fire-strips-concealment-ai", "An AI-run druid aims Faerie Fire at an invisible orc's last-known square beside its fighter (PHB p.229; batch 16 step 8b)")
                .Covers("PHB p.229", "AI-071")
                .MaxRounds(1)
                .Pc("druid", ActorSource.Stats(() => Druid("AI Druid", 3)), 2, 10, Control.Ai)
                .Pc("fighter", ActorSource.Stats(() => LightFighter("Outline Fighter")), 9, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("druid", c => { Prepare(c, 1, SpellNames.FAERIE_FIRE); SpendAllBut(c, SpellNames.FAERIE_FIRE); })
                .Tweak("fighter", Sturdy)
                .Tweak("orc", c => { Sturdy(c); MakeInvisible(c); })
                .Initiative("fighter", "druid", "orc")
                .Turn("fighter", 1, Step.Assert("the druid last saw the orc where it stands", ctx =>
                {
                    CharacterController orc = ctx.Get("orc");
                    LastKnownPositionTracker.Ensure(ctx.Get("druid")).UpdateLastKnownPosition(orc);
                    Fact(ctx, "before", orc.GetMissChance(ctx.Get("fighter"), false));
                    return true;
                }))
                .Turn("orc", 1, Step.Assert("after the druid's turn", ctx =>
                {
                    CharacterController orc = ctx.Get("orc");
                    Fact(ctx, "outlined", orc.IsOutlinedByFaerieFire);
                    Fact(ctx, "after", orc.GetMissChance(ctx.Get("fighter"), false));
                    return true;
                }))
                .Expect("Fixture: the invisible orc has 50% concealment against the fighter", FactIs("before", 50))
                .Expect("The AI druid casts Faerie Fire once", CastEvents("druid", SpellNames.FAERIE_FIRE, 1))
                .Expect("The orc is outlined and loses its concealment against the fighter (PHB p.229)", FactsAre(("outlined", true), ("after", 0)))
                .Build();
        }

        // -- rules/faerie-fire-darkness-stays --

        private static ScenarioDef FaerieFireDarknessStays()
        {
            return LightRules("rules/faerie-fire-darkness-stays", "Faerie Fire takes Blur away from a dummy in Darkness, but the darkness still conceals it (PHB p.229, p.216)")
                .Covers("PHB p.229", "PHB p.216")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Dark Wizard", 3)), 9, 10, Control.Scripted)
                .Pc("druid", ActorSource.Stats(() => Druid("Outline Druid", 3)), 18, 10, Control.Ui)
                .Npc("blurred", "target_dummy", 10, 10, Control.Idle)
                .Tweak("wizard", c => AddWizardSlot(c, 2, SpellNames.DARKNESS))
                .Tweak("druid", c => Prepare(c, 1, SpellNames.FAERIE_FIRE))
                .Tweak("blurred", c => { Sturdy(c); GiveSpellEffect(c, SpellNames.BLUR); })
                .Initiative("wizard", "druid", "blurred")
                .Turn("wizard", 1, Step.Cast(SpellNames.DARKNESS, "blurred"))
                .Turn("druid", 1,
                    Step.Assert("before", ctx =>
                    {
                        CharacterController b = ctx.Get("blurred");
                        Fact(ctx, "dark", DarknessAreaEffect.IsPositionInMagicalDarkness(b.GridPosition));
                        Fact(ctx, "before", b.GetMissChance(ctx.Get("druid"), true));
                        return true;
                    }),
                    Step.Cast(SpellNames.FAERIE_FIRE, "blurred"),
                    Step.Assert("after", ctx =>
                    {
                        CharacterController b = ctx.Get("blurred");
                        Fact(ctx, "outlined", b.IsOutlinedByFaerieFire);
                        Fact(ctx, "after", b.GetMissChance(ctx.Get("druid"), true));
                        return true;
                    }))
                .Expect("The wizard casts Darkness and the druid Faerie Fire",
                    Expect.All(CastEvents("wizard", SpellNames.DARKNESS, 1), CastEvents("druid", SpellNames.FAERIE_FIRE, 1)))
                .Expect("Fixture: the blurred dummy stands in magical darkness (20%)", FactsAre(("dark", true), ("before", 20)))
                .Expect("Outlined, it keeps the darkness's 20% (magical darkness of 2nd level or higher, PHB p.229)",
                    FactsAre(("outlined", true), ("after", 20)))
                .Build();
        }

        // -- rules/deeper-darkness-area-and-duration --

        private static ScenarioDef DeeperDarknessAreaAndDuration()
        {
            return LightRules("rules/deeper-darkness-area-and-duration", "A cleric's Deeper Darkness is a 60-ft. radius of one day per level (PHB p.217)")
                .Covers("PHB p.217", "SPL-346")
                .MaxRounds(1)
                .Pc("cleric", ActorSource.Stats(() => Cleric("Deep Cleric", 5)), 2, 2, Control.Scripted)
                .Npc("near", "target_dummy", 3, 2, Control.Idle)
                .Npc("far", "target_dummy", 2, 12, Control.Idle)
                .Npc("out", "target_dummy", 2, 18, Control.Scripted)
                .Tweak("cleric", c => Prepare(c, 3, SpellNames.DEEPER_DARKNESS))
                .Tweak("near", Sturdy)
                .Tweak("far", Sturdy)
                .Tweak("out", Sturdy)
                .Initiative("cleric", "near", "far", "out")
                .Turn("cleric", 1,
                    Step.Assert("record", ctx => { RecordSlots(ctx, "cleric"); return true; }),
                    Step.Cast(SpellNames.DEEPER_DARKNESS, "near"))
                .Turn("out", 1, Step.Assert("after the cleric's turn", ctx =>
                {
                    DarknessAreaEffect zone = DarknessZone(SpellNames.DEEPER_DARKNESS);
                    Fact(ctx, "zone", zone != null ? zone.GetType().Name : "none");
                    Fact(ctx, "rounds", zone != null ? zone.RoundsRemaining : -1);
                    Fact(ctx, "far.dark", DarknessAreaEffect.IsPositionInMagicalDarkness(ctx.Get("far").GridPosition));
                    Fact(ctx, "out.dark", DarknessAreaEffect.IsPositionInMagicalDarkness(ctx.Get("out").GridPosition));
                    return true;
                }))
                .Expect("The cleric casts Deeper Darkness once", CastEvents("cleric", SpellNames.DEEPER_DARKNESS, 1))
                .Expect("Its zone is a DeeperDarknessAreaEffect", FactIs("zone", "DeeperDarknessAreaEffect"))
                .Expect("It lasts one day per level: 5 days, 72,000 rounds (PHB p.217)", FactIs("rounds", 72000))
                .Expect("A dummy 10 squares (50 ft.) away is in the 60-ft. radius; one 16 squares away is not",
                    FactsAre(("far.dark", true), ("out.dark", false)))
                .Build();
        }

        // -- rules/deeper-darkness-meets-daylight, rules/daylight-meets-darkness --

        private static ScenarioDef DaylightMeetsDarkness(bool deeper)
        {
            string darkId = deeper ? SpellNames.DEEPER_DARKNESS : SpellNames.DARKNESS;
            string id = deeper ? "rules/deeper-darkness-meets-daylight" : "rules/daylight-meets-darkness";
            string darkName = deeper ? "Deeper Darkness" : "Darkness";
            // Deeper Darkness and Daylight are 60-ft. radii; Darkness 20 ft. The probe squares: "shared" in both zones,
            // "dark" in the darkness only.
            int lightX = deeper ? 19 : 15;
            ScenarioBuilder b = LightRules(id, darkName + ", then a Daylight that overlaps it: the shared squares are not dark, the rest is, and both zones stay (PHB p.216-217)")
                .Covers("PHB p.216", "PHB p.217", "SPL-361")
                .MaxRounds(1)
                .Pc("darkCaster", ActorSource.Stats(() => deeper ? Cleric("Dark Cleric", 5) : Wizard("Dark Wizard", 3)), 0, 10, Control.Scripted)
                .Pc("lightCaster", ActorSource.Stats(() => Cleric("Light Cleric", 5)), lightX, 10, Control.Scripted)
                .Npc("darkMark", "target_dummy", 1, 10, Control.Idle)
                .Npc("lightMark", "target_dummy", lightX - 1, 10, Control.Idle)
                .Npc("probe", "target_dummy", 10, 19, Control.Scripted)
                .Tweak("darkCaster", c => { if (deeper) Prepare(c, 3, SpellNames.DEEPER_DARKNESS); else AddWizardSlot(c, 2, SpellNames.DARKNESS); })
                .Tweak("lightCaster", c => Prepare(c, 3, SpellNames.DAYLIGHT))
                .Tweak("darkMark", Sturdy)
                .Tweak("lightMark", Sturdy)
                .Tweak("probe", Sturdy)
                .Initiative("darkCaster", "lightCaster", "darkMark", "lightMark", "probe")
                .Turn("darkCaster", 1, Step.Cast(darkId, "darkMark"))
                .Turn("lightCaster", 1,
                    Step.Assert("the darkness before the light", ctx =>
                    {
                        DarknessAreaEffect zone = DarknessZone(darkId);
                        Fact(ctx, "before.zone", zone != null);
                        return true;
                    }),
                    Step.Cast(SpellNames.DAYLIGHT, "lightMark"))
                .Turn("probe", 1, Step.Assert("after both casts", ctx =>
                {
                    DarknessAreaEffect zone = DarknessZone(darkId);
                    DaylightAreaEffect light = AreaEffectManager.HasInstance
                        ? AreaEffectManager.Instance.GetEffectsOfType<DaylightAreaEffect>().FirstOrDefault() : null;
                    Fact(ctx, "zones", (zone != null) + "/" + (light != null));
                    int shared = 0, sharedDark = 0, ownDark = 0, own = 0;
                    if (zone != null && light != null)
                    {
                        foreach (Vector2Int cell in zone.AffectedCells)
                        {
                            bool dark = DarknessAreaEffect.IsPositionInMagicalDarkness(cell);
                            if (light.AffectedCells.Contains(cell))
                            {
                                shared++;
                                if (dark) sharedDark++;
                            }
                            else
                            {
                                own++;
                                if (dark) ownDark++;
                            }
                        }
                    }
                    Fact(ctx, "overlap", shared > 0 && own > 0);
                    Fact(ctx, "shared.dark", sharedDark);
                    Fact(ctx, "own.all.dark", own > 0 && ownDark == own);
                    return true;
                }))
                .Expect("Both casts happen", Expect.All(CastEvents("darkCaster", darkId, 1), CastEvents("lightCaster", SpellNames.DAYLIGHT, 1)))
                .Expect("Fixture: the darkness is in play before the Daylight, and the zones overlap in part",
                    FactsAre(("before.zone", true), ("overlap", true)))
                .Expect("Both zones stay (the Daylight does not end the " + darkName + ")", FactIs("zones", "True/True"))
                .Expect("No shared square is magically dark (LightAgainstDarkness)", FactIs("shared.dark", 0))
                .Expect("Every square of the " + darkName + " outside the light is still dark", FactIs("own.all.dark", true));
            return b.Build();
        }

        // -- rules/darkness-cast-by-ai --

        private static ScenarioDef DarknessCastByAi()
        {
            return LightRules("rules/darkness-cast-by-ai", "An AI-run wizard near a hard-hitting ogre casts Darkness (ConcealmentValue; batch 16 step 8b)")
                .Covers("PHB p.216", "AI-071", "AI-096")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("AI Dark Wizard", 3)), 10, 10, Control.Ai)
                .Npc("ogre", "ogre", 13, 10, Control.Scripted)
                .Tweak("wizard", c => { AddWizardSlot(c, 2, SpellNames.DARKNESS); SpendAllBut(c, SpellNames.DARKNESS); Sturdy(c); })
                .Tweak("ogre", Sturdy)
                .Initiative("wizard", "ogre")
                .Turn("ogre", 1, Step.Assert("after the wizard's turn", ctx =>
                {
                    DarknessAreaEffect zone = DarknessZone(SpellNames.DARKNESS);
                    Fact(ctx, "zone", zone != null);
                    Fact(ctx, "both.dark", zone != null && DarknessAreaEffect.IsPositionInMagicalDarkness(ctx.Get("wizard").GridPosition)
                        && DarknessAreaEffect.IsPositionInMagicalDarkness(ctx.Get("ogre").GridPosition));
                    return true;
                }))
                .Expect("The AI wizard casts Darkness once", CastEvents("wizard", SpellNames.DARKNESS, 1))
                .Expect("The darkness covers the wizard and the ogre", FactsAre(("zone", true), ("both.dark", true)))
                .Build();
        }
    }
}
#endif
