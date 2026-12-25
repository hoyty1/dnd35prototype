using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// D&D 3.5 Threat System - Attacks of Opportunity
// ============================================================================
//
// Rules implemented:
// 1. Characters threaten all squares within their reach (default 1 = 8 adjacent)
// 2. Moving OUT of a threatened square provokes an AoO
// 3. Each character gets 1 AoO per round (Combat Reflexes: 1 + DEX mod)
// 4. 5-foot step does NOT provoke AoOs
// 5. AoO is a free melee attack resolved immediately
// ============================================================================

/// <summary>
/// Stores info about a single AoO that would be provoked during movement.
/// </summary>
[System.Serializable]
public class AoOThreatInfo
{
    /// <summary>The enemy character that would make the AoO.</summary>
    public CharacterController Threatener;

    /// <summary>The square the mover is leaving that provokes this AoO.</summary>
    public Vector2Int ProvokedAtSquare;

    /// <summary>Index in the path where this AoO is provoked.</summary>
    public int PathIndex;

    public AoOThreatInfo(CharacterController threatener, Vector2Int square, int pathIndex)
    {
        Threatener = threatener;
        ProvokedAtSquare = square;
        PathIndex = pathIndex;
    }

    public override string ToString()
    {
        return $"{Threatener.Stats.CharacterName} (at [{ProvokedAtSquare.x},{ProvokedAtSquare.y}])";
    }
}

/// <summary>What an attack of opportunity is made with (ThreatSystem.ResolveAoOAttack; combat basics step 8, CMB-194).</summary>
public enum AoOAttackKind
{
    /// <summary>The creature is not armed: no attack of opportunity.</summary>
    None,
    /// <summary>A held melee weapon, or with no weapon in hand the attack a creature with no weapon makes (its primary natural attack, else an unarmed strike).</summary>
    Weapon,
    /// <summary>The primary natural attack of a creature that holds only a ranged weapon.</summary>
    Natural,
    /// <summary>An unarmed strike by a creature with Improved Unarmed Strike that holds only a ranged weapon.</summary>
    UnarmedStrike,
    /// <summary>The melee touch that delivers the charge the creature holds (PHB p.141).</summary>
    HeldCharge
}

/// <summary>
/// Result of an AoO-aware pathfinding query.
/// Contains both the path and a list of AoOs that would be provoked.
/// </summary>
public class AoOPathResult
{
    /// <summary>The computed path (list of cells from start to destination, excluding start).</summary>
    public List<Vector2Int> Path = new List<Vector2Int>();

    /// <summary>AoOs that would be provoked along this path.</summary>
    public List<AoOThreatInfo> ProvokedAoOs = new List<AoOThreatInfo>();

    /// <summary>True if the path would provoke at least one AoO.</summary>
    public bool ProvokesAoOs => ProvokedAoOs.Count > 0;

    /// <summary>Get a distinct list of enemy names that would get AoOs.</summary>
    public List<string> GetThreateningEnemyNames()
    {
        var names = new HashSet<string>();
        foreach (var aoo in ProvokedAoOs)
            names.Add(aoo.Threatener.Stats.CharacterName);
        return new List<string>(names);
    }
}

/// <summary>
/// Static utility class for D&D 3.5 threat and Attack of Opportunity calculations.
/// Tracks AoO usage per character and provides threat queries.
/// </summary>
public static class ThreatSystem
{
    /// <summary>
    /// Whether an ordinary Console line would be shown (the scenario harness's fast mode filters them). The path search and
    /// the threat analysis write a line for every square a move choice weighs, so they build its text only then.
    /// </summary>
    internal static bool LogLinesShown => Debug.unityLogger.IsLogTypeAllowed(LogType.Log);

    // ========================================================================
    // THREAT QUERIES
    // ========================================================================

    /// <summary>
    /// Get all squares threatened by a character based on their reach, for a Medium space on the ground (the band a
    /// walker stands in; batch 16 step 4: a threatener on the ground threatens exactly the squares it always did, one in
    /// the air the squares it reaches down to). Callers that know who stands in the square ask
    /// <see cref="GetThreatenedSquaresAgainst"/>.
    /// </summary>
    /// <param name="character">The threatening character.</param>
    /// <returns>Set of grid coordinates that this character threatens.</returns>
    public static HashSet<Vector2Int> GetThreatenedSquares(CharacterController character)
        => GetThreatenedSquares(character, log: true);

    /// <summary>
    /// <see cref="GetThreatenedSquares(CharacterController)"/>, with its diagnostic Debug.Log lines only when
    /// <paramref name="log"/> is true. The AI knowledge facts (KnowledgeFacts, batch 14 step 2) pass false: they ask per
    /// candidate target on every decision, and a Console line each time would cost decision time.
    /// </summary>
    public static HashSet<Vector2Int> GetThreatenedSquares(CharacterController character, bool log)
        => GetThreatenedSquaresAtGap(character, VerticalGeometry.VerticalGapToBandSquares(character, 0, VerticalGeometry.GroundBandHeightFeet), log);

    /// <summary>
    /// The squares <paramref name="character"/> threatens for a creature of <paramref name="mover"/>'s size at
    /// <paramref name="mover"/>'s elevation (batch 16 step 4, DR10): threat at the mover's height. Every query that names the
    /// creature in the square reads this one (<see cref="IsSquareThreatened"/>, <see cref="GetThreateningEnemies"/>,
    /// <see cref="GetSquaresThreatenedByEnemies"/>, <see cref="CrawlArrivalThreateners"/>, the knowledge facts), so a flier
    /// above a ground creature's reach is not threatened by it, for PCs and NPCs alike. Both on the ground, it is
    /// <see cref="GetThreatenedSquares(CharacterController, bool)"/>.
    /// </summary>
    public static HashSet<Vector2Int> GetThreatenedSquaresAgainst(CharacterController character, CharacterController mover, bool log = false)
    {
        if (mover == null)
            return GetThreatenedSquares(character, log);
        return GetThreatenedSquaresAtGap(character, VerticalGeometry.VerticalGapSquares(character, mover), log);
    }

    /// <summary>
    /// The squares <paramref name="character"/> threatens for a space <paramref name="heightFeet"/> tall whose bottom is at
    /// <paramref name="bottomFeet"/> (a mover's height along its path, batch 16 step 4).
    /// </summary>
    public static HashSet<Vector2Int> GetThreatenedSquaresAt(CharacterController character, int bottomFeet, float heightFeet, bool log = false)
        => GetThreatenedSquaresAtGap(character, VerticalGeometry.VerticalGapToBandSquares(character, bottomFeet, heightFeet), log);

    /// <summary>
    /// The threat core: the squares <paramref name="character"/> threatens for a space whose vertical distance from its own
    /// is <paramref name="verticalGapSquares"/> (DR10's V; 0 when they overlap in height). A square is threatened when the
    /// three-dimensional count from a square of the threatener's space (<see cref="VerticalGeometry.Combine"/>: the larger of
    /// the horizontal count and V up to 2 squares, the 5-10-5 count beyond across a height; delegated RAW reading DR10, GRID-008's
    /// vertical half fixed in batch 16 step 4, its horizontal half open) lies in
    /// its melee reach band (<see cref="CharacterController.GetMeleeMinAttackDistance"/> to
    /// <see cref="CharacterController.GetMeleeMaxAttackDistance"/>), the band <see cref="CharacterController.CanMeleeAttackDistance"/>
    /// tests for an attack. With V = 0 the rings and the own-square rule are exactly the ground rules.
    /// </summary>
    public static HashSet<Vector2Int> GetThreatenedSquaresAtGap(CharacterController character, int verticalGapSquares, bool log)
    {
        log = log && LogLinesShown;
        var threatened = new HashSet<Vector2Int>();
        if (!CanThreatenAnything(character, log)) return threatened;

        int minThreatDistance = character.GetMeleeMinAttackDistance();
        int maxThreatDistance = character.GetMeleeMaxAttackDistance();
        List<Vector2Int> occupiedSquares = character.GetOccupiedSquares();
        int v = Mathf.Max(0, verticalGapSquares);
        if (v > maxThreatDistance)
        {
            if (log) Debug.Log($"[ThreatSystem] {character.Stats.CharacterName} threatens 0 squares at a vertical distance of {v} (reach {maxThreatDistance})");
            return threatened;
        }

        // Threat ring(s) are measured with Chebyshev distance (diagonals = 1)
        // from every square occupied by the creature footprint; across heights the count is DR10's (batch 16 step 4).
        for (int i = 0; i < occupiedSquares.Count; i++)
        {
            Vector2Int origin = occupiedSquares[i];
            for (int dx = -maxThreatDistance; dx <= maxThreatDistance; dx++)
            {
                for (int dy = -maxThreatDistance; dy <= maxThreatDistance; dy++)
                {
                    Vector2Int target = new Vector2Int(origin.x + dx, origin.y + dy);
                    int distance = VerticalGeometry.Combine(SquareGridUtils.GetChebyshevDistance(origin, target), v, chebyshev: true);
                    if (distance >= minThreatDistance && distance <= maxThreatDistance)
                        threatened.Add(target);
                }
            }
        }

        // The creature's own squares: you can attack into your own square (PHB p.149), and you threaten every
        // square you can attack into (PHB p.137), so a creature sharing one of them (after a pin release,
        // CMB-089) is threatened, and leaving it provokes. Owner ruling 2026-10-08 (CMB-131). The same test as
        // CharacterController.CanMeleeAttackDistance(0): only with a weapon that can attack an adjacent foe, not
        // a reach weapon (PHB p.113). A swarm does not threaten creatures in its square (MM p.316; its other
        // threat is CMB-123). Above or below the threatener's space (V > 0), its own squares are at distance V like
        // any other square (batch 16 step 4, DR10).
        bool threatensOwnSquares = v == 0
            ? minThreatDistance <= 1 && !character.Stats.IsSwarm
            : v >= minThreatDistance && v <= maxThreatDistance && !character.Stats.IsSwarm;
        for (int i = 0; i < occupiedSquares.Count; i++)
        {
            if (threatensOwnSquares)
                threatened.Add(occupiedSquares[i]);
            else
                threatened.Remove(occupiedSquares[i]);
        }

        Vector2Int basePos = character.GridPosition;
        if (log) Debug.Log($"[ThreatSystem] {character.Stats.CharacterName} threatens {threatened.Count} squares from footprint base ({basePos.x},{basePos.y}) at Chebyshev distances {minThreatDistance}-{maxThreatDistance} (melee weapon equipped)"
            + (v > 0 ? $" at a vertical distance of {v}" : string.Empty));
        return threatened;
    }

    /// <summary>
    /// The one "can threaten at all" predicate (CMB-082), shared by the threatened squares (<see cref="GetThreatenedSquaresAtGap"/>)
    /// and the per-target test of flanking, AoO targeting, aid another (CharacterController.ThreatensWith) and the AI
    /// (CombatUtils.CanThreatenTargetFromPosition): a living creature that is armed in the PHB p.139 sense
    /// (CharacterController.IsArmedAgainstUnarmedAttacks: a melee weapon, Improved Unarmed Strike, a natural weapon or a
    /// held touch charge; combat basics step 8, CMB-268) and has no condition whose row sets PreventsThreatening (helpless,
    /// paralyzed, unconscious, stunned, dazed, grappled, pinned and the other rows of ConditionRules). An unarmed creature
    /// threatens nothing (PHB p.137), nor does one holding only a ranged weapon unless it is armed otherwise (a monk or a
    /// natural-weapon creature with a bow threatens with its unarmed strike or natural weapon, at its natural reach). PHB
    /// p.137 and p.153 tie flanking to threatening, so a creature that threatens nothing gives no flank. Where it threatens
    /// is the reach band and the vertical gap of the callers (batch 16 step 4, DR10).
    /// </summary>
    public static bool CanThreatenAnything(CharacterController character, bool log = false)
    {
        if (character == null || character.Stats == null || character.Stats.IsDead)
            return false;

        // Only an armed creature threatens squares (PHB p.137, p.139).
        if (!character.IsArmedAgainstUnarmedAttacks())
        {
            if (log) Debug.Log($"[ThreatSystem] {character.Stats.CharacterName} is not armed (no melee weapon, Improved Unarmed Strike, natural weapon or held charge) — threatens 0 squares (PHB p.137, p.139)");
            return false;
        }

        return !ConditionsPreventThreatening(character, log);
    }

    /// <summary>True when one of <paramref name="character"/>'s conditions sets PreventsThreatening (ConditionRules).</summary>
    public static bool ConditionsPreventThreatening(CharacterController character, bool log = false)
    {
        if (character == null || character.Stats == null || character.Stats.ActiveConditions == null)
            return false;

        for (int i = 0; i < character.Stats.ActiveConditions.Count; i++)
        {
            CombatConditionType activeType = ConditionRules.Normalize(character.Stats.ActiveConditions[i].Type);
            ConditionDefinition def = ConditionRules.GetDefinition(activeType);
            if (def.PreventsThreatening)
            {
                if (log && activeType == CombatConditionType.Grappled)
                    Debug.Log($"[ThreatSystem] {character.Stats.CharacterName} is grappled and threatens 0 squares.");
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Check if a specific square is threatened by any enemy of the given character.
    /// </summary>
    /// <param name="square">The square to check.</param>
    /// <param name="mover">The character who would be moving (used to determine who is an enemy).</param>
    /// <param name="allCharacters">All characters in the combat.</param>
    /// <returns>True if any living enemy threatens this square.</returns>
    public static bool IsSquareThreatened(Vector2Int square, CharacterController mover, List<CharacterController> allCharacters)
    {
        if (mover == null || mover.Stats == null)
        {
            Debug.LogWarning($"[ThreatSystem] IsSquareThreatened called with invalid mover at ({square.x},{square.y}).");
            return false;
        }

        if (allCharacters == null || allCharacters.Count == 0)
            return false;

        foreach (var character in allCharacters)
        {
            if (character == null || character == mover) continue;
            if (character.Stats == null || character.Stats.IsDead) continue;
            if (character.Team == mover.Team) continue; // Same team

            // Threat at the mover's height (batch 16 step 4, DR10), with line of effect to the mover there: a creature
            // threatens only squares it can attack into, and total cover rules that out (PHB p.137, p.151; combat basics
            // step 9 review), as GetThreateningEnemies reads it.
            if (GetThreatenedSquaresAgainst(character, mover, log: true).Contains(square) && HasLineOfEffectAt(character, mover, square))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Get which enemies threaten a specific square.
    /// </summary>
    /// <param name="square">The square to check.</param>
    /// <param name="mover">The character moving (determines who is an enemy).</param>
    /// <param name="allCharacters">All characters in combat.</param>
    /// <returns>List of enemy characters that threaten this square.</returns>
    public static List<CharacterController> GetThreateningEnemies(Vector2Int square, CharacterController mover, List<CharacterController> allCharacters)
    {
        var threateners = new List<CharacterController>();
        var seenThreateners = new HashSet<CharacterController>();

        if (mover == null || mover.Stats == null)
        {
            Debug.LogWarning($"[ThreatSystem] GetThreateningEnemies called with invalid mover at ({square.x},{square.y}).");
            return threateners;
        }

        if (allCharacters == null || allCharacters.Count == 0)
            return threateners;

        foreach (var character in allCharacters)
        {
            if (character == null || character == mover) continue;
            if (character.Stats == null || character.Stats.IsDead) continue;
            if (character.Team == mover.Team) continue;

            // Threat at the mover's height (batch 16 step 4, DR10).
            if (GetThreatenedSquaresAgainst(character, mover, log: true).Contains(square) && seenThreateners.Add(character))
            {
                // Resilient Sphere blocks threat across the barrier
                if (ResilientSphereAreaEffect.DoesSphereBlockInteraction(character, mover))
                    continue;
                // No attack on a creature with total cover (PHB p.151; combat basics step 9, R10): the mover where it
                // stands when the square is in its space, else with its space at the square (an AI weighs one).
                if (!HasLineOfEffectAt(character, mover, square))
                    continue;

                threateners.Add(character);
            }
        }

        if (threateners.Count > 0)
        {
            Debug.Log($"[ThreatSystem] Square ({square.x},{square.y}) threatened by: {string.Join(", ", threateners.ConvertAll(c => c != null && c.Stats != null ? c.Stats.CharacterName : "<unknown>"))}");
        }

        return threateners;
    }

    /// <summary>
    /// Estimate expected incoming damage if attacker performs a ranged attack while threatened.
    /// This is intended for AI risk assessment and does not guarantee exact combat outcome.
    /// </summary>
    public static float CalculateExpectedAoODamageForRangedAttack(CharacterController attacker, List<CharacterController> threateningEnemies = null,
        bool alreadyFiltered = false)
    {
        if (attacker == null || attacker.Stats == null || attacker.Stats.IsDead)
            return 0f;

        if (threateningEnemies == null)
        {
            GameManager gm = GameManager.Instance;
            List<CharacterController> allCharacters = gm != null ? gm.GetAllCharactersForAI() : null;
            threateningEnemies = GetThreateningEnemies(attacker.GridPosition, attacker, allCharacters);
        }

        if (threateningEnemies == null || threateningEnemies.Count == 0)
            return 0f;

        float totalExpectedDamage = 0f;

        for (int i = 0; i < threateningEnemies.Count; i++)
        {
            CharacterController enemy = threateningEnemies[i];
            if (enemy == null || enemy.Stats == null)
                continue;

            // alreadyFiltered: the caller kept only the enemies that can make the AoO, judged at the square it weighs
            // (CanMakeAoOAgainstAt), so the current-square test is not repeated.
            if (!alreadyFiltered && !CanMakeAoOAgainst(enemy, attacker))
                continue;

            // As the attacker, who decides whether to shoot, knows the enemy's numbers (AI-092, batch 17 step 13b).
            totalExpectedDamage += DND35.AI.Valuation.TargetNumbers.ExpectedAoODamage(attacker, enemy, attacker);
        }

        return totalExpectedDamage;
    }

    /// <summary>
    /// The AI's estimate of the damage one AoO by <paramref name="threatener"/> deals <paramref name="target"/>: its hit
    /// chance (<see cref="EstimateAoOHitChance"/>) times the average of one hit of its main attack. An estimate for
    /// choosing, never a rule. It reads the true numbers and belongs to the knowledge provider (TrueNumbers): AI code asks
    /// TargetNumbers.ExpectedAoODamage as the creature that decides, or the omniscience lint fails.
    /// </summary>
    internal static float EstimateExpectedAoODamage(CharacterController threatener, CharacterController target)
    {
        if (threatener == null || threatener.Stats == null || target == null || target.Stats == null)
            return 0f;

        float hitChance = EstimateAoOHitChance(threatener, target);
        float averageDamage = EstimateAverageMeleeDamage(threatener);

        return hitChance * averageDamage;
    }

    /// <summary>
    /// The AI's estimate of the chance that one AoO by <paramref name="threatener"/> hits <paramref name="target"/>: its
    /// melee attack bonus against the target's AC, a natural 1 and 20 kept (0.05 to 0.95). 0 without both creatures.
    /// </summary>
    internal static float EstimateAoOHitChance(CharacterController threatener, CharacterController target)
    {
        if (threatener == null || threatener.Stats == null || target == null || target.Stats == null)
            return 0f;

        int meleeAttackBonus = threatener.Stats.GetMeleeAttackBonus();
        int targetArmorClass = target.Stats.GetArmorClass();

        // d20 chance approximation. Clamp to preserve natural 1/20-style floor/ceiling behavior.
        return Mathf.Clamp((21f + meleeAttackBonus - targetArmorClass) / 20f, 0.05f, 0.95f);
    }

    /// <summary>The average damage of one hit of the attacker's main attack (DND35.AI.Valuation.AttackValue.AverageMeleeDamage, batch 14 step 2).</summary>
    private static float EstimateAverageMeleeDamage(CharacterController attacker)
        => DND35.AI.Valuation.AttackValue.AverageMeleeDamage(attacker);

    // ========================================================================
    // AoO USAGE TRACKING
    // ========================================================================

    /// <summary>
    /// Reset AoO counters for a character at the start of their turn.
    /// </summary>
    public static void ResetAoOForTurn(CharacterController character)
    {
        if (character == null || character.Stats == null) return;

        character.Stats.AttacksOfOpportunityUsed = 0;
        character.Stats.MaxAttacksOfOpportunity = FeatManager.GetMaxAoOPerRound(character.Stats);

        bool hasCR = FeatManager.HasCombatReflexes(character.Stats);
        Debug.Log($"[ThreatSystem] {character.Stats.CharacterName} AoO reset: {character.Stats.MaxAttacksOfOpportunity} AoOs available" +
                  (hasCR ? $" (Combat Reflexes: 1 + {character.Stats.DEXMod} DEX mod)" : " (default: 1)"));
    }

    /// <summary>
    /// Check if a character can still make an AoO this round.
    /// D&D 3.5: only an armed creature makes AoOs (PHB p.137, p.139: CharacterController.IsArmedAgainstUnarmedAttacks, the
    /// one armed test; combat basics step 8, CMB-268), and none while in total defense (PHB p.142).
    /// </summary>
    public static bool CanMakeAoO(CharacterController character)
    {
        if (character == null || character.Stats == null || character.Stats.IsDead) return false;

        if (!character.Stats.CanMakeAttacksOfOpportunity)
            return false;

        // A creature in total defense makes no attacks of opportunity until its next turn (PHB p.142; CMB-179, D2).
        if (character.IsInTotalDefense)
            return false;

        // An unarmed creature, or one holding only a ranged weapon and armed no other way, makes no AoO (PHB p.139).
        if (!character.IsArmedAgainstUnarmedAttacks()) return false;

        if (character.Stats.ActiveConditions != null)
        {
            for (int i = 0; i < character.Stats.ActiveConditions.Count; i++)
            {
                CombatConditionType activeType = ConditionRules.Normalize(character.Stats.ActiveConditions[i].Type);
                // A flat-footed creature makes no AoOs before its first turn of the battle, unless it has Combat
                // Reflexes (PHB p.92, p.137; CMB-028).
                if (activeType == CombatConditionType.FlatFooted && FeatManager.HasCombatReflexes(character.Stats))
                    continue;
                // Blindsight makes up for blinded eyes (DMG p.290); the foe it does not reach is concealed, asked below.
                if (activeType == CombatConditionType.Blinded && OtherSenses.BlindsightFeetOf(character) > 0)
                    continue;
                ConditionDefinition def = ConditionRules.GetDefinition(activeType);
                if (def.PreventsAoO)
                {
                    if (activeType == CombatConditionType.Grappled)
                        Debug.Log($"[ThreatSystem] {character.Stats.CharacterName} is grappled and cannot make attacks of opportunity.");
                    return false;
                }
            }
        }

        return character.Stats.AttacksOfOpportunityUsed < character.Stats.MaxAttacksOfOpportunity;
    }

    /// <summary>
    /// <see cref="CanMakeAoO"/> against a known <paramref name="target"/>: also false when <paramref name="threatener"/>
    /// holds the target with one body part after Improved Grab, because a holder may not attack the creature it holds in
    /// any form, an attack of opportunity included (MM p.310 "against other opponents"; delegated RAW reading 2026-10-14,
    /// CMB-163; CharacterController.IsBarredFromOrdinaryAttackOn). The holder still threatens and takes AoOs against third
    /// parties. Also false when the threatener already failed its save against the target's Sanctuary or Hide from Undead
    /// casting (WardSaveLedger, read only; PHB p.274, p.241; batch 12 step 12, D6): it cannot attack that creature at all.
    /// Also false when the threatener is charmed by the target (PHB p.209; an attack of opportunity is an attack, delegated
    /// RAW reading 2026-10-29, batch 13 step 20, D14; CharmRules). Also false when the threatener is armed only by a held
    /// charge whose spell would not harm the target (an inflict spell on an undead; <see cref="ResolveAoOAttack"/>: no
    /// attack of opportunity heals a foe; combat basics step 8). Also false when the target has cover against the
    /// threatener (PHB p.151; CoverRules.BlocksAttackOfOpportunity, combat basics step 10). The provoker lists and
    /// <see cref="ExecuteAoO"/> read it.
    /// </summary>
    public static bool CanMakeAoOAgainst(CharacterController threatener, CharacterController target)
    {
        if (!CanMakeAoO(threatener))
            return false;

        return target == null
            || (!threatener.IsBarredFromOrdinaryAttackOn(target, out _) && !WardSaveLedger.HasKnownFailure(threatener, target)
                && !CharmRules.RefusesToHarm(threatener, target)
                && ResolveAoOAttack(threatener, out _, target) != AoOAttackKind.None
                && !CoverRules.BlocksAttackOfOpportunity(threatener, target));
    }

    /// <summary>
    /// <see cref="CanMakeAoOAgainst"/> with <paramref name="target"/>'s space at <paramref name="targetBase"/> and its bottom
    /// at <paramref name="targetBottomFeet"/>: the cover term is judged at that square (a square the AI weighs moving to;
    /// CoverRules.BlocksAttackOfOpportunityAt), every other term as now. <paramref name="combatants"/>: for the soft cover.
    /// </summary>
    public static bool CanMakeAoOAgainstAt(CharacterController threatener, CharacterController target, Vector2Int targetBase,
        int targetBottomFeet, IList<CharacterController> combatants = null)
    {
        if (!CanMakeAoO(threatener))
            return false;

        return target == null
            || (!threatener.IsBarredFromOrdinaryAttackOn(target, out _) && !WardSaveLedger.HasKnownFailure(threatener, target)
                && !CharmRules.RefusesToHarm(threatener, target)
                && ResolveAoOAttack(threatener, out _, target) != AoOAttackKind.None
                && !CoverRules.BlocksAttackOfOpportunityAt(threatener, target, targetBase, targetBottomFeet, combatants));
    }

    /// <summary>
    /// Use one AoO for a character. Returns false if none remaining.
    /// </summary>
    public static bool UseAoO(CharacterController character)
    {
        if (!CanMakeAoO(character)) return false;
        character.Stats.AttacksOfOpportunityUsed++;
        Debug.Log($"[ThreatSystem] {character.Stats.CharacterName} used AoO ({character.Stats.AttacksOfOpportunityUsed}/{character.Stats.MaxAttacksOfOpportunity})");
        return true;
    }

    // ========================================================================
    // PATH AoO ANALYSIS
    // ========================================================================

    /// <summary>
    /// Every square threatened by a living enemy of <paramref name="mover"/>: the set the threat-aware
    /// pathfinder routes around (MovementService.FindPath with avoidThreats) and the hover path preview
    /// colours. It only steers path choice and display; which AoOs a path really provokes comes from
    /// <see cref="AnalyzePathForAoOs"/>. One builder for both, so the preview shows the path a click takes
    /// (GRID-001). A square the enemy has no line of effect into, for the mover there, is left out, as
    /// <see cref="AnalyzePathForAoOs"/> leaves it out (combat basics step 9 review).
    /// </summary>
    public static HashSet<Vector2Int> GetSquaresThreatenedByEnemies(CharacterController mover, IList<CharacterController> allCharacters)
    {
        var threatened = new HashSet<Vector2Int>();
        if (mover == null || allCharacters == null)
            return threatened;

        for (int i = 0; i < allCharacters.Count; i++)
        {
            CharacterController character = allCharacters[i];
            if (character == null || character == mover || character.Stats == null) continue;
            if (character.Stats.IsDead) continue;
            if (character.Team == mover.Team) continue;

            HashSet<Vector2Int> squares = GetThreatenedSquaresAgainst(character, mover, log: true);
            if (!LineOfEffectService.HasBlockers)
            {
                threatened.UnionWith(squares);
                continue;
            }
            // A square the enemy has no line of effect into, for the mover standing there, provokes nothing
            // (AnalyzePathForAoOs; PHB p.151; combat basics step 9 review), so it is not marked either (GRID-001).
            foreach (Vector2Int square in squares)
                if (!threatened.Contains(square) && CreatureLineOfEffect.HasLineOfEffectTo(character, mover, square, mover.ElevationFeet))
                    threatened.Add(square);
        }

        return threatened;
    }

    /// <summary>
    /// Analyze a movement path and determine which AoOs would be provoked.
    /// PHB p.137-138: moving out of a threatened square provokes an AoO from the threatening
    /// enemy, and moving out of more than one square threatened by the same enemy in the same
    /// round counts as only one opportunity for that enemy, so Combat Reflexes (PHB p.92) never
    /// gives a second movement AoO against the same mover in one round (owner ruling 2026-10-08,
    /// CMB-128: per round, not per movement). Each enemy is therefore listed at most once, at
    /// the first square it threatens, only if it has an AoO left this round, and not at all when
    /// its movement opportunity against this mover already came earlier in the mover's round
    /// (<see cref="HasHadMovementOpportunity"/>: the first move of a double move, a move before a
    /// bull rush follow, a charge before its bull rush follow). The executors record the
    /// opportunity when they resolve the step (<see cref="RecordMovementOpportunity"/>); this
    /// analysis only reads it, so calling it changes nothing. Its result (the PC AoO confirmation
    /// prompt, the AI's provoke counts) therefore reflects the record; the hover path preview and the
    /// A* threat cost (both from <see cref="GetSquaresThreatenedByEnemies"/>) use raw threatened
    /// squares and do not (GRID-020).
    /// A step provokes only for the squares it vacates: the previous footprint minus the new one. A square
    /// a multi-square mover still covers after the step has not been moved out of (PHB p.137-138; DMG p.29
    /// ties the AoO to moving "out of" a space; delegated RAW reading 2026-10-14, GRID-023).
    /// <paramref name="suppressFirstSquareAoO"/> marks a Withdraw (PHB p.143): every square of the starting
    /// space (the whole footprint at <c>mover.GridPosition</c>) is not threatened by an enemy the mover can
    /// see, for the whole withdraw, so vacating any of them, at any step, provokes no AoO from that enemy; an
    /// enemy it cannot see (<see cref="CharacterController.CanVisuallyPerceive"/>, GRID-001) still gets one,
    /// and squares outside the starting space provoke as normal, square by square (DMG p.29: a smaller
    /// creature inside a larger one's space gets no AoO when the larger one withdraws; delegated RAW reading
    /// 2026-10-14, GRID-021).
    /// A bull rush push reads and writes the same record for the pushed defender (owner interpretation
    /// 2026-10-11, CMB-150: forced movement creates no movement opportunity beyond the one per round).
    /// <paramref name="excludedThreateners"/> get no AoO from this movement: the creatures in the same grapple as a
    /// grappler that moves with the grapple, or the former grapple opponent of an escaper moving away (owner
    /// interpretation 2026-10-11, CMB-152).
    /// Heights (batch 16 step 4, DR10): a vacated square provokes only from an enemy that threatens it at the height the
    /// mover held there (<see cref="GetThreatenedSquaresAt"/>). <paramref name="pathElevationsFeet"/> gives the mover's
    /// elevation at each path square (index-parallel to <paramref name="path"/>); null means the mover keeps its current
    /// elevation along the whole path (every move until batch 16 step 7 lets a mover climb or dive). The starting square
    /// is at the mover's current elevation.
    /// </summary>
    /// <param name="mover">The character moving.</param>
    /// <param name="path">The movement path (list of squares, NOT including the starting square).</param>
    /// <param name="allCharacters">All characters in combat.</param>
    /// <returns>List of AoOs that would be provoked.</returns>
    public static List<AoOThreatInfo> AnalyzePathForAoOs(CharacterController mover, List<Vector2Int> path, List<CharacterController> allCharacters, bool suppressFirstSquareAoO = false,
        ICollection<CharacterController> excludedThreateners = null, IList<int> pathElevationsFeet = null)
        => new PathThreats(mover, allCharacters, suppressFirstSquareAoO, excludedThreateners).Analyze(path, pathElevationsFeet);

    /// <summary>
    /// The analysis of <see cref="AnalyzePathForAoOs"/> for one mover where it stands now: the enemies that could make an
    /// attack of opportunity on its movement, with what each threatens and whether cover or a barrier stops it, asked once and
    /// kept for every path analyzed. A move choice that weighs many paths shares one (<see cref="MoveSearch"/>). Valid only
    /// while nothing changes: made inside one synchronous decision, never kept across a move or an attack.
    /// </summary>
    public sealed class PathThreats
    {
        private sealed class Enemy
        {
            public CharacterController Creature;
            /// <summary>It has an attack of opportunity left this round (Combat Reflexes raises the cap).</summary>
            public bool HasAttackLeft;
            /// <summary>Its threatened squares by the mover's vertical distance from it (batch 16 step 4, DR10).</summary>
            public readonly Dictionary<int, HashSet<Vector2Int>> Threatened = new Dictionary<int, HashSet<Vector2Int>>();
            /// <summary>Whether the mover sees it (a Withdraw's exempt starting space).</summary>
            public bool? Seen;
            /// <summary>Whether a barrier or cover stops its attack on the mover leaving a base square at an elevation.</summary>
            public readonly Dictionary<Vector3Int, bool> Stopped = new Dictionary<Vector3Int, bool>();
            /// <summary>Already listed on the path being analyzed (one opportunity each, PHB p.138).</summary>
            public bool Listed;
        }

        private readonly CharacterController _mover;
        private readonly List<CharacterController> _all;
        private readonly bool _withdraw;
        private readonly ICollection<CharacterController> _excluded;
        private List<Enemy> _enemies;
        private float _moverHeightFeet;
        private int _size;

        public PathThreats(CharacterController mover, List<CharacterController> allCharacters, bool suppressFirstSquareAoO = false,
            ICollection<CharacterController> excludedThreateners = null)
        {
            _mover = mover;
            _all = allCharacters;
            _withdraw = suppressFirstSquareAoO;
            _excluded = excludedThreateners;
        }

        private void CollectEnemies()
        {
            _enemies = new List<Enemy>();
            _moverHeightFeet = VerticalGeometry.HeightFeet(_mover);
            _size = Mathf.Max(1, _mover.GetVisualSquaresOccupied());
            foreach (var character in _all)
            {
                if (character == _mover) continue;
                if (character.Stats.IsDead) continue;
                if (character.Team == _mover.Team) continue;
                // In the same grapple as the mover (CMB-152).
                if (_excluded != null && _excluded.Contains(character)) continue;
                // Its one movement opportunity against this mover this round already came (CMB-128).
                if (HasHadMovementOpportunity(character, _mover)) continue;
                // An Improved Grab holder makes no AoO against the creature it holds (CMB-163).
                if (character.IsBarredFromOrdinaryAttackOn(_mover, out _)) continue;
                // A charmed creature makes no AoO against its charmer (PHB p.209; D14).
                if (CharmRules.RefusesToHarm(character, _mover)) continue;

                _enemies.Add(new Enemy
                {
                    Creature = character,
                    HasAttackLeft = character.Stats.MaxAttacksOfOpportunity - character.Stats.AttacksOfOpportunityUsed > 0
                });
            }
        }

        /// <summary>The attacks of opportunity a move along <paramref name="path"/> provokes (<see cref="AnalyzePathForAoOs"/>).</summary>
        public List<AoOThreatInfo> Analyze(List<Vector2Int> path, IList<int> pathElevationsFeet = null)
        {
            var provokedAoOs = new List<AoOThreatInfo>();
            if (_mover == null || _mover.Stats == null) return provokedAoOs;
            if (path == null || path.Count == 0) return provokedAoOs;
            if (_mover.Stats.IsSwarm) return provokedAoOs;

            if (_enemies == null)
                CollectEnemies();
            bool log = LogLinesShown;
            for (int e = 0; e < _enemies.Count; e++)
            {
                _enemies[e].Listed = false;
                // Where Console lines are shown, every path keeps its own line for each threatener's squares.
                if (log)
                    _enemies[e].Threatened.Clear();
            }

            // The mover starts at their current base position and elevation.
            Vector2Int startBase = _mover.GridPosition;
            Vector2Int previousBaseSquare = startBase;
            int previousElevationFeet = _mover.ElevationFeet;

            for (int i = 0; i < path.Count; i++)
            {
                Vector2Int currentBaseSquare = path[i];

                // A step moves out of only the squares it vacates: the previous footprint minus the new one. A
                // multi-square mover that shifts one square still occupies the rest (PHB p.137-138, DMG p.29;
                // delegated RAW reading 2026-10-14, GRID-023). A step that changes height (batch 16 step 7, a climb or dive,
                // in place too) leaves every square of its space at the old height (DR7: a space is a cube, PHB p.137).
                int arrivalElevationFeet = pathElevationsFeet != null && i < pathElevationsFeet.Count ? pathElevationsFeet[i] : previousElevationFeet;
                bool leavesAll = arrivalElevationFeet != previousElevationFeet;

                // Check each enemy: does vacating any square it threatens provoke?
                for (int e = 0; e < _enemies.Count; e++)
                {
                    Enemy entry = _enemies[e];
                    CharacterController enemy = entry.Creature;
                    // The squares it threatens at the height the mover held in the squares it leaves.
                    int gap = VerticalGeometry.VerticalGapToBandSquares(enemy, previousElevationFeet, _moverHeightFeet);
                    if (!entry.Threatened.TryGetValue(gap, out HashSet<Vector2Int> threatenedSquares))
                    {
                        threatenedSquares = GetThreatenedSquaresAtGap(enemy, gap, log: true);
                        entry.Threatened[gap] = threatenedSquares;
                    }

                    // One opportunity per enemy per round (PHB p.138; earlier moves this round were
                    // filtered out above), and only if the enemy still has an AoO left this round
                    // (Combat Reflexes raises that cap).
                    if (entry.Listed || !entry.HasAttackLeft || threatenedSquares.Count == 0)
                        continue;

                    // Withdraw (PHB p.143, DMG p.29): the whole starting space is "the square you start out in". It is not
                    // threatened by any opponent the mover can see, for the whole withdraw, so vacating any of its squares at
                    // any step provokes only from enemies the mover cannot see (an invisible enemy, one hidden by fog, or every
                    // enemy of a blinded mover). Sight is SightRules.Look, not a miss chance: an incorporeal,
                    // displaced or blinking enemy is still seen. Squares outside the starting space provoke as normal, square
                    // by square. Delegated RAW reading 2026-10-14 (GRID-021).
                    bool exemptStartSpace = false;
                    if (_withdraw)
                    {
                        if (!entry.Seen.HasValue)
                            entry.Seen = SightRules.Sees(_mover, enemy);
                        exemptStartSpace = entry.Seen.Value;
                    }

                    bool provoked = false;
                    Vector2Int provokedFrom = previousBaseSquare;
                    for (int s = 0; s < _size * _size; s++)
                    {
                        var square = new Vector2Int(previousBaseSquare.x + s / _size, previousBaseSquare.y + s % _size);
                        if (!leavesAll && InSpace(square, currentBaseSquare))
                            continue; // still occupied after the step
                        if (exemptStartSpace && InSpace(square, startBase))
                            continue;
                        if (threatenedSquares.Contains(square))
                        {
                            provoked = true;
                            provokedFrom = square;
                            break;
                        }
                    }

                    if (!provoked || IsStopped(entry, previousBaseSquare, previousElevationFeet))
                        continue;

                    provokedAoOs.Add(new AoOThreatInfo(enemy, provokedFrom, i));
                    entry.Listed = true;
                    if (log) Debug.Log($"[ThreatSystem] Movement from base ({previousBaseSquare.x},{previousBaseSquare.y}) to ({currentBaseSquare.x},{currentBaseSquare.y}) provokes AoO from {enemy.Stats.CharacterName}");
                }

                previousBaseSquare = currentBaseSquare;
                previousElevationFeet = arrivalElevationFeet;
            }

            if (log)
            {
                Debug.Log(provokedAoOs.Count > 0
                    ? $"[ThreatSystem] Path analysis: {provokedAoOs.Count} AoOs would be provoked"
                    : "[ThreatSystem] Path analysis: no AoOs provoked (safe path)");
            }

            return provokedAoOs;
        }

        private bool InSpace(Vector2Int square, Vector2Int baseSquare)
            => square.x >= baseSquare.x && square.y >= baseSquare.y && square.x < baseSquare.x + _size && square.y < baseSquare.y + _size;

        /// <summary>
        /// Whether <paramref name="entry"/>'s creature gets no attack of opportunity on the mover leaving
        /// <paramref name="baseSquare"/> at <paramref name="elevationFeet"/>: a Resilient Sphere between them, total cover
        /// (PHB p.151; combat basics step 9, R10), or cover (PHB p.151; combat basics step 10, CoverRules: a wall, or a creature
        /// between it and a reach threatener).
        /// </summary>
        private bool IsStopped(Enemy entry, Vector2Int baseSquare, int elevationFeet)
        {
            var key = new Vector3Int(baseSquare.x, baseSquare.y, elevationFeet);
            if (!entry.Stopped.TryGetValue(key, out bool stopped))
            {
                stopped = ResilientSphereAreaEffect.DoesSphereBlockInteraction(entry.Creature, _mover)
                    || !CreatureLineOfEffect.HasLineOfEffectTo(entry.Creature, _mover, baseSquare, elevationFeet)
                    || CoverRules.BlocksAttackOfOpportunityAt(entry.Creature, _mover, baseSquare, elevationFeet, _all);
                entry.Stopped[key] = stopped;
            }
            return stopped;
        }
    }

    /// <summary>
    /// The foes that threaten the square a crawling creature has just entered and are not yet listed against it (batch 13
    /// step 12, D5; PHB p.143: a crawl provokes from every attacker that threatens the creature at any point of the crawl,
    /// the destination included). Each foe once (one movement opportunity per foe per round, PHB p.138, so the origin's
    /// threateners, recorded when the crawl left the square, are not listed again), with the same filters as
    /// <see cref="AnalyzePathForAoOs"/>: not an ally, not dead, not holding the mover with one body part (MM p.310), no
    /// Resilient Sphere between them, an attack of opportunity left. Every entry has PathIndex 0. Pure.
    /// </summary>
    public static List<AoOThreatInfo> CrawlArrivalThreateners(CharacterController mover, List<CharacterController> allCharacters)
    {
        var result = new List<AoOThreatInfo>();
        if (mover == null || mover.Stats == null || allCharacters == null || mover.Stats.IsSwarm)
            return result;

        List<Vector2Int> occupied = mover.GetOccupiedSquaresAt(mover.GridPosition);
        foreach (CharacterController enemy in allCharacters)
        {
            if (enemy == null || enemy == mover || enemy.Stats == null || enemy.Stats.IsDead) continue;
            if (enemy.Team == mover.Team) continue;
            if (HasHadMovementOpportunity(enemy, mover)) continue;
            if (enemy.IsBarredFromOrdinaryAttackOn(mover, out _)) continue;
            if (CharmRules.RefusesToHarm(enemy, mover)) continue; // no AoO on the charmer (PHB p.209; D14)
            if (enemy.Stats.MaxAttacksOfOpportunity - enemy.Stats.AttacksOfOpportunityUsed <= 0) continue;
            if (ResilientSphereAreaEffect.DoesSphereBlockInteraction(enemy, mover)) continue;
            if (!CreatureLineOfEffect.HasLineOfEffect(enemy, mover)) continue; // total cover (PHB p.151; combat basics step 9)
            if (CoverRules.BlocksAttackOfOpportunity(enemy, mover, allCharacters)) continue; // cover (PHB p.151; step 10)

            // At the crawler's height (batch 16 step 4, DR10).
            HashSet<Vector2Int> threatened = GetThreatenedSquaresAgainst(enemy, mover, log: true);
            for (int s = 0; s < occupied.Count; s++)
            {
                if (threatened.Contains(occupied[s]))
                {
                    result.Add(new AoOThreatInfo(enemy, occupied[s], 0));
                    break;
                }
            }
        }
        return result;
    }

    // ========================================================================
    // MOVEMENT OPPORTUNITIES PER ROUND (PHB p.138, CMB-128)
    // ========================================================================

    /// <summary>
    /// True when <paramref name="threatener"/>'s movement opportunity against <paramref name="mover"/>
    /// already came this round: earlier in the mover's round (since the start of its turn) the mover
    /// left a square the threatener threatens and an executor recorded it
    /// (<see cref="RecordMovementOpportunity"/>). PHB p.138: moving out of more than one square
    /// threatened by the same opponent in the same round is one opportunity for that opponent
    /// (owner ruling 2026-10-08). Read by <see cref="AnalyzePathForAoOs"/>.
    /// </summary>
    public static bool HasHadMovementOpportunity(CharacterController threatener, CharacterController mover)
    {
        if (threatener == null || mover == null)
            return false;
        return mover.MovementOpportunityThreateners.Contains(threatener);
    }

    /// <summary>
    /// Records that <paramref name="mover"/> left a square <paramref name="threatener"/> threatens, so
    /// that opponent gets no further movement opportunity against it this round (PHB p.138). The
    /// movement executors call it for each opponent listed at the step they resolve, whether or not
    /// the AoO is then made (the opportunity came either way): GameManager.ResolveMovementAoOsBeforeStep
    /// (PC moves and withdraw, NPC, summon and compulsion moves, both charge paths, crawl, the overrun
    /// move, GameManager.RunOverrunMove, the grapple moves: GrappleSystem.ExecuteGrappleMovement and
    /// ExecuteFreeAdjacentGrappleMovement, CMB-152; a won grapple hold's move into the target's space,
    /// GameManager.ResolveGrappleEntryMoveAoOs, combat basics step 20) and the bull rush follow and push
    /// (GameManager.ResolveBullRushStepAoOs; the push for the pushed defender, owner interpretation 2026-10-11,
    /// CMB-150). Not called for provocations that are not movement (casting, ranged attacks, standing up,
    /// maneuver starts, the bull rush entry into the defender's space, CMB-113, and the overrun's entry into the
    /// defender's space, its step 1 AoO, which takes the place of the defender's movement AoO for that step).
    /// </summary>
    public static void RecordMovementOpportunity(CharacterController threatener, CharacterController mover)
    {
        if (threatener == null || mover == null || threatener == mover)
            return;
        mover.MovementOpportunityThreateners.Add(threatener);
    }

    /// <summary>
    /// Starts a new round for <see cref="HasHadMovementOpportunity"/>: called by
    /// CharacterController.StartNewTurn (the mover's round boundary) and when a slot is reset.
    /// </summary>
    public static void ClearMovementOpportunities(CharacterController mover)
    {
        if (mover == null)
            return;
        mover.MovementOpportunityThreateners.Clear();
    }

    // ========================================================================
    // AoO RESOLUTION
    // ========================================================================

    /// <summary>
    /// The attack <paramref name="threatener"/> makes its attack of opportunity with (PHB p.137: one melee attack; combat
    /// basics step 8, CMB-194), the source that arms it (CharacterController.IsArmedAgainstUnarmedAttacks), in this order:
    /// <list type="bullet">
    /// <item>a melee weapon it holds (<paramref name="weapon"/>; CharacterController.GetHeldMeleeWeapon: the main weapon,
    /// else one in either hand, a spiked gauntlet or a shield bash);</item>
    /// <item>with no weapon in hand at all, its unarmed or natural attack as a creature with no weapon makes it
    /// (<see cref="AoOAttackKind.Weapon"/> with a null weapon: CharacterController.Attack's primary natural attack, else
    /// an unarmed strike), when a natural weapon or Improved Unarmed Strike arms it;</item>
    /// <item>holding only a ranged or thrown weapon (a bow, a sling, a javelin): its primary natural attack
    /// (<see cref="AoOAttackKind.Natural"/>), else its unarmed strike with Improved Unarmed Strike
    /// (<see cref="AoOAttackKind.UnarmedStrike"/>), never the ranged weapon;</item>
    /// <item>armed only by a held touch charge of a touch attack spell (CharacterController.HeldChargeArms: a damage,
    /// debuff or control spell, never a cure on a living creature or an inflict on an undead): the touch that delivers it
    /// (<see cref="AoOAttackKind.HeldCharge"/>; PHB p.139, p.141: the touch spell is a credible threat, as if it were a
    /// weapon; delegated RAW reading 2026-12-19, RULES_COVERAGE 4.1); with <paramref name="target"/>, only when the spell
    /// harms that creature, else <see cref="AoOAttackKind.None"/> (no attack of opportunity on it).</item>
    /// </list>
    /// Which armed source comes first when a creature has several is the game's choice (every attack of opportunity is
    /// automatic, Q4's default): a held weapon, then a natural weapon, then an unarmed strike, the held charge last, so the
    /// attack of opportunity is the creature's ordinary melee attack and a held spell is touched only by a creature armed by
    /// nothing else. RAW, a natural or unarmed hit by a creature holding a charge also discharges the spell (PHB p.141-142);
    /// the game does not do that on any attack yet (CMB-318).
    /// <see cref="AoOAttackKind.None"/> for a creature that is not armed (it makes no attack of opportunity, <see cref="CanMakeAoO"/>).
    /// </summary>
    public static AoOAttackKind ResolveAoOAttack(CharacterController threatener, out ItemData weapon, CharacterController target = null)
    {
        weapon = null;
        if (threatener == null || threatener.Stats == null)
            return AoOAttackKind.None;

        weapon = threatener.GetHeldMeleeWeapon();
        if (weapon != null)
            return AoOAttackKind.Weapon;

        bool natural = threatener.HasNaturalPhysicalWeapons();
        bool improvedUnarmed = FeatManager.HasImprovedUnarmedStrike(threatener.Stats);
        // No weapon in hand: the attack a creature with no weapon makes (CharacterController.Attack with no weapon).
        if (threatener.GetEquippedMainWeapon() == null && (natural || improvedUnarmed))
            return AoOAttackKind.Weapon;
        if (natural)
            return AoOAttackKind.Natural;
        if (improvedUnarmed)
            return AoOAttackKind.UnarmedStrike;
        if (threatener.HeldChargeArms(target))
            return AoOAttackKind.HeldCharge;
        return AoOAttackKind.None;
    }

    /// <summary>
    /// The creature that takes an attack of opportunity when <paramref name="attacker"/> makes an unarmed attack on
    /// <paramref name="target"/> (PHB p.139: an unarmed attack provokes from the armed creature attacked, and from no one
    /// else; it comes before the attack; combat basics step 8, CMB-135), or null: the target, when the attacker's unarmed
    /// attack is not armed and the target is (CharacterController.DoesUnarmedAttackProvoke), the target threatens the
    /// attacker (any square of its space, at its height; no Resilient Sphere between them) and can make an attack of
    /// opportunity on it now (<see cref="CanMakeAoOAgainst"/>; not against an attacker with total concealment from it, and a
    /// held charge only when its delivery would be legal, the refusals <see cref="ExecuteAoO"/> makes before it spends the
    /// attack of opportunity). Only an enemy of the attacker takes it, as every other attack of opportunity in the game
    /// (the provoker lists' TeamUtility.IsEnemy, the unarmed maneuvers' GetEnemiesThreateningFootprint, the Improved Trip
    /// attack's team test), so a confused creature punching an ally provokes nothing. Pure. Read by
    /// GameManager.ResolveUnarmedAttackAoO (each unarmed step of the attack sequence, a Cleave attack, a Whirlwind attack).
    /// </summary>
    public static CharacterController GetUnarmedAttackAoOProvoker(CharacterController attacker, CharacterController target)
    {
        if (attacker == null || attacker.Stats == null || target == null || target.Stats == null || target.Stats.IsDead || attacker == target)
            return null;
        if (!TeamUtility.IsEnemy(target, attacker))
            return null;
        if (!attacker.DoesUnarmedAttackProvoke(target))
            return null;
        if (!ThreatensFootprint(target, attacker))
            return null;
        if (!CanMakeAoOAgainst(target, attacker))
            return null;
        if (attacker.HasTotalConcealment(target, incomingIsRangedAttack: false))
            return null;
        if (ResolveAoOAttack(target, out _, attacker) == AoOAttackKind.HeldCharge
            && (GameManager.Instance == null || !GameManager.Instance.CanDeliverHeldChargeAsAoO(target, attacker)))
            return null;
        return target;
    }

    /// <summary>
    /// Line of effect from <paramref name="threatener"/> to <paramref name="mover"/> (combat basics step 9, R10): where the
    /// mover stands when <paramref name="square"/> is in its space, else with its space at that square and its height.
    /// </summary>
    private static bool HasLineOfEffectAt(CharacterController threatener, CharacterController mover, Vector2Int square)
    {
        if (!LineOfEffectService.HasBlockers)
            return true;
        List<Vector2Int> footprint = mover.GetOccupiedSquares();
        bool inSpace = footprint != null && footprint.Count > 0 ? footprint.Contains(square) : square == mover.GridPosition;
        return inSpace
            ? CreatureLineOfEffect.HasLineOfEffect(threatener, mover)
            : CreatureLineOfEffect.HasLineOfEffectTo(threatener, mover, square, mover.ElevationFeet);
    }

    /// <summary>
    /// True when <paramref name="threatener"/> threatens a square of <paramref name="actor"/>'s space at its height, with no
    /// Resilient Sphere between them and line of effect to it. Also the threat half of "engaged in melee"
    /// (ShootingIntoMeleeRules.AreEngagedInMelee, PHB p.140; combat basics step 10).
    /// </summary>
    internal static bool ThreatensFootprint(CharacterController threatener, CharacterController actor)
    {
        if (threatener == null || actor == null || ResilientSphereAreaEffect.DoesSphereBlockInteraction(threatener, actor))
            return false;
        if (!CreatureLineOfEffect.HasLineOfEffect(threatener, actor))
            return false; // total cover (PHB p.151; combat basics step 9, R10)
        HashSet<Vector2Int> threatened = GetThreatenedSquaresAgainst(threatener, actor, log: false);
        if (threatened.Count == 0)
            return false;
        List<Vector2Int> footprint = actor.GetOccupiedSquares();
        if (footprint == null || footprint.Count == 0)
            return threatened.Contains(actor.GridPosition);
        for (int i = 0; i < footprint.Count; i++)
        {
            if (threatened.Contains(footprint[i]))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Execute an Attack of Opportunity. The threatener makes an immediate free melee attack.
    /// </summary>
    /// <param name="threatener">The character making the AoO.</param>
    /// <param name="target">The character being attacked (the one who provoked).</param>
    /// <param name="trigger">What provoked the AoO, for the ScenarioHooks.AoOResolved test hook only
    /// ("spellcast", "maneuver", "standup", "ranged", ...); null means "movement" or "other".</param>
    /// <returns>The CombatResult of the AoO, or null if the AoO couldn't be made.</returns>
    public static CombatResult ExecuteAoO(CharacterController threatener, CharacterController target, bool isFromMovement = false, string trigger = null)
    {
        if (threatener == null || target == null || threatener.Stats == null || target.Stats == null)
            return null;

        // Spring Attack (PHB p.100; combat basics step 18, CMB-023): the creature a Spring Attack is made against gets no
        // attack of opportunity from the attacker's movement, before or after the attack. Checked first, before UseAoO, so a
        // suppressed attack of opportunity is not spent (the flags are set and cleared by GameManager.ActionCore_MoveAttackMove;
        // Shot on the Run has no such clause and never sets them).
        if (isFromMovement && target.Stats.IsUsingSpringAttackMovement
            && target.Stats.SpringAttackTarget == threatener)
        {
            Debug.Log($"[ThreatSystem] Spring Attack: {threatener.Stats.CharacterName} gets no AoO against {target.Stats.CharacterName}, whose Spring Attack targets it (PHB p.100).");
            return null;
        }

        // Resilient Sphere blocks AoOs across the barrier in either direction
        if (ResilientSphereAreaEffect.DoesSphereBlockInteraction(threatener, target))
        {
            Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName} cannot make AoO against {target.Stats.CharacterName}: Resilient Sphere blocks interaction across barrier.");
            return null;
        }

        // No attack on a target with total cover (PHB p.151): no line of effect (combat basics step 9, R10). Before UseAoO,
        // so no AoO is spent.
        if (!CreatureLineOfEffect.HasLineOfEffect(threatener, target))
        {
            Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName} cannot make AoO against {target.Stats.CharacterName}: no line of effect.");
            return null;
        }

        // No attack of opportunity on an opponent with cover relative to the threatener (PHB p.151; combat basics step 10,
        // CoverRules: a wall, or for a reach threatener a creature between them). Before UseAoO, so no AoO is spent.
        if (CoverRules.BlocksAttackOfOpportunity(threatener, target))
        {
            Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName} cannot make AoO against {target.Stats.CharacterName}: the target has cover (PHB p.151).");
            return null;
        }

        // A creature holding the target with one body part after Improved Grab makes no attack on it, an AoO included
        // (MM p.310; delegated RAW reading 2026-10-14, CMB-163). Checked before UseAoO, so no AoO is spent.
        if (threatener.IsBarredFromOrdinaryAttackOn(target, out _))
        {
            Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName} makes no AoO against {target.Stats.CharacterName}: it holds that creature with one body part (MM p.310, CMB-163).");
            return null;
        }

        // A charmed creature makes no attack on its charmer, an AoO included (PHB p.209; delegated RAW reading 2026-10-29,
        // D14), so no AoO is spent.
        if (CharmRules.RefusesToHarm(threatener, target))
        {
            Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName} makes no AoO against {target.Stats.CharacterName}: it is charmed or controlled by that creature (PHB p.209, D14; DC5).");
            return null;
        }

        // A threatener that already failed its save against the target's Sanctuary or Hide from Undead cannot attack it
        // (D6), so no AoO is spent.
        if (WardSaveLedger.HasKnownFailure(threatener, target))
        {
            Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName} makes no AoO against {target.Stats.CharacterName}: it failed its save against that creature's ward (PHB p.274, D6).");
            return null;
        }

        if (target.HasTotalConcealment(threatener, incomingIsRangedAttack: false))
        {
            Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName} cannot make AoO against {target.Stats.CharacterName}: target has total concealment.");
            return null;
        }

        // The attack the AoO is made with (combat basics step 8, CMB-194): never a ranged weapon in hand. A held charge's
        // touch is checked before the AoO is spent: a delivery the cast core would refuse makes no AoO.
        GameManager gm = GameManager.Instance;
        AoOAttackKind aooKind = ResolveAoOAttack(threatener, out ItemData aooWeapon, target);
        if (aooKind == AoOAttackKind.None)
        {
            Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName} cannot make AoO against {target.Stats.CharacterName}: it is not armed against it (PHB p.139).");
            return null;
        }
        if (aooKind == AoOAttackKind.HeldCharge && (gm == null || !gm.CanDeliverHeldChargeAsAoO(threatener, target)))
        {
            Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName} cannot make AoO against {target.Stats.CharacterName}: its held charge cannot be delivered now.");
            return null;
        }

        if (!UseAoO(threatener))
        {
            Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName} has no remaining AoOs this round!");
            return null;
        }

        // Grouped AI turns S2 (step 10, design choice C1; the owner's ruling that a player-run creature's AoO stops a group):
        // the AoO is really made from here, so a player-run threatener's AoO inside a group is a window stop. Presentation
        // only (the AoO resolves at once, as with grouping off); the decider seam names the player-run creature, no new
        // IsControllable read (docs/systems/PC_NPC_PARITY.md).
        if (CombatPresentation.Holding && !AttackDeciders.For(threatener).IsSynchronous)
            CombatPresentation.MarkStop(StopKind.AoO, threatener);

        Debug.Log($"[ThreatSystem] === ATTACK OF OPPORTUNITY ===");
        Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName} makes AoO against {target.Stats.CharacterName}!");

        // Mobility feat: +4 dodge bonus to AC against AoO from movement
        int mobilityPenalty = 0;
        if (isFromMovement && FeatManager.HasMobility(target.Stats))
        {
            mobilityPenalty = -4; // Applied as attack penalty (equivalent to +4 dodge AC)
            Debug.Log($"[ThreatSystem] Mobility: {target.Stats.CharacterName} gains +4 dodge AC vs movement AoO (applied as -4 attack penalty)");
        }

        // AoO is a single melee attack at full BAB (PHB p.137), so a threatener who flanks
        // the target gets the +2 flanking bonus and flank-based sneak attack (PHB p.153;
        // the defender's Flanked tag gives no AC penalty, CMB-001).
        // The attack is ResolveAoOAttack's (above): a held melee weapon (an off-hand one when the main hand holds a ranged
        // weapon), the unarmed or natural attack, or the held charge's touch.
        string aooTrigger = trigger ?? (isFromMovement ? "movement" : "other");

        // The roll's own bookkeeping, before the post-attack hook: the AoO flag, the inert test hook (the trigger names what
        // provoked the AoO: movement, spellcast, maneuver, standup, ...) and the debug lines.
        System.Action<CombatResult> onResolved = r =>
        {
            r.IsAttackOfOpportunity = true;
            ScenarioHooks.AoOResolved?.Invoke(threatener, target, aooTrigger, r);
            if (r.Hit)
            {
                string critStr = r.CritConfirmed ? " (CRITICAL HIT!)" : "";
                Debug.Log($"[ThreatSystem] AoO HIT! {threatener.Stats.CharacterName} deals {r.TotalDamage} damage to {target.Stats.CharacterName}{critStr}");
                Debug.Log($"[ThreatSystem] {target.Stats.CharacterName} HP: {r.DefenderHPBefore} → {r.DefenderHPAfter}");
                if (r.TargetKilled)
                    Debug.Log($"[ThreatSystem] {target.Stats.CharacterName} was SLAIN by the Attack of Opportunity!");
            }
            else
            {
                Debug.Log($"[ThreatSystem] AoO MISS! {threatener.Stats.CharacterName} rolled {r.DieRoll} + mods = {r.TotalRoll} vs AC {r.TargetAC}");
            }
        };

        CombatResult result;
        if (aooKind == AoOAttackKind.HeldCharge)
        {
            // The held charge's melee touch (PHB p.141), through the cast core's delivery at full BAB with the Mobility
            // modifier (GameManager.DeliverHeldChargeAsAoO): a hit discharges the spell, a miss keeps the charge.
            result = gm.DeliverHeldChargeAsAoO(threatener, target, mobilityPenalty, onResolved);
            if (result == null)
            {
                Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName}'s held-charge AoO against {target.Stats.CharacterName} made no touch.");
                return null;
            }
        }
        else if (gm != null)
        {
            // The one attack-sequence executor (batch 12 step 17; AttackSequenceRequest.ForAoO), one step at full BAB: the
            // ward's commit (Sanctuary and Hide from Undead, PHB p.274, p.241; D6: a failure loses the AoO spent above), the
            // roll, and the post-attack hook (origin I) as for every attack: Concentration per hit (PHB p.70), the melee
            // reactions (Fire Shield and the like), the innate free trip (a free action that spends no AoO, MM Trip (Ex),
            // CMB-125), Improved Grab (MM p.310; D8, CMB-170: the AI decider, since an AoO happens inside another creature's
            // action and cannot wait on a prompt), Cleave (D7), the summon cleanup and the combat-end check. The turned-undead
            // fear break is the swing's own, before its roll (BreakTurningBeforeSwing, CMB-090).
            var aooOutcome = new AttackSequenceOutcome();
            gm.RunAttackSequenceSync(AttackSequenceRequest.ForAoO(threatener, target, aooWeapon, mobilityPenalty, onResolved, aooKind), aooOutcome);
            result = aooOutcome.LastResult;
            if (result == null)
            {
                Debug.Log($"[ThreatSystem] {threatener.Stats.CharacterName}'s AoO against {target.Stats.CharacterName} made no attack ({aooOutcome.StopReason ?? "lost to its ward, D6"}).");
                return null;
            }
        }
        else
        {
            if (AttackLegality.CommitWard(threatener, target, DirectAttackKind.AoO) == WardVerdict.Failed)
                return null;
            bool isFlanking = CombatUtils.IsAttackerFlanking(threatener, target, null, out CharacterController flankPartner);
            int flankBonus = isFlanking ? CombatUtils.FlankingAttackBonus : 0;
            string flankPartnerName = flankPartner != null && flankPartner.Stats != null ? flankPartner.Stats.CharacterName : null;
            result = threatener.Attack(target, isFlanking, flankBonus, flankPartnerName, null, null, aooWeapon, mobilityPenalty,
                unarmedStrike: aooKind == AoOAttackKind.UnarmedStrike, naturalWeapon: aooKind == AoOAttackKind.Natural);
            onResolved(result);
            if (result.Hit)
                MeleeReactionService.TriggerReactions(threatener, target, result);
        }

        Debug.Log($"[ThreatSystem] === END AoO ===");
        return result;
    }

    // ========================================================================
    // SHARED AoO RULES FOR MOVEMENT AND MANEUVERS
    // Used by the GameManager AoO helpers (ResolveMovementAoOsBeforeStep,
    // ResolveManeuverInitiationAoOs) so PCs, NPCs and summons follow one rule.
    // ========================================================================

    /// <summary>The mover's state captured before an AoO resolves.</summary>
    public struct MoverAoOSnapshot
    {
        public bool WasProne;
        public bool WasMovementBlocked;
        public bool WasGrappled;
    }

    public static MoverAoOSnapshot CaptureMoverState(CharacterController mover)
    {
        var snapshot = new MoverAoOSnapshot();
        if (mover == null || mover.Stats == null)
            return snapshot;

        snapshot.WasProne = mover.Stats.IsProne;
        snapshot.WasMovementBlocked = mover.Stats.MovementBlockedByCondition;
        snapshot.WasGrappled = mover.IsGrappling() || mover.HasCondition(CombatConditionType.Grappled);
        return snapshot;
    }

    /// <summary>
    /// True when the mover can take no turn actions: dead, dying, stable or unconscious
    /// (<see cref="CharacterController.CanTakeTurnActions"/>, or the Unconscious condition). A disabled creature
    /// (0 hp, or below 0 with Diehard) and a staggered one still act, so an AoO that leaves the mover at exactly 0 hp
    /// does not end its move, and one that drops it below 0 does (PHB p.145; decision D5 of batch 12, AI-053).
    /// </summary>
    public static bool IsMoverIncapacitated(CharacterController mover)
    {
        if (mover == null || mover.Stats == null)
            return true;

        return mover.IsDead || mover.IsUnconscious || mover.Stats.IsDead || !mover.CanTakeTurnActions();
    }

    /// <summary>
    /// PHB p.137: an attack of opportunity interrupts the provoking movement. Movement stops
    /// if the AoO incapacitates the mover, knocks it prone (a free trip such as a wolf's bite)
    /// or gives it a condition that prevents movement. Prone or blocking conditions the mover
    /// already had before the AoO do not stop it, so only what the AoO changed counts.
    /// </summary>
    public static bool ShouldStopMovementAfterAoO(CharacterController mover, MoverAoOSnapshot before, out string reason)
    {
        reason = string.Empty;
        if (IsMoverIncapacitated(mover))
        {
            reason = "incapacitated";
            return true;
        }

        if (!before.WasProne && mover.Stats.IsProne)
        {
            reason = "knocked prone";
            return true;
        }

        if (!before.WasMovementBlocked && mover.Stats.MovementBlockedByCondition)
        {
            reason = "unable to move";
            return true;
        }

        // An AoO's Improved Grab that takes hold (MM p.310; D8, CMB-170) ends the move: a grappled creature moves only
        // through the grapple (PHB p.156).
        if (!before.WasGrappled && (mover.IsGrappling() || mover.HasCondition(CombatConditionType.Grappled)))
        {
            reason = "grappled";
            return true;
        }

        return false;
    }

    /// <summary>
    /// The feat half of a maneuver's provocation. Table 8-2 and PHB p.154-158: Grapple, Sunder, Trip and Disarm provoke from
    /// the target unless the attacker has Improved Grapple, Improved Sunder, Improved Trip or Improved Disarm (trip is
    /// always the unarmed version here: a trip weapon's trip, which provokes nothing per PHB p.159, still resolves as the
    /// unarmed one, CMB-188). The unarmed half is <see cref="GetManeuverAoOProvokers"/>'s: a trip provokes only as an
    /// unarmed attack does, and an unarmed sunder or disarm provokes as one even with its Improved feat (PHB p.139, p.158;
    /// combat basics step 8, CMB-279, CMB-135).
    /// Bull rush provokes from every enemy that threatens the attacker; Improved Bull Rush only
    /// removes the defender's AoO (see <see cref="GetManeuverAoOProvokers"/>). Coup de Grace
    /// provokes from every threatening enemy (PHB p.153). Overrun provokes from the defender when the
    /// attacker moves into its space, Improved Overrun or not (PHB p.157 step 1, p.96; CMB-086).
    /// </summary>
    public static bool DoesManeuverProvokeAoO(SpecialAttackType type, CharacterController attacker)
    {
        CharacterStats stats = attacker != null ? attacker.Stats : null;
        switch (type)
        {
            case SpecialAttackType.Grapple:
                return stats == null || !stats.HasFeat("Improved Grapple");
            case SpecialAttackType.Sunder:
                return stats == null || !stats.HasFeat("Improved Sunder");
            case SpecialAttackType.Trip:
                return stats == null || !stats.HasFeat("Improved Trip");
            case SpecialAttackType.Disarm:
                return stats == null || !stats.HasFeat("Improved Disarm");
            case SpecialAttackType.BullRushAttack:
            case SpecialAttackType.BullRushCharge:
            case SpecialAttackType.CoupDeGrace:
            case SpecialAttackType.Overrun:
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// The enemies that get an AoO when <paramref name="attacker"/> starts this maneuver: each one
    /// still able to make an AoO this round (<see cref="CanMakeAoO"/>). For a bull rush at the end
    /// of a charge that includes enemies that already had a movement AoO during the charge: entering
    /// the defender's space is the bull rush's own provocation (PHB p.154), separate from the charge
    /// movement, whose squares PHB p.138 counts as one opportunity (owner decision 2026-10-07). So
    /// only an enemy with an AoO left this round, normally through Combat Reflexes, takes a second.
    /// The main-hand maneuver weapon: <see cref="GetManeuverAoOProvokers(CharacterController, CharacterController, SpecialAttackType, List{CharacterController}, ItemData)"/>
    /// with the attacker's main weapon (the AI's odds, TargetNumbers.ManeuverAoOProvokers).
    /// </summary>
    public static List<CharacterController> GetManeuverAoOProvokers(
        CharacterController attacker,
        CharacterController target,
        SpecialAttackType type,
        List<CharacterController> allCharacters)
        => GetManeuverAoOProvokers(attacker, target, type, allCharacters, attacker != null ? attacker.GetEquippedMainWeapon() : null);

    /// <summary>
    /// <see cref="GetManeuverAoOProvokers(CharacterController, CharacterController, SpecialAttackType, List{CharacterController})"/>
    /// with the weapon the maneuver is made with (<paramref name="maneuverWeapon"/>: the maneuver core's paid weapon, null
    /// for an unarmed or natural attempt). The unarmed attack rule (PHB p.139; combat basics step 8, CMB-279, CMB-135):
    /// a trip is an unarmed melee touch attack that provokes "as normal for unarmed attacks" (PHB p.158), so it provokes
    /// from the target only when the attacker's unarmed attack is not armed and the target is
    /// (CharacterController.DoesUnarmedAttackProvoke), and Improved Trip removes even that (PHB p.96); a sunder or disarm
    /// made with no melee weapon is an unarmed attack, so it provokes from an armed target when the attacker is not armed,
    /// even with Improved Sunder or Improved Disarm, which remove only the maneuver's own AoO (owner interpretation
    /// 2026-10-11, CMB-141). The grapple keeps PHB p.156.
    /// </summary>
    public static List<CharacterController> GetManeuverAoOProvokers(
        CharacterController attacker,
        CharacterController target,
        SpecialAttackType type,
        List<CharacterController> allCharacters,
        ItemData maneuverWeapon)
    {
        var provokers = new List<CharacterController>();
        if (attacker == null || attacker.Stats == null)
            return provokers;

        // Joining a grapple (PHB p.157; combat basics step 20, CMB-121): a target that is already grappling someone else
        // gets no attack of opportunity against the creature that joins.
        if (type == SpecialAttackType.Grapple && GrappleEntryRules.IsJoin(target))
            return provokers;

        bool unarmedProvokes = IsUnarmedManeuver(type, maneuverWeapon) && target != null && attacker.DoesUnarmedAttackProvoke(target);
        bool provokes = type == SpecialAttackType.Trip
            ? DoesManeuverProvokeAoO(type, attacker) && unarmedProvokes
            : DoesManeuverProvokeAoO(type, attacker) || ((type == SpecialAttackType.Sunder || type == SpecialAttackType.Disarm) && unarmedProvokes);
        if (!provokes)
            return provokers;

        if (type == SpecialAttackType.CoupDeGrace)
        {
            provokers = GetThreateningEnemies(attacker.GridPosition, attacker, allCharacters);
        }
        else if (type == SpecialAttackType.BullRushAttack || type == SpecialAttackType.BullRushCharge)
        {
            // PHB p.154: moving into the defender's space provokes from each opponent that
            // threatens you, including the defender; Improved Bull Rush spares only the defender.
            provokers = GetEnemiesThreateningFootprint(attacker, allCharacters);
            if (attacker.Stats.HasFeat("Improved Bull Rush"))
                provokers.Remove(target);
        }
        else if (target != null && target.Stats != null && !target.Stats.IsDead
            && GetEnemiesThreateningFootprint(attacker, allCharacters).Contains(target))
        {
            // Only a target that threatens the attacker gets the AoO (PHB p.137): a reach-weapon
            // disarm or sunder against a foe that cannot reach back provokes nothing.
            provokers.Add(target);
        }

        provokers.RemoveAll(enemy => enemy == null || enemy.Stats == null || enemy.Stats.IsDead || !CanMakeAoOAgainst(enemy, attacker));
        return provokers;
    }

    /// <summary>
    /// True when the maneuver is an unarmed attack (PHB p.139): every trip (an unarmed melee touch attack, PHB p.158; a trip
    /// weapon's trip still resolves as the unarmed one, CMB-188), and a sunder or disarm made with no melee weapon
    /// (<paramref name="weapon"/> null or not a melee weapon: an unarmed strike, or a natural attack, which
    /// CharacterController.DoesUnarmedAttackProvoke counts as armed).
    /// </summary>
    public static bool IsUnarmedManeuver(SpecialAttackType type, ItemData weapon)
    {
        switch (type)
        {
            case SpecialAttackType.Trip:
                return true;
            case SpecialAttackType.Sunder:
            case SpecialAttackType.Disarm:
                return weapon == null || !weapon.IsWeapon || weapon.WeaponCat != WeaponCategory.Melee;
            default:
                return false;
        }
    }

    /// <summary>
    /// The enemies that get an AoO when <paramref name="actor"/> stands up from prone (PHB p.143,
    /// Table 8-2): every living enemy that threatens any square of its footprint and can still
    /// make an AoO. Shared by the PC Stand Up button and the AI stand-up step (CMB-074); the rule of every action that
    /// provokes in place (<see cref="GetActionAoOProvokers"/>).
    /// </summary>
    public static List<CharacterController> GetStandUpAoOProvokers(CharacterController actor, List<CharacterController> allCharacters)
        => GetActionAoOProvokers(actor, allCharacters);

    /// <summary>
    /// The enemies that get an AoO when <paramref name="actor"/> takes an action that provokes in place (PHB p.137,
    /// Table 8-2: drinking a potion, reading a scroll, loading a crossbow): every living enemy that threatens any square
    /// of its footprint and can still make an AoO. The action catalog's one non-movement AoO loop reads it
    /// (GameManager.ResolveActionProvocation, batch 13 step 3).
    /// </summary>
    public static List<CharacterController> GetActionAoOProvokers(CharacterController actor, List<CharacterController> allCharacters)
    {
        var provokers = GetEnemiesThreateningFootprint(actor, allCharacters);
        provokers.RemoveAll(enemy => enemy == null || enemy.Stats == null || enemy.Stats.IsDead || !CanMakeAoOAgainst(enemy, actor));
        return provokers;
    }

    /// <summary>
    /// The enemies that get an attack of opportunity when <paramref name="mover"/>, having won a grapple hold, moves into
    /// <paramref name="target"/>'s space with its base at <paramref name="destination"/>, at the target's height (PHB p.156
    /// step 4; combat basics step 20, CMB-294). The move is free and does not count as movement, but it provokes as moving
    /// does, so it is the movement rule (<see cref="AnalyzePathForAoOs"/>, one step): only the squares the mover vacates
    /// provoke (GRID-023; a climb or dive to the target's height vacates its whole space at the old height), at the height
    /// it held there; one movement opportunity per opponent per round (CMB-128, owner ruling 2026-10-08), cover and line of
    /// effect as for any move; never the target; each still able to make one against it (<see cref="CanMakeAoOAgainst"/>).
    /// Empty when the mover is already there. Pure: the resolver (GameManager.ResolveGrappleEntryMoveAoOs) and the AI's
    /// estimate (TargetNumbers.GrappleEntryProvokers) read the same list.
    /// </summary>
    public static List<CharacterController> GetGrappleEntryMoveAoOProvokers(CharacterController mover, CharacterController target,
        Vector2Int destination, List<CharacterController> allCharacters)
    {
        var provokers = new List<CharacterController>();
        if (mover == null || mover.Stats == null || target == null || allCharacters == null)
            return provokers;
        int arrivalFeet = target.ElevationFeet;
        if (destination == mover.GridPosition && arrivalFeet == mover.ElevationFeet)
            return provokers;

        List<AoOThreatInfo> infos = AnalyzePathForAoOs(mover, new List<Vector2Int> { destination }, allCharacters,
            excludedThreateners: new List<CharacterController> { target }, pathElevationsFeet: new List<int> { arrivalFeet });
        for (int i = 0; i < infos.Count; i++)
        {
            CharacterController enemy = infos[i] != null ? infos[i].Threatener : null;
            if (enemy == null || enemy.Stats == null || enemy.Stats.IsDead || provokers.Contains(enemy) || !CanMakeAoOAgainst(enemy, mover))
                continue;
            provokers.Add(enemy);
        }
        return provokers;
    }

    /// <summary>Every enemy that threatens any square of <paramref name="actor"/>'s footprint.</summary>
    private static List<CharacterController> GetEnemiesThreateningFootprint(CharacterController actor, List<CharacterController> allCharacters)
    {
        var provokers = new List<CharacterController>();
        if (actor == null || actor.Stats == null)
            return provokers;

        provokers = GetThreateningEnemies(actor.GridPosition, actor, allCharacters);
        List<Vector2Int> footprint = actor.GetOccupiedSquares();
        if (footprint != null)
        {
            for (int i = 0; i < footprint.Count; i++)
            {
                if (footprint[i] == actor.GridPosition)
                    continue;

                List<CharacterController> squareThreats = GetThreateningEnemies(footprint[i], actor, allCharacters);
                for (int j = 0; j < squareThreats.Count; j++)
                {
                    if (!provokers.Contains(squareThreats[j]))
                        provokers.Add(squareThreats[j]);
                }
            }
        }

        return provokers;
    }

    /// <summary>
    /// Whether an initiation AoO stops the maneuver. A hit foils a Grapple or Sunder attempt
    /// (RAW differs, CMB-083). A Disarm fails only if the AoO deals damage (PHB p.155). Trip,
    /// Bull Rush and Coup de Grace go ahead unless the attacker is incapacitated.
    /// </summary>
    public static bool DoesManeuverAoODisruptAttempt(SpecialAttackType type, CombatResult aooResult)
    {
        if (aooResult == null || !aooResult.Hit || !CanManeuverAoOHitDisruptAttempt(type))
            return false;

        return type != SpecialAttackType.Disarm || aooResult.TotalDamage > 0;
    }

    /// <summary>
    /// The maneuvers an initiation AoO that hits can stop (<see cref="DoesManeuverAoODisruptAttempt"/>): Grapple and Sunder
    /// on a hit, Disarm on a hit that deals damage. The AI's odds read it (DND35.AI.Valuation.ManeuverOdds, batch 14 step 8).
    /// </summary>
    internal static bool CanManeuverAoOHitDisruptAttempt(SpecialAttackType type)
        => type == SpecialAttackType.Grapple || type == SpecialAttackType.Sunder || type == SpecialAttackType.Disarm;

    public static string GetManeuverAoOLabel(SpecialAttackType type)
    {
        switch (type)
        {
            case SpecialAttackType.Grapple: return "Grapple";
            case SpecialAttackType.Sunder: return "Sunder";
            case SpecialAttackType.Trip: return "Trip";
            case SpecialAttackType.Disarm: return "Disarm";
            case SpecialAttackType.BullRushAttack:
            case SpecialAttackType.BullRushCharge: return "Bull Rush";
            case SpecialAttackType.CoupDeGrace: return "Coup de Grace";
            case SpecialAttackType.Overrun: return "Overrun";
            default: return type.ToString();
        }
    }

    // ========================================================================
    // SIMPLE PATH GENERATION
    // ========================================================================

    /// <summary>
    /// Generate a simple straight-line path from start to destination.
    /// Moves one step at a time toward the destination.
    /// This is used when no complex pathfinding is needed.
    /// </summary>
    /// <param name="start">Starting position (excluded from path).</param>
    /// <param name="destination">Target position (included in path).</param>
    /// <returns>List of grid positions forming the path (excluding start).</returns>
    public static List<Vector2Int> GenerateSimplePath(Vector2Int start, Vector2Int destination)
    {
        var path = new List<Vector2Int>();
        Vector2Int current = start;

        int maxSteps = 50; // Safety limit
        int steps = 0;

        while (current != destination && steps < maxSteps)
        {
            int dx = System.Math.Sign(destination.x - current.x);
            int dy = System.Math.Sign(destination.y - current.y);
            current = new Vector2Int(current.x + dx, current.y + dy);
            path.Add(current);
            steps++;
        }

        return path;
    }
}
