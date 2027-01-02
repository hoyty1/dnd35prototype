using System;
using System.Collections.Generic;
using System.Linq;
using DND35.AI.Knowledge;
using UnityEngine;

// One action outside a fight (gameplay loop step 30; docs/architecture/combat-actions.md, "Outside a fight"): the catalog's
// executors and the cast core run as in a fight, with no turn order, no menu and no foe, and the campaign's clock moves by the
// time it takes (PHB p.138, p.174). Whoever acts, a member of the party or not, the rules are the same.
public partial class GameManager
{
    /// <summary>The choices of the action that runs outside a fight, for the scroll or wand it may use; null while none runs.</summary>
    private CastChoices _campChoices;

    /// <summary>Whoever takes his round outside a fight right now, or null: if the strain leaves him dying, he fell on his own turn (PHB p.145).</summary>
    internal CharacterController ActorOutOfFight { get; private set; }

    /// <summary>
    /// Takes the action of <paramref name="ctx"/>, a new context for each action, outside a fight: an entry that the catalog allows there
    /// (ActionDefinition.OutOfFight). A cast is the context's Spell at its Target from an ordinary slot, or its CoreRequest
    /// (SpellCastRequest.ForCamp) for a conversion, metamagic or a spell-like ability; <paramref name="choices"/> are those the
    /// spell needs (SpellCampRules.MissingChoice). The actor steps up to the target and back. It goes on for as many rounds as it
    /// needs, a fresh one each time, and the clock with it; a casting longer than a round takes its time first and works at its
    /// end (PHB p.174). Refused, for want of time too, it costs nothing. What was taken in hand is stowed again after it (decision D7).
    /// </summary>
    internal OutOfFightAction RunOutOfFight(ActionContext ctx, CastChoices choices = null)
    {
        var action = new OutOfFightAction { Ctx = ctx };
        action.Refusal = PrepareOutOfFight(ctx, choices);
        if (action.Refusal != null)
            return action;
        if (ctx.Definition.Id == ActionIds.DonArmor)
        {
            CampTask change = ArmorTask(action);
            CampTasks.Start(this, new[] { change }, TimeReason.Gear);
            action.Refusal = change.Refusal;
            return action;
        }
        if (LongCastingRounds(ctx) > 0)
        {
            CampTask task = LongCasting(action, choices);
            CampTasks.Start(this, new[] { task });
            action.Refusal = task.Refusal;
            return action;
        }

        try
        {
            PlayRounds(action, choices);
        }
        finally
        {
            ctx.Actor.ClearRetrievedItem();
        }
        return action;
    }

    /// <summary>
    /// Why <see cref="RunOutOfFight"/> would refuse <paramref name="ctx"/>, a context made for this question, or null; for a screen that
    /// offers only what can be done. It asks the same tests, the time left and the target's legality included, and spends nothing.
    /// </summary>
    internal string RefusalOutOfFight(ActionContext ctx, CastChoices choices = null)
        => PrepareOutOfFight(ctx, choices)
            ?? RefusalBetweenFights(RoundsNeeded(ctx))
            ?? (ctx.Definition.Id == ActionIds.DonArmor ? null : InReach(ctx, () => RefusalThisRound(ctx, choices, out _)));

    /// <summary>The rounds of an action that is no long casting, until it is done or refused.</summary>
    private void PlayRounds(OutOfFightAction action, CastChoices choices)
    {
        ActionContext ctx = action.Ctx;
        action.Refusal = RefusalBetweenFights(RoundsNeeded(ctx));
        while (action.Refusal == null)
        {
            ActionOutcome o = action.Outcome = PlayOneRound(ctx, choices);
            if (o.Performed || (o.Spent != ActionCostType.NotAnAction && o.Spent != ActionCostType.Free))
            {
                action.RoundsTaken++;
                Campaign.Clock.Advance(1, TimeReason.Action);
            }
            if (!o.Performed)
                action.Refusal = Sentence(o.Refusal.Reason);
            else if (!o.OnlyRetrieved)
                break;
            else
                action.Refusal = RefusalBetweenFights(1); // the item is in hand now; its use is the next round's
        }
    }

    /// <summary>
    /// The casting of <paramref name="action"/>, one of more than a round, as a task of its caster, so that several members can cast,
    /// prepare or change their armor side by side (CampTasks.Start). The spell is cast when its time is over. A caster who can no
    /// longer act by then has not kept up the casting (PHB p.174), and a spell that no longer fits its target fails (PHB p.171):
    /// either way it is lost with its slot, scroll or charge. The task says why it was refused or lost.
    /// </summary>
    internal CampTask LongCasting(OutOfFightAction action, CastChoices choices = null)
    {
        ActionContext ctx = action.Ctx;
        string refusal = PrepareOutOfFight(ctx, choices);
        var task = new CampTask { Actor = ctx.Actor, Rounds = refusal == null ? RoundsNeeded(ctx) : 0 };
        SpellCastRequest casting = null;
        string Lose(string why)
        {
            action.RoundsTaken = (int)task.Rounds;
            ctx.Actor.ClearRetrievedItem();
            return LoseCast(casting, why) ? why + " The spell is lost." : why;
        }
        task.Begin = () => refusal ?? InReach(ctx, () => RefusalThisRound(ctx, choices, out casting));
        task.Finish = () =>
        {
            ActionOutcome o = PlayOneRound(ctx, choices);
            if (o.OnlyRetrieved)
                o = PlayOneRound(ctx, choices); // the round that got the item out is in the time already
            action.Outcome = o;
            if (!o.Performed)
                return Lose(Sentence(o.Refusal.Reason));
            action.RoundsTaken = (int)task.Rounds;
            ctx.Actor.ClearRetrievedItem();
            return null;
        };
        task.Lost = Lose;
        return task;
    }

    /// <summary>One long task that is no catalog action, run by itself: care.</summary>
    internal OutOfFightAction RunTask(CampTask task, TimeReason reason)
        => new OutOfFightAction { RoundsTaken = (int)CampTasks.Start(this, new[] { task }, reason), Refusal = task.Refusal };

    /// <summary>
    /// Why <paramref name="c"/> can take no action at all, or null: the test that skips a creature's turn in a fight
    /// (ConditionRules.DeniesAllActions: down, asleep, paralyzed, stunned and the others).
    /// </summary>
    internal string WhyCannotAct(CharacterController c)
    {
        if (c == null || c.Stats == null)
            return "Nobody acts.";
        return CombatEndRules.IsOutOfFight(c) || ConditionRules.DeniesAllActions(c) ? $"{c.Stats.CharacterName} {GetUnableToActReason(c)}." : null;
    }

    /// <summary>
    /// Why <paramref name="c"/> can do nothing of his own choice, or null: he can take no action (<see cref="WhyCannotAct"/>), or he is
    /// confused or flees in panic (ConditionRules.ActsUnderCompulsion). The one test for who acts, or lends a hand, outside a fight.
    /// </summary>
    internal string WhyCannotChoose(CharacterController c)
        => WhyCannotAct(c) ?? (ConditionRules.ActsUnderCompulsion(c) ? $"{c.Stats.CharacterName} is {(c.HasCondition(CombatConditionType.Confused) ? "confused" : "in flight")} and does not choose what he does." : null);

    /// <summary>
    /// Why nothing that takes <paramref name="rounds"/> can be done now, or null: a fight is running, or it does not fit in what is left
    /// of the morning or the break. The day off has time for everything, and so has whoever plays no campaign.
    /// </summary>
    internal string RefusalBetweenFights(long rounds)
    {
        if (IsCombatEncounterRunning())
            return "A fight is running.";
        if (Mode != SessionMode.Campaign || Campaign.NextDay == null || (Campaign.Stage != LoopStage.Morning && Campaign.Stage != LoopStage.Break))
            return null;
        return StageContext(Campaign.Stage == LoopStage.Morning ? CampKind.Morning : CampKind.Break).RefusalForTime(rounds);
    }

    // ── Before it begins ────────────────────────────────────────────────

    /// <summary>
    /// Makes <paramref name="ctx"/> ready to run without a player's prompt: a cast's request with its aim, an area item's aim, a
    /// potion for somebody else. Returns what stands in its way whatever the round, or null. It changes only the context.
    /// </summary>
    private string PrepareOutOfFight(ActionContext ctx, CastChoices choices)
    {
        if (IsCombatEncounterRunning())
            return "A fight is running.";
        if (ctx == null || ctx.Definition == null || ctx.Actor == null || ctx.Actor.Stats == null)
            return "Nobody acts.";
        if (ctx.Definition.OutOfFight == null || !ctx.Definition.OutOfFight(ctx))
            return $"{ctx.Definition.Name} is of use in a fight only.";
        string unable = WhyCannotChoose(ctx.Actor);
        if (unable != null)
            return unable;

        ctx.Source = ActorSource.AI; // nobody is asked: the choices are made
        ctx.Decider = AiActionDecider.Instance;
        if (ctx.Definition.Id == ActionIds.CastSpell)
            return PrepareCast(ctx, choices);
        if (ctx.Definition.Id == ActionIds.DonArmor)
        {
            Legality legal = ctx.Definition.Executor.CanExecute(ctx);
            return legal.Ok ? null : Sentence(legal.Reason);
        }
        return ctx.Definition.Id == ActionIds.UseItem ? PrepareItem(ctx, choices) : null;
    }

    private string PrepareCast(ActionContext ctx, CastChoices choices)
    {
        CharacterController caster = ctx.Actor;
        if (ctx.CoreRequest is SpellCastRequest request)
            SpellCastRequest.ForCamp(request, choices);
        else if (ctx.Spell != null)
            ctx.CoreRequest = request = SpellCastRequest.ForCamp(caster, ctx.Target != null ? ctx.Target : caster, ctx.Spell, null,
                CastSource.ForSlot(caster.Spellcasting, ctx.Spell), choices);
        else
            return "No spell is chosen.";

        SpellData spell = request.Spell;
        string missing = SpellCampRules.MissingChoice(spell, request.Choices);
        if (missing != null)
            return $"{spell.Name} needs {missing}.";
        if (!AoESystem.RoutesToArea(spell) || request.ResolveKind == CastResolveKind.Area)
            return null;
        AreaPlacement aim = AimAtTheParty(caster, spell);
        if (aim == null)
            return $"{spell.Name} would help nobody now.";
        SpellCastRequest.ForUiArea(request, AoESystem.GetTargetsInArea(aim.Cells, caster, spell.AoEFilter, Grid, aim.Volume),
            new HashSet<Vector2Int>(aim.Cells), aim.Origin);
        request.Aim.Volume = aim.Volume;
        return null;
    }

    private string PrepareItem(ActionContext ctx, CastChoices choices)
    {
        string refusal = GetUseItemRefusal(ctx.Actor, ctx.InventoryIndex, ctx.Item);
        if (refusal != null)
            return Sentence(refusal);
        ItemData item = ctx.Item = ctx.Actor.InventoryComp.CharacterInventory.GeneralSlots[ctx.InventoryIndex];
        bool forAnother = ctx.Target != null && ctx.Target != ctx.Actor;
        ItemUseKind kind = ItemUseRules.KindOf(item);
        if (kind == ItemUseKind.Potion && forAnother)
            ctx.Variant = ItemUseRules.VariantAdminister; // he drinks it himself unless he is unconscious (DMG p.229)
        if (kind == ItemUseKind.Staff)
            return "The spell of a staff cannot be chosen here yet.";
        ActionCostType cost = GetItemUseCost(ctx.Actor, item, ctx.Variant == ItemUseRules.VariantAdminister);
        if (!CouldEverTake(ctx.Actor, cost))
            return $"{ctx.Actor.Stats.CharacterName} can take no {ItemUseRules.Describe(cost).Substring(2)} now, and {item.Name} needs one.";
        if (kind != ItemUseKind.Scroll && kind != ItemUseKind.Wand)
            return null;

        // A spell on its caster alone works on the item's user, without the cast core.
        SpellData spell = SpellCastBy(ctx);
        if (spell == null || !ItemUseOpensCast(item))
            return WhyChoiceIsLost(item) ?? (forAnother ? $"{item.Name} works on its user only." : null);
        string missing = SpellCampRules.MissingChoice(spell, choices);
        if (missing != null)
            return $"{item.Name} needs {missing}.";
        if (AreaAimSearch.IsAreaCastForAI(spell) && (ctx.CoreRequest = AimAtTheParty(ctx.Actor, spell)) == null)
            return $"{item.Name} would help nobody now.";
        return null;
    }

    /// <summary>Where an area spell reaches the most of the caster's friends, or null when it helps none of them.</summary>
    private AreaPlacement AimAtTheParty(CharacterController caster, SpellData spell)
        => AreaAimSearch.FindBest(spell, caster, KnowledgeService.KnownTo(caster).Where(c => c == caster || TeamUtility.IsAlly(caster, c)).ToList(), Grid);

    // ── How long it takes ───────────────────────────────────────────────

    /// <summary>The spell that the action casts, from a slot or off a scroll or wand, or null.</summary>
    private static SpellData SpellCastBy(ActionContext ctx)
    {
        if (ctx.CoreRequest is SpellCastRequest request)
            return request.Spell;
        return ctx.Definition.Id == ActionIds.UseItem ? SpellOfItem(ctx.Item) : null;
    }

    /// <summary>The spell of a scroll or wand, or null for any other item.</summary>
    internal static SpellData SpellOfItem(ItemData item)
    {
        if (item == null || item.ConsumableEffect != ConsumableEffectType.SpellEffect)
            return null;
        return item.IsScroll ? ResolveScrollSpell(item) : item.IsWand ? ResolveWandSpell(item) : null;
    }

    /// <summary>
    /// Why <paramref name="item"/> cannot be used outside a fight though its user may, or null: a scroll or wand of a spell on its user
    /// alone acts without the cast core, which has no way to take a choice (Fire Shield's kind, a form, a race, a summoned creature;
    /// ITM-487, ITM-536), and the item would be spent for nothing.
    /// </summary>
    internal static string WhyChoiceIsLost(ItemData item)
    {
        SpellData spell = SpellOfItem(item);
        return spell != null && !ItemUseOpensCast(item) && SpellCampRules.MissingChoice(spell, null) != null ? "What it needs to know cannot be chosen for an item yet." : null;
    }

    /// <summary>The casting time in rounds of a spell that takes more than one, from an item too (DMG p.213: the same time); 0 for anything else.</summary>
    private static int LongCastingRounds(ActionContext ctx)
    {
        SpellData spell = SpellCastBy(ctx);
        return spell != null && spell.CastingTimeRounds > 1 ? spell.CastingTimeRounds : 0;
    }

    /// <summary>
    /// Whether <paramref name="actor"/> has an action of <paramref name="cost"/> in any round as he is now: one who is nauseated takes a
    /// move action only, one who is disabled, staggered or slowed no full-round action (CharacterController.RefreshActionLimits).
    /// </summary>
    private static bool CouldEverTake(CharacterController actor, ActionCostType cost)
    {
        actor.RefreshActionLimits();
        return cost == ActionCostType.Free || (!actor.Actions.MoveActionOnly && (cost != ActionCostType.FullRound || !actor.Actions.SingleActionOnly));
    }

    /// <summary>
    /// The rounds the action needs. An item still in the pack is retrieved with a move action (PHB p.141): in the round of a use that is
    /// a standard action, in a round before one that takes the whole round or that an actor with a single action a round takes.
    /// </summary>
    private int RoundsNeeded(ActionContext ctx)
    {
        if (ctx.CoreRequest is ArmorChange change)
            return DonArmorRules.ChangeRounds(WornArmor(ctx.Actor), change);
        int rounds = Mathf.Max(1, LongCastingRounds(ctx));
        bool stored = ctx.Definition.Id == ActionIds.UseItem && ItemUseRules.MustBeInHand(ItemUseRules.KindOf(ctx.Item)) && !ctx.Actor.IsHoldingRetrievedItem(ctx.Item);
        if (!stored)
            return rounds;
        ActionCostType cost = GetItemUseCost(ctx.Actor, ctx.Item, ctx.Variant == ItemUseRules.VariantAdminister);
        ctx.Actor.RefreshActionLimits();
        return rounds > 1 || cost == ActionCostType.FullRound || (cost != ActionCostType.Free && ctx.Actor.Actions.SingleActionOnly) ? rounds + 1 : rounds;
    }

    // ── One round of it ─────────────────────────────────────────────────

    /// <summary>
    /// The actor's round, in reach of the target: a fresh turn, then the executor to its end, as an NPC's action runs (RunAIActionNow), and
    /// what a disabled actor pays for the strain (PHB p.145). Nothing is spent when the round refuses it.
    /// </summary>
    private ActionOutcome PlayOneRound(ActionContext ctx, CastChoices choices)
    {
        var o = new ActionOutcome();
        // Every cast ends with the check for the fight's end. After a fight it answers at once; but a game begins in the phase of a
        // turn, and there it would declare a victory over whatever foe was last on the field.
        TurnPhase phase = CurrentPhase;
        CurrentPhase = TurnPhase.CombatOver;
        _campChoices = choices ?? new CastChoices();
        ActorOutOfFight = ctx.Actor;
        try
        {
            using TurnDurations.AnchorScope noCount = TurnDurations.AtRoundBoundary(); // there is no turn order to count by
            InReach(ctx, () =>
            {
                string refusal = RefusalThisRound(ctx, choices, out _);
                if (refusal != null)
                {
                    o.Refuse(Legality.Refused(LegalityBar.Other, refusal));
                    return true;
                }
                ActionCosts.Snapshot before = ActionCosts.Take(ctx.Actor);
                RunToItsEnd(ctx.Definition.Executor.Execute(ctx, o), ctx);
                FinishActionOutcome(ctx, o, before);
                SettleStrenuousDamage(ctx.Actor);
                return true;
            });
        }
        finally
        {
            _campChoices = null;
            ActorOutOfFight = null;
            CurrentPhase = phase;
        }
        return o;
    }

    /// <summary>
    /// Begins the actor's round and says why the action cannot be taken in it, or null. A scroll's or wand's cast is asked too,
    /// before the item is touched. <paramref name="cast"/> is the cast it would make, if it makes one.
    /// </summary>
    private string RefusalThisRound(ActionContext ctx, CastChoices choices, out SpellCastRequest cast)
    {
        cast = ctx.CoreRequest as SpellCastRequest;
        CharacterController actor = ctx.Actor;
        actor.StartNewTurn();
        actor.Spellcasting?.ResetQuickenedSpellTracking();
        if (ThreatSystem.GetActionAoOProvokers(actor, GetAllCharacters()).Count > 0)
            return "Foes are too near."; // the skirmish has them on the field before its fight begins
        // Each round of a casting of more than a round is a full-round action, from an item too (PHB p.174; DMG p.213).
        if (LongCastingRounds(ctx) > 0 && !actor.Actions.HasFullRoundAction)
            return $"{actor.Stats.CharacterName} can take no full-round action now, and each round of this casting is one.";
        if (cast != null)
            return RefusalOfCast(cast);
        Legality legal = ctx.Definition.Executor.CanExecute(ctx);
        SpellData spell = SpellCastBy(ctx);
        if (legal.Ok && spell != null && ItemUseOpensCast(ctx.Item))
        {
            CastSourceKind kind = ctx.Item.IsScroll ? CastSourceKind.Scroll : CastSourceKind.Wand;
            cast = BuildItemCastRequest(actor, ctx.Item, ctx.InventoryIndex, spell, kind, ctx.Target, ctx.CoreRequest as AreaPlacement, out _);
            return cast == null ? $"{ctx.Item.Name} would help nobody now." : RefusalOfCast(SpellCastRequest.ForCamp(cast, choices));
        }
        return legal.Ok ? null : Sentence(legal.Reason);
    }

    /// <summary>Why the cast core would refuse <paramref name="request"/> now, in the words of its log line, or null.</summary>
    private string RefusalOfCast(SpellCastRequest request)
    {
        CastOutcome refusal = CheckLegality(request);
        if (refusal.Kind != CastOutcomeKind.Refused)
            return null;
        CastOutcome component = CheckCastComponentLegality(request);
        if (component != null && component.Reason == refusal.Reason)
            return Sentence(SpellComponentRules.DescribeRefusal(request.Caster.Stats.CharacterName, request.Spell.Name, refusal.Reason, refusal.Detail));
        return Sentence(string.IsNullOrEmpty(refusal.Detail) ? DescribeCasterRefusal(request, refusal) : refusal.Detail);
    }

    /// <summary>
    /// Runs <paramref name="act"/> with the actor beside the target when a touch or the spell's range does not reach it from where he
    /// stands, for both are measured on the grid, and puts whoever moved back. Without room beside either of them they stay
    /// where they are, and the range decides.
    /// </summary>
    private T InReach<T>(ActionContext ctx, Func<T> act)
    {
        CharacterController actor = ctx.Actor, target = ctx.Target;
        SpellData spell = SpellCastBy(ctx);
        int reach = spell != null ? Mathf.Max(1, spell.GetRangeSquaresForCasterLevel(1)) : 1;
        if (target == null || target == actor || actor.GetMinimumDistanceToTarget(target, chebyshev: true) <= reach)
            return act();
        Vector2Int actorSquare = actor.GridPosition, targetSquare = target.GridPosition;
        CharacterController moved = StepBeside(actor, target) ? actor : StepBeside(target, actor) ? target : null;
        try
        {
            return act();
        }
        finally
        {
            if (moved != null)
                PutBack(moved, moved == actor ? actorSquare : targetSquare);
        }
    }

    private bool StepBeside(CharacterController mover, CharacterController other)
    {
        if (Grid == null)
            return false;
        int size = mover.GetVisualSquaresOccupied(), otherSize = other.GetVisualSquaresOccupied();
        for (int x = -size; x <= otherSize; x++)
            for (int y = -size; y <= otherSize; y++)
            {
                SquareCell cell = Grid.GetCell(other.GridPosition + new Vector2Int(x, y));
                if (cell == null || !Grid.CanPlaceCreature(cell.Coords, size, mover))
                    continue;
                mover.MoveToCell(cell, markAsMoved: false, forced: true);
                return true;
            }
        return false;
    }

    private void PutBack(CharacterController c, Vector2Int square)
    {
        SquareCell cell = Grid.GetCell(square);
        if (cell != null)
        {
            c.MoveToCell(cell, markAsMoved: false, forced: true);
        }
        else
        {
            // He came from off the field, as a caster who is hired does.
            Grid.ClearCreatureOccupancy(c);
            c.GridPosition = square;
        }
        c.UpdateInvisibilityMovementState(false); // the next fight does not begin with him on the move (PHB p.245)
    }

    /// <summary>A rule's reason as the player reads it: a capital letter and a full stop.</summary>
    private static string Sentence(string reason)
        => string.IsNullOrEmpty(reason) ? "It cannot be done now." : char.ToUpperInvariant(reason[0]) + reason.Substring(1).TrimEnd('.') + ".";
}
