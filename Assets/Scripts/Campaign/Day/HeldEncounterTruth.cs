/// <summary>
/// Who waits in a held encounter (gameplay loop step 22), and the only one to ask: the stat blocks that will take the field,
/// not the table row's text.
/// </summary>
public static class HeldEncounterTruth
{
    /// <summary>
    /// The encounter's creatures, prepared and at once taken out of the creature list again, where the forms of Wild Shape and
    /// Alter Self and the custom builder would find them (ENC-004). The blocks are the caller's own. The ids start no fight,
    /// and there is no Source, because its name is the row's text.
    /// </summary>
    public static DungeonEncounterSpawner.SpawnResult Look(HeldEncounter encounter) => Look(encounter.Definition);

    internal static DungeonEncounterSpawner.SpawnResult Look(EncounterDefinition definition)
    {
        DungeonEncounterSpawner.SpawnResult who = DungeonEncounterSpawner.PrepareEncounter(definition);
        DungeonEncounterSpawner.CleanupSpawnEntries(who);
        who.Source = null;
        return who;
    }
}
