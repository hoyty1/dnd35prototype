using System;

/// <summary>
/// What a breath weapon does to a creature that fails its save, besides damage (batch 16 step 10,
/// docs/designs/mm_specials_batch16.md R4-R6; CRE-077). None: a damage-only breath (the fire of a red dragon).
/// </summary>
public enum BreathEffectKind
{
    None,
    /// <summary>Turned to stone (the gorgon, MM p.138): Petrified, as the cockatrice's touch applies it.</summary>
    Petrify,
    /// <summary>A condition for the rolled rounds (<see cref="BreathEffect.Condition"/>: Asleep for the brass gas, Paralyzed for the silver gas).</summary>
    Condition,
    /// <summary>Slowed, as the Slow spell (the copper gas, MM p.83).</summary>
    Slowed,
    /// <summary>Ability damage (the gold gas: 1 point of Strength damage per age category, MM p.85).</summary>
    AbilityDamage,
    /// <summary>Compelled to do nothing but move away from the breather (the bronze gas, MM p.82: a mind-affecting compulsion).</summary>
    Repel,
    /// <summary>-4 to AC and -2 on attack rolls (the mephits' tormenting breaths, MM p.181-184): the Tormented condition.</summary>
    AttackAcPenalty
}

/// <summary>
/// A breath mode's failed-save effect (<see cref="BreathWeaponDefinition.FailedSaveEffect"/>): the kind, the condition,
/// the duration in rounds (<see cref="DurationDiceCount"/>d<see cref="DurationDieSides"/> + <see cref="DurationBonus"/>;
/// no dice and no bonus is permanent), the amount and ability of ability damage, and the limits the entry states. Every
/// field is a value type or an immutable string, so <see cref="Clone"/> (MemberwiseClone) copies them all.
/// </summary>
[Serializable]
public sealed class BreathEffect
{
    public BreathEffectKind Kind;
    /// <summary>The short name for the log and the PC list ("sleep gas", "petrification").</summary>
    public string Name;
    /// <summary>The condition of <see cref="BreathEffectKind.Condition"/> (Asleep, Paralyzed).</summary>
    public CombatConditionType Condition;
    public int DurationDiceCount;
    public int DurationDieSides;
    public int DurationBonus;
    /// <summary>The ability damage of <see cref="BreathEffectKind.AbilityDamage"/>.</summary>
    public int Amount;
    public AbilityType Ability = AbilityType.STR;
    /// <summary>Only living creatures are affected (the mephits: "living creatures that fail their saves", MM p.181-184).</summary>
    public bool LivingOnly;
    /// <summary>
    /// A creature the breath's energy did not harm (immunity, resistance or protection took all of it) is spared: the
    /// ice, magma, ooze and steam mephits' "unless they have immunity to [the energy] or are otherwise protected" (MM
    /// p.183-184).
    /// </summary>
    public bool SparedWhenEnergyHarmless;
    /// <summary>
    /// The entry calls the effect an enchantment (the bronze gas: "a mind-affecting compulsion enchantment effect", MM
    /// p.82), so the save against the breath takes the bonuses against enchantments: the elf's and half-elf's +2 (PHB p.16,
    /// p.18) and Still Mind's +2 (PHB p.41) (<see cref="BreathEffectRules.SaveContextFor"/>; batch 16 step 10 review).
    /// </summary>
    public bool IsEnchantment;

    /// <summary>True when the effect lasts until removed (the gorgon's "permanently", MM p.138).</summary>
    public bool IsPermanent => DurationDiceCount <= 0 && DurationBonus <= 0;

    public BreathEffect Clone() => (BreathEffect)MemberwiseClone();

    /// <summary>"1d6+1 rounds", "3 rounds", "permanent".</summary>
    public string DurationText()
    {
        if (IsPermanent)
            return "permanent";
        string dice = DurationDiceCount > 0 && DurationDieSides > 0 ? DurationDiceCount + "d" + DurationDieSides : null;
        if (dice == null)
            return DurationBonus + " round" + (DurationBonus == 1 ? "" : "s");
        return dice + (DurationBonus > 0 ? "+" + DurationBonus : "") + " rounds";
    }

    /// <summary>A one-line description for the log, the ability text and the PC list.</summary>
    public string Describe()
    {
        switch (Kind)
        {
            case BreathEffectKind.Petrify: return "turned to stone (" + DurationText() + ")";
            case BreathEffectKind.Condition: return Condition.ToString().ToLowerInvariant() + " " + DurationText();
            case BreathEffectKind.Slowed: return "slowed " + DurationText();
            case BreathEffectKind.AbilityDamage: return Amount + " " + Ability + " damage";
            case BreathEffectKind.Repel: return "compelled to move away " + DurationText();
            case BreathEffectKind.AttackAcPenalty: return "-4 AC and -2 on attack rolls for " + DurationText();
            default: return "no effect";
        }
    }

    // ── Builders (the MM entries) ───────────────────────────────────────────────────────────────────

    public static BreathEffect Petrification() => new BreathEffect { Kind = BreathEffectKind.Petrify, Name = "petrification" };

    public static BreathEffect ConditionFor(CombatConditionType condition, string name, int diceCount, int dieSides, int bonus)
        => new BreathEffect { Kind = BreathEffectKind.Condition, Name = name, Condition = condition, DurationDiceCount = diceCount, DurationDieSides = dieSides, DurationBonus = bonus };

    public static BreathEffect Slow(string name, int diceCount, int dieSides, int bonus)
        => new BreathEffect { Kind = BreathEffectKind.Slowed, Name = name, DurationDiceCount = diceCount, DurationDieSides = dieSides, DurationBonus = bonus };

    public static BreathEffect Weakening(string name, AbilityType ability, int amount)
        => new BreathEffect { Kind = BreathEffectKind.AbilityDamage, Name = name, Ability = ability, Amount = amount };

    public static BreathEffect Repulsion(string name, int diceCount, int dieSides, int bonus)
        => new BreathEffect { Kind = BreathEffectKind.Repel, Name = name, DurationDiceCount = diceCount, DurationDieSides = dieSides, DurationBonus = bonus, IsEnchantment = true };

    /// <summary>The mephits' torment (MM p.181-184): -4 AC and -2 on attack rolls for 3 rounds, living creatures only.</summary>
    public static BreathEffect Torment(string name, bool sparedWhenEnergyHarmless)
        => new BreathEffect { Kind = BreathEffectKind.AttackAcPenalty, Name = name, DurationBonus = 3, LivingOnly = true, SparedWhenEnergyHarmless = sparedWhenEnergyHarmless };
}

/// <summary>
/// The shared rules of a breath's failed-save effect (batch 16 step 10), pure: who is immune (MM p.306-317 type traits,
/// MM p.312 nonabilities, MM p.70 dragons, PHB p.15 elves, PHB p.309 mind-affecting) and the rolled duration. The breath
/// core (GameManager.NPCExecuteBreathWeaponForAI's core overload) applies the effect through the shared appliers.
/// </summary>
public static class BreathEffectRules
{
    /// <summary>The dice context of a breath effect's duration roll (one roll per breath, as its damage is).</summary>
    public const string DurationDiceContext = "Breath effect duration";

    /// <summary>
    /// Why <paramref name="target"/> is unaffected by <paramref name="effect"/> after failing its save against
    /// <paramref name="mode"/>, or null when the effect applies. <paramref name="energyHarmedIt"/>: the breath's damage
    /// reached the target after immunity, resistance and protection (true for a breath with no damage).
    /// - a creature is immune to its own breath weapon (MM p.306; the core never targets the breather);
    /// - a creature with no Constitution score is immune to an effect that requires a Fortitude save (MM p.312);
    /// - sleep: dragons (magic sleep, MM p.70), constructs, elementals, oozes, plants and undead (their type traits, MM
    ///   p.307-317), and an elf (PHB p.15, magic sleep: a supernatural breath is magic);
    /// - paralysis: dragons, constructs, elementals, oozes, plants and undead (MM p.70, p.307-317);
    /// - paralysis and slow: a creature under freedom of movement (PHB p.233: magic that impedes movement, paralysis and
    ///   slow named; a supernatural breath is magic, MM p.315; MovementTerrain.IgnoresMagicalImpediment, the predicate the
    ///   movement code reads; batch 16 step 10 review);
    /// - ability damage: constructs (MM p.307), undead (physical scores, MM p.317) and creatures without the score or
    ///   with no Constitution (MM p.312);
    /// - the repulsion, a mind-affecting compulsion (MM p.82): a creature immune to mind-affecting effects (PHB p.309);
    /// - the mephits' torment: a creature that is not living (undead, construct), and, where the entry says so, one the
    ///   breath's energy did not harm (delegated RAW reading 2026-12-02: "otherwise protected" is protection from that
    ///   energy, read from the damage dealt).
    /// </summary>
    public static string Immunity(BreathEffect effect, BreathWeaponDefinition mode, CharacterController breather, CharacterController target, bool energyHarmedIt)
    {
        if (effect == null || effect.Kind == BreathEffectKind.None || target == null || target.Stats == null)
            return "no effect";
        if (target == breather)
            return "immune to its own breath (MM p.306)";
        CharacterStats s = target.Stats;
        if (mode != null && mode.SaveType == SavingThrowType.Fortitude && !s.HasConstitution())
            return "no Constitution score: immune to effects that require a Fortitude save (MM p.312)";

        string type = string.IsNullOrWhiteSpace(s.CreatureType) ? string.Empty : s.CreatureType.Trim();
        switch (effect.Kind)
        {
            case BreathEffectKind.Condition:
                if (effect.Condition == CombatConditionType.Asleep)
                {
                    if (IsType(type, "Dragon"))
                        return "dragons are immune to magic sleep effects (MM p.70)";
                    if (ImmuneToSleepAndParalysisByType(type))
                        return type.ToLowerInvariant() + " traits: immune to sleep effects (MM p.307-317)";
                    if (s.Race != null && s.Race.ImmunityToSleep)
                        return "immune to magic sleep effects (PHB p.15)";
                }
                else if (effect.Condition == CombatConditionType.Paralyzed)
                {
                    if (IsType(type, "Dragon"))
                        return "dragons are immune to paralysis effects (MM p.70)";
                    if (ImmuneToSleepAndParalysisByType(type))
                        return type.ToLowerInvariant() + " traits: immune to paralysis (MM p.307-317)";
                    if (MovementTerrain.IgnoresMagicalImpediment(target))
                        return FreedomOfMovementReason;
                }
                return null;
            case BreathEffectKind.Slowed:
                return MovementTerrain.IgnoresMagicalImpediment(target) ? FreedomOfMovementReason : null;
            case BreathEffectKind.AbilityDamage:
                if (!s.HasAbilityScore(effect.Ability))
                    return "no " + effect.Ability + " score";
                if (IsType(type, "Construct"))
                    return "constructs are not subject to ability damage (MM p.307)";
                if (IsType(type, "Undead") && (effect.Ability == AbilityType.STR || effect.Ability == AbilityType.DEX || effect.Ability == AbilityType.CON))
                    return "undead are immune to damage to their physical ability scores (MM p.317)";
                if (!s.HasConstitution())
                    return "no Constitution score: immune to ability damage (MM p.312)";
                return null;
            case BreathEffectKind.Repel:
                return s.IsImmuneToMindAffecting() ? "immune to mind-affecting effects (PHB p.309)" : null;
            case BreathEffectKind.AttackAcPenalty:
                if (effect.LivingOnly && (IsType(type, "Undead") || IsType(type, "Construct")))
                    return "not a living creature";
                if (effect.SparedWhenEnergyHarmless && !energyHarmedIt)
                    return "protected from the breath's " + (mode != null ? mode.DamageType.ToString().ToLowerInvariant() : "energy");
                return null;
            default:
                return null;
        }
    }

    /// <summary>
    /// Whether every creature of the type <paramref name="creatureType"/> has <see cref="Immunity"/> against
    /// <paramref name="effect"/> of <paramref name="mode"/>: the part of it that the type traits give (MM p.307-317, dragons MM p.70), for
    /// an onlooker who can tell the kind and no more (batch 17 step 20b). No rule reads it. Pure.
    /// </summary>
    public static bool KindIsImmune(BreathEffect effect, BreathWeaponDefinition mode, string creatureType)
    {
        if (effect == null || string.IsNullOrWhiteSpace(creatureType))
            return false;
        string type = creatureType.Trim();
        bool lifeless = IsType(type, "Undead") || IsType(type, "Construct"); // no Constitution score (MM p.307, p.317)
        if (lifeless && mode != null && mode.SaveType == SavingThrowType.Fortitude)
            return true;
        switch (effect.Kind)
        {
            case BreathEffectKind.Condition:
                return (effect.Condition == CombatConditionType.Asleep || effect.Condition == CombatConditionType.Paralyzed)
                    && (IsType(type, "Dragon") || ImmuneToSleepAndParalysisByType(type));
            case BreathEffectKind.AbilityDamage:
                return lifeless;
            case BreathEffectKind.AttackAcPenalty:
                return lifeless && effect.LivingOnly;
            default:
                return false;
        }
    }

    internal const string FreedomOfMovementReason = "freedom of movement: magic that impedes movement has no effect (PHB p.233)";

    /// <summary>
    /// The context of a save against <paramref name="breather"/>'s breath mode <paramref name="mode"/>: a creature's
    /// ability (the bonuses that depend on the breather, an alignment ward; SPL-018), and an enchantment when the mode's
    /// effect is one (<see cref="BreathEffect.IsEnchantment"/>: the bronze repulsion gas, MM p.82), so the bonuses against
    /// enchantments apply (PHB p.16, p.18, p.41). Pure; the breath core reads it for every target.
    /// </summary>
    public static SaveContext SaveContextFor(BreathWeaponDefinition mode, CharacterController breather)
        => SaveContextFor(mode, breather, null);

    /// <summary>
    /// <see cref="SaveContextFor(BreathWeaponDefinition, CharacterController)"/> with the breath's point of origin, for
    /// cover's +2 on Reflex saves (PHB p.151 names a dragon's breath; combat basics step 10, CoverRules): the cone's or
    /// line's starting intersection when <paramref name="volume"/> is given (the breath core's aim), else the breather
    /// itself (a stream, or an estimate with no aim).
    /// </summary>
    public static SaveContext SaveContextFor(BreathWeaponDefinition mode, CharacterController breather, AreaVolume volume)
    {
        string label = (breather != null && breather.Stats != null ? breather.Stats.CharacterName : "a creature") + "'s breath weapon";
        BreathEffect effect = mode != null ? mode.FailedSaveEffect : null;
        CoverOrigin origin = volume != null ? CoverOrigin.Of(volume) : CoverOrigin.FromCreature(breather);
        if (effect != null && effect.Kind != BreathEffectKind.None && effect.IsEnchantment)
            return new SaveContext(enchantment: true, label: label, sourceCaster: breather).WithEffectOrigin(origin);
        return SaveContext.CreatureAbility(label, breather).WithEffectOrigin(origin);
    }

    /// <summary>The rounds the effect lasts: its dice plus its bonus, rolled once for the breath; 0 for a permanent effect.</summary>
    public static int RollDurationRounds(BreathEffect effect)
    {
        if (effect == null || effect.IsPermanent)
            return 0;
        int dice = effect.DurationDiceCount > 0 && effect.DurationDieSides > 0
            ? DiceService.RollMultiple(effect.DurationDiceCount, effect.DurationDieSides, DurationDiceContext)
            : 0;
        return Math.Max(1, dice + effect.DurationBonus);
    }

    private static bool IsType(string type, string name) => string.Equals(type, name, StringComparison.OrdinalIgnoreCase);

    /// <summary>The types whose traits give immunity to sleep effects and paralysis (MM p.307 construct, p.309 elemental, p.313 ooze, p.313 plant, p.317 undead).</summary>
    private static bool ImmuneToSleepAndParalysisByType(string type)
        => IsType(type, "Construct") || IsType(type, "Elemental") || IsType(type, "Ooze") || IsType(type, "Plant") || IsType(type, "Undead");
}
