#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 15 step 15 (b15-potions; DC4, R13, Q6 default; AI-009 narrowed; docs/designs/npc_spellcasting_batch15.md): the
    /// AI's healing potions through the catalog's use-item entry (AiConsumableChooser, GameManager.TryNPCUseConsumableTurnForAI,
    /// UseItemActionExecutor), and the incorporeal bar of the shared item gate (GameManager.ItemManipulationConditionRefusal).
    /// <para>rules/npc-drinks-potion: two AI goblins far from any foe, each with one potion of cure light wounds; the one at
    /// 40% of its maximum hit points drinks (DC4: at or below 40%, no castable self-heal, the healing net of the attacks of
    /// opportunity above the best attack this turn), the one a point above it does not.</para>
    /// <para>rules/npc-administers-potion: an AI goblin beside an unconscious goblin ally retrieves its potion (a move
    /// action) and administers it the next round (a full-round action; DMG p.229).</para>
    /// <para>rules/npc-caster-potion-over-weak-spell (batch 15 follow-up, AI-101): an AI wizard in danger whose only spell
    /// (Ray of Frost) is worth less than its potion of cure light wounds drinks it; the drink is weighed against the best
    /// castable spell's outcome terms, not its preference terms.</para>
    /// <para>rules/incorporeal-cannot-drink-ui and -ai: an incorporeal creature cannot drink a potion (DMG p.229: it must
    /// swallow; DMG p.295: it cannot manipulate objects); the PC's Use Item is refused and the AI chooses no drink.</para>
    /// </summary>
    public static class PotionScenarios
    {
        private const string FactPrefix = "pot ";
        private const string PotionId = "potion_cure_light_wounds";

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return ScenarioCatalog.Safe("PotionScenarios rules/npc-drinks-potion", NpcDrinksPotion);
            yield return ScenarioCatalog.Safe("PotionScenarios rules/npc-administers-potion", NpcAdministersPotion);
            yield return ScenarioCatalog.Safe("PotionScenarios rules/npc-caster-potion-over-weak-spell", NpcCasterPotionOverWeakSpell);
            yield return ScenarioCatalog.Safe("PotionScenarios rules/incorporeal-cannot-drink-ui", IncorporealCannotDrinkUi);
            yield return ScenarioCatalog.Safe("PotionScenarios rules/incorporeal-cannot-drink-ai", IncorporealCannotDrinkAi);
        }

        private static ScenarioBuilder Rules(string id, string title)
            => Scenario.Define(id, title).Tags("rules", "potion").Covers("batch 15 step 15", "PC_NPC_PARITY");

        /// <summary>
        /// Two AI goblins at (14,10) and (14,14), each with only a potion of cure light wounds (1d8+1, the d8 forced to 8):
        /// "low" at 40% of its maximum hit points (rounded down), "high" one point above it. A sturdy Scripted wizard at
        /// (2,10) is out of their move and reach, so no attack is given up and no foe threatens. "low" retrieves the potion
        /// (a move action) and drinks it (a standard action), back to full; "high" keeps its potion and hit points.
        /// </summary>
        private static ScenarioDef NpcDrinksPotion()
        {
            return Rules("rules/npc-drinks-potion", "An AI goblin at 40% hit points drinks its potion; one a point above it does not (DC4; DMG p.229)")
                .Covers("DC4", "Q6", "AI-009", "DMG p.229", "PHB p.141")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard("Far Wizard", 5)), 2, 10, Control.Scripted)
                .Npc("low", "goblin", 14, 10, Control.Ai)
                .Npc("high", "goblin", 14, 14, Control.Ai)
                .Tweak("hero", Sturdy)
                .Tweak("low", c => { EmptyPack(c); GivePotion(c); SetHp(c, Math.Max(1, c.Stats.TotalMaxHP * 2 / 5)); })
                .Tweak("high", c => { EmptyPack(c); GivePotion(c); SetHp(c, c.Stats.TotalMaxHP * 2 / 5 + 1); })
                .Initiative("low", "high", "hero")
                .Force(8, 8, null, -1)
                .Turn("hero", 1,
                    Step.Assert("after the goblins' turns", ctx =>
                    {
                        CharacterController low = ctx.Get("low"), high = ctx.Get("high");
                        Fact(ctx, "low.count", CountPotions(low));
                        Fact(ctx, "low.full", low.Stats.CurrentHP == low.Stats.TotalMaxHP);
                        Fact(ctx, "low.held", low.RetrievedItem != null);
                        Fact(ctx, "high.count", CountPotions(high));
                        Fact(ctx, "high.hp.unchanged", high.Stats.CurrentHP == high.Stats.TotalMaxHP * 2 / 5 + 1);
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The record step ran", Expect.AssertsPass())
                .Expect("The goblin at 40% drinks its potion and is healed to full (1d8+1 = 9, DMG p.229)",
                    FactsAre(("low.count", 0), ("low.full", true), ("low.held", false)))
                .Expect("The goblin a point above 40% keeps its potion and its hit points (DC4)",
                    FactsAre(("high.count", 1), ("high.hp.unchanged", true)))
                .Build();
        }

        /// <summary>
        /// An AI goblin "gob" at (14,10) with only a potion of cure light wounds (1d8+1, the d8 forced to 8), beside a goblin
        /// ally "down" at (15,10) at -3 hit points (every stabilization roll forced to 5, so it stabilizes and stays at -3).
        /// Their foe is a sturdy Scripted wizard at (2,10), out of the goblin's move and reach, so nothing threatens it: a
        /// foe that threatens prices the use's attack of opportunity (AiBlend.AoOCost), and a goblin that avoids attacks of
        /// opportunity (the Forbid price) gives no potion while threatened. Round 1: "gob" retrieves the potion (the move
        /// action of the use-item entry's administer; no full-round action is left) and keeps it in hand. Round 2: it
        /// administers it (a full-round action): "down" heals 9 (from -3, so to its maximum of 5 hit points), and the potion is used.
        /// </summary>
        private static ScenarioDef NpcAdministersPotion()
        {
            return Rules("rules/npc-administers-potion", "An AI goblin retrieves its potion, then administers it to an unconscious ally beside it (DMG p.229; DC4)")
                .Covers("DC4", "AI-009", "DMG p.229", "PHB p.141")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Wizard("Far Wizard", 5)), 2, 10, Control.Scripted)
                .Npc("gob", "goblin", 14, 10, Control.Ai)
                .Npc("down", "goblin", 15, 10, Control.Idle)
                .Tweak("hero", Sturdy)
                .Tweak("gob", c => { EmptyPack(c); GivePotion(c); Sturdy(c); })
                .Tweak("down", c => { EmptyPack(c); SetHp(c, -3); })
                .Force(8, 8, null, -1)
                .Force(100, 5, CharacterController.StabilizationCheckContext, -1)
                .Initiative("gob", "down", "hero")
                .Turn("hero", 1,
                    Step.Assert("round 1", ctx =>
                    {
                        CharacterController gob = ctx.Get("gob");
                        Fact(ctx, "r1.held", gob.RetrievedItem != null);
                        Fact(ctx, "r1.count", CountPotions(gob));
                        Fact(ctx, "r1.down.hp", ctx.Get("down").Stats.CurrentHP);
                        return true;
                    }),
                    Step.EndTurn())
                .Turn("hero", 2,
                    Step.Assert("round 2", ctx =>
                    {
                        CharacterController gob = ctx.Get("gob");
                        Fact(ctx, "r2.held", gob.RetrievedItem != null);
                        Fact(ctx, "r2.count", CountPotions(gob));
                        CharacterController down = ctx.Get("down");
                        Fact(ctx, "r2.down.full", down.Stats.CurrentHP == Math.Min(down.Stats.TotalMaxHP, -3 + 9));
                        Fact(ctx, "r2.down.conscious", !down.IsUnconscious);
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The record steps ran", Expect.AssertsPass())
                .Expect("Round 1: the goblin retrieves the potion and holds it; the ally is still at -3",
                    FactsAre(("r1.held", true), ("r1.count", 1), ("r1.down.hp", -3)))
                .Expect("Round 2: it administers the potion (a full-round action): the ally heals 9 from -3 (capped at its maximum), wakes, and one potion is used",
                    FactsAre(("r2.held", false), ("r2.count", 0), ("r2.down.full", true), ("r2.down.conscious", true)))
                .Expect("The administering is logged once", v =>
                    v.Log("administers Potion of Cure Light Wounds to").Count == 1
                        ? ExpectResult.Pass("administered once")
                        : ExpectResult.Fail(v.Log("administers").Count + " administer lines"))
                .Build();
        }

        /// <summary>
        /// Batch 15 follow-up (AI-101, AI-098 narrowed): the drink is weighed against the caster's best castable spell this
        /// turn as well as its best attack (AIService.BestSpellValueThisTurn), and a weaker spell still loses to the drink.
        /// The spell is valued by its outcome terms on step 12's expected-hit-point scale (SpellScoreTerms.OutcomeValue),
        /// not by its full score: the wizard profile's school and single-target preferences lift a 1d3 Ray of Frost to about
        /// 14, which would outweigh every small potion, while its effect is about 2 (AI-101 review). An AI-run wizard 7 at 5
        /// hit points with only a potion of cure light wounds (1d8+1, 5.5 expected, DMG p.229) and one unspent slot, Ray of
        /// Frost (1d3 cold, a ranged touch attack, PHB p.269), with a sturdy Scripted goblin 6 squares away (in the ray's
        /// close range, not threatening it). The ray is worth less than the drink, so the wizard retrieves the potion (a
        /// move action) and drinks it (a standard action): the potion is used, its hit points rise, it casts nothing, and
        /// the decision trace's Consumable row chose Drink and names Ray of Frost as the spell it was weighed against. Its
        /// twin, the spell worth more than the drink, is rules/npc-dimension-door (the wizard in danger casts its escape,
        /// AI-101).
        /// </summary>
        private static ScenarioDef NpcCasterPotionOverWeakSpell()
        {
            return Rules("rules/npc-caster-potion-over-weak-spell", "An AI wizard in danger drinks its potion rather than cast a weaker spell (DC4; AI-101)")
                .Covers("DC4", "AI-101", "AI-098", "DMG p.229", "batch 15 step 12")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Hurt Wizard", 7)), 3, 10, Control.Ai)
                .Npc("goblin", "goblin", 9, 10, Control.Scripted)
                .Hp("wizard", 5)
                .Tweak("wizard", c =>
                {
                    EmptyPack(c);
                    GivePotion(c);
                    CastPipelineScenarios.AddWizardSlot(c, 0, SpellNames.RAY_OF_FROST);
                    SpendAllBut(c, SpellNames.RAY_OF_FROST);
                })
                .Tweak("goblin", Sturdy)
                .Initiative("wizard", "goblin")
                .Turn("goblin", 1,
                    Step.Assert("after the wizard's turn", ctx =>
                    {
                        CharacterController w = ctx.Get("wizard");
                        Fact(ctx, "count", CountPotions(w));
                        Fact(ctx, "healed", w.Stats.CurrentHP > 5);
                        Fact(ctx, "ray.left", w.Spellcasting != null && w.Spellcasting.GetCastablePreparedSpells().Any(s => s != null && s.SpellId == SpellNames.RAY_OF_FROST));
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The record step ran", Expect.AssertsPass())
                .Expect("The wizard drinks the potion of cure light wounds and is healed (DMG p.229)", FactsAre(("count", 0), ("healed", true)))
                .Expect("It casts nothing: Ray of Frost is still prepared", FactIs("ray.left", true))
                .Expect("No cast in round 1", Expect.None("cast", e => e.Str("by") == "wizard" && e.Round == 1))
                .Expect("The decision trace's Consumable row chose Drink and names Ray of Frost as the spell it was weighed against", v =>
                {
                    List<global::AiDecisionTrace.Decision> rows = global::AiDecisionTrace.Ring.Concat(global::AiDecisionTrace.OpenRecords)
                        .Where(t => t.Round == 1).SelectMany(t => t.Decisions).Where(d => d.Site == "Consumable").ToList();
                    if (rows.Count == 0)
                        return global::AiDecisionTrace.Enabled
                            ? ExpectResult.Fail("no Consumable row in round 1")
                            : ExpectResult.Inconclusive("the decision trace is off");
                    string all = string.Join(" | ", rows.Select(d => d.Chosen + " [" + d.Reason + "]"));
                    return rows.Any(d => d.Chosen == "Drink" && (d.Reason ?? "").Contains("> spell Ray of Frost"))
                        ? ExpectResult.Pass(all)
                        : ExpectResult.Fail(all);
                })
                .Build();
        }

        /// <summary>
        /// A Ui wizard 5 at 10 hit points, made incorporeal (CharacterController.ConfigureIncorporeal), with only a potion of
        /// cure light wounds, beside an idle goblin. Its Use Item is refused by the shared gate (the reason names the
        /// incorporeal bar; delegated RAW reading 2026-11-30: its own gear is not exempt, RULES_COVERAGE 4.1): the potion is
        /// not spent, no action is spent and the hit points do not change. Then the PC ends its turn.
        /// </summary>
        private static ScenarioDef IncorporealCannotDrinkUi()
        {
            return Rules("rules/incorporeal-cannot-drink-ui", "An incorporeal PC's Use Item on a potion is refused (DMG p.229, p.295)")
                .Covers("DMG p.229", "DMG p.295", "MM p.311", "R13")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Ghostly Wizard", 5)), 5, 10, Control.Ui)
                .Npc("gob", "goblin", 12, 10, Control.Idle)
                .Hp("wizard", 10)
                .Tweak("wizard", c => { EmptyPack(c); GivePotion(c); c.ConfigureIncorporeal(true); })
                .Tweak("gob", Sturdy)
                .Initiative("wizard", "gob")
                .Force(8, 8, null, -1)
                .Turn("wizard", 1,
                    Step.Assert("the gate's reason", ctx =>
                    {
                        CharacterController w = ctx.Get("wizard");
                        string reason = GameManager.ItemManipulationConditionRefusal(w);
                        Fact(ctx, "gate", reason != null && reason.StartsWith("Incorporeal", StringComparison.Ordinal));
                        string button = ctx.Gm.GetUseItemDisabledReason(w);
                        Fact(ctx, "button", button != null && button.StartsWith("Incorporeal", StringComparison.Ordinal));
                        return true;
                    }),
                    Step.UseItem(PotionId, "wizard"),
                    Step.Assert("after", ctx =>
                    {
                        CharacterController w = ctx.Get("wizard");
                        Fact(ctx, "count", CountPotions(w));
                        Fact(ctx, "hp", w.Stats.CurrentHP);
                        Fact(ctx, "actions", Actions(w));
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The shared gate and the Use Item button both name the incorporeal bar", FactsAre(("gate", true), ("button", true)))
                .Expect("The Use Item step is refused", Expect.StepStatus("wizard", 1, "UseItem", 0, "refused"))
                .Expect("Nothing is spent and nothing heals", FactsAre(("count", 1), ("hp", 10), ("actions", "smf")))
                .Build();
        }

        /// <summary>
        /// The AI twin: an incorporeal AI goblin at 1 hit point with only a potion of cure light wounds, far from a sturdy
        /// Scripted wizard. The chooser's gate refuses the drink, so the potion stays in the pack.
        /// </summary>
        private static ScenarioDef IncorporealCannotDrinkAi()
        {
            return Rules("rules/incorporeal-cannot-drink-ai", "An incorporeal AI goblin at 1 hit point does not drink its potion (DMG p.229, p.295)")
                .Covers("DMG p.229", "DMG p.295", "MM p.311", "R13", "DC4")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard("Far Wizard", 5)), 2, 10, Control.Scripted)
                .Npc("gob", "goblin", 14, 10, Control.Ai)
                .Tweak("hero", Sturdy)
                .Tweak("gob", c => { EmptyPack(c); GivePotion(c); SetHp(c, 1); c.ConfigureIncorporeal(true); })
                .Initiative("gob", "hero")
                .Force(8, 8, null, -1)
                .Turn("hero", 1,
                    Step.Assert("after the goblin's turn", ctx =>
                    {
                        CharacterController gob = ctx.Get("gob");
                        Fact(ctx, "count", CountPotions(gob));
                        Fact(ctx, "hp", gob.Stats.CurrentHP);
                        Fact(ctx, "held", gob.RetrievedItem != null);
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The record step ran", Expect.AssertsPass())
                .Expect("The potion stays in the pack, untouched", FactsAre(("count", 1), ("hp", 1), ("held", false)))
                .Build();
        }

        // ── Helpers ─────────────────────────────────────────────────────

        private static CharacterStats Wizard(string name, int level)
        {
            var s = new CharacterStats(
                name: name, level: level, characterClass: "Wizard",
                str: 10, dex: 12, con: 12, wis: 10, intelligence: 16, cha: 10,
                bab: level / 2, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 6 * level, raceName: "Human");
            s.CharacterAlignment = Alignment.TrueNeutral;
            s.EnsureMulticlassDataInitialized();
            return s;
        }

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(100);
            c.Stats.CurrentHP += 100;
        }

        private static void SetHp(CharacterController c, int hp)
        {
            c.Stats.CurrentHP = hp;
            c.SyncHPStateFromCurrentHP(emitLog: false);
        }

        /// <summary>Empties the pack (a template's or kit's own items), so only the scenario's potion is there.</summary>
        private static void EmptyPack(CharacterController c)
        {
            global::Inventory inv = c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
            if (inv == null || inv.GeneralSlots == null)
                return;
            for (int i = 0; i < inv.GeneralSlots.Length; i++)
                inv.GeneralSlots[i] = null;
            inv.RecalculateStats();
        }

        private static void GivePotion(CharacterController c)
        {
            ItemData item = ItemDatabase.CloneItem(ItemID.PotionCureLightWounds);
            if (item == null || item.Id != PotionId)
                throw new InvalidOperationException("the potion of cure light wounds is not " + PotionId);
            global::Inventory inv = c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
            if (inv == null || !inv.AddItem(item))
                throw new InvalidOperationException(c.Stats.CharacterName + " cannot carry " + PotionId);
        }

        /// <summary>Spends every prepared slot of <paramref name="c"/> except one holding <paramref name="keepSpellId"/>.</summary>
        private static void SpendAllBut(CharacterController c, string keepSpellId)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no spell slots");
            bool kept = false;
            foreach (SpellSlot slot in sc.SpellSlots)
            {
                if (slot == null || slot.IsUsed)
                    continue;
                if (!kept && slot.PreparedSpell != null && slot.PreparedSpell.SpellId == keepSpellId)
                {
                    kept = true;
                    continue;
                }
                slot.IsUsed = true;
            }
            if (!kept)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no unspent slot holding " + keepSpellId);
            sc.SyncPreparedSpellsFromSlots();
        }

        private static int CountPotions(CharacterController c)
        {
            global::Inventory inv = c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
            if (inv == null || inv.GeneralSlots == null)
                return 0;
            int n = 0;
            foreach (ItemData item in inv.GeneralSlots)
                if (item != null && item.Id == PotionId)
                    n += item.IsStackable ? item.StackCount : 1;
            return n;
        }

        /// <summary>The actor's actions left this turn: s(tandard) m(ove) f(ull-round), a dash for a spent one.</summary>
        private static string Actions(CharacterController c)
        {
            ActionEconomy a = c.Actions;
            return (a.HasStandardAction ? "s" : "-") + (a.HasMoveAction ? "m" : "-") + (a.HasFullRoundAction ? "f" : "-");
        }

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
    }
}
#endif
