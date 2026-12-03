using System.Collections.Generic;
using System.Globalization;
using DND35.AI;
using DND35.AI.Profiles;
using UnityEngine;

/// <summary>
/// The AI's preferred-range rules (batch 15 step 2, AI-038; docs/designs/npc_spellcasting_batch15.md step 2 and
/// "Composition with batch 14"). An AI choice, not a rule: no D&amp;D rule says where a creature stands.
/// <para>Three profiles carry a fixed preferred range in <see cref="MovementPreferences.PreferredRangeSquares"/>:
/// <see cref="SpellcasterAIProfile"/> itself (6 squares, its casting distance), its subclass <see cref="VampireAIProfile"/>
/// (2) and <see cref="DragonAIProfile"/> (2). That range is a distance to cast or attack from, so it means something only
/// when the creature fights from range. On a melee routine (the aggressive or defensive melee turn, or the dragon's own
/// routine, whose move is the approach to its melee attack), or on the ranged routine with nothing to use at range
/// (<see cref="HasRangedMeans"/>: no ranged weapon that can shoot and no castable combat spell with a range beyond touch,
/// the turn's own routing test, AIService.HasRangedMeans), <see cref="ProfilePreferredRange"/> reports
/// the creature's reach instead (<see cref="ReachSquares"/>), so it closes in and attacks where it held at the fixed
/// range and could neither attack nor cast (AI-038: the ogre mage, a Spellcaster-archetype Warrior without spells). With
/// the reach as its range, an adjacent cell of a reach-1 creature scores best (the threaten bonus no longer ties with a
/// 2-square cell, the vampire's and the dragon's old tie). Every other profile keeps its range unchanged (the Evoker,
/// Necromancer, Healer and Lich are Ranged Roles; the Abjurer is unused).</para>
/// <para>Every read of a profile's preferred range in the AI goes through it (AIService.EvaluateMovementOptions,
/// AIService.TryTakeTacticalFiveFootStep, AiOutOfReach.ApproachRangeSquares, AIProfile.ScoreTarget); batch 14's
/// AiBlend.PreferredRange takes it as its legacy input, and the personality term is unchanged. ScoreTarget's read is routed
/// for uniformity only: it runs for a Ranged combat style, and no fixed-range profile has that style today, so it changes
/// nothing. AiOutOfReach's ranged-weapon and throw branches keep the fixed range when the weapon can attack (a range the
/// creature can attack from is kept) and ask this helper only otherwise. AI-run party members take
/// the NPC turn path, so they use it too (their behaviour is AggressiveMelee, GameManager.GetNPCBehaviorForAI). No PC
/// rule reads it.</para>
/// </summary>
public static class AiRangeRules
{
    /// <summary>The decision-trace site of a reach that replaces a fixed range (outside the hash; one row per turn).</summary>
    public const string TraceSite = "Range.ProfilePreferred";

    /// <summary>
    /// The preferred range of <paramref name="actor"/> under <paramref name="profile"/> in squares, its behaviour read from
    /// the GameManager (an NPC's spawn behaviour; AggressiveMelee for a party member).
    /// </summary>
    public static int ProfilePreferredRange(CharacterController actor, AIProfile profile)
    {
        GameManager gm = GameManager.Instance;
        NPCAIBehavior behavior = gm != null && actor != null ? gm.GetNPCBehaviorForAI(actor) : NPCAIBehavior.AggressiveMelee;
        return ProfilePreferredRange(actor, profile, behavior);
    }

    /// <summary>
    /// The preferred range of <paramref name="actor"/> under <paramref name="profile"/> running the routine
    /// <paramref name="behavior"/> selects: the profile's Movement.PreferredRangeSquares, except that a profile with a fixed
    /// range (<see cref="HasFixedPreferredRange"/>) reports <see cref="ReachSquares"/> when <see cref="UsesReach"/> says so.
    /// 0 without a profile or its movement preferences.
    /// </summary>
    public static int ProfilePreferredRange(CharacterController actor, AIProfile profile, NPCAIBehavior behavior)
    {
        int fixedRange = profile != null && profile.Movement != null ? profile.Movement.PreferredRangeSquares : 0;
        if (fixedRange <= 0 || actor == null || actor.Stats == null || !HasFixedPreferredRange(profile))
            return fixedRange;
        if (!UsesReach(actor, profile, behavior, out string reason))
            return fixedRange;
        int reach = ReachSquares(actor);
        if (reach != fixedRange && AiDecisionTrace.HasOpenTurn(actor) && !AiDecisionTrace.HasDecision(actor, TraceSite))
            AiDecisionTrace.Record(actor, TraceSite, reach.ToString(CultureInfo.InvariantCulture),
                fixedRange.ToString(CultureInfo.InvariantCulture), reach - fixedRange, reason);
        return reach;
    }

    /// <summary>
    /// The profiles whose preferred range is a fixed distance set by the profile (AI-038): exactly
    /// <see cref="SpellcasterAIProfile"/> (not its Ranged-Role subclasses), <see cref="VampireAIProfile"/> and
    /// <see cref="DragonAIProfile"/>.
    /// </summary>
    public static bool HasFixedPreferredRange(AIProfile profile)
        => profile != null && (profile.GetType() == typeof(SpellcasterAIProfile) || profile is VampireAIProfile || profile is DragonAIProfile);

    /// <summary>
    /// Whether the routine <paramref name="behavior"/> selects for <paramref name="profile"/> is a melee routine: the dragon's
    /// own routine (its move closes to its melee attack; it casts and breathes from where it stands or from its breath
    /// square), or any profile routine that does not route to the ranged turn (AIService.RoutesToRangedTurn: the aggressive
    /// and defensive melee turns).
    /// </summary>
    public static bool RunsMeleeRoutine(AIProfile profile, NPCAIBehavior behavior)
        => profile is DragonAIProfile || !AIService.RoutesToRangedTurn(behavior, profile);

    /// <summary>
    /// Whether a fixed-range profile reports the reach: on a melee routine (<see cref="RunsMeleeRoutine"/>), or on the ranged
    /// routine with nothing to use at range (<see cref="HasRangedMeans"/> false). <paramref name="reason"/> names the case.
    /// </summary>
    public static bool UsesReach(CharacterController actor, AIProfile profile, NPCAIBehavior behavior, out string reason)
    {
        if (RunsMeleeRoutine(profile, behavior))
        {
            reason = "melee routine";
            return true;
        }
        if (!HasRangedMeans(actor))
        {
            reason = "ranged routine, no ranged weapon or castable spell beyond touch";
            return true;
        }
        reason = null;
        return false;
    }

    /// <summary>
    /// Whether <paramref name="actor"/> has something to use at range, by the test the turn routes on
    /// (AIService.HasRangedMeans, AI-003): a ranged weapon in hand that can shoot or a throwable melee weapon
    /// (<see cref="AIProfile.HasUsableRangedWeapon"/>), or a castable spell with a combat effect
    /// (<see cref="AIProfile.IsCastFirstCandidate"/>) whose range is beyond touch (over 1 square,
    /// CasterLevelRules.RangeSquares), a usable spell-like ability's too (at its caster level; batch 16 step 16). Touch and
    /// personal spells do not count.
    /// </summary>
    public static bool HasRangedMeans(CharacterController actor)
    {
        if (actor == null || actor.Stats == null)
            return false;
        if (AIProfile.HasUsableRangedWeapon(actor))
            return true;
        // A spell-like ability with a combat effect and a range beyond touch, at the ability's caster level (batch 16 step 16).
        if (actor.Stats.SpellLikeAbilities != null && actor.Stats.SpellLikeAbilities.Count > 0)
        {
            List<SpellData> abilities = AiSpellLikeCandidates.Candidates(actor, false, out _);
            for (int i = 0; i < abilities.Count; i++)
            {
                if (AIProfile.IsCastFirstCandidate(abilities[i]) && AiItemCastCandidates.RangeSquaresFor(actor, abilities[i]) > 1)
                    return true;
            }
        }
        if (!actor.Stats.IsSpellcaster)
            return false;
        SpellcastingComponent spellcasting = actor.Spellcasting;
        List<SpellData> castable = spellcasting != null ? spellcasting.GetCastablePreparedSpells() : null;
        if (castable == null)
            return false;
        for (int i = 0; i < castable.Count; i++)
        {
            SpellData spell = castable[i];
            if (AIProfile.IsCastFirstCandidate(spell) && CasterLevelRules.RangeSquares(actor, spell) > 1)
                return true;
        }
        return false;
    }

    /// <summary>
    /// The farthest distance in squares at which <paramref name="actor"/> can make a melee attack with the melee weapon in
    /// hand, or with its natural attacks or unarmed strike when it holds none (CharacterController.CanMeleeAttackDistance:
    /// natural reach by size, a reach weapon's reach; PHB p.112, p.137). At least 1. The approach to melee
    /// (AiOutOfReach.ApproachRangeSquares) uses the same distance.
    /// </summary>
    public static int ReachSquares(CharacterController actor)
    {
        if (actor == null || actor.Stats == null)
            return 1;
        ItemData weapon = actor.GetEquippedMainWeapon();
        ItemData melee = weapon != null && weapon.WeaponCat == WeaponCategory.Melee ? weapon : null;
        int best = 1;
        for (int d = 1; d <= 6; d++)
            if (actor.CanMeleeAttackDistance(d, melee))
                best = d;
        return best;
    }
}
