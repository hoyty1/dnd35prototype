using System.Collections.Generic;

/// <summary>What becomes of a condition when a fight is over (<see cref="LastingEffects"/>).</summary>
public enum ConditionFate
{
    /// <summary>It is a state of the fight, or an area or a creature that is gone kept it up: it goes with the fight.</summary>
    EndsWithFight,
    /// <summary>It says how the hit points stand and changes with them (CharacterController.UpdateConditionsForHPState).</summary>
    FollowsHitPoints,
    /// <summary>It has no end of its own: a spell, a cure or a rest must lift it.</summary>
    UntilCured,
    /// <summary>Its rounds run on, into the next fight too when the party sets out early (PHB p.176; W10).</summary>
    ByItsOwnTime
}

/// <summary>
/// What of a creature's conditions outlasts a fight (gameplay loop step 28). Durations are real time (PHB p.176), so nothing
/// ends with the encounter but what is a state of the fight itself. Every <see cref="CombatConditionType"/> has its line in
/// <see cref="Kinds"/>; Tests.Campaign.LastingEffectsTests fails on one without. A question only: FightAftermath ends what ends.
/// </summary>
public static class LastingEffects
{
    /// <summary>The lines of the table. All but <see cref="FightState"/> speak of a condition without an end; one with rounds left runs them.</summary>
    internal enum Kind
    {
        /// <summary>Ends with the fight, rounds left or not.</summary>
        FightState,
        /// <summary>In this game only an area or a creature that is there gives it without an end (<see cref="FateOf"/> has the exceptions).</summary>
        KeptUp,
        HitPoints,
        UntilCured,
        /// <summary>Always given with a count of rounds. One without an end would stay: nothing would count it down.</summary>
        Timed
    }

    private static readonly Dictionary<CombatConditionType, Kind> Kinds = new Dictionary<CombatConditionType, Kind>
    {
        { CombatConditionType.FlatFooted, Kind.FightState },
        { CombatConditionType.Flanked, Kind.FightState },
        { CombatConditionType.Feinted, Kind.FightState },
        { CombatConditionType.ChargePenalty, Kind.FightState },
        { CombatConditionType.Running, Kind.FightState },
        { CombatConditionType.LostShieldAC, Kind.FightState },
        { CombatConditionType.Disarmed, Kind.FightState },
        { CombatConditionType.Grappled, Kind.FightState },
        { CombatConditionType.Grappling, Kind.FightState },
        { CombatConditionType.Pinned, Kind.FightState },
        { CombatConditionType.KnockedDown, Kind.FightState },
        { CombatConditionType.Checked, Kind.FightState },
        { CombatConditionType.BlownAway, Kind.FightState },
        { CombatConditionType.Prone, Kind.FightState }, // they stand up
        // The spell's one course in this game, to leave the fight, is completed when the fight is over, and the spell ends with
        // that (PHB p.285). The repulsion gas only drives away from its dragon (MM p.82): with the dragon dead or gone it has
        // nothing left to do, whatever rounds remain (both delegated RAW readings 2026-12-30).
        { CombatConditionType.Suggested, Kind.FightState },

        { CombatConditionType.Entangled, Kind.KeptUp }, // Black Tentacles
        { CombatConditionType.Nauseated, Kind.KeptUp }, // Stinking Cloud (PHB p.284; SPL-473)
        { CombatConditionType.Helpless, Kind.KeptUp }, // an engulf (CMB-024); what else makes helpless is asked for in FateOf

        { CombatConditionType.Dead, Kind.HitPoints },
        { CombatConditionType.Disabled, Kind.HitPoints },
        { CombatConditionType.Staggered, Kind.HitPoints },
        { CombatConditionType.Dying, Kind.HitPoints },
        { CombatConditionType.Stable, Kind.HitPoints },
        { CombatConditionType.Unconscious, Kind.HitPoints },

        { CombatConditionType.Petrified, Kind.UntilCured }, // PHB p.311
        { CombatConditionType.EnergyDrained, Kind.UntilCured },
        { CombatConditionType.BestowCurseGeneralPenalty, Kind.UntilCured }, // PHB p.203
        { CombatConditionType.BestowCurseActionLoss, Kind.UntilCured },
        { CombatConditionType.Blinded, Kind.UntilCured },
        { CombatConditionType.Deafened, Kind.UntilCured },
        { CombatConditionType.Fatigued, Kind.UntilCured }, // by a rest; the fatigue after a rage is CharacterStats.IsFatigued
        { CombatConditionType.Exhausted, Kind.UntilCured },
        { CombatConditionType.Bleeding, Kind.UntilCured }, // a wounding weapon's wound

        { CombatConditionType.Asleep, Kind.Timed },
        { CombatConditionType.Blinking, Kind.Timed },
        { CombatConditionType.Charmed, Kind.Timed },
        { CombatConditionType.Commanded, Kind.Timed },
        { CombatConditionType.Confused, Kind.Timed },
        { CombatConditionType.Cowering, Kind.Timed },
        { CombatConditionType.Dazed, Kind.Timed },
        { CombatConditionType.Dazzled, Kind.Timed },
        { CombatConditionType.Fascinated, Kind.Timed },
        { CombatConditionType.Frightened, Kind.Timed },
        { CombatConditionType.HideousLaughter, Kind.Timed },
        { CombatConditionType.Incorporeal, Kind.Timed },
        { CombatConditionType.Invisible, Kind.Timed },
        { CombatConditionType.Panicked, Kind.Timed },
        { CombatConditionType.Paralyzed, Kind.Timed },
        { CombatConditionType.Poisoned, Kind.Timed },
        { CombatConditionType.Shaken, Kind.Timed },
        { CombatConditionType.Sickened, Kind.Timed },
        { CombatConditionType.Stunned, Kind.Timed },
        { CombatConditionType.Tormented, Kind.Timed },
        { CombatConditionType.Turned, Kind.Timed },
        { CombatConditionType.Unnerved, Kind.Timed },
        { CombatConditionType.UnnervedByMoan, Kind.Timed }
    };

    /// <summary>The areas that hold whoever stands in them: with the field they are gone, and so is their grip, rounds left or not.</summary>
    private static readonly HashSet<string> AreaSources = new HashSet<string> { "Black Tentacles", "Entangle", "Stinking Cloud", "Web" };

    /// <summary>The spell the game models as a charm (SPL-139): a suggestion like <see cref="CombatConditionType.Suggested"/>.</summary>
    private const string MassSuggestionSource = "Mass Suggestion";

    /// <summary>The line of <paramref name="type"/>, or false when nobody has sorted it yet.</summary>
    internal static bool TryKindOf(CombatConditionType type, out Kind kind) => Kinds.TryGetValue(ConditionRules.Normalize(type), out kind);

    /// <summary>What becomes of <paramref name="condition"/> on <paramref name="creature"/> once the fight is over.</summary>
    public static ConditionFate FateOf(CharacterController creature, StatusEffect condition)
    {
        CombatConditionType type = ConditionRules.Normalize(condition.Type);
        TryKindOf(type, out Kind kind); // an unsorted one would end with the fight; the test does not let it come to that
        bool endless = condition.RemainingRounds < 0;
        switch (kind)
        {
            case Kind.FightState:
                return ConditionFate.EndsWithFight;
            case Kind.KeptUp:
                if (AreaSources.Contains(condition.SourceName))
                    return ConditionFate.EndsWithFight;
                if (!endless)
                    return ConditionFate.ByItsOwnTime;
                if (type != CombatConditionType.Helpless)
                    return ConditionFate.EndsWithFight;
                // Its source's name is that of the last one that made the creature helpless, so the reasons are asked for.
                if (IsDownByHitPoints(creature))
                    return ConditionFate.FollowsHitPoints;
                return creature.Stats.IsHelplessFromAbilityScore() || HasEndless(creature, CombatConditionType.Unconscious) || HasEndless(creature, CombatConditionType.Paralyzed)
                    ? ConditionFate.UntilCured
                    : ConditionFate.EndsWithFight;
            case Kind.HitPoints:
                if (!endless)
                    return ConditionFate.ByItsOwnTime; // a magical sleep's unconsciousness
                return type == CombatConditionType.Unconscious && !IsDownByHitPoints(creature)
                    ? ConditionFate.UntilCured // an ability score of 0 (PHB p.304)
                    : ConditionFate.FollowsHitPoints;
            default:
                if (type == CombatConditionType.Blinded && condition.SourceName == GazeRules.ShutEyesSource)
                    return ConditionFate.EndsWithFight; // the eyes open again
                if (type == CombatConditionType.Charmed && condition.SourceName == MassSuggestionSource)
                    return ConditionFate.EndsWithFight; // its course is completed (PHB p.285)
                return endless ? ConditionFate.UntilCured : ConditionFate.ByItsOwnTime;
        }
    }

    private static bool IsDownByHitPoints(CharacterController creature)
        => creature.CurrentHPState == HPState.Unconscious || creature.CurrentHPState == HPState.Dying || creature.CurrentHPState == HPState.Stable;

    private static bool HasEndless(CharacterController creature, CombatConditionType type)
        => creature.GetActiveConditions().Exists(e => e != null && e.RemainingRounds < 0 && ConditionRules.Normalize(e.Type) == type);
}
