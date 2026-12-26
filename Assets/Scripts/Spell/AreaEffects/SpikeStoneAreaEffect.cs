using UnityEngine;
using DND35e.Identifiers;
using System.Collections.Generic;

/// <summary>
/// Persistent Spike Stones area effect (PHB p.283).
/// Rocky terrain sprouts sharp spikes. Creatures moving through the area
/// take 1d8 piercing damage per 5 ft of movement. Reflex DC 15 halves.
/// Reduces movement to half speed in the area.
/// Duration: 1 hour/level.
/// </summary>
public class SpikeStoneAreaEffect : PersistentAreaEffect
{
    private const int MovementDamageDie = 8;
    private const int ReflexDC = 15;

    // Gray-brown rocky color
    protected override Color GridHighlightColor => new Color(0.55f, 0.50f, 0.45f, 0.55f);
    protected override bool UseGridHighlighting => true;

    protected override void Awake()
    {
        base.Awake();

        EffectName = "Spike Stones";
        SpellId = SpellNames.SPIKE_STONES;
        Shape = AreaShape.Circle;
        Radius = 4f; // 20-ft radius = 4 squares
        ShowVisual = false;
    }

    protected override void OnAreaCreated()
    {
        gameManager?.SetAreaDifficultTerrain(AffectedCells, true);
        LogEffect($"Sharp stone spikes erupt from the ground! 1d8 piercing per 5 ft moved, Reflex DC {ReflexDC} half. Half speed.");
    }

    protected override void OnCreatureEntersArea(CharacterController character, bool isInitial)
    {
        if (character == null || character.Stats == null || character.Stats.IsDead)
            return;

        // The spikes hurt only a creature "moving on foot" (PHB p.283): an incorporeal creature does not (it has no weight
        // and does not trigger traps set off by weight, MM p.311; difficult terrain does not hamper it, PHB p.148).
        // Delegated RAW reading 2026-10-29, docs/systems/RULES_COVERAGE.md 4.1; MovementTerrain.IgnoresDifficultTerrain, the
        // exemption the charge planner asks too; it covers incorporeal and flying movers (AerialMovementRules.IsFlying, batch 16
        // step 2: a flier does not move on foot, delegated RAW reading DR7). Freedom of Movement lifts the half speed
        // only (MovementTerrain.ZoneHindersMovement), not the damage: the spikes still pierce a creature that walks on them.
        if (MovementTerrain.IgnoresDifficultTerrain(character))
            return;

        // Deal damage on entry (1d8 for moving into a square)
        if (!isInitial) // Only on movement, not initial placement
        {
            // 1d8 with the cast's metamagic, drawn as before (straight from UnityEngine.Random; batch 11 step 19, SPL-038)
            int damage = SpellDiceRules.RollUnfiltered(SpellDice.Of(1, MovementDamageDie), Metamagic);

            // Reflex save for half
            SaveRoll reflexSave = RollSpellSave(character, SavingThrowType.Reflex, ReflexDC); // SaveRollRules, D13
            int reflexTotal = reflexSave.Total;
            bool saved = reflexSave.Succeeded;
            int actualDamage = saved ? Mathf.Max(1, damage / 2) : damage;

            // Spell damage: temporary hit points, resistance and death handling apply; damage reduction does not
            // (MM p.307; SPL-004).
            int hpBefore = character.Stats.CurrentHP;
            DamageResolutionResult dealt = DealSpellDamage(character, actualDamage, DamageType.Piercing);
            int hpAfter = character.Stats.CurrentHP;

            string saveStr = saved ? $"Reflex{PartyLog.Save(character, string.Empty, reflexTotal, reflexSave.NaturalSuffix)} vs DC {ReflexDC} SAVED (half){reflexSave.NaturalSuffix}" : $"Reflex{PartyLog.Save(character, string.Empty, reflexTotal, reflexSave.NaturalSuffix)} vs DC {ReflexDC} FAILED{reflexSave.NaturalSuffix}";
            LogEffect($"💎 {character.Stats.CharacterName} steps on spike stones: 1d8={damage} → {dealt.FinalDamage} piercing ({saveStr}){GameManager.DescribeMitigation(dealt)}{PartyLog.Hp(character, $" [{hpBefore}→{hpAfter} HP]")}");

            if (character.Stats.IsDead)
            {
                LogEffect($"💀 {character.Stats.CharacterName} has been slain by spike stones!");
            }
        }
        else
        {
            LogEffect($"{character.Stats.CharacterName} is standing on spike stones (half speed, 1d8 per 5 ft moved).");
        }
    }

    protected override void OnCreatureInAreaAtRoundStart(CharacterController character)
    {
        // No per-round damage — damage is on movement only
    }

    protected override void OnAreaExpires()
    {
        gameManager?.SetAreaDifficultTerrain(AffectedCells, false);
        LogEffect("The spike stones recede back into the ground.");
    }
}
