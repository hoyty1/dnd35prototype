using System;

/// <summary>
/// Wards against control and the control links they suppress (batch 15 step 17; SPL-137, SPL-140, R15, DC5). One pure
/// rule for every creature, PC or NPC: no dice, no log.
///
/// PHB p.266 (Protection from Evil, second effect): the barrier blocks any attempt to exercise mental control over the
/// warded creature: enchantment (charm) effects and enchantment (compulsion) effects that grant the caster ongoing
/// control over it. This works regardless of alignment, so it holds against a source of any alignment, and the mirrored spells
/// (Protection from Good, Law and Chaos, PHB p.266-267) and every Magic Circle (PHB p.249-250, its area granting the
/// protection spell's effects) do the same. The ward does not stop such an effect from targeting the creature: it
/// suppresses the effect while the ward lasts, and if the ward ends before the effect, the controller can command the
/// creature again (explicit RAW, R15). So a control effect is applied as usual (its save, its duration running on) and
/// every reader of the control asks <see cref="IsSuppressed"/>: the charm link (CharmRules), the charmed behaviour, the
/// control link (<see cref="ActiveController"/>) and the combat-end control predicate (CombatEndRules).
///
/// Which effects grant ongoing control is <see cref="SpellData.BlockedByProtectionFromAlignment"/>: Charm Person, Charm
/// Monster, Dominate Person, Dominate Animal, Command Undead and Command Plants (the two PHB p.211 command spells alike,
/// whatever their school, and over a mindless subject too). Sleep, Hold Person, Hold Monster, Deep Slumber and Hypnotism
/// compel the subject but give no one control over it, so the ward does not touch them (audit of 2026-11-30). Only spells
/// are covered: a control effect that is not a spell (a harpy's Captivating Song, MM p.150; a Su domination) is not
/// suppressed yet (filed).
///
/// DC5 (design choice, the owner may overrule): a dominated or commanded creature keeps its side; it only refuses to
/// act against its controller (<see cref="IsControlledBy"/>, read with the charm link by CharmRules.RefusesToHarm).
/// Team switching is not built (filed).
/// </summary>
public static class ControlWardRules
{
    /// <summary>
    /// True when <paramref name="creature"/> is under a ward against mental control: a Protection from Evil, Good, Law or
    /// Chaos on it, or a Magic Circle whose area covers it, whatever its alignment (PHB p.266, p.249).
    /// </summary>
    public static bool IsWardedAgainstControl(CharacterController creature) => IsWardedAgainstControl(creature, out _);

    /// <inheritdoc cref="IsWardedAgainstControl(CharacterController)"/>
    public static bool IsWardedAgainstControl(CharacterController creature, out string wardName)
    {
        wardName = null;
        if (creature == null)
            return false;
        // The control block holds against any source, so any alignment asks the same question.
        AlignmentProtectionBenefits ward = AlignmentProtectionRules.GetBenefitsAgainst(creature, Alignment.TrueNeutral);
        if (!ward.BlocksMentalControl)
            return false;
        wardName = string.IsNullOrEmpty(ward.WardSpellName) ? "Protection from Alignment" : ward.WardSpellName;
        return true;
    }

    /// <summary>True for a spell that grants ongoing control, the kind the ward suppresses (<see cref="SpellData.BlockedByProtectionFromAlignment"/>).</summary>
    public static bool GrantsOngoingControl(SpellData spell) => spell != null && spell.BlockedByProtectionFromAlignment;

    /// <summary>The same test by spell id (a condition's or a control link's source); an unknown id is no control spell.</summary>
    public static bool GrantsOngoingControl(string spellId)
        => !string.IsNullOrWhiteSpace(spellId) && GrantsOngoingControl(SpellDatabase.GetSpellQuiet(spellId));

    /// <summary>True when <paramref name="spell"/> would take hold of <paramref name="target"/> only suppressed: it grants ongoing control and the target is warded.</summary>
    public static bool WouldSuppress(CharacterController target, SpellData spell)
        => GrantsOngoingControl(spell) && IsWardedAgainstControl(target);

    /// <summary>
    /// True when a control effect from <paramref name="sourceSpellId"/> on <paramref name="controlled"/> is suppressed
    /// now: it grants ongoing control and the creature is warded. It resumes, if its own duration has not run out, as soon
    /// as the ward ends (R15, PHB p.266).
    /// </summary>
    public static bool IsSuppressed(CharacterController controlled, string sourceSpellId)
        => GrantsOngoingControl(sourceSpellId) && IsWardedAgainstControl(controlled);

    /// <summary>The source spell of a Charmed condition: the condition's source id, else its charm payload's spell.</summary>
    public static string CharmSourceSpellId(string conditionSourceId, object conditionData)
    {
        if (!string.IsNullOrWhiteSpace(conditionSourceId))
            return conditionSourceId;
        return conditionData is CharmedConditionData charm ? charm.SourceSpellId : null;
    }

    /// <summary>
    /// The creature that controls <paramref name="controlled"/> through an active control link (Dominate Person, Dominate
    /// Animal, Command Undead, Command Plants: CharacterController.ActiveCommandUndeadEffect), or null: none, or one a
    /// ward suppresses now.
    /// </summary>
    public static CharacterController ActiveController(CharacterController controlled)
    {
        if (controlled == null)
            return null;
        CommandUndeadEffectData link = controlled.ActiveCommandUndeadEffect;
        if (link == null || !link.IsActive || link.Caster == null || link.Caster == controlled)
            return null;
        return IsSuppressed(controlled, link.SourceSpellId) ? null : link.Caster;
    }

    /// <summary>True when <paramref name="controlled"/> obeys <paramref name="candidate"/> through an active, unsuppressed control link.</summary>
    public static bool IsControlledBy(CharacterController controlled, CharacterController candidate)
        => candidate != null && controlled != null && controlled != candidate && ActiveController(controlled) == candidate;

    /// <summary>True when <paramref name="controlled"/> carries a control link that a ward suppresses now.</summary>
    public static bool HasSuppressedControlLink(CharacterController controlled)
    {
        CommandUndeadEffectData link = controlled != null ? controlled.ActiveCommandUndeadEffect : null;
        return link != null && link.IsActive && link.Caster != null && IsSuppressed(controlled, link.SourceSpellId);
    }

    /// <summary>
    /// True when <paramref name="creature"/> carries control that a ward suppresses now: a suppressed control link or a
    /// Charmed condition among <paramref name="activeConditions"/> whose source spell a ward suppresses. A charm whose
    /// charmer is gone holds nobody, ward or not (gameplay loop step 28, R13).
    /// </summary>
    public static bool HasSuppressedControl(CharacterController creature, System.Collections.Generic.List<ConditionService.ActiveCondition> activeConditions)
    {
        if (creature == null)
            return false;
        if (HasSuppressedControlLink(creature))
            return true;
        if (activeConditions == null || !IsWardedAgainstControl(creature))
            return false;
        for (int i = 0; i < activeConditions.Count; i++)
        {
            ConditionService.ActiveCondition condition = activeConditions[i];
            if (condition == null || ConditionRules.Normalize(condition.Type) != CombatConditionType.Charmed)
                continue;
            if (!condition.SourceGone && GrantsOngoingControl(CharmSourceSpellId(condition.SourceId, condition.Data)))
                return true;
        }
        return false;
    }

    /// <summary>
    /// One round of <paramref name="controlled"/>'s control link passes when its duration anchor passes
    /// <paramref name="ticksForAnchor"/> (null: always): the link's own clock, like every other duration (TurnDurations,
    /// PHB p.138, CMB-006; Command Undead and Dominate Person last 1 day per level, PHB p.211, p.224; Dominate Animal 1
    /// round per level). A link whose duration runs out is removed and returned; otherwise null (SPL-140, batch 15 step
    /// 17). A suppressed link ticks too: the ward suppresses the control, not its duration (PHB p.266).
    /// </summary>
    public static CommandUndeadEffectData TickControlLink(CharacterController controlled, Func<CharacterController, bool> ticksForAnchor)
    {
        CommandUndeadEffectData link = controlled != null ? controlled.ActiveCommandUndeadEffect : null;
        if (link == null || !link.IsActive)
            return null;
        if (ticksForAnchor != null && !ticksForAnchor(link.DurationAnchor))
            return null;
        if (link.TickRound())
            return null;
        controlled.RemoveCommandUndeadEffect();
        return link;
    }

    /// <summary>The refusal text of an act against the controller (DC5; PHB p.224, p.211).</summary>
    public static string Refusal(CharacterController controlled, CharacterController controller)
        => $"{Name(controlled)} is controlled by {Name(controller)} and makes no attack on its controller (PHB p.224, p.211; DC5)";

    /// <summary>The log line of a control effect that takes hold of a warded creature only suppressed, or null.</summary>
    public static string SuppressionNote(CharacterController target, SpellData spell)
    {
        if (!GrantsOngoingControl(spell) || !IsWardedAgainstControl(target, out string ward))
            return null;
        return $"{Name(target)} is warded by {ward}: the {spell.Name} is suppressed while the ward lasts and takes hold if the ward ends first (PHB p.266).";
    }

    private static string Name(CharacterController c) => c != null && c.Stats != null ? c.Stats.CharacterName : "the creature";
}
