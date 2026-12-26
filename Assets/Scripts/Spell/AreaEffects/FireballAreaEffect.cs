using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Fireball (PHB 3.5e p.231): 20-ft radius burst of fire.
/// - 1d6 fire damage per caster level (maximum 10d6)
/// - Reflex save for half damage
/// - SR applies
/// - Instantaneous duration
/// Uses a circular radius and deals damage to all creatures in the burst.
/// </summary>
public class FireballAreaEffect : PersistentAreaEffect
{
    protected override void Awake()
    {
        base.Awake();

        EffectName = "Fireball";
        SpellId = SpellNames.FIREBALL;
        Shape = AreaShape.Circle;
        Radius = 4f; // 20-ft radius (4 squares)

        VisualColor = new Color(1f, 0.4f, 0f, 0.6f);
        VisualHeight = 0.03f;
        ShowVisual = true;
        RoundsRemaining = 1;
    }

    protected override void Start()
    {
        base.Start();

        // Fireball is instantaneous; remove the area object after applying initial effect.
        if (this != null && gameObject != null)
            ExpireEffect();
    }

    protected override void OnAreaCreated()
    {
        LogEffect($"Fireball explodes in a {Radius * 5f:0.#}-ft radius! Reflex DC {SaveDC} for half damage.");
    }

    protected override void OnCreatureEntersArea(CharacterController character, bool isInitial)
    {
        // Fireball damage is applied on initial burst only.
        if (!isInitial)
            return;

        DealFireballDamage(character);
    }

    private void DealFireballDamage(CharacterController character)
    {
        if (character == null || character.Stats == null || character.Stats.IsDead)
            return;

        int diceCount = Mathf.Clamp(CasterLevel, 1, 10);
        int damage = 0;

        for (int i = 0; i < diceCount; i++)
            damage += DiceRoller.D6(); // 1d6

        SaveRoll save = RollSpellSave(character, SavingThrowType.Reflex, SaveDC); // SaveRollRules, D13

        bool saveSucceeded = save.Succeeded;
        if (saveSucceeded)
            damage = SpellSaveResolver.HalveDamage(damage);

        // Evasion and Improved Evasion on Reflex-half damage (PHB p.50, p.41-42; SpellSaveResolver.ApplyEvasion).
        damage = Mathf.Max(0, SpellSaveResolver.ApplyEvasion(damage, character.Stats, saveSucceeded, out string evasionNote));
        DamageResolutionResult dealt = DealSpellDamage(character, damage, DamageType.Fire, saveSucceeded);

        LogEffect($"{character.Stats.CharacterName} Reflex:{PartyLog.Save(character, $"d20({save.Roll}) + {save.Modifier} = ", save.Total, save.NaturalSuffix)} vs DC {SaveDC}{save.NaturalSuffix} -> {(saveSucceeded ? "half" : "full")} {dealt.FinalDamage} fire damage{GameManager.DescribeMitigation(dealt)}{(evasionNote != null ? " (" + evasionNote + ")" : string.Empty)}.");
    }
}
