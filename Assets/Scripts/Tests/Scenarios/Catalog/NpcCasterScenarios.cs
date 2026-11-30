#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 15 (docs/designs/npc_spellcasting_batch15.md): NPC spellcasting scenarios.
    /// <para>Step 1 (the caster soak, NEUTRAL): rules/npc-caster-spawn-has-spells spawns the three DMG class-levelled caster
    /// rows (dungeon_encounters.csv 5/89-90 kobold sorcerer 5, 6/89-90 lizardfolk druid 5 with crocodile, 8/89-90 1d3
    /// troglodyte clerics 5) through DungeonEncounterSpawner.PrepareEncounter, the path of both soaks (the kobold row's
    /// missing base id "kobold" stood in by kobold_warrior, SoakScenarios.ApplyMissingBaseStandIns, ENC-002), and records for each
    /// class-levelled caster whether it has a SpellcastingComponent with a castable spell. Today none has
    /// (CreatureClassEngine.ApplyEncounterClassLevel fills no spell list, so the spawn adds no SpellcastingComponent; ENC-021):
    /// that is a known-behaviour pin, which step 8 (the DMG caster lists) turns into the expectation it states.</para>
    /// <para>Step 2 (AI-038, behaviour broad): rules/caster-profile-melee-closes: a casting profile with a fixed preferred
    /// range on a melee routine reports its reach (AiRangeRules.ProfilePreferredRange), so the ogre mage closes in.</para>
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
        }

        private static ScenarioBuilder Rules(string id, string title) => Scenario.Define(id, title).Tags("rules");

        private static ScenarioDef NpcCasterSpawnHasSpells()
        {
            return Rules("rules/npc-caster-spawn-has-spells", "Every DMG class-levelled caster row spawns with a SpellcastingComponent and a castable spell (ENC-021)")
                .Covers("ENC-021", "DMG p.78 Random Dungeon Encounters", "batch 15 step 1")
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
                .ExpectKnown("ENC-021", "Today no DMG class-levelled caster spawns with spells: no SpellcastingComponent with a castable spell (ENC-021)", v =>
                {
                    string casters = FactOf(v, "casters");
                    string withSpells = FactOf(v, "withSpells");
                    if (casters == null || withSpells == null)
                        return ExpectResult.Inconclusive("the record step did not run");
                    return withSpells == "0" && casters != "0"
                        ? ExpectResult.Pass(casters + " casters, none with spells")
                        : ExpectResult.Fail(withSpells + " of " + casters + " casters with spells: " + (FactOf(v, "detail") ?? ""));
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
        /// RangedKiter with a shortbow and gains spells at step 9.
        /// </summary>
        private static ScenarioDef CasterProfileMeleeCloses()
        {
            return Rules("rules/caster-profile-melee-closes", "A casting profile on a melee routine closes to melee: the ogre mage attacks by round 2 (AI-038)")
                .Covers("AI-038", "MM p.200", "batch 15 step 2")
                .MaxRounds(2)
                .Pc("foe", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 18, 10, Control.Scripted)
                .Npc("mage", "ogre_mage", 10, 10, Control.Ai)
                .Tweak("mage", c => { Sturdy(c); c.ApplyCondition(CombatConditionType.Fatigued, 100, "scenario"); })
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
