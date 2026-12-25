using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

namespace DND35.AI.Valuation
{
    /// <summary>
    /// The AI's worth of a spell that changes concealment (batch 16 step 8b, docs/designs/mm_specials_batch16.md), in
    /// expected hit points over <see cref="SpellValue.HorizonRounds"/> like the rest of <see cref="SpellValue"/>:
    /// <list type="bullet">
    /// <item>Faerie Fire (<see cref="OutlineValue"/>): for each creature the burst would outline, the expected round damage
    /// its likeliest attacker (the nearest creature opposed to it) gains when the outline takes away the concealment the
    /// outline negates (CharacterController.GetMissChanceIfOutlined), times the chance the spell beats its spell
    /// resistance; a foe's counts for the caster, an ally's against it. 0 when the outline negates nothing.</item>
    /// <item>Darkness, Deeper Darkness and Daylight (<see cref="ZoneValue"/>): for every creature in the fight and its
    /// likeliest target (the nearest creature opposed to it), the change in its expected round damage when the zone
    /// starts or stops concealing the target from it (the rule's own test, SightZones.Conceals, on the dark squares with the
    /// zone added to those in play, LightAgainstDarkness.DarkAreas; an attacker that sees in magical darkness is not
    /// hindered; the 20% miss chance of PHB p.216 against the creature's other concealment); the foes' lost damage
    /// counts for the caster and its own side's against it. Daylight is worth the enemy darkness it suppresses.</item>
    /// </list>
    /// A Blind-Fight attacker in melee rolls a concealment miss twice (PHB p.89; MissChanceRoll), so its miss share is the
    /// square, where the feat helps (BlindFightRules.Helps). Every creature's square is the one the
    /// caster believes it in (TargetNumbers.BelievedSquareOf: true when seen or an ally, else the caster's last-known
    /// square); a creature the caster has never located takes no part (batch 16 step 8b review). Reads of other creatures
    /// go through <see cref="TargetNumbers"/> (the omniscience lint, OmniscienceLintTests). An estimate for choosing, never
    /// a rule.
    /// </summary>
    public static class ConcealmentValue
    {
        /// <summary>The miss chance of a magical darkness square (Darkness and Deeper Darkness, PHB p.216-217).</summary>
        public const int DarknessMissChance = 20;

        /// <summary>A spell valued as a zone of light or magical darkness: Darkness, Deeper Darkness, Daylight.</summary>
        public static bool ValuesZone(SpellData spell)
            => spell != null && (spell.SpellId == SpellNames.DARKNESS || spell.SpellId == SpellNames.DEEPER_DARKNESS
                                 || spell.SpellId == SpellNames.DAYLIGHT);

        /// <summary>A spell valued as an outline that strips concealment: Faerie Fire.</summary>
        public static bool ValuesOutline(SpellData spell) => spell != null && spell.SpellId == SpellNames.FAERIE_FIRE;

        /// <summary>Whether the zone spell is a light (Daylight), not a darkness.</summary>
        public static bool IsLight(SpellData spell) => spell != null && spell.SpellId == SpellNames.DAYLIGHT;

        /// <summary>
        /// The share of hits a <paramref name="missChance"/>% concealment roll takes away; squared when the attacker rerolls
        /// a concealment miss (Blind-Fight in melee, PHB p.89).
        /// </summary>
        public static float MissShare(int missChance, bool rerolls)
        {
            float m = Mathf.Clamp01(missChance / 100f);
            return rerolls ? m * m : m;
        }

        /// <summary>
        /// The worth of outlining <paramref name="outlined"/> (the creatures the caster believes the burst takes in) with
        /// Faerie Fire for <paramref name="rounds"/> rounds (see the class summary).
        /// </summary>
        public static float OutlineValue(SpellData spell, CharacterController caster, IList<CharacterController> outlined,
            IList<CharacterController> all, int rounds, out string reason)
        {
            reason = null;
            if (spell == null || caster == null || outlined == null || all == null)
                return 0f;
            float value = 0f;
            int negated = 0;
            for (int i = 0; i < outlined.Count; i++)
            {
                CharacterController c = outlined[i];
                if (!TargetNumbers.Alive(caster, c))
                    continue;
                CharacterController attacker = NearestOpposed(c, all, caster);
                if (attacker == null)
                    continue;
                bool melee = AttacksInMelee(attacker, c, caster);
                bool rerolls = melee && TargetNumbers.RerollsConcealment(caster, attacker, c);
                int now = TargetNumbers.MissChanceAgainst(caster, attacker, c, !melee);
                int outlinedMiss = TargetNumbers.MissChanceIfOutlinedAgainst(caster, attacker, c, !melee);
                if (outlinedMiss >= now)
                    continue;
                negated++;
                float gain = AttackValue.ExpectedRoundDamage(attacker, TargetNumbers.ArmorClassOf(caster, c), c, caster)
                             * (MissShare(now, rerolls) - MissShare(outlinedMiss, rerolls))
                             * SpellValue.SpellResistanceShare(spell, caster, c);
                if (c == caster || TeamUtility.IsAlly(caster, c))
                    value -= gain;
                else if (TeamUtility.IsEnemy(caster, c))
                    value += gain;
            }
            value *= Mathf.Max(1, rounds);
            reason = negated == 0
                ? "the outline negates no concealment"
                : "outline negates concealment on " + negated + (negated == 1 ? " creature" : " creatures") + " x " + rounds + " rounds";
            return value;
        }

        /// <summary>
        /// The worth of a zone of <paramref name="spell"/> (Darkness, Deeper Darkness or Daylight) on
        /// <paramref name="zoneCells"/> for <paramref name="rounds"/> rounds, given the light and darkness zones in play
        /// (see the class summary). <paramref name="darknessNow"/> and <paramref name="lightNow"/> are the zones in play
        /// (LightAgainstDarkness.CurrentZones), passed so one aim search reads them once; <paramref name="zoneVolume"/> is the
        /// zone's extent in height (null: every height).
        /// </summary>
        public static float ZoneValue(SpellData spell, CharacterController caster, IList<CharacterController> all,
            HashSet<Vector2Int> zoneCells, List<LightAgainstDarkness.Zone> darknessNow, List<LightAgainstDarkness.Zone> lightNow,
            int rounds, out string reason, AreaVolume zoneVolume = null)
        {
            reason = null;
            if (spell == null || caster == null || all == null || zoneCells == null || zoneCells.Count == 0)
                return 0f;

            var darkness = darknessNow ?? new List<LightAgainstDarkness.Zone>();
            var light = lightNow ?? new List<LightAgainstDarkness.Zone>();
            // The zone's level is the cast's (a Heightened cast's higher level, PHB p.95; LightAgainstDarkness.CastLevelOf).
            var zone = new LightAgainstDarkness.Zone(zoneCells, LightAgainstDarkness.CastLevelOf(spell), zoneVolume);
            var before = new List<SightZones.Area>();
            var after = new List<SightZones.Area>();
            LightAgainstDarkness.DarkAreas(darkness, light, before);
            if (IsLight(spell))
                LightAgainstDarkness.DarkAreas(darkness, new List<LightAgainstDarkness.Zone>(light) { zone }, after);
            else
                LightAgainstDarkness.DarkAreas(new List<LightAgainstDarkness.Zone>(darkness) { zone }, light, after);

            float forCaster = 0f;
            int changed = 0;
            for (int i = 0; i < all.Count; i++)
            {
                CharacterController attacker = all[i];
                if (!TargetNumbers.Alive(caster, attacker) || !TargetNumbers.MeetsMagicalDarkness(caster, attacker))
                    continue;
                CreatureLineOfEffect.Space? from = TargetNumbers.BelievedSpaceOf(caster, attacker);
                if (!from.HasValue)
                    continue;
                CharacterController mark = NearestOpposed(attacker, all, caster);
                if (mark == null)
                    continue;
                CreatureLineOfEffect.Space? to = TargetNumbers.BelievedSpaceOf(caster, mark);
                if (!to.HasValue)
                    continue;
                bool melee = AttacksInMelee(attacker, mark, caster);
                bool darkBefore = SightZones.Conceals(from.Value, to.Value, !melee, before);
                bool darkAfter = SightZones.Conceals(from.Value, to.Value, !melee, after);
                if (darkBefore == darkAfter)
                    continue;
                bool rerolls = melee && TargetNumbers.RerollsConcealment(caster, attacker, mark);
                int now = TargetNumbers.MissChanceAgainst(caster, attacker, mark, !melee);
                // The zone adds the darkness's 20% where none was (concealment does not stack, PHB p.152: the higher one);
                // or takes it away, leaving the attack's other concealment (its miss chance with no magical darkness: a
                // Blur's or a cloak's 20% stays).
                int then = darkAfter
                    ? Mathf.Max(now, DarknessMissChance)
                    : TargetNumbers.MissChanceWithoutMagicalDarknessAgainst(caster, attacker, mark, !melee);
                float lostShare = MissShare(then, rerolls) - MissShare(now, rerolls); // > 0: the attacker hits less
                if (Mathf.Abs(lostShare) < 1e-5f)
                    continue;
                changed++;
                float lost = AttackValue.ExpectedRoundDamage(attacker, TargetNumbers.ArmorClassOf(caster, mark), mark, caster) * lostShare;
                if (attacker == caster || TeamUtility.IsAlly(caster, attacker))
                    forCaster -= lost;
                else if (TeamUtility.IsEnemy(caster, attacker))
                    forCaster += lost;
            }
            float value = forCaster * Mathf.Max(1, rounds);
            reason = changed == 0
                ? "the zone changes no attack's concealment"
                : (IsLight(spell) ? "light" : "darkness") + " changes " + changed + (changed == 1 ? " attack" : " attacks")
                  + ", net " + SpellValue.Fmt(forCaster) + "/round x " + rounds + " rounds";
            return value;
        }

        /// <summary>
        /// The living creature opposed to <paramref name="c"/> (TeamUtility.IsEnemy) nearest to it as
        /// <paramref name="observer"/> believes their squares (TargetNumbers.BelievedSquareOf; one the observer has never
        /// located is skipped): the one it likely attacks, or is attacked by. Null when the observer has no square for
        /// <paramref name="c"/>.
        /// </summary>
        public static CharacterController NearestOpposed(CharacterController c, IList<CharacterController> all, CharacterController observer)
        {
            if (c == null || all == null)
                return null;
            Vector2Int? at = TargetNumbers.BelievedSquareOf(observer, c);
            if (!at.HasValue)
                return null;
            CharacterController best = null;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                CharacterController other = all[i];
                if (other == null || other == c || !TargetNumbers.Alive(observer, other) || !TeamUtility.IsEnemy(c, other))
                    continue;
                Vector2Int? there = TargetNumbers.BelievedSquareOf(observer, other);
                if (!there.HasValue)
                    continue;
                int d = SquareGridUtils.GetDistance(at.Value, there.Value);
                if (d < bestDistance)
                {
                    best = other;
                    bestDistance = d;
                }
            }
            return best;
        }

        /// <summary>
        /// Whether <paramref name="attacker"/> attacks <paramref name="mark"/> in melee: adjacent as
        /// <paramref name="observer"/> believes their squares, without a ranged-only loadout.
        /// </summary>
        private static bool AttacksInMelee(CharacterController attacker, CharacterController mark, CharacterController observer)
        {
            Vector2Int? a = TargetNumbers.BelievedSquareOf(observer, attacker);
            Vector2Int? m = TargetNumbers.BelievedSquareOf(observer, mark);
            return a.HasValue && m.HasValue && SquareGridUtils.GetDistance(a.Value, m.Value) <= 1
                   && !TargetNumbers.FightsAtRangeOnly(observer, attacker);
        }
    }
}
