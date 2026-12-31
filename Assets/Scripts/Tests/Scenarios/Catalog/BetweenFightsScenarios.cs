#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// What the rest after a fight, the reset before the next one and the end of a fight do, in a real fight (gameplay loop
    /// step 2; docs/designs/gameplay_loop.md). They say in behaviour what text pins say in source text, so that those methods can be
    /// cut up: rules/gl-rest-started-casting and rules/gl-rest-summon-links replaced the two pins on the rest (gone since step
    /// 8); the pins on GameManager.ResetCombatStateForNextEncounter and HandleCombatVictoryDetected still stand.
    /// The rest's single counters and records are Tests.Encounters.BetweenFightsTests.
    /// Each calls the method in one step with its readings, so no combat-end check runs in between. A reading is a row: a
    /// value before and after, noted as facts and checked by one expectation each. An ExpectKnown row pins what today's rest
    /// does against the rule of the issue it names; it is no ruling.
    /// </summary>
    public static class BetweenFightsScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("gl-rest-started-casting", RestStartedCasting);
            yield return S("gl-rest-summon-links", RestSummonLinks);
            yield return S("gl-reset-party", ResetParty);
            yield return S("gl-rest-restores", RestRestores);
            yield return S("gl-rest-summon-lists", RestSummonLists);
            yield return S("gl-poison-turns-victory", PoisonTurnsVictory);
            yield return S("day-petrified-stays-stone", PetrifiedStaysStone);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("BetweenFightsScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title) => Scenario.Define(id, title).Tags("rules", "between-fights");

        // ── Rows ────────────────────────────────────────────────────────

        /// <summary>One value read before and after the call.</summary>
        private sealed class Row
        {
            public string Key;
            public string Name;
            public Func<ScenarioContext, string> Read;
            public string Before;
            /// <summary>Null: the same as before.</summary>
            public string After;
            /// <summary>The issue that says today's value is not the rule's, or null.</summary>
            public string Issue;
        }

        private static Row R(string key, string name, Func<ScenarioContext, string> read, string before, string after, string issue = null)
            => new Row { Key = key, Name = name, Read = read, Before = before, After = after, Issue = issue };

        private static void Fact(ScenarioContext ctx, string key, object value) => ctx.Note("gl." + key + "=" + value);

        private static string FactOf(TraceView v, string key)
        {
            string prefix = "gl." + key + "=";
            TraceEvent note = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
            return note != null ? note.Str("text").Substring(prefix.Length) : null;
        }

        private static void Note(ScenarioContext ctx, IEnumerable<Row> rows, string when)
        {
            foreach (Row row in rows)
            {
                // A reader that throws fails its own row and leaves the others, and the rest of the step, alone.
                string value;
                try { value = row.Read(ctx); }
                catch (Exception ex) { value = Threw(ex); }
                Fact(ctx, row.Key + "." + when, value);
            }
        }

        private static string Threw(Exception ex) => "threw " + ex.GetType().Name + ": " + ex.Message;

        /// <summary>One expectation for each row: the value before, then the value after.</summary>
        private static ScenarioBuilder ExpectRows(this ScenarioBuilder b, IEnumerable<Row> rows)
        {
            foreach (Row row in rows)
            {
                Row r = row;
                ExpectResult Check(TraceView v)
                {
                    string before = FactOf(v, r.Key + ".before"), after = FactOf(v, r.Key + ".after");
                    string detail = r.Key + ": " + (before ?? "not read") + " -> " + (after ?? "not read");
                    if (before == null || after == null || (r.Before != null && before != r.Before))
                        return ExpectResult.Fail(detail + ", expected " + (r.Before ?? "a value") + " before the call");
                    return after == (r.After ?? before) ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail + ", expected " + (r.After ?? "no change"));
                }
                if (r.Issue != null)
                    b.ExpectKnown(r.Issue, r.Name, Check);
                else
                    b.Expect(r.Name, Check);
            }
            return b;
        }

        private static string YesNo(bool value) => value ? "yes" : "no";

        // ── Builders ────────────────────────────────────────────────────

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(200);
            c.Stats.CurrentHP += 200;
        }

        /// <summary>A Human of <paramref name="characterClass"/> with 16 in every mental score; BAB from the class table; the class's kit.</summary>
        private static CharacterStats Hero(string name, string characterClass, int level)
        {
            var s = new CharacterStats(
                name: name, level: level, characterClass: characterClass,
                str: 14, dex: 12, con: 14, wis: 16, intelligence: 16, cha: 16,
                bab: 0, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 8 * level, raceName: "Human");
            s.CharacterAlignment = Alignment.TrueNeutral;
            s.EnsureMulticlassDataInitialized();
            return s;
        }

        /// <summary>Prepares one of each of <paramref name="spellIds"/> in the first regular slots of <paramref name="level"/> (clones); too few slots throw.</summary>
        private static void Prepare(CharacterController c, int level, params string[] spellIds)
        {
            List<SpellSlot> slots = c.Spellcasting.SpellSlots.Where(x => x.Level == level && !x.IsDomainSlot).ToList();
            for (int i = 0; i < spellIds.Length; i++)
                slots[i].PreparedSpell = SpellDatabase.GetSpell(spellIds[i]).Clone();
            c.Spellcasting.SyncPreparedSpellsFromSlots();
        }

        private static string Slots(CharacterController c)
        {
            List<SpellSlot> slots = c.Spellcasting.SpellSlots;
            int spent = slots.Count(x => x.IsUsed);
            return spent == 0 && slots.Count > 0 ? "full" : spent + " spent";
        }

        // ── The rest ────────────────────────────────────────────────────

        /// <summary>
        /// A slowed wizard casts Mage Armor in round 1, starts Sleep in round 2 (its slot not spent yet, PHB p.142) and rests in
        /// round 3, on the turn the casting could be completed. The rest starts a new turn for him, and a started casting whose
        /// completion turn has passed is lost with its slot (StartedFullRoundRules.AtTurnStart): so the rest drops it first, and
        /// a second rest finds nothing to lose either.
        /// </summary>
        private static ScenarioDef RestStartedCasting()
        {
            Row[] rows =
            {
                R("started", "The started casting is dropped", ctx => ctx.Get("wizard").StartedFullRound != null ? ctx.Get("wizard").StartedFullRound.Describe() : "none", "casting Sleep", "none"),
                R("slots", "Every slot is full: the spent one is back, the started spell's is not lost", ctx => Slots(ctx.Get("wizard")), "1 spent", "full"),
            };
            return Rules("rules/gl-rest-started-casting", "A rest drops a started casting without its slot and refills the spent one; a second rest loses nothing (PHB p.142, p.174)")
                .Covers("CMB-278", "CORE-015", "PHB p.142", "PHB p.174")
                .MaxRounds(3)
                .Pc("wizard", ActorSource.Stats(() => Hero("Resting Wizard", "Wizard", 3)), 5, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 17, 10, Control.Idle)
                .Tweak("wizard", c => Prepare(c, 1, SpellNames.MAGE_ARMOR, SpellNames.SLEEP))
                .Initiative("wizard", "orc")
                .Turn("wizard", 1, Step.Cast(SpellNames.MAGE_ARMOR, "wizard"),
                    Step.Assert("The wizard is slowed: one action a turn from now on", ctx => { ctx.Get("wizard").ApplySlowEffect(10, null); return ctx.Get("wizard").HasActiveSlowEffect; }))
                .Turn("wizard", 2, Step.StartFullRound(StartedFullRoundRules.CastVariant, null, SpellNames.SLEEP))
                .Turn("wizard", 3, Step.Assert("Two rests in a row, then the orc drops", ctx =>
                {
                    CharacterController wizard = ctx.Get("wizard");
                    bool due = wizard.StartedFullRound != null && wizard.StartedFullRound.CompletionTurnReached;
                    Note(ctx, rows, "before");
                    ctx.Gm.Harness_RestorePartyAfterCombat();
                    Note(ctx, rows, "after");
                    ctx.Gm.Harness_RestorePartyAfterCombat();
                    Fact(ctx, "second", (wizard.StartedFullRound == null ? "none" : "started") + ", " + Slots(wizard));
                    ctx.Get("orc").Stats.CurrentHP = -3;
                    return due;
                }))
                .Expect("Mage Armor was cast and Sleep started", Expect.All(
                    Expect.StepStatus("wizard", 1, "Cast", 0, "done"), Expect.StepStatus("wizard", 2, "StartFullRound", 0, "done")))
                .Expect("The casting was due for completion when the wizard rested", Expect.AssertsPass())
                .ExpectRows(rows)
                .Expect("After the second rest nothing is started and every slot is full", v =>
                {
                    string second = FactOf(v, "second");
                    return second == "none, full" ? ExpectResult.Pass(second) : ExpectResult.Fail(second ?? "not read");
                })
                .Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
                .Build();
        }

        private static SummonMonsterOption FiendishRat()
            => new SummonMonsterOption { DisplayName = "Dire Rat", NpcDefinitionId = "dire_rat", TemplateId = "fiendish", SummonedCreatureAlignment = Alignment.LawfulEvil };

        /// <summary>
        /// Two dire rats an orc summoned: one grapples the hero, the other feints him. The rest sends both away and frees him in
        /// the same frame, while Unity still holds the rats (their OnDestroy, the fallback, runs at the frame's end; CRE-311).
        /// </summary>
        private static ScenarioDef RestSummonLinks()
        {
            Row[] rows =
            {
                R("grapple", "The hero is out of the grapple", ctx => YesNo(ctx.Get("hero").IsInAnyGrappleLink(out _)) + "/" + YesNo(ctx.Get("hero").HasCondition(CombatConditionType.Grappled)), "yes/yes", "no/no"),
                R("feint", "The hero is no longer feinted", ctx => YesNo(ctx.Get("hero").HasCondition(CombatConditionType.Feinted)), "yes", "no"),
                R("holder", "The rat that held him holds nobody", ctx => YesNo(ctx.Get("holder").IsInAnyGrappleLink(out _)), "yes", "no"),
                R("active", "Neither rat is an active summon any more", ctx => YesNo(ctx.Gm.Harness_IsActiveSummon(ctx.Get("holder")) || ctx.Gm.Harness_IsActiveSummon(ctx.Get("feinter"))), "yes", "no"),
                R("alive", "Unity has not destroyed the rats yet, so no OnDestroy did this", ctx => YesNo(ctx.Get("holder") != null && ctx.Get("feinter") != null), "yes", "yes"),
            };
            return Rules("rules/gl-rest-summon-links", "The rest after a fight sends the summons away and ends their grapple and feint in the same frame (PHB p.173; CRE-311)")
                .Covers("CRE-311", "PHB p.173", "PHB p.309", "PHB p.155")
                .MaxRounds(2)
                .Npc("orc", "orc_warrior", 16, 10, Control.Scripted)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Held Hero", 4)), 10, 10, Control.Scripted)
                .Adopted("holder", Control.Scripted, CharacterTeam.Enemy)
                .Adopted("feinter", Control.Scripted, CharacterTeam.Enemy)
                .Tweak("hero", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("orc", "hero")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", 1)
                .Force(20, 1, "Grapple check", 1)
                .Force(20, 20, "Feint Bluff check")
                .Force(20, 1, "Feint opposed check")
                .Turn("orc", 1, Step.Assert("The orc summons two dire rats beside the hero", ctx =>
                {
                    CharacterController first = ctx.Gm.Harness_SummonIntoFight(ctx.Get("orc"), new Vector2Int(11, 10), FiendishRat(), 10);
                    CharacterController second = ctx.Gm.Harness_SummonIntoFight(ctx.Get("orc"), new Vector2Int(9, 10), FiendishRat(), 10);
                    return ctx.Adopt("holder", first) && ctx.Adopt("feinter", second);
                }))
                .Turn("holder", 1, Step.Maneuver(SpecialAttackType.Grapple, "hero"))
                .Turn("feinter", 1, Step.Maneuver(SpecialAttackType.Feint, "hero"))
                .Turn("hero", 1, Step.Assert("The rest, then the orc drops", ctx =>
                {
                    Note(ctx, rows, "before");
                    ctx.Gm.Harness_RestorePartyAfterCombat();
                    Note(ctx, rows, "after");
                    // The rest leaves the summons it sent away in the NPC list (the next spawn clears them); the harness wants them out.
                    ctx.Gm.Harness_DespawnSummon(ctx.Get("holder"));
                    ctx.Gm.Harness_DespawnSummon(ctx.Get("feinter"));
                    ctx.Get("orc").Stats.CurrentHP = -3;
                    return true;
                }))
                .Expect("The steps ran", Expect.AssertsPass())
                .ExpectRows(rows)
                .Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
                .Build();
        }

        /// <summary>
        /// A dog the hero summoned and a rat the orc summoned: after the rest no list of the game holds either any more and their
        /// squares are free, in the same frame (gameplay loop step 8). Their AI profiles wait for a later reset, since NPCs holds
        /// the destroyed creatures until the next spawn; the profile of a rat that left during the fight goes with the rest (AI-017).
        /// </summary>
        private static ScenarioDef RestSummonLists()
        {
            var profiles = new Dictionary<string, DND35.AI.AIProfile>();
            string Lists(ScenarioContext ctx, string key) => ctx.Gm.Harness_SummonLists(key == "early" ? null : ctx.Get(key), profiles[key]);
            Row[] rows =
            {
                R("dog", "No list holds the hero's dog", ctx => Lists(ctx, "dog"), "active, allies, profile", "profile"),
                R("rat", "No list holds the orc's rat", ctx => Lists(ctx, "rat"), "active, enemies, profile", "profile"),
                R("early", "The AI profile of a rat that left during the fight goes", ctx => Lists(ctx, "early"), "profile", "none"),
                R("squares", "Their squares are free", ctx => YesNo(ctx.Gm.Grid.GetCell(new Vector2Int(9, 12)).IsOccupied) + "/" + YesNo(ctx.Gm.Grid.GetCell(new Vector2Int(17, 12)).IsOccupied), "yes/yes", "no/no"),
            };
            CharacterController Summon(ScenarioContext ctx, string caster, string key, int x, SummonMonsterOption option)
            {
                CharacterController summon = ctx.Gm.Harness_SummonIntoFight(ctx.Get(caster), new Vector2Int(x, 12), option, 10);
                profiles[key] = summon != null ? summon.aiProfile : null;
                return summon;
            }
            return Rules("rules/gl-rest-summon-lists", "The rest after a fight takes the summons of both sides out of the game's lists and off their squares (PHB p.173; AI-017)")
                .Covers("AI-017", "PHB p.173")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Summoning Hero", 4)), 8, 12, Control.Scripted)
                .Npc("orc", "orc_warrior", 18, 12, Control.Idle)
                .Adopted("dog", Control.Idle, CharacterTeam.Player)
                .Adopted("rat", Control.Idle, CharacterTeam.Enemy)
                .Initiative("hero", "orc")
                .Turn("hero", 1, Step.Assert("Both summon, the party rests, then the orc drops", ctx =>
                {
                    bool here = ctx.Adopt("dog", Summon(ctx, "hero", "dog", 9, new SummonMonsterOption
                        { DisplayName = "Dog", NpcDefinitionId = "dog", TemplateId = "celestial", SummonedCreatureAlignment = Alignment.LawfulGood }));
                    here &= ctx.Adopt("rat", Summon(ctx, "orc", "rat", 17, FiendishRat()));
                    CharacterController early = Summon(ctx, "orc", "early", 15, FiendishRat());
                    here &= early != null;
                    ctx.Gm.Harness_DespawnSummon(early);
                    Note(ctx, rows, "before");
                    ctx.Gm.Harness_RestorePartyAfterCombat();
                    Note(ctx, rows, "after");
                    ctx.Gm.Harness_DespawnSummon(ctx.Get("dog"));
                    ctx.Gm.Harness_DespawnSummon(ctx.Get("rat"));
                    ctx.Get("orc").Stats.CurrentHP = -3;
                    return here;
                }))
                .Expect("The steps ran", Expect.AssertsPass())
                .ExpectRows(rows)
                .Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
                .Build();
        }

        /// <summary>Counts how often it is asked: only a registered effect is (MeleeReactionService.TriggerReactions).</summary>
        private sealed class ReactionProbe : IMeleeReactionEffect
        {
            public int Asked;
            public string EffectName => "Between-fights probe";
            public bool IsActiveOn(CharacterController character) { Asked++; return false; }
            public void OnMeleeAttackHit(CharacterController attacker, CharacterController defender, CombatResult attackResult) { }
        }

        /// <summary>
        /// One row for each line of the rest (the table in step 8 of the plan). Three rounds of real play spend what can be
        /// played: the barbarian rages, the druid's Flaming Sphere burns and she takes a bear's form, the wizard casts Web,
        /// Mirror Image and Haste, the cleric Consecrate and Shield of Faith. The rest of the state is set in the step that rests.
        /// </summary>
        private static ScenarioDef RestRestores()
        {
            var probe = new ReactionProbe();
            WindEffect wind = null;
            CharacterController[] Party(ScenarioContext ctx) => new[] { ctx.Get("barbarian"), ctx.Get("druid"), ctx.Get("wizard"), ctx.Get("cleric") };
            string All(ScenarioContext ctx, Func<CharacterController, bool> test) => YesNo(Party(ctx).All(test));

            Row[] rows =
            {
                R("areas", "Spell areas on the field go", ctx => YesNo(AreaEffectManager.HasInstance && AreaEffectManager.Instance.GetActiveEffectCount() > 0), "yes", "no"),
                // A registered wind loses a round at each round start; the reading ticks it once.
                R("wind", "Winds go", ctx =>
                {
                    int left = wind.RoundsRemaining;
                    WindEffectManager.Instance.OnRoundStart();
                    return YesNo(wind.RoundsRemaining < left);
                }, "yes", "no"),
                R("holy", "Consecrated ground goes, with its penalty on the skeleton", ctx => YesNo(ctx.Get("skeleton").Stats.ConsecrateActive), "yes", "no"),
                R("sphere", "The flaming sphere goes", ctx => YesNo(ctx.Gm.HasActiveFlamingSphere(ctx.Get("druid"))), "yes", "no"),
                R("terrain", "The web's squares are no longer difficult terrain", ctx => YesNo(ctx.Gm.IsDifficultTerrain(ctx.Get("goblin").GridPosition)), "yes", "no"),
                R("images", "Mirror images end", ctx => YesNo(MirrorImageRules.HasImages(ctx.Get("wizard"))), "yes", "no"),
                R("reactions", "Melee reactions such as Fire Shield's are unregistered", ctx =>
                {
                    int asked = probe.Asked;
                    MeleeReactionService.TriggerReactions(ctx.Get("orc"), ctx.Get("cleric"), null);
                    return YesNo(probe.Asked > asked);
                }, "yes", "no"),
                // Since gameplay loop step 26 the rest lifts the curse, its penalty too (AftermathSplitTests); a row's name is in the hash.
                R("curse", "Today the record of a curse goes too", ctx => YesNo(CurseTracker.IsCursed(ctx.Get("cleric"))), "yes", "no"),
                R("squares", "The party stands on its four start squares", ctx => string.Join(" ", Party(ctx).Select(c => c.GridPosition.x + "," + c.GridPosition.y)), null, "3,6 3,9 3,12 3,15"),
                R("rage", "The rage ends and its strength goes", ctx => YesNo(ctx.Get("barbarian").Stats.IsRaging) + " " + ctx.Get("barbarian").Stats.STR, "yes 18", "no 14"),
                R("rages", "The day's rages are back", ctx => ctx.Get("barbarian").Stats.RagesUsedToday.ToString(), "1", "0"),
                R("fatigue", "No fatigue from the rage is left", ctx => YesNo(ctx.Get("barbarian").Stats.IsFatiguedOrExhausted), "no", "no"),
                R("form", "The druid is in her own form with her use back", ctx => YesNo(WildShapeRules.IsWildShaped(ctx.Get("druid").Stats)) + " " + ctx.Get("druid").Stats.WildShapeUsesToday, "yes 1", "no 0"),
                R("effects", "No tracked spell effect is left", ctx => All(ctx, c => c.StatusEffectManager.ActiveEffects.Count == 0), "no", "yes"),
                R("charge", "A held touch charge goes", ctx => YesNo(ctx.Get("cleric").Spellcasting.HasHeldTouchCharge), "yes", "no"),
                R("slots", "Every caster's slots are full", ctx => YesNo(new[] { "druid", "wizard", "cleric" }.All(k => Slots(ctx.Get(k)) == "full")), "no", "yes"),
                R("prepared", "The spells prepared in them stay", ctx => string.Join(" ", ctx.Get("wizard").Spellcasting.SpellSlots.Select(x => x.PreparedSpell != null ? x.PreparedSpell.SpellId : "-")), null, null),
                R("conditions", "Conditions end", ctx => YesNo(ctx.Get("cleric").HasCondition(CombatConditionType.Shaken)), "yes", "no"),
                R("levels", "Today negative levels end with the fight (CORE-036)", ctx => ctx.Get("cleric").Stats.NegativeLevelCount.ToString(), "1", "0", "CORE-036"),
                R("command", "A hostile domination ends", ctx => YesNo(ctx.Get("cleric").ActiveCommandUndeadEffect != null), "yes", "no"),
                R("records", "The records of single spells end (Glitterdust here; each one in BetweenFightsTests)", ctx => YesNo(ctx.Get("cleric").ActiveGlitterdustEffect != null), "yes", "no"),
                R("turning", "The day's turning attempts are back", ctx => ctx.Get("cleric").Stats.TurnUndeadAttemptsUsedToday.ToString(), "2", "0"),
                R("domain", "The Strength domain's bonus ends", ctx => ctx.Get("cleric").Stats.TemporarySTRBonus.ToString(), "5", "0"),
                R("poison", "A poison whose second save is still to come is gone", ctx => ctx.Get("cleric").ActivePoisons.Count.ToString(), "1", "0"),
                R("item", "A spell on a carried item ends", ctx => ctx.Get("cleric").GetEquippedMainWeapon().ActiveSpellEffects.Count.ToString(), "1", "0"),
                R("extra", "Temporary hit points and bonuses to the maximum end", ctx => ctx.Get("cleric").Stats.TempHP + " " + ctx.Get("cleric").Stats.BonusMaxHP, "7 6", "0 0"),
                R("nonlethal", "Nonlethal damage is healed", ctx => ctx.Get("cleric").Stats.NonlethalDamage.ToString(), "2", "0"),
                R("hp", "Everybody has all his hit points", ctx => All(ctx, c => c.Stats.CurrentHP == c.Stats.TotalMaxHP && c.CurrentHPState == HPState.Healthy), "no", "yes"),
                R("dead", "Today a dead hero stands up again (CORE-015)", ctx => YesNo(ctx.Get("wizard").IsDead), "yes", "no", "CORE-015"),
                R("turn", "Everybody has a fresh turn's actions", ctx => All(ctx, c => c.Actions.HasStandardAction && !c.HasMovedThisTurn), "no", "yes"),
                R("daily-item", "Items' daily uses are back", ctx => ctx.Get("cleric").InventoryComp.CharacterInventory.GeneralSlots.Where(i => i != null && i.IsWondrous).Sum(i => i.WondrousUsesToday).ToString(), "1", "0"),
                R("ability", "Today ability damage does not heal (CORE-035)", ctx => ctx.Get("cleric").Stats.AbilityScoreDamage.GetDamage(AbilityType.STR).ToString(), "2", "2", "CORE-035"),
                R("disease", "Today a disease neither progresses nor ends (CORE-035)", ctx => ctx.Get("cleric").ActiveDiseases.Count + " " + string.Join(" ", ctx.Get("cleric").ActiveDiseases.Select(d => d.DaysUntilActive)), null, null, "CORE-035"),
                R("haste", "Haste's bonus and extra attack end with the spell", ctx => ctx.Get("barbarian").Stats.HasteAttackBonus + " " + YesNo(ctx.Get("barbarian").HasHasteExtraAttack), "1 yes", "0 no"),
            };

            return Rules("rules/gl-rest-restores", "The rest after a fight, line by line: what it ends, what it gives back and what it leaves (CORE-015)")
                .Covers("CORE-015", "CORE-035", "CORE-036", "SPL-058")
                .MaxRounds(3)
                .Pc("barbarian", ActorSource.Stats(() => Hero("Resting Barbarian", "Barbarian", 5)), 6, 8, Control.Scripted)
                .Pc("druid", ActorSource.Stats(() => Hero("Resting Druid", "Druid", 5)), 6, 11, Control.Scripted)
                .Pc("wizard", ActorSource.Stats(() => Hero("Resting Wizard", "Wizard", 5)), 8, 9, Control.Scripted)
                .Pc("cleric", ActorSource.Stats(() => Hero("Resting Cleric", "Cleric", 5)), 9, 13, Control.Ui) // only the player's cast can aim Consecrate at a square
                .Npc("orc", "orc_warrior", 18, 18, Control.Idle)
                .Npc("skeleton", "skeleton_human_warrior", 14, 13, Control.Idle)
                .Npc("goblin", "goblin", 15, 4, Control.Idle)
                .Tweak("orc", Sturdy)
                .Tweak("druid", c => Prepare(c, 2, SpellNames.FLAMING_SPHERE))
                .Tweak("wizard", c =>
                {
                    Prepare(c, 2, SpellNames.WEB, SpellNames.MIRROR_IMAGE);
                    Prepare(c, 3, SpellNames.HASTE);
                })
                .Tweak("cleric", c =>
                {
                    Prepare(c, 2, SpellNames.CONSECRATE);
                    Prepare(c, 1, SpellNames.SHIELD_OF_FAITH);
                })
                .Initiative("barbarian", "druid", "wizard", "cleric", "orc", "skeleton", "goblin")
                .Turn("barbarian", 1, Step.Rage())
                .Turn("druid", 1, Step.Cast(SpellNames.FLAMING_SPHERE, "orc"))
                .Turn("wizard", 1, Step.Cast(SpellNames.WEB, "goblin"))
                .Turn("cleric", 1, Step.CastAt(SpellNames.CONSECRATE, 14, 13))
                .Turn("druid", 2, Step.WildShape("black_bear"))
                .Turn("wizard", 2, Step.Cast(SpellNames.MIRROR_IMAGE, "wizard"))
                .Turn("cleric", 2, Step.Cast(SpellNames.SHIELD_OF_FAITH, "cleric"))
                .Turn("wizard", 3, Step.Cast(SpellNames.HASTE, "barbarian"))
                .Turn("cleric", 3, Step.Assert("The state that is not played is set, then the party rests, then the foes drop", ctx =>
                {
                    CharacterController cleric = ctx.Get("cleric"), orc = ctx.Get("orc"), wizard = ctx.Get("wizard");
                    CharacterStats s = cleric.Stats;
                    wind = new WindEffect { EffectName = "Test Wind", RoundsRemaining = 10 };
                    WindEffectManager.Instance.RegisterWindEffect(wind);
                    MeleeReactionService.Register(probe);
                    CurseTracker.AddCurse(cleric, new CurseEffectData { SourceSpellId = SpellNames.BESTOW_CURSE, CasterName = "Orc", Type = CurseType.BestowCurseGeneralPenalty });
                    cleric.Spellcasting.SetHeldTouchCharge(SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS).Clone(), null);
                    ctx.Gm.ApplyCondition(cleric, CombatConditionType.Shaken, 10, orc);
                    ctx.Gm.ApplyCondition(cleric, CombatConditionType.EnergyDrained, -1, orc);
                    var domination = new CommandUndeadEffectData { IsActive = true, DurationRemainingRounds = 100, CasterLevel = 9 };
                    domination.SetCaster(orc);
                    domination.SetControlledUndead(cleric);
                    cleric.ApplyCommandUndeadEffect(domination);
                    cleric.ApplyGlitterdustEffect(10, orc, false);
                    s.TurnUndeadAttemptsUsedToday = 2;
                    s.TemporarySTRBonus = 5;
                    cleric.ActivePoisons.Add(new ActivePoison(PoisonDatabase.GetPoison("medium_spider_venom")));
                    cleric.GetEquippedMainWeapon().ActiveSpellEffects.Add(new ItemSpellEffect(SpellNames.MAGIC_WEAPON, "Magic Weapon", "Cleric", 5, 50));
                    cleric.InventoryComp.CharacterInventory.AddItem(new ItemData
                        { Id = "gl_test_wondrous", Name = "Test Wondrous Item", Type = ItemType.Wondrous, IsWondrous = true, WondrousUsesPerDay = 1, WondrousUsesToday = 1 });
                    s.TempHP = 7;
                    s.BonusMaxHP = 6;
                    s.ApplyNonlethalDamage(2);
                    s.CurrentHP -= 4;
                    s.ApplyAbilityDamage(AbilityType.STR, 2);
                    cleric.ActiveDiseases.Add(new ActiveDisease(DiseaseDatabase.GetDisease(DiseaseType.FilthFever)));

                    Note(ctx, rows, "before");
                    ctx.Gm.Harness_RestorePartyAfterCombat();
                    Note(ctx, rows, "after");

                    // Death ends images, conditions and more by itself, so the wizard dies only now, and a second rest follows.
                    wizard.Stats.CurrentHP = -10;
                    Fact(ctx, "dead.before", YesNo(wizard.IsDead));
                    ctx.Gm.Harness_RestorePartyAfterCombat();
                    Fact(ctx, "dead.after", YesNo(wizard.IsDead));

                    MeleeReactionService.Unregister(probe);
                    foreach (string foe in new[] { "orc", "skeleton", "goblin" })
                        ctx.Get(foe).Stats.CurrentHP = -10;
                    return true;
                }))
                .Expect("The played part ran", Expect.All(
                    Expect.StepStatus("barbarian", 1, "Rage", 0, "done"),
                    Expect.StepStatus("druid", 1, "Cast", 0, "done"), Expect.StepStatus("wizard", 1, "Cast", 0, "done"), Expect.StepStatus("cleric", 1, "Cast", 0, "done"),
                    Expect.StepStatus("druid", 2, "WildShape", 0, "done"), Expect.StepStatus("wizard", 2, "Cast", 0, "done"), Expect.StepStatus("cleric", 2, "Cast", 0, "done"),
                    Expect.StepStatus("wizard", 3, "Cast", 0, "done"), Expect.AssertsPass()))
                .ExpectRows(rows)
                .Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
                .Build();
        }

        // ── The reset before the next fight ─────────────────────────────

        /// <summary>
        /// The reset between two fights, after a victory as in play: a hero in the air who has landed before, remembers the orc,
        /// hides from it, holds a readied action and is in total defense, a scout who readied, and a third member who is off the
        /// field. After it none of that is left, and what the reset must not touch (hit points, a condition, a spent slot) is.
        /// The victory decides the job and the reset stops its turn order, so all happens in this last step; the readings are
        /// notes, which the closed trace still takes.
        /// </summary>
        private static ScenarioDef ResetParty()
        {
            Row[] rows =
            {
                R("height", "He stands on the ground", ctx => ctx.Get("hero").ElevationFeet.ToString(), "15", "0"),
                R("flight", "He has not landed, flown or dived", ctx =>
                {
                    AerialFlightState f = ctx.Get("hero").AerialFlight;
                    return YesNo(f.Landed) + " " + f.ForwardSquaresThisTurn + " " + f.LevelFeetOwedBeforeClimb + " " + f.UnspentMoveSquares;
                }, "yes 3 5 4", "no 0 0 0"),
                R("memory", "He remembers nothing of the orc", ctx => ctx.Get("hero").Memory.Count.ToString(), "1", "0"),
                R("orc-memory", "Nor does the orc of him", ctx => ctx.Get("orc").Memory.Count.ToString(), "1", "0"),
                R("absent-memory", "Nor does the member off the field, whom no list of the fight holds", ctx => ctx.Get("absent").Memory.Count.ToString(), "1", "0"),
                R("hiding", "He no longer hides", ctx => YesNo(ctx.Get("hero").Hiding != null), "yes", "no"),
                R("defense", "His total defense is over", ctx => YesNo(ctx.Get("hero").IsInTotalDefense) + " " + ctx.Get("hero").Stats.TotalDefenseACBonus, "yes 4", "no 0"),
                R("readied", "Nobody holds a readied action", ctx => YesNo(ctx.Get("hero").ReadiedAction != null) + "/" + YesNo(ctx.Get("scout").ReadiedAction != null), "yes/yes", "no/no"),
                R("started", "Nor a started full-round action", ctx => YesNo(ctx.Get("scout").StartedFullRound != null), "yes", "no"),
                R("foe", "The orc is off the map", ctx => YesNo(ctx.Get("orc").gameObject.activeSelf), "yes", "no"),
                R("order", "The turn order is empty", ctx => YesNo(ctx.Gm.GetComponent<TurnService>().InitiativeOrder.Count > 0), "yes", "no"),
                R("loot", "The loot window is no longer waited for", ctx => YesNo(ctx.Gm.WaitingForLootCollection), "yes", "no"),
                R("hp", "The reset heals nothing", ctx => (ctx.Get("hero").Stats.TotalMaxHP - ctx.Get("hero").Stats.CurrentHP).ToString(), "5", "5"),
                R("shaken", "The reset ends no condition", ctx => YesNo(ctx.Get("hero").HasCondition(CombatConditionType.Shaken)), "yes", "yes"),
                R("slots", "The reset gives back no slot", ctx => Slots(ctx.Get("scout")), "1 spent", "1 spent"),
                R("square", "The reset moves nobody", ctx => ctx.Get("hero").GridPosition.x + "," + ctx.Get("hero").GridPosition.y, "10,10", "10,10"),
            };
            return Rules("rules/gl-reset-party", "The reset before the next fight leaves a continuing party member no state of the last one (CRE-046)")
                .Covers("CRE-046", "CORE-013", "PHB p.142", "PHB p.160", "DMG p.20")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Reset Hero", 4)), 10, 10, Control.Scripted)
                .Pc("absent", ActorSource.Stats(() => RulesScenarios.Fighter("Absent Hero", 4)), 4, 4, Control.Idle)
                .Pc("scout", ActorSource.Stats(() => Hero("Reset Scout", "Wizard", 3)), 8, 12, Control.Scripted)
                .Npc("orc", "orc_warrior", 16, 10, Control.Idle)
                .Initiative("hero", "absent", "scout", "orc")
                .Turn("hero", 1, Step.TotalDefense())
                .Turn("scout", 1, Step.Ready(global::ReadyTrigger.CreatureMoves, global::ReadiedActionKind.Attack, "orc"),
                    Step.Assert("The fight is won; the game resets for the next one", ctx =>
                    {
                        CharacterController hero = ctx.Get("hero"), absent = ctx.Get("absent"), scout = ctx.Get("scout"), orc = ctx.Get("orc");
                        orc.Stats.CurrentHP = -3;
                        ctx.Gm.EvaluateCombatEnd("gl-reset-party");
                        // The trace is closed now, so an assert would not reach it: an error is a fact of its own.
                        try
                        {
                            hero.SetElevation(15, "scenario");
                            hero.AerialFlight.Landed = true;
                            hero.AerialFlight.ForwardSquaresThisTurn = 3;
                            hero.AerialFlight.LevelFeetOwedBeforeClimb = 5;
                            hero.AerialFlight.UnspentMoveSquares = 4;
                            foreach (CharacterController c in new[] { hero, absent, orc })
                                c.Memory.Clear(); // what this round showed them; one known entry each instead
                            hero.Memory.Open(orc).NoteHit(15);
                            absent.Memory.Open(orc).NoteHit(15);
                            orc.Memory.Open(hero).NoteHit(15);
                            hero.Hiding = new HidingState { Kind = HidingKind.InCover, HideRoll = 20 };
                            hero.ReadiedAction = new ReadiedAction { Trigger = global::ReadyTrigger.CreatureMoves, Kind = global::ReadiedActionKind.Attack, Watched = orc };
                            scout.StartedFullRound = new StartedFullRoundAction { Kind = StartedFullRoundKind.CoupDeGrace, Target = orc };
                            scout.Spellcasting.SpellSlots[0].IsUsed = true;
                            hero.Stats.CurrentHP = hero.Stats.TotalMaxHP - 5;
                            ctx.Gm.ApplyCondition(hero, CombatConditionType.Shaken, 10, orc);
                            absent.gameObject.SetActive(false);

                            Note(ctx, rows, "before");
                            ctx.Gm.Harness_ResetForNextEncounter();
                            Note(ctx, rows, "after");
                            Fact(ctx, "end", "reached");
                        }
                        catch (Exception ex)
                        {
                            Fact(ctx, "end", Threw(ex));
                        }
                        finally
                        {
                            absent.gameObject.SetActive(true);
                        }
                        return true;
                    }))
                .Expect("The total defense and the readied action were taken", Expect.All(
                    Expect.StepStatus("hero", 1, "TotalDefense", 0, "done"), Expect.StepStatus("scout", 1, "Ready", 0, "done")))
                .Expect("The last step ran to its end", v =>
                {
                    string end = FactOf(v, "end");
                    return end == "reached" ? ExpectResult.Pass(end) : ExpectResult.Fail(end ?? "not reached");
                })
                .ExpectRows(rows)
                .Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
                .Build();
        }

        // ── Without a rest ──────────────────────────────────────────────

        /// <summary>
        /// A basilisk's gaze turns a hero to stone in round 1. Then the party's way to the next fight without a rest runs (the
        /// aftermath, the field left behind) and 1,200 rounds, two hours, pass for the conditions: he is still stone, the last
        /// blow's fear is over (gameplay loop step 28; PHB p.311, p.176).
        /// </summary>
        private static ScenarioDef PetrifiedStaysStone()
        {
            string Rounds(ScenarioContext ctx, string key, CombatConditionType type)
            {
                StatusEffect e = ctx.Get(key).GetActiveConditions().Find(c => c.Type == type);
                return e != null ? e.RemainingRounds.ToString() : "none";
            }
            Row[] rows =
            {
                R("stone", "He is stone, without an end", ctx => Rounds(ctx, "victim", CombatConditionType.Petrified), "-1", "-1"),
                R("out", "And out of the fight, as an unconscious one is", ctx => YesNo(CombatEndRules.IsOutOfFight(ctx.Get("victim"))), "yes", "yes"),
                R("shaken", "A fear of 10 rounds has run out", ctx => Rounds(ctx, "friend", CombatConditionType.Shaken), "10", "none"),
                R("prone", "Who lay on the ground stands", ctx => YesNo(ctx.Get("friend").HasCondition(CombatConditionType.Prone)), "yes", "no"),
                R("hp", "Nobody is healed", ctx => (ctx.Get("friend").Stats.TotalMaxHP - ctx.Get("friend").Stats.CurrentHP).ToString(), "5", "5"),
                R("squares", "Both are where the next fight begins", ctx => ctx.Get("victim").GridPosition.x + "," + ctx.Get("victim").GridPosition.y + " " + ctx.Get("friend").GridPosition.x + "," + ctx.Get("friend").GridPosition.y,
                    "10,10 3,14", "3,6 3,9"),
            };
            return Rules("rules/day-petrified-stays-stone", "A petrified hero is still stone two hours after the fight when the party does not rest (PHB p.311)")
                .Covers("CORE-015", "PHB p.311", "PHB p.176", "MM p.24")
                .MaxRounds(1)
                .Npc("basilisk", "basilisk", 12, 9, Control.Idle)
                .Pc("victim", ActorSource.Stats(() => RulesScenarios.Fighter("Victim", 3)), 10, 10, Control.Idle)
                .Pc("friend", ActorSource.Stats(() => RulesScenarios.Fighter("Friend", 3)), 3, 14, Control.Scripted)
                .Initiative("victim", "friend", "basilisk")
                .Force(20, 1, GazeRules.SaveDiceContext, -1)
                .Turn("friend", 1, Step.Assert("The party leaves the field without a rest and two hours pass, then the basilisk drops", ctx =>
                {
                    CharacterController friend = ctx.Get("friend");
                    friend.Stats.CurrentHP -= 5;
                    ctx.Gm.ApplyCondition(friend, CombatConditionType.Shaken, 10, ctx.Get("basilisk"));
                    ctx.Gm.ApplyCondition(friend, CombatConditionType.Prone, -1, friend);
                    Note(ctx, rows, "before");
                    ctx.Gm.Harness_RunAftermath();
                    ctx.Gm.Harness_LeaveFieldWithoutRest();
                    ConditionService conditions = ctx.Gm.GetComponent<ConditionService>();
                    for (int round = 0; round < 1200; round++)
                        conditions.OnRoundBoundary();
                    Note(ctx, rows, "after");
                    ctx.Get("basilisk").Stats.CurrentHP = -10;
                    return true;
                }))
                .Expect("The step ran", Expect.AssertsPass())
                .ExpectRows(rows)
                .Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
                .Build();
        }

        // ── The end of a fight ──────────────────────────────────────────

        /// <summary>
        /// The last hero standing kills the orc with drow poison in his blood. The fight is won, then the second save comes due
        /// and fails, and he falls unconscious: nobody is left to loot, so the defeat screen opens, no treasure is rolled and
        /// the loot window stays shut (delegated RAW reading 2026-11-24). The harness calls the job a victory, because it
        /// decides at the phase change, before the save.
        /// </summary>
        private static ScenarioDef PoisonTurnsVictory()
        {
            return Rules("rules/gl-poison-turns-victory", "A second poison save that fells the last hero after the last blow ends in the defeat screen, not the loot window (DMG p.296; CMB-007)")
                .Covers("CMB-007", "DMG p.296", "MM p.103", "delegated RAW reading 2026-11-24")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Last Hero", 3)), 10, 10, Control.Scripted)
                .Pc("fallen", ActorSource.Stats(() => RulesScenarios.Fighter("Fallen Hero", 3)), 8, 10, Control.Idle)
                .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                .Hp("fallen", -5)
                .Tweak("orc", c => c.Stats.CurrentHP = 1)
                .Force(20, 2, "Poison secondary Fort save", -1)
                .Force(20, 19, null, -1)
                .Initiative("hero", "orc", "fallen")
                .Turn("hero", 1, Step.Assert("The hero makes the first save against drow poison and stands", ctx =>
                    {
                        CharacterController hero = ctx.Get("hero");
                        hero.ApplyPoison("drow_poison");
                        return hero.ActivePoisons.Count == 1 && !CombatEndRules.IsOutOfFight(hero) && CombatEndRules.IsOutOfFight(ctx.Get("fallen"));
                    }),
                    Step.Attack("orc"), Step.EndTurn())
                .Expect("The hero was poisoned and on his feet, the other down", Expect.AssertsPass())
                .Expect("His blow ends the fight", Expect.Outcome(Outcome.Victory))
                .Expect("The poison then fells him", v =>
                {
                    JsonObj hero = v.Final("hero");
                    bool down = hero != null && hero.Get("conds") is List<string> conds && conds.Contains("Unconscious");
                    return down ? ExpectResult.Pass("unconscious") : ExpectResult.Fail("the hero is not unconscious at the end");
                })
                .Expect("The defeat screen waits, the loot window does not, and no treasure was rolled", v =>
                {
                    GameManager gm = GameManager.Instance;
                    string state = "defeat screen " + YesNo(gm.WaitingForDefeatChoice)
                        + ", loot " + YesNo(gm.WaitingForLootCollection || (gm.LootCollectionUI != null && gm.LootCollectionUI.IsOpen))
                        + ", treasure " + YesNo(gm.LastGeneratedTreasure != null);
                    return state == "defeat screen yes, loot no, treasure no" ? ExpectResult.Pass(state) : ExpectResult.Fail(state);
                })
                .Build();
        }
    }
}
#endif
