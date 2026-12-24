using System;
using System.Collections.Generic;
using System.Text;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// The one sight rule (SightRules.Look, batch 17 step 2) against the two tests it replaced, CharacterController's
/// CanVisuallyPerceive and GetMissChanceCore, kept here word for word (<see cref="Old"/>). Generated cases: every source of
/// concealment (every spell whose tracked effect has a miss chance, each cloud, darkness and Wall of Fire over the subject,
/// over half of it, between the two and on the viewer, the records and traits without a tracked effect), alone and in pairs,
/// for every kind of viewer and for no viewer, from five places (one of them aloft), Medium and Large, plain, outlined by
/// Faerie Fire or Glitterdust and dead; every condition on either side. Each case compares the sight test and the miss
/// chance against melee and ranged attacks, as it stands, as if outlined and without magical darkness.
/// <para><b>How a later step changes a golden row.</b> Never edit <see cref="Old"/> to silence a difference and never skip a
/// case. Add a <see cref="NamedChange"/> to <see cref="Changes"/>: its cause (step and issue or reading), the cases it covers
/// and the answer they get now. A case that differs from the old answer without one fails, and so does a change that no
/// case needs any more. The table in the log prints each row's answers now, and in its last column the causes that moved it.
/// <see cref="Old"/> holds its own copy of who sees the invisible, the record of invisibility, both outlines and Blink's miss
/// chance, and since step 4 of what the zones did (their miss chances by distance, the whole space inside, the attack
/// concealment of darkness and Wall of Fire). It still asks the live game for the rest: WardSaveLedger.IsHiddenFromUndead, GazeRules.StanceMissChance, HasCondition, IsIncorporeal,
/// the space and the distance, the equipped weapon, and the data these read (tracked effects, effect records, stat flags).
/// When a step changes or deletes one of those, move its old body into <see cref="Old"/> first, and then name the change:
/// otherwise both answers move together and the suite stays green.</para>
/// Play mode only: CharacterController.Init and the zones need Awake.
/// </summary>
public static class SightRulesGoldenTests
{
    private static int _passed;
    private static int _failed;
    private static int _compared;

    /// <summary>One corrected gap: the cases it moves, their new answer (from the answer before it), and its cause for the table.</summary>
    private sealed class NamedChange
    {
        public string Cause;
        public Func<Case, bool> Covers;
        public Func<Case, Answer, Answer> Becomes;
        /// <summary>A change of step 4's kind: it starts from <see cref="Case.Bare"/>, which the others move too.</summary>
        public bool IsByZones;
        public int Used;
    }

    /// <summary>
    /// The named changes since step 2, in the order the steps made them.
    /// </summary>
    private static readonly List<NamedChange> Changes = new List<NamedChange>
    {
        // Everyone else has total concealment from a creature that cannot see (PHB p.152, DMG p.300; CMB-078, SPL-312): its own
        // 50% was rolled apart by the attack core and the touch rule; now it is in the one sight rule, against every subject.
        new NamedChange
        {
            Cause = "step 3, R1 (a blinded viewer's own 50%)",
            Covers = c => c.Viewer == "blinded" || c.Viewer == "eyes shut" || c.Viewer == CombatConditionType.Blinded.ToString(),
            Becomes = (c, a) =>
            {
                a.Melee = Mathf.Max(a.Melee, 50);
                a.Ranged = Mathf.Max(a.Ranged, 50);
                a.OutlinedMelee = Mathf.Max(a.OutlinedMelee, 50);
                a.OutlinedRanged = Mathf.Max(a.OutlinedRanged, 50);
                a.LitMelee = Mathf.Max(a.LitMelee, 50);
                a.LitRanged = Mathf.Max(a.LitRanged, 50);
                return a;
            }
        },
        // A record of invisibility conceals like a tracked effect (PHB p.152, p.245): the members of an Invisibility Sphere
        // and Mislead have no tracked miss chance. As before, an outline or a viewer that sees the invisible takes it away.
        new NamedChange
        {
            Cause = "step 3 item 6, SPL-429 (a record of invisibility conceals)",
            Covers = c => c.Has("record of invisibility") && !c.Viewer.StartsWith("sees the invisible", StringComparison.Ordinal)
                && c.State != "Glitterdust" && c.State != "Faerie Fire" && c.State != "dead", // the dead one is still outlined
            Becomes = (c, a) =>
            {
                a.Melee = Mathf.Max(a.Melee, 50);
                a.Ranged = Mathf.Max(a.Ranged, 50);
                a.LitMelee = Mathf.Max(a.LitMelee, 50);
                a.LitRanged = Mathf.Max(a.LitRanged, 50);
                return a;
            }
        },
        // The zones are judged by the lines between the two spaces, not by the mark each leaves on a creature inside it. What
        // each does is the hand-written table ZoneAnswer; the rest is the answer without the zones (Case.Bare).
        ByZones("step 4, R6, CMB-281 (fog hides both ways, and what is behind it)", IsCloud),
        ByZones("step 4, R6 (sleet blocks all sight)", kind => kind == "sleet storm"),
        ByZones("step 4, DR3, CMB-374 (magical darkness by the subject's space or the lines)", IsDark),
        ByZones("step 4, R7, GRID-009 (a wall of fire hides what is behind it)", kind => kind == "wall of fire")
    };

    private static bool IsCloud(string kind) => kind == "obscuring mist" || kind == "fog cloud" || kind == "solid fog" || kind == "stinking cloud";
    private static bool IsDark(string kind) => kind.EndsWith("darkness", StringComparison.Ordinal);

    /// <summary>A change of step 4 for the cases whose first zone is of <paramref name="kind"/>; a second zone counts with it.</summary>
    private static NamedChange ByZones(string cause, Func<string, bool> kind) => new NamedChange
    {
        Cause = cause,
        IsByZones = true,
        Covers = c => c.Viewer != "anybody" && (ZoneOf(c.Source, out string k, out _) || ZoneOf(c.Second, out k, out _)) && kind(k),
        Becomes = (c, a) =>
        {
            a = c.Bare;
            foreach (string source in new[] { c.Source, c.Second })
            {
                if (!ZoneOf(source, out string k, out string layout))
                    continue;
                int melee = ZoneAnswer(k, layout, c, ranged: false), ranged = ZoneAnswer(k, layout, c, ranged: true);
                a.Sees &= melee < 50;
                a.Melee = Mathf.Max(a.Melee, melee);
                a.Ranged = Mathf.Max(a.Ranged, ranged);
                a.OutlinedMelee = Mathf.Max(a.OutlinedMelee, melee);
                a.OutlinedRanged = Mathf.Max(a.OutlinedRanged, ranged);
                if (IsDark(k))
                    continue;
                a.LitMelee = Mathf.Max(a.LitMelee, melee);
                a.LitRanged = Mathf.Max(a.LitRanged, ranged);
            }
            return a;
        }
    };

    /// <summary>The kind and the layout of a "zone ..." source ("fog cloud", "between"); false for any other.</summary>
    private static bool ZoneOf(string source, out string kind, out string layout)
    {
        kind = layout = string.Empty;
        if (source == null || !source.StartsWith("zone ", StringComparison.Ordinal))
            return false;
        int comma = source.IndexOf(", ", StringComparison.Ordinal);
        kind = comma < 0 ? source.Substring(5) : source.Substring(5, comma - 5);
        layout = comma < 0 ? "over" : source.Substring(comma + 2);
        return true;
    }

    /// <summary>
    /// The miss chance one zone gives by the readings R1, R6, R7, DR3 and DR4, written by hand for the bench's places (50: no
    /// line of sight). "Between" is a row one square thick just before the subject, which the adjacent viewer stands in and the
    /// one 20 ft up looks down past; "east half" lies behind a Medium subject and under half of a Large one. No line runs from a
    /// creature to itself, so no zone is in its way (before step 4 it read its own mark; nothing in the game asks).
    /// </summary>
    private static int ZoneAnswer(string kind, string layout, Case c, bool ranged)
    {
        if (c.Viewer == "itself")
            return 0;
        bool adjacent = c.Place == "adjacent", up = c.Place == "20 ft up", far = c.Place == "30 ft" || c.Place == "slantwise";
        int partly = !c.Large || (adjacent && !ranged) ? 0 : 20; // the half of a Large subject that shows is seen
        switch (layout)
        {
            case "over":
                return kind == "wall of fire" ? 0 : kind == "sleet storm" ? 50 : IsCloud(kind) && !adjacent ? 50 : 20;
            case "half of it in daylight":
                return c.Large ? partly : 20;
            case "east half":
                return kind == "wall of fire" ? 0 : partly;
            case "between":
                if (up)
                    return 0;
                if (adjacent) // the viewer's own square: nothing but sleet hides a neighbour from it
                    return kind == "sleet storm" ? 50 : 0;
                if (IsDark(kind))
                    return 20;
                // Straight through, the row is 5 ft of fog; slantwise it is more (DR4).
                return IsCloud(kind) && c.Place != "slantwise" ? 20 : 50;
            case "on a far viewer":
                return far && (IsCloud(kind) || kind == "sleet storm") ? 50 : 0;
            default:
                throw new ArgumentException("No hand-written answer for the layout " + layout);
        }
    }

    /// <summary>What one viewer gets of one subject.</summary>
    private struct Answer
    {
        public bool Sees;
        public int Melee, Ranged, OutlinedMelee, OutlinedRanged, LitMelee, LitRanged;

        public bool Same(Answer o) => Sees == o.Sees && Melee == o.Melee && Ranged == o.Ranged && OutlinedMelee == o.OutlinedMelee
            && OutlinedRanged == o.OutlinedRanged && LitMelee == o.LitMelee && LitRanged == o.LitRanged;

        public override string ToString() => $"sees {(Sees ? "yes" : "no")}, melee/ranged {Melee}/{Ranged}, if outlined {OutlinedMelee}/{OutlinedRanged}, without darkness {LitMelee}/{LitRanged}";
    }

    /// <summary>One comparison: what conceals the subject, who looks, from where, and the subject's size and state.</summary>
    private sealed class Case
    {
        public string Source, Second, Viewer, Place, State;
        public bool Large;
        /// <summary>The golden answer as if no zone were there, with the named changes before step 4.</summary>
        public Answer Bare;

        public bool Has(string source) => Source == source || Second == source;

        public override string ToString() => $"{Source}{(Second != null ? " + " + Second : "")} | {Viewer} | {Place} | {(Large ? "Large" : "Medium")} | {State}";
    }

    /// <summary>One source of concealment and how a subject gets it.</summary>
    private sealed class Source
    {
        public string Name;
        public Action<Bench, CharacterController> Give;
        public bool InPairs = true;
    }

    // ── The old methods ─────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// CharacterController's two tests as they stood at 3ef769e6, word for word but for the receiver's name, with the short
    /// tests of invisibility, outlines and Blink they called (the named exceptions that still ask the live game: see the
    /// suite's header).
    /// </summary>
    private static class Old
    {
        /// <summary>Without the zones for the answers of <see cref="Case.Bare"/>.</summary>
        private static bool _noZones;

        public static Answer WithoutZones(CharacterController viewer, CharacterController subject)
        {
            _noZones = true;
            try
            {
                return Of(viewer, subject);
            }
            finally
            {
                _noZones = false;
            }
        }

        private static bool Skips(ActiveSpellEffect effect) => _noZones && effect.SourceAreaEffect != null;

        // ── What the zones did (moved here by step 4 from PersistentAreaEffect, the clouds, DarknessAreaEffect and WallOfFireAreaEffect) ──

        private static bool InArea(PersistentAreaEffect zone, CharacterController c)
        {
            foreach (Vector2Int square in c.GetOccupiedSquares())
                if (zone.IsCellInArea(square, c))
                    return true;
            return false;
        }

        private static bool IsWholeSpaceInArea(PersistentAreaEffect zone, CharacterController c)
        {
            foreach (Vector2Int square in c.GetOccupiedSquares())
                if (!zone.IsCellInArea(square, c) || (zone is DarknessAreaEffect dark && LightAgainstDarkness.IsSuppressedAt(dark, square)))
                    return false;
            return true;
        }

        /// <summary>Obscuring Mist and Fog Cloud: 20% within 5 ft or for a part of the space, else 50%, for a target inside.</summary>
        private static int CloudMissChance(PersistentAreaEffect zone, CharacterController attacker, CharacterController target)
            => !InArea(zone, target) ? 0
                : attacker.GetMinimumDistanceToTarget(target, chebyshev: true) <= 1 || !IsWholeSpaceInArea(zone, target) ? 20 : 50;

        private static int DarknessMissChance(DarknessAreaEffect zone, CharacterController attacker, CharacterController target)
        {
            bool attackerInDarkness = zone.IsCellInArea(attacker.GridPosition, attacker) && !LightAgainstDarkness.IsSuppressedAt(zone, attacker.GridPosition);
            bool targetInDarkness = false;
            foreach (Vector2Int square in target.GetOccupiedSquares())
                targetInDarkness |= zone.IsCellInArea(square, target) && !LightAgainstDarkness.IsSuppressedAt(zone, square);
            bool crosses = !attackerInDarkness && !targetInDarkness
                && Crosses(attacker.GridPosition, target.GridPosition, cell => zone.AffectedCells.Contains(cell) && !LightAgainstDarkness.IsSuppressedAt(zone, cell));
            return attackerInDarkness || targetInDarkness || crosses ? 20 : 0;
        }

        private static int DarknessAttackMissChance(CharacterController attacker, CharacterController target)
            => DarknessAreaEffect.IsPositionInMagicalDarkness(attacker.GridPosition) || DarknessAreaEffect.IsPositionInMagicalDarkness(target.GridPosition)
                || Crosses(attacker.GridPosition, target.GridPosition, DarknessAreaEffect.IsPositionInMagicalDarkness) ? 20 : 0;

        private static int WallOfFireMissChance(CharacterController attacker, CharacterController target)
        {
            Vector2Int from = attacker.GridPosition, to = target.GridPosition;
            foreach (WallOfFireAreaEffect wall in AreaEffectManager.Instance.GetEffectsOfType<WallOfFireAreaEffect>())
                if (!wall.AffectedCells.Contains(from) && !wall.AffectedCells.Contains(to) && WindWallAreaEffect.LineSegmentCrossesAnyCellPublic(from, to, wall.AffectedCells))
                    return 20;
            return 0;
        }

        /// <summary>Whether a square of the straight line between the two anchors, the ends excluded, passes <paramref name="test"/>.</summary>
        private static bool Crosses(Vector2Int start, Vector2Int end, Func<Vector2Int, bool> test)
        {
            int x = start.x, y = start.y, dx = Mathf.Abs(end.x - x), dy = Mathf.Abs(end.y - y);
            int sx = x < end.x ? 1 : -1, sy = y < end.y ? 1 : -1, err = dx - dy;
            while (x != end.x || y != end.y)
            {
                if ((x != start.x || y != start.y) && test(new Vector2Int(x, y)))
                    return true;
                int e2 = err << 1;
                if (e2 > -dy)
                {
                    err -= dy;
                    x += sx;
                }
                if (e2 < dx)
                {
                    err += dx;
                    y += sy;
                }
            }
            return false;
        }

        public static Answer Of(CharacterController viewer, CharacterController subject) => new Answer
        {
            Sees = viewer != null && CanVisuallyPerceive(viewer, subject),
            Melee = GetMissChanceCore(subject, viewer, false, IsOutlinedByFaerieFire(subject)),
            Ranged = GetMissChanceCore(subject, viewer, true, IsOutlinedByFaerieFire(subject)),
            OutlinedMelee = GetMissChanceCore(subject, viewer, false, true),
            OutlinedRanged = GetMissChanceCore(subject, viewer, true, true),
            LitMelee = GetMissChanceCore(subject, viewer, false, IsOutlinedByFaerieFire(subject), false),
            LitRanged = GetMissChanceCore(subject, viewer, true, IsOutlinedByFaerieFire(subject), false)
        };

        private static bool CanVisuallyPerceive(CharacterController viewer, CharacterController target)
        {
            if (target == null || target.Stats == null || target.Stats.IsDead)
                return false;
            if (target == viewer)
                return true;
            if (viewer.HasCondition(CombatConditionType.Blinded))
                return false;
            if (WardSaveLedger.IsHiddenFromUndead(viewer, target))
                return false;

            bool invisibilityPierced = CanSeeInvisible(viewer) || IsOutlinedByGlitterdust(target) || IsOutlinedByFaerieFire(target);
            if (HasInvisibilityRecord(target) && !invisibilityPierced)
                return false;

            StatusEffectManager statusEffectManager = target.StatusEffectManager;
            if (statusEffectManager == null || statusEffectManager.ActiveEffects == null)
                return true;

            for (int i = 0; i < statusEffectManager.ActiveEffects.Count; i++)
            {
                ActiveSpellEffect effect = statusEffectManager.ActiveEffects[i];
                if (effect == null || effect.MissChance <= 0 || Skips(effect))
                    continue;
                if (IsBlink(effect) || effect.MissChanceAgainstRangedOnly)
                    continue;
                if (effect.Spell != null && string.Equals(effect.Spell.SpellId, SpellNames.DISPLACEMENT, StringComparison.Ordinal))
                    continue;

                bool isInvisibility = IsInvisibility(effect)
                    || (effect.Spell != null && string.Equals(effect.Spell.SpellId, SpellNames.INVISIBILITY_SPHERE, StringComparison.Ordinal));
                if (isInvisibility)
                {
                    if (!invisibilityPierced)
                        return false;
                    continue;
                }

                if (effect.IsTotalConcealment)
                    return false;
                if (EvaluateEffect(target, effect, viewer, false) >= 50)
                    return false;
            }

            return true;
        }

        private static int GetMissChanceCore(CharacterController self, CharacterController attacker, bool incomingIsRangedAttack, bool outlinedByFaerieFire,
            bool includeMagicalDarkness = true)
        {
            int bestMissChance = 0;

            StatusEffectManager statusEffectManager = self.StatusEffectManager;
            if (statusEffectManager != null && statusEffectManager.ActiveEffects != null)
            {
                for (int i = 0; i < statusEffectManager.ActiveEffects.Count; i++)
                {
                    ActiveSpellEffect effect = statusEffectManager.ActiveEffects[i];
                    if (effect == null || effect.MissChance <= 0 || Skips(effect))
                        continue;

                    if (!includeMagicalDarkness
                        && (effect.SourceAreaEffect is DarknessAreaEffect
                            || (effect.Spell != null
                                && (string.Equals(effect.Spell.SpellId, SpellNames.DARKNESS, StringComparison.Ordinal)
                                    || string.Equals(effect.Spell.SpellId, SpellNames.DEEPER_DARKNESS, StringComparison.Ordinal)))))
                        continue;

                    if (IsInvisibility(effect)
                        && ((attacker != null && CanSeeInvisible(attacker)) || IsOutlinedByGlitterdust(self) || outlinedByFaerieFire))
                        continue;

                    if (outlinedByFaerieFire && FaerieFireNegates(effect))
                        continue;

                    int normalized = EvaluateEffect(self, effect, attacker, incomingIsRangedAttack);
                    if (normalized > bestMissChance)
                        bestMissChance = normalized;
                }
            }

            if (incomingIsRangedAttack && self.Stats != null && self.Stats.EntropicShieldActive)
                bestMissChance = Mathf.Max(bestMissChance, 20);
            if (attacker != null && includeMagicalDarkness && !_noZones)
                bestMissChance = Mathf.Max(bestMissChance, DarknessAttackMissChance(attacker, self));
            if (attacker != null && !_noZones)
                bestMissChance = Mathf.Max(bestMissChance, WallOfFireMissChance(attacker, self));
            if (self.IsIncorporeal)
                bestMissChance = Mathf.Max(bestMissChance, 50);
            if (self.Stats != null && self.Stats.DisplacementMissChance > 0 && !outlinedByFaerieFire)
                bestMissChance = Mathf.Max(bestMissChance, self.Stats.DisplacementMissChance);
            if (attacker != null && WardSaveLedger.IsHiddenFromUndead(attacker, self))
                bestMissChance = Mathf.Max(bestMissChance, 50);
            if (attacker != null)
                bestMissChance = Mathf.Max(bestMissChance, GazeRules.StanceMissChance(attacker, self));

            return bestMissChance;
        }

        private static int EvaluateEffect(CharacterController self, ActiveSpellEffect effect, CharacterController attacker, bool incomingIsRangedAttack)
        {
            if (effect == null)
                return 0;

            if (IsBlink(effect))
            {
                if (attacker != null)
                    return BlinkMissChance(self, attacker);
                return Mathf.Clamp(effect.MissChance, 0, 100);
            }

            if (attacker != null && attacker.HasCondition(CombatConditionType.Blinded))
                return 0;
            if (effect.MissChanceAgainstRangedOnly && !incomingIsRangedAttack)
                return 0;
            if (effect.MissChanceAgainstMeleeOnly && incomingIsRangedAttack)
                return 0;

            if (attacker != null && !incomingIsRangedAttack && effect.SourceAreaEffect != null
                && self.GetCurrentSpaceSquares() > 1
                && attacker.GetMinimumDistanceToTarget(self, chebyshev: true) <= 1
                && !IsWholeSpaceInArea(effect.SourceAreaEffect, self))
                return 0;

            if (attacker != null)
            {
                if (effect.SourceAreaEffect is ObscuringMistAreaEffect mist)
                    return Mathf.Clamp(CloudMissChance(mist, attacker, self), 0, 100);
                if (effect.SourceAreaEffect is FogCloudAreaEffect fog)
                    return Mathf.Clamp(CloudMissChance(fog, attacker, self), 0, 100);
                if (effect.SourceAreaEffect is DarknessAreaEffect darkness)
                    return Mathf.Clamp(DarknessMissChance(darkness, attacker, self), 0, 100);
            }

            return Mathf.Clamp(effect.MissChance, 0, 100);
        }

        private static int BlinkMissChance(CharacterController self, CharacterController attacker)
        {
            StatusEffectManager effects = self.StatusEffectManager;
            if (effects == null || !effects.HasEffect(SpellNames.BLINK) || effects.GetRemainingRounds(SpellNames.BLINK) <= 0)
                return 0;
            bool canSeeInvisible = CanSeeInvisible(attacker);
            bool canStrikeEthereal = HasGhostTouchWeapon(attacker);
            if (canSeeInvisible && canStrikeEthereal)
                return 0;
            return canSeeInvisible || canStrikeEthereal ? 20 : 50;
        }

        private static bool HasGhostTouchWeapon(CharacterController c)
        {
            if (c.Stats == null)
                return false;
            ItemData weapon = c.GetEquippedWeapon();
            return weapon != null && weapon.VisualTags != null && weapon.VisualTags.Contains("ghost_touch");
        }

        private static bool CanSeeInvisible(CharacterController c)
            => c.ActiveSeeInvisibilityEffect != null && c.ActiveSeeInvisibilityEffect.CanSeeInvisible;

        private static bool HasInvisibilityRecord(CharacterController c)
            => c.ActiveInvisibilityEffect != null && c.ActiveInvisibilityEffect.IsInvisible;

        private static bool IsOutlinedByGlitterdust(CharacterController c)
            => c.ActiveGlitterdustEffect != null && c.ActiveGlitterdustEffect.OutlinedByDust && c.ActiveGlitterdustEffect.DurationRemainingRounds > 0;

        private static bool IsOutlinedByFaerieFire(CharacterController c)
        {
            StatusEffectManager effects = c.StatusEffectManager;
            return effects != null && effects.HasEffect(SpellNames.FAERIE_FIRE) && effects.GetRemainingRounds(SpellNames.FAERIE_FIRE) != 0;
        }

        private static bool IsInvisibility(ActiveSpellEffect effect)
        {
            if (effect == null || effect.Spell == null)
                return false;
            string spellId = effect.Spell.SpellId;
            return string.Equals(spellId, SpellNames.INVISIBILITY, StringComparison.Ordinal)
                   || string.Equals(spellId, SpellNames.INVISIBILITY_SPHERE, StringComparison.Ordinal)
                   || string.Equals(spellId, "greater_invisibility", StringComparison.Ordinal)
                   || string.Equals(spellId, "improved_invisibility", StringComparison.Ordinal);
        }

        private static bool IsBlink(ActiveSpellEffect effect)
            => effect != null && effect.Spell != null && string.Equals(effect.Spell.SpellId, SpellNames.BLINK, StringComparison.Ordinal);

        private static bool FaerieFireNegates(ActiveSpellEffect effect)
        {
            if (effect == null || effect.Spell == null)
                return false;
            if (IsInvisibility(effect))
                return true;
            string id = effect.Spell.SpellId;
            return string.Equals(id, SpellNames.BLUR, StringComparison.Ordinal)
                   || string.Equals(id, SpellNames.DISPLACEMENT, StringComparison.Ordinal);
        }
    }

    /// <summary>The live answer, through the public questions the game asks.</summary>
    private static Answer New(CharacterController viewer, CharacterController subject) => new Answer
    {
        Sees = viewer != null && viewer.CanVisuallyPerceive(subject),
        Melee = subject.GetMissChance(viewer, false),
        Ranged = subject.GetMissChance(viewer, true),
        OutlinedMelee = subject.GetMissChanceIfOutlined(viewer, false),
        OutlinedRanged = subject.GetMissChanceIfOutlined(viewer, true),
        LitMelee = subject.GetMissChanceWithoutMagicalDarkness(viewer, false),
        LitRanged = subject.GetMissChanceWithoutMagicalDarkness(viewer, true)
    };

    // ── The bench ───────────────────────────────────────────────────────────────────────────────────

    private static readonly Vector2Int Spot = new Vector2Int(10, 10);

    /// <summary>Where the viewer stands, seen from the subject's lower-left square, and how high.</summary>
    private struct Place
    {
        public string Name;
        public Vector2Int Offset;
        public int Feet;
    }

    private static readonly Place[] Places =
    {
        new Place { Name = "adjacent", Offset = new Vector2Int(-1, 0) },
        new Place { Name = "10 ft", Offset = new Vector2Int(-2, 0) },
        new Place { Name = "30 ft", Offset = new Vector2Int(-6, 0) },
        new Place { Name = "slantwise", Offset = new Vector2Int(-5, -3) },
        new Place { Name = "20 ft up", Offset = new Vector2Int(-1, 0), Feet = 20 }
    };

    private sealed class Viewer
    {
        public string Name;
        public CharacterController Body; // null: anybody, or the subject itself
        public bool IsSubject;
    }

    /// <summary>The viewers, one creature of each kind, and what the current case put on the board.</summary>
    private sealed class Bench
    {
        public readonly List<Viewer> Viewers = new List<Viewer>();
        private readonly List<CharacterController> _bodies = new List<CharacterController>();
        private readonly List<PersistentAreaEffect> _zones = new List<PersistentAreaEffect>();

        public void Create()
        {
            Viewers.Add(new Viewer { Name = "anybody" });
            Viewers.Add(new Viewer { Name = "itself", IsSubject = true });
            Add("plain", c => { });
            Add("blinded", c => c.ApplyCondition(CombatConditionType.Blinded, 100, "SightRulesGoldenTests"));
            Add("sees the invisible", c => c.ApplySeeInvisibilityEffect(100, c));
            Add("strikes the ethereal", GiveGhostTouch);
            Add("sees the invisible, strikes the ethereal", c => { c.ApplySeeInvisibilityEffect(100, c); GiveGhostTouch(c); });
            Add("eyes averted", c => GazeRules.SetStance(c, GazeStance.Averted, GameManager.Instance));
            Add("eyes shut", c => GazeRules.SetStance(c, GazeStance.Shut, GameManager.Instance));
            Add("undead", c => c.Stats.CreatureType = "Undead");
            Add("mindless undead", c => { c.Stats.CreatureType = "Undead"; c.Stats.IsMindless = true; });
        }

        private void Add(string name, Action<CharacterController> make)
        {
            CharacterController c = TestHelpers.CreateWarrior("Sight_" + name, 3);
            make(c);
            _bodies.Add(c);
            Viewers.Add(new Viewer { Name = name, Body = c });
        }

        private static void GiveGhostTouch(CharacterController c)
        {
            TestHelpers.Arm(c);
            c.GetEquippedWeapon().VisualTags.Add("ghost_touch");
        }

        public CharacterController Of(string viewer) => Viewers.Find(v => v.Name == viewer).Body;

        public void MoveTo(Place place)
        {
            foreach (CharacterController c in _bodies)
            {
                c.GridPosition = Spot + place.Offset;
                if (c.ElevationFeet != place.Feet)
                    c.SetElevation(place.Feet, "is placed");
            }
        }

        /// <summary>A zone of type <typeparamref name="T"/> over <paramref name="cells"/> (from the subject's square); the subject enters it as in play.</summary>
        public void Zone<T>(CharacterController subject, params Vector2Int[] cells) where T : PersistentAreaEffect
        {
            T zone = new GameObject("SightRulesGoldenTests_" + typeof(T).Name).AddComponent<T>();
            _zones.Add(zone);
            zone.CasterLevel = 5;
            foreach (Vector2Int cell in cells)
                zone.AffectedCells.Add(Spot + cell);
            AreaEffectManager.Instance.RegisterAreaEffect(zone);
            DarknessAreaEffect.InvalidateVisionCache();
            if (subject != null)
                zone.NotifyCreatureStep(subject);
        }

        public void ClearZones()
        {
            foreach (PersistentAreaEffect zone in _zones)
            {
                if (zone == null)
                    continue;
                AreaEffectManager.Instance.UnregisterAreaEffect(zone);
                UnityEngine.Object.DestroyImmediate(zone.gameObject);
            }
            _zones.Clear();
            DarknessAreaEffect.InvalidateVisionCache();
        }

        public void Dispose()
        {
            ClearZones();
            TestHelpers.DestroyCharacters(_bodies.ToArray());
        }
    }

    // ── The sources ─────────────────────────────────────────────────────────────────────────────────

    private static readonly Vector2Int[] Over = { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) };
    private static readonly Vector2Int[] EastHalf = { new Vector2Int(1, 0), new Vector2Int(1, 1) };
    private static readonly Vector2Int[] Between = { new Vector2Int(-1, -2), new Vector2Int(-1, -1), new Vector2Int(-1, 0), new Vector2Int(-1, 1), new Vector2Int(-1, 2) };
    private static readonly Vector2Int[] FarViewer = { new Vector2Int(-6, 0), new Vector2Int(-5, -3) };

    private static List<Source> BuildSources()
    {
        var sources = new List<Source> { new Source { Name = "nothing", Give = (b, c) => { }, InPairs = false } };

        foreach (SpellData spell in ConcealingSpells())
        {
            SpellData s = spell;
            sources.Add(new Source { Name = "spell " + s.SpellId, Give = (b, c) => c.StatusEffectManager.AddEffect(s.Clone(), "Test", 5) });
        }

        sources.Add(new Source { Name = "effect improved_invisibility", Give = (b, c) => AddRaw(c, "improved_invisibility", 50, total: true) });
        sources.Add(new Source { Name = "effect total 100%", Give = (b, c) => AddRaw(c, "sight_golden_total", 100, total: true), InPairs = false });
        sources.Add(new Source { Name = "effect total 20%", Give = (b, c) => AddRaw(c, "sight_golden_total_20", 20, total: true), InPairs = false });
        sources.Add(new Source { Name = "effect 50%, not total", Give = (b, c) => AddRaw(c, "sight_golden_50", 50) });
        sources.Add(new Source { Name = "effect 50% against melee", Give = (b, c) => AddRaw(c, "sight_golden_melee", 50).MissChanceAgainstMeleeOnly = true });

        sources.Add(new Source { Name = "record of invisibility", Give = (b, c) => c.ApplyInvisibilityEffect(100, c) });
        sources.Add(new Source { Name = "incorporeal", Give = (b, c) => c.ConfigureIncorporeal(true) });
        sources.Add(new Source { Name = "minor cloak of displacement", Give = (b, c) => c.Stats.DisplacementMissChance = 20 });
        sources.Add(new Source { Name = "major cloak of displacement", Give = (b, c) => c.Stats.DisplacementMissChance = 50 });
        sources.Add(new Source { Name = "Entropic Shield's flag", Give = (b, c) => c.Stats.EntropicShieldActive = true });
        sources.Add(new Source { Name = "Hide from Undead", Give = (b, c) => c.Stats.HideFromUndeadActive = true });
        sources.Add(new Source { Name = "gazer", Give = (b, c) => c.ConfigureAuraAbility(NPCDatabase.Get("basilisk").AuraAbility) });

        AddZone<ObscuringMistAreaEffect>(sources, "obscuring mist");
        AddZone<FogCloudAreaEffect>(sources, "fog cloud");
        AddZone<SolidFogAreaEffect>(sources, "solid fog");
        AddZone<StinkingCloudAreaEffect>(sources, "stinking cloud");
        AddZone<SleetStormAreaEffect>(sources, "sleet storm");
        AddZone<DarknessAreaEffect>(sources, "darkness");
        AddZone<DeeperDarknessAreaEffect>(sources, "deeper darkness");
        AddZone<WallOfFireAreaEffect>(sources, "wall of fire");
        sources.Add(new Source { Name = "zone darkness, half of it in daylight", Give = (b, c) => { b.Zone<DaylightAreaEffect>(null, EastHalf); b.Zone<DarknessAreaEffect>(c, Over); }, InPairs = false });
        return sources;
    }

    private static void AddZone<T>(List<Source> sources, string name) where T : PersistentAreaEffect
    {
        sources.Add(new Source { Name = "zone " + name, Give = (b, c) => b.Zone<T>(c, Over) });
        sources.Add(new Source { Name = "zone " + name + ", east half", Give = (b, c) => b.Zone<T>(c, EastHalf), InPairs = false });
        sources.Add(new Source { Name = "zone " + name + ", between", Give = (b, c) => b.Zone<T>(c, Between), InPairs = false });
        sources.Add(new Source { Name = "zone " + name + ", on a far viewer", Give = (b, c) => b.Zone<T>(c, FarViewer), InPairs = false });
    }

    private static ActiveSpellEffect AddRaw(CharacterController c, string id, int missChance, bool total = false)
    {
        var effect = new ActiveSpellEffect
        {
            Spell = new SpellData { SpellId = id, Name = id },
            RemainingRounds = 100,
            IsApplied = true,
            MissChance = missChance,
            IsTotalConcealment = total
        };
        c.StatusEffectManager.ActiveEffects.Add(effect);
        return effect;
    }

    /// <summary>Every spell in the database whose tracked effect carries a miss chance (StatusEffectManager.AddEffect).</summary>
    private static List<SpellData> ConcealingSpells()
    {
        var found = new List<SpellData>();
        CharacterController c = Subject("SightSpells", false);
        try
        {
            foreach (SpellData spell in SpellDatabase.GetAllSpells())
            {
                ActiveSpellEffect effect = c.StatusEffectManager.AddEffect(spell.Clone(), "Test", 5);
                if (effect != null && effect.MissChance > 0)
                    found.Add(spell);
                if (effect != null)
                    c.StatusEffectManager.RemoveEffect(effect);
            }
        }
        finally
        {
            TestHelpers.DestroyCharacters(c);
        }
        foreach (string id in new[] { SpellNames.BLUR, SpellNames.DISPLACEMENT, SpellNames.BLINK, SpellNames.INVISIBILITY, SpellNames.GREATER_INVISIBILITY,
            SpellNames.INVISIBILITY_SPHERE, SpellNames.OBSCURING_MIST, SpellNames.FOG_CLOUD, SpellNames.DARKNESS, SpellNames.ENTROPIC_SHIELD })
            Assert(found.Exists(s => s.SpellId == id), "The generated sources hold the spell " + id);
        return found;
    }

    private static CharacterController Subject(string name, bool large)
    {
        CharacterController c = TestHelpers.CreateWarrior(name, 3);
        if (c.StatusEffectManager == null)
            c.gameObject.AddComponent<StatusEffectManager>();
        c.StatusEffectManager.Init(c.Stats);
        if (large)
            c.Stats.CurrentSizeCategory = SizeCategory.Large;
        c.GridPosition = Spot;
        return c;
    }

    // ── The tests ───────────────────────────────────────────────────────────────────────────────────

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        _compared = 0;
        foreach (NamedChange change in Changes)
            change.Used = 0;
        Debug.Log("====== SIGHT RULES GOLDEN TESTS (batch 17 step 2) ======");

        TestHelpers.EnsureCoreDatabasesInitialized();
        NPCDatabase.Init();
        var bench = new Bench();
        try
        {
            bench.Create();
            List<Source> sources = BuildSources();
            TestEverySource(bench, sources);
            TestPairs(bench, sources);
            TestEveryCondition(bench);
            TestCauses(bench);
            TestMissChanceParts(bench);
            TestTrueStrikeTable(bench);
        }
        finally
        {
            bench.Dispose();
        }
        foreach (NamedChange change in Changes)
            Assert(change.Used > 0, "The named change still moves a case: " + change.Cause);

        Debug.Log($"====== Sight Rules Golden Results: {_passed} passed, {_failed} failed ({_compared} cases compared) ======");
    }

    private static void Assert(bool condition, string testName, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  PASS: {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  FAIL: {testName} {detail}");
        }
    }

    /// <summary>Compares one case. Returns null when the answer is the golden one, else what differs; adds the causes that moved it.</summary>
    private static string Compare(Case c, CharacterController viewer, CharacterController subject, List<string> causes, out Answer now)
    {
        _compared++;
        Answer want = Old.Of(viewer, subject);
        c.Bare = Old.WithoutZones(viewer, subject);
        foreach (NamedChange change in Changes)
        {
            if (!change.Covers(c))
                continue;
            if (!change.IsByZones)
                c.Bare = change.Becomes(c, c.Bare);
            Answer moved = change.Becomes(c, want);
            if (moved.Same(want))
                continue;
            want = moved;
            change.Used++;
            if (!causes.Contains(change.Cause))
                causes.Add(change.Cause);
        }
        now = New(viewer, subject);
        if (!now.Same(want))
            return $"[{c}] golden: {want}; now: {now}";
        // The game asks for one half of a look at a time (SightRules.Sees, SightRules.Concealment): the whole look agrees.
        SightLook look = SightRules.Look(viewer, subject);
        int concealment = SightRules.Concealment(subject, new SightQuery { Viewer = viewer, Outlined = subject.IsOutlinedByFaerieFire });
        return (viewer == null || look.Sees == now.Sees) && look.Concealment == concealment && concealment <= now.Melee
            ? null
            : $"[{c}] Look: sees {look.Sees}, concealment {look.Concealment}; its halves: {now.Sees}, {concealment}; melee miss chance {now.Melee}";
    }

    /// <summary>Every source alone: every viewer, place and size, the subject plain, outlined and dead. Prints the golden table.</summary>
    private static void TestEverySource(Bench bench, List<Source> sources)
    {
        Debug.Log("  Golden table. One row for each source and viewer, a plain Medium subject. Per place (" + string.Join(", ", Array.ConvertAll(Places, p => p.Name))
            + "): seen (Y or n, - for nobody) and the miss chance against melee/ranged. Last column: the causes that changed the row or its other cases since step 2.");
        foreach (Source source in sources)
        {
            var rows = new Dictionary<string, StringBuilder>();
            var causes = new Dictionary<string, List<string>>();
            var wrong = new List<string>();
            foreach (Viewer v in bench.Viewers)
            {
                rows[v.Name] = new StringBuilder($"  | {source.Name} | {v.Name} |");
                causes[v.Name] = new List<string>();
            }
            foreach (bool large in new[] { false, true })
            {
                CharacterController subject = Subject("SightSubject", large);
                try
                {
                    source.Give(bench, subject);
                    foreach (string state in new[] { "plain", "Glitterdust", "Faerie Fire", "dead" })
                    {
                        PutInState(subject, state);
                        foreach (Place place in Places)
                        {
                            bench.MoveTo(place);
                            foreach (Viewer v in bench.Viewers)
                            {
                                var c = new Case { Source = source.Name, Viewer = v.Name, Place = place.Name, State = state, Large = large };
                                string difference = Compare(c, v.IsSubject ? subject : v.Body, subject, causes[v.Name], out Answer now);
                                if (difference != null)
                                    wrong.Add(difference);
                                if (state == "plain" && !large)
                                    rows[v.Name].Append($" {(v.Body == null && !v.IsSubject ? "-" : now.Sees ? "Y" : "n")} {now.Melee}/{now.Ranged} |");
                            }
                        }
                    }
                }
                finally
                {
                    bench.ClearZones();
                    TestHelpers.DestroyCharacters(subject);
                }
            }
            var table = new StringBuilder();
            foreach (Viewer v in bench.Viewers)
                table.Append(rows[v.Name]).Append(' ').Append(causes[v.Name].Count > 0 ? string.Join("; ", causes[v.Name]) : "unchanged").AppendLine(" |");
            Debug.Log(table.ToString());
            Assert(wrong.Count == 0, "Golden: " + source.Name, Describe(wrong));
        }
    }

    /// <summary>The states in order on one subject: Glitterdust goes before Faerie Fire comes; the dead one is still outlined.</summary>
    private static void PutInState(CharacterController subject, string state)
    {
        switch (state)
        {
            case "Glitterdust":
                subject.ApplyGlitterdustEffect(100, subject, false);
                break;
            case "Faerie Fire":
                subject.ClearGlitterdustEffect();
                subject.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.FAERIE_FIRE).Clone(), "Test", 5);
                break;
            case "dead":
                subject.Stats.CurrentHP = -10;
                break;
        }
    }

    /// <summary>Two sources at once (concealment does not add up, PHB p.152), adjacent and at 30 ft, plain and outlined.</summary>
    private static void TestPairs(Bench bench, List<Source> sources)
    {
        List<Source> pool = sources.FindAll(s => s.InPairs);
        var none = new List<string>();
        foreach (Source first in pool)
        {
            var wrong = new List<string>();
            int pairs = 0;
            for (int j = pool.IndexOf(first) + 1; j < pool.Count; j++)
            {
                Source second = pool[j];
                CharacterController subject = Subject("SightPair", false);
                pairs++;
                try
                {
                    first.Give(bench, subject);
                    second.Give(bench, subject);
                    foreach (string state in new[] { "plain", "Faerie Fire" })
                    {
                        PutInState(subject, state);
                        foreach (Place place in new[] { Places[0], Places[2] })
                        {
                            bench.MoveTo(place);
                            foreach (Viewer v in bench.Viewers)
                            {
                                var c = new Case { Source = first.Name, Second = second.Name, Viewer = v.Name, Place = place.Name, State = state };
                                string difference = Compare(c, v.IsSubject ? subject : v.Body, subject, none, out _);
                                if (difference != null)
                                    wrong.Add(difference);
                            }
                        }
                    }
                }
                finally
                {
                    bench.ClearZones();
                    TestHelpers.DestroyCharacters(subject);
                }
            }
            if (pairs > 0)
                Assert(wrong.Count == 0, $"Golden: {first.Name} with each of {pairs} other sources", Describe(wrong));
        }
    }

    /// <summary>Every condition, on the viewer and on the subject, with a few sources and none.</summary>
    private static void TestEveryCondition(Bench bench)
    {
        var sources = new List<Source>
        {
            new Source { Name = "nothing", Give = (b, c) => { } },
            new Source { Name = "spell " + SpellNames.INVISIBILITY, Give = (b, c) => c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.INVISIBILITY).Clone(), "Test", 5) },
            new Source { Name = "spell " + SpellNames.BLINK, Give = (b, c) => c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.BLINK).Clone(), "Test", 5) },
            new Source { Name = "zone fog cloud", Give = (b, c) => b.Zone<FogCloudAreaEffect>(c, Over) }
        };
        var none = new List<string>();
        var wrong = new List<string>();
        int conditions = 0;
        Place place = Places[2];
        foreach (CombatConditionType type in Enum.GetValues(typeof(CombatConditionType)))
        {
            if (type == CombatConditionType.None)
                continue;
            conditions++;
            foreach (Source source in sources)
            {
                CharacterController subject = Subject("SightCondition", false);
                CharacterController viewer = Subject("SightConditionViewer", false);
                try
                {
                    viewer.GridPosition = Spot + place.Offset;
                    source.Give(bench, subject);
                    viewer.ApplyCondition(type, 10, "SightRulesGoldenTests");
                    string difference = Compare(new Case { Source = source.Name, Viewer = type.ToString(), Place = place.Name, State = "plain" }, viewer, subject, none, out _);
                    if (difference != null)
                        wrong.Add(difference);
                    subject.ApplyCondition(type, 10, "SightRulesGoldenTests");
                    difference = Compare(new Case { Source = source.Name, Viewer = type.ToString(), Place = place.Name, State = type.ToString() }, viewer, subject, none, out _);
                    if (difference != null)
                        wrong.Add(difference);
                    bench.MoveTo(place);
                    difference = Compare(new Case { Source = source.Name, Viewer = "plain", Place = place.Name, State = type.ToString() }, bench.Of("plain"), subject, none, out _);
                    if (difference != null)
                        wrong.Add(difference);
                }
                finally
                {
                    bench.ClearZones();
                    TestHelpers.DestroyCharacters(subject, viewer);
                }
            }
        }
        Assert(conditions > 0 && wrong.Count == 0, $"Golden: each of {conditions} conditions on the viewer, on the subject and on both", Describe(wrong));
    }

    /// <summary>What Look says besides the two old answers: the cause, and sight apart from concealment.</summary>
    private static void TestCauses(Bench bench)
    {
        CheckLook(bench, "nothing", null, "plain", true, 0, SightCause.None);
        CheckLook(bench, "Blur", c => AddSpell(c, SpellNames.BLUR), "plain", true, 20, SightCause.Blur);
        CheckLook(bench, "Displacement (seen, and no visual concealment)", c => AddSpell(c, SpellNames.DISPLACEMENT), "plain", true, 0, SightCause.None);
        CheckLook(bench, "Blink (seen, and no visual concealment)", c => AddSpell(c, SpellNames.BLINK), "plain", true, 0, SightCause.None);
        CheckLook(bench, "an incorporeal body (seen, and no visual concealment)", c => c.ConfigureIncorporeal(true), "plain", true, 0, SightCause.None);
        CheckLook(bench, "Invisibility", c => AddSpell(c, SpellNames.INVISIBILITY), "plain", false, 50, SightCause.Invisible);
        CheckLook(bench, "Invisibility and See Invisibility", c => AddSpell(c, SpellNames.INVISIBILITY), "sees the invisible", true, 0, SightCause.None);
        CheckLook(bench, "a record of invisibility alone", c => c.ApplyInvisibilityEffect(100, c), "plain", false, 50, SightCause.Invisible);
        CheckLook(bench, "Mislead", c => AddSpell(c, SpellNames.MISLEAD), "plain", false, 50, SightCause.Invisible);
        CheckLook(bench, "Mislead and See Invisibility", c => AddSpell(c, SpellNames.MISLEAD), "sees the invisible", true, 0, SightCause.None);
        CheckLook(bench, "Invisibility in an Invisibility Purge", c =>
        {
            AddSpell(c, SpellNames.INVISIBILITY);
            AddSpell(c, SpellNames.INVISIBILITY_PURGE); // on the subject itself: the purge reveals its own caster (PHB p.245)
            EffectService.RegisterEmanation(InvisibilityPurgeEffect.Create(c, SpellDatabase.GetSpell(SpellNames.INVISIBILITY_PURGE), 50, 5));
        }, "plain", true, 0, SightCause.None);
        CheckLook(bench, "a blinded viewer: everyone has total concealment from it", null, "blinded", false, 50, SightCause.Blinded);
        CheckLook(bench, "Hide from Undead", c => c.Stats.HideFromUndeadActive = true, "mindless undead", false, 50, SightCause.Warded);
        CheckLook(bench, "a gazer and averted eyes", c => c.ConfigureAuraAbility(NPCDatabase.Get("basilisk").AuraAbility), "eyes averted", true, 20, SightCause.Averted);
        CheckLook(bench, "a fog cloud at 30 ft", c => bench.Zone<FogCloudAreaEffect>(c, Over), "plain", false, 50, SightCause.Obscured);
        CheckLook(bench, "darkness", c => bench.Zone<DarknessAreaEffect>(c, Over), "plain", true, 20, SightCause.MagicalDarkness);
        CheckLook(bench, "a wall of fire between", c => bench.Zone<WallOfFireAreaEffect>(c, Between), "plain", false, 50, SightCause.Opaque);
        CheckLook(bench, "a fog cloud 5 ft thick between", c => bench.Zone<FogCloudAreaEffect>(c, Between), "plain", true, 20, SightCause.Obscured);
        CheckLook(bench, "sleet between", c => bench.Zone<SleetStormAreaEffect>(c, Between), "plain", false, 50, SightCause.Obscured);
        CheckLook(bench, "darkness between", c => bench.Zone<DarknessAreaEffect>(c, Between), "plain", true, 20, SightCause.MagicalDarkness);
        CheckLook(bench, "a dead subject", c => c.Stats.CurrentHP = -10, "plain", false, 0, SightCause.NotInPlay);

        SightLook nobody = SightRules.Look(bench.Of("plain"), null);
        Assert(!nobody.Sees && nobody.Concealment == 0 && nobody.Cause == SightCause.NotInPlay && !bench.Of("plain").CanVisuallyPerceive(null), "Look at no creature: not in play");
    }

    /// <summary>
    /// The two halves of a miss chance, one case for each line of the plan's R1 table: what comes from being hidden or blurred
    /// (Improved Precise Shot and True Strike read it) and what does not. Displacement and the cloaks are concealment for
    /// everything but the choice of a target (PHB p.223, DMG p.253); Blink is 50% or, for an attacker that sees the invisible,
    /// 20%, neither of them concealment, but against one that only strikes the ethereal it is 20% "for concealment" (PHB p.206).
    /// </summary>
    private static void TestMissChanceParts(Bench bench)
    {
        CheckParts(bench, "Blur", c => AddSpell(c, SpellNames.BLUR), "plain", false, 20, 0);
        CheckParts(bench, "Displacement", c => AddSpell(c, SpellNames.DISPLACEMENT), "plain", false, 50, 0);
        CheckParts(bench, "a major cloak of displacement", c => c.Stats.DisplacementMissChance = 50, "plain", false, 50, 0);
        CheckParts(bench, "Blink", c => AddSpell(c, SpellNames.BLINK), "plain", false, 0, 50);
        CheckParts(bench, "Blink, the attacker sees the invisible", c => AddSpell(c, SpellNames.BLINK), "sees the invisible", false, 0, 20);
        CheckParts(bench, "Blink, the attacker strikes the ethereal", c => AddSpell(c, SpellNames.BLINK), "strikes the ethereal", false, 20, 0);
        CheckParts(bench, "Blink, the attacker does both", c => AddSpell(c, SpellNames.BLINK), "sees the invisible, strikes the ethereal", false, 0, 0);
        CheckParts(bench, "Entropic Shield against a ranged attack", c => c.Stats.EntropicShieldActive = true, "plain", true, 0, 20);
        CheckParts(bench, "Entropic Shield against a melee attack", c => c.Stats.EntropicShieldActive = true, "plain", false, 0, 0);
        CheckParts(bench, "an incorporeal body", c => c.ConfigureIncorporeal(true), "plain", false, 0, 50);
        CheckParts(bench, "a blinded attacker", null, "blinded", true, 50, 0);
        CheckParts(bench, "a blinded attacker and Entropic Shield", c => c.Stats.EntropicShieldActive = true, "blinded", true, 50, 20);

        // A spell whose own 50% against a blinking target was rolled (PHB p.206) leaves Blink out of its touch roll.
        CharacterController subject = Subject("SightBlinkOnce", false);
        try
        {
            AddSpell(subject, SpellNames.BLINK);
            CharacterController plain = bench.Of("plain");
            Assert(subject.GetMissChance(plain, true, blinkAlreadyRolled: true) == 0 && subject.GetMissChance(plain, true, blinkAlreadyRolled: false) == 50,
                "Blink is left out of the roll that follows its own, and only of that one");
            AddSpell(subject, SpellNames.BLUR);
            Assert(subject.GetMissChance(plain, true, blinkAlreadyRolled: true) == 20, "Another concealment stays in it");
        }
        finally
        {
            TestHelpers.DestroyCharacters(subject);
        }
    }

    private static void CheckParts(Bench bench, string label, Action<CharacterController> give, string viewer, bool ranged, int concealment, int other)
    {
        CharacterController subject = Subject("SightParts", false);
        try
        {
            give?.Invoke(subject);
            bench.MoveTo(Places[2]);
            CharacterController v = bench.Of(viewer);
            int c = subject.GetConcealmentMissChance(v, ranged), o = subject.GetNonConcealmentMissChance(v, ranged);
            Assert(c == concealment && o == other && subject.GetMissChance(v, ranged) == Mathf.Max(concealment, other),
                "Miss chance parts: " + label, $"concealment {c}, other {o}, together {subject.GetMissChance(v, ranged)}");
        }
        finally
        {
            TestHelpers.DestroyCharacters(subject);
        }
    }

    /// <summary>
    /// True Strike on a real weapon attack whose d% shows 1 (PHB p.296; R1, DR40, CMB-337): it takes away the miss chance of a
    /// concealed target and of the attacker's own blindness, not one that is no concealment.
    /// </summary>
    private static void TestTrueStrikeTable(Bench bench)
    {
        CheckTrueStrike("Displacement", c => AddSpell(c, SpellNames.DISPLACEMENT), null, missesWithout: true, missesWith: false);
        CheckTrueStrike("a major cloak of displacement", c => c.Stats.DisplacementMissChance = 50, null, true, false);
        CheckTrueStrike("Blink", c => AddSpell(c, SpellNames.BLINK), null, true, true);
        CheckTrueStrike("Blink, the attacker sees the invisible", c => AddSpell(c, SpellNames.BLINK), c => c.ApplySeeInvisibilityEffect(100, c), true, true);
        CheckTrueStrike("Blink, the attacker strikes the ethereal", c => AddSpell(c, SpellNames.BLINK), c => c.GetEquippedWeapon().VisualTags.Add("ghost_touch"), true, false);
        CheckTrueStrike("Blink, the attacker does both", c => AddSpell(c, SpellNames.BLINK),
            c => { c.ApplySeeInvisibilityEffect(100, c); c.GetEquippedWeapon().VisualTags.Add("ghost_touch"); }, false, false);
        CheckTrueStrike("a blinded attacker", null, c => c.ApplyCondition(CombatConditionType.Blinded, 10, "Test"), true, false);
        CheckTrueStrike("an incorporeal target", MakeIncorporeal, MagicWeapon, true, true);
        CheckTrueStrike("Entropic Shield, a ranged attack", c => AddSpell(c, SpellNames.ENTROPIC_SHIELD), Bow, true, true);
        CheckTrueStrike("Entropic Shield, a melee attack", c => AddSpell(c, SpellNames.ENTROPIC_SHIELD), null, false, false);
        // Both kinds at once: the spell takes away the blindness's 50% and leaves the body's (the attack core rolls the part left).
        CheckTrueStrike("a blinded attacker against an incorporeal target", MakeIncorporeal,
            c => { MagicWeapon(c); c.ApplyCondition(CombatConditionType.Blinded, 10, "Test"); }, true, true);
    }

    private static void MakeIncorporeal(CharacterController c) => c.ConfigureIncorporeal(true);

    private static void MagicWeapon(CharacterController c) => c.GetEquippedWeapon().EnhancementBonus = 1; // a nonmagical weapon cannot harm an incorporeal body

    private static void Bow(CharacterController c)
    {
        global::Inventory inv = c.InventoryComp.CharacterInventory;
        inv.RightHandSlot = ItemDatabase.CloneItem(ItemID.WeaponLongbow);
        inv.RecalculateStats();
    }

    private static void CheckTrueStrike(string label, Action<CharacterController> give, Action<CharacterController> attackerHas, bool missesWithout, bool missesWith)
    {
        Func<int, string, int, int> saved = ScenarioHooks.RollFilter;
        try
        {
            ScenarioHooks.RollFilter = (sides, ctx, natural) => sides == 20 ? 18 : sides == 100 ? 1 : natural;
            foreach (bool trueStrike in new[] { false, true })
            {
                CharacterController subject = Subject("SightStruck", false);
                CharacterController attacker = TestHelpers.CreateWarrior("SightStriker", 10);
                try
                {
                    give?.Invoke(subject);
                    TestHelpers.Arm(attacker);
                    attacker.GridPosition = Spot + Places[0].Offset;
                    attackerHas?.Invoke(attacker);
                    if (trueStrike)
                        attacker.gameObject.AddComponent<TrueStrikeEffect>().Initialize(attacker, null, 1);
                    RangeInfo range = attacker.IsEquippedWeaponRanged() ? new RangeInfo { IsMelee = false, IsInRange = true, SquareDistance = 1, DistanceFeet = 5 } : null;
                    CombatResult r = attacker.Attack(subject, false, 0, null, range);
                    bool want = trueStrike ? missesWith : missesWithout;
                    Assert(r != null && r.MissedDueToConcealment == want && r.Hit == !want,
                        $"{(trueStrike ? "With" : "Without")} True Strike, d% 1: {label} {(want ? "makes the attack miss" : "does not")}",
                        r == null ? "no result" : $"hit {r.Hit}, missed by concealment {r.MissedDueToConcealment}, {r.ConcealmentMissChance}% {r.ConcealmentDescription}");
                }
                finally
                {
                    TestHelpers.DestroyCharacters(subject, attacker);
                }
            }
        }
        finally
        {
            ScenarioHooks.RollFilter = saved;
        }
    }

    private static void AddSpell(CharacterController c, string id) => c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(id).Clone(), "Test", 5);

    private static void CheckLook(Bench bench, string label, Action<CharacterController> give, string viewer, bool sees, int concealment, SightCause cause)
    {
        CharacterController subject = Subject("SightLook", false);
        try
        {
            give?.Invoke(subject);
            bench.MoveTo(Places[2]);
            SightLook look = SightRules.Look(bench.Of(viewer), subject);
            Assert(look.Sees == sees && look.Concealment == concealment && look.Cause == cause && (look.Why.Length > 0) == (cause != SightCause.None),
                "Look: " + label, $"sees {look.Sees}, concealment {look.Concealment}, cause {look.Cause}, why '{look.Why}'");
        }
        finally
        {
            EffectService.UnregisterEmanation(subject);
            bench.ClearZones();
            TestHelpers.DestroyCharacters(subject);
        }
    }

    private static string Describe(List<string> wrong)
        => wrong.Count == 0 ? "" : wrong.Count + " cases differ without a named change, the first: " + string.Join(" ;; ", wrong.GetRange(0, Mathf.Min(3, wrong.Count)));
}
}
