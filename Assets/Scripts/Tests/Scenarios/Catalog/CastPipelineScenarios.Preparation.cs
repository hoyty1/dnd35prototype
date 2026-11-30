#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 15 step 6 (docs/designs/npc_spellcasting_batch15.md; SPL-015): preparation by entry. A prepared caster's
    /// list is placed by PreparationPlan's maximum matching, by id, never by position, one rule for a Ui caster and an
    /// AI-run one.
    /// <list type="bullet">
    /// <item>rules/prepare-domain-by-id (Ui): the Quick Start cleric (Healing and Good) prepares its whole list, Shield of
    /// Faith included, which the positional loader put in the 1st-level domain slot and lost; Cure Light Wounds takes that
    /// domain slot, Aid the 2nd-level one; it casts Shield of Faith on itself.</item>
    /// <item>rules/prepare-domain-by-id-ai: the same cleric, AI-run, re-prepared from a positional list with Spiritual
    /// Weapon at the 2nd-level domain index (old: refused there); by id it takes a regular slot and Aid the domain slot;
    /// with every other slot spent, the AI casts it at a dummy.</item>
    /// </list>
    /// </summary>
    public static partial class CastPipelineScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> PreparationByEntry()
        {
            yield return S("prepare-domain-by-id", () => PrepareDomainById(ui: true));
            yield return S("prepare-domain-by-id-ai", () => PrepareDomainById(ui: false));
        }

        /// <summary>The spell in <paramref name="c"/>'s first domain slot of <paramref name="level"/>, or "-".</summary>
        private static string DomainSlotSpell(CharacterController c, int level)
        {
            SpellSlot slot = c.Spellcasting != null
                ? c.Spellcasting.SpellSlots.FirstOrDefault(s => s != null && s.Level == level && s.IsDomainSlot)
                : null;
            return slot != null && slot.PreparedSpell != null ? slot.PreparedSpell.SpellId : "-";
        }

        private static int SlotsHolding(CharacterController c, string spellId)
            => c.Spellcasting == null ? 0 : c.Spellcasting.SpellSlots.Count(s => s != null && s.PreparedSpell != null && s.PreparedSpell.SpellId == spellId);

        private static ScenarioDef PrepareDomainById(bool ui)
        {
            string id = ui ? "rules/prepare-domain-by-id" : "rules/prepare-domain-by-id-ai";
            string title = ui
                ? "The Ui Quick Start cleric prepares its list by id, Shield of Faith included, and casts it (PHB p.32, p.177-178; SPL-015)"
                : "An AI-run cleric re-prepared by id from a shifted list keeps Spiritual Weapon and casts it (PHB p.32, p.177-178; SPL-015)";

            // The Quick Start list with Spiritual Weapon moved to the 2nd-level domain index (the positional loader refused it there).
            var shifted = new List<string>
            {
                SpellNames.CURE_MINOR_WOUNDS, "detect_magic_clr", SpellNames.GUIDANCE, "light_clr",
                SpellNames.CURE_LIGHT_WOUNDS, SpellNames.CURE_LIGHT_WOUNDS, SpellNames.BLESS, SpellNames.SHIELD_OF_FAITH,
                SpellNames.CURE_MODERATE_WOUNDS, SpellNames.AID, SpellNames.SPIRITUAL_WEAPON
            };

            ScenarioBuilder b = Rules(id, title)
                .Covers("SPL-015", "PHB p.32", "PHB p.177", "PHB p.178", "batch 15 step 6")
                .MaxRounds(1)
                .Pc("watch", ActorSource.Stats(() => Wizard("Prep Watcher", 1)), 1, 13, Control.Scripted)
                .Pc("cleric", ActorSource.QuickStart("Cleric"), 3, 10, ui ? Control.Ui : Control.Ai)
                .Npc("dummy", "target_dummy", 9, 10, ui ? Control.Idle : Control.Scripted) // AI twin: Scripted, for its record step
                .Tweak("watch", Sturdy)
                .Tweak("dummy", Fails)
                .Tweak("cleric", c =>
                {
                    if (!ui)
                    {
                        SpellcastingComponent sc = c.Spellcasting;
                        sc.PreparedEntries = null;
                        sc.PreparedSpellSlotIds = new List<string>(shifted);
                        sc.Init(c.Stats);
                        SpendAllBut(c, SpellNames.SPIRITUAL_WEAPON);
                    }
                    Sturdy(c);
                })
                .Initiative("watch", "cleric", "dummy")
                .Turn("watch", 1, Step.Assert("record", ctx =>
                {
                    CharacterController c = ctx.Get("cleric");
                    PreparationReport r = c.Spellcasting != null ? c.Spellcasting.LastPreparationReport : null;
                    Fact(ctx, "refused", r != null ? r.Refused.Count : -1);
                    Fact(ctx, "open", r != null ? r.OpenSlots : -1);
                    Fact(ctx, "sof.slots", SlotsHolding(c, SpellNames.SHIELD_OF_FAITH));
                    Fact(ctx, "sw.slots", SlotsHolding(c, SpellNames.SPIRITUAL_WEAPON));
                    Fact(ctx, "dom1", DomainSlotSpell(c, 1));
                    Fact(ctx, "dom2", DomainSlotSpell(c, 2));
                    RecordSlots(ctx, "cleric");
                    return true;
                }), Step.Pass());

            Step after = Step.Assert("after", ctx =>
            {
                FactSlotsSpent(ctx, "spent", "cleric");
                CharacterController c = ctx.Get("cleric");
                Fact(ctx, "sof.active", c.StatusEffectManager != null && c.StatusEffectManager.HasEffect(SpellNames.SHIELD_OF_FAITH));
                return true;
            });
            b = ui
                ? b.Turn("cleric", 1, Step.Cast(SpellNames.SHIELD_OF_FAITH, "cleric"), after)
                : b.Turn("dummy", 1, after, Step.Pass());

            b = b
                .Expect("Every listed spell is placed: none refused, no slot left open", FactsAre(("refused", 0), ("open", 0)))
                .Expect("Shield of Faith and Spiritual Weapon each hold one slot", FactsAre(("sof.slots", 1), ("sw.slots", 1)))
                .Expect("Cure Light Wounds (Healing 1) takes the 1st-level domain slot, Aid (Good 2) the 2nd-level one (PHB p.32)",
                    FactsAre(("dom1", SpellNames.CURE_LIGHT_WOUNDS), ("dom2", SpellNames.AID)));
            if (ui)
            {
                b = b
                    .Expect("The Ui cleric casts Shield of Faith once", CastEvents("cleric", SpellNames.SHIELD_OF_FAITH, 1))
                    .Expect("Shield of Faith is active and one 1st-level slot is spent", FactsAre(("sof.active", true), ("spent", "L1+1")))
                    .Expect("The Ui cast ran", Expect.StepStatus("cleric", 1, "Cast", 0, "done"));
            }
            else
            {
                b = b
                    .Expect("The AI cleric casts Spiritual Weapon once", CastEvents("cleric", SpellNames.SPIRITUAL_WEAPON, 1))
                    .Expect("Its 2nd-level slot is spent", FactIs("spent", "L2+1"));
            }
            return b.Build();
        }
    }
}
#endif
