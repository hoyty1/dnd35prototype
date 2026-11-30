/// <summary>
/// One spell a prepared caster (wizard, cleric, druid) prepares for the day (batch 15 step 6, SPL-015): which spell, for
/// which class, and optionally the slot level and the metamagic it is prepared with. <see cref="PreparationPlan"/> places
/// a list of entries into the caster's slots by what each slot accepts, never by the entry's position in the list.
/// A PC's creation data, an NPC's definition (<see cref="NPCDefinition.PreparedSpellEntries"/>) and the legacy positional
/// id lists (<see cref="PreparationPlan.EntriesFromIds"/>) all become entries.
/// </summary>
[System.Serializable]
public class PreparedSpellEntry
{
    /// <summary>The spell's id (SpellNames.X).</summary>
    public string SpellId;

    /// <summary>
    /// The class whose slot it goes in ("Wizard", "Cleric", "Druid"), or null for any prepared class whose slot takes it
    /// (a legacy id list names no class).
    /// </summary>
    public string ClassName;

    /// <summary>
    /// The slot level asked for, or -1 for any level that takes the spell. Set for a pick of a lower spell in a higher
    /// slot (R4, PHB p.178) or a metamagic spell's slot (PHB p.88); the entry then goes only in a slot of that level.
    /// </summary>
    public int SlotLevel = -1;

    /// <summary>
    /// The metamagic the spell is prepared with (PHB p.88: a prepared caster applies it when preparing; the spell takes a
    /// slot of its adjusted level or higher), or null. Placed through the same rule as
    /// <see cref="SpellcastingComponent.PrepareSpellInSlotWithMetamagic"/> (no domain or specialist slot).
    /// </summary>
    public MetamagicData Metamagic;

    public PreparedSpellEntry() { }

    public PreparedSpellEntry(string spellId, string className = null, int slotLevel = -1, MetamagicData metamagic = null)
    {
        SpellId = spellId;
        ClassName = className;
        SlotLevel = slotLevel;
        Metamagic = metamagic;
    }

    /// <summary>True when the entry carries metamagic.</summary>
    public bool HasMetamagic => Metamagic != null && Metamagic.HasAnyMetamagic;

    /// <summary>A deep copy (the metamagic cloned), for NPCDefinition.Clone and the spawn path: a template's list is never shared (CRE-023).</summary>
    public PreparedSpellEntry Clone()
        => new PreparedSpellEntry(SpellId, ClassName, SlotLevel, Metamagic != null ? Metamagic.Clone() : null);

    public override string ToString()
    {
        string cls = string.IsNullOrWhiteSpace(ClassName) ? string.Empty : ClassName + ":";
        string level = SlotLevel >= 0 ? "@L" + SlotLevel : string.Empty;
        string mm = HasMetamagic ? " (" + Metamagic.GetDisplayName() + ")" : string.Empty;
        return cls + SpellId + level + mm;
    }
}
