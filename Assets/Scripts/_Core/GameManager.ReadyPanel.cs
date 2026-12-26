using System.Collections.Generic;
using DND35.Magic;
using UnityEngine;

/// <summary>
/// GameManager partial class: the PC's Ready panel (combat basics step 17, design choice D1; PHB p.160). The Ready button
/// asks for the action, the trigger (T1-T4) and the watched creature, then runs the catalog's ready entry through
/// RunPlayerAction, the same entry the AI (AiReadyChoice) and the harness run. The rule and the trigger points are in
/// Combat/Actions/Executors/GameManager.ReadyAction.cs (no UI there: ActionCatalogTests' executor source scan).
/// </summary>
public partial class GameManager
{
    // ── The PC's Ready panel (combat basics step 17, design choice D1) ─────────────────────────────────────────────────

    /// <summary>The Ready list's attack option.</summary>
    public const string ReadyAttackLabel = "Attack";
    /// <summary>The Ready list's counterspell option (PHB p.170).</summary>
    public const string ReadyCounterspellLabel = "Counterspell";
    /// <summary>The Ready list's prefix of a readied spell ("Cast magic missile").</summary>
    public const string ReadyCastLabelPrefix = "Cast ";
    /// <summary>The trigger list's options, T1-T4 (Q3's default).</summary>
    public const string ReadyT1Label = "When an enemy enters a square I threaten";
    public const string ReadyT2Label = "When a creature casts a spell";
    public const string ReadyT3Label = "When a creature attacks";
    public const string ReadyT4Label = "When a creature moves";
    /// <summary>The watched-creature list's option for any enemy (T2 and T3 with an attack or a spell).</summary>
    public const string ReadyAnyEnemyLabel = "Any enemy";

    /// <summary>
    /// The Ready button (combat basics step 17, D1; PHB p.160): the action to ready (an attack, a spell the PC can ready,
    /// ReadyRules.SpellTemplateRefusal, or a counterspell), then the trigger (T1-T4: T1 only when the PC threatens a
    /// square; a counterspell waits for a spell, PHB p.170), then the creature watched where the trigger names one (any
    /// enemy for T2 and T3 with an attack or a spell; T4 and a counterspell name one). The last pick runs the catalog's
    /// ready entry through <see cref="RunPlayerAction"/> with the ReadiedAction as its request (ReadyActionExecutor checks
    /// it, ReadyRules.TemplateRefusal), the same entry the AI and the harness run.
    /// </summary>
    public void OnReadyButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
            return;
        ActionDefinition def = ActionCatalog.Get(ActionIds.Ready);
        Legality start = def != null && def.Executor != null ? def.Executor.CanStart(pc) : Legality.Refused(LegalityBar.Other, "no executor");
        if (!start.Ok)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} cannot ready an action now ({start.Reason})."));
            ShowActionChoices();
            return;
        }

        var kinds = new List<ReadiedActionKind>();
        var spells = new List<SpellData>();
        var labels = new List<string>();
        if (pc.CanAttack())
        {
            kinds.Add(ReadiedActionKind.Attack);
            spells.Add(null);
            labels.Add(ReadyAttackLabel);
        }
        foreach (SpellData spell in ReadySpellChoices(pc))
        {
            kinds.Add(ReadiedActionKind.CastSpell);
            spells.Add(spell);
            labels.Add(ReadyCastLabelPrefix + spell.Name);
        }
        if (ReadyRules.TemplateRefusal(pc, new ReadiedAction { Trigger = ReadyTrigger.CreatureCasts, Kind = ReadiedActionKind.Counterspell, Watched = FirstLivingEnemyOf(pc) }).Ok)
        {
            kinds.Add(ReadiedActionKind.Counterspell);
            spells.Add(null);
            labels.Add(ReadyCounterspellLabel);
        }
        if (labels.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} has no action to ready."));
            ShowActionChoices();
            return;
        }

        CombatUI?.ShowPickUpItemSelection(
            actorName: pc.Stats.CharacterName,
            itemOptions: labels,
            onSelect: index =>
            {
                if (index < 0 || index >= kinds.Count)
                {
                    ShowActionChoices();
                    return;
                }
                var readied = new ReadiedAction { Kind = kinds[index], Spell = spells[index] };
                if (readied.Kind == ReadiedActionKind.Counterspell)
                {
                    readied.Trigger = ReadyTrigger.CreatureCasts;
                    ShowReadyWatchedChoice(pc, readied);
                }
                else
                {
                    ShowReadyTriggerChoice(pc, readied);
                }
            },
            onCancel: () => ShowActionChoices(),
            titleOverride: "Ready",
            bodyOverride: $"{pc.Stats.CharacterName} readies an action to take when its trigger comes, before its next turn (PHB p.160). The action:");
    }

    /// <summary>The spells <paramref name="pc"/> can ready now (ReadyRules.SpellTemplateRefusal), one entry per spell.</summary>
    private static List<SpellData> ReadySpellChoices(CharacterController pc)
    {
        var list = new List<SpellData>();
        SpellcastingComponent comp = pc != null ? pc.Spellcasting : null;
        List<SpellData> castable = comp != null && comp.CanCastSpells ? comp.GetCastablePreparedSpells() : null;
        if (castable == null)
            return list;
        var seen = new HashSet<string>();
        foreach (SpellData spell in castable)
        {
            if (spell == null || string.IsNullOrEmpty(spell.SpellId) || !seen.Add(spell.SpellId))
                continue;
            if (ReadyRules.SpellTemplateRefusal(pc, spell).Ok)
                list.Add(spell);
        }
        return list;
    }

    /// <summary>The first enemy that <paramref name="pc"/> may be offered to watch (the counterspell option's probe).</summary>
    private CharacterController FirstLivingEnemyOf(CharacterController pc)
    {
        foreach (CharacterController c in ReadyWatchChoices(pc))
            return c;
        return null;
    }

    /// <summary>
    /// The creatures a readied action can watch: <paramref name="pc"/>'s living enemies in the fight, in initiative order, followed in the surprise round by the
    /// unaware, which have not rolled yet. Under fair information those the initiative strip lists (PartyView.StripName, batch 17 step
    /// 22): one the party does not know of is left out, one that died unseen is not.
    /// </summary>
    internal List<CharacterController> ReadyWatchChoices(CharacterController pc)
    {
        var list = new List<CharacterController>();
        if (_turnService == null)
            return list;
        var fighters = new List<CharacterController>();
        foreach (TurnService.InitiativeEntry e in _turnService.InitiativeOrder)
            fighters.Add(e?.Character);
        fighters.AddRange(_turnService.Surprised);
        foreach (CharacterController c in fighters)
        {
            if (PartyView.StripName(c) == null || c.IsRemovedFromPlay || ReferenceEquals(c, pc) || list.Contains(c))
                continue;
            if (TeamUtility.IsEnemy(pc, c))
                list.Add(c);
        }
        return list;
    }

    /// <summary>The Ready panel's second list: the trigger (T1 only when the PC threatens a square, PHB p.137).</summary>
    private void ShowReadyTriggerChoice(CharacterController pc, ReadiedAction readied)
    {
        var triggers = new List<ReadyTrigger>();
        var labels = new List<string>();
        if (ReadyRules.ThreatensAnySquare(pc))
        {
            triggers.Add(ReadyTrigger.EnemyEntersThreatenedSquare);
            labels.Add(ReadyT1Label);
        }
        triggers.Add(ReadyTrigger.CreatureCasts);
        labels.Add(ReadyT2Label);
        triggers.Add(ReadyTrigger.CreatureAttacks);
        labels.Add(ReadyT3Label);
        triggers.Add(ReadyTrigger.CreatureMoves);
        labels.Add(ReadyT4Label);

        CombatUI?.ShowPickUpItemSelection(
            actorName: pc.Stats.CharacterName,
            itemOptions: labels,
            onSelect: index =>
            {
                if (index < 0 || index >= triggers.Count)
                {
                    ShowActionChoices();
                    return;
                }
                readied.Trigger = triggers[index];
                if (readied.Trigger == ReadyTrigger.EnemyEntersThreatenedSquare)
                    RunPlayerReady(pc, readied);
                else
                    ShowReadyWatchedChoice(pc, readied);
            },
            onCancel: () => ShowActionChoices(),
            titleOverride: "Ready: trigger",
            bodyOverride: $"{pc.Stats.CharacterName} will {DescribeReadiedKind(readied)}:");
    }

    /// <summary>The Ready panel's last list: the creature watched ("Any enemy" for T2 and T3 with an attack or a spell).</summary>
    private void ShowReadyWatchedChoice(CharacterController pc, ReadiedAction readied)
    {
        var watched = new List<CharacterController>();
        var labels = new List<string>();
        bool anyAllowed = readied.Kind != ReadiedActionKind.Counterspell
                          && (readied.Trigger == ReadyTrigger.CreatureCasts || readied.Trigger == ReadyTrigger.CreatureAttacks);
        if (anyAllowed)
        {
            watched.Add(null);
            labels.Add(ReadyAnyEnemyLabel);
        }
        foreach (CharacterController c in ReadyWatchChoices(pc))
        {
            watched.Add(c);
            labels.Add(PartyView.StripName(c));
        }
        if (watched.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} has no creature to watch."));
            ShowActionChoices();
            return;
        }

        CombatUI?.ShowPickUpItemSelection(
            actorName: pc.Stats.CharacterName,
            itemOptions: labels,
            onSelect: index =>
            {
                if (index < 0 || index >= watched.Count)
                {
                    ShowActionChoices();
                    return;
                }
                readied.Watched = watched[index];
                RunPlayerReady(pc, readied);
            },
            onCancel: () => ShowActionChoices(),
            titleOverride: "Ready: creature",
            bodyOverride: readied.Kind == ReadiedActionKind.Counterspell
                ? $"{pc.Stats.CharacterName} will counter the spell of (PHB p.170):"
                : $"{pc.Stats.CharacterName} watches:");
    }

    /// <summary>The panel's last pick: the catalog's ready entry with <paramref name="readied"/> as its request.</summary>
    private void RunPlayerReady(CharacterController pc, ReadiedAction readied)
    {
        ActionContext ctx = ActionContext.For(ActionIds.Ready, pc, ActorSource.Ui);
        ctx.CoreRequest = readied;
        ctx.Spell = readied.Spell;
        RunPlayerAction(ctx);
    }

    private static string DescribeReadiedKind(ReadiedAction readied)
        => readied.Kind == ReadiedActionKind.Attack ? "attack"
            : readied.Kind == ReadiedActionKind.Counterspell ? "counterspell"
            : "cast " + (readied.Spell != null ? readied.Spell.Name : "a spell");
}
