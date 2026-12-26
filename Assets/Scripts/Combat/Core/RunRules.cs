using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One creature's running record (combat basics step 13, CMB-202; PHB p.144): the rounds it has run in a row, the
/// Constitution checks it has made in that run, whether it ran since its last turn started, and the round after which a
/// creature that ran to its limit may run again. Kept on <see cref="CharacterController.RunTracker"/>; cleared by
/// CharacterController.ResetForNewCreature (CRE-046) and at the encounter reset.
/// </summary>
public sealed class RunTracker
{
    /// <summary>The consecutive rounds the creature has run (a turn without a run starts the count again).</summary>
    public int RoundsInARow;
    /// <summary>The Constitution checks made in this run; each raises the next one's DC by 1 (PHB p.144).</summary>
    public int ChecksMade;
    /// <summary>True when the creature ran after its last turn started (read and cleared at its next turn start).</summary>
    public bool RanSinceTurnStart;
    /// <summary>The last round of the minute's rest after a failed check (0: not resting). No run until it has passed.</summary>
    public int RestThroughRound;

    public void Clear()
    {
        RoundsInARow = 0;
        ChecksMade = 0;
        RanSinceTurnStart = false;
        RestThroughRound = 0;
    }
}

/// <summary>
/// The run (combat basics step 13, CMB-202; PHB p.144, the Run feat p.99, MM p.312): one actor-agnostic rule for every
/// runner, PC or NPC. The catalog's run entry runs it through the one move executor (GameManager.ExecuteMoveAction with
/// <see cref="MoveKind.Run"/>); MovementService.CanStartMovement asks <see cref="StartRefusal"/>; MovementService.FindRunPath
/// gives the straight line (R5) priced by AerialMovementRules.PlanFlight.
/// <list type="bullet">
/// <item>A full-round action with no 5-foot step, up to four times the speed, three times in heavy armor or with a heavy
/// load (PHB p.144, p.162 Table 9-2, p.123 Table 7-6 note 2). The Run feat makes it five times in light or no armor with a
/// light load and four times otherwise (PHB p.99, its Benefit line).</item>
/// <item>In a straight line, not across difficult terrain and not when the runner cannot see where it is going (blinded,
/// or a fog, cloud or sleet on its starting space or its line, <see cref="IsSightObscuredAt"/>). A flier runs in a
/// straight line too (MM p.312); the subject of a fly spell cannot (PHB p.232, AerialMovementRules).</item>
/// <item>The runner loses its Dexterity bonus to AC unless it has the Run feat: the Running condition, until the start of
/// its next turn (delegated RAW reading 2026-12-20).</item>
/// <item>It runs for rounds equal to its Constitution score, then makes a DC 10 Constitution check for each further round
/// it runs, +1 per check made; a failure stops it, and it rests a minute (10 rounds) before it runs again, moving no faster
/// than a normal move action meanwhile: no run, while a move, a double move, a withdraw and a charge, each at normal speed
/// per move, stay legal (delegated RAW reading 2026-12-20). A creature with no Constitution score never tires (MM p.312).</item>
/// </list>
/// </summary>
public static class RunRules
{
    /// <summary>The rest after running to the limit: 1 minute (PHB p.144).</summary>
    public const int RestRounds = 10;

    /// <summary>The Constitution check's DC before any check was made (PHB p.144).</summary>
    public const int BaseCheckDc = 10;

    /// <summary>The dice context of the Constitution check to keep running (the harness forces it by this name).</summary>
    public const string ConstitutionCheckContext = "Run Constitution check";

    /// <summary>The Run feat's name (PHB p.99).</summary>
    public const string RunFeat = "Run";

    /// <summary>
    /// The run's speed multiplier. Without the Run feat (PHB p.144, p.162 Table 9-2, p.123 Table 7-6 note 2): four times,
    /// three times in heavy armor (mithral counts one category lighter, DMG p.284) or with a heavy load. With it (PHB p.99,
    /// the feat's own Benefit line, which names medium armor and a medium load too): five times in light or no armor with a
    /// light load, four times otherwise. The feat's Normal line (p.99) gives three times in medium armor or under a medium
    /// load, against p.144 and both tables; the primary rule and the tables win (delegated RAW reading 2026-12-20,
    /// docs/systems/RULES_COVERAGE.md 4.1), so a creature without the feat runs four times speed in medium armor.
    /// </summary>
    public static int Multiplier(CharacterController actor)
    {
        if (actor == null || actor.Stats == null)
            return 4;
        CharacterStats stats = actor.Stats;
        ArmorCategory armor = stats.EquippedArmorItem != null && stats.EquippedArmorItem.IsArmor
            ? MaterialProperties.GetEffectiveArmorCategory(stats.EquippedArmorItem)
            : ArmorCategory.Light;
        EncumbranceLevel load = stats.CurrentEncumbrance;
        if (stats.HasFeat(RunFeat))
            return armor == ArmorCategory.Light && load == EncumbranceLevel.Light ? 5 : 4;
        bool heavyLoad = load == EncumbranceLevel.Heavy || load == EncumbranceLevel.Overloaded;
        return armor == ArmorCategory.Heavy || heavyLoad ? 3 : 4;
    }

    /// <summary>The run's budget in squares: one move's budget (MovementService.SingleMoveBudgetSquares) times <see cref="Multiplier"/>.</summary>
    public static int BudgetSquares(CharacterController actor)
        => Mathf.Max(0, MovementService.SingleMoveBudgetSquares(actor)) * Multiplier(actor);

    /// <summary>Whether <paramref name="actor"/> keeps its Dexterity bonus to AC while running (the Run feat, PHB p.99).</summary>
    public static bool KeepsDexterityWhileRunning(CharacterController actor)
        => actor != null && actor.Stats != null && actor.Stats.HasFeat(RunFeat);

    /// <summary>Whether <paramref name="actor"/> is resting after running to its limit (PHB p.144) in <paramref name="round"/>.</summary>
    public static bool IsResting(CharacterController actor, int round)
        => actor != null && actor.RunTracker.RestThroughRound > 0 && round <= actor.RunTracker.RestThroughRound;

    /// <summary>
    /// The run's own start refusals beside MovementService.CanStartMovement's shared ones (null: none): a runner that
    /// cannot see where it is going (blinded or in the dark, PHB p.144; a fog or a dark square on its line is MovementService.FindRunPath's test) or one
    /// resting after running to its limit (PHB p.144). Pure.
    /// </summary>
    public static string StartRefusal(CharacterController actor)
    {
        if (actor == null || actor.Stats == null)
            return "No active character";
        if (SightRules.IsBlind(actor))
            return "Cannot see where it is going: no run while blinded (PHB p.144)";
        if (SightRules.IsBlindedByDarkness(actor))
            return "Cannot see where it is going: no run in the dark (PHB p.144)";
        int round = CurrentRound();
        if (IsResting(actor, round))
            return $"Resting after running to its limit: no run through round {actor.RunTracker.RestThroughRound} (PHB p.144)";
        return null;
    }

    /// <summary>
    /// Whether <paramref name="square"/>, at the heights of <paramref name="runner"/>'s space, lies in an area that hides
    /// what is beyond 5 ft. (Obscuring Mist PHB p.258, Fog Cloud p.232, Solid Fog p.281, Stinking Cloud p.284, Sleet Storm
    /// p.280): a runner on or crossing such a square cannot see where it is going (PHB p.144; delegated RAW reading
    /// 2026-12-20). <paramref name="zones"/> is a snapshot of the live areas (AreaEffectManager.GetAllAreaEffects; null:
    /// none). A square too dark for the runner's eyes counts as well (batch 17 step 5). A creature with blindsight
    /// runs through them all (R17, MM p.306). <paramref name="what"/> names the area.
    /// </summary>
    public static bool IsSightObscuredAt(CharacterController runner, Vector2Int square, List<PersistentAreaEffect> zones, out string what)
    {
        what = null;
        if (runner == null || OtherSenses.BlindsightFeetOf(runner) > 0)
            return false;
        float height = VerticalGeometry.HeightFeet(runner);
        for (int i = 0; zones != null && i < zones.Count; i++)
        {
            PersistentAreaEffect zone = zones[i];
            if (zone == null || !ObscuresSight(zone) || zone.AffectedCells == null)
                continue;
            if (zone.IsCellInArea(square, runner.ElevationFeet, height))
            {
                what = zone.EffectName;
                return true;
            }
        }
        if (LightField.IsDarkFor(runner, square, runner.ElevationFeet, height))
        {
            what = MovementTerrain.Darkness;
            return true;
        }
        return false;
    }

    /// <summary>
    /// The areas a runner cannot see its way in (PHB p.144): the fogs and clouds, and sleet. Magical darkness only shades
    /// (DR20 of batch 17, 2026-12-24), and one sees one's way beside a wall of fire.
    /// </summary>
    public static bool ObscuresSight(PersistentAreaEffect zone)
        => zone != null && (zone.SightEffect == SightEffect.Cloud || zone.SightEffect == SightEffect.Blocking);

    /// <summary>
    /// Whether a run that is about to start may go on (PHB p.144, MM p.312): free for rounds equal to the Constitution
    /// score, then a Constitution check (d20 + Constitution modifier + condition modifiers on ability checks) against DC 10
    /// + 1 per check made. A failure starts the minute's rest and refuses this run (nothing is spent). A creature with no
    /// Constitution score never tires. <paramref name="logLine"/> is the check's combat-log line (null: no check rolled).
    /// </summary>
    public static bool TryKeepRunning(CharacterController actor, out string logLine)
    {
        logLine = null;
        if (actor == null || actor.Stats == null || !actor.Stats.HasConstitution())
            return true;
        RunTracker run = actor.RunTracker;
        int limit = Mathf.Max(0, actor.Stats.EffectiveCONScore);
        if (run.RoundsInARow < limit)
            return true;

        int dc = BaseCheckDc + run.ChecksMade;
        int roll = DiceService.D20(ConstitutionCheckContext);
        int mod = actor.Stats.CONMod + actor.Stats.ConditionAbilityCheckModifier;
        int total = roll + mod;
        run.ChecksMade++;
        string name = actor.Stats.CharacterName;
        if (total >= dc)
        {
            logLine = CombatLogHelper.Info("🏃", $"{name} keeps running past {limit} rounds: Constitution {PartyLog.Bonus(actor, $"d20({roll}) {(mod >= 0 ? "+" : "-")} {Mathf.Abs(mod)} = ")}{total} vs DC {dc}, success (PHB p.144).");
            return true;
        }

        int round = CurrentRound();
        run.RoundsInARow = 0;
        run.ChecksMade = 0;
        // Rest through round + 9: a creature that fails on its turn of round N may run again on its turn of round N + 10,
        // ten rounds later (PHB p.144).
        run.RestThroughRound = round + RestRounds - 1;
        logLine = CombatLogHelper.Warning("🏃", $"{name} cannot run on: Constitution {PartyLog.Bonus(actor, $"d20({roll}) {(mod >= 0 ? "+" : "-")} {Mathf.Abs(mod)} = ")}{total} vs DC {dc}, failure; it must rest 1 minute before running again (PHB p.144).");
        return false;
    }

    /// <summary>
    /// A run has started (spent, before its first step): one more round run in a row, the run marked for this turn, and
    /// the Running condition (no Dexterity bonus to AC) until the runner's next turn starts, unless it has the Run feat.
    /// </summary>
    public static void OnRunStarted(CharacterController actor, GameManager gm)
    {
        if (actor == null || actor.Stats == null)
            return;
        actor.RunTracker.RoundsInARow++;
        actor.RunTracker.RanSinceTurnStart = true;
        if (KeepsDexterityWhileRunning(actor))
            return;
        if (gm != null)
            gm.ApplyCondition(actor, CombatConditionType.Running, rounds: -1, source: actor, expiresAtStartOfTurn: true, sourceCategory: "Run");
        else
            actor.ApplyCondition(CombatConditionType.Running, 1, actor.Stats.CharacterName);
    }

    /// <summary>
    /// <paramref name="actor"/>'s turn starts (GameManager.OnTurnStarted, every creature, before the turn-skip check): a
    /// creature that did not run since its last turn started has stopped running, so its count and its checks start again
    /// (delegated RAW reading 2026-12-20: "rounds" of running are consecutive). The rest is kept.
    /// </summary>
    public static void OnTurnStart(CharacterController actor)
    {
        if (actor == null)
            return;
        RunTracker run = actor.RunTracker;
        if (!run.RanSinceTurnStart)
        {
            run.RoundsInARow = 0;
            run.ChecksMade = 0;
        }
        run.RanSinceTurnStart = false;
    }

    private static int CurrentRound()
    {
        GameManager gm = GameManager.Instance;
        return gm != null ? gm.CurrentRound : 0;
    }
}
