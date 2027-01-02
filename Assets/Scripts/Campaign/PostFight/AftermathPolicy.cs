using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The help that needs no thought (gameplay loop step 31): each round every member who can act gives first aid to whoever is worst
/// off, the best healer first. Who would be dead after one more round is cured by a spell instead, or by a potion when nobody
/// has one. The scenario harness plays every minute after a fight by it, and the player's window uses it for "Help until
/// everyone is stable". A choice, no rule.
/// </summary>
public sealed class AftermathPolicy : IAftermathDecider
{
    public static readonly AftermathPolicy Instance = new AftermathPolicy();

    private AftermathPolicy() { }

    public bool IsSynchronous => true;

    public void Begin() { }

    public void PlayRound(GameManager gm, AftermathRound round, Action done)
    {
        foreach (CharacterController patient in round.InNeed)
            Help(round, patient);
        done();
    }

    private static void Help(AftermathRound round, CharacterController patient)
    {
        // A casting can be lost, by a deafened healer for one: then the next healer casts, and the others give first aid.
        while (RoundsToLive(patient) <= 1 && CureBySpell(Helpers(round, patient), patient, ctx => round.Act(ctx)))
            if (!AftermathRound.NeedsHelp(patient))
                return;
        // A potion takes a round to get out and a full round to give (PHB p.142, DMG p.229), so it is begun a round earlier.
        if (RoundsToLive(patient) <= 2 && patient.IsUnconscious && !Helpers(round, patient).Any(h => CuresOf(h).Any())
            && CureByPotion(Helpers(round, patient), patient, ctx => round.Act(ctx)) && !AftermathRound.NeedsHelp(patient))
            return;
        foreach (CharacterController helper in Helpers(round, patient).OrderByDescending(h => HealSkillRules.BonusAgainst(h, HealSkillRules.FirstAidDcFor(patient))))
        {
            if (!AftermathRound.NeedsHelp(patient))
                return;
            round.Act(FirstAid(helper, patient));
        }
    }

    /// <summary>In how many rounds he is dead if every roll fails.</summary>
    private static int RoundsToLive(CharacterController patient)
    {
        int loss = (patient.CurrentHPState == HPState.Dying ? 1 : 0) + (BleedingRules.IsBleeding(patient) ? BleedingRules.HitPointsPerRound : 0);
        return loss == 0 ? int.MaxValue : (patient.Stats.CurrentHP + 10 + loss - 1) / loss;
    }

    /// <summary>Not one whom the strain would leave dying himself (PHB p.145).</summary>
    private static List<CharacterController> Helpers(AftermathRound round, CharacterController patient)
        => round.Free.Where(h => !h.StrenuousActWouldLeaveDying() && (h != patient || BleedingRules.IsBleeding(h))).ToList();

    // ── The means, for the player's window and for a campaign test's breaks too ─────────────────────────────

    internal static ActionContext FirstAid(CharacterController helper, CharacterController patient) => ActionContext.For(ActionIds.FirstAid, helper, ActorSource.AI, patient);

    /// <summary>The cure spells <paramref name="healer"/> can cast now, conversions included, the lowest first.</summary>
    internal static IEnumerable<SpellData> CuresOf(CharacterController healer)
    {
        if (healer.Spellcasting == null)
            return Enumerable.Empty<SpellData>();
        List<SpellData> ready = healer.Spellcasting.GetCastablePreparedSpells();
        return ready.Concat(AiConversionPlanner.Candidates(healer, ready)).Where(s => s.EffectType == SpellEffectType.Healing && s.Energy == SpellEnergy.Positive).OrderBy(s => s.SpellLevel);
    }

    internal static ActionContext CastCure(CharacterController healer, SpellData cure, CharacterController patient)
    {
        ActionContext ctx = ActionContext.For(ActionIds.CastSpell, healer, ActorSource.AI, patient);
        ctx.CoreRequest = SpellCastRequest.ForCamp(healer, patient, cure, SpellCastRequest.AiMetamagicFor(cure), SpellCastRequest.AiSourceFor(healer, cure), null);
        return ctx;
    }

    /// <summary>The best healing potion out of <paramref name="giver"/>'s own pack for <paramref name="patient"/>, or null.</summary>
    internal static ActionContext GivePotion(CharacterController giver, CharacterController patient)
    {
        int at = AiConsumableChooser.BestHealingPotion(giver, patient.Stats, out _);
        if (at < 0)
            return null;
        ActionContext ctx = ActionContext.For(ActionIds.UseItem, giver, ActorSource.AI, patient);
        ctx.Item = giver.InventoryComp.CharacterInventory.GeneralSlots[at];
        ctx.InventoryIndex = at;
        return ctx;
    }

    /// <summary>The first cure that <paramref name="act"/> does not refuse; it returns the reason or null.</summary>
    internal static bool CureBySpell(IEnumerable<CharacterController> healers, CharacterController patient, Func<ActionContext, string> act)
        => healers.Any(healer => CuresOf(healer).ToList().Any(cure => act(CastCure(healer, cure, patient)) == null));

    internal static bool CureByPotion(IEnumerable<CharacterController> givers, CharacterController patient, Func<ActionContext, string> act)
        => givers.Select(giver => GivePotion(giver, patient)).Where(ctx => ctx != null).OrderBy(ctx => ctx.Actor.IsHoldingRetrievedItem(ctx.Item) ? 0 : 1).Any(ctx => act(ctx) == null);
}
