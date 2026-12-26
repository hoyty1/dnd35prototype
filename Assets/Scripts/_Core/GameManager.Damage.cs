using UnityEngine;

/// <summary>
/// GameManager partial class: the one way rules code deals damage outside a weapon attack roll (SPL-004;
/// docs/systems/PC_NPC_PARITY.md, plan step 12).
///
/// <see cref="DealDamage"/> sends the damage through <see cref="CharacterStats.ApplyIncomingDamage"/> with a typed
/// <see cref="DamagePacket"/> (see <see cref="DamagePackets"/>), so immunity, Protection from Energy, resistance,
/// Fire Shield and, for weapon-like damage only, damage reduction apply; then it runs the shared after-damage checks
/// (<see cref="AfterDamageTaken"/>): the concentration check on the damage actually taken and the death handling.
/// Spell handlers of both sides, area spells, Fire Shield, breath weapons and monster special attacks call it. The
/// combat-end check (<see cref="EvaluateCombatEnd"/>) stays with the caller, once the whole effect has resolved, so a
/// multi-target effect never ends the combat halfway through its targets.
/// </summary>
public partial class GameManager
{
    /// <summary>
    /// Applies <paramref name="rawDamage"/> to <paramref name="target"/> through the mitigation pipeline, then runs
    /// the concentration and death checks for the damage taken. Returns the mitigation result (FinalDamage is the
    /// damage taken); an empty result when there is no target.
    /// </summary>
    public DamageResolutionResult DealDamage(CharacterController target, int rawDamage, DamagePacket packet)
    {
        DamageResolutionResult result = ApplyDamagePacket(target, rawDamage, packet);
        AfterDamageTaken(target, result.FinalDamage);

        // A foe's effect that damages a creature disturbs it (the bombardier beetle's acid spray, MM p.285, D1): the
        // packet's source creature, else the caster of the cast that is resolving (never a context that is only open). The
        // reaction comes once the effect resolved (held while a cast, an attack hook, a maneuver or a multi-victim effect
        // is still resolving).
        CharacterController source = packet != null && packet.SourceCreature != null ? packet.SourceCreature : ResolvingCast?.Request.Caster;
        // The target's AI damage memory (batch 14 step 2): AI knowledge only, no log and no dice.
        if (result.FinalDamage > 0 && target != null)
            target.DamageMemory.Record(target, source, result.FinalDamage);
        if (result.FinalDamage > 0 && source != null && target != null && source != target && TeamUtility.IsEnemy(source, target))
            NotifyAttackedOrDisturbed(target, source);
        FlushAttackedReactions();
        return result;
    }

    /// <summary>
    /// <see cref="DealDamage"/> for a caller outside the GameManager (an item behaviour, a mount, a feat's counter-attack):
    /// through the scene's GameManager when there is one, else only the mitigation pipeline (a static suite without a scene).
    /// </summary>
    public static DamageResolutionResult DealDamageFrom(CharacterController target, int rawDamage, DamagePacket packet)
    {
        if (Instance != null)
            return Instance.DealDamage(target, rawDamage, packet);
        DamageResolutionResult result = ApplyDamagePacket(target, rawDamage, packet);
        if (target != null && target.Stats != null && target.Stats.IsDead)
            target.OnDeath();
        return result;
    }

    /// <summary>
    /// Only the mitigation pipeline, for a caller whose own pipeline runs the after-damage checks with the damage
    /// taken (the single-target spell pipelines read <c>SpellResult.DamageDealt</c> and <c>TargetKilled</c>).
    /// </summary>
    public static DamageResolutionResult ApplyDamagePacket(CharacterController target, int rawDamage, DamagePacket packet)
    {
        if (target == null || target.Stats == null)
            return new DamageResolutionResult();

        if (packet != null)
            packet.RawDamage = Mathf.Max(0, rawDamage);
        DamageResolutionResult result = target.Stats.ApplyIncomingDamage(rawDamage, packet);
        result.Target = target;
        return result;
    }

    /// <summary>
    /// The shared checks after a creature took damage: a concentration check for an ongoing spell or a held charge
    /// (PHB p.170), and the death handling (OnDeath and summon cleanup) when the damage killed it.
    /// </summary>
    public void AfterDamageTaken(CharacterController target, int damageTaken)
    {
        if (target == null || target.Stats == null)
            return;

        if (damageTaken > 0)
            CheckConcentrationOnDamage(target, damageTaken);

        if (target.Stats.IsDead)
        {
            target.OnDeath();
            HandleSummonDeathCleanup(target);
        }
    }

    /// <summary>
    /// A log suffix for mitigated damage: empty when nothing was prevented, otherwise
    /// " (N rolled; Resist 10 ...)" from <see cref="DamageResolutionResult.GetMitigationSummary"/>. For the combat log only: it is
    /// tagged for <see cref="PartyLog"/>, which tells the player of a stranger's defenses only that some or all was prevented.
    /// </summary>
    public static string DescribeMitigation(DamageResolutionResult result)
    {
        if (result == null || result.RawDamage <= 0)
            return string.Empty;

        string summary = result.GetMitigationSummary();
        if (result.TotalPrevented <= 0 && string.IsNullOrEmpty(summary))
            return string.Empty;

        if (string.IsNullOrEmpty(summary))
            return $" ({result.RawDamage} rolled)";
        return result.TotalPrevented > 0
            ? $" ({result.RawDamage} rolled; {PartyLog.Prevented(result.Target, summary, result.FinalDamage)})"
            : PartyLog.Hide(result.Target, PartyLog.Kind.Defense, $" ({result.RawDamage} rolled; {summary})"); // a defense that did not count
    }
}
