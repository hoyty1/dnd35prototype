using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Javelin of Lightning (SRD): Once thrown, transforms into a 5-ft wide, 120-ft long
/// lightning bolt dealing 5d6 electricity damage (Reflex DC 14 half).
/// Functions as a +2 javelin when used in melee or after its lightning is expended.
/// Single use — once the bolt is discharged, it becomes a normal +2 javelin.
/// </summary>
public class JavelinOfLightningBehavior : SpecificItemBehavior
{
    private const int BoltDC = 14;
    private const int BoltDice = 5;
    private const int BoltDieSides = 6;

    private bool _lightningExpended;

    public override void Initialize(ItemData item)
    {
        base.Initialize(item);
        _lightningExpended = false;
    }

    public override bool CanActivate()
    {
        return !_lightningExpended && IsEquipped;
    }

    public override string GetActivateDescription()
    {
        if (_lightningExpended) return "Lightning bolt already expended.";
        return $"Throw to create a 120-ft lightning bolt dealing {BoltDice}d{BoltDieSides} electricity (Reflex DC {BoltDC} half). Single use.";
    }

    public override bool Activate(CharacterController target, List<string> logNotes)
    {
        if (_lightningExpended)
        {
            logNotes.Add("Javelin of Lightning: lightning bolt already expended.");
            return false;
        }

        _lightningExpended = true;

        int damage = DiceService.RollMultiple(BoltDice, BoltDieSides, "Javelin of Lightning bolt");
        Log($"Lightning bolt deals {damage} electricity damage");

        if (target != null && target.Stats != null)
        {
            var save = SavingThrowResolver.ResolveReflexSave(target.Stats, BoltDC, "Javelin of Lightning",
                SaveContext.ForSpellId(DND35e.Identifiers.SpellNames.LIGHTNING_BOLT, Wielder != null ? Wielder.Stats : null));

            int rolled = damage;
            if (save.Succeeded)
                damage = SpellSaveResolver.HalveDamage(damage);
            // Evasion and Improved Evasion on the bolt's Reflex-half damage (PHB p.50, p.41-42; SPL-090).
            damage = SpellSaveResolver.ApplyEvasion(damage, target.Stats, save.Succeeded, out string evasionNote);
            string natural = save.Succeeded != (save.Total >= BoltDC) ? (save.NaturalTwenty ? ", natural 20" : ", natural 1") : string.Empty;
            string evasion = evasionNote != null ? " (" + evasionNote + ")" : string.Empty;
            if (save.Succeeded)
                logNotes.Add($"Javelin of Lightning: {BoltDice}d{BoltDieSides}={rolled} electricity → {target.Stats.CharacterName} saves (Reflex DC {BoltDC}{PartyLog.Save(target, ": ", string.Empty, save.Total.ToString(), natural)}{natural}), takes {damage}{evasion}");
            else
                logNotes.Add($"Javelin of Lightning: {BoltDice}d{BoltDieSides}={rolled} electricity → {target.Stats.CharacterName} fails save (Reflex DC {BoltDC}{PartyLog.Save(target, ": ", string.Empty, save.Total.ToString(), natural)}{natural}), takes {(evasionNote != null ? damage.ToString() : "full " + damage)}{evasion}");

            // Apply electricity damage
            var packet = new DamagePacket
            {
                RawDamage = damage,
                Types = new System.Collections.Generic.HashSet<DamageType> { DamageType.Electricity },
                AttackTags = DamageBypassTag.Magic,
                Source = AttackSource.Other,
                SourceName = "Javelin of Lightning"
            };
            if (damage > 0)
                target.Stats.ApplyIncomingDamage(damage, packet);

            if (target.Stats.IsDead)
            {
                target.OnDeath();
                logNotes.Add($"{target.Stats.CharacterName} is slain by the lightning bolt!");
            }
        }

        return true;
    }

    public override string GetUsesDisplay()
    {
        return _lightningExpended ? "Lightning bolt expended" : "Lightning bolt available";
    }
}
