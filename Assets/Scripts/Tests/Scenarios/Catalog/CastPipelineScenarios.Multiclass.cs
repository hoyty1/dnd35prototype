#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 15 step 7 (docs/designs/npc_spellcasting_batch15.md; SPL-011, SPL-159, SPL-108): multiclass casting and the
    /// druid's conversion, one rule for a Ui caster and an AI-run one.
    /// <list type="bullet">
    /// <item>rules/multiclass-prepared-and-spontaneous (Ui) and -ai: a Cleric 3/Sorcerer 2 (Wis 14, Cha 14) with Bless in a
    /// cleric slot and Magic Missile known as a sorcerer. Ui: the sorcerer block's Magic Missile spends a sorcerer spell per
    /// day and no cleric slot, then the cleric block's Bless a cleric slot and no spell per day (PHB p.59). AI: the prepared
    /// Bless is in its castable list with a cleric PreparedSlot source, and every spell it casts spends its own class's pool
    /// (the casting class is chosen by the spell, SpellcastingComponent.CastingClassFor; a cure conversion a cleric slot).
    /// Before step 7 the sorcerer levels took over the caster: its cleric slots were never cast (SPL-011).</item>
    /// <item>rules/druid-convert-sna (Ui) and -ai: a druid 3 whose only unspent spell is a prepared Cure Light Wounds gives
    /// it up for Summon Nature's Ally I (PHB p.35; SPL-108): the Convert button and the AI's conversion alike, one 1st-level
    /// slot spent, one creature called.</item>
    /// <item>rules/druid-prepared-sna-first-ai: with Summon Nature's Ally I prepared as well as Cure Light Wounds, the AI-run
    /// druid casts the prepared Summon Nature's Ally I and keeps the Cure Light Wounds (the AI casts a prepared slot that
    /// already holds the spell before converting another; an AI choice, RULES_COVERAGE 4.1).</item>
    /// </list>
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> MulticlassCasting()
        {
            yield return S("multiclass-prepared-and-spontaneous", () => MulticlassPreparedAndSpontaneous(ui: true));
            yield return S("multiclass-prepared-and-spontaneous-ai", () => MulticlassPreparedAndSpontaneous(ui: false));
            yield return S("druid-convert-sna", () => DruidConvertSna(ui: true));
            yield return S("druid-convert-sna-ai", () => DruidConvertSna(ui: false));
            yield return S("druid-prepared-sna-first-ai", DruidPreparedSnaFirst);
        }

        /// <summary>
        /// A Human neutral good Cleric 3/Sorcerer 2: STR 10, DEX 12, CON 12, WIS 14, INT 10, CHA 14; spontaneous cure
        /// spells; Healing and Sun domains.
        /// </summary>
        private static CharacterStats ClericSorcerer(string name)
        {
            var s = new CharacterStats(
                name: name, level: 5, characterClass: "Cleric",
                str: 10, dex: 12, con: 12, wis: 14, intelligence: 10, cha: 14,
                bab: 0, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 30, raceName: "Human");
            s.CharacterAlignment = Alignment.NeutralGood;
            s.SpontaneousCasting = SpontaneousCastingType.Cure;
            s.ChosenDomains = new List<string> { "Healing", "Sun" };
            s.ClassLevels = new List<ClassLevelEntry> { new ClassLevelEntry("Cleric", 3), new ClassLevelEntry("Sorcerer", 2) };
            s.EnsureMulticlassDataInitialized();
            return s;
        }

        /// <summary>Makes Magic Missile one of the sorcerer class's known 1st-level spells (PHB p.54).</summary>
        private static void SorcererKnowsMagicMissile(CharacterController c)
        {
            SpontaneousCastingData known = c.Spellcasting != null ? c.Spellcasting.GetSpontaneousData("Sorcerer") : null;
            if (known == null)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no sorcerer class");
            if (known.IsSpellKnown(SpellNames.MAGIC_MISSILE, 1))
                return;
            if (known.SpellsKnownByLevel[1] != null && known.SpellsKnownByLevel[1].Count > 0 && known.SpellsKnownByLevel[1].Count >= known.MaxSpellsKnownByLevel[1])
                known.SpellsKnownByLevel[1].RemoveAt(0);
            if (!known.LearnSpell(SpellNames.MAGIC_MISSILE, 1))
                throw new InvalidOperationException(c.Stats.CharacterName + " could not learn Magic Missile");
        }

        /// <summary>The sorcerer's 1st-level spells per day left and the cleric's unspent 1st-level regular slots, as numbers.</summary>
        private static void RecordPools(ScenarioContext ctx, string key, string tag)
        {
            SpellcastingComponent sc = ctx.Get(key).Spellcasting;
            SpontaneousCastingData sor = sc != null ? sc.GetSpontaneousData("Sorcerer") : null;
            Numbers(ctx)[tag + "|sor1"] = sor != null ? sor.GetSlotsRemaining(1) : -1;
            Numbers(ctx)[tag + "|clr1"] = sc != null ? sc.SpellSlots.Count(s => s != null && s.Level == 1 && s.CanCast && !s.IsDomainSlot
                && string.Equals(s.CasterClassName, "Cleric", StringComparison.OrdinalIgnoreCase)) : -1;
        }

        /// <summary>Facts &lt;tag&gt;.sor and &lt;tag&gt;.clr: the sorcerer spells per day and cleric slots spent since <paramref name="from"/>.</summary>
        private static void FactPoolsSpent(ScenarioContext ctx, string key, string from, string tag)
        {
            if (!Numbers(ctx).ContainsKey(from + "|sor1"))
                return;
            RecordPools(ctx, key, tag);
            Fact(ctx, tag + ".sor", Numbers(ctx)[from + "|sor1"] - Numbers(ctx)[tag + "|sor1"]);
            Fact(ctx, tag + ".clr", Numbers(ctx)[from + "|clr1"] - Numbers(ctx)[tag + "|clr1"]);
        }

        /// <summary>
        /// The pools follow the casts: the sorcerer spells per day spent equal the Magic Missile casts, the cleric slots spent
        /// the Bless casts plus the Cure Light Wounds conversions (a conversion gives up the prepared Bless, PHB p.32), and at
        /// least one of them was cast (the AI twin's check: whatever it casts, it casts from its own class's pool).
        /// </summary>
        private static Func<TraceView, ExpectResult> PoolsFollowCasts(string by, string tag)
            => v =>
            {
                string sor = FactOf(v, tag + ".sor"), clr = FactOf(v, tag + ".clr");
                if (sor == null || clr == null)
                    return ExpectResult.Inconclusive("no pool facts " + tag);
                int missiles = v.Of("cast").Count(e => e.Str("by") == by && e.Str("spell") == SpellNames.MAGIC_MISSILE);
                int blesses = v.Of("cast").Count(e => e.Str("by") == by && e.Str("spell") == SpellNames.BLESS);
                int cures = v.Of("cast").Count(e => e.Str("by") == by && e.Str("spell") == SpellNames.CURE_LIGHT_WOUNDS);
                string got = "Magic Missile x" + missiles + " (sorcerer spent " + sor + "), Bless x" + blesses
                             + " and Cure Light Wounds x" + cures + " (cleric spent " + clr + ")";
                if (missiles + blesses + cures == 0)
                    return ExpectResult.Fail("no Magic Missile, Bless or Cure Light Wounds: " + got);
                return sor == missiles.ToString() && clr == (blesses + cures).ToString() ? ExpectResult.Pass(got) : ExpectResult.Fail(got);
            };

        /// <summary>
        /// SPL-011 and SPL-159 (batch 15 step 7; PHB p.59, p.54, p.32): a Cleric 3/Sorcerer 2 casts each spell from its own
        /// class. <paramref name="ui"/>: round 1 the sorcerer block's Magic Missile at the goblin, round 2 the cleric block's
        /// Bless; else the AI-run caster acts once and whatever it casts spends that spell's class.
        /// </summary>
        private static ScenarioDef MulticlassPreparedAndSpontaneous(bool ui)
        {
            string id = ui ? "rules/multiclass-prepared-and-spontaneous" : "rules/multiclass-prepared-and-spontaneous-ai";
            string title = ui
                ? "A Ui Cleric/Sorcerer casts Magic Missile as a sorcerer and Bless as a cleric, each from its own pool (PHB p.59; SPL-011)"
                : "An AI-run Cleric/Sorcerer casts each spell from its own class's pool (PHB p.59; SPL-011, SPL-159)";
            ScenarioBuilder b = Rules(id, title)
                .Covers("SPL-011", "SPL-159", "PHB p.59", "PHB p.54", "batch 15 step 7")
                .MaxRounds(ui ? 2 : 1)
                .Pc("watch", ActorSource.Stats(() => Wizard("Two-Path Watcher", 1)), 1, 13, Control.Scripted) // the AI twin's record step
                .Pc("mc", ActorSource.Stats(() => ClericSorcerer(ui ? "Two-Path Caster" : "AI Two-Path Caster")), 3, 10, ui ? Control.Ui : Control.Ai)
                .Npc("gob", "goblin", 9, 10, ui ? Control.Idle : Control.Scripted) // AI twin: Scripted, for its record step
                .Tweak("watch", Sturdy)
                .Tweak("mc", c =>
                {
                    SorcererKnowsMagicMissile(c);
                    Prepare(c, 1, SpellNames.BLESS);
                    SpendAllBut(c, SpellNames.BLESS);
                    Sturdy(c);
                })
                .Tweak("gob", Sturdy)
                .Initiative("watch", "mc", "gob");

            Step record = Step.Assert("record", ctx =>
            {
                SpellcastingComponent sc = ctx.Get("mc").Spellcasting;
                Fact(ctx, "classes", sc.HasPreparedSlots + "/" + string.Join(",", sc.SpontaneousClasses.Select(d => d.CasterClassName)));
                Fact(ctx, "class.missile", sc.CastingClassFor(SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE)) ?? "none");
                Fact(ctx, "class.bless", sc.CastingClassFor(SpellDatabase.GetSpell(SpellNames.BLESS)) ?? "none");
                // The AI's legal set (the castable list AIService.SelectSpell reads) holds the prepared Bless, and its source
                // is the cleric's prepared slot (SpellCastRequest.AiSourceFor): before step 7 neither held (SPL-011).
                SpellData bless = sc.GetCastablePreparedSpells().FirstOrDefault(s => s != null && s.SpellId == SpellNames.BLESS);
                Fact(ctx, "castable.bless", bless != null);
                CastSource blessSource = bless != null ? SpellCastRequest.AiSourceFor(ctx.Get("mc"), bless) : null;
                Fact(ctx, "source.bless", blessSource != null ? blessSource.Kind + "/" + (blessSource.CastingClass ?? "none") : "none");
                RecordPools(ctx, "mc", "start");
                return true;
            });

            if (ui)
            {
                b = b
                    .Turn("mc", 1, record, Step.CastAs(SpellNames.MAGIC_MISSILE, "gob", "Sorcerer"),
                        Step.Assert("r1", ctx => { FactPoolsSpent(ctx, "mc", "start", "r1"); return true; }))
                    .Turn("mc", 2, Step.Assert("r2rec", ctx => { RecordPools(ctx, "mc", "mid"); return true; }),
                        Step.CastAs(SpellNames.BLESS, "mc", "Cleric"),
                        Step.Assert("r2", ctx => { FactPoolsSpent(ctx, "mc", "mid", "r2"); return true; }))
                    .Expect("Magic Missile from the sorcerer block spends one sorcerer spell per day and no cleric slot",
                        Expect.All(Expect.StepStatus("mc", 1, "Cast", 0, "done"), FactsAre(("r1.sor", 1), ("r1.clr", 0))))
                    .Expect("Bless from the cleric block spends one cleric slot and no sorcerer spell per day",
                        Expect.All(Expect.StepStatus("mc", 2, "Cast", 0, "done"), FactsAre(("r2.sor", 0), ("r2.clr", 1))))
                    .Expect("Magic Missile and Bless are each cast once",
                        Expect.All(CastEvents("mc", SpellNames.MAGIC_MISSILE, 1), CastEvents("mc", SpellNames.BLESS, 1)));
            }
            else
            {
                b = b
                    .Turn("watch", 1, record, Step.Pass())
                    .Turn("gob", 1, Step.Assert("after", ctx => { FactPoolsSpent(ctx, "mc", "start", "ai"); return true; }), Step.Pass())
                    .Expect("Whatever the AI casts spends that spell's class: Magic Missile a sorcerer spell per day, Bless (or its cure conversion) a cleric slot",
                        PoolsFollowCasts("mc", "ai"));
            }

            return b
                .Expect("The caster has cleric slots and the sorcerer class", FactIs("classes", "True/Sorcerer"))
                .Expect("The prepared Bless is in the castable list, its source the cleric's prepared slot (SPL-011)",
                    FactsAre(("castable.bless", true), ("source.bless", "PreparedSlot/Cleric")))
                .Expect("The spell chooses the class: Magic Missile the sorcerer, Bless the cleric (SPL-159)",
                    FactsAre(("class.missile", "Sorcerer"), ("class.bless", "Cleric")))
                .Build();
        }

        /// <summary>
        /// Puts a clone of each of <paramref name="spellIds"/> in its own unused regular slot of <paramref name="level"/>
        /// (Prepare would put a second spell in the first one's slot). Throws when there are not enough such slots.
        /// </summary>
        private static void PrepareDistinct(CharacterController c, int level, params string[] spellIds)
        {
            SpellcastingComponent sc = c.Spellcasting;
            List<SpellSlot> free = sc == null ? new List<SpellSlot>()
                : sc.SpellSlots.Where(s => s != null && s.Level == level && !s.IsDomainSlot && !s.IsUsed).ToList();
            if (free.Count < spellIds.Length)
                throw new InvalidOperationException(c.Stats.CharacterName + " has " + free.Count + " regular level-" + level + " slots, needs " + spellIds.Length);
            for (int i = 0; i < spellIds.Length; i++)
                free[i].PreparedSpell = SpellDatabase.GetSpell(spellIds[i]).Clone();
            sc.SyncPreparedSpellsFromSlots();
        }

        /// <summary>The druid's unspent 1st-level slots holding <paramref name="spellId"/>.</summary>
        private static int UnspentHolding(CharacterController c, string spellId)
        {
            SpellcastingComponent sc = c.Spellcasting;
            return sc == null ? 0 : sc.SpellSlots.Count(s => s != null && s.CanCast && s.PreparedSpell != null && s.PreparedSpell.SpellId == spellId);
        }

        /// <summary>
        /// SPL-108 (batch 15 step 7; PHB p.35, R7): a druid 3 (Wis 16) whose only unspent spell is a prepared Cure Light
        /// Wounds gives it up for Summon Nature's Ally I. <paramref name="ui"/>: the spell menu's Convert button on that row,
        /// the first creature of the list, a square 2 away; else the AI-run druid with a watching ally at full hit points,
        /// so the conversion (AiConversionPlanner) is its only useful spell.
        /// </summary>
        private static ScenarioDef DruidConvertSna(bool ui)
        {
            string id = ui ? "rules/druid-convert-sna" : "rules/druid-convert-sna-ai";
            string title = ui
                ? "A Ui druid converts a prepared Cure Light Wounds into Summon Nature's Ally I (PHB p.35; SPL-108)"
                : "An AI-run druid converts a prepared Cure Light Wounds into Summon Nature's Ally I (PHB p.35; SPL-108)";
            ScenarioBuilder b = Rules(id, title)
                .Covers("SPL-108", "PHB p.35", "PHB p.288", "batch 15 step 7")
                .MaxRounds(1)
                .Pc("watch", ActorSource.Stats(() => Wizard("Grove Watcher", 1)), 1, 13, Control.Scripted)
                .Pc("druid", ActorSource.Stats(() => DruidScenarios.Druid(ui ? "Converting Druid" : "AI Converting Druid", 3)), 3, 10, ui ? Control.Ui : Control.Ai)
                .Npc("gob", "goblin", 12, 10, ui ? Control.Idle : Control.Scripted) // AI twin: Scripted, for its record step
                .Tweak("watch", Sturdy)
                .Tweak("druid", c =>
                {
                    Prepare(c, 1, SpellNames.CURE_LIGHT_WOUNDS);
                    SpendAllBut(c, SpellNames.CURE_LIGHT_WOUNDS);
                    c.Stats.WildShapeUsesToday = c.Stats.WildShapeUsesPerDay; // no wild shape this day
                    Sturdy(c);
                })
                .Tweak("gob", Sturdy)
                .Initiative("watch", "druid", "gob")
                .Turn("watch", 1, Step.Assert("record", ctx =>
                {
                    CharacterController d = ctx.Get("druid");
                    SpellcastingComponent sc = d.Spellcasting;
                    SpellData cure = SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS);
                    Fact(ctx, "convert.class", sc.ConversionClassForSacrifice(cure) ?? "none");
                    Fact(ctx, "convert.spell", sc.GetSpontaneousSpell(1, "Druid")?.SpellId ?? "none");
                    RecordSlots(ctx, "druid");
                    Fact(ctx, "summons.before", Summons());
                    return true;
                }), Step.Pass());

            Step after = Step.Assert("after", ctx =>
            {
                FactSlotsSpent(ctx, "spent", "druid");
                Fact(ctx, "summons", Summons());
                Fact(ctx, "cure.left", UnspentHolding(ctx.Get("druid"), SpellNames.CURE_LIGHT_WOUNDS));
                return true;
            });
            b = ui
                ? b.Turn("druid", 1, Step.ConvertAt(SpellNames.CURE_LIGHT_WOUNDS, 1, 5, 10, "*"), after)
                : b.Turn("gob", 1, after, Step.Pass());

            b = b
                .Expect("The druid's Cure Light Wounds converts into Summon Nature's Ally I (the druid's conversion, PHB p.35)",
                    FactsAre(("convert.class", "Druid"), ("convert.spell", SpellNames.SUMMON_NATURES_ALLY_1)))
                .Expect("It casts Summon Nature's Ally I once and no Cure Light Wounds", Expect.All(
                    CastEvents("druid", SpellNames.SUMMON_NATURES_ALLY_1, 1), CastEvents("druid", SpellNames.CURE_LIGHT_WOUNDS, 0)))
                .Expect("The Cure Light Wounds slot is given up: one 1st-level slot, none left holding it", FactsAre(("spent", "L1+1"), ("cure.left", 0)))
                .Expect("One creature appears", FactsAre(("summons.before", 0), ("summons", 1)));
            if (ui)
                b = b.Expect("The Ui Convert ran", Expect.StepStatus("druid", 1, "Convert", 0, "done"));
            return b.Build();
        }

        /// <summary>
        /// Batch 15 step 7 (AI choice, RULES_COVERAGE 4.1): an AI-run druid 3 with Summon Nature's Ally I and Cure Light Wounds
        /// prepared (every other slot spent) casts the prepared Summon Nature's Ally I and keeps its Cure Light Wounds: the AI's
        /// conversion candidates leave out a spell a prepared slot already holds (AiConversionPlanner).
        /// </summary>
        private static ScenarioDef DruidPreparedSnaFirst()
        {
            return Rules("rules/druid-prepared-sna-first-ai",
                    "An AI-run druid casts its prepared Summon Nature's Ally I rather than converting another spell (batch 15 step 7)")
                .Covers("SPL-108", "PHB p.35", "batch 15 step 7")
                .MaxRounds(1)
                .Pc("watch", ActorSource.Stats(() => Wizard("Grove Watcher", 1)), 1, 13, Control.Scripted)
                .Pc("druid", ActorSource.Stats(() => DruidScenarios.Druid("AI Prepared Druid", 3)), 3, 10, Control.Ai)
                .Npc("gob", "goblin", 12, 10, Control.Scripted)
                .Tweak("watch", Sturdy)
                .Tweak("druid", c =>
                {
                    PrepareDistinct(c, 1, SpellNames.SUMMON_NATURES_ALLY_1, SpellNames.CURE_LIGHT_WOUNDS);
                    SpendAllBut(c, SpellNames.SUMMON_NATURES_ALLY_1, SpellNames.CURE_LIGHT_WOUNDS);
                    c.Stats.WildShapeUsesToday = c.Stats.WildShapeUsesPerDay; // no wild shape this day
                    Sturdy(c);
                })
                .Tweak("gob", Sturdy)
                .Initiative("watch", "druid", "gob")
                .Turn("watch", 1, Step.Assert("record", ctx => { RecordSlots(ctx, "druid"); return true; }), Step.Pass())
                .Turn("gob", 1, Step.Assert("after", ctx =>
                {
                    CharacterController d = ctx.Get("druid");
                    FactSlotsSpent(ctx, "spent", "druid");
                    Fact(ctx, "sna.left", UnspentHolding(d, SpellNames.SUMMON_NATURES_ALLY_1));
                    Fact(ctx, "cure.left", UnspentHolding(d, SpellNames.CURE_LIGHT_WOUNDS));
                    Fact(ctx, "summons", Summons());
                    return true;
                }), Step.Pass())
                .Expect("It casts Summon Nature's Ally I once", CastEvents("druid", SpellNames.SUMMON_NATURES_ALLY_1, 1))
                .Expect("The prepared Summon Nature's Ally I slot is spent and the Cure Light Wounds kept",
                    FactsAre(("spent", "L1+1"), ("sna.left", 0), ("cure.left", 1), ("summons", 1)))
                .Build();
        }
    }
}
#endif
