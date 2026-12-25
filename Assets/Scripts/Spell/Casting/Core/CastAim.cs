using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where one cast is aimed (batch 11, cast_core_batch11.md): its target creature, or its area's squares, the creatures
/// in it (after line-of-effect filtering) and its origin. A single-target cast records its target (PC since step 7, NPC
/// since step 8); an area cast (SpellCastRequest.ForUiArea, step 9) records the squares and the creatures, which the
/// cast core's Legality stage filters by line of effect from its point of origin (<see cref="AreaOrigin"/>). Since step 10 a summon records the
/// square it places its creature on (<see cref="Destination"/>), and Grease its area's squares and creatures or the
/// creature holding or wearing the object it greases (<see cref="ObjectHolder"/>).
/// </summary>
public sealed class CastAim
{
    public CharacterController Target;

    /// <summary>
    /// The square the player sent a ray or a touch to, where the caster sees nobody (batch 17 step 9; SpellAimRules): of the space where it
    /// believes <see cref="Target"/> to be, or a free one, whose <see cref="Target"/> is only a stand-in. Null: the caster sees its target, or
    /// goes for the nearest square of the believed space.
    /// </summary>
    public AttackSquare? Square;
    public HashSet<Vector2Int> Cells;
    public List<CharacterController> AreaTargets;

    /// <summary>
    /// The area's point of origin, a grid intersection (PHB p.175: a burst's or cube's point, a cone's or line's starting
    /// one, a self-centred area's chosen corner; a Grease square's centre), recorded by the builder that aimed it; the
    /// Legality stage traces line of effect from it (PHB p.176; batch 11 step 24, decision D5). Null for an area with no
    /// intersection origin (the walls, a one-square effect), whose line of effect runs from the caster's square.
    /// </summary>
    public GridIntersection? AreaOrigin;

    /// <summary>
    /// The area in three dimensions (batch 16 step 5, DR11, DR12): its origin's height, a cone's tilt, a line's aim point, a
    /// cylinder's height, a surface effect. Set by the builder that aimed it (the PC's aim with its height control, the AI's
    /// aim search, the breath); when null the Legality stage gives the spell's default (AreaVolume.DefaultForCast: the
    /// ground, level at the caster's height). The Legality stage drops the creatures of <see cref="AreaTargets"/> it does
    /// not meet.
    /// </summary>
    public AreaVolume Volume;

    /// <summary>The square a Summon Monster or Summon Swarm cast places its creature on (SpellCastRequest.ForUiSummon).</summary>
    public Vector2Int? Destination;

    /// <summary>
    /// The creature holding or wearing the object an object-targeted cast aims at (Grease on a held object or worn armor,
    /// PHB p.237). The spell targets the object, not this creature, so it is not <see cref="Target"/>.
    /// </summary>
    public CharacterController ObjectHolder;
}
