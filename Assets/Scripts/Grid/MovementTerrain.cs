using System.Collections.Generic;
using UnityEngine;

/// <summary>How a square hinders one mover (<see cref="MovementTerrain.Classify"/>).</summary>
public enum SquareHindrance
{
    /// <summary>The square neither blocks nor slows this mover.</summary>
    None,
    /// <summary>The square slows this mover's movement (difficult terrain, Solid Fog).</summary>
    Slows,
    /// <summary>This mover cannot enter the square (off the grid, a wall, a Resilient Sphere's boundary).</summary>
    Blocks,
}

/// <summary>What the fogs, the clouds and the dark in a space do to one mover (<see cref="MovementTerrain.FogAt"/>).</summary>
public enum FogHindrance
{
    None,
    /// <summary>It cannot see its way (fog, sleet, darkness): double cost, no run, no charge, no 5-foot step.</summary>
    PoorVisibility,
    /// <summary>Solid Fog holds it to 5 ft. of progress, whatever its speed (PHB p.281), with the same bars.</summary>
    SolidFog,
}

/// <summary>
/// The one per-mover square question of movement, PC and NPC alike (owner interpretation 2026-10-29: "Charges need a clear
/// path unless they have some ability to bypass an object in their way, and they cannot end with two creatures spaces
/// overlapping"; docs/systems/RULES_COVERAGE.md 4.1). Whether a square blocks or slows THIS mover, with every movement
/// ability that bypasses a hindrance in one place (the exemptions below, and <see cref="ZoneHindersMovement"/> for the
/// spell zones, which the zones' own entry, save and Balance effects ask too). Normal movement asks it through
/// <see cref="SquareGridUtils.IsStepBlockedByBarrier"/>, <see cref="SquareGridUtils.IsCellBlockedByWall"/> and
/// <see cref="SquareGridUtils.IsDifficultTerrainForMovement"/> (the A*, the path cost, the move highlight, the 5-foot
/// step, the step executor); the charge planner asks <see cref="Classify"/> for every square of its line and of its end
/// space (GameManager.DescribeChargeSquareBlocker, DescribeChargeEndSpaceBlocker). Creatures in a square are not terrain:
/// the charge's creature rule is <see cref="ChargeRules.LetsChargePass"/>.
/// <list type="bullet">
/// <item>Blocks: off the grid; an intact Wall of Force square (PHB p.298, force: nothing passes); an intact Wall of Ice
/// square (PHB p.299) unless the mover passes solid objects; a Resilient Sphere's squares for a mover outside that sphere,
/// and every square outside it for a mover inside (PHB p.258, force).</item>
/// <item>Slows: difficult terrain (the squares the spell zones mark: Grease, Web, Entangle, Spike Stones, Plant Growth,
/// Soften Earth; PHB p.148) when one of the zones there hinders the mover; a fog, a cloud or sleet that takes the mover's
/// sight, darkness it cannot see through (PHB p.163 Table 9-4) and Solid Fog (PHB p.281), <see cref="FogAt"/>. What each costs a plain move is
/// <see cref="MoveCost.Into"/>'s, Sleet Storm's half speed (PHB p.280) included (<see cref="WalksOnSleetIce"/>).</item>
/// </list>
/// </summary>
public static class MovementTerrain
{
    // ── Exemptions: the movement abilities that bypass a hindrance ──────────────────────────────────────────────────

    /// <summary>
    /// Whether difficult terrain does not hamper <paramref name="mover"/> (PHB p.148: flying and incorporeal creatures are
    /// not hampered by difficult terrain): an incorporeal creature, or a flying one (<see cref="AerialMovementRules.IsFlying"/>;
    /// a flier that has landed stands on the ground until its next fly move takes it off, AerialMovementRules.TakeOff, batch 16 step 7,
    /// though its own move is priced as a flier's, <see cref="MovesFreeOfDifficultTerrain"/>;
    /// batch 16 step 2, R10 and delegated RAW reading DR7: at elevation 0 a flier flies low, so the ground effects free it too,
    /// DR12). A Web still holds a flier (<see cref="ZoneHindersMovement"/> asks <see cref="PassesSolidObjects"/> for it), Solid
    /// Fog any creature, and walls block it (<see cref="IsCellBlockedByWall"/>). A null mover (an object such as the Flaming
    /// Sphere, or a test with no creature) has no exemption.
    /// </summary>
    public static bool IgnoresDifficultTerrain(CharacterController mover)
        => mover != null && (mover.IsIncorporeal || AerialMovementRules.IsFlying(mover));

    /// <summary>
    /// Whether difficult terrain does not hamper <paramref name="mover"/>'s own movement: the movement-cost form of
    /// <see cref="IgnoresDifficultTerrain"/>, which reads the mode it moves in (<see cref="AerialMovementRules.MovesByFlying(CharacterController)"/>)
    /// rather than whether it is flying now, because taking off is part of a fly move (batch 16 step 7 review, DMG p.20): a
    /// flier that has landed prices its path, its 5-foot step and its charge line as a flier, as the move executor walks
    /// them once it has taken off. The movement questions ask it (<see cref="IsDifficultTerrain"/>, so the A*, the path
    /// cost, the move highlight, the 5-foot step and <see cref="Classify"/>); the standing questions (a zone's effect on a
    /// creature in it: Grease's fall save, Entangle's and Web's hold, Spike Stones' damage) keep <see cref="IgnoresDifficultTerrain"/>,
    /// so a landed flier stands in the grease.
    /// </summary>
    public static bool MovesFreeOfDifficultTerrain(CharacterController mover)
        => mover != null && (mover.IsIncorporeal || AerialMovementRules.MovesByFlying(mover));

    /// <summary>
    /// Whether <paramref name="mover"/> moves through solid objects: an incorporeal creature, which passes through solid
    /// objects at will but not force effects (MM p.310-311), so a Wall of Ice does not stop it and a Wall of Force or a
    /// Resilient Sphere does.
    /// </summary>
    public static bool PassesSolidObjects(CharacterController mover)
        => mover != null && mover.IsIncorporeal;

    /// <summary>
    /// Whether <paramref name="mover"/> moves normally despite magic that impedes movement (PHB p.233, Freedom of Movement,
    /// naming Solid Fog and Web among it), a spell's fog and sleet with it (<see cref="FogAt"/>, DR29 of batch 17; it gives no
    /// sight): the spell or the ring (<see cref="CharacterStats.FreedomOfMovementActive"/>) or the
    /// Travel domain's granted power (<see cref="CharacterStats.TravelDomainFreedomRounds"/>, PHB p.188).
    /// </summary>
    public static bool IgnoresMagicalImpediment(CharacterController mover)
    {
        CharacterStats stats = mover != null ? mover.Stats : null;
        return stats != null && (stats.FreedomOfMovementActive || stats.TravelDomainFreedomRounds > 0);
    }

    // ── The square question ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// How <paramref name="cell"/> hinders <paramref name="mover"/>, with <paramref name="reason"/> naming the hindrance as
    /// a noun phrase ("difficult terrain", "a wall"; null for <see cref="SquareHindrance.None"/>). The charge refuses a line
    /// or an end space where this is not None (PHB p.154); see the class summary for what blocks and what slows.
    /// </summary>
    public static SquareHindrance Classify(CharacterController mover, Vector2Int cell, out string reason)
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.Grid != null && gm.Grid.GetCell(cell) == null)
        {
            reason = "the edge of the battlefield";
            return SquareHindrance.Blocks;
        }
        if (IsCellBlockedByWall(mover, cell))
        {
            reason = "a wall";
            return SquareHindrance.Blocks;
        }
        if (IsSphereWallFor(mover, cell))
        {
            reason = "a Resilient Sphere";
            return SquareHindrance.Blocks;
        }
        if (IsDifficultTerrain(mover, cell))
        {
            reason = "difficult terrain";
            return SquareHindrance.Slows;
        }
        reason = null;
        // Sleet Storm's icy ground (PHB p.280) needs no question of its own: whoever its sleet does not hinder, the ice does not.
        if (AnyPoorVisibility() && FogOnSquare(mover, cell, mover != null ? mover.ElevationFeet : 0, mover != null ? VerticalGeometry.HeightFeet(mover) : 0f, out reason) != FogHindrance.None)
            return SquareHindrance.Slows;
        return SquareHindrance.None;
    }

    // ── Fog and darkness (batch 17 steps 4b and 5, R4, R6) ─────────────────────────────────────────────────────────

    /// <summary>Whether any square may keep a mover from seeing its way: a fog, a cloud or sleet in play, or a room that is not bright.</summary>
    public static bool AnyPoorVisibility() => LightField.CanHide || AnyFog();

    /// <summary>Whether any fog, cloud or sleet is in play (RunRules.ObscuresSight): without one, no square has to be asked.</summary>
    public static bool AnyFog()
    {
        IReadOnlyList<PersistentAreaEffect> zones = AreaEffectManager.ZonesInPlay;
        for (int i = 0; i < zones.Count; i++)
            if (RunRules.ObscuresSight(zones[i]))
                return true;
        return false;
    }

    /// <summary>
    /// What the fogs and clouds do to <paramref name="mover"/> with its space at <paramref name="anchor"/> and its feet at
    /// <paramref name="bottomFeet"/> (null: its own height), the thickest fog that any of its squares is in; <paramref name="what"/>
    /// names it. Fog, a cloud and sleet are poor visibility (PHB p.163 Table 9-4), which does not slow an incorporeal creature
    /// (MM p.311); Solid Fog slows any creature (PHB p.281). Freedom of Movement lifts both (PHB p.233, DR29). Darkness that the
    /// mover cannot see through is poor visibility too, on the same terms and counted once with a fog's (R4); it is no magic, so
    /// Freedom of Movement does not lift it, and the dim light of a Darkness spell is none (DR20). Blindness is the
    /// creature's own and is asked apart (<see cref="CannotSeeItsWay"/>). A null mover is not hindered.
    /// </summary>
    public static FogHindrance FogAt(CharacterController mover, Vector2Int anchor, int? bottomFeet, out string what)
    {
        what = null;
        if (mover == null || !AnyPoorVisibility())
            return FogHindrance.None;
        int feet = bottomFeet ?? mover.ElevationFeet;
        float height = VerticalGeometry.HeightFeet(mover);
        int size = Mathf.Max(1, mover.GetVisualSquaresOccupied());
        var worst = FogHindrance.None;
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                FogHindrance here = FogOnSquare(mover, new Vector2Int(anchor.x + x, anchor.y + y), feet, height, out string name);
                if (here <= worst)
                    continue;
                worst = here;
                what = name;
            }
        }
        return worst;
    }

    /// <summary><see cref="FogAt"/> for one square of the space.</summary>
    private static FogHindrance FogOnSquare(CharacterController mover, Vector2Int square, int bottomFeet, float heightFeet, out string what)
    {
        what = null;
        var worst = FogHindrance.None;
        IReadOnlyList<PersistentAreaEffect> zones = AreaEffectManager.ZonesInPlay;
        int count = zones.Count > 0 && !IgnoresMagicalImpediment(mover) ? zones.Count : 0;
        for (int i = 0; i < count; i++)
        {
            PersistentAreaEffect zone = zones[i];
            if (!RunRules.ObscuresSight(zone))
                continue;
            FogHindrance kind = zone is SolidFogAreaEffect ? FogHindrance.SolidFog
                : mover != null && mover.IsIncorporeal ? FogHindrance.None
                : FogHindrance.PoorVisibility;
            if (kind <= worst || !(mover != null ? zone.IsCellInArea(square, bottomFeet, heightFeet) : zone.IsCellInArea(square)))
                continue;
            // Blindsight finds its way through fog and sleet (R17, MM p.306): what is left of them is the ice underfoot.
            if (kind == FogHindrance.PoorVisibility && OtherSenses.BlindsightFeetOf(mover) > 0
                && !(zone is SleetStormAreaEffect && ZoneHindersMovement(mover, zone, forMove: true)))
                continue;
            worst = kind;
            what = zone is SolidFogAreaEffect ? "solid fog" : zone is SleetStormAreaEffect ? "a sleet storm" : zone.EffectName;
        }
        if (worst == FogHindrance.None && IsSlowedByDarkness(mover, square, bottomFeet, heightFeet))
        {
            worst = FogHindrance.PoorVisibility;
            what = Darkness;
        }
        return worst;
    }

    internal const string Darkness = "darkness";

    private static bool IsSlowedByDarkness(CharacterController mover, Vector2Int square, int bottomFeet, float heightFeet)
        => LightField.CanHide && mover != null && !mover.IsIncorporeal && LightField.IsDarkFor(mover, square, bottomFeet, heightFeet)
            && OtherSenses.BlindsightFeetOf(mover) == 0;

    /// <summary>
    /// Whether darkness alone slows <paramref name="mover"/> with its space at <paramref name="anchor"/> and its feet at
    /// <paramref name="bottomFeet"/> (null: its own height), whatever fog is there too.
    /// </summary>
    internal static bool IsSlowedByDarknessAt(CharacterController mover, Vector2Int anchor, int? bottomFeet)
    {
        if (!LightField.CanHide || mover == null)
            return false;
        float height = VerticalGeometry.HeightFeet(mover);
        int size = Mathf.Max(1, mover.GetVisualSquaresOccupied());
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
                if (IsSlowedByDarkness(mover, new Vector2Int(anchor.x + x, anchor.y + y), bottomFeet ?? mover.ElevationFeet, height))
                    return true;
        return false;
    }

    /// <summary>
    /// Whether <paramref name="mover"/>, with its space at <paramref name="anchor"/> and its feet at <paramref name="bottomFeet"/>
    /// (null: its own height), walks on the ice of a Sleet Storm: half speed (PHB p.280), whatever it sees. Not a creature whose
    /// own movement the ground does not hamper (flying, incorporeal), nor one with Freedom of Movement
    /// (<see cref="ZoneHindersMovement"/>).
    /// </summary>
    public static bool WalksOnSleetIce(CharacterController mover, Vector2Int anchor, int? bottomFeet)
    {
        if (mover == null)
            return false;
        int feet = bottomFeet ?? mover.ElevationFeet;
        IReadOnlyList<PersistentAreaEffect> zones = AreaEffectManager.ZonesInPlay;
        for (int i = 0; i < zones.Count; i++)
        {
            if (!(zones[i] is SleetStormAreaEffect sleet) || !ZoneHindersMovement(mover, sleet, forMove: true))
                continue;
            float height = VerticalGeometry.HeightFeet(mover);
            int size = Mathf.Max(1, mover.GetVisualSquaresOccupied());
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                    if (sleet.IsCellInArea(new Vector2Int(anchor.x + x, anchor.y + y), feet, height))
                        return true;
        }
        return false;
    }

    /// <summary>
    /// Whether <paramref name="mover"/> is hampered by being blinded: half speed (PHB p.89, the Blinded condition's row) and no
    /// 5-foot step (PHB p.304). Not an incorporeal creature, which moves at full speed even when it cannot see (MM p.311), nor one
    /// with blindsight (DMG p.290; <see cref="SightRules.IsBlind"/>).
    /// </summary>
    public static bool CannotSeeItsWay(CharacterController mover)
        => mover != null && !mover.IsIncorporeal && SightRules.IsBlind(mover);

    /// <summary>
    /// Why <paramref name="mover"/> may take no 5-foot step out of its space, or with <paramref name="destination"/> into that
    /// one, for want of sight, in fog or in the dark (null: it may): the step needs movement that nothing hampers (PHB p.144,
    /// p.163, p.304; DR22 of batch 17). A crawl is no such step.
    /// </summary>
    public static string FogStepRefusal(CharacterController mover, Vector2Int? destination = null)
    {
        if (CannotSeeItsWay(mover))
            return "Blinded: no 5-foot step (PHB p.304)";
        if (mover == null || !AnyPoorVisibility())
            return null;
        if (FogAt(mover, mover.GridPosition, null, out string what) == FogHindrance.None
            && (!destination.HasValue || FogAt(mover, destination.Value, null, out what) == FogHindrance.None))
            return null;
        return what + " allows no 5-foot step (PHB p.144, p.163)";
    }

    /// <summary>
    /// Whether <paramref name="mover"/> cannot enter <paramref name="cell"/> for a wall: an intact Wall of Force square
    /// always, an intact Wall of Ice square unless the mover passes solid objects (<see cref="PassesSolidObjects"/>);
    /// breached ice lets anyone through (PHB p.299).
    /// </summary>
    public static bool IsCellBlockedByWall(CharacterController mover, Vector2Int cell)
        => WallOfForceAreaEffect.DoesCellBlockMovement(cell)
            || (!PassesSolidObjects(mover) && WallOfIceAreaEffect.DoesCellBlockMovement(cell));

    /// <summary>
    /// The one barrier rule of a single step for <paramref name="mover"/>: the step may not cross a Resilient Sphere's
    /// boundary (PHB p.258, force), enter a square <see cref="IsCellBlockedByWall"/> bars, or cut a diagonal past the
    /// corner of a wall square that bars this mover (PHB p.147-148). See <see cref="SquareGridUtils.IsStepBlockedByBarrier"/>.
    /// No step is closed while no area that closes steps is in play (<see cref="AnyStepBarrier"/>).
    /// </summary>
    public static bool IsStepBlockedByBarrier(CharacterController mover, Vector2Int from, Vector2Int to)
    {
        return AnyStepBarrier()
            && (ResilientSphereAreaEffect.DoesMovementCrossSphereBoundary(from, to)
                || IsCellBlockedByWall(mover, to)
                || WallOfForceAreaEffect.DoesDiagonalMoveCrossWall(from, to)
                || (!PassesSolidObjects(mover) && WallOfIceAreaEffect.DoesDiagonalMoveCrossWall(from, to)));
    }

    /// <summary>
    /// Whether any area in play can close a step (<see cref="PersistentAreaEffect.BarsSteps"/>: a Resilient Sphere, a Wall of
    /// Force, a Wall of Ice). Without one every step is open: <see cref="IsStepBlockedByBarrier"/> asks this first and a path
    /// search asks it once for the whole board (<see cref="PathSearch"/>), so the two cannot disagree on a new kind of barrier.
    /// </summary>
    public static bool AnyStepBarrier()
    {
        if (!AreaEffectManager.HasInstance)
            return false;
        List<PersistentAreaEffect> areas = AreaEffectManager.Instance.GetAllAreaEffects();
        for (int i = 0; i < areas.Count; i++)
            if (areas[i].BarsSteps)
                return true;
        return false;
    }

    /// <summary>
    /// Whether <paramref name="cell"/> is difficult terrain for <paramref name="mover"/> (PHB p.148): a square in the
    /// movement grid's difficult-terrain set where one of the zones that mark it hinders this mover
    /// (<see cref="ZoneHindersMovement"/>), or where no zone marks it (terrain with no zone hinders every mover that
    /// difficult terrain hampers, <see cref="IgnoresDifficultTerrain"/>). False with no GameManager (an edit-mode test).
    /// </summary>
    public static bool IsDifficultTerrain(CharacterController mover, Vector2Int cell)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.IsDifficultTerrain(cell))
            return false;
        if (!AreaEffectManager.HasInstance)
            return !MovesFreeOfDifficultTerrain(mover);

        // A zone that marks the square at any height makes it zone terrain; only a zone that reaches the mover's height
        // hinders it (batch 16 step 5 review: a creature above a Web or Entangle is not in it, and the square is not
        // zoneless terrain for it either).
        bool anyZone = false;
        List<PersistentAreaEffect> areas = AreaEffectManager.Instance.GetAllAreaEffects();
        for (int i = 0; i < areas.Count; i++)
        {
            PersistentAreaEffect area = areas[i];
            if (area == null || !MarksDifficultTerrain(area) || !area.IsCellInArea(cell))
                continue;
            anyZone = true;
            if (area.IsCellInArea(cell, mover) && ZoneHindersMovement(mover, area, forMove: true))
                return true;
        }
        return !anyZone && !MovesFreeOfDifficultTerrain(mover);
    }

    /// <summary>Whether any square of <paramref name="mover"/>'s space at <paramref name="anchor"/> is difficult terrain for it.</summary>
    public static bool OccupiesDifficultTerrainAt(CharacterController mover, Vector2Int anchor)
    {
        if (mover == null)
            return IsDifficultTerrain(null, anchor);
        List<Vector2Int> occupied = mover.GetOccupiedSquaresAt(anchor);
        for (int i = 0; i < occupied.Count; i++)
            if (IsDifficultTerrain(mover, occupied[i]))
                return true;
        return false;
    }

    /// <summary>
    /// Whether <paramref name="cell"/> is a Resilient Sphere's barrier for <paramref name="mover"/>: the cell lies in a
    /// sphere that does not hold the mover, or outside the sphere that does (PHB p.258; a force effect, so nothing bypasses it).
    /// </summary>
    private static bool IsSphereWallFor(CharacterController mover, Vector2Int cell)
    {
        ResilientSphereAreaEffect cellSphere = ResilientSphereAreaEffect.GetSphereContainingCell(cell);
        ResilientSphereAreaEffect moverSphere = mover != null ? ResilientSphereAreaEffect.GetSphereContainingCharacter(mover) : null;
        return cellSphere != moverSphere;
    }

    // ── The spell zones that hinder movement ────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Whether the spell zone <paramref name="zone"/> hinders <paramref name="mover"/>'s movement: the one exemption rule
    /// of the zones, which the square question (<see cref="IsDifficultTerrain"/>, <see cref="Classify"/>) and the zones'
    /// own effects on a mover share (Grease's Balance check and fall save, Entangle's and Web's entanglement; Spike Stones'
    /// step damage asks <see cref="IgnoresDifficultTerrain"/>), so the charge planner and the step executor agree
    /// (delegated RAW readings 2026-10-29 under the owner interpretation of that date, docs/systems/RULES_COVERAGE.md 4.1):
    /// <list type="bullet">
    /// <item>Freedom of Movement (<see cref="IgnoresMagicalImpediment"/>) lifts every zone of ongoing magic that impedes
    /// movement (PHB p.233, "such as" Solid Fog and Web): Grease, Web, Entangle, Spike Stones, Solid Fog and Sleet Storm.
    /// Plant Growth's overgrowth and Soften Earth's mud are instantaneous spells whose result is ordinary terrain
    /// (PHB p.262, p.280), so they still hinder.</item>
    /// <item>A mover that difficult terrain does not hamper (<see cref="IgnoresDifficultTerrain"/>: incorporeal or flying;
    /// PHB p.148) is not hindered by a zone on the ground: Grease, Entangle, Spike Stones, Plant Growth, Soften Earth and Sleet Storm's
    /// icy ground.</item>
    /// <item>A Web's strands hold every mover but one that passes solid objects (an incorporeal creature, which is not
    /// subject to physical actions that move or manipulate it, MM p.311); a flier is held (DR12: the web fills a volume).</item>
    /// <item>Solid Fog hinders every other mover, an incorporeal one too (PHB p.281, "any creature").</item>
    /// </list>
    /// A zone that is none of these (a Wall of Fire) is not a movement hindrance and returns false; nor is a Fog Cloud, whose
    /// poor visibility <see cref="FogAt"/> asks.
    /// <paramref name="forMove"/>: the question is the cost of the mover's own move (<see cref="MovesFreeOfDifficultTerrain"/>:
    /// a landed flier moves as a flier), not the zone's effect on a creature standing in it (batch 16 step 7 review).
    /// </summary>
    public static bool ZoneHindersMovement(CharacterController mover, PersistentAreaEffect zone, bool forMove = false)
    {
        if (zone == null)
            return false;
        bool slowing = MarksDifficultTerrain(zone) || zone is SolidFogAreaEffect || zone is SleetStormAreaEffect;
        if (!slowing)
            return false;
        if (IsImpedingMagic(zone) && IgnoresMagicalImpediment(mover))
            return false;
        if (zone is WebAreaEffect)
            return !PassesSolidObjects(mover);
        if (zone is SolidFogAreaEffect)
            return true;
        return forMove ? !MovesFreeOfDifficultTerrain(mover) : !IgnoresDifficultTerrain(mover);
    }

    /// <summary>The zones that write the movement grid's difficult-terrain set (GameManager.SetAreaDifficultTerrain).</summary>
    private static bool MarksDifficultTerrain(PersistentAreaEffect zone)
        => zone is GreaseAreaEffect || zone is WebAreaEffect || zone is EntangleAreaEffect || zone is SpikeStoneAreaEffect
            || zone is PlantGrowthAreaEffect || zone is SoftenEarthAreaEffect;

    /// <summary>The zones of ongoing magic that impede movement, which Freedom of Movement lifts (PHB p.233).</summary>
    private static bool IsImpedingMagic(PersistentAreaEffect zone)
        => zone is GreaseAreaEffect || zone is WebAreaEffect || zone is EntangleAreaEffect || zone is SpikeStoneAreaEffect
            || zone is SolidFogAreaEffect || zone is SleetStormAreaEffect;
}
