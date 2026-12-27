using System;
using System.Collections.Generic;

/// <summary>The full-round actions a creature may start with a standard action and complete next round (PHB p.142).</summary>
public enum StartedFullRoundKind
{
    /// <summary>Loading a weapon whose load is a full-round action (the heavy crossbow, PHB p.114-115).</summary>
    Reload,
    /// <summary>A coup de grace on an adjacent helpless foe (PHB p.153, DMG p.301).</summary>
    CoupDeGrace,
    /// <summary>Casting a spell whose casting action is a full round (a 1-round casting time, PHB p.174; a spontaneous metamagic cast, PHB p.88).</summary>
    CastSpell
}

/// <summary>
/// A full-round action a creature started with a standard action (PHB p.142, Start/Complete Full-Round Action; combat
/// basics step 22, CMB-278): held on the creature (CharacterController.StartedFullRound) until it is completed on the
/// creature's next turn with another standard action, or lost. What it names is fixed when it starts: the weapon to load,
/// the helpless foe to coup de grace, the spell (a clone), its metamagic and the slot kind and class it is cast from.
/// </summary>
public sealed class StartedFullRoundAction
{
    public StartedFullRoundKind Kind;
    /// <summary>The coup de grace's helpless foe; null for the others.</summary>
    public CharacterController Target;
    /// <summary>The weapon being loaded; null for the others.</summary>
    public ItemData Weapon;
    /// <summary>The spell being cast (a clone, SpellCastRequest.CloneForCast); null for the others.</summary>
    public SpellData Spell;
    /// <summary>The cast's metamagic (a clone), or null.</summary>
    public MetamagicData Metamagic;
    /// <summary>The cast's slot kind: PreparedSlot or SpontaneousSlot.</summary>
    public CastSourceKind SourceKind = CastSourceKind.PreparedSlot;
    /// <summary>The class the spell is cast as (CastSource.CastingClass), or null.</summary>
    public string CastingClass;
    /// <summary>The round the action was started in (GameManager.CurrentRoundNumber).</summary>
    public int StartedRound;
    /// <summary>
    /// True once the creature's next turn has begun (StartedFullRoundRules.AtTurnStart): the action may be completed only
    /// then, and it is lost at the end of that turn if it was not.
    /// </summary>
    public bool CompletionTurnReached;

    /// <summary>The executor's variant word of this kind (<see cref="StartedFullRoundRules.ReloadVariant"/> and the others).</summary>
    public string Variant => StartedFullRoundRules.VariantOf(Kind);

    /// <summary>The cast source the started casting is made from (its kind and class).</summary>
    public CastSource Source => new CastSource { Kind = SourceKind, CastingClass = CastingClass };

    public string Describe()
    {
        switch (Kind)
        {
            case StartedFullRoundKind.Reload:
                return "loading " + (Weapon != null ? Weapon.Name : "a weapon");
            case StartedFullRoundKind.CoupDeGrace:
                return "a coup de grace on " + (Target != null && Target.Stats != null ? Target.Stats.CharacterName : "a helpless foe");
            default:
                string mm = Metamagic != null && Metamagic.HasAnyMetamagic ? Metamagic.GetDisplayName() + " " : "";
                return "casting " + mm + (Spell != null ? Spell.Name : "a spell");
        }
    }
}

/// <summary>
/// Start/Complete Full-Round Action (PHB p.142; combat basics step 22, CMB-278 narrowed, SPL-168): a creature may spend a
/// standard action to start a full-round action and complete it in the following round with another standard action;
/// never a full attack, a charge, a run or a withdraw. Three such actions are built: loading a heavy crossbow (a full-round
/// load, PHB p.114-115), a coup de grace (PHB p.153) and casting a spell whose casting action is a full round from a slot
/// or a spontaneous spell (PHB p.174, p.88). One rule for PCs and NPCs: the catalog's start entry
/// (ActionIds.StartFullRound, StartFullRoundActionExecutor) starts one; the completion is the action itself, which costs
/// a standard action when it completes the started one (ReloadRules, the maneuver core's coup de grace cost,
/// CastActionRules.ActionRefusal and the cast core's Cost stage).
///
/// RAW applied and delegated RAW readings (2026-12-20, docs/systems/RULES_COVERAGE.md 4.1):
/// - Who may start: a creature limited to a single action this turn (disabled, staggered, slowed:
///   ActionEconomy.SingleActionOnly), PHB p.142's own instance; a creature with its full turn takes the full-round action
///   itself (review of 2026-12-20: the wider reading let it start a provoking load or casting in a threatened square and
///   move away before completing it, which no rule allows; the casting provokes in the round it is begun, p.141, p.174).
/// - What it names is fixed at the start (the weapon, the helpless foe, the spell and its slot); the completion must match
///   it. A spell's other decisions (its target, area or summoned creature) are made at the completion, when it comes into
///   effect (PHB p.174).
/// - The start provokes nothing; the action provokes once, at the completing standard action where it is resolved (the
///   load, the blow, the casting), as the whole action would.
/// - A started casting is a casting in progress: its start ends a maintained concentration spell and dissipates a held
///   touch charge (PHB p.176, p.141), as any casting's start does; damage taken before the completion calls for a
///   Concentration check, DC 10 + the damage + the spell's level (PHB p.70, p.174), and a failure loses the spell (the slot
///   is spent); casting another spell meanwhile loses it (PHB p.176: no casting while concentrating on a casting); one
///   not completed on the next turn is lost with its slot (PHB p.174: the casting must go on without interruption). A
///   started load or coup de grace not completed on that turn simply lapses.
/// - Any started action is lost when the creature dies, drops out of the fight or gains a condition under which it can
///   take no action at all (ConditionRules.DeniesAllActions: asleep, paralyzed, stunned, dazed, petrified and the
///   others): the act cannot go on (<see cref="OnConditionApplied"/>), a casting with its slot. A started action is
///   cleared without loss when the fight ends (GameManager.RestorePartyAfterCombat, the encounter reset).
/// - Not built (CMB-278): a scroll or wand of a 1-round spell, a spontaneous conversion (a druid's summon nature's ally),
///   a spell-like ability, other full-round item uses, the start of a metamagic casting (a slot prepared with metamagic is
///   not offered), and the Concentration check of a nondamaging spell's distraction (PHB p.70).
/// </summary>
public static class StartedFullRoundRules
{
    public const string ReloadVariant = "reload";
    public const string CoupDeGraceVariant = "coup-de-grace";
    public const string CastVariant = "cast";

    public static string VariantOf(StartedFullRoundKind kind)
        => kind == StartedFullRoundKind.Reload ? ReloadVariant : kind == StartedFullRoundKind.CoupDeGrace ? CoupDeGraceVariant : CastVariant;

    /// <summary>
    /// Why <paramref name="actor"/> may not start a full-round action now, or Allowed: it must be its own turn, a standard
    /// action left, no compulsion deciding the turn, not grappling (PHB p.156 lists no such action) and no started action
    /// pending already.
    /// </summary>
    public static Legality ActorRefusal(CharacterController actor, TurnService turns)
    {
        if (actor == null || actor.Stats == null)
            return Legality.Refused(LegalityBar.Target, "no actor");
        if (CombatEndRules.IsOutOfFight(actor) || !actor.CanTakeTurnActions())
            return Legality.Refused(LegalityBar.Condition, actor.Stats.CharacterName + " is out of the fight");
        // Delegated RAW reading (1), 2026-12-20 (review): only a creature limited to a single action this turn (disabled,
        // staggered, slowed: ActionEconomy.SingleActionOnly) starts one; a creature with its full turn takes the full-round
        // action itself, so it cannot split a provoking load or casting around a move (PHB p.142's own instance; p.141,
        // p.174: a casting provokes in the round it is begun).
        if (actor.Actions == null || !actor.Actions.SingleActionOnly)
            return Legality.Refused(LegalityBar.Action, "only a creature limited to a single action (disabled, staggered, slowed) starts a full-round action (PHB p.142)");
        if (turns == null || !turns.IsCombatActive || turns.GetInitiative(actor) == null)
            return Legality.Refused(LegalityBar.Other, "not in an initiative order");
        if (!turns.IsCurrentTurnOf(actor) || turns.VacatedTurnOwner != null)
            return Legality.Refused(LegalityBar.Action, "only on its own turn");
        if (ConditionRules.DeniesAllActions(actor))
            return Legality.Refused(LegalityBar.Condition, "it can take no action");
        if (actor.IsGrappling())
            return Legality.Refused(LegalityBar.Condition, "a grappling creature can take only the grapple actions (PHB p.156)");
        if (!ActionCosts.CanAfford(actor, ActionCostType.Standard))
            return Legality.Refused(LegalityBar.Action, "starting a full-round action is a standard action (PHB p.142)");
        TurnCompulsion compulsion = actor.CurrentTurnStart != null ? actor.CurrentTurnStart.Compulsion : null;
        if (compulsion != null && (compulsion.ForcesTurn || compulsion.Confused != null || compulsion.ChoosesFlight))
            return Legality.Refused(LegalityBar.Compulsion, "a compulsion decides this turn");
        if (actor.StartedFullRound != null)
            return Legality.Refused(LegalityBar.Action, "it is already completing " + actor.StartedFullRound.Describe());
        return Legality.Allowed();
    }

    /// <summary>
    /// Why <paramref name="actor"/> may not start <paramref name="template"/>, or Allowed (the action's own conditions,
    /// apart from the full-round action it lacks): a load needs an unloaded weapon in hand whose load is a full-round
    /// action, ammunition and no pin (ReloadRules); a coup de grace an adjacent helpless foe it may coup de grace with the
    /// weapon in hand; a casting a spell whose casting action is a full round, from a prepared slot or a spontaneous spell
    /// it can still cast, with legal metamagic, its components and no Silence.
    /// </summary>
    public static Legality TemplateRefusal(CharacterController actor, StartedFullRoundAction template)
    {
        if (actor == null || actor.Stats == null)
            return Legality.Refused(LegalityBar.Target, "no actor");
        if (template == null)
            return Legality.Refused(LegalityBar.Other, "no full-round action named");
        switch (template.Kind)
        {
            case StartedFullRoundKind.Reload:
                return ReloadRefusal(actor, template.Weapon);
            case StartedFullRoundKind.CoupDeGrace:
                return CoupDeGraceRefusal(actor, template.Target);
            default:
                return CastRefusal(actor, template.Spell, template.Metamagic, template.Source);
        }
    }

    private static Legality ReloadRefusal(CharacterController actor, ItemData weapon)
    {
        ItemData main = actor.GetEquippedMainWeapon();
        if (main == null || !main.RequiresReload)
            return Legality.Refused(LegalityBar.Equipment, "no reloadable weapon equipped");
        if (weapon != null && !ReferenceEquals(weapon, main))
            return Legality.Refused(LegalityBar.Equipment, weapon.Name + " is not in hand");
        if (main.IsLoaded)
            return Legality.Refused(LegalityBar.Ammunition, main.Name + " is already loaded");
        if (actor.GetEffectiveReloadAction(main) != ReloadActionType.FullRound)
            return Legality.Refused(LegalityBar.Other, "loading " + main.Name + " is not a full-round action");
        if (actor.HasCondition(CombatConditionType.Pinned))
            return Legality.Refused(LegalityBar.Condition, "pinned creatures cannot reload");
        global::Inventory inv = actor.InventoryComp != null ? actor.InventoryComp.CharacterInventory : null;
        if (main.RequiresAmmoType != AmmunitionType.None && inv != null && !inv.HasAmmo(main.RequiresAmmoType))
            return Legality.Refused(LegalityBar.Ammunition, "no " + main.RequiresAmmoType + " ammunition to load");
        return Legality.Allowed();
    }

    private static Legality CoupDeGraceRefusal(CharacterController actor, CharacterController target)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return Legality.Refused(LegalityBar.Other, "no game");
        if (target == null || target.Stats == null || target.Stats.IsDead)
            return Legality.Refused(LegalityBar.Target, "no helpless foe named");
        if (actor.HasCondition(CombatConditionType.Turned) || actor.HasCondition(CombatConditionType.Pinned)
            || actor.HasCondition(CombatConditionType.Grappled))
            return Legality.Refused(LegalityBar.Condition, "it cannot deliver a coup de grace now");
        if (!gm.CanDeliverCoupDeGraceWithWeapon(actor, out string weaponReason))
            return Legality.Refused(LegalityBar.Equipment, weaponReason);
        if (!gm.GetAdjacentHelplessEnemiesForCoupDeGrace(actor).Contains(target))
            return Legality.Refused(LegalityBar.Target, target.Stats.CharacterName + " is no adjacent helpless foe it can coup de grace (PHB p.153)");
        return Legality.Allowed();
    }

    private static Legality CastRefusal(CharacterController actor, SpellData spell, MetamagicData metamagic, CastSource source)
    {
        if (spell == null)
            return Legality.Refused(LegalityBar.Other, "no spell named");
        // A slot prepared with metamagic (SpellcastingComponent.BuildPreparedMetamagicSlotSpell) is a metamagic casting,
        // whose start is not built (CMB-278): the started action could neither be completed by that slot's cast nor spend it.
        if (spell.IsPreparedMetamagicSlotSpell)
            return Legality.Refused(LegalityBar.Other, "a slot prepared with metamagic cannot be started (CMB-278)");
        SpellcastingComponent spellComp = actor.Spellcasting;
        if (spellComp == null)
            return Legality.Refused(LegalityBar.Resource, "no spellcasting");
        if (source == null || (source.Kind != CastSourceKind.PreparedSlot && source.Kind != CastSourceKind.SpontaneousSlot))
            return Legality.Refused(LegalityBar.Other, "only a casting from a slot or a spontaneous spell can be started (CMB-278)");
        if (CastActionRules.CastingAction(spell, metamagic, source) != CastActionCost.FullRound)
            return Legality.Refused(LegalityBar.Other, spell.Name + " is not cast as a full-round action");
        string metamagicRefusal = MetamagicSystem.ValidateMetamagicApplication(spell, metamagic, actor.Stats, source);
        if (metamagicRefusal != null)
            return Legality.Refused(LegalityBar.Resource, MetamagicSystem.DescribeRefusal(metamagicRefusal, actor.Stats.CharacterName, spell.Name, metamagic) ?? metamagicRefusal);
        bool canCast = metamagic != null && metamagic.HasAnyMetamagic
            ? spellComp.CanCastWithMetamagic(spell, metamagic, source.CastingClass)
            : spellComp.CanCastWithMetamagic(spell, null, source.CastingClass);
        if (!canCast)
            return Legality.Refused(LegalityBar.Resource, "no slot or spell per day left for " + spell.Name);
        if (SpellComponentRules.Refusal(actor, spell, source, out string missing) != null)
            return Legality.Refused(LegalityBar.Resource, "missing a component for " + spell.Name + (string.IsNullOrEmpty(missing) ? "" : " (" + missing + ")"));
        if (CastComponentRules.SilenceBlocks(actor, spell, metamagic, source))
            return Legality.Refused(LegalityBar.Condition, "silenced");
        return Legality.Allowed();
    }

    /// <summary>
    /// The full-round actions <paramref name="actor"/> could start now (the PC panel's list, the legal set's gate): a load of
    /// the weapon in hand, a coup de grace on each adjacent helpless foe, and each prepared or known spell whose casting
    /// action is a full round (no metamagic), each passing <see cref="TemplateRefusal"/>.
    /// </summary>
    public static List<StartedFullRoundAction> Candidates(CharacterController actor)
    {
        var list = new List<StartedFullRoundAction>();
        if (actor == null || actor.Stats == null)
            return list;

        ItemData main = actor.GetEquippedMainWeapon();
        if (main != null && main.RequiresReload)
        {
            var load = new StartedFullRoundAction { Kind = StartedFullRoundKind.Reload, Weapon = main };
            if (TemplateRefusal(actor, load).Ok)
                list.Add(load);
        }

        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            foreach (CharacterController foe in gm.GetAdjacentHelplessEnemiesForCoupDeGrace(actor))
            {
                var cdg = new StartedFullRoundAction { Kind = StartedFullRoundKind.CoupDeGrace, Target = foe };
                if (TemplateRefusal(actor, cdg).Ok)
                    list.Add(cdg);
            }
        }

        SpellcastingComponent spellComp = actor.Spellcasting;
        List<SpellData> castable = spellComp != null ? spellComp.GetCastablePreparedSpells() : null;
        if (castable != null)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (SpellData spell in castable)
            {
                // A slot prepared with metamagic is skipped (its start is not built, CMB-278), before the dedup, so a plain
                // copy of the same spell is still offered.
                if (spell == null || spell.IsPreparedMetamagicSlotSpell || string.IsNullOrEmpty(spell.SpellId) || !seen.Add(spell.SpellId))
                    continue;
                CastSource source = CastSource.ForSlot(spellComp, spell, null, null);
                var cast = new StartedFullRoundAction
                {
                    Kind = StartedFullRoundKind.CastSpell,
                    Spell = spell,
                    SourceKind = source.Kind,
                    CastingClass = source.CastingClass,
                };
                if (TemplateRefusal(actor, cast).Ok)
                    list.Add(cast);
            }
        }
        return list;
    }

    /// <summary>
    /// The template an executor context names: its CoreRequest when it is one, else built from the variant
    /// (<see cref="ReloadVariant"/>: the weapon in hand; <see cref="CoupDeGraceVariant"/>: the context's target;
    /// <see cref="CastVariant"/>: the context's spell, cast from the slot the shared rule picks, no metamagic).
    /// </summary>
    public static StartedFullRoundAction FromVariant(CharacterController actor, string variant, CharacterController target, SpellData spell)
    {
        if (actor == null)
            return null;
        switch (variant)
        {
            case ReloadVariant:
                return new StartedFullRoundAction { Kind = StartedFullRoundKind.Reload, Weapon = actor.GetEquippedMainWeapon() };
            case CoupDeGraceVariant:
                return new StartedFullRoundAction { Kind = StartedFullRoundKind.CoupDeGrace, Target = target };
            case CastVariant:
            {
                if (spell == null || spell.IsPreparedMetamagicSlotSpell)
                    return null;
                CastSource source = CastSource.ForSlot(actor.Spellcasting, spell, null, null);
                return new StartedFullRoundAction { Kind = StartedFullRoundKind.CastSpell, Spell = spell, SourceKind = source.Kind, CastingClass = source.CastingClass };
            }
            default:
                return null;
        }
    }

    /// <summary>The started action of <paramref name="actor"/> of <paramref name="kind"/> that may be completed now (its completion turn reached), or null.</summary>
    private static StartedFullRoundAction Completable(CharacterController actor, StartedFullRoundKind kind)
    {
        StartedFullRoundAction p = actor != null ? actor.StartedFullRound : null;
        return p != null && p.Kind == kind && p.CompletionTurnReached ? p : null;
    }

    /// <summary>
    /// True when loading <paramref name="weapon"/> now completes the load <paramref name="actor"/> started last round with
    /// a standard action left to complete it (PHB p.142): ReloadRules.Check allows it and GameManager.ActionCore_Reload
    /// pays the standard action.
    /// </summary>
    public static bool CompletesReload(CharacterController actor, ItemData weapon)
    {
        StartedFullRoundAction p = Completable(actor, StartedFullRoundKind.Reload);
        return p != null && weapon != null && ReferenceEquals(p.Weapon, weapon)
            && actor.Actions != null && actor.Actions.HasStandardAction;
    }

    /// <summary>
    /// True when a coup de grace on <paramref name="target"/> now completes the one <paramref name="actor"/> started last
    /// round, with a standard action left (PHB p.142): the maneuver core pays the standard action.
    /// </summary>
    public static bool CompletesCoupDeGrace(CharacterController actor, CharacterController target)
    {
        StartedFullRoundAction p = Completable(actor, StartedFullRoundKind.CoupDeGrace);
        return p != null && target != null && ReferenceEquals(p.Target, target)
            && actor.Actions != null && actor.Actions.HasStandardAction;
    }

    /// <summary>The helpless foe of the coup de grace <paramref name="actor"/> may complete now (a standard action left), or null.</summary>
    public static CharacterController CompletableCoupDeGraceTarget(CharacterController actor)
    {
        StartedFullRoundAction p = Completable(actor, StartedFullRoundKind.CoupDeGrace);
        return p != null && actor.Actions != null && actor.Actions.HasStandardAction ? p.Target : null;
    }

    /// <summary>
    /// True when casting <paramref name="spell"/> with <paramref name="metamagic"/> from <paramref name="source"/> now
    /// completes the casting <paramref name="caster"/> started last round (PHB p.142, p.174): the same spell, metamagic,
    /// slot kind and class. CastActionRules.ActionRefusal then allows it without the full-round action and the cast core's
    /// Cost stage charges a standard action (whose own test is CastActionRules.StandardActionRefusal).
    /// </summary>
    public static bool CompletesCast(CharacterController caster, SpellData spell, MetamagicData metamagic, CastSource source)
    {
        StartedFullRoundAction p = Completable(caster, StartedFullRoundKind.CastSpell);
        if (p == null || p.Spell == null || spell == null || source == null)
            return false;
        if (!string.Equals(p.Spell.SpellId, spell.SpellId, StringComparison.Ordinal))
            return false;
        if (source.Kind != p.SourceKind)
            return false;
        if (!string.IsNullOrEmpty(p.CastingClass) && !string.IsNullOrEmpty(source.CastingClass)
            && !string.Equals(p.CastingClass, source.CastingClass, StringComparison.OrdinalIgnoreCase))
            return false;
        return SameMetamagic(p.Metamagic, metamagic);
    }

    /// <summary>True when the two metamagic choices apply the same feats (and Heighten level); none equals none.</summary>
    public static bool SameMetamagic(MetamagicData a, MetamagicData b)
    {
        bool aNone = a == null || !a.HasAnyMetamagic;
        bool bNone = b == null || !b.HasAnyMetamagic;
        if (aNone || bNone)
            return aNone && bNone;
        return a.AppliedMetamagic.SetEquals(b.AppliedMetamagic) && a.HeightenToLevel == b.HeightenToLevel;
    }

    /// <summary>
    /// Stores <paramref name="template"/> on <paramref name="actor"/> as its started action (the start entry's core,
    /// after the standard action is paid): a cast's spell and metamagic are cloned so the database template is never kept.
    /// </summary>
    public static StartedFullRoundAction Begin(CharacterController actor, StartedFullRoundAction template, int round)
    {
        var started = new StartedFullRoundAction
        {
            Kind = template.Kind,
            Target = template.Target,
            Weapon = template.Kind == StartedFullRoundKind.Reload ? (template.Weapon ?? actor.GetEquippedMainWeapon()) : null,
            Spell = template.Spell != null ? SpellCastRequest.CloneForCast(template.Spell) : null,
            Metamagic = template.Metamagic != null && template.Metamagic.HasAnyMetamagic ? template.Metamagic.Clone() : null,
            SourceKind = template.SourceKind,
            CastingClass = template.CastingClass,
            StartedRound = round,
            CompletionTurnReached = false,
        };
        actor.StartedFullRound = started;
        return started;
    }

    /// <summary>The started action is completed (the completing action paid its standard action): it is no longer held.</summary>
    public static void Complete(CharacterController actor)
    {
        if (actor != null)
            actor.StartedFullRound = null;
    }

    /// <summary>
    /// At the start of <paramref name="actor"/>'s turn (CharacterController.StartNewTurn): the turn after the start is the
    /// completion turn; a started action whose completion turn has passed without its end-of-turn check (a turn the
    /// creature did not end normally) is lost now.
    /// </summary>
    public static void AtTurnStart(CharacterController actor)
    {
        StartedFullRoundAction p = actor != null ? actor.StartedFullRound : null;
        if (p == null)
            return;
        if (p.CompletionTurnReached)
            Lose(actor, "it was not completed on the following turn");
        else
            p.CompletionTurnReached = true;
    }

    /// <summary>At the end of <paramref name="actor"/>'s turn (GameManager.RunEndOfTurnEffects): a started action not completed on its completion turn is lost.</summary>
    public static void AtTurnEnd(CharacterController actor)
    {
        StartedFullRoundAction p = actor != null ? actor.StartedFullRound : null;
        if (p != null && p.CompletionTurnReached)
            Lose(actor, "it was not completed this turn");
    }

    /// <summary>
    /// <paramref name="actor"/> gained <paramref name="type"/> (CharacterController.ApplyConditionDirect, every condition
    /// site): a condition under which it can take no action at all (ConditionRules.DeniesAllActions: asleep, paralyzed,
    /// stunned, dazed, petrified, helpless and the others) loses its started action, since the act cannot go on (PHB p.174:
    /// a casting whose concentration is broken is lost, its slot spent; delegated RAW reading 2026-12-20).
    /// </summary>
    public static void OnConditionApplied(CharacterController actor, CombatConditionType type)
    {
        if (actor != null && actor.StartedFullRound != null && ConditionRules.DeniesAllActions(type))
            Lose(actor, "it became " + type.ToString().ToLowerInvariant());
    }

    /// <summary>
    /// The started action is lost (<paramref name="why"/>): a started casting loses its spell, whose slot or spell per day
    /// is spent (PHB p.174: losing concentration before the casting completes loses the spell); a load or coup de grace
    /// lapses with nothing more spent. Logged.
    /// </summary>
    public static void Lose(CharacterController actor, string why)
    {
        StartedFullRoundAction p = actor != null ? actor.StartedFullRound : null;
        if (p == null)
            return;
        actor.StartedFullRound = null;
        string name = actor.Stats != null ? actor.Stats.CharacterName : actor.name;
        CombatUI ui = GameManager.Instance != null ? GameManager.Instance.CombatUI : null;
        if (p.Kind == StartedFullRoundKind.CastSpell && p.Spell != null)
        {
            SpellcastingComponent spellComp = actor.Spellcasting;
            bool spent = spellComp != null && spellComp.CastWizardSpellWithMetamagic(p.Spell, p.Metamagic, p.CastingClass);
            ui?.ShowCombatLog(CombatLogHelper.Interrupted("💥", $"{PartyLog.Who(actor, name)}'s started casting of {p.Spell.Name} is lost ({why}); "
                + (spent ? "the spell is spent (PHB p.174)." : "no slot was left to spend.")));
            return;
        }
        ui?.ShowCombatLog(CombatLogHelper.Expired("⏰", $"{PartyLog.Who(actor, name)}'s started full-round action ({PartyLog.Naming(p.Target, p.Describe())}) lapses ({why})."));
    }
}
