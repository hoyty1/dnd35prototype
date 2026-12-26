using System;
using System.Collections.Generic;
using DND35e.Identifiers;
using UnityEngine;
using DND35.AI.Knowledge;
using DND35.AI.Valuation;

/// <summary>What an area spell does to the creatures it takes in, for the AI's aim (<see cref="AreaAimSearch.PolarityOf"/>).</summary>
public enum AreaAimPolarity
{
    /// <summary>No value the AI can judge (light, obscurement, terrain, walls, figments, summons): no placement.</summary>
    None,

    /// <summary>A damage, debuff or control spell: worth the enemies it affects, less the allies it affects.</summary>
    Harmful,

    /// <summary>A buff for the caster's side (Bless): worth the allies it helps, less the enemies it helps.</summary>
    Beneficial,

    /// <summary>
    /// Prayer (PHB p.264): a bonus for allies and a penalty for foes, so every creature in it that is not already under it
    /// counts for the caster.
    /// </summary>
    Mixed,

    /// <summary>
    /// A zone of light or magical darkness (Darkness, Deeper Darkness, Daylight; batch 16 step 8b): worth the change in
    /// the expected damage of every creature's attacks whose concealment it changes (ConcealmentValue.ZoneValue), in
    /// expected hit points; cast only above 0.
    /// </summary>
    Zone
}

/// <summary>
/// One aim of an area spell the AI could cast (batch 11 step 25, <see cref="AreaAimSearch"/>): its point of origin (a
/// grid intersection; none for a one-square effect), a cone's direction, the squares it covers after line of effect from
/// its origin, and what it is worth to the caster.
/// </summary>
public sealed class AreaPlacement
{
    /// <summary>The resolve the cast takes: Area, or Grease for Grease on a 10-ft. square (PHB p.237).</summary>
    public CastResolveKind Kind = CastResolveKind.Area;

    /// <summary>The area's point of origin (CastAim.AreaOrigin); null for a one-square effect (Flaming Sphere, Call Lightning).</summary>
    public GridIntersection? Origin;

    /// <summary>A cone's direction (an index into SquareGridUtils.Directions); -1 otherwise.</summary>
    public int DirIndex = -1;

    /// <summary>The squares the area covers, after line of effect from its origin (the Legality stage's filter).</summary>
    public HashSet<Vector2Int> Cells = new HashSet<Vector2Int>();

    /// <summary>
    /// The aim in three dimensions (batch 16 step 5, DR11, DR12): the origin's height, a cone's tilt, a line's aim point,
    /// a cylinder's height, a surface effect; the cast's request carries it (CastAim.Volume). Null: flat.
    /// </summary>
    public AreaVolume Volume;

    /// <summary>A line's target intersection (its point in grid units, PHB p.176); null otherwise.</summary>
    public Vector2? Toward;

    /// <summary>The enemies in the area that the spell would affect (standing, not immune, not behind a globe).</summary>
    public int EnemiesHit;

    /// <summary>The caster and its allies in the area that the spell's filter takes in.</summary>
    public int AlliesHit;

    /// <summary>The allies (the caster included) a harmful spell would affect: each costs the ally weight.</summary>
    public int AlliesHarmed;

    /// <summary>The allies a beneficial spell, or Prayer, would help (not already under it).</summary>
    public int AlliesBenefited;

    /// <summary>What the creatures in the area are worth to the caster, before the allies' cost.</summary>
    public float Value;

    /// <summary><see cref="Value"/> less the ally weight times <see cref="AlliesHarmed"/>.</summary>
    public float Score;

    /// <summary>The aim's place in the search order (the first of equals wins).</summary>
    public int Order;

    /// <summary>
    /// For a spell whose aim is scored in expected hit points (a zone, Faerie Fire's outline; batch 16 step 8b): how
    /// <see cref="Value"/> was reached, for the score's trace. Null otherwise.
    /// </summary>
    public string ValueReason;

    public override string ToString()
        => (Origin.HasValue ? Origin.Value.ToString() : "square") + (DirIndex >= 0 ? " dir " + DirIndex : "")
           + " cells=" + Cells.Count + " enemies=" + EnemiesHit + " allies=" + AlliesHit + " harmed=" + AlliesHarmed
           + " helped=" + AlliesBenefited + " score=" + Score.ToString("0.##");
}

/// <summary>How <see cref="AreaAimSearch.FindBest"/> weighs and filters the aims.</summary>
public sealed class AreaAimOptions
{
    /// <summary>The cost of each ally a harmful spell affects, in enemies.</summary>
    public float AllyWeight = AreaAimSearch.DefaultAllyWeight;

    /// <summary>An extra test an aim must pass (a profile's ally-casualty limit), or null.</summary>
    public Func<AreaPlacement, bool> Accept;
}

/// <summary>
/// The AI's aim of an area spell (batch 11 step 25, docs/designs/cast_core_batch11.md, AI-001 area half): the candidate
/// placements the caster has, each scored by what its area takes in, and the best one. Tactics only: the candidates use
/// the step 24 geometry and tests the PC cursor and the cast core use (AoESystem: points of origin at grid intersections
/// within the spell's range and in the caster's line of effect, PHB p.175-176; the footprint filtered by line of effect
/// from its origin; the creatures the spell's filter takes in, judged with TeamUtility), so the cast the AI builds
/// (SpellCastRequest.ForAIArea) passes the same Legality stage as a PC's. Candidates: a burst or cube at the
/// intersections from which its area reaches a square the spell is aimed at (the enemies' for a harmful spell, the
/// allies' for a beneficial one): for a burst every intersection whose count to the square's far corner is within the
/// radius, for a cube every intersection whose cube holds the square, so an origin on the far side of an enemy that
/// spares the caster's ally beside it is searched too; the origins nearest an aimed square first (the intersections of
/// its own corners lead), then nearest the caster; a self-centred burst (Bless, Prayer) from each of the caster's
/// creature-centred origins; a one-square effect on each such square in range; a cone from each intersection on the edge
/// of the caster's space in each of the 8 directions; a line from each of those intersections through each corner of
/// each such square within the line's length (PHB p.176: a line runs to a grid intersection within range);
/// Grease's 10-ft. square on each 2-by-2 block that holds such a square. At most <see cref="MaxCandidates"/> aims.
/// Score: the enemies the spell would affect (standing, not immune to it, not inside a globe that stops it) less
/// <see cref="DefaultAllyWeight"/> times the allies it would affect, for a harmful spell; the allies it would help less the
/// enemies it would help, for a beneficial one; the foes and allies not already under it, for Prayer. The spell's own value comes from the strategist and the profile, which
/// score the spell on top of the best placement (SpellcasterAIProfile.EvaluateAOECast,
/// AISpellcastingStrategist.GetAreaDenialScore). Deterministic: the same board gives the same aims in the same order.
/// <para>Everything is as the caster knows it (batch 17 step 21): the creatures it is handed (KnowledgeService.KnownTo), each where it
/// has it (<see cref="KnownSpaces"/>), and their numbers from TargetNumbers. Whom the area takes in the end is the cast's business
/// (AoESystem.GetTargetsInArea).</para>
/// </summary>
public static class AreaAimSearch
{
    /// <summary>The most aims one search scores (the plan's cap, so an AI turn stays short).</summary>
    public const int MaxCandidates = 200;

    /// <summary>The cost of an ally a harmful spell affects, in enemies.</summary>
    public const float DefaultAllyWeight = 2f;

    /// <summary>
    /// True when the AI casts <paramref name="spell"/> as an area (an area request aimed by this search rather than a
    /// cast at one creature): every spell the PC's targeting routes to the area cast (AoESystem.RoutesToArea: an Area
    /// target type, PHB p.175, or an area shape, as Prayer's burst centred on the caster with a Self target, PHB p.264),
    /// and Grease on its 10-ft. square (PHB p.237). It is the PC routing's own predicate, so a spell has one cast path for
    /// every caster (batch 11 step 25 review). Summon Swarm is one too; the AI decider cannot place its swarm
    /// (AiCastDecider.CanFill), so it is no candidate.
    /// </summary>
    public static bool IsAreaCastForAI(SpellData spell)
        => spell != null && (AoESystem.RoutesToArea(spell) || IsGrease(spell));

    public static bool IsGrease(SpellData spell) => spell != null && spell.SpellId == SpellNames.GREASE;

    /// <summary>
    /// What the spell does to the creatures in its area, for the AI's aim: damage, debuff and control spells harm
    /// (Grease, a control spell); Bless and other buffs whose filter takes only the caster's side help; Prayer does both
    /// (PHB p.264); everything else (light, obscurement, terrain, walls, figments, summons, Wind Wall) has no value the AI
    /// can judge, so it finds no placement and the spell is dropped.
    /// </summary>
    public static AreaAimPolarity PolarityOf(SpellData spell)
    {
        if (spell == null)
            return AreaAimPolarity.None;
        // Darkness, Deeper Darkness and Daylight change concealment (batch 16 step 8b): valued in expected hit points.
        if (ConcealmentValue.ValuesZone(spell))
            return AreaAimPolarity.Zone;
        if (spell.SpellId == SpellNames.PRAYER)
            return AreaAimPolarity.Mixed;
        switch (spell.EffectType)
        {
            case SpellEffectType.Damage:
            case SpellEffectType.Debuff:
            case SpellEffectType.Control:
                return AreaAimPolarity.Harmful;
            case SpellEffectType.Buff:
            case SpellEffectType.Healing:
                return spell.AoEFilter == AoETargetFilter.AlliesOnly ? AreaAimPolarity.Beneficial : AreaAimPolarity.None;
            default:
                return AreaAimPolarity.None;
        }
    }

    /// <summary>The range of a placed area's point of origin, as the PC cursor and the Legality stage take it.</summary>
    public static int PlacementRange(CharacterController caster, SpellData spell)
        => spell == null ? 0 : spell.AoERangeSquares > 0 ? spell.AoERangeSquares : AiItemCastCandidates.RangeSquaresFor(caster, spell);

    // ── Cache ─────────────────────────────────────────────────────────────────────────────────────────────

    // The scoring asks for the same search several times in one decision (the profile, the strategist, the walk); a
    // search depends only on the board, so its result is kept for the frame and the board it was made on: the board as the
    // caster knows it (batch 17 step 21), whom the spell would affect included, so that a change it cannot know of changes
    // nothing and what it learns does.
    private static int _cacheFrame = -1;
    private static readonly Dictionary<long, List<AreaPlacement>> _cache = new Dictionary<long, List<AreaPlacement>>();

    /// <summary>Forgets every cached search (a test that moves creatures within one frame).</summary>
    public static void ClearCache() => _cache.Clear();

    private static long BoardKey(Subjects subjects, AreaAimPolarity polarity, float allyWeight)
    {
        SpellData spell = subjects.Spell;
        CharacterController caster = subjects.Caster;
        IList<CharacterController> all = subjects.All;
        bool byCreature = polarity != AreaAimPolarity.None && polarity != AreaAimPolarity.Zone && !ConcealmentValue.ValuesOutline(spell);
        unchecked
        {
            long h = 1469598103934665603L;
            void Mix(long v) { h = (h ^ v) * 1099511628211L; }
            Mix(caster != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(caster) : 0);
            Mix(caster != null ? caster.GridPosition.x * 7919 + caster.GridPosition.y : 0);
            Mix(caster != null ? caster.ElevationFeet : 0); // heights change the aims (batch 16 step 5)
            Mix(spell.SpellId != null ? spell.SpellId.GetHashCode() : 0);
            Mix(spell.AoESizeSquares * 131 + spell.AoERangeSquares);
            // A Widened or Enlarged clone (its AreaRadius and range doubled, SpellCaster.ApplyMetamagicToSpellData) is
            // another search than the plain spell's (batch 11 step 28: the AI weighs both in one decision).
            Mix(spell.AreaRadius * 977 + spell.RangeSquares * 31 + spell.RangeIncreaseSquares);
            // A Heightened clone gets through globes the plain spell does not (WouldAffect, IsWastedOnGlobe; PHB p.95, p.236).
            Mix(LesserGlobeOfInvulnerabilityAreaEffect.EffectiveSpellLevel(spell));
            // A scroll's or wand's candidate reaches by its item's caster level (AiItemCastCandidates.RangeSquaresFor;
            // batch 15 step 16): another search than the slot's spell of the same id.
            Mix(spell.AiItemSource != null ? 1000 + (spell.AiItemSource.ItemCasterLevel ?? 0) : 0);
            // A spell-like candidate reaches by its ability's caster level (batch 16 step 16); mixed only for one, so every
            // other key is unchanged.
            if (spell.AiSpellLikeSource != null)
                Mix(2000 + (spell.AiSpellLikeSource.SpellLikeCasterLevel ?? 0));
            Mix((long)(allyWeight * 1000f));
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    CharacterController c = all[i];
                    if (c == null || c.Stats == null)
                        continue;
                    Mix(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(c));
                    if (subjects.Known.TryGet(c, out CreatureLineOfEffect.Space there))
                    {
                        Mix(there.Base.x * 7919 + there.Base.y);
                        Mix(there.BottomFeet);
                        Mix(subjects.Known.IsSeen(c) ? 0 : there.Size);
                    }
                    else
                        Mix(-1);
                    if (byCreature)
                        Mix((subjects.Affects(c) ? 1 : 0) + (subjects.AlreadyUnder(c) ? 2 : 0));
                    Mix(TargetNumbers.CurrentHitPoints(caster, c));
                    Mix((int)c.Team);
                }
            }
            return h;
        }
    }

    // ── Search ────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Every aim <paramref name="caster"/> has for <paramref name="spell"/> (the cast's own clone, so a Widened area is
    /// searched at its widened size) among <paramref name="all"/>, scored, in search order; empty for a spell with no
    /// judged value (<see cref="AreaAimPolarity.None"/>) or no shape. <paramref name="grid"/> may be null (a static
    /// test: every square exists).
    /// </summary>
    public static List<AreaPlacement> Search(SpellData spell, CharacterController caster, IList<CharacterController> all,
        SquareGrid grid, float allyWeight = DefaultAllyWeight)
    {
        if (spell == null || caster == null || caster.Stats == null)
            return new List<AreaPlacement>();

        int frame = Time.frameCount;
        if (frame != _cacheFrame)
        {
            _cache.Clear();
            _cacheFrame = frame;
        }
        AreaAimPolarity polarity = PolarityOf(spell);
        var known = new KnownSpaces(caster);
        var subjects = new Subjects(spell, caster, all, known);
        long key = BoardKey(subjects, polarity, allyWeight);
        if (_cache.TryGetValue(key, out List<AreaPlacement> cached))
            return cached;

        var result = new List<AreaPlacement>();
        if (polarity != AreaAimPolarity.None)
        {
            foreach (AreaPlacement p in Candidates(spell, caster, all, known, grid, polarity))
            {
                p.Volume = LevelVolume(p, spell, caster);
                p.Order = result.Count;
                ScorePlacement(p, subjects, polarity, allyWeight);
                result.Add(p);
                if (result.Count >= MaxCandidates)
                    break;
            }
            // The heights its targets occupy (batch 16 step 5, DR11): bounded, after the level aims.
            int flatCount = result.Count;
            int extra = 0;
            foreach (AreaPlacement p in HeightCandidates(spell, caster, all, known, grid, polarity, result, flatCount))
            {
                p.Order = result.Count;
                ScorePlacement(p, subjects, polarity, allyWeight);
                result.Add(p);
                if (++extra >= MaxHeightCandidates)
                    break;
            }
        }
        _cache[key] = result;
        return result;
    }

    /// <summary>
    /// The best aim of <see cref="Search"/> that is worth casting (<see cref="IsWorthwhile"/>) and passes
    /// <paramref name="options"/>' test, or null: then the AI drops the spell (no fallback).
    /// </summary>
    public static AreaPlacement FindBest(SpellData spell, CharacterController caster, IList<CharacterController> all,
        SquareGrid grid, AreaAimOptions options = null)
    {
        float weight = options != null ? options.AllyWeight : DefaultAllyWeight;
        AreaAimPolarity polarity = PolarityOf(spell);
        AreaPlacement best = null;
        foreach (AreaPlacement p in Search(spell, caster, all, grid, weight))
        {
            if (!IsWorthwhile(p, polarity))
                continue;
            if (options != null && options.Accept != null && !options.Accept(p))
                continue;
            if (best == null || IsBetter(p, best))
                best = p;
        }
        return best;
    }

    /// <summary>
    /// Worth casting: a harmful spell affects at least one enemy and scores above zero; a beneficial one helps at least
    /// one ally and scores above zero; Prayer scores above zero (it reaches an ally or a foe not already under it).
    /// </summary>
    public static bool IsWorthwhile(AreaPlacement p, AreaAimPolarity polarity)
    {
        if (p == null)
            return false;
        switch (polarity)
        {
            case AreaAimPolarity.Harmful:
                return p.EnemiesHit > 0 && p.Score > 0f;
            case AreaAimPolarity.Beneficial:
                return p.AlliesBenefited > 0 && p.Score > 0f;
            case AreaAimPolarity.Mixed:
            case AreaAimPolarity.Zone:
                return p.Score > 0f;
            default:
                return false;
        }
    }

    /// <summary>The higher score, then fewer allies harmed, then the earlier aim.</summary>
    public static bool IsBetter(AreaPlacement a, AreaPlacement b)
    {
        if (b == null)
            return a != null;
        if (a == null)
            return false;
        if (Mathf.Abs(a.Score - b.Score) > 1e-4f)
            return a.Score > b.Score;
        if (a.AlliesHarmed != b.AlliesHarmed)
            return a.AlliesHarmed < b.AlliesHarmed;
        return a.Order < b.Order;
    }

    // ── Candidates ────────────────────────────────────────────────────────────────────────────────────────

    private static IEnumerable<AreaPlacement> Candidates(SpellData spell, CharacterController caster, IList<CharacterController> all,
        KnownSpaces known, SquareGrid grid, AreaAimPolarity polarity)
    {
        Vector2Int casterBase = caster.GridPosition;
        int casterSize = caster.GetCurrentSpaceSquares();
        List<Vector2Int> aimSquares = AimSquares(caster, all, known, polarity, spell);

        if (IsGrease(spell))
        {
            int range = Mathf.Max(1, AiItemCastCandidates.RangeSquaresFor(caster, spell));
            var anchors = new List<Vector2Int>();
            var seen = new HashSet<Vector2Int>();
            foreach (Vector2Int sq in aimSquares)
            {
                for (int dy = -1; dy <= 0; dy++)
                    for (int dx = -1; dx <= 0; dx++)
                    {
                        var anchor = new Vector2Int(sq.x + dx, sq.y + dy);
                        if (seen.Add(anchor))
                            anchors.Add(anchor);
                    }
            }
            anchors.Sort((a, b) => CompareByDistance(casterBase, a, b));
            foreach (Vector2Int anchor in anchors)
            {
                if (!AoESystem.IsSquareWithinCastingRange(caster, casterBase, anchor, range))
                    continue;
                GridIntersection origin = GridIntersection.NorthEastCornerOf(anchor);
                if (!AoESystem.HasLineOfEffectToOrigin(casterBase, casterSize, origin))
                    continue;
                var cells = new HashSet<Vector2Int>();
                foreach (var c in new[] { anchor, new Vector2Int(anchor.x + 1, anchor.y), new Vector2Int(anchor.x, anchor.y + 1), new Vector2Int(anchor.x + 1, anchor.y + 1) })
                    if (grid == null || grid.GetCell(c) != null)
                        cells.Add(c);
                AoESystem.RemoveCellsWithoutLineOfEffect(cells, origin);
                if (cells.Count > 0)
                    yield return new AreaPlacement { Kind = CastResolveKind.Grease, Origin = origin, Cells = cells };
            }
            yield break;
        }

        AoEShape shape = spell.AoEShapeType;
        int size = spell.AoESizeSquares;
        int placeRange = PlacementRange(caster, spell);

        if (AoESystem.IsSingleSquarePlacement(spell))
        {
            var squares = new List<Vector2Int>(aimSquares);
            squares.Sort((a, b) => CompareByDistance(casterBase, a, b));
            foreach (Vector2Int sq in squares)
            {
                if ((grid != null && grid.GetCell(sq) == null) || !AoESystem.IsSquareWithinCastingRange(caster, casterBase, sq, placeRange))
                    continue;
                yield return new AreaPlacement { Cells = new HashSet<Vector2Int> { sq } };
            }
            yield break;
        }

        if (shape == AoEShape.Burst && placeRange <= 0)
        {
            // Centred on the caster: its creature-centred origins (decision D5 (3)), as the PC's confirmation offers them.
            foreach (GridIntersection origin in AoESystem.GetCreatureCentredOrigins(caster))
            {
                HashSet<Vector2Int> cells = AoESystem.GetCreatureCentredBurstCells(casterBase, casterSize, origin, size, grid);
                AoESystem.RemoveCellsWithoutLineOfEffect(cells, origin);
                if (cells.Count > 0)
                    yield return new AreaPlacement { Origin = origin, Cells = cells };
            }
            yield break;
        }

        if (AoESystem.IsPlacedShape(shape))
        {
            // Every intersection from which the area reaches an aimed square (batch 11 step 25 review): a burst whose
            // count to the square's far corner is within its radius (PHB p.175), a cube that holds the square. Ordered by
            // the count to the nearest aimed square's far corner (each square's own corners first, so the cap never drops
            // them), then by the count from the caster's space, then south to north and west to east.
            int reach = Mathf.Max(1, size);
            var origins = new List<GridIntersection>();
            var nearest = new Dictionary<GridIntersection, int>();
            foreach (Vector2Int sq in aimSquares)
            {
                for (int y = sq.y - reach; y <= sq.y + reach + 1; y++)
                    for (int x = sq.x - reach; x <= sq.x + reach + 1; x++)
                    {
                        var o = new GridIntersection(x, y);
                        if (!PlacedAreaReaches(shape, reach, o, sq))
                            continue;
                        int count = AoESystem.CountToFarCorner(o, sq);
                        if (nearest.TryGetValue(o, out int had))
                        {
                            if (count < had)
                                nearest[o] = count;
                            continue;
                        }
                        nearest[o] = count;
                        origins.Add(o);
                    }
            }
            origins.Sort((a, b) =>
            {
                int na = nearest[a], nb = nearest[b];
                if (na != nb) return na.CompareTo(nb);
                int da = AoESystem.CountFromSpace(casterBase, casterSize, a), db = AoESystem.CountFromSpace(casterBase, casterSize, b);
                if (da != db) return da.CompareTo(db);
                if (a.Y != b.Y) return a.Y.CompareTo(b.Y);
                return a.X.CompareTo(b.X);
            });
            // Range counted in three dimensions to the level aim's point of origin (the ground, a true cylinder's default
            // top in range), the count the cast core's Legality stage makes (batch 16 step 5 review).
            foreach (GridIntersection origin in origins)
            {
                int levelPointFeet = AreaVolume.DefaultPlacedPointFeet(spell, caster, casterBase, casterSize, origin, placeRange);
                if (!AoESystem.IsOriginWithinRange(casterBase, casterSize, caster, origin, levelPointFeet, placeRange)
                    || !AoESystem.HasLineOfEffectToOrigin(casterBase, casterSize, origin))
                    continue;
                HashSet<Vector2Int> cells = AoESystem.GetPlacedAreaCells(spell, origin, grid);
                AoESystem.RemoveCellsWithoutLineOfEffect(cells, origin);
                if (cells.Count > 0)
                    yield return new AreaPlacement { Origin = origin, Cells = cells };
            }
            yield break;
        }

        if (shape == AoEShape.Cone)
        {
            foreach (GridIntersection start in AoESystem.GetSpaceEdgeIntersections(casterBase, casterSize))
            {
                for (int dir = 0; dir < SquareGridUtils.Directions.Length; dir++)
                {
                    HashSet<Vector2Int> cells = AoESystem.GetConeCells(start, dir, Mathf.Max(1, size), casterBase, casterSize, grid);
                    if (cells.Count == 0 || !AoESystem.IsClearOfSpace(cells, casterBase, casterSize))
                        continue;
                    AoESystem.RemoveCellsWithoutLineOfEffect(cells, start);
                    if (cells.Count > 0)
                        yield return new AreaPlacement { Origin = start, DirIndex = dir, Cells = cells };
                }
            }
            yield break;
        }

        if (shape == AoEShape.Line)
        {
            int length = Mathf.Max(1, size);
            var squares = new List<Vector2Int>(aimSquares);
            squares.Sort((a, b) => CompareByDistance(casterBase, a, b));
            // The corners of the aimed squares: one corner of every square, nearest square first, then the next corner of
            // each. For each of them every start in turn, so that the caps (MaxCandidates, MaxHeightCandidates) never drop
            // a start, nor a whole creature before every creature has had a corner tried.
            var targets = new List<GridIntersection>();
            var seenTargets = new HashSet<GridIntersection>();
            for (int y = 0; y <= 1; y++)
                for (int x = 0; x <= 1; x++)
                    foreach (Vector2Int sq in squares)
                        if (seenTargets.Add(new GridIntersection(sq.x + x, sq.y + y)))
                            targets.Add(new GridIntersection(sq.x + x, sq.y + y));
            List<GridIntersection> starts = AoESystem.GetSpaceEdgeIntersections(casterBase, casterSize);
            foreach (GridIntersection toward in targets)
            {
                foreach (GridIntersection start in starts)
                {
                    if (AoESystem.CountBetween(start, toward) > length || AoESystem.RunsIntoSpace(start, toward, casterBase, casterSize))
                        continue;
                    HashSet<Vector2Int> cells = AoESystem.GetLineCells(start, toward.GridPoint, length, grid);
                    if (cells.Count == 0 || !AoESystem.IsClearOfSpace(cells, casterBase, casterSize))
                        continue;
                    AoESystem.RemoveCellsWithoutLineOfEffect(cells, start);
                    if (cells.Count > 0)
                        yield return new AreaPlacement { Origin = start, Cells = cells, Toward = toward.GridPoint };
                }
            }
        }
    }

    /// <summary>At most this many aims at heights are added after the level ones (batch 16 step 5).</summary>
    public const int MaxHeightCandidates = 60;

    /// <summary>At most this many heights other than the ground are tried for a placed area's origin (batch 16 step 5).</summary>
    public const int MaxOriginHeights = 3;

    /// <summary>
    /// The volume of a level aim (batch 16 step 5): Grease and a surface effect the ground (DR12); a one-square effect its
    /// column (Call Lightning) or none; an area centred on the caster a sphere or cylinder at the caster's elevation with the
    /// caster inside; a placed burst or cube on the ground; a cone level at the caster's elevation; a line level at it.
    /// </summary>
    private static AreaVolume LevelVolume(AreaPlacement p, SpellData spell, CharacterController caster)
    {
        if (p.Kind == CastResolveKind.Grease || IsGrease(spell))
            return AreaVolume.GroundSurface();
        int casterFeet = caster != null ? caster.ElevationFeet : 0;
        int size = Mathf.Max(1, spell.AoESizeSquares);
        if (!p.Origin.HasValue)
            return AreaVolume.ForPlacedSpell(spell, default, 0);
        if (spell.AoEShapeType == AoEShape.Cone)
            return AreaVolume.Cone(p.Origin.Value, casterFeet, p.DirIndex, size, 0, caster != null
                ? AoESystem.ConeLeadSide(p.Origin.Value, p.DirIndex, caster.GridPosition, caster.GetCurrentSpaceSquares())
                : 1);
        if (spell.AoEShapeType == AoEShape.Line)
            return p.Toward.HasValue ? AreaVolume.Line(p.Origin.Value, casterFeet, p.Toward.Value, casterFeet, size) : null;
        int placeRange = PlacementRange(caster, spell);
        bool centred = spell.AoEShapeType == AoEShape.Burst && placeRange <= 0;
        if (centred)
            return AreaVolume.ForPlacedSpell(spell, p.Origin.Value, casterFeet, caster);
        // The ground, or a true cylinder's default top within range (the point the candidate's range was counted to).
        int pointFeet = caster != null
            ? AreaVolume.DefaultPlacedPointFeet(spell, caster, caster.GridPosition, caster.GetCurrentSpaceSquares(), p.Origin.Value, placeRange)
            : 0;
        return AreaVolume.ForPlacedSpell(spell, p.Origin.Value, pointFeet);
    }

    /// <summary>
    /// The aims at the heights the creatures it aims at occupy (batch 16 step 5, DR11). A placed burst, cube or capped
    /// spread (not a surface effect or one centred on the caster), whose level aims have their origin on the ground: the
    /// same origins raised to the elevation of each such creature above the ground, whatever the caster's own height (at
    /// most <see cref="MaxOriginHeights"/>, lowest first, under the ceiling, within range counted in three dimensions). A
    /// true cylinder, which shoots down from its top (PHB p.175): the same origins with their top at the top of the lowest
    /// 5 ft. of each such creature above its default top, highest first (it reaches down from there). A cone or line,
    /// which starts at the caster's height: when a creature is off the caster's level, a cone tilted up or down toward it,
    /// or a line through a corner of the creature's square at that creature's height. Each kept when it covers a square; in
    /// the level aims' order. Nothing when every creature is on the ground and level with the caster, so play on the
    /// ground is unchanged (batch 16 step 5 review: a caster aloft among foes at its own height now raises a burst too).
    /// </summary>
    private static IEnumerable<AreaPlacement> HeightCandidates(SpellData spell, CharacterController caster, IList<CharacterController> all,
        KnownSpaces known, SquareGrid grid, AreaAimPolarity polarity, List<AreaPlacement> level, int levelCount)
    {
        if (spell == null || caster == null || all == null || IsGrease(spell) || spell.AreaOnGround)
            yield break;
        // A light or darkness zone darkens squares, not heights (the dark-square test is two-dimensional), and Faerie Fire
        // is aimed at believed squares (batch 16 step 8b): the level aims only. Faerie Fire at a believed height is not
        // tried yet (AI-105): a flier aloft is counted only when the level aim's volume reaches it (BelievedInArea).
        if (polarity == AreaAimPolarity.Zone || ConcealmentValue.ValuesOutline(spell))
            yield break;
        int casterFeet = caster.ElevationFeet;
        int ceiling = AreaVolume.CurrentCeilingFeet();
        bool trueCylinder = AreaVolume.IsTrueCylinder(spell);
        int defaultTop = trueCylinder ? AreaVolume.DefaultCylinderTopFeet(spell.AreaHeightFeet) : 0;
        var heights = new List<int>();       // a cone's or line's: the elevations off the caster's level
        var placedHeights = new List<int>(); // a placed area's: the elevations above the ground (a true cylinder's: tops)
        var aimedAt = new Dictionary<Vector2Int, CreatureLineOfEffect.Space>();
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c == null || c.Stats == null || c.Stats.IsDead || c == caster)
                continue;
            bool wanted = polarity == AreaAimPolarity.Beneficial ? TeamUtility.IsAlly(caster, c) : TeamUtility.IsEnemy(caster, c);
            if (!wanted || !known.TryGet(c, out CreatureLineOfEffect.Space there))
                continue;
            foreach (Vector2Int sq in known.SquaresOf(c))
                if (!aimedAt.ContainsKey(sq))
                    aimedAt[sq] = there;
            int feet = there.BottomFeet;
            if (feet != casterFeet && feet != 0 && !heights.Contains(feet))
                heights.Add(feet);
            else if (feet != casterFeet && feet == 0 && casterFeet != 0 && !heights.Contains(0))
                heights.Add(0);
            if (feet > 0)
            {
                int h = trueCylinder ? feet + VerticalGeometry.FeetPerSquare : feet;
                if (ceiling > 0 && h > ceiling)
                    continue;
                if (trueCylinder && h <= defaultTop)
                    continue; // the default top already reaches it
                if (!placedHeights.Contains(h))
                    placedHeights.Add(h);
            }
        }
        int size = Mathf.Max(1, spell.AoESizeSquares);
        Vector2Int casterBase = caster.GridPosition;
        int casterSize = caster.GetCurrentSpaceSquares();

        if (AoESystem.IsPlacedShape(spell.AoEShapeType) && !AoESystem.IsSingleSquarePlacement(spell)
            && !(spell.AoEShapeType == AoEShape.Burst && PlacementRange(caster, spell) <= 0))
        {
            if (placedHeights.Count == 0)
                yield break;
            placedHeights.Sort();
            if (trueCylinder)
                placedHeights.Reverse(); // the highest top first: it reaches down over the lower ones
            if (placedHeights.Count > MaxOriginHeights)
                placedHeights.RemoveRange(MaxOriginHeights, placedHeights.Count - MaxOriginHeights);
            int placeRange = PlacementRange(caster, spell);
            foreach (int h in placedHeights)
            {
                if (h <= 0 || (ceiling > 0 && h > ceiling))
                    continue;
                for (int i = 0; i < levelCount; i++)
                {
                    AreaPlacement flat = level[i];
                    if (!flat.Origin.HasValue)
                        continue;
                    if (!AoESystem.IsOriginWithinRange(caster, flat.Origin.Value, h, placeRange))
                        continue;
                    AreaVolume raised = AreaVolume.ForPlacedSpell(spell, flat.Origin.Value, h);
                    if (raised == null)
                        continue;
                    yield return new AreaPlacement { Origin = flat.Origin, Cells = new HashSet<Vector2Int>(flat.Cells), Volume = raised };
                }
            }
            yield break;
        }

        if (heights.Count == 0)
            yield break;

        if (spell.AoEShapeType == AoEShape.Cone)
        {
            var tilts = new List<int>();
            foreach (int h in heights)
            {
                int t = AreaVolume.ConeTiltToward(h, casterFeet);
                if (t != 0 && !tilts.Contains(t))
                    tilts.Add(t);
            }
            int topLayer = casterFeet / VerticalGeometry.FeetPerSquare + size + 1;
            foreach (int tilt in tilts)
            {
                for (int i = 0; i < levelCount; i++)
                {
                    AreaPlacement flat = level[i];
                    if (!flat.Origin.HasValue || flat.DirIndex < 0)
                        continue;
                    AreaVolume tilted = AreaVolume.Cone(flat.Origin.Value, casterFeet, flat.DirIndex, size, tilt,
                        AoESystem.ConeLeadSide(flat.Origin.Value, flat.DirIndex, casterBase, casterSize));
                    HashSet<Vector2Int> cells = tilted.Footprint(grid, topLayer);
                    if (cells.Count == 0 || !AoESystem.IsClearOfSpace(cells, casterBase, casterSize))
                        continue;
                    AoESystem.RemoveCellsWithoutLineOfEffect(cells, flat.Origin.Value);
                    if (cells.Count > 0)
                        yield return new AreaPlacement { Origin = flat.Origin, DirIndex = flat.DirIndex, Cells = cells, Volume = tilted };
                }
            }
            yield break;
        }

        if (spell.AoEShapeType == AoEShape.Line)
        {
            int topLayer = casterFeet / VerticalGeometry.FeetPerSquare + size + 1;
            for (int i = 0; i < levelCount; i++)
            {
                AreaPlacement flat = level[i];
                if (!flat.Origin.HasValue || !flat.Toward.HasValue)
                    continue;
                // The creatures off the caster's level in the four squares around the line's target intersection.
                GridIntersection toward = GridIntersection.NearestToGridPoint(flat.Toward.Value);
                var aimedFeet = new List<float>();
                for (int dy = -1; dy <= 0; dy++)
                    for (int dx = -1; dx <= 0; dx++)
                    {
                        if (!aimedAt.TryGetValue(new Vector2Int(toward.X + dx, toward.Y + dy), out CreatureLineOfEffect.Space there)
                            || there.BottomFeet == casterFeet)
                            continue;
                        float feet = AreaVolume.LineAimFeetAt(there, casterFeet);
                        if (!aimedFeet.Contains(feet))
                            aimedFeet.Add(feet);
                    }
                foreach (float feet in aimedFeet)
                {
                    AreaVolume aimed = AreaVolume.Line(flat.Origin.Value, casterFeet, flat.Toward.Value, feet, size);
                    HashSet<Vector2Int> cells = aimed.Footprint(grid, topLayer);
                    if (cells.Count == 0 || !AoESystem.IsClearOfSpace(cells, casterBase, casterSize))
                        continue;
                    AoESystem.RemoveCellsWithoutLineOfEffect(cells, flat.Origin.Value);
                    if (cells.Count > 0)
                        yield return new AreaPlacement { Origin = flat.Origin, Cells = cells, Volume = aimed, Toward = flat.Toward };
                }
            }
        }
    }

    /// <summary>
    /// True when a burst of radius <paramref name="reach"/> (a square is in it when its far corner is within the radius,
    /// AoESystem.IsSquareWithinRadius) or a cube of side <paramref name="reach"/> centred on <paramref name="origin"/>
    /// (AoESystem.GetCubeCells) takes in <paramref name="square"/>.
    /// </summary>
    private static bool PlacedAreaReaches(AoEShape shape, int reach, GridIntersection origin, Vector2Int square)
    {
        if (shape == AoEShape.Cube)
        {
            int lowX = origin.X - reach / 2, lowY = origin.Y - reach / 2;
            return square.x >= lowX && square.x < lowX + reach && square.y >= lowY && square.y < lowY + reach;
        }
        return AoESystem.IsSquareWithinRadius(origin, reach, square);
    }

    /// <summary>
    /// The squares the spell is aimed at: those the caster has the living enemies on (harmful, Prayer) or itself and
    /// its allies (beneficial); a light or darkness zone's, the caster's own (every such spell is touch range, so its
    /// origin is beside the caster; batch 16 step 8b). Faerie Fire's are one square for each enemy, where the caster believes it to be
    /// (TargetNumbers.BelievedSquareOf): an unseen foe's last-known square, none for one never located; of a foe out of sight under fair
    /// information the whole space it is believed to fill, as for every other spell.
    /// </summary>
    private static List<Vector2Int> AimSquares(CharacterController caster, IList<CharacterController> all, KnownSpaces known, AreaAimPolarity polarity,
        SpellData spell = null)
    {
        var squares = new List<Vector2Int>();
        var seen = new HashSet<Vector2Int>();
        if (polarity == AreaAimPolarity.Zone)
        {
            foreach (Vector2Int sq in caster.GetOccupiedSquares())
                if (seen.Add(sq))
                    squares.Add(sq);
            return squares;
        }
        if (all == null)
            return squares;
        if (ConcealmentValue.ValuesOutline(spell))
        {
            for (int i = 0; i < all.Count; i++)
            {
                CharacterController c = all[i];
                if (c == null || c.Stats == null || c.Stats.IsDead || c == caster || !TeamUtility.IsEnemy(caster, c))
                    continue;
                if (!known.IsSeen(c))
                {
                    foreach (Vector2Int sq in known.SquaresOf(c))
                        if (seen.Add(sq))
                            squares.Add(sq);
                    continue;
                }
                Vector2Int? believed = TargetNumbers.BelievedSquareOf(caster, c);
                if (believed.HasValue && seen.Add(believed.Value))
                    squares.Add(believed.Value);
            }
            return squares;
        }
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c == null || c.Stats == null || c.Stats.IsDead)
                continue;
            bool aimed = polarity == AreaAimPolarity.Beneficial
                ? c == caster || TeamUtility.IsAlly(caster, c)
                : c != caster && TeamUtility.IsEnemy(caster, c);
            if (!aimed)
                continue;
            foreach (Vector2Int sq in known.SquaresOf(c))
                if (seen.Add(sq))
                    squares.Add(sq);
        }
        return squares;
    }

    private static int CompareByDistance(Vector2Int from, Vector2Int a, Vector2Int b)
    {
        int da = SquareGridUtils.GetDistance(from, a), db = SquareGridUtils.GetDistance(from, b);
        if (da != db) return da.CompareTo(db);
        if (a.y != b.y) return a.y.CompareTo(b.y);
        return a.x.CompareTo(b.x);
    }

    // ── Scoring ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// What the caster knows of each creature that no aim changes, worked out once for a search (batch 17 step 21).
    /// </summary>
    private sealed class Subjects
    {
        public readonly SpellData Spell;
        public readonly CharacterController Caster;
        public readonly IList<CharacterController> All;
        public readonly KnownSpaces Known;

        private readonly Dictionary<CharacterController, bool> _affected = new Dictionary<CharacterController, bool>();
        private readonly Dictionary<CharacterController, bool> _under = new Dictionary<CharacterController, bool>();

        public Subjects(SpellData spell, CharacterController caster, IList<CharacterController> all, KnownSpaces known)
        {
            Spell = spell;
            Caster = caster;
            All = all;
            Known = known;
        }

        public bool Affects(CharacterController c)
        {
            if (!_affected.TryGetValue(c, out bool affected))
                _affected[c] = affected = WouldAffect(Spell, c, Caster);
            return affected;
        }

        /// <summary>It is under the spell already, and not in its last round.</summary>
        public bool AlreadyUnder(CharacterController c)
        {
            if (!_under.TryGetValue(c, out bool under))
                _under[c] = under = TargetNumbers.KeepsSpellEffect(Caster, c, Spell.SpellId);
            return under;
        }
    }

    /// <summary>
    /// Whether the caster believes Faerie Fire's burst <paramref name="p"/> takes in <paramref name="c"/>: a creature it
    /// sees (or an ally) when its space is in the area (in three dimensions, AoESystem.IsCreatureInArea), else when its
    /// believed square is in the area at its believed elevation (TargetNumbers.BelievedElevationOf: the height it was last
    /// seen or pinpointed at; batch 16 step 8b and its review), so a flier last seen aloft is not counted under a burst
    /// on the ground that cannot reach it. Under fair information one out of sight counts with the space it is believed to fill, and an
    /// ally out of sight not at all.
    /// </summary>
    private static bool BelievedInArea(AreaPlacement p, CharacterController caster, CharacterController c, KnownSpaces known)
    {
        if (!known.IsSeen(c) || TargetNumbers.LocatesTruly(caster, c))
            return known.InArea(p.Cells, p.Volume, c);
        Vector2Int? believed = TargetNumbers.BelievedSquareOf(caster, c);
        if (!believed.HasValue || p.Cells == null || !p.Cells.Contains(believed.Value))
            return false;
        int feet = TargetNumbers.BelievedElevationOf(caster, c) ?? 0;
        return p.Volume == null || p.Volume.MeetsBandAt(believed.Value, feet, VerticalGeometry.HeightFeet(c));
    }

    /// <summary>
    /// Scores a light or darkness zone or Faerie Fire's outline in expected hit points (batch 16 step 8b,
    /// ConcealmentValue): the zone by the attacks whose concealment it changes; the outline by the creatures the caster
    /// believes it takes in. EnemiesHit and AlliesHit count the creatures in the area (believed, for the outline); no ally
    /// is "harmed" (the value already counts what an outlined ally loses).
    /// </summary>
    private static void ScoreConcealmentPlacement(AreaPlacement p, Subjects subjects, AreaAimPolarity polarity)
    {
        SpellData spell = subjects.Spell;
        CharacterController caster = subjects.Caster;
        IList<CharacterController> all = subjects.All;
        int rounds = SpellValue.LastingRounds(spell, caster);
        bool outline = polarity != AreaAimPolarity.Zone;
        var outlined = outline ? new List<CharacterController>() : null;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c == null || c.Stats == null || c.Stats.IsDead)
                continue;
            bool inArea = outline ? BelievedInArea(p, caster, c, subjects.Known) : subjects.Known.InArea(p.Cells, p.Volume, c);
            if (!inArea)
                continue;
            if (c == caster || TeamUtility.IsAlly(caster, c))
                p.AlliesHit++;
            else if (TeamUtility.IsEnemy(caster, c))
                p.EnemiesHit++;
            if (outline)
                outlined.Add(c);
        }
        float value;
        string reason;
        if (outline)
            value = ConcealmentValue.OutlineValue(spell, caster, outlined, all, rounds, out reason);
        else
        {
            var darkness = new List<LightAgainstDarkness.Zone>();
            var light = new List<LightAgainstDarkness.Zone>();
            LightAgainstDarkness.CurrentZones(darkness, light);
            value = ConcealmentValue.ZoneValue(spell, caster, all, p.Cells, darkness, light, rounds, out reason, p.Volume);
        }
        p.Value = value;
        p.Score = value;
        p.ValueReason = reason;
    }

    private static void ScorePlacement(AreaPlacement p, Subjects subjects, AreaAimPolarity polarity, float allyWeight)
    {
        SpellData spell = subjects.Spell;
        CharacterController caster = subjects.Caster;
        IList<CharacterController> all = subjects.All;
        if (polarity == AreaAimPolarity.Zone || ConcealmentValue.ValuesOutline(spell))
        {
            ScoreConcealmentPlacement(p, subjects, polarity);
            return;
        }
        AoETargetFilter filter = IsGrease(spell) ? AoETargetFilter.All : spell.AoEFilter;
        float value = 0f;
        // Sleep and Deep Slumber take only the creatures their Hit Dice pool pays for (SleepRules, the cast's own rule:
        // PHB p.280, p.217; batch 15 step 5), so a creature the pool cannot reach is not counted as affected.
        HashSet<CharacterController> pooled = PoolTaken(p, subjects, filter);
        if (all != null)
        {
            for (int i = 0; i < all.Count; i++)
            {
                CharacterController c = all[i];
                if (c == null || c.Stats == null || c.Stats.IsDead)
                    continue;
                if (!subjects.Known.InArea(p.Cells, p.Volume, c) || !AoESystem.IncludedByFilter(caster, c, filter))
                    continue;
                bool ally = c == caster || TeamUtility.IsAlly(caster, c);
                bool enemy = !ally && TeamUtility.IsEnemy(caster, c);
                bool affected = subjects.Affects(c) && (pooled == null || pooled.Contains(c));
                if (enemy)
                {
                    bool counts = affected && TargetNumbers.CurrentHitPoints(caster, c) > 0; // a fallen foe is worth nothing
                    if (polarity == AreaAimPolarity.Beneficial)
                    {
                        if (affected) value -= 1f;
                    }
                    else if (counts && !(polarity == AreaAimPolarity.Mixed && subjects.AlreadyUnder(c)))
                    {
                        p.EnemiesHit++;
                        value += 1f;
                    }
                }
                else if (ally)
                {
                    p.AlliesHit++;
                    if (polarity == AreaAimPolarity.Harmful && affected)
                        p.AlliesHarmed++;
                    else if ((polarity == AreaAimPolarity.Beneficial || polarity == AreaAimPolarity.Mixed) && affected && !subjects.AlreadyUnder(c))
                    {
                        p.AlliesBenefited++;
                        value += 1f;
                    }
                }
            }
        }
        p.Value = value;
        p.Score = value - allyWeight * p.AlliesHarmed;
    }

    /// <summary>
    /// For a spell with a Hit Dice pool (SleepRules.HitDicePoolFor: Sleep, Deep Slumber), the creatures in the placement
    /// the pool would take: the creatures in its squares that its filter takes in and the spell would affect
    /// (<see cref="WouldAffect"/>), in the pool's order from the placement's origin and by the pool's rule (SleepRules.TakenByPool), with
    /// the Hit Dice and the squares the caster knows (batch 17 step 21). Null for any other spell.
    /// </summary>
    private static HashSet<CharacterController> PoolTaken(AreaPlacement p, Subjects subjects, AoETargetFilter filter)
    {
        CharacterController caster = subjects.Caster;
        IList<CharacterController> all = subjects.All;
        int pool = SleepRules.HitDicePoolFor(subjects.Spell);
        if (pool <= 0 || all == null)
            return null;
        var candidates = new List<CharacterController>();
        var hitDice = new List<int>();
        var spaces = new List<CreatureLineOfEffect.Space>();
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c == null || c.Stats == null)
                continue;
            if (!subjects.Known.InArea(p.Cells, p.Volume, c) || !AoESystem.IncludedByFilter(caster, c, filter) || !subjects.Affects(c)
                || !subjects.Known.TryGet(c, out CreatureLineOfEffect.Space there))
                continue;
            candidates.Add(c);
            hitDice.Add(TargetNumbers.HitDiceOf(caster, c));
            spaces.Add(there);
        }
        return SleepRules.TakenByPool(candidates, hitDice, spaces, pool, p.Origin, caster.GridPosition);
    }

    /// <summary>
    /// Whether the spell would affect <paramref name="c"/> at all, as far as the AI can see: not inside a globe that stops
    /// it (PHB p.236), not immune to a mind-affecting spell (an undead, construct, ooze or vermin; PHB p.311-312, MM), not
    /// immune to its damage, not cured by it (an inflict area on an undead), and within the spell's own creature limits
    /// (Sleep and Deep Slumber: a creature their Hit Dice pool can take, not immune to sleep effects,
    /// PHB p.280, p.217; Halt Undead: undead the caster sees, PHB p.238, p.175; Calm Animals: animals, PHB p.207).
    /// Saves and spell resistance are chances, not exclusions. Immunities, the creature's kind, its Hit Dice and its languages are what
    /// <paramref name="caster"/> knows of it (TargetNumbers, as the spell's score reads them; the truth without a caster; batch 17
    /// steps 20 and 21). A language-dependent spell (Mass Suggestion) also needs a
    /// creature that understands <paramref name="caster"/> (LanguageDependentRules: the listener's side, and the caster's
    /// own Silence when the caster is given, as the cast reads it).
    /// </summary>
    public static bool WouldAffect(SpellData spell, CharacterController c, CharacterController caster = null)
    {
        if (spell == null || c == null || c.Stats == null)
            return false;
        if (AISpellcastingStrategist.IsWastedOnGlobe(caster, spell, c))
            return false;
        if (spell.IsMindAffecting && TargetNumbers.ImmuneToMindAffecting(caster, c))
            return false;
        // A language-dependent spell (Mass Suggestion) does nothing to a creature that cannot understand its caster (PHB
        // p.174; batch 16 step 8c): Int 2 or less, deafened, in a Silence, or a caster in a Silence (the same call as the
        // Mass Suggestion handler's).
        if (TargetNumbers.LanguageProblem(caster, spell, caster, c) != null)
            return false;
        if (spell.EffectType == SpellEffectType.Damage)
        {
            if (spell.Energy != SpellEnergy.None && !TargetNumbers.HarmedBy(caster, spell, c))
                return false;
            if (!string.IsNullOrEmpty(spell.DamageType))
            {
                DamageType type = DamageTextUtils.ParseSingleDamageType(spell.DamageType);
                if (type != DamageType.Untyped && TargetNumbers.ListedResistance(caster, c, type) < 0)
                    return false;
            }
        }
        // Sleep and Deep Slumber: only a creature the Hit Dice pool can take (alive, not immune to sleep effects, an elf's
        // racial immunity included, and of no more Hit Dice than the pool; the cast's own test, SleepRules.IsPoolCandidate,
        // as far as the caster knows; PHB p.280, p.217).
        if (SpellCaster.IsSleepEffect(spell) && (!TargetNumbers.Alive(caster, c) || TargetNumbers.ImmuneToSleep(caster, c)
            || SleepRules.PoolCost(TargetNumbers.HitDiceOf(caster, c)) > SleepRules.HitDicePoolFor(spell)))
            return false;
        if (spell.SpellId == SpellNames.HALT_UNDEAD && (!TargetNumbers.OfCreatureType(caster, c, "Undead")
            || (caster != null && !SpellTargetingService.CanSeeOrTouch(caster, c, spell))))
            return false;
        if (spell.SpellId == SpellNames.CALM_ANIMALS && !TargetNumbers.OfCreatureType(caster, c, "Animal"))
            return false;
        return true;
    }
}
