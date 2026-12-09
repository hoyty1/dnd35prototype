#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 16 step 19 (docs/designs/mm_specials_batch16.md R9, DR9, owner question Q2's default): the couatl, the spirit
    /// naga and the lich, which the DMG levels 1-8 tables never roll.
    /// <list type="bullet">
    /// <item>rules/couatl-casts-ai: the AI-run couatl (MM p.37-38) has the Spellcaster profile, casts as a 9th-level sorcerer
    /// with its seven at-will psionics (Sp), and by round 2 casts a spell it knows or uses a psionic; every cast is one of
    /// those. No PC rule changes (the innate path and the spell-like core are shared).</item>
    /// <item>rules/spirit-naga-gaze-charms: a Ui and an AI-run fighter fail their first turn-start save against the naga's
    /// gaze (MM p.193; forced natural 1) and are charmed for 9 hours as by charm person (PHB p.209), with no new save in
    /// round 2; a Ui fighter that saves (forced 20) saves again in round 2; a non-humanoid never saves; the charmed AI-run
    /// fighter attacking its own side is pinned as an XFail of AI-042.</item>
    /// <item>rules/lich-fear-aura-hd-cap: a Ui and an AI-run 4 HD fighter that see the lich within 60 ft. fail (forced
    /// natural 1) and are panicked 11 rounds (MM p.167; the fear spell at caster level 11); a Ui 4 HD fighter and the lich's
    /// near goblin save once (immune in round 2); a 5 HD fighter and a goblin 75 ft. away never save; no frightful
    /// presence.</item>
    /// </list>
    /// </summary>
    public static class OutOfScopeSpecialsScenarios
    {
        private const string NotePrefix = "b16s19 ";

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("couatl-casts-ai", CouatlCastsAi);
            yield return S("spirit-naga-gaze-charms", SpiritNagaGazeCharms);
            yield return S("lich-fear-aura-hd-cap", LichFearAuraHdCap);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("OutOfScopeSpecialsScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title, params string[] covers)
            => Scenario.Define(id, title).Tags("rules").Covers(covers.Concat(new[] { "batch 16 step 19", "Q2" }).ToArray());

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(300);
            c.Stats.CurrentHP += 300;
        }

        private static ActorSource Fighter(string name, int level) => ActorSource.Stats(() => RulesScenarios.Fighter(name, level));

        private static string Fact(TraceView v, string key)
        {
            string prefix = NotePrefix + key + "=";
            string text = v.Of("note").Select(e => e.Str("text") ?? "").LastOrDefault(t => t.StartsWith(prefix, StringComparison.Ordinal));
            return text != null ? text.Substring(prefix.Length) : null;
        }

        /// <summary><paramref name="key"/> has exactly the marks of <paramref name="kind"/> whose details end with <paramref name="results"/>, in order.</summary>
        private static Func<TraceView, ExpectResult> Saves(string kind, string key, params string[] results)
            => v =>
            {
                List<string> got = v.Specials(kind, key).Select(r => r.Detail ?? "").ToList();
                bool ok = got.Count == results.Length && !got.Where((d, i) => !d.EndsWith("|" + results[i], StringComparison.Ordinal)).Any();
                string detail = key + ": " + got.Count + " " + kind + " mark(s) [" + string.Join(" / ", got) + "]";
                return ok ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail + ", expected [" + string.Join(", ", results) + "]");
            };

        private static Func<TraceView, ExpectResult> Gained(string key, CombatConditionType type, int rounds)
            => v =>
            {
                List<TraceEvent> added = v.Conds(key, type).Where(e => e.Bool("added")).ToList();
                return added.Count == 1 && added[0].Int("rounds", -99) == rounds
                    ? ExpectResult.Pass(key + " gained " + type + " for " + rounds + " rounds", added[0].Seq)
                    : ExpectResult.Fail(key + " gained " + type + " " + added.Count + " time(s) (" + string.Join(",", added.Select(e => e.Int("rounds", -99))) + "), expected once for " + rounds);
            };

        private static Func<TraceView, ExpectResult> NeverGained(string key, CombatConditionType type)
            => v => v.Conds(key, type).Any(e => e.Bool("added")) ? ExpectResult.Fail(key + " gained " + type) : ExpectResult.Pass(key + " never gained " + type);

        private static ScenarioDef CouatlCastsAi()
        {
            return Rules("rules/couatl-casts-ai", "The AI-run couatl casts as a 9th-level sorcerer, with its psionics at will (MM p.37-38)", "MM p.37-38", "CRE-313", "PHB p.54")
                .MaxRounds(2)
                .Pc("watch", Fighter("Cave Watcher", 1), 1, 18, Control.Scripted)
                .Pc("foe", Fighter("Hero", 5), 8, 10, Control.Idle)
                .Npc("couatl", "couatl", 14, 10, Control.Ai)
                .Tweak("watch", Sturdy)
                .Tweak("foe", Sturdy)
                .Tweak("couatl", Sturdy)
                .Initiative("watch", "couatl", "foe")
                .Turn("watch", 1, Step.Assert("record the couatl's casting", ctx =>
                {
                    CharacterController c = ctx.Get("couatl");
                    SpontaneousCastingData data = c.Spellcasting != null ? c.Spellcasting.GetSpontaneousData("Sorcerer") : null;
                    ctx.Note(NotePrefix + "caster=" + c.Stats.GetClassLevel("Sorcerer") + "/" + c.Stats.GetHitDice());
                    if (data != null)
                    {
                        ctx.Note(NotePrefix + "counts=" + string.Join("/", Enumerable.Range(0, 5).Select(l => data.GetKnownSpellsAtLevel(l).Count))
                            + " " + string.Join("/", data.GetSlotsMaxArray().Take(5)));
                        ctx.Note(NotePrefix + "ids=" + string.Join(",", data.GetAllKnownSpellIds()));
                    }
                    ctx.Note(NotePrefix + "sla=" + string.Join(",", MonsterSpellLikeData.For("couatl").Where(a => c.Stats.SpellLikeAbilities.Has(a.SpellId)).Select(a => a.SpellId)));
                    return true;
                }))
                .Expect("It has the Spellcaster profile", v =>
                {
                    TraceEvent a = v.Of("actor").FirstOrDefault(e => e.Str("key") == "couatl");
                    string got = a != null ? a.Str("profile") : null;
                    return got == "SpellcasterAIProfile" ? ExpectResult.Pass(got) : ExpectResult.Fail("profile " + (got ?? "null"));
                })
                .Expect("A sorcerer of caster level 9 with 9 HD, 8/5/4/3/1 spells known (the MM's 8/5/4/3/2 less one, CRE-313), 6/7/7/7/4 per day and seven psionics", v =>
                {
                    string caster = Fact(v, "caster"), counts = Fact(v, "counts"), sla = Fact(v, "sla");
                    string detail = caster + "; " + counts + "; " + sla;
                    return caster == "9/9" && counts == "8/5/4/3/1 6/7/7/7/4" && sla != null && sla.Split(',').Length == 7 ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Expect("By round 2 it casts, and each cast is a sorcerer spell it knows or one of its psionics", v =>
                {
                    var known = new HashSet<string>(((Fact(v, "ids") ?? "") + "," + (Fact(v, "sla") ?? "")).Split(','));
                    List<string> casts = v.Of("cast").Where(e => e.Str("by") == "couatl").Select(e => e.Str("spell") ?? "").ToList();
                    string detail = casts.Count + " cast(s): " + string.Join(", ", casts);
                    return casts.Count >= 1 && casts.All(known.Contains) ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Build();
        }

        private static ScenarioDef SpiritNagaGazeCharms()
        {
            return Rules("rules/spirit-naga-gaze-charms", "The spirit naga's gaze charms a humanoid that fails its turn-start Will save, as charm person (MM p.193, p.309; PHB p.209)", "CRE-076", "AI-042", "MM p.193", "PHB p.209", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Npc("naga", "spirit_naga", 12, 9, Control.Idle)
                .Pc("ui", Fighter("Ui Looker", 5), 8, 7, Control.Ui)
                .Pc("ai", Fighter("Ai Looker", 5), 8, 9, Control.Ai)
                .Pc("saver", Fighter("Saver", 5), 8, 11, Control.Ui)
                .Pc("beast", Fighter("Beast", 5), 8, 13, Control.Idle)
                .Tweak("naga", Sturdy)
                .Tweak("ui", Sturdy)
                .Tweak("ai", Sturdy)
                .Tweak("saver", Sturdy)
                .Tweak("beast", c => { Sturdy(c); c.Stats.CreatureType = "Magical Beast"; })
                .Initiative("ui", "ai", "saver", "beast", "naga")
                .Force(20, 1, GazeRules.SaveDiceContext, 2)
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Expect("The saver's turns are Ui turns", Expect.Controller("saver", "ui"))
                .Expect("The Ui and the AI-run looker each fail in round 1 and make no new save in round 2 (already charmed)",
                    Expect.All(Saves(SpecialTrace.GazeSave, "ui", "failed"), Saves(SpecialTrace.GazeSave, "ai", "failed")))
                .Expect("Both are charmed for 9 hours (5400 rounds, charm person at caster level 9)",
                    Expect.All(Gained("ui", CombatConditionType.Charmed, 5400), Gained("ai", CombatConditionType.Charmed, 5400)))
                .Expect("The saver saves at the start of each of its turns and is not charmed (a gaze gives no immunity)",
                    Expect.All(Saves(SpecialTrace.GazeSave, "saver", "saved", "saved"), NeverGained("saver", CombatConditionType.Charmed)))
                .Expect("The magical beast never saves (charm person: a humanoid)", Expect.All(Saves(SpecialTrace.GazeSave, "beast"), NeverGained("beast", CombatConditionType.Charmed)))
                .Expect("The charmed AI-run looker does not attack the naga", v =>
                    v.Attacks("ai", "naga").Count == 0 ? ExpectResult.Pass("no attack") : ExpectResult.Fail(v.Attacks("ai", "naga").Count + " attack(s)"))
                // AI-042: an AI-run charmed creature's turn is CharmedBehaviorController's, which walks up to the nearest enemy
                // of its charmer and attacks it, here its own side; charm person compels nothing of the kind (PHB p.209), and
                // the Ui looker chooses freely. Flips to XPASS when AI-042 is fixed.
                .ExpectXFail("AI-042", "The charmed AI-run looker attacks none of its own side (charm person compels nothing, PHB p.209)", v =>
                {
                    int n = v.Attacks("ai", "ui").Count + v.Attacks("ai", "saver").Count + v.Attacks("ai", "beast").Count;
                    return n == 0 ? ExpectResult.Pass("no attack on its side") : ExpectResult.Fail(n + " attack(s) on its own side");
                })
                .Build();
        }

        private static ScenarioDef LichFearAuraHdCap()
        {
            return Rules("rules/lich-fear-aura-hd-cap", "The lich's fear aura: a creature of fewer than 5 HD within 60 ft. that looks at it saves at its own turn start or is panicked as by fear (MM p.167)", "AI-010", "MM p.167", "PHB p.229", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Npc("lich", "lich", 16, 9, Control.Idle)
                .Npc("minion", "goblin_warrior", 18, 9, Control.Idle)
                .Npc("farGob", "goblin_warrior", 1, 9, Control.Idle)
                .Pc("ui", Fighter("Ui Viewer", 4), 11, 7, Control.Ui)
                .Pc("ai", Fighter("Ai Viewer", 4), 11, 9, Control.Ai)
                .Pc("saver", Fighter("Saver", 4), 11, 11, Control.Ui)
                .Pc("vet", Fighter("Veteran", 5), 11, 13, Control.Ui)
                .Tweak("lich", Sturdy)
                .Tweak("minion", Sturdy)
                .Tweak("farGob", Sturdy)
                .Tweak("ui", Sturdy)
                .Tweak("ai", Sturdy)
                .Tweak("saver", Sturdy)
                .Tweak("vet", Sturdy)
                .Initiative("ui", "ai", "saver", "vet", "minion", "farGob", "lich")
                .Force(20, 1, AuraTriggerRules.SightSaveDiceContext, 2)
                .Force(20, 20, AuraTriggerRules.SightSaveDiceContext, -1)
                .Expect("The saver's and the veteran's turns are Ui turns", Expect.All(Expect.Controller("saver", "ui"), Expect.Controller("vet", "ui")))
                .Expect("The Ui and the AI-run 4 HD viewer each fail once, and make no new save while panicked",
                    Expect.All(Saves(SpecialTrace.AuraSave, "ui", "failed"), Saves(SpecialTrace.AuraSave, "ai", "failed")))
                .Expect("Both are panicked for 11 rounds (the fear spell at caster level 11)",
                    Expect.All(Gained("ui", CombatConditionType.Panicked, 11), Gained("ai", CombatConditionType.Panicked, 11)))
                .Expect("The saver and the lich's goblin save once and are immune in round 2; a save negates (no shaken round)",
                    Expect.All(Saves(SpecialTrace.AuraSave, "saver", "saved"), Saves(SpecialTrace.AuraSave, "minion", "saved"), NeverGained("saver", CombatConditionType.Shaken)))
                .Expect("The 5 HD veteran and the goblin 75 ft. away never save", Expect.All(Saves(SpecialTrace.AuraSave, "vet"), Saves(SpecialTrace.AuraSave, "farGob")))
                .Expect("No frightful presence", v => v.Log("Frightful Presence").Count == 0 ? ExpectResult.Pass("none") : ExpectResult.Fail("a frightful presence line"))
                .Build();
        }
    }
}
#endif
