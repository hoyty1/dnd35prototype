using System;
using DND35e.Identifiers;

/// <summary>
/// The swarm subtype's rules (MM p.316), one place for every caster, PC or NPC, and every swarm (batch 15 step 13,
/// docs/designs/npc_spellcasting_batch15.md R10; AI-059, CRE-007):
/// <list type="bullet">
/// <item>A swarm is immune to any spell or effect that targets a specific number of creatures, single-target spells
/// (rays included) among them, except a mind-affecting effect on a swarm that has an Intelligence score and a hive mind
/// (<see cref="IsImmuneToSpell"/>). The cast core's SwarmImmunity stage (GameManager.CastStageSwarmImmunity) applies it
/// to every single-target cast; the AI's target choice reads the same test.</item>
/// <item>A swarm's damage is set by its Hit Dice: 1-5 HD 1d6, 6-10 2d6, 11-15 3d6, 16-20 4d6, 21 or more 5d6
/// (<see cref="DamageDiceCount"/>, <see cref="RollDamage"/>).</item>
/// </list>
/// The +50% damage a swarm takes from area spells and effects (MM p.316) is not built (CRE-314). Targeted effects that
/// are not spells (a domain power's ward, bardic fascinate and the like) do not read this rule yet (CRE-315).
/// </summary>
public static class SwarmRules
{
    /// <summary>A swarm's damage die: a d6 (MM p.316).</summary>
    public const int DamageDieSides = 6;

    /// <summary>The DiceService context of a swarm's damage dice.</summary>
    public const string DamageDieContext = "swarm damage";

    /// <summary>The number of d6 a swarm of <paramref name="hitDice"/> Hit Dice deals (MM p.316): 1 to 5, at least 1.</summary>
    public static int DamageDiceCount(int hitDice)
    {
        if (hitDice <= 5) return 1;
        if (hitDice <= 10) return 2;
        if (hitDice <= 15) return 3;
        if (hitDice <= 20) return 4;
        return 5;
    }

    /// <summary>The swarm damage of <paramref name="hitDice"/> Hit Dice as text ("2d6").</summary>
    public static string DamageDiceText(int hitDice) => DamageDiceCount(hitDice) + "d" + DamageDieSides;

    /// <summary>The average swarm damage of <paramref name="hitDice"/> Hit Dice (3.5 per die).</summary>
    public static float AverageDamage(int hitDice) => DamageDiceCount(hitDice) * (DamageDieSides + 1) * 0.5f;

    /// <summary>
    /// Rolls <paramref name="swarm"/>'s damage by its Hit Dice (CharacterStats.GetHitDice; MM p.316); 0 without stats.
    /// Every swarm's damage goes through here (AIService.ApplySwarmDamageToOccupants), so an advanced or summoned swarm
    /// deals the dice of its own Hit Dice.
    /// </summary>
    public static int RollDamage(CharacterStats swarm)
    {
        if (swarm == null)
            return 0;
        return DiceService.RollMultiple(DamageDiceCount(swarm.GetHitDice()), DamageDieSides, DamageDieContext);
    }

    /// <summary>
    /// Whether <paramref name="swarm"/> has an Intelligence score and a hive mind (MM p.316), the exception to its spell
    /// immunity for mind-affecting effects: it is not mindless, its Intelligence is above 0, it carries
    /// <see cref="CharacterStats.SwarmHiveMindTag"/>, and it has at least 1 hit point per Hit Die (the hellwasp swarm's hive
    /// mind, MM p.238, lasts only while it does; below that it is mindless). False without stats.
    /// </summary>
    public static bool HasIntelligenceAndHiveMind(CharacterStats swarm)
    {
        if (swarm == null || swarm.IsMindless || swarm.INT <= 0 || !swarm.HasCreatureTag(CharacterStats.SwarmHiveMindTag))
            return false;
        return swarm.CurrentHP >= Math.Max(1, swarm.GetHitDice());
    }

    /// <summary>
    /// Whether <paramref name="spell"/> targets a specific number of creatures (MM p.316 counts single-target spells and
    /// rays among them): any spell on the single-target path that is not an area. Not one: a spell whose target type is
    /// Area, a spell with an area shape or radius (Silence, Zone of Truth, Prayer), the spells that emanate an area
    /// from the creature they are cast on (the Magic Circles, Invisibility Sphere, Invisibility Purge), and the spells
    /// with an Effect line and no Target line whose effect makes its own attacks (Spiritual Weapon, PHB p.283; Produce
    /// Flame, PHB p.265; MirrorImageRules.MakesOwnAttackRolls): the spell creates the effect and targets no creature, so
    /// the effect's attacks resolve against a swarm as attacks do. Delegated RAW reading 2026-11-30 (RULES_COVERAGE 4.1).
    /// </summary>
    public static bool TargetsSpecificNumberOfCreatures(SpellData spell)
    {
        if (spell == null)
            return false;
        if (spell.TargetType == SpellTargetType.Area || spell.AoEShapeType != AoEShape.None || spell.AreaRadius > 0)
            return false;
        if (MirrorImageRules.MakesOwnAttackRolls(spell))
            return false;
        switch (spell.SpellId)
        {
            case SpellNames.MAGIC_CIRCLE_AGAINST_CHAOS:
            case SpellNames.MAGIC_CIRCLE_AGAINST_EVIL:
            case SpellNames.MAGIC_CIRCLE_AGAINST_GOOD:
            case SpellNames.MAGIC_CIRCLE_AGAINST_LAW:
            case SpellNames.INVISIBILITY_SPHERE:
            case SpellNames.INVISIBILITY_PURGE:
                return false;
            default:
                return true;
        }
    }

    /// <summary>
    /// Whether <paramref name="target"/> is a swarm that <paramref name="spell"/> cannot affect (MM p.316): it targets a
    /// specific number of creatures (<see cref="TargetsSpecificNumberOfCreatures"/>), and it is not a mind-affecting spell
    /// on a swarm with an Intelligence score and a hive mind (<see cref="HasIntelligenceAndHiveMind"/>). False for a
    /// creature that is not a swarm. The same test for every caster and every target, ally or foe.
    /// </summary>
    public static bool IsImmuneToSpell(CharacterStats target, SpellData spell)
    {
        if (target == null || !target.IsSwarm || !TargetsSpecificNumberOfCreatures(spell))
            return false;
        if (spell.IsMindAffecting && HasIntelligenceAndHiveMind(target))
            return false;
        return true;
    }

    /// <summary>
    /// <see cref="IsImmuneToSpell"/> as an onlooker judges it, for the AI's target choice (AISpellcastingStrategist,
    /// TargetNumbers): the hive-mind exception is read from what can be seen (the swarm is not mindless, has an
    /// Intelligence score and carries <see cref="CharacterStats.SwarmHiveMindTag"/>), not from its exact hit points, which
    /// the knowledge model hides. A hellwasp swarm below 1 hp per HD therefore still looks open to a mind-affecting spell;
    /// the cast core's stage applies the exact test.
    /// </summary>
    public static bool LooksImmuneToSpell(CharacterStats target, SpellData spell)
    {
        if (target == null || !target.IsSwarm || !TargetsSpecificNumberOfCreatures(spell))
            return false;
        if (spell.IsMindAffecting && !target.IsMindless && target.INT > 0 && target.HasCreatureTag(CharacterStats.SwarmHiveMindTag))
            return false;
        return true;
    }
}
