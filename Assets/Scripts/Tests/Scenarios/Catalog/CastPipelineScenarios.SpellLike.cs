#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 15 (docs/designs/mm_specials_batch16.md, b16-spell-like-core; SPL-114, SPL-319 narrowed): spell-like
    /// abilities through the one cast core (CastSourceKind.SpellLike), for a Ui PC (the spell menu's "Spell-like abilities"
    /// block, Step.CastSpellLike on the Ui path) and a Scripted NPC (the ability's AI candidate on the NPC cast path).
    /// The NPC fixture is a goblin (HD 1, so caster level 1) or the neutral mage (HD 3) granted magic missile 1/day and ray
    /// of frost at will (<see cref="GrantFixtureSla"/>); the PC is a Stats-built gnome fighter 3 with Charisma 12, whose
    /// race grants its PHB p.17 abilities at Init.
    /// <list type="bullet">
    /// <item>rules/sla-gnome-ui: the gnome fighter (no casting class) uses ghost sound from the menu at DC 11 and caster
    /// level 1; its 1/day is spent and the second use in round 2 is refused with the standard action kept; a Charisma 8
    /// gnome has no usable ability and no cast entry (PHB p.17, p.180).</item>
    /// <item>rules/sla-silenced-casts: a silenced, deafened Ui gnome and a silenced, deafened Scripted goblin use their
    /// abilities (no verbal component: PHB p.180, MM p.315), with no deafened failure roll; a silenced Scripted wizard's
    /// prepared magic missile is refused, so the silence is real.</item>
    /// <item>rules/sla-not-counterspelled: a Ui wizard readies a counterspell; the Scripted mage's spell-like magic missile
    /// does not trigger it and spends no slot; the mage's prepared magic missile in round 2 does (PHB p.180).</item>
    /// <item>rules/sla-uses-per-day: the Scripted goblin's 1/day magic missile is used once and refused the second time; its
    /// at-will ray of frost is used in rounds 2 and 3 (MM p.315).</item>
    /// <item>rules/sla-ends-concentration-npc: a Scripted mage keeps Silent Image up, then uses its spell-like magic missile:
    /// the image ends with no roll; a second mage holding a Shocking Grasp charge uses it and the charge dissipates (PHB
    /// p.176, p.141; SPL-114).</item>
    /// <item>rules/sla-ends-concentration-ui (step 15 review): the same for Ui wizards given the fixture's abilities, through
    /// the spell menu's block: each PC is warned once, the image ends with no roll and the held charge dissipates.</item>
    /// <item>rules/sla-provokes-ui (step 15 review): a threatened Ui gnome uses ghost sound, cancels at the AoO prompt and
    /// keeps its use and its standard action (CastResourceSnapshot), then uses it defensively (Concentration DC 15 + 0,
    /// PHB p.180, p.170), which spends the use whether the check succeeds or not.</item>
    /// </list>
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> SpellLikeStep15()
        {
            yield return S("sla-gnome-ui", SlaGnomeUi);
            yield return S("sla-silenced-casts", SlaSilencedCasts);
            yield return S("sla-not-counterspelled", SlaNotCounterspelled);
            yield return S("sla-uses-per-day", SlaUsesPerDay);
            yield return S("sla-ends-concentration-npc", SlaEndsConcentrationNpc);
            yield return S("sla-ends-concentration-ui", SlaEndsConcentrationUi);
            yield return S("sla-provokes-ui", SlaProvokesUi);
        }

        private static ScenarioBuilder SlaRules(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "cast-pipeline", "spell-like")
                .Covers("batch 16 step 15", "PC_NPC_PARITY", "MM p.315", "PHB p.180");

        /// <summary>A Gnome fighter 3 (STR 12, DEX 12, CON 14, CHA <paramref name="cha"/>); its race grants its spell-like abilities at Init.</summary>
        private static CharacterStats GnomeFighter(string name, int cha)
        {
            var s = new CharacterStats(
                name: name, level: 3, characterClass: "Fighter",
                str: 12, dex: 12, con: 14, wis: 10, intelligence: 10, cha: cha,
                bab: 3, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 4, atkRange: 1, baseHitDieHP: 30, raceName: "Gnome");
            s.CharacterAlignment = Alignment.TrueNeutral;
            s.EnsureMulticlassDataInitialized();
            return s;
        }

        /// <summary>The scenarios' NPC fixture: magic missile 1/day and ray of frost at will, caster level = Hit Dice (MM p.315).</summary>
        private static void GrantFixtureSla(CharacterController c)
        {
            SpellLikeAbilityRules.GrantAll(c.Stats, new List<SpellLikeAbility>
            {
                new SpellLikeAbility { SpellId = SpellNames.MAGIC_MISSILE, UsesPerDay = 1 },
                new SpellLikeAbility { SpellId = SpellNames.RAY_OF_FROST, UsesPerDay = 0 }
            }, "scenario");
        }

        private static string Uses(CharacterController c, string spellId)
        {
            SpellLikeAbilityState st = SpellLikeAbilityRules.StateOf(c);
            return st != null ? SpellLikeAbilityRules.DescribeUses(c, st.Get(spellId)) : "none";
        }

        private static Func<TraceView, ExpectResult> LogCount(string fragment, int count)
            => Expect.Count("log", e => (e.Str("text") ?? "").Contains(fragment), count, count);

        // -- rules/sla-gnome-ui --

        private static ScenarioDef SlaGnomeUi()
        {
            return SlaRules("rules/sla-gnome-ui", "A Ui gnome fighter uses ghost sound from the spell menu once a day at DC 11, caster level 1 (PHB p.17)")
                .Covers("PHB p.17", "SPL-319")
                .MaxRounds(2)
                .Pc("gnome", ActorSource.Stats(() => GnomeFighter("Sla Gnome", 12)), 5, 10, Control.Ui)
                .Pc("dull", ActorSource.Stats(() => GnomeFighter("Sla Dull Gnome", 8)), 5, 13, Control.Ui)
                .Npc("gob", "goblin", 12, 10, Control.Idle)
                .Tweak("gob", Sturdy)
                .Initiative("gnome", "dull", "gob")
                .Turn("gnome", 1,
                    Step.Assert("before", ctx =>
                    {
                        CharacterController g = ctx.Get("gnome");
                        Fact(ctx, "spellcasting", g.Stats.IsSpellcaster);
                        Fact(ctx, "listed", SpellLikeAbilityRules.Listed(g).Count);
                        SpellData built = SpellLikeAbilityRules.BuildSpell(g, SpellNames.GHOST_SOUND);
                        Fact(ctx, "dc", built != null ? built.SaveDC : 0);
                        Fact(ctx, "cl", CasterLevelRules.For(SpellCastRequest.ForUiSpellLike(g, SpellNames.GHOST_SOUND)));
                        Fact(ctx, "uses.before", Uses(g, SpellNames.GHOST_SOUND));
                        return true;
                    }),
                    Step.CastSpellLike(SpellNames.GHOST_SOUND, "gnome"),
                    Step.Assert("after", ctx =>
                    {
                        CharacterController g = ctx.Get("gnome");
                        Fact(ctx, "uses.after", Uses(g, SpellNames.GHOST_SOUND));
                        Fact(ctx, "refusal.after", SpellLikeAbilityRules.Refusal(g, SpellNames.GHOST_SOUND) ?? "none");
                        Fact(ctx, "others.usable", SpellLikeAbilityRules.HasUsable(g));
                        Fact(ctx, "actions.after", Actions(g));
                        return true;
                    }))
                .Turn("dull", 1,
                    Step.Assert("dull", ctx =>
                    {
                        CharacterController d = ctx.Get("dull");
                        Fact(ctx, "dull.granted", d.Stats.SpellLikeAbilities.Count);
                        Fact(ctx, "dull.any", SpellLikeAbilityRules.HasAny(d));
                        Fact(ctx, "dull.listed", SpellLikeAbilityRules.Listed(d).Count);
                        Fact(ctx, "dull.cast.entry", ActionCatalog.Get(ActionIds.CastSpell).Availability(d));
                        return true;
                    }),
                    Step.EndTurn())
                .Turn("gnome", 2,
                    Step.CastSpellLike(SpellNames.GHOST_SOUND, "gnome"),
                    Step.Assert("second", ctx =>
                    {
                        Fact(ctx, "actions.r2", Actions(ctx.Get("gnome")));
                        return true;
                    }))
                .Expect("The gnome fighter has no casting class and is offered its three abilities (PHB p.17)",
                    FactsAre(("spellcasting", false), ("listed", 3)))
                .Expect("Ghost sound's DC is 10 + 0 + Cha 12's 1 = 11; caster level 1 (PHB p.17, MM p.315)", FactsAre(("dc", 11), ("cl", 1)))
                .Expect("The use spends the 1/day and the standard action; the other two stay usable",
                    FactsAre(("uses.before", "1/1 today"), ("uses.after", "0/1 today"), ("refusal.after", SpellLikeAbilityRules.RefusalNoUsesLeft),
                        ("others.usable", true), ("actions.after", "-m-")))
                .Expect("Ghost sound is cast once in the two rounds: the second use is refused", CastEvents("gnome", SpellNames.GHOST_SOUND, 1))
                .Expect("The refused second use costs no action", FactIs("actions.r2", "smf"))
                .Expect("The refusal is logged once", LogCount("has no use of Ghost Sound left today", 1))
                .Expect("A Charisma 8 gnome is granted the list but may use none, and has no cast entry (PHB p.17: Charisma 10)",
                    FactsAre(("dull.granted", 3), ("dull.any", false), ("dull.listed", 0), ("dull.cast.entry", false)))
                .Build();
        }

        // -- rules/sla-silenced-casts --

        private static ScenarioDef SlaSilencedCasts()
        {
            return SlaRules("rules/sla-silenced-casts", "Silenced and deafened, a Ui gnome and a Scripted goblin still use their spell-like abilities (PHB p.180)")
                .Covers("PHB p.279", "PHB p.307", "SPL-092", "SPL-150")
                .MaxRounds(1)
                .Pc("gnome", ActorSource.Stats(() => GnomeFighter("Sla Silent Gnome", 12)), 5, 10, Control.Ui)
                .Pc("hero", ActorSource.Stats(() => Wizard("Sla Target", 3)), 5, 16, Control.Idle)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Sla Silent Wizard", 5)), 3, 16, Control.Scripted)
                .Npc("gob", "goblin", 9, 16, Control.Scripted)
                .StartCondition("gnome", CombatConditionType.Deafened, 10)
                .StartCondition("gob", CombatConditionType.Deafened, 10)
                .Tweak("gnome", Silence)
                .Tweak("gob", c => { GrantFixtureSla(c); Silence(c); Sturdy(c); })
                .Tweak("wizard", c => { Prepare(c, 1, SpellNames.MAGIC_MISSILE); Silence(c); })
                .Tweak("hero", Sturdy)
                .Initiative("gnome", "gob", "wizard", "hero")
                .Force(4, 4, null, -1)
                .Turn("gnome", 1, Step.CastSpellLike(SpellNames.GHOST_SOUND, "gnome"))
                .Turn("gob", 1,
                    Step.Assert("record", ctx => { RecordHp(ctx, "hero"); return true; }),
                    Step.CastSpellLike(SpellNames.MAGIC_MISSILE, "hero"),
                    Step.Assert("after", ctx =>
                    {
                        FactHpLost(ctx, "gob", "hero");
                        Fact(ctx, "gob.uses", Uses(ctx.Get("gob"), SpellNames.MAGIC_MISSILE));
                        return true;
                    }))
                .Turn("wizard", 1,
                    Step.Assert("record", ctx => { RecordSlots(ctx, "wizard"); return true; }),
                    Step.Cast(SpellNames.MAGIC_MISSILE, "gob"),
                    Step.Assert("after", ctx => { FactSlotsSpent(ctx, "wizard.spent", "wizard"); return true; }))
                .Expect("The silenced, deafened gnome uses ghost sound (no verbal component; PHB p.180, MM p.315)",
                    CastEvents("gnome", SpellNames.GHOST_SOUND, 1))
                .Expect("The silenced, deafened goblin's magic missile lands: one missile at caster level 1, 4 + 1 = 5",
                    Expect.All(CastEvents("gob", SpellNames.MAGIC_MISSILE, 1), FactsAre(("gob.lost.hero", 5), ("gob.uses", "0/1 today"))))
                .Expect("No deafened failure roll for a spell-like use (PHB p.307 is for verbal components)", LogCount("Deafened spell check", 0))
                .Expect("The silenced wizard's prepared magic missile is refused and spends nothing (PHB p.279)",
                    Expect.All(CastEvents("wizard", SpellNames.MAGIC_MISSILE, 0), FactIs("wizard.spent", "none")))
                .Build();
        }

        // -- rules/sla-not-counterspelled --

        private static ScenarioDef SlaNotCounterspelled()
        {
            return SlaRules("rules/sla-not-counterspelled", "A readied counterspell does not trigger on a spell-like ability, only on the spell (PHB p.180)")
                .Covers("PHB p.170", "SPL-319")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Wizard("Sla Counterspeller", 5)), 5, 10, Control.Ui)
                .Npc("mage", "neutral_mage_test", 10, 10, Control.Scripted)
                .Tweak("hero", c => { AddWizardSlot(c, 1, SpellNames.MAGIC_MISSILE); Sturdy(c); })
                .Tweak("mage", c => { GrantFixtureSla(c); AddWizardSlot(c, 1, SpellNames.MAGIC_MISSILE); Sturdy(c); })
                .Initiative("hero", "mage")
                .Force(4, 4, null, -1)
                .Turn("hero", 1,
                    Step.Assert("ready", ctx => { Fact(ctx, "r1.ready", ctx.Get("hero").ReadyCounterspell(null, 1)); return true; }),
                    Step.EndTurn())
                .Turn("mage", 1,
                    Step.Assert("record", ctx => { RecordHp(ctx, "hero"); RecordSlots(ctx, "mage"); return true; }),
                    Step.CastSpellLike(SpellNames.MAGIC_MISSILE, "hero"),
                    Step.Assert("after", ctx =>
                    {
                        FactHpLost(ctx, "sla", "hero");
                        FactSlotsSpent(ctx, "sla.spent", "mage");
                        Fact(ctx, "sla.still.readied", ctx.Get("hero").HasReadiedCounterspell);
                        return true;
                    }))
                .Turn("hero", 2,
                    Step.Assert("ready again", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "r2.ready", h.HasReadiedCounterspell || h.ReadyCounterspell(null, 2));
                        return true;
                    }),
                    Step.EndTurn())
                .Turn("mage", 2, Step.Cast(SpellNames.MAGIC_MISSILE, "hero"))
                .Expect("The counterspell is readied in both rounds", FactsAre(("r1.ready", true), ("r2.ready", true)))
                .Expect("The spell-like magic missile lands (caster level 3 from 3 HD: two missiles of 5) and spends no slot (MM p.315)",
                    Expect.All(CastEvents("mage", SpellNames.MAGIC_MISSILE, 2), FactsAre(("sla.lost.hero", 10), ("sla.spent", "none"))))
                .Expect("It does not trigger the readied counterspell (PHB p.180), which is still readied",
                    FactIs("sla.still.readied", true))
                .Expect("Only the prepared spell in round 2 triggers it: one trigger line", LogCount("readied counterspell triggers", 1))
                .Build();
        }

        // -- rules/sla-uses-per-day --

        private static ScenarioDef SlaUsesPerDay()
        {
            return SlaRules("rules/sla-uses-per-day", "A Scripted goblin's 1/day magic missile is refused the second time; its at-will ray of frost is not (MM p.315)")
                .MaxRounds(3)
                .Pc("hero", ActorSource.Stats(() => Wizard("Sla Uses Target", 3)), 5, 10, Control.Idle)
                .Npc("gob", "goblin", 9, 10, Control.Scripted)
                .Tweak("gob", c => { GrantFixtureSla(c); Sturdy(c); })
                .Tweak("hero", Sturdy)
                .Initiative("gob", "hero")
                .Turn("gob", 1,
                    Step.CastSpellLike(SpellNames.MAGIC_MISSILE, "hero"),
                    Step.Assert("r1", ctx => { Fact(ctx, "r1.mm", Uses(ctx.Get("gob"), SpellNames.MAGIC_MISSILE)); return true; }))
                .Turn("gob", 2,
                    Step.CastSpellLike(SpellNames.MAGIC_MISSILE, "hero"),
                    Step.Assert("r2 refused", ctx => { Fact(ctx, "r2.actions", Actions(ctx.Get("gob"))); return true; }),
                    Step.CastSpellLike(SpellNames.RAY_OF_FROST, "hero"))
                .Turn("gob", 3,
                    Step.CastSpellLike(SpellNames.RAY_OF_FROST, "hero"),
                    Step.Assert("r3", ctx => { Fact(ctx, "r3.ray", Uses(ctx.Get("gob"), SpellNames.RAY_OF_FROST)); return true; }))
                .Expect("The 1/day magic missile is used once (MM p.315)",
                    Expect.All(CastEvents("gob", SpellNames.MAGIC_MISSILE, 1), FactIs("r1.mm", "0/1 today")))
                .Expect("The second use is refused and keeps the standard action",
                    Expect.All(Expect.StepStatus("gob", 2, "CastSpellLike(" + SpellNames.MAGIC_MISSILE, 0, "refused"), FactIs("r2.actions", "smf")))
                .Expect("The at-will ray of frost is used in rounds 2 and 3", Expect.All(CastEvents("gob", SpellNames.RAY_OF_FROST, 2), FactIs("r3.ray", "at will")))
                .Build();
        }

        // -- rules/sla-ends-concentration-npc --

        private static ScenarioDef SlaEndsConcentrationNpc()
        {
            return SlaRules("rules/sla-ends-concentration-npc", "A Scripted mage's spell-like use ends its Silent Image and dissipates a held charge (PHB p.176, p.141; SPL-114)")
                .Covers("SPL-114", "PHB p.176", "PHB p.141", "decision D1")
                .MaxRounds(3)
                .Pc("hero", ActorSource.Stats(() => Wizard("Sla Concentration Target", 3)), 5, 10, Control.Idle)
                .Npc("mage", "neutral_mage_test", 12, 10, Control.Scripted)
                .Npc("holder", "neutral_mage_test", 12, 14, Control.Scripted)
                .Tweak("mage", c => { AddWizardSlot(c, 1, SpellNames.SILENT_IMAGE); GrantFixtureSla(c); Sturdy(c); })
                .Tweak("holder", c => { AddWizardSlot(c, 1, SpellNames.SHOCKING_GRASP); GrantFixtureSla(c); Sturdy(c); })
                .Tweak("hero", Sturdy)
                .Initiative("mage", "holder", "hero")
                .Turn("mage", 1,
                    Step.Cast(SpellNames.SILENT_IMAGE, "mage"),
                    FactConcentration("r1", "mage", SpellNames.SILENT_IMAGE))
                .Turn("holder", 1,
                    Step.CastHeld(SpellNames.SHOCKING_GRASP),
                    Step.Assert("held", ctx => { Fact(ctx, "held.r1", ctx.Get("holder").Spellcasting.HasHeldTouchCharge); return true; }))
                .Turn("mage", 2,
                    Step.MaintainConcentration(),
                    FactConcentration("r2", "mage", SpellNames.SILENT_IMAGE))
                .Turn("holder", 2,
                    Step.Assert("still held", ctx => { Fact(ctx, "held.r2", ctx.Get("holder").Spellcasting.HasHeldTouchCharge); return true; }),
                    Step.CastSpellLike(SpellNames.MAGIC_MISSILE, "hero"),
                    Step.Assert("after", ctx => { Fact(ctx, "held.after", ctx.Get("holder").Spellcasting.HasHeldTouchCharge); return true; }))
                .Turn("mage", 3,
                    FactConcentration("r3.start", "mage", SpellNames.SILENT_IMAGE),
                    Step.CastSpellLike(SpellNames.MAGIC_MISSILE, "hero"),
                    FactConcentration("r3", "mage", SpellNames.SILENT_IMAGE))
                .Expect("The mage concentrates on its image through round 2", FactsAre(("r1.concentrating", true), ("r2.concentrating", true), ("r3.start.concentrating", true)))
                .Expect("The spell-like magic missile is used by both", Expect.All(CastEvents("mage", SpellNames.MAGIC_MISSILE, 1), CastEvents("holder", SpellNames.MAGIC_MISSILE, 1)))
                .Expect("Using it ends the concentration and the image (PHB p.176: an SLA functions like a spell; SPL-114)",
                    FactsAre(("r3.concentrating", false), ("r3.effect", false)))
                .Expect("No Concentration check is rolled for the image (D1)", Expect.Count("log", SilentImageCheckLine, 0, 0))
                .Expect("The held Shocking Grasp charge dissipates when the holder uses the ability (PHB p.141; SPL-114)",
                    FactsAre(("held.r1", true), ("held.r2", true), ("held.after", false)))
                .Build();
        }

        // -- rules/sla-ends-concentration-ui (step 15 review) --

        private static ScenarioDef SlaEndsConcentrationUi()
        {
            return SlaRules("rules/sla-ends-concentration-ui", "A Ui wizard's spell-like use ends its Silent Image and another's dissipates a held charge (PHB p.176, p.141; SPL-114)")
                .Covers("SPL-114", "PHB p.176", "PHB p.141", "decision D1", "PC_NPC_PARITY")
                .MaxRounds(3)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Sla Ui Image Wizard", 3)), 5, 10, Control.Ui)
                .Pc("holder", ActorSource.Stats(() => Wizard("Sla Ui Holder", 5)), 5, 13, Control.Ui)
                .Npc("gob", "goblin", 12, 10, Control.Idle)
                .Tweak("wizard", c => { AddWizardSlot(c, 1, SpellNames.SILENT_IMAGE); GrantFixtureSla(c); Sturdy(c); })
                .Tweak("holder", c => { Prepare(c, 1, SpellNames.SHOCKING_GRASP); GrantFixtureSla(c); Sturdy(c); })
                .Tweak("gob", Sturdy)
                .Initiative("wizard", "holder", "gob")
                .Turn("wizard", 1,
                    Step.Cast(SpellNames.SILENT_IMAGE, "wizard"),
                    FactConcentration("r1", "wizard", SpellNames.SILENT_IMAGE))
                .Turn("holder", 1,
                    Step.CastHeld(SpellNames.SHOCKING_GRASP),
                    Step.Assert("held", ctx => { Fact(ctx, "held.r1", ctx.Get("holder").Spellcasting.HasHeldTouchCharge); return true; }))
                .Turn("wizard", 2,
                    Step.MaintainConcentration(),
                    FactConcentration("r2", "wizard", SpellNames.SILENT_IMAGE))
                .Turn("holder", 2,
                    Step.Assert("still held", ctx => { Fact(ctx, "held.r2", ctx.Get("holder").Spellcasting.HasHeldTouchCharge); return true; }),
                    Step.CastSpellLike(SpellNames.MAGIC_MISSILE, "gob"),
                    Step.Assert("after", ctx => { Fact(ctx, "held.after", ctx.Get("holder").Spellcasting.HasHeldTouchCharge); return true; }))
                .Turn("wizard", 3,
                    FactConcentration("r3.start", "wizard", SpellNames.SILENT_IMAGE),
                    Step.CastSpellLike(SpellNames.MAGIC_MISSILE, "gob"),
                    FactConcentration("r3", "wizard", SpellNames.SILENT_IMAGE))
                .Expect("The wizard concentrates on its image through round 2", FactsAre(("r1.concentrating", true), ("r2.concentrating", true), ("r3.start.concentrating", true)))
                .Expect("Both Ui wizards use the spell-like magic missile from the menu",
                    Expect.All(CastEvents("wizard", SpellNames.MAGIC_MISSILE, 1), CastEvents("holder", SpellNames.MAGIC_MISSILE, 1)))
                .Expect("Using it ends the concentration and the image (PHB p.176; SPL-114)", FactsAre(("r3.concentrating", false), ("r3.effect", false)))
                .Expect("No Concentration check is rolled for the image (D1)", Expect.Count("log", SilentImageCheckLine, 0, 0))
                .Expect("The PC is warned once that the use ends its concentration", LogCount("Casting Magic Missile ends Sla Ui Image Wizard's concentration", 1))
                .Expect("The held Shocking Grasp charge dissipates when the holder uses the ability (PHB p.141; SPL-114)",
                    FactsAre(("held.r1", true), ("held.r2", true), ("held.after", false)))
                .Expect("The holder is warned once that the use dissipates its charge", LogCount("Casting Magic Missile dissipates Sla Ui Holder's held Shocking Grasp charge", 1))
                .Build();
        }

        // -- rules/sla-provokes-ui (step 15 review) --

        private static ScenarioDef SlaProvokesUi()
        {
            return SlaRules("rules/sla-provokes-ui", "A threatened Ui gnome's spell-like use provokes: cancelling refunds the use, a defensive use spends it (PHB p.180, p.170)")
                .Covers("PHB p.170", "PHB p.180", "SPL-138")
                .MaxRounds(1)
                .Pc("gnome", ActorSource.Stats(() => GnomeFighter("Sla Threatened Gnome", 12)), 5, 10, Control.Ui)
                .Npc("gob", "goblin", 6, 10, Control.Idle)
                .Tweak("gob", Sturdy)
                // The goblin acts first, so it is not flat-footed and threatens (PHB p.137).
                .Initiative("gob", "gnome")
                .Turn("gnome", 1,
                    Step.CastSpellLike(SpellNames.GHOST_SOUND, "gnome"),
                    Step.AnswerAoO(AoOAnswer.Cancel),
                    Step.Assert("cancel", ctx =>
                    {
                        CharacterController g = ctx.Get("gnome");
                        Fact(ctx, "cancel.uses", Uses(g, SpellNames.GHOST_SOUND));
                        Fact(ctx, "cancel.actions", Actions(g));
                        return true;
                    }),
                    Step.CastSpellLike(SpellNames.GHOST_SOUND, "gnome"),
                    Step.AnswerAoO(AoOAnswer.Defensive),
                    Step.Assert("defensive", ctx =>
                    {
                        Fact(ctx, "defensive.uses", Uses(ctx.Get("gnome"), SpellNames.GHOST_SOUND));
                        return true;
                    }))
                .Expect("The gnome answered Cancel, then Cast Defensively, at the AoO prompt", Expect.All(
                    Expect.StepStatus("gnome", 1, "AnswerAoO", 0, "done"),
                    Expect.StepStatus("gnome", 1, "AnswerAoO", 1, "done")))
                .Expect("Cancelling gives the use and the standard action back (CastResourceSnapshot)",
                    FactsAre(("cancel.uses", "1/1 today"), ("cancel.actions", "smf")))
                .Expect("The defensive use spends the 1/day, whether its check succeeds or not (PHB p.170)", FactIs("defensive.uses", "0/1 today"))
                .Expect("One threatened use, cast defensively", v =>
                {
                    List<TraceEvent> tc = v.Of("threatened_cast").Where(e => e.Str("by") == "gnome").ToList();
                    if (tc.Count != 1)
                        return ExpectResult.Fail("gnome has " + tc.Count + " threatened casts, expected 1", tc.Select(e => e.Seq).ToArray());
                    return tc[0].Bool("defensive") ? ExpectResult.Pass("one defensive threatened cast") : ExpectResult.Fail("the threatened cast was not defensive", tc[0].Seq);
                })
                .Expect("The defensive Concentration DC is 15 + the spell-like level 0 (PHB p.170, MM p.315)",
                    Expect.Count("log", e => (e.Str("text") ?? "").Contains("Concentration [Cast Defensively] Sla Threatened Gnome") && (e.Str("text") ?? "").Contains("vs DC 15 "), 1, 1))
                .Build();
        }
    }
}
#endif
