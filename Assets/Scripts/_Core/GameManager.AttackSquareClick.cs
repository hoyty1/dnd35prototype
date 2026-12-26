using System;
using System.Collections.Generic;
using DND35.AI.Valuation;
using UnityEngine;

/// <summary>What the player's click on a square attacks (<see cref="GameManager.PickAttackAt"/>).</summary>
internal readonly struct AttackPick
{
    /// <summary>The creature: one the character sees, or a foe it believes to be there. At a free <see cref="Square"/>, only the stand-in for the roll.</summary>
    public readonly CharacterController Target;

    /// <summary>The square clicked, where the character sees nobody: of a foe it believes to be there, or a free one.</summary>
    public readonly AttackSquare? Square;

    public bool IsNone => Target == null;

    public AttackPick(CharacterController target, AttackSquare? square = null)
    {
        Target = target;
        Square = square;
    }
}

/// <summary>
/// GameManager partial class: attacking a square with a click (batch 17 step 8b, docs/designs/fair_sight_batch17.md; DMG p.295,
/// p.302, PHB p.152; CMB-376, CMB-429, CMB-094). The Attack, Full Attack, Dual Wield, off-hand, natural-attack and Fighting
/// Defensively buttons all pick their target here. The highlight and the texts tell what the character knows and no more: a creature it
/// does not see is never marked where it stands, only where the character believes it to be.
/// </summary>
public partial class GameManager
{
    /// <summary>The square chosen for the rest of a full attack, with <see cref="_selectedRangedRetarget"/>, or null.</summary>
    private AttackSquare? _selectedRetargetSquare;

    /// <summary>What the last highlight told of the unseen (<see cref="ShowUnseenAttackSquares"/>) or that nobody is in sight; every attack button's prompt ends with it.</summary>
    private string _unseenAttackText = string.Empty;

    /// <summary>
    /// What a click of <paramref name="pc"/> on <paramref name="cell"/> attacks: a foe it sees there that <paramref name="inRange"/> accepts;
    /// else the unseen foe it believes to be there; else anybody else it sees; else the square itself, unless it is the character's
    /// own, or holds a creature it sees out of its reach or a wall it can strike. Whether the attack is legal is
    /// <see cref="ClickLegality(AttackSequenceRequest)"/>'s to say.
    /// </summary>
    internal static AttackPick PickAttackAt(CharacterController pc, SquareCell cell, Func<CharacterController, bool> inRange)
    {
        if (pc == null || cell == null)
            return default;
        CharacterController seen = cell.GetOccupantOtherThan(pc, o => IsLivingAndSeen(pc, o) && inRange(o));
        bool foe = seen != null && TeamUtility.IsEnemy(pc, seen);
        CharacterController believed = foe ? null : SquareAttackRules.BelievedIn(pc, cell.Coords);
        // Beside a friend it sees, only a foe it has just pinpointed (a grapple in one square) is worth the blow.
        if (believed != null && (seen == null || pc.HasPinpointed(believed)))
            return new AttackPick(believed, AttackSquare.OfBelievedFoe(cell.Coords));
        if (seen != null)
            return new AttackPick(seen);
        if (CreatureLineOfEffect.Space.Of(pc).Contains(cell.Coords) || WallOfIceAreaEffect.GetWallAtCell(cell.Coords) != null
            || cell.GetOccupantOtherThan(pc, o => IsLivingAndSeen(pc, o)) != null)
            return default;
        CharacterController standIn = SquareAttackRules.StandIn(pc);
        return standIn != null ? new AttackPick(standIn, AttackSquare.Free(cell.Coords)) : default;
    }

    private static bool IsLivingAndSeen(CharacterController pc, CharacterController o)
        => o != null && o.Stats != null && !o.Stats.IsDead && SightRules.Sees(pc, o);

    /// <summary>
    /// Whether a refused click chose nothing: a square beyond the weapon's reach or range, with no foe in mind there. Every other
    /// refusal names its reason and leaves the choice open.
    /// </summary>
    private static bool IsOutOfReach(AttackPick pick, Legality legality)
        => AttackSquare.IsFree(pick.Square) && !legality.Ok && (legality.Bar == LegalityBar.Reach || legality.Bar == LegalityBar.Range);

    /// <summary>
    /// Marks where <paramref name="pc"/> can strike at what it does not see with the attack <paramref name="intent"/> names: each square
    /// it can strike of the space where it believes a foe to be; and, when the dark blinds it, the squares among <paramref name="cells"/> it cannot choose (DMG p.302).
    /// </summary>
    /// <returns>What to add to the prompt; empty when there is nothing to tell.</returns>
    private string ShowUnseenAttackSquares(CharacterController pc, IEnumerable<SquareCell> cells, AttackIntent intent)
    {
        bool dark = false, believed = false;
        if (!SightRules.HasNoEyes(pc) && SightRules.IsBlindedByDarkness(pc))
            foreach (SquareCell cell in cells)
            {
                if (cell == null || _highlightedCells.Contains(cell) || CreatureLineOfEffect.Space.Of(pc).Contains(cell.Coords)
                    || !AttackLegality.IsSquareInReachOrRange(pc, cell.Coords, pc.ElevationFeet, DirectAttackKind.Weapon, intent)
                    || !SquareAttackRules.StrikesAtRandom(pc, cell.Coords, pc.ElevationFeet))
                    continue;
                cell.SetHighlight(HighlightType.BlindStrike);
                dark = true;
            }
        foreach (CharacterController c in GetAllCharacters())
        {
            foreach (Vector2Int square in BelievedSquares(pc, c, intent))
            {
                SquareCell cell = Grid.GetCell(square);
                if (cell == null || _highlightedCells.Contains(cell))
                    continue;
                cell.SetHighlight(HighlightType.BelievedFoe);
                believed = true;
            }
        }
        string text = believed ? " | Marked: where you believe an unseen foe to be" : string.Empty;
        if (dark)
            text += IsAttackModeRanged(pc, intent != null ? intent.Weapon : null, intent)
                ? " | Too dark to aim: any other click shoots in a random direction"
                : " | Too dark to aim: any other click strikes a random square in reach";
        return text;
    }

    /// <summary>
    /// Whether <paramref name="candidate"/> is a foe that <paramref name="pc"/> does not see and may attack with <paramref name="intent"/> where
    /// it believes it to be, at one square at least.
    /// </summary>
    private static bool IsBelievedTarget(CharacterController pc, CharacterController candidate, AttackIntent intent)
        => BelievedSquares(pc, candidate, intent).Count > 0;

    /// <summary>
    /// The squares that <paramref name="pc"/> may strike with <paramref name="intent"/> of the space where it believes the unseen foe
    /// <paramref name="candidate"/> to be, each judged by itself (DMG p.295): a big foe's may lie partly out of reach, or behind a wall.
    /// </summary>
    private static List<Vector2Int> BelievedSquares(CharacterController pc, CharacterController candidate, AttackIntent intent)
        => BelievedSquares(pc, candidate, square => ClickLegality(pc, candidate, intent, AttackSquare.OfBelievedFoe(square)).Ok);

    /// <summary>The same with any test of one square.</summary>
    private static List<Vector2Int> BelievedSquares(CharacterController pc, CharacterController candidate, Func<Vector2Int, bool> legal)
    {
        var squares = new List<Vector2Int>();
        if (candidate == null || candidate == pc || candidate.Stats == null || candidate.Stats.IsDead || !TeamUtility.IsEnemy(pc, candidate)
            || SightRules.Sees(pc, candidate) || !SquareAttackRules.KnowsAPlaceOf(pc, candidate)
            || !(SquareAttackRules.KnownSpaceOf(pc, candidate, false) is CreatureLineOfEffect.Space there))
            return squares;
        for (int x = there.Base.x; x < there.Base.x + there.Size; x++)
            for (int y = there.Base.y; y < there.Base.y + there.Size; y++)
            {
                var square = new Vector2Int(x, y);
                if (legal(square))
                    squares.Add(square);
            }
        return squares;
    }

    /// <summary>
    /// Where a click on <paramref name="cell"/> sends a ray, a thrown flame or a touch when <paramref name="pc"/> sees nobody to choose there
    /// (batch 17 step 9; SPL-329, PHB p.175-176): at the foe it believes to be there, else at the bare square, if it has cause to
    /// (<see cref="SpellAimRules.MayAimAtFreeSquare"/>) and sees nobody in it. Whether the aim is legal is SpellAimRules.Check's to say.
    /// </summary>
    internal AttackPick PickSpellSquareAt(CharacterController pc, SquareCell cell, SpellData spell)
    {
        if (pc == null || cell == null || !TakesSquares(spell))
            return default;
        CharacterController believed = SquareAttackRules.BelievedIn(pc, cell.Coords);
        if (believed != null)
            return new AttackPick(believed, AttackSquare.OfBelievedFoe(cell.Coords));
        if (CreatureLineOfEffect.Space.Of(pc).Contains(cell.Coords) || cell.GetOccupantOtherThan(pc, o => IsLivingAndSeen(pc, o)) != null
            || !TakesFreeSquares(spell) || !SpellAimRules.MayAimAtFreeSquare(pc, cell.Coords))
            return default;
        CharacterController standIn = SquareAttackRules.StandIn(pc);
        return standIn != null ? new AttackPick(standIn, AttackSquare.Free(cell.Coords)) : default;
    }

    /// <summary>
    /// Whether the pending <paramref name="spell"/> is a ray or a touch at another creature, a cure at an undead foe included (PHB p.215);
    /// Grease on armor is neither.
    /// </summary>
    private bool TakesSquares(SpellData spell)
        => SpellAimRules.GoesAtSquares(spell) && spell.TargetType != SpellTargetType.Self && spell.TargetType != SpellTargetType.Area
           && !IsPendingGreaseArmorCast() && !IsPendingGreaseObjectCast();

    /// <summary>Only a spell made to harm goes to a bare square: a cure is no way to feel about in the dark (a choice of the game's controls, no rule).</summary>
    private bool TakesFreeSquares(SpellData spell) => TakesSquares(spell) && spell.TargetType == SpellTargetType.SingleEnemy;

    /// <summary>
    /// <see cref="ShowUnseenAttackSquares"/> for a ray or a touch: marks the squares of the unseen foes' believed spaces that <paramref name="spell"/>
    /// can go to and, when the dark blinds the caster, those it cannot choose. True when there is such a square, or one the player may
    /// name for all the caster knows; <paramref name="text"/> is what the prompt adds.
    /// </summary>
    private bool ShowUnseenSpellSquares(CharacterController pc, SpellData spell, int range, List<SquareCell> cells, bool hasTarget, out string text)
    {
        text = string.Empty;
        if (!TakesSquares(spell))
            return false;
        bool believed = false, blind = false, free = TakesFreeSquares(spell);
        if (free && !SightRules.HasNoEyes(pc) && SightRules.IsBlindedByDarkness(pc))
            foreach (SquareCell cell in cells)
                if (cell != null && !_highlightedCells.Contains(cell) && !CreatureLineOfEffect.Space.Of(pc).Contains(cell.Coords)
                    && pc.GetMinimumDistanceToCell(cell.Coords, pc.ElevationFeet, chebyshev: false) <= range
                    && SquareAttackRules.StrikesAtRandom(pc, cell.Coords, pc.ElevationFeet))
                {
                    cell.SetHighlight(HighlightType.BlindStrike);
                    blind = true;
                }
        foreach (CharacterController c in GetAllCharacters())
            foreach (Vector2Int square in BelievedSquares(pc, c, at => SpellAimRules.Check(pc, c, AttackSquare.OfBelievedFoe(at), spell, range, out _).Ok))
            {
                SquareCell cell = Grid.GetCell(square);
                if (cell == null || _highlightedCells.Contains(cell))
                    continue;
                cell.SetHighlight(HighlightType.BelievedFoe);
                believed = true;
            }
        if (believed)
            text = " | Marked: where you believe an unseen foe to be";
        if (blind)
            text += spell.IsMeleeTouchSpell() ? " | Too dark to aim: any other click touches a random square in reach" : " | Too dark to aim: any other click casts in a random direction";
        else if (free && !believed && SquareAttackRules.SuspectsAnUnseenFoe(pc))
            text += " | Or name a square where you see nobody";
        return text.Length > 0 || (free && !hasTarget && cells.Exists(c => c != null && LightField.IsDarkFor(pc, c.Coords, pc.ElevationFeet, VerticalGeometry.FeetPerSquare)));
    }

    /// <summary>
    /// Where a click on <paramref name="cell"/> sends a maneuver when <paramref name="pc"/> sees nobody there (batch 17 step 9; CMB-447): at the
    /// foe it believes to be there, else at the bare square if it has cause to (<see cref="SpellAimRules.MayAimAtFreeSquare"/>). The
    /// maneuver core says whether it is legal.
    /// </summary>
    private AttackPick PickManeuverSquareAt(CharacterController pc, SquareCell cell, SpecialAttackType type)
    {
        if (pc == null || cell == null || !ManeuverAimRules.GoesAtSquares(type))
            return default;
        CharacterController believed = SquareAttackRules.BelievedIn(pc, cell.Coords);
        CharacterController at = believed ?? SquareAttackRules.StandIn(pc);
        AttackSquare square = believed != null ? AttackSquare.OfBelievedFoe(cell.Coords) : AttackSquare.Free(cell.Coords);
        if (at == null || (believed == null && (CreatureLineOfEffect.Space.Of(pc).Contains(cell.Coords)
                || cell.GetOccupantOtherThan(pc, o => IsLivingAndSeen(pc, o)) != null || !SpellAimRules.MayAimAtFreeSquare(pc, cell.Coords)
                || !AttackLegality.IsSquareInReachOrRange(pc, cell.Coords, pc.ElevationFeet, DirectAttackKind.Maneuver, PcManeuverIntent(pc, type)))))
            return default;
        return new AttackPick(at, square);
    }

    /// <summary>
    /// Marks the squares of the unseen foes' believed spaces that a <paramref name="type"/> maneuver can go to, and returns what the prompt
    /// adds; empty when the character has no cause to strike at what it does not see.
    /// </summary>
    private string ShowUnseenManeuverSquares(CharacterController pc, SpecialAttackType type)
    {
        if (!ManeuverAimRules.GoesAtSquares(type))
            return string.Empty;
        bool believed = false;
        foreach (CharacterController c in GetAllCharacters())
            foreach (Vector2Int square in BelievedSquares(pc, c, at => ManeuverAimRules.Check(
                new ManeuverRequest { Attacker = pc, Target = c, Type = type, Intent = PcManeuverIntent(pc, type), Square = AttackSquare.OfBelievedFoe(at) }, out _).Ok))
            {
                SquareCell cell = Grid.GetCell(square);
                if (cell == null || _highlightedCells.Contains(cell))
                    continue;
                cell.SetHighlight(HighlightType.BelievedFoe);
                _highlightedCells.Add(cell);
                believed = true;
            }
        return (believed ? " | Marked: where you believe an unseen foe to be" : string.Empty)
            + (SquareAttackRules.SuspectsAnUnseenFoe(pc) ? " | Or name a square in reach where you see nobody" : string.Empty);
    }

    /// <summary>The squares <paramref name="target"/> fills as far as <paramref name="pc"/> knows (<see cref="SquareAttackRules.KnownSpaceOf"/>).</summary>
    private List<SquareCell> KnownCellsOf(CharacterController pc, CharacterController target)
    {
        var cells = new List<SquareCell>();
        if (SquareAttackRules.KnownSpaceOf(pc, target) is CreatureLineOfEffect.Space there)
            for (int x = there.Base.x; x < there.Base.x + there.Size; x++)
                for (int y = there.Base.y; y < there.Base.y + there.Size; y++)
                    if (Grid.GetCell(x, y) is SquareCell cell)
                        cells.Add(cell);
        return cells;
    }

    /// <summary>How a prompt names a target: the creature <paramref name="pc"/> sees, else the square it goes for, the one <paramref name="chosen"/> or the nearest.</summary>
    internal static string KnownTargetText(CharacterController pc, CharacterController target, Vector2Int? chosen = null)
    {
        if (SightRules.Sees(pc, target) || !(SquareAttackRules.NoticedSpaceOf(pc, target) is CreatureLineOfEffect.Space there))
            return target.Stats.CharacterName;
        Vector2Int square = AttackAim.AtNearest(pc, there, chosen).Square;
        return $"the square ({square.x}, {square.y})";
    }

    /// <summary>What <paramref name="attacker"/> attacks, as the player is told: the creature it sees, else the square, never who is there.</summary>
    internal static string AttackedText(CharacterController attacker, CharacterController target, AttackAim aim)
        => aim == null ? target.Stats.CharacterName : aim.Random ? "blindly in the dark" : aim.Where;
}
