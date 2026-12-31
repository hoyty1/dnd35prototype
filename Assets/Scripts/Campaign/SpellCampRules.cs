using DND35e.Identifiers;

/// <summary>
/// Which spells a screen between fights offers, and which choices a spell needs before it is cast there (gameplay loop step 30).
/// What the rules allow is not decided here: GameManager.RunOutOfFight casts any spell the cast core lets through.
/// </summary>
public static class SpellCampRules
{
    public static bool IsUseful(SpellData spell) => WhyNotOffered(spell) == null;

    /// <summary>
    /// Why <paramref name="spell"/> is not offered between fights, as the player reads it, or null: healing, protection, a cure or
    /// a help for a member of the party is, read off the spell's data.
    /// </summary>
    public static string WhyNotOffered(SpellData spell)
    {
        if (spell == null || spell.IsPlaceholder)
            return "This spell does nothing in the game yet.";
        switch (spell.SpellId)
        {
            case SpellNames.IMBUE_WITH_SPELL_ABILITY:
            case SpellNames.WISH:
                return "What it needs to know cannot be chosen here yet.";
            case SpellNames.RESURRECTION: // no cast reaches the dead (GameManager.CheckCastCasterLegality) before raising them is built
                return "Nobody can be raised from the dead yet.";
            case SpellNames.PASSWALL: // these two only write a line in the log
            case SpellNames.SHRINK_ITEM:
                return "This spell does nothing in the game yet.";
            case SpellNames.LESSER_GLOBE_OF_INVULNERABILITY: // it does not move with the caster (PHB p.236)
            case SpellNames.GLOBE_OF_INVULNERABILITY:
                return "It stays on this field.";
        }
        switch (spell.EffectType)
        {
            case SpellEffectType.Healing:
            case SpellEffectType.Buff:
            case SpellEffectType.Illusion:
            case SpellEffectType.Divination:
            case SpellEffectType.Dispel:
            case SpellEffectType.Utility:
                break;
            case SpellEffectType.Summon:
                return "A summoned creature is gone before the next fight.";
            default:
                return "It is of use in a fight only.";
        }
        // An area that helps the party is centred on the caster (Bless, Prayer); any other one lies on a field that the party leaves.
        if (AoESystem.RoutesToArea(spell) && spell.AoEFilter != AoETargetFilter.AlliesOnly && spell.TargetType != SpellTargetType.Self)
            return "It stays on this field.";
        if (spell.DurationType == DurationType.Concentration)
            return "It lasts only while the caster concentrates.";
        if (spell.EffectType == SpellEffectType.Buff && spell.DurationType == DurationType.Instantaneous)
            return "It leaves nothing that lasts.";
        return null;
    }

    /// <summary>The choice of the caster that <paramref name="spell"/> needs and <paramref name="choices"/> lacks, in the player's words, or null.</summary>
    public static string MissingChoice(SpellData spell, CastChoices choices)
    {
        if (spell == null)
            return null;
        choices ??= new CastChoices();
        switch (spell.SpellId)
        {
            case SpellNames.RESIST_ENERGY:
            case SpellNames.PROTECTION_FROM_ENERGY:
                return choices.Energy.HasValue ? null : "an energy type";
            case SpellNames.FIRE_SHIELD:
                return choices.FireShieldWarm.HasValue ? null : "a warm or a chill shield";
            case SpellNames.MAGIC_WEAPON:
                return choices.MagicWeaponItem != null ? null : "a weapon";
            case SpellNames.GREATER_MAGIC_WEAPON:
                return choices.GreaterMagicWeaponItem != null ? null : "a weapon";
            case SpellNames.KEEN_EDGE:
                return choices.KeenEdgeItem != null || choices.KeenEdgeIsAmmo ? null : "a weapon or ammunition";
            case SpellNames.ANIMATE_ROPE:
                return choices.AnimateRopeItem != null ? null : "a rope";
            case SpellNames.DISGUISE_SELF:
                return choices.DisguiseRace != null ? null : "a race";
            case SpellNames.ALTER_SELF:
                return choices.AlterSelfFormId != null ? null : "a form";
            case SpellNames.DIMENSION_DOOR:
                return choices.Destination.HasValue ? null : "a place to go to";
            case SpellNames.GREASE:
                return "a square, an object or an armor, which cannot be chosen here yet";
            case SpellNames.IMBUE_WITH_SPELL_ABILITY:
                return "the spells to give away, which cannot be chosen here yet";
            case SpellNames.WISH:
                return "a wish, which cannot be made here yet";
        }
        if (spell.EffectType == SpellEffectType.Summon || SummoningService.IsSummonMonsterSpell(spell) || SummoningService.IsSummonSwarmSpell(spell))
            return "a creature and a square, which cannot be chosen here yet";
        if (spell.EffectType == SpellEffectType.Wall || GameManager.IsAiUnaimableItemSpell(spell))
            return "a place for it, which cannot be chosen here yet";
        return null;
    }
}
