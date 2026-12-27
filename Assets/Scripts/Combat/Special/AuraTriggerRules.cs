using System;
using System.Collections.Generic;
using DND35.AI.Knowledge;
using UnityEngine;

/// <summary>
/// The sight and fear auras' own triggers (batch 16 step 18, docs/designs/mm_specials_batch16.md R9, R11, DR9; CRE-079).
/// Each is an <see cref="AuraAbilityDefinition"/> whose <see cref="AuraAbilityDefinition.Trigger"/> is not the bearer's
/// turn start (GameManager.ProcessTurnStartAura skips them), resolved here the same for every bearer and every creature,
/// PC or NPC:
/// <list type="bullet">
/// <item><b>Sight</b> (<see cref="SightSaveAtTurnStart"/>; the mummy's despair, MM p.190; the lich's fear aura, MM p.167): at the start of each creature's
/// turn, whether or not it can act (GameManager.BeginCombatantTurn, beside the gaze saves, before the turn-skip gate and the
/// IsControllable fork), the creature saves against each such bearer it sees (DR9: the gaze rule's sight test,
/// GazeRules.SightTest: eyes open, not blinded, perceiving the bearer, line of effect; no range but sight: the entry names
/// none). Delegated RAW reading 2026-12-03: "the viewer" is every creature that sees the mummy, allies included, at its own
/// turn start, the moment it looks, as a gaze's looker.</item>
/// <item><b>Standard action</b> (<see cref="Use"/>, run by the catalog's sonic-attack entry, SonicAttackActionExecutor,
/// from the PC's Monster Abilities list and the AI's TrySonicAttackOptionTurn alike; MM p.315: a sonic attack follows the
/// spread rules, measured from the creature, and a supernatural ability is a standard action unless noted): the
/// krenshar's scare (MM p.163, as the scare spell from a 3rd-level caster: one living creature of fewer than 6 Hit Dice
/// within 130 ft., frightened 3 rounds, Will partial: shaken 1 round, PHB p.274, p.208), the cloaker's moan with its four
/// effects (MM p.36: unnerve, a 60-ft. spread, -2 on attack and damage rolls with no save; fear, a 30-ft. spread, panicked
/// 2 rounds; nausea, a 30-ft. cone, prone and nauseated 1d4+1 rounds; stupor, one creature within 30 ft., paralyzed as by
/// hold monster for 5 rounds, no immunity after a save) and the shadow mastiff's bay (MM p.222: a 300-ft. spread, every
/// creature but evil outsiders, panicked 2d4 rounds, immune whether or not it saves).</item>
/// </list>
/// The shared parts are GameManager.ApplyAuraEffect (the effect by id), <see cref="AuraEffectRules.Immunity"/> (the
/// immunities by effect, fear, mind-affecting, the 24-hour ledger keyed by the effect's full name) and
/// <see cref="AuraEffectRules.ScopeRefusal"/> (allies, evil outsiders, own kind). Every save is marked
/// (<see cref="SpecialTrace.AuraSave"/>, outside the hashed trace) and logged.
/// </summary>
public static class AuraTriggerRules
{
    /// <summary>The dice context of a viewer's save against a sight-triggered aura (SaveRollRules; a test can force it by this label).</summary>
    public const string SightSaveDiceContext = "Sight aura save";

    /// <summary>The dice context of a creature's save against a sonic attack (the scare, the moan, the bay).</summary>
    public const string ActionSaveDiceContext = "Sonic attack save";

    /// <summary>The dice context of a sight aura's or a sonic attack's duration roll (DiceService).</summary>
    public const string DurationDiceContext = "Aura duration";

    /// <summary>The source category of the conditions these effects apply (ConditionService).</summary>
    public const string SourceCategory = "Aura";

    // ── Lookups ────────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary><paramref name="c"/>'s sight-triggered aura (the mummy's despair, the lich's fear aura), or null.</summary>
    public static AuraAbilityDefinition SightAuraOf(CharacterController c)
    {
        AuraAbilityDefinition aura = c != null && c.HasAuraAbility ? c.GetAuraAbilityDefinition() : null;
        return aura != null && !aura.IsGaze && aura.Trigger == AuraTrigger.Sight ? aura : null;
    }

    /// <summary><paramref name="c"/>'s ability used as a standard action (the scare, the moan, the bay), or null.</summary>
    public static AuraAbilityDefinition ActionAuraOf(CharacterController c)
    {
        AuraAbilityDefinition aura = c != null && c.HasAuraAbility ? c.GetAuraAbilityDefinition() : null;
        return aura != null && !aura.IsGaze && aura.Trigger == AuraTrigger.StandardAction ? aura : null;
    }

    /// <summary>The effects <paramref name="aura"/> chooses among: its <see cref="AuraAbilityDefinition.Modes"/>, or itself alone.</summary>
    public static List<AuraAbilityDefinition> ModesOf(AuraAbilityDefinition aura)
    {
        var list = new List<AuraAbilityDefinition>();
        if (aura == null)
            return list;
        if (aura.Modes != null && aura.Modes.Count > 0)
        {
            for (int i = 0; i < aura.Modes.Count; i++)
                if (aura.Modes[i] != null)
                    list.Add(aura.Modes[i]);
        }
        else
        {
            list.Add(aura);
        }
        return list;
    }

    /// <summary>
    /// The effect of <paramref name="c"/>'s standard-action ability that <paramref name="variant"/> names (a mode's
    /// <see cref="AuraAbilityDefinition.ModeLabel"/>, ignoring case), the first one when <paramref name="variant"/> is
    /// empty, or null when it names none.
    /// </summary>
    public static AuraAbilityDefinition ModeOf(CharacterController c, string variant)
    {
        List<AuraAbilityDefinition> modes = ModesOf(ActionAuraOf(c));
        if (modes.Count == 0)
            return null;
        if (string.IsNullOrEmpty(variant))
            return modes[0];
        for (int i = 0; i < modes.Count; i++)
            if (string.Equals(modes[i].ModeLabel, variant, StringComparison.OrdinalIgnoreCase))
                return modes[i];
        return null;
    }

    /// <summary>Whether the effect <paramref name="mode"/> is aimed at a creature (a cone or a single target) rather than spread from the user.</summary>
    public static bool NeedsTarget(AuraAbilityDefinition mode) => mode != null && mode.Area != AuraArea.Spread;

    /// <summary>The range of <paramref name="mode"/> in squares (at least 1).</summary>
    public static int RangeSquares(AuraAbilityDefinition mode) => mode != null ? Mathf.Max(1, mode.RangeFeet / 5) : 1;

    // ── The sight trigger (the mummy's despair, MM p.190; DR9) ────────────────────────────────────────────────────

    /// <summary>
    /// The saves of <paramref name="viewer"/> at the start of its turn against the sight-triggered auras of the creatures
    /// among <paramref name="all"/> (see the class summary): for each bearer in scope (<see cref="AuraEffectRules.ScopeRefusal"/>)
    /// that it sees (GazeRules.SightTest) and is not immune to (<see cref="AuraEffectRules.Immunity"/>: fear, mind-affecting,
    /// paralysis by type, the 24-hour ledger), it saves through the one save roll; when the aura grants immunity whether or
    /// not the creature saves (MM p.190), the ledger records it first; a failure applies the effect (GameManager.ApplyAuraEffect:
    /// the despair's paralysis, with Helpless) for the rolled rounds. The same for every creature, PC or NPC. True when any
    /// effect was applied (the caller refreshes the panels; the turn-skip gate that follows takes a paralyzed viewer's turn).
    /// </summary>
    public static bool SightSaveAtTurnStart(CharacterController viewer, IList<CharacterController> all, GameManager gm)
    {
        if (viewer == null || viewer.Stats == null || all == null || gm == null || gm.CurrentPhase == GameManager.TurnPhase.CombatOver)
            return false;
        bool affected = false;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController bearer = all[i];
            AuraAbilityDefinition aura = SightAuraOf(bearer);
            if (aura == null || bearer == viewer)
                continue;
            if (CombatEndRules.IsOutOfFight(viewer) || gm.CurrentPhase == GameManager.TurnPhase.CombatOver)
                break;
            if (ResolveSightSave(viewer, bearer, aura, gm))
                affected = true;
        }
        return affected;
    }

    private static bool ResolveSightSave(CharacterController viewer, CharacterController bearer, AuraAbilityDefinition aura, GameManager gm)
    {
        string viewerName = viewer.Stats.CharacterName;
        string bearerName = bearer.Stats != null ? bearer.Stats.CharacterName : "a creature";
        string scope = AuraEffectRules.ScopeRefusal(bearer, viewer, aura);
        if (scope != null)
            return false;
        GazeRules.Look sight = GazeRules.SightTest(viewer, bearer, aura.RangeFeet);
        if (!sight.Looking)
        {
            Debug.Log($"[SightAura] {viewerName} vs {bearerName}'s {aura.FullName}: no save, {sight.Reason}");
            return false;
        }
        string immune = AuraEffectRules.Immunity(viewer, bearer, aura);
        if (immune != null)
        {
            Debug.Log($"[SightAura] {viewerName} vs {bearerName}'s {aura.FullName}: no save, {immune}");
            return false;
        }

        // Where only a success grants immunity (the lich), a creature its aura already holds makes no new save.
        if (!aura.ImmuneAfterAnySave && AuraEffectRules.AlreadyHeldBy(viewer, bearer, aura))
        {
            Debug.Log($"[SightAura] {viewerName} vs {bearerName}'s {aura.FullName}: no save, already affected by it");
            return false;
        }

        SaveResult save = RollSave(viewer, bearer, aura, SightSaveDiceContext);
        string roll = $"{save.TypeName}{PartyLog.Save(viewer, $"{save.Roll}+{save.Modifier}=", save.Total, save.NaturalSuffix)} vs DC {aura.SaveDC}{save.NaturalSuffix}";
        if (ScenarioHooks.Special != null)
            SpecialTrace.Mark(SpecialTrace.AuraSave, viewer, bearerName + "|" + aura.FullName + "|sight|" + sight.Reason + "|" + PartyLog.Plain(roll) + "|" + (save.Saved ? "saved" : "failed"));
        RecordImmunity(viewer, bearer, aura, save.Saved);

        if (save.Saved)
        {
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Success("💪", $"{PartyLog.Who(viewer, viewerName)} sees {PartyLog.Who(bearer, bearerName)} and resists its {aura.FullName} ({roll})"
                + (aura.ImmuneAfterAnySave || aura.GrantsImmunityOnSave ? $"; immune to {PartyLog.Who(bearer, bearerName)}'s {aura.FullName} for 24 hours." : ".")));
            return false;
        }

        int rounds = AuraEffectRules.RollDurationRounds(aura, DurationDiceContext);
        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("😱", $"{PartyLog.Who(viewer, viewerName)} sees {PartyLog.Who(bearer, bearerName)} and fails its save against its {aura.FullName} ({roll})!"
            + (aura.ImmuneAfterAnySave ? $" It is immune to {PartyLog.Who(bearer, bearerName)}'s {aura.FullName} for 24 hours." : string.Empty)));
        string what = gm.ApplyAuraEffect(bearer, viewer, aura, rounds, SourceCategory);
        if (!string.IsNullOrEmpty(what))
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("😱", "  " + what));
        return true;
    }

    // ── The standard-action uses (the scare, the moan, the bay) ───────────────────────────────────────────────────

    /// <summary>
    /// Why <paramref name="user"/> cannot aim its effect <paramref name="mode"/> at <paramref name="target"/> from where
    /// it stands, or null when it can (pure; the sonic-attack executor's target gate, the PC's target list and the AI's
    /// candidates read it): a spread needs no target (any target is ignored); a single target is another creature in the
    /// fight, never the user's charmer or controller (CharmRules.RefusesToHarm, the cone too), that the user sees (PHB p.175: a target is seen), within the effect's range (the 3D creature distance) and in
    /// line of effect; a cone needs <paramref name="aim"/>, the one its user chose, to start here (AoESystem.DirectedAimRefusal, which
    /// says nothing of who is there), or without one a cone to choose (<see cref="ConeAim"/>).
    /// </summary>
    public static string AimRefusal(CharacterController user, AuraAbilityDefinition mode, CharacterController target, GameManager gm, AreaAim aim = null)
    {
        if (user == null || mode == null)
            return "no ability";
        if (mode.Area == AuraArea.Spread)
            return null;
        if (target == null || target.Stats == null || CombatEndRules.IsOutOfFight(target))
            return "no target in the fight";
        if (target == user)
            return "a creature does not aim its " + mode.FullName + " at itself";
        // The charm or control link (PHB p.209; DC5): no hostile use aimed at the charmer or the controller, as the legal
        // set's charm bar (ActorActionSet). A spread that takes it in is CMB-211.
        if (CharmRules.RefusesToHarm(user, target))
            return CharmRules.RefusalFor(user, target);
        string name = target.Stats.CharacterName;
        if (mode.Area == AuraArea.Cone)
        {
            if (gm == null || gm.Grid == null)
                return "no grid";
            if (aim != null)
                return AoESystem.DirectedAimRefusal(user, AoEShape.Cone, RangeSquares(mode), aim);
            return ConeAim(user, mode, target, gm) == null ? "no " + mode.RangeFeet + "-ft. cone of the " + mode.FullName + " reaches " + name + " from here" : null;
        }
        if (!user.CanVisuallyPerceive(target))
            return "cannot see " + name + " to choose it (PHB p.175)";
        int distance = user.GetMinimumDistanceToTarget(target, chebyshev: false);
        if (distance > RangeSquares(mode))
            return name + " is beyond the " + mode.RangeFeet + " ft. of the " + mode.FullName;
        if (!CreatureLineOfEffect.HasLineOfEffect(user, target))
            return "no line of effect to " + name;
        return null;
    }

    /// <summary>
    /// The cone of <paramref name="user"/>'s effect <paramref name="mode"/> at <paramref name="target"/>, as a breath's is chosen: from the user's
    /// space, over the target where the user has it, by what the user knows (AoESystem.BestDirectedAimAt, PHB p.175). Null when none
    /// reaches it and for an effect that is no cone. Its chooser hands it on in ActionContext.Aim (batch 17 step 21). Pure.
    /// </summary>
    public static AreaAim ConeAim(CharacterController user, AuraAbilityDefinition mode, CharacterController target, GameManager gm)
        => user == null || target == null || mode == null || mode.Area != AuraArea.Cone || gm == null || gm.Grid == null ? null
            : AoESystem.BestDirectedAimAt(user, user.GridPosition, AoEShape.Cone, RangeSquares(mode), target, gm.Grid);

    /// <summary>
    /// The creatures in the area of <paramref name="user"/>'s effect <paramref name="mode"/> aimed at
    /// <paramref name="target"/> (pure; no scope or immunity test yet): a spread, every other creature in the fight within
    /// its radius of the user's space (MM p.315: measured from the creature; the 3D creature distance, as the turn-start
    /// aura) that the spread reaches round the walls (<see cref="SpreadSquares"/>); a cone, every creature whose space meets the cone (AoESystem.IsCreatureInArea); a single target, the target.
    /// The cone goes along <paramref name="cone"/>, or without one along <see cref="ConeAim"/>'s, and whom it takes is the truth; with
    /// <paramref name="known"/> the answer is what that observer believes instead (an estimate, batch 17 step 21).
    /// </summary>
    public static List<CharacterController> CreaturesInArea(CharacterController user, AuraAbilityDefinition mode, CharacterController target,
        IList<CharacterController> all, GameManager gm, KnownSpaces known = null, AreaAim cone = null)
    {
        var result = new List<CharacterController>();
        if (user == null || mode == null || all == null)
            return result;
        // Whether one has fallen shows only on one that is seen.
        bool OutOfFight(CharacterController c) => (known == null || known.IsSeen(c)) && CombatEndRules.IsOutOfFight(c);
        switch (mode.Area)
        {
            case AuraArea.Single:
                if (target != null && target != user && target.Stats != null && !OutOfFight(target))
                    result.Add(target);
                return result;
            case AuraArea.Cone:
            {
                AreaAim aim = cone ?? ConeAim(user, mode, target, gm);
                if (aim == null)
                    return result;
                for (int i = 0; i < all.Count; i++)
                {
                    CharacterController c = all[i];
                    if (c == null || c == user || c.Stats == null || OutOfFight(c))
                        continue;
                    if (known != null ? known.InArea(aim, c) : AoESystem.IsCreatureInArea(aim, c))
                        result.Add(c);
                }
                return result;
            }
            default:
            {
                int radius = RangeSquares(mode);
                HashSet<Vector2Int> spread = SpreadSquares(user, radius);
                for (int i = 0; i < all.Count; i++)
                {
                    CharacterController c = all[i];
                    if (c == null || c == user || c.Stats == null || OutOfFight(c))
                        continue;
                    if (known != null && !known.IsSeen(c)
                        ? known.TryGet(user, out CreatureLineOfEffect.Space from) && known.TryGet(c, out CreatureLineOfEffect.Space there)
                            && from.DistanceSquaresTo(there) <= radius && SpreadReaches(spread, user, there, known.SquaresOf(c))
                        : user.GetMinimumDistanceToTarget(c, chebyshev: false) <= radius && SpreadReaches(spread, user, c))
                        result.Add(c);
                }
                return result;
            }
        }
    }

    private static readonly Vector2Int[] Steps =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1),
    };

    /// <summary>
    /// The squares a spread of <paramref name="radius"/> squares from <paramref name="user"/>'s space reaches (MM p.315: a
    /// sonic attack follows the spread rules; PHB p.175: a spread turns corners, and its distance is counted along the way
    /// it travels, every second diagonal as two), or null while no barrier to line of effect stands (every square within
    /// the radius is reached). A wall's own square is reached but not passed, a diagonal step does not slip between two
    /// wall squares, and a Resilient Sphere lets nothing in or out. Flat: the walls' tops are read only for a creature
    /// aloft (<see cref="SpreadReaches"/>). Pure.
    /// </summary>
    internal static HashSet<Vector2Int> SpreadSquares(CharacterController user, int radius)
    {
        if (user == null || !LineOfEffectService.HasBlockers)
            return null;
        HashSet<Vector2Int> walls = LineOfEffectService.GetAllBlockerCells();
        SquareGrid grid = GameManager.Instance != null ? GameManager.Instance.Grid : null;
        bool onGrid = grid != null && grid.IsValidPosition(user.GridPosition);
        var reached = new HashSet<Vector2Int>();
        // Breadth first by distance; z is the number of diagonals so far, odd or even (the next diagonal costs 2 or 1).
        var done = new HashSet<Vector3Int>();
        var byDistance = new List<Vector3Int>[radius + 1];
        for (int d = 0; d <= radius; d++)
            byDistance[d] = new List<Vector3Int>();
        foreach (Vector2Int start in user.GetOccupiedSquares())
            byDistance[0].Add(new Vector3Int(start.x, start.y, 0));
        for (int d = 0; d <= radius; d++)
        {
            for (int i = 0; i < byDistance[d].Count; i++)
            {
                Vector3Int state = byDistance[d][i];
                if (!done.Add(state))
                    continue;
                var from = new Vector2Int(state.x, state.y);
                reached.Add(from);
                if (d > 0 && IsWallSquare(from, walls))
                    continue;
                for (int s = 0; s < Steps.Length; s++)
                {
                    bool diagonal = s >= 4;
                    int next = d + (diagonal && state.z == 1 ? 2 : 1);
                    Vector2Int to = from + Steps[s];
                    if (next > radius || (onGrid && !grid.IsValidPosition(to)) || LineOfEffectService.IsBlocked(from, to))
                        continue;
                    if (diagonal && IsWallSquare(new Vector2Int(to.x, from.y), walls) && IsWallSquare(new Vector2Int(from.x, to.y), walls))
                        continue;
                    byDistance[next].Add(new Vector3Int(to.x, to.y, diagonal ? 1 - state.z : state.z));
                }
            }
        }
        return reached;
    }

    /// <summary>
    /// Whether <paramref name="square"/> is a wall's (nothing passes through it) and not the inside of a Resilient Sphere,
    /// whose squares the blockers list too: a line across a wall's square is blocked in all four directions.
    /// </summary>
    private static bool IsWallSquare(Vector2Int square, HashSet<Vector2Int> blockerSquares)
    {
        if (!blockerSquares.Contains(square))
            return false;
        for (int s = 0; s < Steps.Length; s += 2)
            if (!LineOfEffectService.IsBlocked(square + Steps[s], square + Steps[s + 1]))
                return false;
        return true;
    }

    /// <summary>
    /// Whether a spread whose squares are <paramref name="spread"/> (<see cref="SpreadSquares"/>; null: no barrier stands)
    /// reaches <paramref name="c"/>: a square of its space is among them, or, when it or <paramref name="user"/> is aloft,
    /// a straight line between their spaces clears the walls' tops (LineOfEffectService.IsBlocked at heights). The caller
    /// has tested the radius. Pure.
    /// </summary>
    internal static bool SpreadReaches(HashSet<Vector2Int> spread, CharacterController user, CharacterController c)
        => spread == null || SpreadReaches(spread, user, CreatureLineOfEffect.Space.Of(c), c.GetOccupiedSquares());

    private static bool SpreadReaches(HashSet<Vector2Int> spread, CharacterController user, CreatureLineOfEffect.Space at, List<Vector2Int> space)
    {
        if (spread == null)
            return true;
        for (int i = 0; i < space.Count; i++)
            if (spread.Contains(space[i]))
                return true;
        if (user.ElevationFeet <= 0 && at.BottomFeet <= 0)
            return false;
        foreach (Vector2Int from in user.GetOccupiedSquares())
            for (int i = 0; i < space.Count; i++)
                if (!LineOfEffectService.IsBlocked(from, space[i], user.ElevationFeet + VerticalGeometry.HeightFeet(user) * 0.5f,
                        at.MiddleFeet))
                    return true;
        return false;
    }

    /// <summary>
    /// The creatures <paramref name="user"/>'s effect <paramref name="mode"/> aimed at <paramref name="target"/> would
    /// call on to save now (pure): the area's creatures (<see cref="CreaturesInArea"/>) in scope
    /// (<see cref="AuraEffectRules.ScopeRefusal"/>) and not immune (<see cref="AuraEffectRules.Immunity"/>). The AI's
    /// valuation reads it through TargetNumbers.
    /// </summary>
    public static List<CharacterController> Subjects(CharacterController user, AuraAbilityDefinition mode, CharacterController target,
        IList<CharacterController> all, GameManager gm)
    {
        var result = new List<CharacterController>();
        foreach (CharacterController c in CreaturesInArea(user, mode, target, all, gm))
            if (AuraEffectRules.ScopeRefusal(user, c, mode) == null && AuraEffectRules.Immunity(c, user, mode) == null)
                result.Add(c);
        return result;
    }

    /// <summary>
    /// <paramref name="user"/> uses its effect <paramref name="mode"/> aimed at <paramref name="target"/> (the caller,
    /// SonicAttackActionExecutor, has checked <see cref="AimRefusal"/> and paid the standard action): for each creature in
    /// the area (<see cref="CreaturesInArea"/>) in scope and not immune, an effect with no save applies at once (the
    /// unnerve moan); otherwise the creature saves through the one save roll, the 24-hour ledger records it where the entry
    /// grants immunity (after a success, or whatever the result for the bay), a success applies the partial effect (the
    /// scare's shaken round) and a failure the effect for its rolled rounds (GameManager.ApplyAuraEffect), the nausea moan
    /// also knocking a creature on the ground prone. A cone goes along <paramref name="cone"/>, the aim that was checked. True when any effect was applied (the caller runs the combat-end check).
    /// </summary>
    public static bool Use(CharacterController user, AuraAbilityDefinition mode, CharacterController target, IList<CharacterController> all, GameManager gm,
        AreaAim cone = null)
    {
        if (user == null || user.Stats == null || mode == null || gm == null || gm.CurrentPhase == GameManager.TurnPhase.CombatOver)
            return false;
        string userName = user.Stats.CharacterName;
        string area = mode.Area == AuraArea.Spread ? mode.RangeFeet + "-ft. spread"
            : mode.Area == AuraArea.Cone ? mode.RangeFeet + "-ft. cone" + (target != null && target.Stats != null ? " toward " + PartyLog.Who(target) : string.Empty)
            : (target != null && target.Stats != null ? PartyLog.Who(target) : "one creature");
        string save = mode.NoSave ? "no save" : (mode.IsWillSave ? "Will" : "Fort") + " DC " + mode.SaveDC;
        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Special("🔊", $"{PartyLog.Who(user, userName)} uses its {mode.FullName}! ({area}, {save})"));

        bool affected = false;
        foreach (CharacterController c in CreaturesInArea(user, mode, target, all, gm, cone: cone))
        {
            if (CombatEndRules.IsOutOfFight(c))
                continue;
            string name = c.Stats.CharacterName;
            string scope = AuraEffectRules.ScopeRefusal(user, c, mode);
            if (scope != null)
            {
                Debug.Log($"[SonicAttack] {name} is not affected by {userName}'s {mode.FullName}: {scope}");
                if (mode.Area == AuraArea.Single)
                    gm.CombatUI?.ShowCombatLog(PartyLog.Because(c, CombatLogHelper.Info("🛡", $"  {PartyLog.Who(c, name)} is unaffected: {scope}.")));
                continue;
            }
            string immune = AuraEffectRules.Immunity(c, user, mode);
            if (immune != null)
            {
                gm.CombatUI?.ShowCombatLog(PartyLog.Because(c, CombatLogHelper.Info("🛡", $"  {PartyLog.Who(c, name)} is unaffected{PartyLog.Defense(c, $": {immune}")}.")));
                continue;
            }

            if (mode.NoSave)
            {
                int automatic = AuraEffectRules.RollDurationRounds(mode, DurationDiceContext);
                if (ScenarioHooks.Special != null)
                    SpecialTrace.Mark(SpecialTrace.AuraSave, c, userName + "|" + mode.FullName + "|action|no save|failed");
                string line = gm.ApplyAuraEffect(user, c, mode, automatic, SourceCategory);
                if (!string.IsNullOrEmpty(line))
                    gm.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🔊", "  " + line + " (no save)"));
                affected = true;
                continue;
            }

            SaveResult result = RollSave(c, user, mode, ActionSaveDiceContext);
            string roll = $"{result.TypeName}{PartyLog.Save(c, $"{result.Roll}+{result.Modifier}=", result.Total, result.NaturalSuffix)} vs DC {mode.SaveDC}{result.NaturalSuffix}";
            if (ScenarioHooks.Special != null)
                SpecialTrace.Mark(SpecialTrace.AuraSave, c, userName + "|" + mode.FullName + "|action|" + PartyLog.Plain(roll) + "|" + (result.Saved ? "saved" : "failed"));
            RecordImmunity(c, user, mode, result.Saved);

            if (result.Saved)
            {
                string immunityNote = mode.ImmuneAfterAnySave || mode.GrantsImmunityOnSave ? $"; immune to {userName}'s {mode.FullName} for 24 hours" : string.Empty;
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Success("💪", $"  {PartyLog.Who(c, name)} resists ({roll}){immunityNote}."));
                if (mode.HasPartialEffect)
                {
                    var partial = mode.Clone();
                    partial.Effect = mode.PartialEffect;
                    partial.Modes = null;
                    string partialLine = gm.ApplyAuraEffect(user, c, partial, Mathf.Max(1, mode.PartialRounds), SourceCategory);
                    if (!string.IsNullOrEmpty(partialLine))
                        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("😰", "  " + partialLine + " (the save's partial effect)"));
                    affected = true;
                }
                continue;
            }

            int rounds = AuraEffectRules.RollDurationRounds(mode, DurationDiceContext);
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🔊", $"  {PartyLog.Who(c, name)} fails its save ({roll})!"
                + (mode.ImmuneAfterAnySave ? $" It is immune to {PartyLog.Who(user, userName)}'s {mode.FullName} for 24 hours." : string.Empty)));
            // The nausea moan: affected characters fall prone (MM p.36). A creature aloft has no ground to fall prone on
            // (delegated RAW reading 2026-12-03; nausea does not stop its flight).
            if (mode.KnocksProne && c.ElevationFeet <= 0 && !c.HasCondition(CombatConditionType.Prone))
            {
                gm.ApplyCondition(c, CombatConditionType.Prone, -1, source: user, sourceNameOverride: userName, sourceCategory: SourceCategory, sourceId: mode.FullName);
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🔊", $"  {PartyLog.Who(c, name)} falls prone!"));
            }
            string what = gm.ApplyAuraEffect(user, c, mode, rounds, SourceCategory);
            if (!string.IsNullOrEmpty(what))
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🔊", "  " + what));
            affected = true;
        }
        // A special attack (MM p.36, p.163, p.222): heard, and it gives away a user that hid or lay still (batch 17 step 10).
        NoticeRules.Attacked(user);
        return affected;
    }

    // ── Shared ─────────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The save of <paramref name="c"/> against <paramref name="bearer"/>'s <paramref name="aura"/> through the one save
    /// roll (SpellSaveResolver.RollSave, SaveRollRules), as a fear effect when the aura is one (MM p.309; morale bonuses
    /// against fear, PHB p.44), an enchantment when it is, and with the bearer as the source (an alignment ward, PHB p.266).
    /// </summary>
    private static SaveResult RollSave(CharacterController c, CharacterController bearer, AuraAbilityDefinition aura, string diceContext)
    {
        CombatConditionType? condition = AuraEffectRules.ConditionFor(aura.Effect);
        SaveContext ctx = AIService.AuraSaveContext(aura, condition ?? CombatConditionType.Confused, bearer);
        return SpellSaveResolver.RollSave(c, AuraEffectRules.SaveTypeOf(aura), aura.SaveDC, ctx, diceContext);
    }

    /// <summary>
    /// The 24-hour immunity after a save (the encounter, as every aura immunity; the aura ledger under the effect's full
    /// name, so one moan effect's immunity is not another's, MM p.36): after any save where the entry says so (the
    /// despair, MM p.190; the bay, MM p.222), else after a success where it grants one (the babble, the scare, the moan's
    /// effects but the stupor).
    /// </summary>
    private static void RecordImmunity(CharacterController c, CharacterController bearer, AuraAbilityDefinition aura, bool saved)
    {
        if (aura.ImmuneAfterAnySave || (aura.GrantsImmunityOnSave && saved))
            AIService.GrantAuraSaveImmunity(c, bearer, aura.FullName);
    }
}
