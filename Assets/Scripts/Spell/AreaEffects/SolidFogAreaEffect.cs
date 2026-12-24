using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Solid Fog (PHB 3.5e p.281): Conjuration (Creation).
/// Level: Sor/Wiz 4. Components: V, S, M (dried peas + powdered animal hoof).
/// Range: Medium (100 ft. + 10 ft./level).
/// Effect: Fog spreads in 20-ft. radius, 20 ft. high.
/// Duration: 1 min./level.
/// Saving Throw: None. Spell Resistance: No.
///
/// This spell functions like Fog Cloud, but in addition to obscuring sight,
/// the solid fog is so thick that any creature attempting to move through it
/// progresses at a speed of 5 feet, regardless of its normal speed, and it
/// takes a -2 penalty on all melee attack and damage rolls. The vapors
/// prevent effective ranged weapon attacks (except for magic rays and the
/// like). A creature or object that falls into solid fog is slowed, so that
/// each 10 feet of vapor that it passes through reduces falling damage by
/// 1d6. A creature cannot take a 5-foot step while in solid fog.
/// Only a severe wind (31+ mph) disperses it, in 1 round.
///
/// Implementation notes:
///   - Hides as Fog Cloud does (20% within 5 ft, no sight beyond; SightZones)
///   - 5 ft of progress a move, whatever the speed: each square costs a whole move (MoveCost), and a creature too slow for
///     the rest of the way has the 5-foot full-round move; no 5-foot step (MovementTerrain.FogStepRefusal)
///   - -2 melee attack, -2 melee damage penalties
///   - Stops ranged and thrown weapon attacks, not magic rays (StopsRangedWeapons, asked by AttackLegality)
///   - 1d6 less falling damage for each 10 ft of fog fallen through (FeetFallenThrough, asked by FallingRules)
///   - Freedom of Movement lifts the slowing and the melee penalties, not the rest (PHB p.233)
///   - Dispersible by severe wind only (WindStrength.Severe)
/// </summary>
public class SolidFogAreaEffect : PersistentAreaEffect
{
    // ═══════════════════════════════════════════════════════════════
    // CONSTANTS
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Penalty to melee attack rolls for creatures inside solid fog.</summary>
    public const int MeleeAttackPenalty = -2;

    /// <summary>Penalty to melee damage rolls for creatures inside solid fog.</summary>
    public const int MeleeDamagePenalty = -2;

    private const string ConcealmentSpellId = "solid_fog_concealment";

    // ═══════════════════════════════════════════════════════════════
    // GRID HIGHLIGHT
    // ═══════════════════════════════════════════════════════════════

    protected override Color GridHighlightColor => AreaEffectColors.SolidFog;
    protected override bool UseGridHighlighting => true;
    public override SightEffect SightEffect => SightEffect.Cloud;

    // ═══════════════════════════════════════════════════════════════
    // LIFECYCLE
    // ═══════════════════════════════════════════════════════════════

    protected override void Awake()
    {
        base.Awake();

        EffectName = "Solid Fog";
        SpellId = SpellNames.SOLID_FOG;
        Shape = AreaShape.Circle;
        Radius = 4f; // 20-ft radius (4 squares × 5 ft)

        // Replace opaque area mesh with per-cell shading.
        ShowVisual = false;

        // Only a severe wind (31+ mph) disperses Solid Fog, not a moderate or strong one like regular fog (PHB p.281)
        DispersibleByWind = true;
        RequiredWindStrength = WindStrength.Severe;
    }

    protected override void OnAreaCreated()
    {
        LogEffect("Solid fog fills a 20-ft radius spread, 20 ft. high.");
        LogEffect("  • Into the fog, out of it and through it: 20% miss chance within 5 ft, no sight (50% miss chance) farther.");
        LogEffect("  • A creature progresses 5 ft with each move inside the fog, whatever its speed, and takes no 5-foot step.");
        LogEffect("  • -2 penalty to melee attack and damage rolls.");
        LogEffect("  • Ranged weapon attacks into it, out of it and through it fail (magic rays still work).");
        LogEffect("  • Dispersed only by severe wind (31+ mph).");
    }

    private void Update()
    {
        // Keep occupancy/concealment state synchronized while creatures move mid-round.
        UpdateCharacterTracking();

        // Defensive re-apply in case grid initializes slightly after the area object.
        if (!IsGridHighlightApplied)
            ApplyGridHighlight();
    }

    public override void OnRoundStart()
    {
        base.OnRoundStart();
        if (!IsGridHighlightApplied)
            ApplyGridHighlight();
    }

    // ═══════════════════════════════════════════════════════════════
    // CREATURE ENTER / EXIT / ROUND START
    // ═══════════════════════════════════════════════════════════════

    protected override void OnCreatureEntersArea(CharacterController character, bool isInitial)
    {
        if (character == null || character.Stats == null || character.Stats.IsDead)
            return;

        string timing = isInitial ? "is within" : "enters";
        LogEffect($"{character.Stats.CharacterName} {timing} the solid fog.");
        ApplyConcealment(character);
    }

    protected override void OnCreatureInAreaAtRoundStart(CharacterController character)
    {
        if (character == null || character.Stats == null || character.Stats.IsDead)
            return;

        ApplyConcealment(character);
    }

    protected override void OnCreatureExitsArea(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return;

        RemoveConcealment(character);
        LogEffect($"{character.Stats.CharacterName} leaves the solid fog and loses concealment from it.");
    }

    protected override void OnAreaExpires()
    {
        foreach (CharacterController character in CharactersInArea)
        {
            if (character != null)
                RemoveConcealment(character);
        }

        RemoveGridHighlight();
        LogEffect("Solid Fog dissipates.");
    }

    // ═══════════════════════════════════════════════════════════════
    // STATIC HELPERS — for combat and movement systems
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Check if a creature is in any active Solid Fog area effect.
    /// Used by combat/movement systems to apply penalties.
    /// </summary>
    public static bool IsCreatureInAnySolidFog(CharacterController creature)
    {
        if (creature == null || !AreaEffectManager.HasInstance)
            return false;

        var fogs = AreaEffectManager.Instance.GetEffectsOfType<SolidFogAreaEffect>();
        for (int i = 0; i < fogs.Count; i++)
        {
            if (fogs[i] != null && fogs[i].IsCharacterInArea(creature))
                return true;
        }
        return false;
    }

    /// <summary>
    /// The melee attack roll penalty of a creature in solid fog: -2, but none with Freedom of Movement, which lets its subject
    /// attack normally despite the fog (PHB p.233; MovementTerrain.IgnoresMagicalImpediment, DR29 of batch 17).
    /// </summary>
    public static int GetMeleeAttackPenaltyFor(CharacterController creature)
        => Hinders(creature) ? MeleeAttackPenalty : 0;

    /// <summary>
    /// The melee damage roll penalty of a creature in solid fog, as <see cref="GetMeleeAttackPenaltyFor"/>.
    /// </summary>
    public static int GetMeleeDamagePenaltyFor(CharacterController creature)
        => Hinders(creature) ? MeleeDamagePenalty : 0;

    private static bool Hinders(CharacterController creature)
        => IsCreatureInAnySolidFog(creature) && !MovementTerrain.IgnoresMagicalImpediment(creature);

    /// <summary>
    /// Whether <paramref name="cell"/> lies in any active Solid Fog, at any height.
    /// </summary>
    public static bool IsCellInAnySolidFog(Vector2Int cell)
    {
        if (!AreaEffectManager.HasInstance)
            return false;

        var fogs = AreaEffectManager.Instance.GetEffectsOfType<SolidFogAreaEffect>();
        for (int i = 0; i < fogs.Count; i++)
        {
            if (fogs[i] != null && fogs[i].IsCellInArea(cell))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Whether the vapors stop every ranged or thrown weapon attack from one space at another (PHB p.281; SPL-469): no line
    /// between them (CreatureLineOfEffect's) stays out of the fogs. A line that starts or ends in a fogged square of either
    /// creature is in the fog, so a creature wholly in one neither shoots nor is shot, its neighbour too (delegated RAW reading
    /// 2026-12-24, docs/systems/RULES_COVERAGE.md 4.1). Rays and other spells do not ask it (AttackLegality does, for weapons).
    /// </summary>
    internal static bool StopsRangedWeapons(CreatureLineOfEffect.Space from, CreatureLineOfEffect.Space to)
    {
        List<SightZones.Area> fogs = null;
        IReadOnlyList<PersistentAreaEffect> zones = AreaEffectManager.ZonesInPlay;
        for (int i = 0; i < zones.Count; i++)
            if (zones[i] is SolidFogAreaEffect fog && fog.AffectedCells != null && fog.AffectedCells.Count > 0)
                (fogs ??= new List<SightZones.Area>()).Add(new SightZones.Area(fog.AffectedCells, fog.VerticalExtent, fog.EffectName));
        if (fogs == null)
            return false;
        var test = new VaporTest { From = from, To = to, Fogs = fogs, Ground = from.OnGround && to.OnGround };
        return !CreatureLineOfEffect.AnyClearLine(from, to, ref test);
    }

    /// <summary>The path of a missile: clear when it meets no square of a solid fog at its height.</summary>
    private struct VaporTest : CreatureLineOfEffect.ILineTest
    {
        public CreatureLineOfEffect.Space From, To;
        public List<SightZones.Area> Fogs;
        public bool Ground;

        public bool IsClear(in CreatureLineOfEffect.Line line)
        {
            for (int i = 0; i < Fogs.Count; i++)
                if (Fogs[i].Holds(line.PSquare, From) || Fogs[i].Holds(line.QSquare, To))
                    return false;
            int minX = Mathf.FloorToInt(Mathf.Min(line.P.x, line.Q.x)), maxX = Mathf.FloorToInt(Mathf.Max(line.P.x, line.Q.x));
            int minY = Mathf.FloorToInt(Mathf.Min(line.P.y, line.Q.y)), maxY = Mathf.FloorToInt(Mathf.Max(line.P.y, line.Q.y));
            for (int i = 0; i < Fogs.Count; i++)
                foreach (Vector2Int c in Fogs[i].Cells)
                    if (c.x >= minX && c.x <= maxX && c.y >= minY && c.y <= maxY && !From.Contains(c) && !To.Contains(c)
                        && CreatureLineOfEffect.TouchesSquare(line.P, line.Q, c, out float t0, out float t1)
                        && Fogs[i].Reaches(c, Mathf.Lerp(line.PFeet, line.QFeet, t0), Mathf.Lerp(line.PFeet, line.QFeet, t1), Ground))
                        return false;
            return true;
        }
    }

    /// <summary>
    /// The feet of solid fog that <paramref name="creature"/> passes through when it falls where it stands from
    /// <paramref name="fromFeet"/> to <paramref name="toFeet"/>: the 5-ft. layers in which any square of its space is in a fog.
    /// </summary>
    public static int FeetFallenThrough(CharacterController creature, int fromFeet, int toFeet)
    {
        if (creature == null)
            return 0;
        IReadOnlyList<PersistentAreaEffect> zones = AreaEffectManager.ZonesInPlay;
        List<Vector2Int> squares = null;
        int feet = 0;
        for (int layer = toFeet; layer < fromFeet; layer += VerticalGeometry.FeetPerSquare)
        {
            bool inFog = false;
            for (int i = 0; i < zones.Count && !inFog; i++)
            {
                if (!(zones[i] is SolidFogAreaEffect fog))
                    continue;
                squares ??= creature.GetOccupiedSquares();
                for (int s = 0; s < squares.Count && !inFog; s++)
                    inFog = fog.IsCellInArea(squares[s], layer, VerticalGeometry.FeetPerSquare);
            }
            if (inFog)
                feet += VerticalGeometry.FeetPerSquare;
        }
        return feet;
    }

    // ═══════════════════════════════════════════════════════════════
    // CONCEALMENT HELPER
    // ═══════════════════════════════════════════════════════════════

    private void ApplyConcealment(CharacterController character)
    {
        StatusEffectManager statusMgr = character.StatusEffectManager;
        if (statusMgr == null)
            statusMgr = character.gameObject.AddComponent<StatusEffectManager>();

        statusMgr.Init(character.Stats);

        for (int i = 0; i < statusMgr.ActiveEffects.Count; i++)
        {
            ActiveSpellEffect existing = statusMgr.ActiveEffects[i];
            if (existing != null && existing.Spell != null && existing.Spell.SpellId == ConcealmentSpellId)
            {
                // Kept up while inside and renewed at the round boundary, so it ticks there (CMB-006).
                TurnDurations.SustainAtRoundBoundary(existing, 1);
                existing.MissChance = 20;
                existing.IsTotalConcealment = false;
                existing.ConcealmentSource = "Solid Fog";
                existing.SourceAreaEffect = this;
                return;
            }
        }

        var effect = new ActiveSpellEffect
        {
            Spell = new SpellData { SpellId = ConcealmentSpellId, Name = "Solid Fog" },
            CasterName = Caster != null && Caster.Stats != null ? Caster.Stats.CharacterName : "Unknown",
            CasterLevel = Mathf.Max(1, CasterLevel),
            RemainingRounds = 1,
            DurationType = DurationType.Rounds,
            AffectedCharacterName = character.Stats.CharacterName,
            BonusTypeLegacy = "Concealment",
            BonusTypeEnum = BonusType.Concealment,
            IsApplied = true,
            MissChance = 20,
            IsTotalConcealment = false,
            ConcealmentSource = "Solid Fog",
            SourceAreaEffect = this
        };

        TurnDurations.SustainAtRoundBoundary(effect, 1);
        statusMgr.ActiveEffects.Add(effect);
        LogEffect($"{character.Stats.CharacterName} is shrouded by solid fog (20% at 5 ft, 50% beyond 5 ft).");
    }

    private void RemoveConcealment(CharacterController character)
    {
        if (character == null)
            return;

        // Do not remove concealment if the character still stands inside another active solid fog area.
        var fogAreas = AreaEffectManager.Instance.GetEffectsOfType<SolidFogAreaEffect>();
        for (int i = 0; i < fogAreas.Count; i++)
        {
            SolidFogAreaEffect other = fogAreas[i];
            if (other == null || other == this)
                continue;

            if (other.IsCharacterInArea(character))
                return;
        }

        // Also check if creature is inside a regular Fog Cloud (same concealment spell ID would differ,
        // so we only remove OUR concealment effect).
        StatusEffectManager statusMgr = character.StatusEffectManager;
        if (statusMgr == null || statusMgr.ActiveEffects == null || statusMgr.ActiveEffects.Count == 0)
            return;

        for (int i = statusMgr.ActiveEffects.Count - 1; i >= 0; i--)
        {
            ActiveSpellEffect effect = statusMgr.ActiveEffects[i];
            if (effect != null && effect.Spell != null && effect.Spell.SpellId == ConcealmentSpellId)
                statusMgr.RemoveEffect(effect);
        }
    }
}
