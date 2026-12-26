#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 15 (docs/designs/npc_spellcasting_batch15.md): NPC spellcasting scenarios.
    /// <para>Step 1 (the caster soak, NEUTRAL): rules/npc-caster-spawn-has-spells spawns the three DMG class-levelled caster
    /// rows (dungeon_encounters.csv 5/89-90 kobold sorcerer 5, 6/89-90 lizardfolk druid 5 with crocodile, 8/89-90 1d3
    /// troglodyte clerics 5) through DungeonEncounterSpawner.PrepareEncounter, the path of both soaks, and records for each
    /// class-levelled caster whether it has a SpellcastingComponent with a castable spell. Until step 8 none had
    /// (CreatureClassEngine.ApplyEncounterClassLevel fills no spell list; ENC-021, pinned as known behaviour). Since step 8
    /// (NpcSpellLoadoutBuilder, the DMG sample lists) every one has, the kobold row maps "kobold" to kobold_warrior itself
    /// (ENC-002 narrowed; SoakScenarios.ApplyMissingBaseStandIns finds nothing to stand in), and the druid row spawns its
    /// crocodile (DC8).</para>
    /// <para>Step 2 (AI-038, behaviour broad): rules/caster-profile-melee-closes: a casting profile with a fixed preferred
    /// range on a melee routine reports its reach (AiRangeRules.ProfilePreferredRange), so the ogre mage closes in.</para>
    /// <para>Step 8 (ENC-021, DR2, DC6): rules/troglodyte-cleric-inflict-conversion: the DMG 8/89-90 row's troglodyte cleric 5
    /// has Evil and Destruction and converts into inflict spells; with only a Bless left, the AI gives it up for Inflict Light
    /// Wounds on the fighter beside it.</para>
    /// <para>Step 9 (R9; CRE-090, CRE-135 narrowed): rules/drider-casts and rules/dark-naga-casts: the MM monsters that cast as
    /// innate sorcerers (6th and 7th level) spawn with their printed lists and the MM's spells per day, and the AI casts.</para>
    /// <para>Step 13 (R10; AI-059, AI-062): rules/swarm-immune-single-target-ui and -ai: a swarm is immune to a spell that
    /// targets a specific number of creatures (MM p.316), so the PC's Magic Missile spends its slot for nothing and the AI
    /// casts its area spell instead; rules/cleric-inflict-heals-zombie: the healer AI cures its undead ally with an inflict
    /// spell (PHB p.244); rules/healer-cure-not-at-undead-foe: on its healing turn the healer moves to its living patient out
    /// of touch and cures it, and does not spend the cure on the undead foe beside it.</para>
    /// </summary>
    public static class NpcCasterScenarios
    {
        /// <summary>
        /// The DMG class-levelled caster rows (dungeon level, first d% roll of the row, label, a fragment the row's description
        /// must contain: SoakScenarios.RequireDmgRow fails setup when the table gives another row).
        /// </summary>
        private static readonly (int level, int roll, string label, string expect)[] DmgCasterRows =
        {
            (5, 89, "kobold sorcerer 5 (5/89-90)", "kobold sorcerer"),
            (6, 89, "lizardfolk druid 5 with crocodile (6/89-90)", "lizardfolk druid"),
            (8, 89, "1d3 troglodyte clerics 5 (8/89-90)", "troglodyte cleric"),
        };

        private static readonly string[] CasterClasses = { "Wizard", "Sorcerer", "Cleric", "Druid", "Bard", "Adept" };

        private const string FactPrefix = "ncs ";

        /// <summary>The spawn id of each generated actor key, per job context (the spawn ids are per job).</summary>
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ScenarioContext, Dictionary<string, string>> _spawnIds
            = new System.Runtime.CompilerServices.ConditionalWeakTable<ScenarioContext, Dictionary<string, string>>();

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return ScenarioCatalog.Safe("NpcCasterScenarios rules/npc-caster-spawn-has-spells", NpcCasterSpawnHasSpells);
            yield return ScenarioCatalog.Safe("NpcCasterScenarios rules/caster-profile-melee-closes", CasterProfileMeleeCloses);
            yield return ScenarioCatalog.Safe("NpcCasterScenarios rules/troglodyte-cleric-inflict-conversion", TroglodyteClericInflictConversion);
            yield return ScenarioCatalog.Safe("NpcCasterScenarios rules/drider-casts", () => InnateSorcererCasts("rules/drider-casts", "drider",
                "The AI-run drider casts as a 6th-level sorcerer with its MM list (MM p.89-90; batch 15 step 9, CRE-090)", "MM p.89-90", "CRE-090",
                NpcSpellLoadouts.DriderId, 6, 6, new[] { 7, 4, 2, 1 }, new[] { 6, 7, 6, 4 }));
            yield return ScenarioCatalog.Safe("NpcCasterScenarios rules/dark-naga-casts", () => InnateSorcererCasts("rules/dark-naga-casts", "dark_naga",
                "The AI-run dark naga casts as a 7th-level sorcerer with its MM list (MM p.191-192; batch 15 step 9, CRE-135)", "MM p.191-192", "CRE-135",
                NpcSpellLoadouts.DarkNagaId, 7, 9, new[] { 7, 5, 3, 2 }, new[] { 6, 7, 7, 5 }));
            yield return ScenarioCatalog.Safe("NpcCasterScenarios rules/swarm-immune-single-target-ui", SwarmImmuneSingleTargetUi);
            yield return ScenarioCatalog.Safe("NpcCasterScenarios rules/swarm-immune-single-target-ai", SwarmImmuneSingleTargetAi);
            yield return ScenarioCatalog.Safe("NpcCasterScenarios rules/cleric-inflict-heals-zombie", ClericInflictHealsZombie);
            yield return ScenarioCatalog.Safe("NpcCasterScenarios rules/healer-cure-not-at-undead-foe", HealerCureNotAtUndeadFoe);
        }

        private static ScenarioBuilder Rules(string id, string title) => Scenario.Define(id, title).Tags("rules");

        private static ScenarioDef NpcCasterSpawnHasSpells()
        {
            return Rules("rules/npc-caster-spawn-has-spells", "Every DMG class-levelled caster row spawns with a SpellcastingComponent and a castable spell (ENC-021)")
                .Covers("ENC-021", "ENC-002", "DMG p.78 Random Dungeon Encounters", "DMG p.114-117", "DMG p.124", "batch 15 step 1", "batch 15 step 8")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 3, 10, Control.Scripted)
                .GenerateActors(GenerateDmgCasterRows)
                .Initiative("hero")
                .Turn("hero", 1, Step.Assert("record each class-levelled caster's spells", RecordCasterSpells))
                .Expect("Each DMG caster row spawned its class-levelled caster: a sorcerer, a druid and 1-3 clerics", v =>
                {
                    int sorcerers = Count(v, "class.Sorcerer"), druids = Count(v, "class.Druid"), clerics = Count(v, "class.Cleric");
                    string detail = sorcerers + " sorcerer, " + druids + " druid, " + clerics + " cleric(s)";
                    if (FactOf(v, "casters") == null)
                        return ExpectResult.Inconclusive("the record step did not run");
                    return sorcerers == 1 && druids == 1 && clerics >= 1 && clerics <= 3 ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect("Every class-levelled caster spawns with a SpellcastingComponent and a castable spell (ENC-021, batch 15 step 8)", v =>
                {
                    string casters = FactOf(v, "casters");
                    string withSpells = FactOf(v, "withSpells");
                    if (casters == null || withSpells == null)
                        return ExpectResult.Inconclusive("the record step did not run");
                    string detail = withSpells + " of " + casters + " casters with spells: " + (FactOf(v, "detail") ?? "");
                    return withSpells == casters && casters != "0" ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect("The druid row spawns one crocodile with the druid (DC8, PHB p.36) and the other rows nothing else", v =>
                {
                    if (FactOf(v, "casters") == null)
                        return ExpectResult.Inconclusive("the record step did not run");
                    string prefix = FactPrefix + "other.";
                    List<string> others = v.Of("note").Select(n => n.Str("text") ?? "").Where(x => x.StartsWith(prefix, StringComparison.Ordinal))
                        .Select(x => x.Substring(x.IndexOf('=') + 1)).ToList();
                    string detail = others.Count == 0 ? "no other creature" : string.Join(", ", others);
                    return others.Count == 1 && others[0].IndexOf("crocodile", StringComparison.OrdinalIgnoreCase) >= 0
                        ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Build();
        }

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(300);
            c.Stats.CurrentHP += 300;
        }

        /// <summary>
        /// Batch 15 step 2 (AI-038): the ogre mage (MM p.200) is a Warrior 5 with the Spellcaster archetype, a greatsword and
        /// the aggressive melee behaviour; its spell-like abilities are text only, so it spawns with no castable spell. Its
        /// SpellcasterAIProfile has a fixed preferred range of 6 squares, at which the aggressive melee routine's approach
        /// parked it with nothing in reach. AiRangeRules.ProfilePreferredRange reports its reach (Large, 10 ft.: 2 squares)
        /// on a melee routine, so it closes on the fighter 8 squares away and fights in melee by round 2. It is fatigued, which
        /// forbids a charge (PHB p.308), so the approach move itself brings it in: before the fix a charge hid the hold (it
        /// charged in round 1 and the scenario passed, run 20261130-012853), and without the charge (run 20261130-013039) it
        /// stopped with its anchor 6 squares from the fighter's, its old fixed range (SquareGridUtils.GetDistance), distance 4
        /// by the scenario's r2.distance fact (GetMinimumDistanceToTarget from its Large 2x2 footprint), with no attack. The fighter
        /// (Scripted, no actions) records the ogre mage's ranges at the start of rounds 1 and 2. Not the drider: it is a
        /// RangedKiter with a shortbow and gains spells at step 9. Since batch 16 step 17 the ogre mage has its MM p.200
        /// spell-like abilities (darkness and invisibility at will, cone of cold and the others 1/day), so the scenario takes
        /// them away: the rule under test is a casting profile with nothing to cast (run 20261203-074056 failed on them).
        /// </summary>
        private static ScenarioDef CasterProfileMeleeCloses()
        {
            return Rules("rules/caster-profile-melee-closes", "A casting profile on a melee routine closes to melee: the ogre mage attacks by round 2 (AI-038)")
                .Covers("AI-038", "MM p.200", "batch 15 step 2")
                .MaxRounds(2)
                .Pc("foe", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 18, 10, Control.Scripted)
                .Npc("mage", "ogre_mage", 10, 10, Control.Ai)
                .Tweak("mage", c =>
                {
                    Sturdy(c);
                    c.ApplyCondition(CombatConditionType.Fatigued, 100, "scenario");
                    c.Stats.SpellLikeAbilities.RemoveFromSource(SpellLikeAbility.SourceCreature);
                })
                .Tweak("foe", Sturdy)
                .Initiative("foe", "mage")
                .Turn("foe", 1, Step.Assert("record the ogre mage's ranges", ctx => RecordRanges(ctx, "r1")))
                .Turn("foe", 2, Step.Assert("record whether the ogre mage threatens the fighter", ctx => RecordRanges(ctx, "r2")))
                .Expect("The ogre mage has the Spellcaster profile", v =>
                {
                    TraceEvent a = v.Of("actor").FirstOrDefault(e => e.Str("key") == "mage");
                    if (a == null)
                        return ExpectResult.Inconclusive("no actor event for mage");
                    string got = a.Str("profile");
                    return got == "SpellcasterAIProfile" ? ExpectResult.Pass("profile " + got, a.Seq) : ExpectResult.Fail("profile " + (got ?? "null"), a.Seq);
                })
                .Expect("Precondition: it has no castable combat spell and a fixed range of 6; the helper reports its reach, 2; it cannot charge", v =>
                {
                    string castable = FactOf(v, "r1.castable"), fixedRange = FactOf(v, "r1.fixed"), range = FactOf(v, "r1.range");
                    if (castable == null)
                        return ExpectResult.Inconclusive("the record step did not run");
                    string noCharge = FactOf(v, "r1.cannotCharge");
                    string detail = "castable " + castable + ", fixed " + fixedRange + ", reported " + range + ", cannot charge " + noCharge;
                    return castable == "False" && fixedRange == "6" && range == "2" && noCharge == "True" ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect("It never charges (fatigued): its moves are approach moves", v =>
                {
                    TraceEvent charge = v.Conds("mage", CombatConditionType.ChargePenalty).FirstOrDefault(e => e.Bool("added"));
                    return charge == null ? ExpectResult.Pass(v.Moves("mage").Count + " move(s), no charge") : ExpectResult.Fail("a charge (its ChargePenalty)", charge.Seq);
                })
                .Expect("By round 2 it attacks the fighter in melee", v =>
                {
                    TraceEvent a = v.Attacks("mage", "foe", aoo: false).FirstOrDefault(e => e.Round <= 2 && !e.Bool("ranged"));
                    return a != null ? ExpectResult.Pass("round-" + a.Round + " melee attack", a.Seq) : ExpectResult.Fail("no melee attack on the fighter by round 2");
                })
                .Expect("At the start of round 2 it threatens the fighter (it closed in; it did not hold at 6 squares)", v =>
                {
                    string threatens = FactOf(v, "r2.threatens");
                    if (threatens == null)
                        return ExpectResult.Inconclusive("the round-2 record step did not run");
                    return threatens == "True" ? ExpectResult.Pass("threatens, distance " + FactOf(v, "r2.distance"))
                        : ExpectResult.Fail("does not threaten, distance " + FactOf(v, "r2.distance"));
                })
                .Expect("It casts nothing", v =>
                {
                    int casts = v.Of("cast").Count(e => e.Str("by") == "mage");
                    return casts == 0 ? ExpectResult.Pass("no cast") : ExpectResult.Fail(casts + " cast(s)");
                })
                .Build();
        }

        /// <summary>
        /// Batch 15 step 8 (ENC-021; DR2, DC6, R6): the DMG 8/89-90 row (one troglodyte cleric 5, the count set to 1) spawned
        /// through DungeonEncounterSpawner.PrepareEncounter, the soaks' path: NpcSpellLoadoutBuilder gives it the DMG cleric 5
        /// sample with Evil and Destruction (MM p.247 leaves two of Chaos, Death, Destruction, Evil; DC6) and, chaotic evil, the
        /// inflict conversion (PHB p.32). Every slot is spent but one Bless (not a domain slot, so it converts), and the
        /// cleric is already blessed: in the first run (20261130-082337, seeds 1-3) an unblessed cleric cast its Bless on
        /// itself rather than convert it (an AI choice, not the rule under test). The AI-run cleric stands beside a fighter
        /// (Scripted, no actions); the conversion (AiConversionPlanner) offers Inflict Light Wounds, and the AI gives up the
        /// Bless for it and touches the fighter. A watcher records the facts at the start of rounds 1 and 2.
        /// </summary>
        private static ScenarioDef TroglodyteClericInflictConversion()
        {
            return Rules("rules/troglodyte-cleric-inflict-conversion",
                    "The DMG troglodyte cleric 5 has Evil and Destruction and converts a Bless into Inflict Light Wounds (batch 15 step 8)")
                .Covers("ENC-021", "PHB p.32", "MM p.247", "DMG p.114-115", "batch 15 step 8")
                .MaxRounds(2)
                .Pc("watch", ActorSource.Stats(() => RulesScenarios.Fighter("Cave Watcher", 1)), 1, 18, Control.Scripted)
                .Pc("foe", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 10, 10, Control.Scripted)
                .Tweak("watch", Sturdy)
                .Tweak("foe", Sturdy)
                .GenerateActors(GenerateTroglodyteCleric)
                .Initiative("watch")
                .Turn("watch", 1, Step.Assert("record the cleric's conversion", ctx => RecordConversion(ctx, "r1")))
                .Turn("watch", 2, Step.Assert("record after the cleric's turn", ctx => RecordConversion(ctx, "r2")))
                .Expect("It has Evil and Destruction and converts into inflict spells (DR2, DC6; PHB p.32)", v =>
                {
                    string domains = FactOf(v, "r1.domains"), spont = FactOf(v, "r1.spont"), spell = FactOf(v, "r1.spell");
                    if (domains == null)
                        return ExpectResult.Inconclusive("the record step did not run");
                    string detail = domains + "; " + spont + "; " + spell;
                    return domains == "Evil,Destruction" && spont == SpontaneousCastingType.Inflict.ToString() && spell == SpellNames.INFLICT_LIGHT_WOUNDS
                        ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect("Precondition: one Bless left, the cleric's to give up, and the AI's candidates hold Inflict Light Wounds", v =>
                {
                    string left = FactOf(v, "r1.bless"), cls = FactOf(v, "r1.convertClass"), cand = FactOf(v, "r1.candidates");
                    if (left == null)
                        return ExpectResult.Inconclusive("the record step did not run");
                    string detail = "bless " + left + ", class " + cls + ", candidates " + cand;
                    return left == "1" && cls == "Cleric" && (cand ?? "").Contains(SpellNames.INFLICT_LIGHT_WOUNDS)
                        ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect("The AI cleric casts Inflict Light Wounds once and no Bless", Expect.All(
                    Expect.Count("cast", ev => ev.Str("by") == "clr" && ev.Str("spell") == SpellNames.INFLICT_LIGHT_WOUNDS, 1, 1),
                    Expect.Count("cast", ev => ev.Str("by") == "clr" && ev.Str("spell") == SpellNames.BLESS, 0, 0)))
                .Expect("The Bless is given up for it (no Bless left, none cast)", v =>
                {
                    string left = FactOf(v, "r2.bless");
                    if (left == null)
                        return ExpectResult.Inconclusive("the round-2 record step did not run");
                    return left == "0" ? ExpectResult.Pass("no Bless left") : ExpectResult.Fail(left + " Bless left");
                })
                .Build();
        }

        /// <summary>
        /// Batch 15 step 9 (R9; CRE-090 and CRE-135 narrowed): an MM monster that casts as an innate sorcerer (the drider, a
        /// 6th-level sorcerer, MM p.89-90; the dark naga, a 7th-level one, MM p.191-192) spawns through the innate path
        /// (NPCDefinition.InnateSpellcastingClass and InnateCasterLevel, GameManager.InitializeNPCFromDefinition) with its
        /// printed list known (PHB Table 3-17) and the MM's spells per day (Charisma 16 and 17; PHB Table 3-16, Table 1-1);
        /// the caster level adds no character level. AI-run, it stands 6 squares from a sturdy fighter (Scripted, no
        /// actions) and casts a spell of 1st level or higher by round 2, each a spell it knows, each round-1 cast spending one
        /// of that level's spells per day. Before step 9 both were Warriors whose spells were SpecialAbilities text, and they
        /// cast nothing. A watcher records the facts at the start of rounds 1 and 2.
        /// </summary>
        private static ScenarioDef InnateSorcererCasts(string id, string npcId, string title, string page, string issue, string sampleId,
            int casterLevel, int hitDice, int[] known, int[] perDay)
        {
            return Rules(id, title)
                .Covers(issue, page, "PHB p.54", "R9", "batch 15 step 9")
                .MaxRounds(2)
                .Pc("watch", ActorSource.Stats(() => RulesScenarios.Fighter("Cave Watcher", 1)), 1, 18, Control.Scripted)
                .Pc("foe", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 5)), 8, 10, Control.Scripted)
                .Npc("caster", npcId, 14, 10, Control.Ai)
                .Tweak("watch", Sturdy)
                .Tweak("foe", Sturdy)
                .Tweak("caster", Sturdy)
                .Initiative("watch", "caster", "foe")
                .Turn("watch", 1, Step.Assert("record the caster's spells", ctx => RecordInnate(ctx, "r1", sampleId)))
                .Turn("watch", 2, Step.Assert("record after the caster's round-1 turn", ctx => RecordInnate(ctx, "r2", sampleId)))
                .Expect("It casts as an innate sorcerer of caster level " + casterLevel + ", its Level still its " + hitDice + " Hit Dice", v =>
                {
                    string cl = FactOf(v, "r1.cl"), level = FactOf(v, "r1.level"), innate = FactOf(v, "r1.innate");
                    if (cl == null)
                        return ExpectResult.Inconclusive("the record step did not run");
                    string detail = "sorcerer " + cl + ", Level " + level + ", innate " + innate;
                    return cl == casterLevel.ToString() && level == hitDice.ToString() && innate == "Sorcerer"
                        ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect("It knows " + string.Join("/", known) + " (PHB Table 3-17), its printed list, with " + string.Join("/", perDay) + " spells per day", v =>
                {
                    string k = FactOf(v, "r1.known"), d = FactOf(v, "r1.perDay"), list = FactOf(v, "r1.list");
                    if (k == null)
                        return ExpectResult.Inconclusive("the record step did not run");
                    string detail = "known " + k + ", per day " + d + ", list " + list;
                    return k == string.Join("/", known) && d == string.Join("/", perDay) && list == "verbatim"
                        ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect("The AI-run caster casts a working spell (not a placeholder) of 1st level or higher by round 2", v =>
                {
                    // A placeholder cast (Silent Image) has no effect, so it does not count; it is listed in the detail
                    // (the AI's placeholder filter is batch 15 step 12).
                    List<TraceEvent> casts = v.Of("cast").Where(e => e.Str("by") == "caster" && e.Int("level") >= 1).ToList();
                    var placeholders = casts.Where(e => SpellDatabase.GetSpellQuiet(e.Str("spell") ?? "")?.IsPlaceholder == true).ToList();
                    int working = casts.Count - placeholders.Count;
                    string detail = working + " working cast(s): " + string.Join(", ", casts.Except(placeholders).Select(e => e.Str("spell")))
                        + (placeholders.Count > 0 ? "; placeholder cast(s): " + string.Join(", ", placeholders.Select(e => e.Str("spell"))) : "");
                    return working >= 1 ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect("Every spell it casts is one it knows", v =>
                {
                    string list = FactOf(v, "r1.ids");
                    if (list == null)
                        return ExpectResult.Inconclusive("the record step did not run");
                    var ids = new HashSet<string>(list.Split(','));
                    List<TraceEvent> casts = v.Of("cast").Where(e => e.Str("by") == "caster").ToList();
                    TraceEvent stray = casts.FirstOrDefault(e => !ids.Contains(e.Str("spell") ?? ""));
                    return stray == null ? ExpectResult.Pass(casts.Count + " cast(s): " + string.Join(", ", casts.Select(e => e.Str("spell"))))
                        : ExpectResult.Fail("cast " + stray.Str("spell") + ", not known", stray.Seq);
                })
                .Expect("Each round-1 cast of 1st level or higher spends one of its spells per day", v =>
                {
                    string before = FactOf(v, "r1.left"), after = FactOf(v, "r2.left");
                    if (before == null || after == null)
                        return ExpectResult.Inconclusive("a record step did not run");
                    int casts = v.Of("cast").Count(e => e.Str("by") == "caster" && e.Round == 1 && e.Int("level") >= 1);
                    int spent = int.Parse(before) - int.Parse(after);
                    string detail = casts + " round-1 cast(s), " + spent + " spent (" + before + " -> " + after + ")";
                    return spent == casts ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Build();
        }

        /// <summary>
        /// Notes the innate caster's sorcerer level, Level, known and per-day counts, whether its known spells are the MM
        /// sample <paramref name="sampleId"/>, and its spells per day left of 1st level and up.
        /// </summary>
        private static bool RecordInnate(ScenarioContext ctx, string tag, string sampleId)
        {
            CharacterController c = ctx.Get("caster");
            if (c == null || c.Stats == null)
                return false;
            SpellcastingComponent sc = c.Spellcasting;
            SpontaneousCastingData data = sc != null ? sc.GetSpontaneousData("Sorcerer") : null;
            int cl = c.Stats.GetClassLevel("Sorcerer");
            Fact(ctx, tag + ".cl", cl);
            Fact(ctx, tag + ".level", c.Stats.Level);
            Fact(ctx, tag + ".innate", c.Stats.InnateSpellcastingClass ?? "none");
            if (data == null)
                return true;
            int top = SpellSlotTables.HighestSpellLevel("Sorcerer", cl);
            Fact(ctx, tag + ".known", string.Join("/", Enumerable.Range(0, top + 1).Select(l => data.GetKnownSpellsAtLevel(l).Count)));
            int[] max = data.GetSlotsMaxArray();
            Fact(ctx, tag + ".perDay", string.Join("/", Enumerable.Range(0, top + 1).Select(l => l < max.Length ? max[l] : 0)));
            List<string> ids = data.GetAllKnownSpellIds();
            Fact(ctx, tag + ".ids", string.Join(",", ids));
            NpcSpellSample sample = NpcSpellLoadouts.InnateSampleFor(sampleId);
            bool verbatim = sample != null && new HashSet<string>(sample.Spells.Select(x => x.SpellId)).SetEquals(ids);
            Fact(ctx, tag + ".list", verbatim ? "verbatim" : "differs");
            int left = 0;
            for (int l = 1; l <= top && l < data.SlotsRemaining.Length; l++)
                left += data.SlotsRemaining[l];
            Fact(ctx, tag + ".left", left);
            return true;
        }

        /// <summary>The troglodyte cleric of rules/troglodyte-cleric-inflict-conversion: the DMG 8/89-90 row with one cleric, beside the fighter.</summary>
        private static GeneratedActors GenerateTroglodyteCleric(ScenarioContext ctx)
        {
            if (!DungeonEncounterTableManager.IsLoaded)
                DungeonEncounterTableManager.LoadTables();
            var gen = new GeneratedActors();
            EncounterDefinition e = SoakScenarios.RequireDmgRow(8, 89, "troglodyte cleric", "row 8/89-90");
            e.Entries[0].Count = 1;
            DungeonEncounterSpawner.SpawnResult r = DungeonEncounterSpawner.PrepareEncounter(e);
            gen.Cleanup = () => DungeonEncounterSpawner.CleanupSpawnEntries(r);
            if (r.Count != 1)
            {
                gen.Cleanup();
                throw new InvalidOperationException("row 8/89-90 resolved " + r.Count + " creatures (" + string.Join("; ", r.Warnings) + ")");
            }
            gen.Actors.Add(new ActorSpec
            {
                Key = "clr",
                Team = CharacterTeam.Enemy,
                Source = ActorSource.Npc(r.EnemyIds[0], "dmg:troglodyte_cleric_5"),
                Pos = new UnityEngine.Vector2Int(11, 10),
                Control = Control.Ai,
                Tweak = c =>
                {
                    SpendAllButOneConvertible(c, SpellNames.BLESS);
                    // Already blessed, so the AI does not cast the Bless again (AIService: an active effect scores nothing).
                    c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.BLESS).Clone(), c.Stats.CharacterName, 5, 10);
                    Sturdy(c);
                },
            });
            gen.Info.Set("rows", e.Name).Set("count", 1);
            return gen;
        }

        /// <summary>Spends every prepared slot of <paramref name="c"/> but one non-domain slot holding <paramref name="keepSpellId"/>.</summary>
        private static void SpendAllButOneConvertible(CharacterController c, string keepSpellId)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no spell slots");
            bool kept = false;
            foreach (SpellSlot slot in sc.SpellSlots)
            {
                if (slot == null || slot.IsUsed)
                    continue;
                if (!kept && !slot.IsDomainSlot && slot.PreparedSpell != null && slot.PreparedSpell.SpellId == keepSpellId)
                {
                    kept = true;
                    continue;
                }
                slot.IsUsed = true;
            }
            if (!kept)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no unspent non-domain slot holding " + keepSpellId);
            sc.SyncPreparedSpellsFromSlots();
        }

        /// <summary>Notes the troglodyte cleric's domains, conversion, unspent Bless count and the AI's conversion candidates.</summary>
        private static bool RecordConversion(ScenarioContext ctx, string tag)
        {
            CharacterController c = ctx.Get("clr");
            if (c == null || c.Stats == null || c.Spellcasting == null)
                return false;
            SpellcastingComponent sc = c.Spellcasting;
            Fact(ctx, tag + ".domains", string.Join(",", c.Stats.ChosenDomains));
            Fact(ctx, tag + ".spont", c.Stats.SpontaneousCasting);
            Fact(ctx, tag + ".spell", sc.GetSpontaneousSpell(1, "Cleric")?.SpellId ?? "none");
            SpellData bless = SpellDatabase.GetSpell(SpellNames.BLESS);
            Fact(ctx, tag + ".convertClass", sc.ConversionClassForSacrifice(bless) ?? "none");
            Fact(ctx, tag + ".bless", sc.CountAvailablePreparedSpell(bless));
            List<SpellData> castable = sc.GetCastablePreparedSpells() ?? new List<SpellData>();
            Fact(ctx, tag + ".candidates", string.Join(",", AiConversionPlanner.Candidates(c, castable).Select(s => s.SpellId)));
            return true;
        }

        /// <summary>Notes the ogre mage's castable state, fixed and reported range, distance and threat on the fighter.</summary>
        private static bool RecordRanges(ScenarioContext ctx, string tag)
        {
            CharacterController mage = ctx.Get("mage");
            CharacterController foe = ctx.Get("foe");
            if (mage == null || mage.Stats == null || foe == null)
                return false;
            DND35.AI.AIProfile profile = mage.aiProfile;
            Fact(ctx, tag + ".castable", DND35.AI.AIProfile.DefaultShouldTryCastBeforeMelee(mage));
            Fact(ctx, tag + ".fixed", profile != null && profile.Movement != null ? profile.Movement.PreferredRangeSquares : -1);
            Fact(ctx, tag + ".range", AiRangeRules.ProfilePreferredRange(mage, profile));
            Fact(ctx, tag + ".distance", mage.GetMinimumDistanceToTarget(foe, chebyshev: false));
            Fact(ctx, tag + ".threatens", CombatUtils.CanThreatenTargetFromPosition(mage, mage.GridPosition, foe));
            Fact(ctx, tag + ".cannotCharge", mage.Stats.CannotRunOrCharge);
            return true;
        }

        /// <summary>
        /// Prepares the three DMG caster rows (the seeded RNG rolls the clerics' 1d3) through DungeonEncounterSpawner and
        /// places every creature on the right half of the grid, as the soaks do (SoakScenarios.PlaceEnemies).
        /// </summary>
        private static GeneratedActors GenerateDmgCasterRows(ScenarioContext ctx)
        {
            if (!DungeonEncounterTableManager.IsLoaded)
                DungeonEncounterTableManager.LoadTables();

            var gen = new GeneratedActors();
            var spawns = new List<DungeonEncounterSpawner.SpawnResult>();
            gen.Cleanup = () =>
            {
                foreach (DungeonEncounterSpawner.SpawnResult s in spawns)
                    DungeonEncounterSpawner.CleanupSpawnEntries(s);
            };
            try
            {
                var ids = new List<string>();
                var widths = new List<int>();
                var rows = new List<string>();
                foreach ((int level, int roll, string label, string expect) in DmgCasterRows)
                {
                    EncounterDefinition e = SoakScenarios.RequireDmgRow(level, roll, expect, "row " + label);
                    List<string> standIns = SoakScenarios.ApplyMissingBaseStandIns(e);
                    DungeonEncounterSpawner.SpawnResult r = DungeonEncounterSpawner.PrepareEncounter(e);
                    spawns.Add(r);
                    if (r.Count == 0)
                        throw new InvalidOperationException("row " + label + " resolved no creature (" + string.Join("; ", r.Warnings) + ")");
                    for (int i = 0; i < r.Count; i++)
                    {
                        ids.Add(r.EnemyIds[i]);
                        NPCDefinition def = i < r.Definitions.Count ? r.Definitions[i] : null;
                        widths.Add(def != null ? Math.Max(1, def.SizeCategory.GetSpaceWidthSquares()) : 1);
                    }
                    rows.Add(e.Name + ": " + r.Count + (standIns.Count > 0 ? " [" + string.Join("; ", standIns) + "]" : "")
                             + (r.Warnings.Count > 0 ? " (" + string.Join("; ", r.Warnings) + ")" : ""));
                }

                var positions = SoakScenarios.PlaceEnemies(widths, new List<UnityEngine.Vector2Int> { new UnityEngine.Vector2Int(3, 10) });
                Dictionary<string, string> keyToSpawn = _spawnIds.GetOrCreateValue(ctx);
                keyToSpawn.Clear();
                for (int i = 0; i < ids.Count; i++)
                {
                    if (positions[i].x < 0)
                        throw new InvalidOperationException("no room on the grid for " + ids[i]);
                    string key = "c" + (i + 1);
                    keyToSpawn[key] = ids[i];
                    gen.Actors.Add(new ActorSpec
                    {
                        Key = key,
                        Team = CharacterTeam.Enemy,
                        Source = ActorSource.Npc(ids[i], "dmg:" + Label(ids[i])),
                        Pos = positions[i],
                        Control = Control.Ai
                    });
                }
                gen.Info.Set("rows", rows).Set("count", ids.Count);
                return gen;
            }
            catch
            {
                gen.Cleanup();
                throw;
            }
        }

        /// <summary>
        /// Notes, for every generated actor with a caster class level, its class and whether the spawn gave it spellcasting
        /// (GameManager.HasCastableSpellForPersonality, the spawn's own test) and its SpellcastingComponent holds a castable
        /// spell; and the totals. Always passes: the expectations read the notes.
        /// </summary>
        private static bool RecordCasterSpells(ScenarioContext ctx)
        {
            Dictionary<string, string> keyToSpawn = _spawnIds.GetOrCreateValue(ctx);
            int casters = 0, withSpells = 0;
            var detail = new List<string>();
            foreach (KeyValuePair<string, string> kv in keyToSpawn.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                CharacterController c = ctx.Get(kv.Key);
                if (c == null || c.Stats == null)
                    continue;
                string cls = CasterClasses.FirstOrDefault(k => c.Stats.GetClassLevel(k) > 0);
                if (cls == null)
                {
                    Fact(ctx, "other." + kv.Key, Label(kv.Value));
                    continue;
                }
                casters++;
                NPCDefinition def = NPCDatabase.Get(kv.Value);
                SpellcastingComponent sc = c.Spellcasting;
                bool given = def != null && GameManager.HasCastableSpellForPersonality(def, c);
                bool castable = given && sc != null && sc.GetCastablePreparedSpells().Count > 0;
                if (castable)
                    withSpells++;
                Fact(ctx, "class." + cls + "." + kv.Key, castable);
                detail.Add(Label(kv.Value) + " " + cls + " " + c.Stats.GetClassLevel(cls) + ": " + (castable ? "spells" : given ? "component without a castable spell" : "no spellcasting"));
            }
            Fact(ctx, "casters", casters);
            Fact(ctx, "withSpells", withSpells);
            Fact(ctx, "detail", string.Join("; ", detail));
            return true;
        }

        // ── Batch 15 step 13: swarms and undead patients (R10; AI-059, AI-062) ──

        internal static CharacterStats SwarmWizard(string name, int level)
        {
            var s = new CharacterStats(
                name: name, level: level, characterClass: "Wizard",
                str: 10, dex: 12, con: 12, wis: 10, intelligence: 16, cha: 10,
                bab: 0, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 6 * level, raceName: "Human");
            s.CharacterAlignment = Alignment.TrueNeutral;
            s.EnsureMulticlassDataInitialized();
            return s;
        }

        /// <summary>
        /// Spends every slot of <paramref name="c"/>, then prepares <paramref name="spellIds"/> in its regular 1st-level slots,
        /// one each, unused (clones, never the templates).
        /// </summary>
        internal static void PrepareOnly(CharacterController c, params string[] spellIds)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no spellcasting");
            foreach (SpellSlot slot in sc.SpellSlots)
                if (slot != null)
                    slot.IsUsed = true;
            int placed = 0;
            foreach (SpellSlot slot in sc.SpellSlots)
            {
                if (placed >= spellIds.Length)
                    break;
                if (slot == null || slot.Level != 1 || slot.IsDomainSlot)
                    continue;
                slot.PreparedSpell = SpellDatabase.GetSpell(spellIds[placed]).Clone();
                slot.IsUsed = false;
                placed++;
            }
            if (placed < spellIds.Length)
                throw new InvalidOperationException(c.Stats.CharacterName + " has " + placed + " regular 1st-level slots, needs " + spellIds.Length);
            sc.SyncPreparedSpellsFromSlots();
        }

        private static int UnusedSlots(CharacterController c, string spellId)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                return -1;
            return sc.SpellSlots.Count(slot => slot != null && !slot.IsUsed && slot.PreparedSpell != null && slot.PreparedSpell.SpellId == spellId);
        }

        private static void SetHp(CharacterController c, int max, int current)
        {
            c.Stats.AdjustMaxHP(max - c.Stats.TotalMaxHP);
            c.Stats.CurrentHP = current;
            c.SyncHPStateFromCurrentHP(emitLog: false);
        }

        /// <summary>
        /// Batch 15 step 13 (R10, AI-059; MM p.316): a PC wizard 3 (Ui) casts Magic Missile at a locust swarm 4 squares off
        /// (Scripted, it passes). A swarm is immune to a spell that targets a specific number of creatures: the cast core's
        /// SwarmImmunity stage ends the cast with no effect, the slot and the action spent (the spell is cast and does
        /// nothing). The same stage runs for an NPC's cast (SwarmImmunityStageTests).
        /// </summary>
        private static ScenarioDef SwarmImmuneSingleTargetUi()
        {
            return Rules("rules/swarm-immune-single-target-ui", "A PC's Magic Missile at a locust swarm has no effect: a swarm is immune to targeted spells (MM p.316)")
                .Covers("AI-059", "R10", "MM p.316", "batch 15 step 13")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => SwarmWizard("Swarm-struck Wizard", 3)), 6, 10, Control.Ui)
                .Npc("swarm", "locust_swarm", 10, 10, Control.Scripted)
                .Tweak("wizard", c => { PrepareOnly(c, SpellNames.MAGIC_MISSILE); Sturdy(c); })
                .Initiative("wizard", "swarm")
                .Turn("wizard", 1,
                    Step.Assert("before", ctx =>
                    {
                        Fact(ctx, "slots.before", UnusedSlots(ctx.Get("wizard"), SpellNames.MAGIC_MISSILE));
                        Fact(ctx, "swarm.hp.before", ctx.Get("swarm").Stats.CurrentHP);
                        return true;
                    }),
                    Step.Cast(SpellNames.MAGIC_MISSILE, "swarm"),
                    Step.Assert("after", ctx =>
                    {
                        CharacterController w = ctx.Get("wizard");
                        Fact(ctx, "slots.after", UnusedSlots(w, SpellNames.MAGIC_MISSILE));
                        Fact(ctx, "swarm.hp.after", ctx.Get("swarm").Stats.CurrentHP);
                        Fact(ctx, "std.spent", w.Actions != null && !w.Actions.HasStandardAction);
                        return true;
                    }),
                    Step.EndTurn())
                .Turn("swarm", 1, Step.Pass())
                .Expect("The swarm takes no damage", v =>
                {
                    string before = FactOf(v, "swarm.hp.before"), after = FactOf(v, "swarm.hp.after");
                    if (before == null || after == null)
                        return ExpectResult.Inconclusive("the record steps did not run");
                    return before == after ? ExpectResult.Pass("hp " + after) : ExpectResult.Fail("hp " + before + " -> " + after);
                })
                .Expect("The spell is cast: the slot and the standard action are spent", v =>
                {
                    string before = FactOf(v, "slots.before"), after = FactOf(v, "slots.after"), spent = FactOf(v, "std.spent");
                    string detail = "slots " + before + " -> " + after + ", standard action spent " + spent;
                    return before == "1" && after == "0" && spent == "True" ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect("The log says the swarm is immune (MM p.316)", v =>
                {
                    List<TraceEvent> lines = v.Log("a swarm is immune to spells that target specific creatures");
                    return lines.Count == 1 ? ExpectResult.Pass("one line", lines[0].Seq) : ExpectResult.Fail(lines.Count + " lines");
                })
                .Build();
        }

        /// <summary>
        /// Batch 15 step 13 (AI-059; MM p.316): an AI-run wizard 3 with one Magic Missile and one Burning Hands faces a locust
        /// swarm 2 squares off (Scripted, it passes), its only foe. The AI picks no spell that targets creatures against the
        /// swarm (AISpellcastingStrategist.IsWastedOnSwarm; SpellValue.FoeFor values it at nothing) and casts the cone, which
        /// a swarm does not resist. Before the step it could cast Magic Missile at the swarm (AI-059).
        /// </summary>
        private static ScenarioDef SwarmImmuneSingleTargetAi()
        {
            return Rules("rules/swarm-immune-single-target-ai", "The AI casts an area spell at a swarm, never a spell that targets creatures (AI-059, MM p.316)")
                .Covers("AI-059", "R10", "MM p.316", "batch 15 step 13")
                .Information(InformationMode.Open) // under fair information it learns this by trying: rules/fs-ai-swarm-costs-spell-once
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => SwarmWizard("Swarm-wise Wizard", 3)), 8, 10, Control.Ai)
                .Npc("swarm", "locust_swarm", 10, 10, Control.Scripted)
                .Tweak("wizard", c => { PrepareOnly(c, SpellNames.MAGIC_MISSILE, SpellNames.BURNING_HANDS); Sturdy(c); })
                .Initiative("wizard", "swarm")
                .Turn("swarm", 1, Step.Pass())
                .Expect("It casts no Magic Missile at the swarm", Expect.Count("cast", e => e.Str("by") == "wizard" && e.Str("spell") == SpellNames.MAGIC_MISSILE, 0, 0))
                .Expect("It casts Burning Hands in round 1", Expect.Count("cast", e => e.Str("by") == "wizard" && e.Round == 1 && e.Str("spell") == SpellNames.BURNING_HANDS, 1, 1))
                .Expect("No cast meets the swarm's immunity", v =>
                {
                    List<TraceEvent> lines = v.Log("a swarm is immune to spells that target specific creatures");
                    return lines.Count == 0 ? ExpectResult.Pass("no immune line") : ExpectResult.Fail(lines.Count + " immune line(s)", lines[0].Seq);
                })
                .Build();
        }

        /// <summary>
        /// Batch 15 step 13 (AI-062; PHB p.244, p.215): an AI-run evil cleric 5 (human_cleric, the Healer Role) with only one
        /// Inflict Light Wounds prepared stands beside its zombie ally (zombie_shambler, Idle) at half its hit points, a sturdy
        /// idle fighter far off. Negative energy cures an undead: the healer takes the zombie as its patient
        /// (HealerAIProfile.HasCastableUndeadHeal, GetPriorityHealTarget) and touches it with the inflict spell, and the zombie
        /// gains hit points. Before the step the healer never healed an undead ally (AI-062).
        /// </summary>
        private static ScenarioDef ClericInflictHealsZombie()
        {
            return Rules("rules/cleric-inflict-heals-zombie", "An AI healer cures its zombie ally with Inflict Light Wounds (AI-062, PHB p.244)")
                .Covers("AI-062", "PHB p.244", "PHB p.215", "batch 15 step 13")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 10, 17, Control.Idle)
                .Npc("cleric", "human_cleric", 10, 10, Control.Ai)
                .Npc("zombie", "zombie_shambler", 11, 10, Control.Idle)
                .Profile("cleric", () => DND35.AI.AIProfile.CreateRuntime<DND35.AI.Profiles.HealerAIProfile>())
                .Tweak("cleric", c => { c.Stats.CharacterAlignment = Alignment.NeutralEvil; PrepareOnly(c, SpellNames.INFLICT_LIGHT_WOUNDS); RulesScenarios.StripScrolls(c); Sturdy(c); })
                .Tweak("zombie", c => SetHp(c, 20, 10))
                .Tweak("hero", Sturdy)
                .Initiative("hero", "cleric", "zombie")
                .Expect("Round 1: the cleric casts Inflict Light Wounds on the zombie", Expect.Count("cast",
                    e => e.Str("by") == "cleric" && e.Str("target") == "zombie" && e.Round == 1 && e.Str("spell") == SpellNames.INFLICT_LIGHT_WOUNDS, 1, 1))
                .Expect("The zombie gains hit points", v =>
                    v.Of("hp").Any(e => e.Round == 1 && e.Str("actor") == "zombie" && e.Int("new") > e.Int("old"))
                        ? ExpectResult.Pass("healed") : ExpectResult.Fail("no heal"))
                .Expect("It casts nothing at the fighter", Expect.Count("cast", e => e.Str("by") == "cleric" && e.Str("target") == "hero", 0, 0))
                .Build();
        }

        /// <summary>
        /// Batch 15 step 13 review (AI-062 with batch 14's healer approach, AI-047): an AI-run good cleric 5 (human_cleric,
        /// the Healer Role) with only one Cure Light Wounds and its Turn Undead attempts spent acts first; its kobold ally at 4
        /// of 20 hit points (a critical patient) stands 3 squares off, out of the cure's touch but within one move, and an
        /// undead foe (a sturdy idle fighter made undead, flat-footed) stands beside it. On the healing turn the cure is for
        /// the patient: the healer moves beside the kobold and cures it (ChooseHealerApproach, MoveAndCast), and does not
        /// spend the cure on the undead foe. A cure redirected to an undead foe whenever the patient was out of touch would
        /// have counted as the heal and skipped the approach; the redirect applies only when no friendly patient is named.
        /// </summary>
        private static ScenarioDef HealerCureNotAtUndeadFoe()
        {
            return Rules("rules/healer-cure-not-at-undead-foe", "An AI healer keeps its cure for its patient out of touch, not the undead foe beside it (AI-062, AI-047)")
                .Covers("AI-062", "AI-047", "PHB p.215", "batch 15 step 13")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 3, 10, Control.Idle)
                .Npc("cleric", "human_cleric", 4, 10, Control.Ai)
                .Npc("kobold", "kobold_warrior", 7, 10, Control.Idle)
                .Profile("cleric", () => DND35.AI.AIProfile.CreateRuntime<DND35.AI.Profiles.HealerAIProfile>())
                .Tweak("cleric", c =>
                {
                    c.Stats.CharacterAlignment = Alignment.NeutralGood;
                    PrepareOnly(c, SpellNames.CURE_LIGHT_WOUNDS);
                    RulesScenarios.StripScrolls(c);
                    Sturdy(c);
                    c.Stats.TurnUndeadAttemptsUsedToday = c.Stats.MaxTurnUndeadAttemptsPerDay; // no turning: the choice is the cure's
                })
                .Tweak("kobold", c => SetHp(c, 20, 4))
                .Tweak("hero", c => { Sturdy(c); c.Stats.CreatureType = "Undead"; })
                .Initiative("cleric", "hero", "kobold")
                .Expect("It casts no cure at the undead foe", Expect.Count("cast", e => e.Str("by") == "cleric" && e.Str("target") == "hero", 0, 0))
                .Expect("Round 1: it casts Cure Light Wounds on its patient", Expect.Count("cast",
                    e => e.Str("by") == "cleric" && e.Str("target") == "kobold" && e.Round == 1 && e.Str("spell") == SpellNames.CURE_LIGHT_WOUNDS, 1, 1))
                .Expect("It moves to its patient in round 1", Expect.Count("move", e => e.Str("actor") == "cleric" && e.Round == 1, 1, 99))
                .Build();
        }

        private static void Fact(ScenarioContext ctx, string key, object value)
            => ctx.Note(FactPrefix + key + "=" + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));

        private static string FactOf(TraceView v, string key)
        {
            string prefix = FactPrefix + key + "=";
            TraceEvent note = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
            return note != null ? note.Str("text").Substring(prefix.Length) : null;
        }

        /// <summary>The number of facts whose key starts with <paramref name="keyPrefix"/>.</summary>
        private static int Count(TraceView v, string keyPrefix)
        {
            string prefix = FactPrefix + keyPrefix + ".";
            return v.Of("note").Count(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
        }

        /// <summary>"spawn_kobold_sorcerer_0_17" becomes "kobold_sorcerer_0" (the session counter is dropped).</summary>
        private static string Label(string spawnId)
        {
            string id = spawnId ?? "unknown";
            if (id.StartsWith("spawn_", StringComparison.Ordinal))
                id = id.Substring("spawn_".Length);
            int last = id.LastIndexOf('_');
            if (last > 0 && int.TryParse(id.Substring(last + 1), out _))
                id = id.Substring(0, last);
            return id;
        }
    }
}
#endif
