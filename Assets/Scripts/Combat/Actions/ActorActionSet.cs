using System.Collections.Generic;

/// <summary>One action of an actor's legal set (<see cref="ActorActionSet"/>): the entry, whether it may be taken now and why not, and whether taking it now provokes.</summary>
public sealed class ActionOption
{
    public ActionDefinition Definition;

    /// <summary>Allowed, or the refusal with its bar (today's legality through the ActionLegality adapters, then the compulsion filter).</summary>
    public Legality Legality;

    /// <summary>
    /// Taking it now would itself provoke from a foe that threatens the actor (Table 8-2: a "Yes" action, or an attack
    /// with a ranged weapon, PHB p.137). Movement is not counted: a ByMovement action provokes by the squares it leaves.
    /// Partial until batch 22 (nothing reads it yet): of the Varies entries only an attack or full attack with a ranged
    /// weapon is answered; an unarmed attack without Improved Unarmed Strike, a trip without Improved Trip (PHB p.158),
    /// a spittle or ranged special and a spell-like bardic effect read as not provoking.
    /// </summary>
    public bool ProvokesNow;

    public override string ToString() => $"{Definition?.Id}: {Legality}{(ProvokesNow ? " (provokes)" : string.Empty)}";
}

/// <summary>
/// The actions an actor may take now (batch 13 step 6, docs/designs/action_catalog_batch13.md "End state"; design choice
/// C8, shadow mode): one <see cref="ActionOption"/> per catalog entry the actor has (ActionCatalog.AvailableTo), its
/// legality read from today's rules and nothing else:
/// - an entry with an executor: the executor's CanStart (its action, its conditions, its resources);
/// - an entry with no executor (Missing or OutOfScope; no PC-only entry is left since batch 13 step 16 gave turn undead,
///   rage and the domain powers their executors): refused with its status and issue;
/// then the compulsion filter of the turn (CharacterController.CurrentTurnStart, decided once at its start): a frightened,
/// panicked or turned creature flees (PHB p.309-311, p.159; D15), so only Retreat and Escape entries, standing up,
/// dropping an item stay legal (total defense only when it is cornered in panic), plus (in <see cref="Check"/>) a cast of
/// an Escape spell (D15: spells may be used to flee); a frightened (not panicked) creature cornered at its turn start
/// (TurnCompulsion.Cornered) may fight (PHB p.309), so nothing is filtered; and the charm links (PHB p.209, D14;
/// CharmRules.RefusesToHarm, the predicate of the shared attack gate's Charm bit: the charm and, since batch 15 step 17, a
/// dominated or commanded creature's controller (DC5); with that gate's hostility test for a
/// spell, AttackLegality.IsCharmBarredAttempt), which bar an attack, a hostile maneuver
/// or a hostile spell on the charmer (<see cref="Check"/>, <see cref="LegalTargets"/>). A confused or suggested
/// creature's turn is its controller's whole choice (the compulsion picks the action), so the set does not filter it.
/// Known gaps: a frightened creature's class or monster ability or item that would carry it away (no Escape tag on those
/// entries yet) reads as barred; bardic music on the charmer is never charm-barred (whether a song is hostile depends on
/// the song, which the context does not carry); a cast or a held charge whose spell the context does not name (Allows,
/// LegalTargets) is not charm-barred (the cast core's Charm bit refuses it at the request).
/// Pure: no dice, no log, no state change. Read by GameManager.RunAIAction's shadow log, ActionPanelParityTests, and, for a
/// PC's chosen flight (batch 13 step 20, C8), the PC action panel and handlers (<see cref="CompulsionFilter"/>); batch 22
/// makes the PC panel and the evaluator read the whole set.
/// </summary>
public sealed class ActorActionSet
{
    public CharacterController Actor { get; private set; }
    public ActorSource Source { get; private set; }

    private readonly List<ActionOption> _options = new List<ActionOption>();
    private readonly Dictionary<string, ActionOption> _byId = new Dictionary<string, ActionOption>(System.StringComparer.Ordinal);
    private GameManager _gm;

    public IReadOnlyList<ActionOption> Options => _options;

    public static ActorActionSet Build(GameManager gm, CharacterController actor, ActorSource source)
    {
        var set = new ActorActionSet { Actor = actor, Source = source, _gm = gm };
        if (actor == null || actor.Stats == null)
            return set;

        List<CharacterController> all = gm != null ? gm.GetAllCharactersForAI() : null;
        bool threatened = all != null && ThreatSystem.GetActionAoOProvokers(actor, all).Count > 0;

        foreach (ActionDefinition d in ActionCatalog.AvailableTo(actor))
        {
            Legality legality = TodayLegality(gm, d, actor);
            if (legality.Ok)
                legality = CompulsionFilter(d, actor);
            var option = new ActionOption
            {
                Definition = d,
                Legality = legality,
                ProvokesNow = threatened && ProvokesItself(d, actor),
            };
            set._options.Add(option);
            set._byId[d.Id] = option;
        }
        return set;
    }

    /// <summary>
    /// Whether <paramref name="actor"/> has the action <paramref name="id"/> and may take it now, with no target yet: the
    /// answer of <see cref="Allows"/> on a full <see cref="Build"/>, read for the one entry only (batch 14 step 10, AI-080):
    /// the entry the actor has (ActionDefinition.IsAvailableTo), its executor's CanStart (today's legality), then the
    /// turn's <see cref="CompulsionFilter"/>. Pure, as Build is. The AI's reads go through AiLegal.
    /// </summary>
    public static bool AllowsNow(GameManager gm, CharacterController actor, string id) => CheckNow(gm, actor, id).Ok;

    /// <summary>The legality <see cref="AllowsNow"/> reads (the refusal with its bar when it is false).</summary>
    public static Legality CheckNow(GameManager gm, CharacterController actor, string id)
    {
        ActionDefinition d = ActionCatalog.Get(id);
        if (d == null)
            return Legality.Refused(LegalityBar.Other, "no catalog action " + id);
        if (actor == null || actor.Stats == null)
            return Legality.Refused(LegalityBar.Target, "no actor");
        if (!d.IsAvailableTo(actor))
            return Legality.Refused(LegalityBar.Other, actor.Stats.CharacterName + " does not have " + d.Name);
        Legality legality = TodayLegality(gm, d, actor);
        return legality.Ok ? CompulsionFilter(d, actor) : legality;
    }

    /// <summary>The option of <paramref name="id"/>, or null when the actor does not have that action.</summary>
    public ActionOption Get(string id) => id != null && _byId.TryGetValue(id, out ActionOption o) ? o : null;

    /// <summary>Whether the actor has the action and may take it now (with no target yet).</summary>
    public bool Allows(string id)
    {
        ActionOption o = Get(id);
        return o != null && o.Legality.Ok;
    }

    /// <summary>
    /// Whether the action may be taken as <paramref name="ctx"/> asks: the option's legality, then the charm link on its
    /// target. A Delegating executor's core may still refuse (the set does not ask the cores' request checks).
    /// </summary>
    public Legality Check(string id, ActionContext ctx = null)
    {
        ActionOption o = Get(id);
        if (o == null)
        {
            ActionDefinition d = ActionCatalog.Get(id);
            return Legality.Refused(LegalityBar.Other, d == null
                ? "no catalog action " + id
                : (Actor != null && Actor.Stats != null ? Actor.Stats.CharacterName : "the actor") + " does not have " + d.Name);
        }
        if (!o.Legality.Ok)
        {
            // D15 (PHB p.309, p.159): a frightened or turned creature may use a spell to flee; an Escape spell is its flight.
            if (o.Legality.Bar == LegalityBar.Compulsion && o.Definition.Id == ActionIds.CastSpell
                && ctx != null && ctx.Spell != null && ctx.Spell.EffectType == SpellEffectType.Escape
                && TodayLegality(_gm, o.Definition, Actor).Ok)
                return Legality.Allowed();
            return o.Legality;
        }
        CharacterController target = ctx != null ? ctx.Target : null;
        if (target != null && IsCharmBarred(o.Definition, target, ctx))
            return Legality.Refused(LegalityBar.Charm, CharmRules.RefusalFor(Actor, target));
        return Legality.Allowed();
    }

    /// <summary>
    /// The creatures the action may be aimed at now (an entry that targets a creature): every living creature on the
    /// field but the actor itself, less the charmer for an attack (PHB p.209). Empty when the action is not legal now.
    /// Range, reach and line of sight are the executors' (the set does not ask them).
    /// </summary>
    public List<CharacterController> LegalTargets(string id)
    {
        var result = new List<CharacterController>();
        ActionOption o = Get(id);
        if (o == null || !o.Legality.Ok || o.Definition.Target != ActionTargetKind.Creature || _gm == null)
            return result;
        foreach (CharacterController c in _gm.GetAllCharactersForAI())
        {
            if (c == null || c == Actor || c.Stats == null || c.Stats.IsDead)
                continue;
            if (IsCharmBarred(o.Definition, c, null))
                continue;
            result.Add(c);
        }
        return result;
    }

    // ── Today's legality ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The entry's legality from today's rules only (see the class summary).</summary>
    internal static Legality TodayLegality(GameManager gm, ActionDefinition d, CharacterController actor)
    {
        if (d.Executor != null)
            return d.Executor.CanStart(actor);
        // No PC-only entry is left (batch 13 step 16): every built entry has its executor's CanStart above, and a Missing
        // or OutOfScope one is refused with its status and issue.
        return NotBuilt(d);
    }

    private static Legality NotBuilt(ActionDefinition d)
    {
        string issues = d.IssueIds != null && d.IssueIds.Length > 0 ? " (" + string.Join(", ", d.IssueIds) + ")" : string.Empty;
        return Legality.Refused(LegalityBar.Other, d.Name + " has no shared legality yet: " + d.Status + issues);
    }

    /// <summary>
    /// The turn's compulsion (CurrentTurnStart.Compulsion, D15): a frightened, panicked or turned creature flees, so only
    /// the entries that flee or free it stay legal: Retreat or Escape roles, standing up, dropping an item and, unless it
    /// is panicked, a gaze stance (batch 16 step 13). Total
    /// defense stays legal only to a panicked creature cornered in its flight (TurnStartState.CorneredInPanic: it cowers,
    /// typically using total defense, PHB p.311); it is no flight, so a frightened or turned one has it only when cornered
    /// at its turn start (below). A frightened (not panicked, not turned) creature cornered at its turn start
    /// (TurnCompulsion.Cornered, batch 13 step 20) may fight (PHB p.309), so nothing is filtered; nor on a chosen flight
    /// whose every source has died (FlightRules.IsOnChosenFlight: nothing is left to flee from). The PC action panel, the
    /// PC handlers and the PC runner read it on a PC's flight turn (ActionButtonPanel, GameManager.IsActionBlockedByFlight,
    /// GameManager.RunPlayerAction; C8). A 5-foot step or crawl that cuts a chosen flight short is refused at its
    /// destination (FlightRules.DestinationRefusal).
    /// </summary>
    public static Legality CompulsionFilter(ActionDefinition d, CharacterController actor)
    {
        TurnStartState start = actor != null ? actor.CurrentTurnStart : null;
        TurnCompulsion compulsion = start != null ? start.Compulsion : null;
        if (d == null || compulsion == null || !compulsion.CompelsFlight)
            return Legality.Allowed();
        if (compulsion.Cornered && compulsion.Fear != null && !compulsion.Turned && !actor.HasCondition(CombatConditionType.Panicked))
            return Legality.Allowed();
        if (compulsion.ChoosesFlight && !FlightRules.IsOnChosenFlight(actor, out _))
            return Legality.Allowed();
        if ((d.Roles & (ActionRoles.Retreat | ActionRoles.Escape)) != 0)
            return Legality.Allowed();
        if (d.Id == ActionIds.StandUp || d.Id == ActionIds.DropItem)
            return Legality.Allowed();
        // A gaze stance is no attack and no move: a frightened or turned creature in flight may still avert or shut its
        // eyes (MM p.310; batch 16 step 13); a panicked one takes no other action (PHB p.311), so it keeps its stance.
        if (d.Id == ActionIds.GazeStance && !actor.HasCondition(CombatConditionType.Panicked))
            return Legality.Allowed();
        if (d.Id == ActionIds.TotalDefense && start.CorneredInPanic && actor.HasCondition(CombatConditionType.Panicked))
            return Legality.Allowed();
        return Legality.Refused(LegalityBar.Compulsion, compulsion.Turned
            ? "turned: it flees from the turner (PHB p.159)"
            : "afraid: it flees from the source of its fear (PHB p.309-311)");
    }

    /// <summary>Table 8-2's provocation of the action itself: "Yes", or an attack entry with a ranged weapon in hand (PHB p.137).</summary>
    private static bool ProvokesItself(ActionDefinition d, CharacterController actor)
    {
        switch (d.Provokes)
        {
            case ProvokeRule.Yes:
                return true;
            case ProvokeRule.Varies:
                return (d.Id == ActionIds.Attack || d.Id == ActionIds.FullAttack) && actor.IsEquippedWeaponRanged();
            default:
                return false;
        }
    }

    /// <summary>
    /// The charm link (PHB p.209, D14): a charmed creature makes no attack, hostile maneuver or hostile spell on its
    /// charmer. Barred: an Attack-role entry that neither heals nor supports; every maneuver but aid another and waking an
    /// ally; a cast or held charge whose spell (<paramref name="ctx"/>) is hostile to the charmer by the shared gate's test
    /// (AttackLegality.IsCharmBarredAttempt, IsHostileSpellAt); lay on hands on an undead charmer (positive energy harms
    /// it, PHB p.44; LayOnHandsRules refuses it too). A cast or a
    /// held charge with no spell named, and bardic music, are not barred (see the class summary's gaps).
    /// </summary>
    private bool IsCharmBarred(ActionDefinition d, CharacterController target, ActionContext ctx)
    {
        if (target == null || target.Stats == null || !CharmRules.RefusesToHarm(Actor, target))
            return false;
        switch (d.Id)
        {
            case ActionIds.AidAnother:
            case ActionIds.WakeAlly:
            case ActionIds.BardicMusic:
                return false;
            case ActionIds.CastSpell:
            case ActionIds.DeliverHeldCharge:
            {
                // The shared gate's own hostility test (AttackLegality.IsHostileSpellAt through IsCharmBarredAttempt), so
                // the set and the cast core agree (a dispel on an opposing charmer is hostile, a cure on a living one is not).
                SpellData spell = ctx != null ? ctx.Spell : null;
                if (spell == null)
                    return false;
                return AttackLegality.IsCharmBarredAttempt(Actor, target,
                    d.Id == ActionIds.CastSpell ? DirectAttackKind.Spell : DirectAttackKind.Touch, AttackIntent.ForSpell(spell));
            }
            case ActionIds.LayOnHands:
                // Positive energy harms an undead charmer (PHB p.44): the same test as a cure spell's (IsHostileSpellAt).
                return WardSaveLedger.IsUndead(target);
        }
        if (d.Category == ActionCategory.Maneuver)
            return true;
        return (d.Roles & ActionRoles.Attack) != 0 && (d.Roles & (ActionRoles.Heal | ActionRoles.Support)) == 0;
    }
}

/// <summary>
/// The shadow mode's record (batch 13 step 6, C8): every AI pick that GameManager.RunAIAction runs outside its actor's
/// legal set, and every set that could not be built. The Debug.Log line "[ActionSet] ..." is for watch mode only: the
/// scenario harness's fast mode filters Log-level lines out (ScenarioFastMode), so the harness reads this sink instead.
/// ScenarioRunner clears it when a job starts and writes it into the job's result and summary.json ("actionSet"), outside
/// the trace hash. Off in a player build that is not a development build (<see cref="Enabled"/>), where nothing reads it.
/// Since batch 14 step 10 (AI-080) it counts two kinds apart: an AI-run pick (an AI routine chose it) and a probe (a
/// scenario's scripted step or fixture that tries a refused action on purpose, <see cref="ActionContext.IsProbe"/>);
/// the AI-run count is the one that should be 0.
/// </summary>
public static class ActionSetShadow
{
    /// <summary>The first lines kept verbatim; the counts keep every distinct one.</summary>
    public const int MaxLines = 20;

    private static readonly Dictionary<string, int> _counts = new Dictionary<string, int>(System.StringComparer.Ordinal);
    private static readonly Dictionary<string, int> _aiRunCounts = new Dictionary<string, int>(System.StringComparer.Ordinal);
    private static readonly Dictionary<string, int> _probeCounts = new Dictionary<string, int>(System.StringComparer.Ordinal);
    private static readonly List<string> _lines = new List<string>();
    private static readonly List<string> _aiRunLines = new List<string>();

    /// <summary>Whether RunAIAction builds the set at all: in the editor and in development builds only.</summary>
    public static bool Enabled => UnityEngine.Application.isEditor || UnityEngine.Debug.isDebugBuild;

    /// <summary>Disagreements recorded since the last <see cref="Clear"/>, both kinds.</summary>
    public static int Total { get; private set; }

    /// <summary>The AI-run disagreements of <see cref="Total"/> (an AI routine's pick).</summary>
    public static int AiRunTotal { get; private set; }

    /// <summary>The probe disagreements of <see cref="Total"/> (a scripted step or fixture's pick, refused on purpose).</summary>
    public static int ProbeTotal { get; private set; }

    /// <summary>The distinct disagreements ("actionId: bar: reason") and how often each came up, both kinds.</summary>
    public static IReadOnlyDictionary<string, int> Counts => _counts;

    /// <summary>The distinct AI-run disagreements and their counts.</summary>
    public static IReadOnlyDictionary<string, int> AiRunCounts => _aiRunCounts;

    /// <summary>The distinct probe disagreements and their counts.</summary>
    public static IReadOnlyDictionary<string, int> ProbeCounts => _probeCounts;

    /// <summary>The first <see cref="MaxLines"/> disagreements, with their actors (a probe's line ends " (probe)").</summary>
    public static IReadOnlyList<string> Lines => _lines;

    /// <summary>
    /// The first <see cref="MaxLines"/> AI-run disagreements, with their actors, kept apart so that probes filling
    /// <see cref="Lines"/> never hide the actor of an AI-run pick.
    /// </summary>
    public static IReadOnlyList<string> AiRunLines => _aiRunLines;

    public static void Clear()
    {
        _counts.Clear();
        _aiRunCounts.Clear();
        _probeCounts.Clear();
        _lines.Clear();
        _aiRunLines.Clear();
        Total = 0;
        AiRunTotal = 0;
        ProbeTotal = 0;
    }

    /// <summary>
    /// Records one pick outside the legal set (or a set that threw, <paramref name="bar"/> "Error"); <paramref name="probe"/>
    /// marks a scripted step's or fixture's pick (<see cref="ActionContext.IsProbe"/>).
    /// </summary>
    public static void Record(string actorName, string actionId, string bar, string reason, bool probe = false)
    {
        Total++;
        if (probe)
            ProbeTotal++;
        else
            AiRunTotal++;
        string key = (actionId ?? "?") + ": " + (bar ?? "?") + ": " + (reason ?? string.Empty);
        Bump(_counts, key);
        Bump(probe ? _probeCounts : _aiRunCounts, key);
        string line = (actorName ?? "?") + " picked " + key + (probe ? " (probe)" : string.Empty);
        if (_lines.Count < MaxLines)
            _lines.Add(line);
        if (!probe && _aiRunLines.Count < MaxLines)
            _aiRunLines.Add(line);
    }

    private static void Bump(Dictionary<string, int> counts, string key)
    {
        counts.TryGetValue(key, out int n);
        counts[key] = n + 1;
    }
}
