using System.Collections.Generic;
using UnityEngine;

namespace DND35.AI.Knowledge
{
    /// <summary>
    /// How far away a creature has another, for its choices (batch 17 step 18): measured to the true space of one it sees, else to
    /// the square and height it last had for it. <see cref="NoIdea"/> without a square, which is out of every reach and range.
    /// Under open information that is the plain distance, with no sight walk. A rule measures for itself.
    /// </summary>
    public static class KnownPlace
    {
        /// <summary>The distance to a creature with no known square.</summary>
        public const int NoIdea = int.MaxValue;

        /// <summary><see cref="KnowledgeService.Where"/> without the concealment, for a question about the place alone: free under open information.</summary>
        public static Sighting Of(CharacterController observer, CharacterController subject)
        {
            if (subject == null)
                return Sighting.None;
            return observer == null || observer == subject || KnowledgeService.ShowsTruePlaces
                ? new Sighting(LocationKind.Seen, subject.GridPosition, subject.ElevationFeet, 0, 0)
                : KnowledgeService.Where(observer, subject);
        }

        /// <summary>Whether <paramref name="observer"/> sees <paramref name="subject"/>, so that its live position may be read.</summary>
        public static bool IsSeen(CharacterController observer, CharacterController subject)
            => Of(observer, subject).Kind == LocationKind.Seen;

        /// <summary>
        /// <paramref name="subject"/> while <paramref name="observer"/> sees it, else null: for CharacterController.BuildAttackBonus, whose terms against a
        /// creature read what it is and where it stands.
        /// </summary>
        public static CharacterController InView(CharacterController observer, CharacterController subject)
            => subject != null && IsSeen(observer, subject) ? subject : null;

        /// <summary>The space <paramref name="observer"/> has <paramref name="subject"/> in, one it does not see with the size it saw; false without a square.</summary>
        public static bool TrySpace(CharacterController observer, CharacterController subject, out CreatureLineOfEffect.Space space)
        {
            Sighting at = Of(observer, subject);
            space = default;
            if (!at.HasSquare)
                return false;
            if (at.Kind == LocationKind.Seen)
            {
                space = CreatureLineOfEffect.Space.At(subject, at.Square, at.ElevationFeet);
                return true;
            }
            FactValue seen = KnowledgeService.ViewOf(observer, subject).Get(FactKey.Size);
            SizeCategory size = seen.IsKnown ? (SizeCategory)seen.Number : SizeCategory.Medium;
            space = new CreatureLineOfEffect.Space(at.Square, size.GetSpaceWidthSquares(), at.ElevationFeet, VerticalGeometry.SpaceHeightFeet(size));
            return true;
        }

        /// <summary>The squares of <paramref name="space"/>, heights left out.</summary>
        public static List<Vector2Int> SquaresOf(CreatureLineOfEffect.Space space)
        {
            var squares = new List<Vector2Int>(space.Size * space.Size);
            for (int x = 0; x < space.Size; x++)
                for (int y = 0; y < space.Size; y++)
                    squares.Add(new Vector2Int(space.Base.x + x, space.Base.y + y));
            return squares;
        }

        /// <summary>The square <paramref name="observer"/> has <paramref name="subject"/> in; null without one: there is nowhere to go to or to flee from.</summary>
        public static Vector2Int? SquareOf(CharacterController observer, CharacterController subject)
        {
            Sighting at = Of(observer, subject);
            return at.HasSquare ? at.Square : (Vector2Int?)null;
        }

        /// <summary>Whether <paramref name="subject"/>, where <paramref name="attacker"/> has it, is in reach or range of the weapon in hand; false without a square.</summary>
        public static bool InWeaponRange(CharacterController attacker, CharacterController subject)
        {
            Sighting at = Of(attacker, subject);
            return at.Kind == LocationKind.Seen ? attacker.IsTargetInCurrentWeaponRange(subject) : at.HasSquare && SquareAttackRules.InWeaponRange(attacker, subject);
        }

        /// <summary>
        /// CharacterController.GetMinimumDistanceToTarget from <paramref name="observer"/> to where it has <paramref name="subject"/>.
        /// <paramref name="chebyshev"/>: the melee reach count, where every diagonal is one square; else 5-10-5.
        /// </summary>
        public static int Distance(CharacterController observer, CharacterController subject, bool chebyshev = true)
            => DistanceBetween(observer, observer, subject, chebyshev);

        /// <summary>The same between two creatures, both where <paramref name="observer"/> has them.</summary>
        public static int DistanceBetween(CharacterController observer, CharacterController from, CharacterController to, bool chebyshev = true)
        {
            if (from == null || to == null)
                return NoIdea;
            if (IsSeen(observer, from) && IsSeen(observer, to))
                return from.GetMinimumDistanceToTarget(to, chebyshev);
            return TrySpace(observer, from, out CreatureLineOfEffect.Space a) && TrySpace(observer, to, out CreatureLineOfEffect.Space b)
                ? Apart(a, b, chebyshev) : NoIdea;
        }

        /// <summary>MoveAttackMoveRules.DistanceFrom: the distance if <paramref name="mover"/>, which asks, stood at <paramref name="anchor"/>.</summary>
        public static int DistanceFrom(CharacterController mover, Vector2Int anchor, int bottomFeet, CharacterController subject, bool chebyshev)
        {
            if (mover == null || subject == null)
                return NoIdea;
            if (IsSeen(mover, subject))
                return MoveAttackMoveRules.DistanceFrom(mover, anchor, bottomFeet, subject, chebyshev);
            return TrySpace(mover, subject, out CreatureLineOfEffect.Space there)
                ? Apart(CreatureLineOfEffect.Space.At(mover, anchor, bottomFeet), there, chebyshev) : NoIdea;
        }

        /// <summary>CasterLevelRules.DistanceToTarget, the measure of a spell's range and a touch, to where <paramref name="caster"/> has <paramref name="target"/>.</summary>
        public static int CastDistance(CharacterController caster, CharacterController target)
            => caster == null ? NoIdea : CastDistanceFrom(caster, caster.GridPosition, target);

        /// <summary>The same if <paramref name="caster"/> stood at <paramref name="square"/>. Like the rule it counts from that one square, however large the caster.</summary>
        public static int CastDistanceFrom(CharacterController caster, Vector2Int square, CharacterController target)
        {
            if (caster == null || IsSeen(caster, target))
                return CasterLevelRules.DistanceToTargetFrom(caster, square, target);
            return TrySpace(caster, target, out CreatureLineOfEffect.Space there)
                ? Apart(new CreatureLineOfEffect.Space(square, 1, caster.ElevationFeet, VerticalGeometry.HeightFeet(caster)), there, chebyshev: false) : NoIdea;
        }

        /// <summary>
        /// The squares between the two anchors on the ground plan (SquareGridUtils.GetDistance), heights left out: for the choices
        /// that order creatures or squares by it.
        /// </summary>
        public static int AnchorDistance(CharacterController observer, CharacterController subject)
            => observer == null ? NoIdea : AnchorDistance(observer, observer.GridPosition, subject);

        /// <summary>The same from <paramref name="square"/>.</summary>
        public static int AnchorDistance(CharacterController observer, Vector2Int square, CharacterController subject)
        {
            Sighting at = Of(observer, subject);
            return at.HasSquare ? SquareGridUtils.GetDistance(square, at.Square) : NoIdea;
        }

        private static int Apart(CreatureLineOfEffect.Space a, CreatureLineOfEffect.Space b, bool chebyshev)
            => chebyshev ? a.ReachSquaresTo(b) : a.DistanceSquaresTo(b);
    }

    /// <summary>
    /// The spaces <paramref name="observer"/> has the others in, for one choice that tries many squares or areas against them (batch 17
    /// step 21): each creature is looked up once, so make one for the choice and drop it with it. An area takes a creature by any square
    /// of its space (PHB p.175-176): of one it sees the true space, by the rule itself (AoESystem.IsCreatureInArea); of one it only
    /// remembers the space it has it in (<see cref="KnownPlace.TrySpace"/>); one without a square is in no area. Whom an area hits in the
    /// end is a rule and never asks this.
    /// </summary>
    public sealed class KnownSpaces
    {
        private sealed class Place
        {
            public bool Seen, HasSquare;
            public CreatureLineOfEffect.Space Space;
            public List<Vector2Int> Squares;
        }

        private static readonly List<Vector2Int> Nowhere = new List<Vector2Int>();

        private readonly CharacterController _observer;
        private readonly bool _allTrue;
        private readonly Dictionary<CharacterController, Place> _places = new Dictionary<CharacterController, Place>();
        private List<CharacterController> _roster;

        public KnownSpaces(CharacterController observer)
        {
            _observer = observer;
            _allTrue = observer == null || KnowledgeService.ShowsTruePlaces;
        }

        /// <summary>The place of a creature out of sight; null for one it sees.</summary>
        private Place Unseen(CharacterController c)
        {
            if (_allTrue)
                return null;
            if (!_places.TryGetValue(c, out Place place))
            {
                place = new Place { Seen = KnownPlace.IsSeen(_observer, c) };
                if (!place.Seen)
                {
                    place.HasSquare = KnownPlace.TrySpace(_observer, c, out place.Space);
                    place.Squares = place.HasSquare ? KnownPlace.SquaresOf(place.Space) : Nowhere;
                }
                _places[c] = place;
            }
            return place.Seen ? null : place;
        }

        public bool IsSeen(CharacterController c) => c != null && Unseen(c) == null;

        /// <summary>The space it has <paramref name="c"/> in; false without a square.</summary>
        public bool TryGet(CharacterController c, out CreatureLineOfEffect.Space space)
        {
            space = default;
            if (c == null)
                return false;
            Place unseen = Unseen(c);
            space = unseen == null ? CreatureLineOfEffect.Space.Of(c) : unseen.Space;
            return unseen == null || unseen.HasSquare;
        }

        /// <summary>The squares it has <paramref name="c"/> on; empty without one. Not to be changed.</summary>
        public List<Vector2Int> SquaresOf(CharacterController c)
            => c == null ? Nowhere : Unseen(c) is Place unseen ? unseen.Squares : c.GetOccupiedSquares();

        /// <summary>Whether an area takes in <paramref name="c"/> where it has it.</summary>
        public bool InArea(HashSet<Vector2Int> cells, AreaVolume volume, CharacterController c)
        {
            if (c == null)
                return false;
            Place unseen = Unseen(c);
            if (unseen == null)
                return AoESystem.IsCreatureInArea(cells, volume, c);
            for (int i = 0; cells != null && i < unseen.Squares.Count; i++)
                if (cells.Contains(unseen.Squares[i]) && (volume == null || volume.MeetsBandAt(unseen.Squares[i], unseen.Space.BottomFeet, unseen.Space.HeightFeet)))
                    return true;
            return false;
        }

        public bool InArea(AreaAim aim, CharacterController c) => aim != null && InArea(aim.Cells, aim.Volume, c);

        /// <summary>
        /// The living creatures it knows of that an area takes in, itself included: AoESystem.GetTargetsInArea as it knows it, and under open
        /// information that very list.
        /// </summary>
        public List<CharacterController> CreaturesIn(HashSet<Vector2Int> cells, AreaVolume volume, SquareGrid grid)
        {
            if (_allTrue)
                return AoESystem.GetTargetsInArea(cells, _observer, AoETargetFilter.All, grid, volume);
            _roster ??= KnowledgeService.KnownTo(_observer);
            return _roster.FindAll(c => c != null && c.Stats != null && !c.Stats.IsDead && InArea(cells, volume, c));
        }
    }
}
