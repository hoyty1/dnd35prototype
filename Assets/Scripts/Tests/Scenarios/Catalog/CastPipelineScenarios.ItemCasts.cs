#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 15 step 16 (docs/designs/npc_spellcasting_batch15.md, b15-item-casts; R13; AI-009 narrowed to summon and wall
    /// items): the AI casts from scrolls and wands it carries, through the use-item entry a PC's Use Item takes, so one rule
    /// for both sides (owner, 2026-10-07). Each AI scenario has a Ui reference with the same item and the same numbers.
    /// <list type="bullet">
    /// <item>rules/npc-reads-scroll (AI) and -ui: a wizard 5 with every slot spent and one scroll of magic missile (caster
    /// level 1, DMG p.237) reads it at its one foe: a move action retrieves the stored scroll (PHB p.141, Table 8-2) and a
    /// standard action activates it (DMG p.213); one missile of 1d4+1 = 5 with every d4 a 4 (PHB p.251); the scroll is used
    /// up and no slot is spent. Before the step an AI caster with spent slots cast nothing (AI-009).</item>
    /// <item>rules/npc-wand-area (AI) and -ui: a wizard 5 with every slot spent and a wand of burning hands (caster level 1:
    /// 1d4 fire, 15-ft cone, Reflex half DC 11; PHB p.207, DMG p.245) aims the cone (the AI by its area search,
    /// AreaAimSearch; the Ui wizard by clicking the first target) and every creature in it takes 4 (failed) or 2 (saved);
    /// the wand loses one charge in both charge fields (ITM-034). Before the step the AI's item cast aimed only at one
    /// creature (RunItemCastForAI) and the use-item entry refused every area item for the AI (AI-009).</item>
    /// </list>
    /// The AI caster is mist_wizard (Wizard 5, INT 18, the Evoker profile, the RangedKiter behaviour); its pack is emptied
    /// and every slot spent, so the item is its only spell. Two of its allies (target dummies, Scripted, far off) note the
    /// facts before and after its turn.
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> ItemCasts()
        {
            yield return S("npc-reads-scroll", () => NpcReadsScroll(ui: false));
            yield return S("npc-reads-scroll-ui", () => NpcReadsScroll(ui: true));
            yield return S("npc-wand-area", () => NpcWandArea(ui: false));
            yield return S("npc-wand-area-ui", () => NpcWandArea(ui: true));
        }

        private static readonly string BurningHandsWandId = WandFactory.GenerateWandId(SpellNames.BURNING_HANDS);

        private static ScenarioBuilder ItemRules(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "cast-pipeline", "ai-items").Covers("AI-009", "R13", "batch 15 step 16", "PC_NPC_PARITY");

        /// <summary>Notes the caster's slots, the item's count (and a wand's charges in both fields), and the foes' hit points.</summary>
        private static bool RecordItemCast(ScenarioContext ctx, string caster, string itemId, string when, params string[] foes)
        {
            CharacterController c = ctx.Get(caster);
            if (c == null)
                return false;
            if (when == "before")
                RecordHp(ctx, foes);
            else
                FactHpLost(ctx, "item", foes);
            Fact(ctx, "slots." + when, Slots(c));
            Fact(ctx, "count." + when, CountItems(c, itemId));
            ItemData item = FindItem(c, itemId);
            if (item != null && item.IsWand)
                Fact(ctx, "charges." + when, item.CurrentCharges + "/" + (item.Wand != null ? item.Wand.CurrentCharges : -1));
            if (when != "before")
                Fact(ctx, "actions", Actions(c));
            return true;
        }

        /// <summary>
        /// The cells of the area an AI item cast was aimed at, read from RunItemCastForAI's line "activates Wand of Burning
        /// Hands at &lt;placement&gt;." (AreaPlacement.ToString: "cells=N"); 0 for any other line.
        /// </summary>
        private static int AreaActivationCells(string text)
        {
            if (string.IsNullOrEmpty(text) || !text.Contains("activates") || !text.Contains("Burning Hands"))
                return 0;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(text, @"cells=(\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        // ── rules/npc-reads-scroll, rules/npc-reads-scroll-ui ───────────

        private static ScenarioDef NpcReadsScroll(bool ui)
        {
            string side = ui ? "-ui" : "";
            ScenarioBuilder b = ItemRules("rules/npc-reads-scroll" + side, (ui ? "A Ui" : "An AI-run") + " wizard with every slot spent reads its scroll of magic missile at its foe (DMG p.213, p.237; AI-009)")
                .Covers("DMG p.213", "DMG p.237", "PHB p.141", "PHB p.251")
                .MaxRounds(1)
                .Force(4, 4, null, -1);
            if (ui)
            {
                b = b.Pc("mage", ActorSource.Stats(() => Wizard("Scroll Reader", 5)), 7, 10, Control.Ui)
                    .Npc("hero", "target_dummy", 12, 10, Control.Idle)
                    .Tweak("mage", c => { EmptyPack(c); SpendAll(c); GiveItem(c, ScrollId); })
                    .Tweak("hero", Sturdy)
                    .Initiative("mage", "hero")
                    .Turn("mage", 1,
                        Step.Assert("record", ctx => RecordItemCast(ctx, "mage", ScrollId, "before", "hero")),
                        Step.UseItem(ScrollId, "hero"),
                        Step.Assert("after", ctx => RecordItemCast(ctx, "mage", ScrollId, "after", "hero")));
            }
            else
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 12, 10, Control.Scripted)
                    .Npc("mage", "mist_wizard", 7, 10, Control.Ai)
                    .Npc("rec1", "target_dummy", 1, 1, Control.Scripted)
                    .Npc("rec2", "target_dummy", 2, 1, Control.Scripted)
                    .Tweak("mage", c => { EmptyPack(c); SpendAll(c); GiveItem(c, ScrollId); Sturdy(c); })
                    .Tweak("hero", Sturdy)
                    .Initiative("rec1", "mage", "rec2", "hero")
                    .Turn("rec1", 1, Step.Assert("record", ctx => RecordItemCast(ctx, "mage", ScrollId, "before", "hero")))
                    .Turn("rec2", 1, Step.Assert("after", ctx => RecordItemCast(ctx, "mage", ScrollId, "after", "hero")))
                    .Turn("hero", 1, Step.Pass());
            }
            return b
                .Expect("The scroll is read: one magic missile cast (ScenarioHooks.SpellCast)", CastEvents("mage", SpellNames.MAGIC_MISSILE, 1))
                .Expect("One missile at the scroll's caster level 1: 1d4+1 = 5 (DMG p.237; PHB p.251)", FactIs("item.lost.hero", 5))
                .Expect("The scroll is used up", FactsAre(("count.before", 1), ("count.after", 0)))
                .Expect("No prepared slot is spent (every slot was spent before)", FactsEqual("slots.before", "slots.after"))
                .Expect("A move action retrieves the scroll and a standard action reads it (PHB p.141, DMG p.213)", FactIs("actions", "---"))
                .Build();
        }

        // ── rules/npc-wand-area, rules/npc-wand-area-ui ─────────────────

        private static ScenarioDef NpcWandArea(bool ui)
        {
            string side = ui ? "-ui" : "";
            ScenarioBuilder b = ItemRules("rules/npc-wand-area" + side, (ui ? "A Ui" : "An AI-run") + " wizard aims its wand of burning hands' cone (PHB p.207, DMG p.245; AI-009)")
                .Covers("PHB p.207", "DMG p.245", "DMG p.213", "ITM-034")
                .MaxRounds(1)
                .Force(4, 4, null, -1);
            if (ui)
            {
                // The geometry of rules/cast-ui-cone-line: b1 10 ft east, b2 15 ft east-south-east, both in the cone.
                b = b.Pc("mage", ActorSource.Stats(() => Wizard("Wand Wielder", 5)), 5, 10, Control.Ui)
                    .Npc("b1", "target_dummy", 7, 10, Control.Idle)
                    .Npc("b2", "target_dummy", 8, 11, Control.Idle)
                    .Tweak("mage", c => { EmptyPack(c); SpendAll(c); GiveItem(c, BurningHandsWandId); })
                    .Tweak("b1", Fails).Tweak("b2", Saves)
                    .Initiative("mage", "b1", "b2")
                    .Turn("mage", 1,
                        Step.Assert("record", ctx => RecordItemCast(ctx, "mage", BurningHandsWandId, "before", "b1", "b2")),
                        Step.UseItem(BurningHandsWandId, "b1"),
                        Step.Assert("after", ctx => RecordItemCast(ctx, "mage", BurningHandsWandId, "after", "b1", "b2")))
                    .Expect("Burning hands at caster level 1: 1d4 = 4 failed, 2 saved (Reflex half; PHB p.207)", FactsAre(("item.lost.b1", 4), ("item.lost.b2", 2)));
            }
            else
            {
                string[] heroes = { "h1", "h2", "h3", "h4" };
                b = b.Pc("h1", ActorSource.Stats(() => RulesScenarios.Fighter("Hero One", 3)), 9, 10, Control.Scripted)
                    .Pc("h2", ActorSource.Stats(() => RulesScenarios.Fighter("Hero Two", 3)), 10, 10, Control.Scripted)
                    .Pc("h3", ActorSource.Stats(() => RulesScenarios.Fighter("Hero Three", 3)), 9, 11, Control.Scripted)
                    .Pc("h4", ActorSource.Stats(() => RulesScenarios.Fighter("Hero Four", 3)), 10, 11, Control.Scripted)
                    .Npc("mage", "mist_wizard", 7, 10, Control.Ai)
                    .Npc("rec1", "target_dummy", 1, 1, Control.Scripted)
                    .Npc("rec2", "target_dummy", 2, 1, Control.Scripted)
                    .Tweak("mage", c => { EmptyPack(c); SpendAll(c); GiveItem(c, BurningHandsWandId); Sturdy(c); })
                    .Tweak("h1", Fails).Tweak("h2", Fails).Tweak("h3", Fails).Tweak("h4", Fails)
                    .Initiative("rec1", "mage", "rec2", "h1", "h2", "h3", "h4")
                    .Turn("rec1", 1, Step.Assert("record", ctx => RecordItemCast(ctx, "mage", BurningHandsWandId, "before", heroes)))
                    .Turn("rec2", 1, Step.Assert("after", ctx => RecordItemCast(ctx, "mage", BurningHandsWandId, "after", heroes)))
                    .Turn("h1", 1, Step.Pass()).Turn("h2", 1, Step.Pass()).Turn("h3", 1, Step.Pass()).Turn("h4", 1, Step.Pass())
                    .Expect("The AI's cone catches at least two heroes, each failing its save for 1d4 = 4, no other damage (PHB p.207)", v =>
                    {
                        var lost = heroes.Select(h => FactOf(v, "item.lost." + h)).ToList();
                        if (lost.Any(l => l == null))
                            return ExpectResult.Inconclusive("the record steps did not run");
                        string detail = string.Join(", ", heroes.Select((h, i) => h + " " + lost[i]));
                        int hit = lost.Count(l => l == "4");
                        bool clean = lost.All(l => l == "4" || l == "0");
                        return hit >= 2 && clean ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                    })
                    .Expect("The wand is aimed as an area (RunItemCastForAI's area request: the log names a placement of more than one square), not at one creature",
                        Expect.Count("log", e => AreaActivationCells(e.Str("text")) > 1, 1, 1));
            }
            return b
                .Expect("The wand's cone is cast once (ScenarioHooks.SpellCast)", CastEvents("mage", SpellNames.BURNING_HANDS, 1))
                .Expect("The wand loses one charge in both charge fields (ITM-034)", FactsAre(("charges.before", "50/50"), ("charges.after", "49/49")))
                .Expect("No prepared slot is spent", FactsEqual("slots.before", "slots.after"))
                .Expect("The move (the draw, PHB p.142) and standard (the activation, DMG p.213) actions are spent", FactIs("actions", "---"))
                .Build();
        }
    }
}
#endif
