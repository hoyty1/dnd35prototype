// ============================================================================
// CoverRules.cs — cover between two creatures, and from an effect's point of origin
//
// Combat basics step 10 (docs/designs/combat_basics.md, readings R2 and R10; CMB-238's cover row, CMB-282's cover half).
// One actor-agnostic rule for PCs and NPCs: the weapon attack core, the touch attack rule, the attacks of opportunity,
// the Reflex save bonus and the AI's hit estimate all read it.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

/// <summary>What stands between an attacker and its target (<see cref="CoverRules.AgainstAttack"/>).</summary>
public enum CoverKind
{
    /// <summary>No cover.</summary>
    None,
    /// <summary>Soft cover: only creatures stand in the way (PHB p.151; +4 AC, no Reflex bonus).</summary>
    Soft,
    /// <summary>Cover from a square or border that blocks line of effect (a wall; PHB p.150-151).</summary>
    Hard,
    /// <summary>Total cover: no line of effect at all; the attack cannot be made (PHB p.151, step 9).</summary>
    Total
}

/// <summary>
/// The point an effect starts from, for the Reflex save bonus of cover (PHB p.151): an area's point of origin (a grid
/// intersection at a height: a burst's centre, a cone's or line's start), or the creature it comes from when it has no
/// such point (a breath stream).
/// </summary>
public sealed class CoverOrigin
{
    /// <summary>The point in corner units (intersection (X, Y) is the lower-left corner of square (X, Y)), when there is one.</summary>
    public readonly Vector2 Point;
    /// <summary>The point's height in feet.</summary>
    public readonly float Feet;
    /// <summary>The creature the effect comes from, when it has no point of origin (else null).</summary>
    public readonly CharacterController Creature;

    private CoverOrigin(Vector2 point, float feet, CharacterController creature)
    {
        Point = point;
        Feet = feet;
        Creature = creature;
    }

    /// <summary>An area's point of origin <paramref name="origin"/> at <paramref name="feet"/>.</summary>
    public static CoverOrigin AtIntersection(GridIntersection origin, float feet) => new CoverOrigin(new Vector2(origin.X, origin.Y), feet, null);

    /// <summary>The point of origin of <paramref name="volume"/> (null for none).</summary>
    public static CoverOrigin Of(AreaVolume volume) => volume != null ? AtIntersection(volume.Origin, volume.OriginFeet) : null;

    /// <summary>An effect that comes from <paramref name="creature"/> with no point of origin of its own (null for none).</summary>
    public static CoverOrigin FromCreature(CharacterController creature) => creature != null ? new CoverOrigin(default, 0f, creature) : null;
}

/// <summary>
/// Cover (PHB p.150-151; combat basics step 10, delegated RAW readings R2 and R10 of 2026-12-19, recorded in
/// docs/systems/RULES_COVERAGE.md 4.1). One rule for every attacker, PC or NPC:
/// <list type="bullet">
/// <item><b>Ranged attacks, and melee attacks on a target that is not adjacent</b> (a reach attack; PHB p.151): the
/// attacker picks a corner of its space; the target has cover when, even from the best corner, a line to some corner of
/// the target's square passes through a square or border that blocks line of effect (a wall), or through the interior of
/// a square another creature occupies (soft cover, R2). A big target may be aimed at through any of its squares (PHB
/// p.140, p.151; R10), a big attacker uses any corner of its space; a ranged attack on a big target engaged in melee
/// aims at the squares clear of the shooter's friends when some are, so its cover and its shooting-into-melee term come
/// from one aimed square (ShootingIntoMeleeRules.AimSquaresClearOfFriends; R10 (3)).</item>
/// <item><b>Melee attacks on an adjacent target:</b> cover only from a wall: some line from the attacker's square to the
/// target's goes through one (PHB p.151); a big creature on either side picks its best square.</item>
/// <item><b>Either creature aloft</b> (off the ground band, R10): the one line between the middles of the two spaces. A wall
/// on it means no line of effect (total cover, step 9), so only soft cover is left: a creature whose space the line meets
/// at its height. A creature aloft gives no soft cover between two creatures on the ground.</item>
/// </list>
/// Cover is +4 AC (Table 8-6), soft or not; Improved Precise Shot ignores it for ranged attacks (PHB p.98). No attack of
/// opportunity on a creature with cover against the threatener (PHB p.151; <see cref="BlocksAttackOfOpportunity"/>).
/// +2 on Reflex saves against an effect that starts on the far side of a wall, never from soft cover and never against a
/// spread (PHB p.151, p.175; <see cref="HasReflexCover"/>, read by SaveRules.SituationalBonus).
/// <para>
/// Pure: no dice, no state. Soft cover has no early exit (any creature can give it), so only the creatures within the
/// two spaces' bounding box are walked; walls are read only while one stands (LineOfEffectService.HasBlockers).
/// </para>
/// </summary>
public static class CoverRules
{
    /// <summary>Cover's AC bonus, soft or not (PHB p.151 Table 8-6).</summary>
    public const int ArmorClassBonus = 4;

    /// <summary>Cover's bonus on Reflex saves against an effect from the far side of it (PHB p.151).</summary>
    public const int ReflexSaveBonus = 2;

    // ── Attacks ──────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The cover <paramref name="target"/> has against an attack by <paramref name="attacker"/> where both stand now
    /// (<paramref name="isRanged"/>: a ranged attack; a melee attack uses the ranged rule when the target is not adjacent).
    /// <paramref name="combatants"/>: the creatures that may give soft cover (null: GameManager's active combatants).
    /// </summary>
    public static CoverKind AgainstAttack(CharacterController attacker, CharacterController target, bool isRanged,
        IList<CharacterController> combatants = null)
    {
        if (attacker == null || target == null || attacker == target)
            return CoverKind.None;
        return AgainstAttack(attacker, CreatureLineOfEffect.Space.Of(attacker), target, CreatureLineOfEffect.Space.Of(target), isRanged, combatants);
    }

    /// <summary>
    /// <see cref="AgainstAttack(CharacterController, CharacterController, bool, IList{CharacterController})"/> with the
    /// target's space at <paramref name="targetBase"/> and its bottom at <paramref name="targetBottomFeet"/> (a square a
    /// mover leaves: the attack of opportunity its move provokes there).
    /// </summary>
    public static CoverKind AgainstAttackAt(CharacterController attacker, CharacterController target, Vector2Int targetBase,
        int targetBottomFeet, bool isRanged, IList<CharacterController> combatants = null)
    {
        if (attacker == null || target == null || attacker == target)
            return CoverKind.None;
        return AgainstAttack(attacker, CreatureLineOfEffect.Space.Of(attacker), target,
            CreatureLineOfEffect.Space.At(target, targetBase, targetBottomFeet), isRanged, combatants);
    }

    /// <summary>
    /// The AC bonus <paramref name="target"/> gets from cover against this attack by <paramref name="attacker"/>: +4 for
    /// cover or soft cover, 0 without, and 0 for a ranged attack by a creature with Improved Precise Shot, which ignores
    /// anything short of total cover (PHB p.98; FeatManager.ShouldIgnoreCover; <paramref name="ignoredByFeat"/>). The weapon
    /// attack core and the touch attack rule add it to the AC the roll is made against; the AI's estimate reads it too.
    /// </summary>
    public static int AttackArmorClassBonus(CharacterController attacker, CharacterController target, bool isRanged,
        out CoverKind kind, out bool ignoredByFeat, IList<CharacterController> combatants = null)
    {
        ignoredByFeat = false;
        kind = CoverKind.None;
        if (attacker == null || target == null || attacker == target)
            return 0;
        // A ranged attack on a big target engaged in melee aims at a square clear of the shooter's friends when one is
        // (ShootingIntoMeleeRules.AimSquaresClearOfFriends): the cover is that square's (R10 (3), PHB p.140).
        List<Vector2Int> aim = null;
        if (isRanged)
        {
            ShootingIntoMeleeRules.AimSquaresClearOfFriends(attacker, target, true, _aimScratch, combatants);
            if (_aimScratch.Count > 0)
                aim = _aimScratch;
        }
        kind = AgainstAttack(attacker, CreatureLineOfEffect.Space.Of(attacker), target, CreatureLineOfEffect.Space.Of(target),
            isRanged, combatants, aim);
        if (kind != CoverKind.Soft && kind != CoverKind.Hard)
            return 0;
        if (isRanged && attacker.Stats != null && FeatManager.ShouldIgnoreCover(attacker.Stats))
        {
            ignoredByFeat = true;
            return 0;
        }
        return ArmorClassBonus;
    }

    private static readonly List<Vector2Int> _aimScratch = new List<Vector2Int>();

    /// <summary><see cref="AttackArmorClassBonus(CharacterController, CharacterController, bool, out CoverKind, out bool, IList{CharacterController})"/>, the bonus only.</summary>
    public static int AttackArmorClassBonus(CharacterController attacker, CharacterController target, bool isRanged,
        IList<CharacterController> combatants = null)
        => AttackArmorClassBonus(attacker, target, isRanged, out _, out _, combatants);

    /// <summary>The words an attack log appends for cover (empty when there is none).</summary>
    public static string Describe(CoverKind kind, int bonus, bool ignoredByFeat)
    {
        if (ignoredByFeat)
            return "Improved Precise Shot ignores the target's " + (kind == CoverKind.Soft ? "soft cover" : "cover") + ".";
        if (bonus <= 0)
            return string.Empty;
        return (kind == CoverKind.Soft ? "Soft cover" : "Cover") + ": +" + bonus + " AC (PHB p.151).";
    }

    /// <summary>
    /// Whether <paramref name="target"/>'s cover against <paramref name="threatener"/> rules out an attack of opportunity
    /// (PHB p.151: none against an opponent with cover relative to you; total cover too). The attack of opportunity is a
    /// melee attack, so an adjacent target is covered only by a wall and one at reach by a wall or a creature (PHB p.151).
    /// </summary>
    public static bool BlocksAttackOfOpportunity(CharacterController threatener, CharacterController target,
        IList<CharacterController> combatants = null)
        => AgainstAttack(threatener, target, isRanged: false, combatants) != CoverKind.None;

    /// <summary><see cref="BlocksAttackOfOpportunity"/> with the target's space at <paramref name="targetBase"/> and its bottom at <paramref name="targetBottomFeet"/> (the square a mover leaves).</summary>
    public static bool BlocksAttackOfOpportunityAt(CharacterController threatener, CharacterController target, Vector2Int targetBase,
        int targetBottomFeet, IList<CharacterController> combatants = null)
        => AgainstAttackAt(threatener, target, targetBase, targetBottomFeet, isRanged: false, combatants) != CoverKind.None;

    // ── Reflex saves ─────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Whether <paramref name="saver"/> has cover from an effect that starts at <paramref name="origin"/>, for the +2 on its
    /// Reflex save (PHB p.151): a line from the point of origin to some corner of each of its squares passes through a
    /// square or border that blocks line of effect (the effect reaches its best square only round a wall). Soft cover
    /// gives no Reflex bonus (PHB p.151), so creatures are not counted. With either end aloft the one line between them
    /// is clear or blocked outright (no line of effect, step 9), so there is no partial cover (R10). An origin that is a
    /// creature (a breath stream) is judged as a ranged attack from it, walls only.
    /// </summary>
    public static bool HasReflexCover(CoverOrigin origin, CharacterController saver)
    {
        if (origin == null || saver == null || !LineOfEffectService.HasBlockers)
            return false;
        CreatureLineOfEffect.Space to = CreatureLineOfEffect.Space.Of(saver);
        if (origin.Creature != null)
        {
            if (origin.Creature == saver)
                return false;
            return WallCover(CreatureLineOfEffect.Space.Of(origin.Creature), to, rangedRule: true, out bool total) && !total;
        }

        if (origin.Feet >= VerticalGeometry.GroundBandHeightFeet || !to.OnGround)
            return false;
        Dictionary<Vector2Int, float> solid = _wallScratch;
        CreatureLineOfEffect.CollectBlockingSquaresFromPoint(origin.Point, to, solid);
        if (solid.Count == 0)
            return false;
        // The effect picks the square of a big saver it reaches most freely; the saver has cover only when every square
        // has a blocked line to one of its corners.
        // (Every line to every square blocked would be no line of effect from the point: the area's own centre-line test
        // decides whether the effect gets there at all, and a creature it reaches is then behind the wall.)
        for (int sx = to.Base.x; sx < to.Base.x + to.Size; sx++)
            for (int sy = to.Base.y; sy < to.Base.y + to.Size; sy++)
            {
                bool someBlocked = false;
                for (int k = 0; k < 4 && !someBlocked; k++)
                {
                    var corner = new Vector2(sx + (k & 1), sy + (k >> 1));
                    someBlocked = CreatureLineOfEffect.IsLineBlocked(origin.Point, corner, origin.Feet, to.MiddleFeet, solid, null, to);
                }
                if (!someBlocked)
                    return false; // a square the effect reaches by clear lines only
            }
        return true;
    }

    /// <summary>
    /// The point an effect saved against with <paramref name="context"/> starts from, for <see cref="HasReflexCover"/>: the
    /// context's own (<see cref="SaveContext.EffectOrigin"/>: a breath), else, for a spell, the open cast's area (its
    /// AreaVolume, read through GameManager.OpenCastRequestFor as SpellSaveDCRules reads the open cast): a burst, cone or
    /// line, never a spread (fireball, PHB p.175: it goes round corners, PHB p.151), a cylinder (it ignores obstructions
    /// in its area, PHB p.175), a cube or a surface. Null when there is none.
    /// </summary>
    public static CoverOrigin OriginOf(SaveContext context)
    {
        if (context == null)
            return null;
        if (context.EffectOrigin != null)
            return context.EffectOrigin;
        SpellData spell = context.SourceSpell;
        CharacterController caster = context.SourceCaster;
        if (spell == null || caster == null || IsSpread(spell))
            return null;
        GameManager gm = GameManager.Instance;
        SpellCastRequest open = gm != null ? gm.OpenCastRequestFor(caster, spell) : null;
        AreaVolume volume = open != null && open.Aim != null ? open.Aim.Volume : null;
        if (volume == null)
            return null;
        switch (volume.Kind)
        {
            case AreaVolumeKind.Sphere:
            case AreaVolumeKind.Cone:
            case AreaVolumeKind.Line:
                return CoverOrigin.Of(volume);
            default:
                return null;
        }
    }

    /// <summary>
    /// The spreads among the spells with a Reflex save in the game's scope (PHB p.175: a spread goes round corners, so it
    /// negates cover's Reflex bonus, PHB p.151): Fireball (PHB p.231), Entangle (p.227) and Web (p.301), each a radius
    /// "spread" in its Area or Effect line. The spell data keep no spread flag, so they are named here.
    /// </summary>
    public static bool IsSpread(SpellData spell)
    {
        if (spell == null)
            return false;
        string id = spell.SpellId;
        return id == DND35e.Identifiers.SpellNames.FIREBALL
            || id == DND35e.Identifiers.SpellNames.ENTANGLE
            || id == DND35e.Identifiers.SpellNames.WEB;
    }

    // ── The geometry ─────────────────────────────────────────────────────────────────────────────────────────────

    private static readonly Dictionary<Vector2Int, float> _wallScratch = new Dictionary<Vector2Int, float>();
    private static readonly List<Vector2Int> _bodyScratch = new List<Vector2Int>();

    private static CoverKind AgainstAttack(CharacterController attacker, CreatureLineOfEffect.Space from, CharacterController target,
        CreatureLineOfEffect.Space to, bool isRanged, IList<CharacterController> combatants, List<Vector2Int> aim = null)
    {
        if (!CreatureLineOfEffect.HasLineOfEffect(from, to, sphereBoundaries: false))
            return CoverKind.Total;

        bool adjacentMelee = !isRanged && IsAdjacent(from, to);
        bool rangedRule = !adjacentMelee;
        bool aloft = !from.OnGround || !to.OnGround;

        if (aloft)
        {
            // One line between the middles: a wall on it is no line of effect (above); only soft cover is left (R10).
            if (!rangedRule)
                return CoverKind.None;
            return MiddleLineMeetsCreature(attacker, from, target, to, combatants) ? CoverKind.Soft : CoverKind.None;
        }

        // Both on the ground: the PHB corner rule (PHB p.150-151).
        if (WallCover(from, to, rangedRule, out bool total, aim))
            return total ? CoverKind.Total : CoverKind.Hard;
        if (!rangedRule)
            return CoverKind.None;

        List<Vector2Int> bodies = _bodyScratch;
        CollectGroundBodySquares(attacker, from, target, to, combatants, bodies);
        if (bodies.Count == 0)
            return CoverKind.None;
        Dictionary<Vector2Int, float> walls = _wallScratch;
        if (!CreatureLineOfEffect.CollectBlockingSquares(from, to, walls))
            return CoverKind.Total;
        return CornerRuleBlocked(from, to, walls, bodies, aim) ? CoverKind.Soft : CoverKind.None;
    }

    /// <summary>
    /// Whether a wall gives <paramref name="to"/> cover against <paramref name="from"/> on the ground, by the ranged corner
    /// rule or (<paramref name="rangedRule"/> false) the adjacent melee rule. <paramref name="total"/>: a blocker that names
    /// no squares blocks every pair.
    /// </summary>
    private static bool WallCover(CreatureLineOfEffect.Space from, CreatureLineOfEffect.Space to, bool rangedRule, out bool total,
        List<Vector2Int> aim = null)
    {
        total = false;
        if (!LineOfEffectService.HasBlockers)
            return false;
        Dictionary<Vector2Int, float> walls = _wallScratch;
        if (!CreatureLineOfEffect.CollectBlockingSquares(from, to, walls))
        {
            total = true;
            return true;
        }
        if (walls.Count == 0)
            return false;
        if (!from.OnGround || !to.OnGround)
            return false; // aloft: the one line is clear (line of effect) or blocked (total cover)
        return rangedRule ? CornerRuleBlocked(from, to, walls, null, aim) : AdjacentRuleBlocked(from, to, walls);
    }

    /// <summary>
    /// The ranged corner rule (PHB p.151): true when, for every corner of the attacker's space and every square of the
    /// target's (a big target may be aimed at through any of its squares; <paramref name="aim"/>, when given, the squares
    /// it is aimed at), some line from that corner to a corner of that square is blocked by a wall or passes through a
    /// creature's square.
    /// </summary>
    private static bool CornerRuleBlocked(CreatureLineOfEffect.Space from, CreatureLineOfEffect.Space to,
        Dictionary<Vector2Int, float> walls, List<Vector2Int> bodies, List<Vector2Int> aim = null)
    {
        float fromFeet = from.MiddleFeet, toFeet = to.MiddleFeet;
        for (int ax = from.Base.x; ax <= from.Base.x + from.Size; ax++)
            for (int ay = from.Base.y; ay <= from.Base.y + from.Size; ay++)
            {
                var p = new Vector2(ax, ay);
                for (int sx = to.Base.x; sx < to.Base.x + to.Size; sx++)
                    for (int sy = to.Base.y; sy < to.Base.y + to.Size; sy++)
                    {
                        if (aim != null && !aim.Contains(new Vector2Int(sx, sy)))
                            continue; // not a square this attack aims at
                        bool someBlocked = false;
                        for (int k = 0; k < 4 && !someBlocked; k++)
                        {
                            var q = new Vector2(sx + (k & 1), sy + (k >> 1));
                            someBlocked = LineBlocked(p, q, fromFeet, toFeet, walls, bodies, from, to);
                        }
                        if (!someBlocked)
                            return false; // this corner and this square: a clear shot
                    }
            }
        return true;
    }

    /// <summary>
    /// The adjacent melee rule (PHB p.151): true when, for every square of the attacker's space and every square of the
    /// target's (a big creature picks its best square), some line from a corner of the one to a corner of the other goes
    /// through a wall.
    /// </summary>
    private static bool AdjacentRuleBlocked(CreatureLineOfEffect.Space from, CreatureLineOfEffect.Space to, Dictionary<Vector2Int, float> walls)
    {
        float fromFeet = from.MiddleFeet, toFeet = to.MiddleFeet;
        for (int ax = from.Base.x; ax < from.Base.x + from.Size; ax++)
            for (int ay = from.Base.y; ay < from.Base.y + from.Size; ay++)
                for (int sx = to.Base.x; sx < to.Base.x + to.Size; sx++)
                    for (int sy = to.Base.y; sy < to.Base.y + to.Size; sy++)
                    {
                        bool someBlocked = false;
                        for (int a = 0; a < 4 && !someBlocked; a++)
                        {
                            var p = new Vector2(ax + (a & 1), ay + (a >> 1));
                            for (int k = 0; k < 4 && !someBlocked; k++)
                            {
                                var q = new Vector2(sx + (k & 1), sy + (k >> 1));
                                someBlocked = LineBlocked(p, q, fromFeet, toFeet, walls, null, from, to);
                            }
                        }
                        if (!someBlocked)
                            return false;
                    }
        return true;
    }

    private static bool LineBlocked(Vector2 p, Vector2 q, float pFeet, float qFeet, Dictionary<Vector2Int, float> walls,
        List<Vector2Int> bodies, CreatureLineOfEffect.Space from, CreatureLineOfEffect.Space to)
    {
        if ((p - q).sqrMagnitude < 1e-8f)
            return false; // the two creatures meet at this corner: no line to pass through anything
        if (walls != null && walls.Count > 0 && CreatureLineOfEffect.IsLineBlocked(p, q, pFeet, qFeet, walls, from, to))
            return true;
        if (bodies != null)
            for (int i = 0; i < bodies.Count; i++)
                if (CreatureLineOfEffect.SegmentEntersSquare(p, q, bodies[i], out _, out _))
                    return true;
        return false;
    }

    /// <summary>
    /// The squares of the creatures on the ground, other than the two, that can give soft cover between two spaces on the
    /// ground (R2): those inside the two spaces' bounding box (no corner-to-corner line leaves it), not dead, not in
    /// either space. A creature aloft gives none here (R10).
    /// </summary>
    private static void CollectGroundBodySquares(CharacterController attacker, CreatureLineOfEffect.Space from,
        CharacterController target, CreatureLineOfEffect.Space to, IList<CharacterController> combatants, List<Vector2Int> into)
    {
        into.Clear();
        combatants = combatants ?? AllCombatants();
        if (combatants == null)
            return;
        int minX = Mathf.Min(from.Base.x, to.Base.x), maxX = Mathf.Max(from.Base.x + from.Size, to.Base.x + to.Size) - 1;
        int minY = Mathf.Min(from.Base.y, to.Base.y), maxY = Mathf.Max(from.Base.y + from.Size, to.Base.y + to.Size) - 1;
        for (int i = 0; i < combatants.Count; i++)
        {
            CharacterController c = combatants[i];
            if (!GivesSoftCover(c, attacker, target))
                continue;
            CreatureLineOfEffect.Space body = CreatureLineOfEffect.Space.Of(c);
            if (!body.OnGround)
                continue;
            for (int x = body.Base.x; x < body.Base.x + body.Size; x++)
                for (int y = body.Base.y; y < body.Base.y + body.Size; y++)
                {
                    if (x < minX || x > maxX || y < minY || y > maxY)
                        continue;
                    var sq = new Vector2Int(x, y);
                    if (from.Contains(sq) || to.Contains(sq) || into.Contains(sq))
                        continue;
                    into.Add(sq);
                }
        }
    }

    /// <summary>Whether the one line between the middles of two spaces, one of them aloft, meets another creature's space at its height (R10).</summary>
    private static bool MiddleLineMeetsCreature(CharacterController attacker, CreatureLineOfEffect.Space from,
        CharacterController target, CreatureLineOfEffect.Space to, IList<CharacterController> combatants)
    {
        combatants = combatants ?? AllCombatants();
        if (combatants == null)
            return false;
        Vector2 p = from.Middle, q = to.Middle;
        float pFeet = from.MiddleFeet, qFeet = to.MiddleFeet;
        float minX = Mathf.Min(p.x, q.x), maxX = Mathf.Max(p.x, q.x), minY = Mathf.Min(p.y, q.y), maxY = Mathf.Max(p.y, q.y);
        for (int i = 0; i < combatants.Count; i++)
        {
            CharacterController c = combatants[i];
            if (!GivesSoftCover(c, attacker, target))
                continue;
            CreatureLineOfEffect.Space body = CreatureLineOfEffect.Space.Of(c);
            if (body.Base.x + body.Size < minX || body.Base.x > maxX || body.Base.y + body.Size < minY || body.Base.y > maxY)
                continue;
            float bottom = body.BottomFeet, top = body.BottomFeet + body.HeightFeet;
            for (int x = body.Base.x; x < body.Base.x + body.Size; x++)
                for (int y = body.Base.y; y < body.Base.y + body.Size; y++)
                {
                    var sq = new Vector2Int(x, y);
                    if (from.Contains(sq) && VerticalOverlap(from, body) || to.Contains(sq) && VerticalOverlap(to, body))
                        continue; // sharing a space with one of the two at its height
                    if (!CreatureLineOfEffect.SegmentEntersSquare(p, q, sq, out float t0, out float t1))
                        continue;
                    float z0 = Mathf.Lerp(pFeet, qFeet, t0), z1 = Mathf.Lerp(pFeet, qFeet, t1);
                    if (Mathf.Max(z0, z1) > bottom && Mathf.Min(z0, z1) < top)
                        return true;
                }
        }
        return false;
    }

    private static bool VerticalOverlap(CreatureLineOfEffect.Space a, CreatureLineOfEffect.Space b)
        => VerticalGeometry.VerticalGapSquares(a.BottomFeet, a.HeightFeet, b.BottomFeet, b.HeightFeet) == 0;

    /// <summary>A creature that occupies its space for soft cover: present, not dead, not one of the two.</summary>
    private static bool GivesSoftCover(CharacterController c, CharacterController attacker, CharacterController target)
        => c != null && c != attacker && c != target && c.Stats != null && !c.Stats.IsDead && !c.IsDead && !c.IsRemovedFromPlay;

    /// <summary>
    /// Whether two spaces are adjacent for the melee cover rule: the nearest squares' horizontal count with DR10's vertical
    /// term (the threat count, Chebyshev) is at most 1 (0 when they share a square).
    /// </summary>
    private static bool IsAdjacent(CreatureLineOfEffect.Space a, CreatureLineOfEffect.Space b)
    {
        int gapX = Mathf.Max(0, Mathf.Max(a.Base.x - (b.Base.x + b.Size - 1), b.Base.x - (a.Base.x + a.Size - 1)));
        int gapY = Mathf.Max(0, Mathf.Max(a.Base.y - (b.Base.y + b.Size - 1), b.Base.y - (a.Base.y + a.Size - 1)));
        int v = VerticalGeometry.VerticalGapSquares(a.BottomFeet, a.HeightFeet, b.BottomFeet, b.HeightFeet);
        return VerticalGeometry.Combine(Mathf.Max(gapX, gapY), v, chebyshev: true) <= 1;
    }

    private static readonly List<CharacterController> _combatantScratch = new List<CharacterController>();

    /// <summary>GameManager's active combatants in a reused list (no allocation per pair checked; read within one call only).</summary>
    private static IList<CharacterController> AllCombatants()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return null;
        gm.FillActiveCombatants(_combatantScratch);
        return _combatantScratch;
    }
}
