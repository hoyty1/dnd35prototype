#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Scenarios
{
    /// <summary>
    /// Combat basics batch step 1 (docs/designs/combat_basics.md: the condition terms; CMB-065, CMB-066, CMB-067, CMB-068,
    /// CMB-082, CMB-233, CMB-249). Each rule has an AI-actor scenario (the acting creature takes the NPC turn path, Scripted)
    /// and a Ui-actor one (a Ui PC acts through the PC callbacks), so PCs and NPCs are checked on the same rule.
    /// <list type="bullet">
    /// <item>rules/cb-blinded-still-threatens(-ui): a blinded creature takes no attack penalty of its own and gives its
    /// attackers no bonus (DMG p.300), and it still threatens, so it flanks with a partner (PHB p.137, p.153); it makes no
    /// attack of opportunity (every opponent has total concealment from it, PHB p.152).</item>
    /// <item>rules/cb-paralyzed-no-auto-crit(-ui): a hit on a paralyzed creature with a d20 of 10 is no critical hit (only a
    /// coup de grace is an automatic critical, PHB p.153; DMG p.301 gives a paralyzed creature no other crit rule).</item>
    /// <item>rules/cb-helpless-dex-zero(-ui): a helpless defender's Dexterity counts as 0 (-5) for AC and Reflex, and melee
    /// attacks against it get +4 (DMG p.301).</item>
    /// <item>rules/cb-fatigued-single-penalty(-ui): a fatigued attacker's attack falls by its lower Strength only, and a
    /// fatigued defender's AC by its lower Dexterity only (DMG p.301; no second penalty).</item>
    /// <item>rules/cb-coup-de-grace-adjacent-bow(-ui): a coup de grace with a longbow on an adjacent helpless foe is allowed
    /// (PHB p.153: a bow or crossbow if adjacent) and spends one arrow.</item>
    /// </list>
    /// </summary>
    public static class CombatBasicsScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("cb-blinded-still-threatens", () => BlindedStillThreatens(ui: false));
            yield return S("cb-blinded-still-threatens-ui", () => BlindedStillThreatens(ui: true));
            yield return S("cb-paralyzed-no-auto-crit", () => ParalyzedNoAutoCrit(ui: false));
            yield return S("cb-paralyzed-no-auto-crit-ui", () => ParalyzedNoAutoCrit(ui: true));
            yield return S("cb-helpless-dex-zero", () => HelplessDexZero(ui: false));
            yield return S("cb-helpless-dex-zero-ui", () => HelplessDexZero(ui: true));
            yield return S("cb-fatigued-single-penalty", () => FatiguedSinglePenalty(ui: false));
            yield return S("cb-fatigued-single-penalty-ui", () => FatiguedSinglePenalty(ui: true));
            yield return S("cb-coup-de-grace-adjacent-bow", () => CoupDeGraceAdjacentBow(ui: false));
            yield return S("cb-coup-de-grace-adjacent-bow-ui", () => CoupDeGraceAdjacentBow(ui: true));
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("CombatBasicsScenarios rules/" + name, build);

        // -- Helpers --

        private const string FactPrefix = "fact:";

        private static void Fact(ScenarioContext ctx, string key, object value)
            => ctx.Note(FactPrefix + key + "=" + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));

        private static string FactOf(TraceView v, string key)
        {
            string prefix = FactPrefix + key + "=";
            TraceEvent note = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
            return note != null ? note.Str("text").Substring(prefix.Length) : null;
        }

        private static int FactInt(TraceView v, string key)
            => int.TryParse(FactOf(v, key), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n) ? n : int.MinValue;

        private static Func<TraceView, ExpectResult> FactIs(string key, object want)
            => v =>
            {
                string got = FactOf(v, key);
                string w = Convert.ToString(want, System.Globalization.CultureInfo.InvariantCulture);
                if (got == null)
                    return ExpectResult.Inconclusive("no fact " + key);
                return got == w ? ExpectResult.Pass(key + "=" + got) : ExpectResult.Fail(key + "=" + got + ", expected " + w);
            };

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(200);
            c.Stats.CurrentHP += 200;
        }

        private static void Ready(CharacterController c)
        {
            RulesScenarios.StripOffHand(c);
            Sturdy(c);
        }

        private static global::Inventory Inv(CharacterController c)
        {
            InventoryComponent comp = c != null ? c.GetComponent<InventoryComponent>() : null;
            return comp != null ? comp.CharacterInventory : null;
        }

        /// <summary>Puts <paramref name="weapon"/> in the main hand (nothing in the off hand) and <paramref name="ammoCount"/> pieces of <paramref name="ammo"/> in the pack.</summary>
        private static void Wield(CharacterController c, ItemID weapon, ItemID ammo, int ammoCount)
        {
            global::Inventory inv = Inv(c);
            if (inv == null)
                return;
            if (inv.GeneralSlots != null)
                for (int i = 0; i < inv.GeneralSlots.Length; i++)
                    if (inv.GeneralSlots[i] != null && (inv.GeneralSlots[i].IsWeapon || inv.GeneralSlots[i].IsAmmunition))
                        inv.GeneralSlots[i] = null;
            inv.RightHandSlot = ItemDatabase.CloneItem(weapon);
            inv.LeftHandSlot = null;
            inv.HandsSlot = null;
            ItemData pieces = ItemDatabase.CloneItem(ammo);
            pieces.Quantity = ammoCount;
            inv.AddItem(pieces);
            inv.RecalculateStats();
        }

        private static int Arrows(CharacterController c)
        {
            global::Inventory inv = Inv(c);
            return inv != null ? inv.GetTotalAmmoCount(AmmunitionType.Arrow) : -1;
        }

        private static TraceEvent FirstAttack(TraceView v, string by, string target, int? round = null)
            => v.Attacks(by, target, aoo: false, round: round).FirstOrDefault();

        /// <summary>The attack modifier net of the flanking bonus (the trace's mod is the roll's total less the die).</summary>
        private static int NetMod(TraceEvent atk) => atk.Int("mod") - atk.Int("flankBonus");

        // -- rules/cb-blinded-still-threatens, -ui (CMB-067, CMB-082) --

        /// <summary>
        /// AI: the hero (a sturdy fighter 2, idle) at (10,10); three Scripted orc warriors attack it: "blind" (blinded) at
        /// (11,10), "flanker" at (9,10) across from it, "sighted" at (10,11). The flanker flanks because the blinded orc
        /// threatens; the blinded orc's attack modifier, net of flanking, equals the sighted orc's (no -2); the blinded orc
        /// threatens the hero but can make no attack of opportunity. Ui: the Ui hero at (10,10) attacks the blinded orc at
        /// (11,10) in round 1, with a blinded ally (idle) at (12,10) across from it, and the sighted orc at (10,11) in round 2:
        /// the first attack flanks (the blinded ally threatens), and net of flanking the two modifiers are equal (no +2
        /// against a blinded defender).
        /// </summary>
        private static ScenarioDef BlindedStillThreatens(bool ui)
        {
            string id = ui ? "rules/cb-blinded-still-threatens-ui" : "rules/cb-blinded-still-threatens";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter flanks with a blinded ally and gets no bonus against a blinded orc"
                    : "A blinded orc threatens, flanks for its partner and attacks with no penalty") + " (DMG p.300; CMB-067, CMB-082)")
                .Tags("rules", "conditions", "combat-basics")
                .Covers("CMB-067", "CMB-082", "DMG p.300", "PHB p.137", "PHB p.152", "PHB p.153", "PC_NPC_PARITY")
                .MaxRounds(ui ? 2 : 1)
                .Npc("blind", "orc_warrior", 11, 10, ui ? Control.Idle : Control.Scripted)
                .Npc("sighted", "orc_warrior", 10, 11, ui ? Control.Idle : Control.Scripted)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .StartCondition("blind", CombatConditionType.Blinded, -1)
                .Tweak("blind", Sturdy)
                .Tweak("sighted", Sturdy);
            if (ui)
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                    .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 12, 10, Control.Idle)
                    .Tweak("hero", Ready)
                    .Tweak("ally", Ready)
                    .StartCondition("ally", CombatConditionType.Blinded, -1)
                    .Initiative("hero", "ally", "blind", "sighted", "watcher")
                    .Turn("hero", 1,
                        Step.Assert("the blinded ally threatens the blinded orc (CMB-082)", ctx =>
                        {
                            bool threatens = CombatUtils.IsThreatening(ctx.Get("ally"), ctx.Get("blind"));
                            Fact(ctx, "allyThreatens", threatens);
                            return threatens;
                        }),
                        Step.Attack("blind"))
                    .Turn("hero", 2, Step.Attack("sighted"))
                    .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                    .Expect("The blinded ally threatens (PHB p.137, DMG p.300)", FactIs("allyThreatens", true))
                    .Expect("The hero flanks the blinded orc with its blinded ally (PHB p.153; CMB-082)", v =>
                    {
                        TraceEvent a = FirstAttack(v, "hero", "blind", 1);
                        if (a == null) return ExpectResult.Fail("no attack by the hero on the blinded orc in round 1");
                        return a.Bool("flank") && a.Int("flankBonus") == 2
                            ? ExpectResult.Pass("flank +2", a.Seq) : ExpectResult.Fail("flank=" + a.Bool("flank") + " bonus=" + a.Int("flankBonus"), a.Seq);
                    })
                    .Expect("No +2 against a blinded defender: net of flanking, the modifiers against both orcs are equal (CMB-067)", v =>
                    {
                        TraceEvent a = FirstAttack(v, "hero", "blind", 1), s = FirstAttack(v, "hero", "sighted", 2);
                        if (a == null || s == null) return ExpectResult.Fail("missing attack (blind " + (a != null) + ", sighted " + (s != null) + ")");
                        return NetMod(a) == NetMod(s)
                            ? ExpectResult.Pass("net mod " + NetMod(a), a.Seq) : ExpectResult.Fail("blind net " + NetMod(a) + ", sighted net " + NetMod(s), a.Seq);
                    });
            }
            else
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Idle)
                    .Npc("flanker", "orc_warrior", 9, 10, Control.Scripted)
                    .Tweak("hero", Ready)
                    .Initiative("blind", "flanker", "sighted", "hero", "watcher")
                    .Turn("blind", 1,
                        Step.Assert("the blinded orc threatens the hero and can make no attack of opportunity", ctx =>
                        {
                            CharacterController blind = ctx.Get("blind"), hero = ctx.Get("hero");
                            bool threatens = CombatUtils.IsThreatening(blind, hero);
                            bool squares = ThreatSystem.GetThreatenedSquares(blind, log: false).Count > 0;
                            bool aoo = ThreatSystem.CanMakeAoO(blind);
                            Fact(ctx, "blindThreatens", threatens && squares);
                            Fact(ctx, "blindCanAoO", aoo);
                            return threatens && squares && !aoo;
                        }),
                        Step.Attack("hero"))
                    .Turn("flanker", 1, Step.Attack("hero"))
                    .Turn("sighted", 1, Step.Attack("hero"))
                    .Expect("The blinded orc threatens the hero (PHB p.137; CMB-082)", FactIs("blindThreatens", true))
                    .Expect("The blinded orc makes no attack of opportunity (PHB p.152)", FactIs("blindCanAoO", false))
                    .Expect("The flanker flanks the hero with the blinded orc (PHB p.153; CMB-082)", v =>
                    {
                        TraceEvent a = FirstAttack(v, "flanker", "hero", 1);
                        if (a == null) return ExpectResult.Fail("no attack by the flanker");
                        return a.Bool("flank") && a.Int("flankBonus") == 2
                            ? ExpectResult.Pass("flank +2", a.Seq) : ExpectResult.Fail("flank=" + a.Bool("flank") + " bonus=" + a.Int("flankBonus"), a.Seq);
                    })
                    .Expect("No attack penalty for the blinded orc: net of flanking, its modifier equals the sighted orc's (CMB-067)", v =>
                    {
                        TraceEvent a = FirstAttack(v, "blind", "hero", 1), s = FirstAttack(v, "sighted", "hero", 1);
                        if (a == null || s == null) return ExpectResult.Fail("missing attack (blind " + (a != null) + ", sighted " + (s != null) + ")");
                        return NetMod(a) == NetMod(s)
                            ? ExpectResult.Pass("net mod " + NetMod(a), a.Seq) : ExpectResult.Fail("blind net " + NetMod(a) + ", sighted net " + NetMod(s), a.Seq);
                    });
            }
            return b.Build();
        }

        // -- rules/cb-paralyzed-no-auto-crit, -ui (CMB-065) --

        /// <summary>
        /// Every d20 is forced to 10 (a hit, no threat). AI: a Scripted orc warrior at (11,10) attacks the paralyzed hero
        /// (a fighter 2) at (10,10); a far idle PC keeps the party up. Ui: the Ui hero at (10,10) attacks a paralyzed orc at
        /// (11,10); a far idle orc keeps the fight going. The hit is no critical and no automatic-critical note is logged.
        /// </summary>
        private static ScenarioDef ParalyzedNoAutoCrit(bool ui)
        {
            string id = ui ? "rules/cb-paralyzed-no-auto-crit-ui" : "rules/cb-paralyzed-no-auto-crit";
            string attacker = ui ? "hero" : "orc", target = ui ? "orc" : "hero";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted orc's") + " hit on a paralyzed creature with a d20 of 10 is no critical (PHB p.153, DMG p.301; CMB-065)")
                .Tags("rules", "conditions", "combat-basics")
                .Covers("CMB-065", "DMG p.301", "PHB p.153", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Idle)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Idle)
                .Npc("orc", "orc_warrior", 11, 10, ui ? Control.Idle : Control.Scripted)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .StartCondition(target, CombatConditionType.Paralyzed, -1)
                .Force(20, 10, null, -1)
                .Initiative(attacker, target, "reserve", "watcher")
                .Turn(attacker, 1, Step.Attack(target));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The attack with a d20 of 10 hits the paralyzed " + target, v =>
                {
                    TraceEvent a = FirstAttack(v, attacker, target, 1);
                    if (a == null) return ExpectResult.Fail("no attack by " + attacker);
                    return a.Int("die") == 10 && a.Bool("hit") ? ExpectResult.Pass("die 10, hit", a.Seq) : ExpectResult.Fail("die " + a.Int("die") + ", hit " + a.Bool("hit"), a.Seq);
                })
                .Expect("It is no critical hit: no threat, no confirmation (CMB-065)", v =>
                {
                    TraceEvent a = FirstAttack(v, attacker, target, 1);
                    if (a == null) return ExpectResult.Fail("no attack by " + attacker);
                    return !a.Bool("threat") && !a.Bool("confirmed") ? ExpectResult.Pass("no crit", a.Seq) : ExpectResult.Fail("threat " + a.Bool("threat") + ", confirmed " + a.Bool("confirmed"), a.Seq);
                })
                .Expect("No automatic critical hit is logged", Expect.None("log", e => (e.Str("text") ?? "").IndexOf("automatic critical", StringComparison.OrdinalIgnoreCase) >= 0))
                .Build();
        }

        // -- rules/cb-helpless-dex-zero, -ui (CMB-233, CMB-249) --

        /// <summary>
        /// AI: a Scripted orc warrior at (10,10) attacks the helpless "sleeper" (a fighter 2) at (11,10) in round 1 and the
        /// awake "awake" (the same fighter 2, idle) at (10,11) in round 2. Ui: the Ui hero at (10,10) attacks a helpless orc
        /// at (11,10) in round 1 and an awake orc at (10,11) in round 2. The helpless target's AC is the awake one's less its
        /// Dexterity bonus and 5 more (Dex 0, -5), its Reflex likewise, and the melee modifier against it is 4 higher (DMG p.301).
        /// The AC and Reflex facts are noted in round 2, once the awake defender is no longer flat-footed.
        /// </summary>
        private static ScenarioDef HelplessDexZero(bool ui)
        {
            string id = ui ? "rules/cb-helpless-dex-zero-ui" : "rules/cb-helpless-dex-zero";
            string attacker = ui ? "hero" : "orc";
            string sleeper = ui ? "sleeperOrc" : "sleeper", awake = ui ? "awakeOrc" : "awake";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted orc") + " attacks a helpless defender whose Dexterity counts as 0, at +4 (DMG p.301; CMB-233, CMB-249)")
                .Tags("rules", "conditions", "combat-basics")
                .Covers("CMB-233", "CMB-249", "DMG p.301", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle);
            if (ui)
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                    .Npc("sleeperOrc", "orc_warrior", 11, 10, Control.Idle)
                    .Npc("awakeOrc", "orc_warrior", 10, 11, Control.Idle)
                    .Tweak("hero", Ready)
                    .Tweak("sleeperOrc", Sturdy)
                    .Tweak("awakeOrc", Sturdy)
                    .StartCondition("sleeperOrc", CombatConditionType.Helpless, -1)
                    .Initiative("hero", "sleeperOrc", "awakeOrc", "watcher");
            }
            else
            {
                b = b.Pc("sleeper", ActorSource.Stats(() => RulesScenarios.Fighter("Sleeper", 2)), 11, 10, Control.Idle)
                    .Pc("awake", ActorSource.Stats(() => RulesScenarios.Fighter("Awake", 2)), 10, 11, Control.Idle)
                    .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                    .Tweak("sleeper", Ready)
                    .Tweak("awake", Ready)
                    .StartCondition("sleeper", CombatConditionType.Helpless, -1)
                    .Initiative("orc", "sleeper", "awake", "watcher");
            }
            // The facts are taken in round 2, when the awake defender has had its first turn and is no longer flat-footed
            // (PHB p.137), so its Dexterity bonus counts in its AC as in the round-2 attack.
            b = b.Turn(attacker, 1, Step.Attack(sleeper))
                .Turn(attacker, 2,
                    Step.Assert("the helpless defender's Dexterity counts as 0 for AC and Reflex", ctx =>
                    {
                        CharacterStats h = ctx.Get(sleeper).Stats, w = ctx.Get(awake).Stats;
                        Fact(ctx, "dexMod", h.DEXMod);
                        Fact(ctx, "acGap", w.ArmorClass - h.ArmorClass);
                        Fact(ctx, "acWant", w.DexToArmorClass + 5);
                        Fact(ctx, "reflexGap", w.ReflexSave - h.ReflexSave);
                        Fact(ctx, "reflexWant", w.DEXMod + 5);
                        return h.DEXMod == -5 && w.ArmorClass - h.ArmorClass == w.DexToArmorClass + 5 && w.ReflexSave - h.ReflexSave == w.DEXMod + 5;
                    }),
                    Step.Attack(awake));
            if (ui)
                b = b.Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"));
            return b
                .Expect("A helpless defender's Dexterity modifier is -5 (Dex 0, DMG p.301; CMB-233)", FactIs("dexMod", -5))
                .Expect("Its AC falls by its Dexterity bonus and 5 more (CMB-233)", v =>
                {
                    int gap = FactInt(v, "acGap"), want = FactInt(v, "acWant");
                    if (gap == int.MinValue || want == int.MinValue) return ExpectResult.Inconclusive("no AC facts");
                    return gap == want ? ExpectResult.Pass("AC gap " + gap) : ExpectResult.Fail("AC gap " + gap + ", expected " + want);
                })
                .Expect("Its Reflex save falls by its Dexterity modifier and 5 more (CMB-233)", v =>
                {
                    int gap = FactInt(v, "reflexGap"), want = FactInt(v, "reflexWant");
                    if (gap == int.MinValue || want == int.MinValue) return ExpectResult.Inconclusive("no Reflex facts");
                    return gap == want ? ExpectResult.Pass("Reflex gap " + gap) : ExpectResult.Fail("Reflex gap " + gap + ", expected " + want);
                })
                .Expect("The attacks' AC terms differ by the same gap", v =>
                {
                    TraceEvent h = FirstAttack(v, attacker, sleeper, 1), w = FirstAttack(v, attacker, awake, 2);
                    int want = FactInt(v, "acWant");
                    if (h == null || w == null) return ExpectResult.Fail("missing attack (helpless " + (h != null) + ", awake " + (w != null) + ")");
                    return w.Int("ac") - h.Int("ac") == want ? ExpectResult.Pass("ac " + h.Int("ac") + " vs " + w.Int("ac"), h.Seq)
                        : ExpectResult.Fail("ac " + h.Int("ac") + " vs " + w.Int("ac") + ", expected gap " + want, h.Seq);
                })
                .Expect("The melee attack on the helpless defender is at +4 (DMG p.301; CMB-249)", v =>
                {
                    TraceEvent h = FirstAttack(v, attacker, sleeper, 1), w = FirstAttack(v, attacker, awake, 2);
                    if (h == null || w == null) return ExpectResult.Fail("missing attack (helpless " + (h != null) + ", awake " + (w != null) + ")");
                    return NetMod(h) - NetMod(w) == 4 ? ExpectResult.Pass("mod " + NetMod(h) + " vs " + NetMod(w), h.Seq)
                        : ExpectResult.Fail("mod " + NetMod(h) + " vs " + NetMod(w) + ", expected +4", h.Seq);
                })
                .Build();
        }

        // -- rules/cb-fatigued-single-penalty, -ui (CMB-066) --

        /// <summary>
        /// AI: two Scripted orc warriors attack the idle hero (a fighter 2) at (10,10): "tired" (fatigued) at (11,10) and
        /// "fresh" at (10,11). The tired orc's modifier is lower by its Strength modifier's drop only, and its AC by its
        /// Dexterity bonus's drop only. Ui: the fatigued Ui hero attacks an idle orc at (11,10) in round 1, is rested (the
        /// condition removed) at the start of round 2 and attacks again: the modifier rises by the Strength modifier's
        /// rise only.
        /// </summary>
        private static ScenarioDef FatiguedSinglePenalty(bool ui)
        {
            string id = ui ? "rules/cb-fatigued-single-penalty-ui" : "rules/cb-fatigued-single-penalty";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A fatigued Ui fighter's" : "A fatigued Scripted orc's") + " attack and AC fall by the lower Strength and Dexterity only (DMG p.301; CMB-066)")
                .Tags("rules", "conditions", "combat-basics")
                .Covers("CMB-066", "DMG p.301", "PC_NPC_PARITY")
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle);
            if (ui)
            {
                b = b.MaxRounds(2)
                    .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                    .Tweak("hero", Ready)
                    .Tweak("orc", Sturdy)
                    .StartCondition("hero", CombatConditionType.Fatigued, -1)
                    .Initiative("hero", "orc", "watcher")
                    .Turn("hero", 1,
                        Step.Assert("the fatigued hero's Strength modifier is noted", ctx =>
                        {
                            CharacterStats s = ctx.Get("hero").Stats;
                            Fact(ctx, "tiredStr", s.STRMod);
                            Fact(ctx, "tiredAttackPenalty", s.ConditionAttackPenalty);
                            return s.IsFatiguedState;
                        }),
                        Step.Attack("orc"))
                    .Turn("hero", 2,
                        Step.Assert("rested, the hero's Strength modifier is noted", ctx =>
                        {
                            CharacterController hero = ctx.Get("hero");
                            hero.RemoveCondition(CombatConditionType.Fatigued);
                            hero.Stats.IsFatigued = false;
                            Fact(ctx, "freshStr", hero.Stats.STRMod);
                            return !hero.Stats.IsFatiguedState;
                        }),
                        Step.Attack("orc"))
                    .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                    .Expect("Fatigue adds no attack penalty of its own (CMB-066)", FactIs("tiredAttackPenalty", 0))
                    .Expect("Rested, the modifier rises by the Strength modifier's rise only (DMG p.301; CMB-066)", v =>
                    {
                        TraceEvent t = FirstAttack(v, "hero", "orc", 1), f = FirstAttack(v, "hero", "orc", 2);
                        int tired = FactInt(v, "tiredStr"), fresh = FactInt(v, "freshStr");
                        if (t == null || f == null) return ExpectResult.Fail("missing attack (round 1 " + (t != null) + ", round 2 " + (f != null) + ")");
                        if (tired == int.MinValue || fresh == int.MinValue) return ExpectResult.Inconclusive("no Strength facts");
                        return NetMod(f) - NetMod(t) == fresh - tired ? ExpectResult.Pass("mod " + NetMod(t) + " -> " + NetMod(f), t.Seq)
                            : ExpectResult.Fail("mod " + NetMod(t) + " -> " + NetMod(f) + ", Str mod " + tired + " -> " + fresh, t.Seq);
                    });
            }
            else
            {
                b = b.MaxRounds(1)
                    .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Idle)
                    .Npc("tired", "orc_warrior", 11, 10, Control.Scripted)
                    .Npc("fresh", "orc_warrior", 10, 11, Control.Scripted)
                    .Tweak("hero", Ready)
                    .StartCondition("tired", CombatConditionType.Fatigued, -1)
                    .Initiative("tired", "fresh", "hero", "watcher")
                    .Turn("tired", 1,
                        Step.Assert("the two orcs' Strength, Dexterity and AC terms are noted", ctx =>
                        {
                            CharacterStats t = ctx.Get("tired").Stats, f = ctx.Get("fresh").Stats;
                            Fact(ctx, "strGap", f.STRMod - t.STRMod);
                            Fact(ctx, "acGap", f.ArmorClass - t.ArmorClass);
                            Fact(ctx, "dexAcGap", f.DexToArmorClass - t.DexToArmorClass);
                            Fact(ctx, "tiredAttackPenalty", t.ConditionAttackPenalty);
                            return t.IsFatiguedState && !f.IsFatiguedState;
                        }),
                        Step.Attack("hero"))
                    .Turn("fresh", 1, Step.Attack("hero"))
                    .Expect("Fatigue adds no attack penalty of its own (CMB-066)", FactIs("tiredAttackPenalty", 0))
                    .Expect("The fatigued orc's modifier is lower by its Strength modifier's drop only (DMG p.301; CMB-066)", v =>
                    {
                        TraceEvent t = FirstAttack(v, "tired", "hero", 1), f = FirstAttack(v, "fresh", "hero", 1);
                        int gap = FactInt(v, "strGap");
                        if (t == null || f == null) return ExpectResult.Fail("missing attack (tired " + (t != null) + ", fresh " + (f != null) + ")");
                        if (gap == int.MinValue) return ExpectResult.Inconclusive("no Strength fact");
                        return NetMod(f) - NetMod(t) == gap ? ExpectResult.Pass("mod " + NetMod(t) + " vs " + NetMod(f), t.Seq)
                            : ExpectResult.Fail("mod " + NetMod(t) + " vs " + NetMod(f) + ", Str mod gap " + gap, t.Seq);
                    })
                    .Expect("The fatigued orc's AC is lower by its Dexterity bonus's drop only (DMG p.301; CMB-066)", v =>
                    {
                        int gap = FactInt(v, "acGap"), want = FactInt(v, "dexAcGap");
                        if (gap == int.MinValue || want == int.MinValue) return ExpectResult.Inconclusive("no AC facts");
                        return gap == want ? ExpectResult.Pass("AC gap " + gap) : ExpectResult.Fail("AC gap " + gap + ", Dex-to-AC gap " + want);
                    });
            }
            return b.Build();
        }

        // -- rules/cb-coup-de-grace-adjacent-bow, -ui (CMB-249, plan item 8) --

        /// <summary>
        /// AI: a Scripted orc warrior with a longbow and 20 arrows at (10,10) delivers a coup de grace on the helpless
        /// "sleeper" (a fighter 2) at (11,10). Ui: the Ui hero (a fighter 2) with a longbow and 20 arrows at (10,10) delivers
        /// one on a helpless orc at (11,10) through the special attack menu. The coup de grace is allowed (PHB p.153: a bow or
        /// crossbow if adjacent), succeeds and spends one arrow. A far idle creature on each side keeps the fight going.
        /// </summary>
        private static ScenarioDef CoupDeGraceAdjacentBow(bool ui)
        {
            string id = ui ? "rules/cb-coup-de-grace-adjacent-bow-ui" : "rules/cb-coup-de-grace-adjacent-bow";
            string attacker = ui ? "hero" : "archer", target = ui ? "orc" : "sleeper";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted orc") + " delivers a coup de grace with a longbow on an adjacent helpless foe (PHB p.153)")
                .Tags("rules", "maneuvers", "coup-de-grace", "combat-basics")
                .Covers("CMB-249", "combat basics step 1", "PHB p.153", "DMG p.301", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Idle)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle);
            if (ui)
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                    .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                    .StartCondition("orc", CombatConditionType.Helpless, -1)
                    .Initiative("hero", "orc", "reserve", "watcher");
            }
            else
            {
                b = b.Pc("sleeper", ActorSource.Stats(() => RulesScenarios.Fighter("Sleeper", 2)), 11, 10, Control.Idle)
                    .Npc("archer", "orc_warrior", 10, 10, Control.Scripted)
                    .Tweak("archer", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                    .StartCondition("sleeper", CombatConditionType.Helpless, -1)
                    .Initiative("archer", "sleeper", "reserve", "watcher");
            }
            b = b.Turn(attacker, 1,
                    Step.Assert("the attacker holds a longbow and 20 arrows, and the coup de grace is offered", ctx =>
                    {
                        CharacterController a = ctx.Get(attacker);
                        ItemData w = a.GetEquippedMainWeapon();
                        Fact(ctx, "weapon", w != null ? w.Name : "none");
                        Fact(ctx, "arrowsBefore", Arrows(a));
                        bool offered = ctx.Gm.CanUseCoupDeGraceAttackOption(a);
                        Fact(ctx, "offered", offered);
                        return offered;
                    }),
                    Step.Maneuver(SpecialAttackType.CoupDeGrace, target),
                    Step.Assert("the arrows left are noted", ctx =>
                    {
                        Fact(ctx, "arrowsAfter", Arrows(ctx.Get(attacker)));
                        return true;
                    }));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The attacker starts with 20 arrows", FactIs("arrowsBefore", 20))
                .Expect("A coup de grace with an adjacent bow is offered (PHB p.153)", FactIs("offered", true))
                .Expect("The coup de grace step is done", Expect.StepStatus(attacker, 1, "Maneuver(CoupDeGrace", 0, "done"))
                .Expect("The coup de grace succeeds", v =>
                {
                    TraceEvent m = v.Maneuvers(attacker, SpecialAttackType.CoupDeGrace).FirstOrDefault(e => e.Str("target") == target);
                    if (m == null) return ExpectResult.Fail("no coup de grace by " + attacker);
                    return m.Bool("success") ? ExpectResult.Pass("coup de grace #" + m.Seq, m.Seq) : ExpectResult.Fail("the coup de grace was refused", m.Seq);
                })
                .Expect("It spends one arrow", FactIs("arrowsAfter", 19))
                .Expect("No refusal for a missing melee weapon", Expect.None("log", e => (e.Str("text") ?? "").IndexOf("melee weapon", StringComparison.OrdinalIgnoreCase) >= 0
                    && (e.Str("text") ?? "").IndexOf("Coup de Grace", StringComparison.OrdinalIgnoreCase) >= 0))
                .Build();
        }
    }
}
#endif
