using System.Collections;
using System.Collections.Generic;
using DND35.AI.Knowledge;
using DND35.AI.Valuation;
using UnityEngine;

/// <summary>
/// The AI's choice to ready an action (combat basics step 17, design choice D3; PHB p.160, p.170): only in three clear
/// cases, each through the catalog's ready entry (<see cref="Ready"/>: GameManager.RunAIAction or RunAIActionNow with a
/// <see cref="ReadiedAction"/>, the PC panel's entry), so every pick is inside the legal set (AiLegal.CanUse first):
/// - <see cref="ChooseSetAgainstCharge"/>: a melee creature with a weapon that can be set against a charge (PHB
///   p.116-121) facing a likely charger readies an attack for an enemy entering a square it threatens (T1);
/// - <see cref="ChooseForUnreachableFoes"/>: a creature that can reach no enemy (AI-104's ground creature facing fliers it
///   reaches from no square) and has no ranged means readies an attack for when one comes in reach (T1, the 3D threat test);
/// - <see cref="ChooseCounterspell"/>: a readied counterspell (PHB p.170) when its expected worth (batch 15's spell values,
///   in expected hit points: the chance to counter times the best spell the enemy caster could cast) is above the
///   caster's own best cast.
/// The AI never delays (D3). The set-against-charge choice is not repeated on the turn after a readied action lapsed
/// unfired (CharacterController.ReadiedActionLapsedRound), so two such creatures do not wait on each other forever. An AI
/// choice, not a rule; the enemy's prepared spells are read as the older AI code read them (omniscient until batch 17's
/// fair sight).
/// </summary>
public static class AiReadyChoice
{
    /// <summary>
    /// D3 (a): <paramref name="npc"/> holds a melee weapon that can be set against a charge, no enemy is in its reach, it
    /// cannot close and attack this turn, and an enemy on the ground could charge it (a melee foe 2 or more squares away and
    /// within twice its speed, PHB p.154): ready an attack for an enemy entering a square it threatens. Null otherwise.
    /// </summary>
    public static ReadiedAction ChooseSetAgainstCharge(GameManager gm, AIService ai, CharacterController npc)
    {
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Action, npc);
        if (!MayReady(gm, npc) || ai == null)
            return null;
        if (npc.ReadiedActionLapsedRound == gm.CurrentRoundNumber)
            return null;
        ItemData weapon = npc.GetEquippedMainWeapon();
        if (weapon == null || !weapon.CanBeSetAgainstCharge || weapon.IsRangedWeapon || npc.ElevationFeet != 0)
            return null;
        if (!ReadyRules.ThreatensAnySquare(npc) || ai.SelectGuardPassingTarget(npc, null, allowThrow: false) != null)
            return null;

        int moveSquares = Mathf.Max(0, gm.GetCurrentMoveRangeSquares(npc));
        int reachSquares = Mathf.Max(1, npc.GetCurrentNaturalReachSquares()) * (weapon.IsReachWeapon ? 2 : 1);
        CharacterController charger = null;
        foreach (CharacterController e in LivingEnemies(npc))
        {
            Sighting at = KnownPlace.Of(npc, e);
            if (!at.HasSquare)
                continue;
            int d = KnownPlace.Distance(npc, e);
            if (d - reachSquares <= moveSquares)
                return null; // it can close and attack this turn: the routine's approach does
            if (charger != null || at.ElevationFeet != 0 || (at.Kind == LocationKind.Seen && !e.CanTakeTurnActions()))
                continue;
            ItemData theirs = TargetNumbers.MainWeaponOf(npc, e);
            if (theirs != null && theirs.IsRangedWeapon)
                continue;
            int theirSpeed = Mathf.Max(0, TargetNumbers.MoveSquares(npc, e));
            if (d >= 2 && d <= 2 * theirSpeed)
                charger = e;
        }
        if (charger == null)
            return null;
        Debug.Log($"[AI][Ready] {npc.Stats.CharacterName} sets its {weapon.Name} against {charger.Stats.CharacterName}'s likely charge (D3).");
        return new ReadiedAction { Trigger = ReadyTrigger.EnemyEntersThreatenedSquare, Kind = ReadiedActionKind.Attack };
    }

    /// <summary>
    /// D3 (b), AI-104: <paramref name="npc"/> may attack no foe now, every living enemy is one it reaches from no square
    /// (AIService.ApproachCannotReach: a flier above its reach, with no attack that works from below), it has no ranged
    /// means (AIService.HasRangedMeans) and it threatens a square: ready an attack for an enemy entering a square it
    /// threatens (the 3D threat test, so a flier that dives into reach sets it off). Null otherwise.
    /// </summary>
    public static ReadiedAction ChooseForUnreachableFoes(GameManager gm, AIService ai, CharacterController npc, bool allowThrow)
    {
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Action, npc);
        if (!MayReady(gm, npc) || ai == null)
            return null;
        if (!ReadyRules.ThreatensAnySquare(npc) || ai.SelectGuardPassingTarget(npc, null, allowThrow) != null)
            return null;
        int foes = 0;
        foreach (CharacterController e in LivingEnemies(npc))
        {
            if (!ai.ApproachCannotReach(npc, e))
                return null;
            foes++;
        }
        if (foes == 0 || ai.HasRangedMeans(npc, null))
            return null;
        Debug.Log($"[AI][Ready] {npc.Stats.CharacterName} reaches none of its {foes} foe(s): it readies an attack for when one comes in reach (D3, AI-104).");
        return new ReadiedAction { Trigger = ReadyTrigger.EnemyEntersThreatenedSquare, Kind = ReadiedActionKind.Attack };
    }

    /// <summary>
    /// D3 (c), SPL-047: the readied counterspell worth most to <paramref name="npc"/>, if it is worth more than
    /// <paramref name="ownBestValue"/> (its best alternative this turn in expected hit points, never below doing nothing;
    /// asked only once a counterspell has any worth, since it scores the cast walk). Its worth against an enemy caster
    /// it could counter now (CounterspellRange.CanCounter, the rule DispelMagicService.TryResolveCounterspell uses) is the
    /// chance to counter (identify with Spellcraft, trained only, DC 15 + the spell's level, then its designated counter
    /// or the same spell, as TryResolveCounterspell tries them; else dispel magic, d20 + caster level (max +10) against
    /// 11 + the enemy's caster level; PHB p.170, p.223) times the best spell that caster could cast (SpellValue.Effect, in
    /// expected hit points). No dice are rolled here. Never while grappling (ReadyRules.StartRefusal, PHB p.156). Null
    /// when no counterspell is worth more.
    /// </summary>
    public static ReadiedAction ChooseCounterspell(GameManager gm, CharacterController npc, System.Func<float> ownBestValue, out float worth)
    {
        worth = 0f;
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Action, npc);
        if (!MayReady(gm, npc))
            return null;
        SpellcastingComponent own = npc.Spellcasting;
        if (own == null || !own.CanCastSpells || !own.HasAnyCastablePreparedSpell())
            return null;
        bool hasDispel = npc.HasDispelMagicAvailable();
        int ranks = npc.Stats.Skills != null && npc.Stats.Skills.TryGetValue("Spellcraft", out Skill sk) && sk != null ? sk.Ranks : 0;
        if (!hasDispel && ranks <= 0)
            return null; // no way to counter at all: an untrained creature cannot identify (PHB p.82)
        int spellcraft = ranks > 0 ? npc.Stats.GetSkillBonus("Spellcraft") : 0;
        int casterLevel = Mathf.Max(1, npc.Stats.GetCasterLevel());

        List<CharacterController> all = KnowledgeService.KnownTo(npc);
        CharacterController best = null;
        float bestWorth = 0f;
        foreach (CharacterController e in LivingEnemies(npc))
        {
            SpellcastingComponent theirs = e.Spellcasting;
            if (e.Stats == null || !e.Stats.IsSpellcaster || theirs == null || !theirs.CanCastSpells)
                continue;
            if (!DND35.Magic.CounterspellRange.CanCounter(npc, e))
                continue;
            List<SpellData> castable = theirs.GetCastablePreparedSpells();
            if (castable == null || castable.Count == 0)
                continue;
            int enemyLevel = Mathf.Max(1, e.Stats.GetCasterLevel());
            float pDispel = hasDispel ? ChanceAtLeast(11 + enemyLevel - Mathf.Min(casterLevel, 10)) : 0f;
            float top = 0f;
            float pCounterAtTop = 0f;
            var seen = new HashSet<string>();
            foreach (SpellData spell in castable)
            {
                if (spell == null || string.IsNullOrEmpty(spell.SpellId) || !seen.Add(spell.SpellId))
                    continue;
                float value = SpellValue.Effect(spell, e, null, all, null, out string _);
                if (value <= top)
                    continue;
                float pId = ranks > 0 && CastComponentRules.CanBeIdentifiedBy(npc, e, spell, null, null) ? ChanceAtLeast(15 + spell.SpellLevel - spellcraft) : 0f;
                string designated = DND35.Magic.DesignatedCounterPairs.GetDesignatedCounter(spell.SpellId);
                bool canCounterIdentified = (designated != null && npc.HasSpellAvailableForCounter(designated))
                                            || npc.HasSpellAvailableForCounter(spell.SpellId);
                float pSame = canCounterIdentified ? pId : 0f;
                top = value;
                pCounterAtTop = pSame + (1f - pSame) * pDispel;
            }
            float w = top * pCounterAtTop;
            if (w > bestWorth)
            {
                bestWorth = w;
                best = e;
            }
        }
        worth = bestWorth;
        if (best == null || bestWorth <= 0f)
            return null;
        float alternative = ownBestValue != null ? Mathf.Max(0f, ownBestValue()) : 0f;
        if (bestWorth <= alternative)
            return null;
        Debug.Log($"[AI][Ready] {npc.Stats.CharacterName} readies a counterspell against {best.Stats.CharacterName}: worth {bestWorth:0.0} over its own best choice {alternative:0.0} (D3, SPL-047).");
        return new ReadiedAction { Trigger = ReadyTrigger.CreatureCasts, Kind = ReadiedActionKind.Counterspell, Watched = best };
    }

    /// <summary>Runs the catalog's ready entry for <paramref name="npc"/> with <paramref name="readied"/> (the AI's routines yield it).</summary>
    public static IEnumerator Ready(GameManager gm, CharacterController npc, ReadiedAction readied, ActionOutcome o)
        => gm.RunAIAction(ContextFor(npc, readied), o);

    /// <summary>The ready entry run at once (a synchronous AI site: the cast funnel's counterspell).</summary>
    public static ActionOutcome ReadyNow(GameManager gm, CharacterController npc, ReadiedAction readied)
        => gm.RunAIActionNow(ContextFor(npc, readied));

    private static ActionContext ContextFor(CharacterController npc, ReadiedAction readied)
    {
        ActionContext ctx = ActionContext.For(ActionIds.Ready, npc, ActorSource.AI);
        ctx.CoreRequest = readied;
        ctx.Spell = readied != null ? readied.Spell : null;
        return ctx;
    }

    /// <summary>The ready entry is in <paramref name="npc"/>'s legal set now (ReadyRules.StartRefusal through ActorActionSet).</summary>
    private static bool MayReady(GameManager gm, CharacterController npc)
        => gm != null && npc != null && npc.Stats != null && npc.ReadiedAction == null && AiLegal.CanUse(npc, ActionIds.Ready, gm);

    /// <summary>The chance a d20 roll is at least <paramref name="need"/> (a natural 1 or 20 is no automatic result on a check).</summary>
    private static float ChanceAtLeast(int need) => Mathf.Clamp01((21 - need) / 20f);

    private static IEnumerable<CharacterController> LivingEnemies(CharacterController npc)
    {
        foreach (CharacterController c in KnowledgeService.KnownTo(npc))
        {
            if (c == null || c.Stats == null || c.Stats.IsDead || c.IsRemovedFromPlay || ReferenceEquals(c, npc))
                continue;
            if (TargetNumbers.OutOfFight(npc, c) || !TeamUtility.IsEnemy(npc, c))
                continue;
            yield return c;
        }
    }
}
