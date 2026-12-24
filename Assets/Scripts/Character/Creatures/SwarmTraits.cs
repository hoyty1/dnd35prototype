using System;

/// <summary>
/// D&D 3.5e swarm trait payload for creatures that attack by occupying shared space.
/// </summary>
[Serializable]
public class SwarmTraits
{
    public bool IsSwarm;

    /// <summary>
    /// The swarm damage the MM stat block prints ("2d6"), kept as data for display and checked against the rule: the damage
    /// rolled is set by the swarm's Hit Dice (SwarmRules.DamageDiceCount, MM p.316; batch 15 step 13, CRE-007), and a test
    /// pins every template's text to that rule. The flat SwarmDamage and the unread SwarmDamageCount were removed with CRE-007.
    /// </summary>
    public string SwarmDamageDice = "1d6";
    public int DistractionDC = 11;
    public bool HasPoison;
    public bool HasDisease;
    public bool HasWounding;
    public DamageType SwarmDamageType = DamageType.Piercing;

    /// <summary>
    /// What the swarm's attack counts as against damage reduction besides its damage type: None for a swarm whose entry says
    /// nothing (its attack is nonmagical, MM p.316), Magic and Evil for the hellwasp swarm (MM p.238; SwarmRules.AttackPacket).
    /// </summary>
    public DamageBypassTag AttackBypassTags = DamageBypassTag.None;

    /// <summary>
    /// Existing poison database id (for example: "medium_spider_poison").
    /// </summary>
    public string PoisonId;

    /// <summary>
    /// Modifier applied to the poison's base Fortitude DC.
    /// </summary>
    public int PoisonDcModifier;

    /// <summary>
    /// Disease applied on successful swarm contact when HasDisease is true.
    /// </summary>
    public DiseaseType DiseaseType = DiseaseType.FilthFever;

    /// <summary>
    /// Modifier applied to the disease's base Fortitude DC.
    /// </summary>
    public int DiseaseDcModifier;

    /// <summary>A copy with every field (all are values or text).</summary>
    public SwarmTraits Clone() => (SwarmTraits)MemberwiseClone();
}
