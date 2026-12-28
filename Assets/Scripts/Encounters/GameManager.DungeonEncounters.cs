using UnityEngine;

// Encounters that DungeonEncounterSpawner has prepared, on their way to the field.
public partial class GameManager
{
    /// <summary>
    /// Puts the creatures of a prepared encounter on the field; the caller starts the fight. Their stat blocks leave the
    /// creature list again at once: nothing asks for them once the creatures stand, and there the forms of Wild Shape and
    /// Alter Self and the custom builder would find them (ENC-004). False when the result holds no creature: no enemy is
    /// placed (ENC-005).
    /// </summary>
    public bool StartDungeonEncounterFromResult(DungeonEncounterSpawner.SpawnResult result)
    {
        if (result == null || !result.IsValid)
        {
            Debug.LogError("[GameManager.DungeonEncounters] Cannot start encounter from invalid SpawnResult.");
            return false;
        }

        Debug.Log($"[GameManager.DungeonEncounters] Placing a prepared encounter of {result.Count} creatures.");
        bool placed = ApplyRandomEncounter(result.EnemyIds, null);
        DungeonEncounterSpawner.CleanupSpawnEntries(result);
        return placed;
    }
}
