#if UNITY_EDITOR
using System;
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
            foreach (bool ui in new[] { true, false })
            {
                bool u = ui; // each scenario is built later
                string side = ui ? "-ui" : "-ai";
                yield return S("wand-cure-friend" + side, () => WandCureFriend(u));
                yield return S("wand-remove-disease" + side, () => WandRemoveDisease(u));
                yield return S("umd-wand-cure" + side, () => UmdWandCure(u, passes: true));
                yield return S("umd-wand-failed" + side, () => UmdWandCure(u, passes: false));
                yield return S("umd-wand-attack" + side, () => UmdAttack(u, scroll: false));
                yield return S("umd-scroll-attack" + side, () => UmdAttack(u, scroll: true));
                yield return S("sphere-wand-cure-self" + side, () => SphereWandCureSelf(u));
            }
            yield return S("npc-wand-cure-friend", NpcWandCureFriend);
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

        // ── Store wands on a friend, and items used without spellcasting (gameplay loop step 30 part 2) ──

        private static readonly string CureWandId = WandFactory.GenerateWandId(SpellNames.CURE_LIGHT_WOUNDS);
        private static readonly string DiseaseWandId = WandFactory.GenerateWandId(SpellNames.REMOVE_DISEASE);

        /// <summary>
        /// "user" (at 5,10; Ui or Scripted, the NPC's path) uses <paramref name="itemId"/> on <paramref name="target"/>: "friend", a
        /// fighter beside it, or "dummy", 20 ft. away. User and friend are 10 hit points down. Every d8 is 5, every d4 is 4, every
        /// d20 <paramref name="d20"/>. Facts: hit points lost by all three, the item, the actions left, the friend's diseases. With
        /// <paramref name="sphere"/> the user first stands in a 5-ft Resilient Sphere, and the facts "sphere.*" count whom a wand's
        /// spell may go to in the user's square and in the friend's.
        /// </summary>
        private static ScenarioBuilder AimedItem(string id, string title, bool ui, Func<CharacterStats> user, string itemId, string target, int d20, bool sphere = false)
        {
            void Record(ScenarioContext ctx, string when)
            {
                CharacterController u = ctx.Get("user");
                if (when == "before")
                    RecordHp(ctx, "user", "friend", "dummy");
                else
                    FactHpLost(ctx, "item", "user", "friend", "dummy");
                RecordItem(ctx, itemId, when, "user");
                Fact(ctx, "actions." + when, Actions(u));
                Fact(ctx, "diseases." + when, ctx.Get("friend").ActiveDiseases.Count);
            }
            Action<CharacterController> hurt = c => { Sturdy(c); c.Stats.CurrentHP -= 10; };
            var steps = new List<Step>
            {
                Step.Assert("record", ctx =>
                {
                    Record(ctx, "before");
                    if (!sphere)
                        return true;
                    CharacterController u = ctx.Get("user");
                    bool placed = AttackLegalityScenarios.PlaceSphere(u.GridPosition);
                    SpellData spell = GameManager.ResolveWandSpell(ItemDatabase.GetItem(itemId));
                    foreach (string who in new[] { "user", "friend" })
                        Fact(ctx, "sphere." + who, GameManager.Instance.GetSpellTargetsInCell(u, SquareGrid.Instance.GetCell(ctx.Get(who).GridPosition), spell).Count);
                    return placed;
                }),
                ui ? Step.UseItem(itemId, target) : Step.ActionItem(ActionIds.UseItem, itemId, target),
                Step.Assert("after", ctx => { Record(ctx, "after"); return true; }),
            };
            if (!ui)
                steps.Add(Step.EndTurn());
            return Scenario.Define("rules/" + id + (ui ? "-ui" : "-ai"), title).Tags("rules", "cast-pipeline", "item-use").Covers("DMG p.245", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("user", ActorSource.Stats(user), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("friend", ActorSource.Stats(() => RulesScenarios.Fighter("Wounded Friend", 3)), 6, 10, Control.Idle)
                .Npc("dummy", "target_dummy", 9, 10, Control.Idle)
                .Tweak("user", c =>
                {
                    EmptyPack(c);
                    GiveItem(c, itemId);
                    hurt(c);
                    if (c.Spellcasting == null)
                        c.Stats.Skills["Use Magic Device"] = new Skill("Use Magic Device", AbilityType.CHA, isClassSkill: true) { Ranks = 8 };
                })
                .Tweak("friend", hurt)
                .Tweak("dummy", Sturdy)
                .Initiative("user", "friend", "dummy")
                .Force(20, d20, null, -1).Force(8, 5, null, -1).Force(4, 4, null, -1)
                .Turn("user", 1, steps.ToArray());
        }

        /// <summary>Readies one slot of <paramref name="level"/> again, with <paramref name="spellId"/> in it.</summary>
        private static void FreeOneSlot(CharacterController c, int level, string spellId)
        {
            SpellSlot slot = c.Spellcasting.SpellSlots.First(s => s != null && s.Level == level);
            slot.PreparedSpell = SpellDatabase.GetSpell(spellId).Clone();
            slot.IsUsed = false;
            c.Spellcasting.SyncPreparedSpellsFromSlots();
        }

        private static Func<TraceView, ExpectResult> OneChargeSpent => FactsAre(("charges.before", "50/50"), ("charges.after", "49/49"));

        /// <summary>ITM-442: the store's wand of cure light wounds heals the friend it is pointed at, 1d8+1 = 6, not its user.</summary>
        private static ScenarioDef WandCureFriend(bool ui)
            => AimedItem("wand-cure-friend", "A cleric cures a friend with a store wand (ITM-442; DMG p.245, PHB p.215)", ui, () => Cleric("Wand Cleric", 5), CureWandId, "friend", 10)
                .Covers("ITM-442", "PHB p.215")
                .Expect("The friend is healed 1d8+1 = 6 at the wand's caster level 1, the cleric nothing", FactsAre(("item.lost.friend", -6), ("item.lost.user", 0)))
                .Expect("It is one casting of the wand's spell", CastEvents("user", SpellNames.CURE_LIGHT_WOUNDS, 1))
                .Expect("One charge is spent in both charge fields (ITM-034), and no slot", Expect.All(OneChargeSpent, FactsEqual("slots.before", "slots.after")))
                .Expect("The move (the draw, PHB p.142) and standard (the activation, DMG p.213) actions are spent", FactIs("actions.after", "---"))
                .Build();

        /// <summary>
        /// ITM-445: the store's wand of remove disease did nothing, for its spell heals no hit points. By the book an ordinary disease
        /// is simply cured (PHB p.271). The caster level check here is the game's own (SPL-264): d20 10 + the wand's caster level 5
        /// meets the DC of 15, where the cleric's own level 3 would not.
        /// </summary>
        private static ScenarioDef WandRemoveDisease(bool ui)
            => AimedItem("wand-remove-disease", "A cleric ends a friend's disease with a store wand (ITM-445; PHB p.271, DMG p.245)", ui, () => Cleric("Wand Cleric", 3), DiseaseWandId, "friend", 10)
                .Covers("ITM-445", "SPL-264", "PHB p.271")
                .Tweak("friend", c =>
                {
                    Sturdy(c);
                    c.ActiveDiseases.Add(new ActiveDisease(new DiseaseData { Name = "Test Fever", FortitudeDC = 15, IncubationPeriod = "1d3" }));
                })
                .Expect("The friend was sick and is well", FactsAre(("diseases.before", 1), ("diseases.after", 0)))
                .Expect("One charge is spent in both charge fields", OneChargeSpent)
                .Expect("No action is left", FactIs("actions.after", "---"))
                .Build();

        /// <summary>
        /// PHB p.85-86: a rogue without spellcasting uses the cure wand by Use Magic Device, +10 against DC 20. With a 15 the wand heals
        /// her friend (ITM-541: the cast core sent her away with nothing). With a 5 the check has cost the action all the same, for it is
        /// part of the activation, and no charge is spent (ITM-442: she could try again until it worked).
        /// </summary>
        private static ScenarioDef UmdWandCure(bool ui, bool passes)
        {
            ScenarioBuilder b = AimedItem(passes ? "umd-wand-cure" : "umd-wand-failed",
                    passes ? "A rogue cures a friend with a wand by Use Magic Device (ITM-541; PHB p.85-86)" : "A failed Use Magic Device check on a cure wand costs the action (ITM-442; PHB p.86)",
                    ui, () => CombatBasicsScenarios.Rogue("Wand Rogue", 5), CureWandId, "friend", passes ? 15 : 5)
                .Covers("PHB p.85", "PHB p.86", passes ? "ITM-541" : "ITM-442");
            return b.Expect(passes ? "The friend is healed 6, the rogue nothing" : "Nobody is healed", FactsAre(("item.lost.friend", passes ? -6 : 0), ("item.lost.user", 0)))
                .Expect(passes ? "One charge is spent" : "No charge is spent", passes ? OneChargeSpent : FactsAre(("charges.before", "50/50"), ("charges.after", "50/50")))
                .Expect("The draw and the activation are spent", FactIs("actions.after", "---"))
                .Build();
        }

        /// <summary>
        /// PHB p.258: nothing passes a Resilient Sphere, but the cleric inside it can use his cure wand on himself, by the button as by
        /// the NPC's path. The spell menu refused a PC every spell but a Self one there (CMB-092). The friend outside is no target.
        /// </summary>
        private static ScenarioDef SphereWandCureSelf(bool ui)
            => AimedItem("sphere-wand-cure-self", "A cleric in a Resilient Sphere cures himself with a store wand (CMB-092, ITM-442; PHB p.258)", ui, () => Cleric("Wand Cleric", 5), CureWandId, "user", 10, sphere: true)
                .Covers("CMB-092", "ITM-442", "PHB p.258")
                .Expect("The sphere stands and the cure may go to himself, not to the friend outside", Expect.All(Expect.AssertsPass(), FactsAre(("sphere.user", 1), ("sphere.friend", 0))))
                .Expect("The cleric is healed 1d8+1 = 6, the friend nothing", FactsAre(("item.lost.user", -6), ("item.lost.friend", 0)))
                .Expect("One charge is spent in both charge fields", OneChargeSpent)
                .Expect("No action is left", FactIs("actions.after", "---"))
                .Build();

        /// <summary>ITM-541: a rogue without spellcasting fires a wand or reads a scroll of magic missile at a foe (one missile, 1d4+1 = 5).</summary>
        private static ScenarioDef UmdAttack(bool ui, bool scroll)
        {
            string id = scroll ? ScrollId : WandId;
            return AimedItem(scroll ? "umd-scroll-attack" : "umd-wand-attack", "A rogue uses a " + (scroll ? "scroll" : "wand") + " of magic missile by Use Magic Device (ITM-541; PHB p.85-86)",
                    ui, () => CombatBasicsScenarios.Rogue("Magic Rogue", 5), id, "dummy", 15)
                .Covers("ITM-541", "PHB p.85", "PHB p.86", "DMG p.238")
                .Expect("The missile strikes the dummy for 5", FactIs("item.lost.dummy", 5))
                .Expect("It is one casting", CastEvents("user", SpellNames.MAGIC_MISSILE, 1))
                .Expect(scroll ? "The scroll is used up" : "One charge is spent", scroll ? FactsAre(("count.before", 1), ("count.after", 0)) : OneChargeSpent)
                .Expect("No action is left", FactIs("actions.after", "---"))
                .Build();
        }

        /// <summary>
        /// The AI's own choice (batch 15 step 16's item candidates): a druid with one orison left, cure minor wounds, and a store wand of
        /// cure light wounds (the DMG p.117 sample druid's gear) beside an ally with 1 hit point. It takes the wand, and the ally is
        /// healed; until gameplay loop step 30 part 2 the charge went into the druid. With no cure left in its slots an AI healer takes
        /// no healing turn at all (AI-099).
        /// </summary>
        private static ScenarioDef NpcWandCureFriend()
            => ItemRules("rules/npc-wand-cure-friend", "An AI-run druid heals its ally with a store wand (ITM-442; DMG p.245)")
                .Covers("ITM-442", "DMG p.245")
                .MaxRounds(1)
                .Pc("druid", ActorSource.Stats(() => DruidScenarios.Druid("AI Wand Druid", 5)), 6, 10, Control.Ai)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Dying Ally", 3)), 7, 10, Control.Idle)
                .Npc("rec1", "target_dummy", 18, 10, Control.Scripted)
                .Npc("rec2", "target_dummy", 18, 12, Control.Scripted)
                .Tweak("druid", c => { EmptyPack(c); SpendAll(c); FreeOneSlot(c, 0, SpellNames.CURE_MINOR_WOUNDS); GiveItem(c, CureWandId); Sturdy(c); })
                .Tweak("ally", c => { Sturdy(c); c.Stats.CurrentHP = 1; })
                .Initiative("rec1", "druid", "rec2", "ally")
                .Force(8, 5, null, -1)
                .Turn("rec1", 1, Step.Assert("record", ctx => RecordItemCast(ctx, "druid", CureWandId, "before", "druid", "ally")))
                .Turn("rec2", 1, Step.Assert("after", ctx => RecordItemCast(ctx, "druid", CureWandId, "after", "druid", "ally")))
                .Expect("The ally is healed 1d8+1 = 6", FactIs("item.lost.ally", -6))
                .Expect("One charge is spent in both charge fields", OneChargeSpent)
                .Build();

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
