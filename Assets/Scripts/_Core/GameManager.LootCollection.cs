using System;
using System.Collections.Generic;
using UnityEngine;

public partial class GameManager
{
    /// <summary>Modal post-combat loot collection UI.</summary>
    public LootCollectionUI LootCollectionUI;

    /// <summary>Whether the game is waiting for the player to finish loot collection.</summary>
    public bool WaitingForLootCollection { get; private set; }

    /// <summary>Tracks whether loot collection was already triggered for the current combat.</summary>
    private bool _postCombatLootCollectionTriggered;

    private void ResetPostCombatLootCollectionState(string context)
    {
        _postCombatLootCollectionTriggered = false;
        WaitingForLootCollection = false;
        Debug.Log($"[LootFlow] Reset post-combat loot state | context={context} | frame={Time.frameCount}");
    }

    /// <summary>A fight is won: runs the stages up to the next one, once for each fight (RunPostFight). Both victory routes call it.</summary>
    private void BeginPostCombatLootCollection()
    {
        Debug.Log("[LootFlow] Beginning post-combat loot collection");

        Canvas canvas = FindObjectOfType<Canvas>();
        Debug.Log($"[LootFlow] BeginPostCombatLootCollection START | frame={Time.frameCount} | phase={CurrentPhase} | lootUiAssigned={LootCollectionUI != null} | partyStashAssigned={PartyStash != null} | partyStashLocked={(PartyStash != null && PartyStash.IsLocked)} | canvasFound={canvas != null}");

        if (_postCombatLootCollectionTriggered)
        {
            Debug.Log($"[LootFlow] BeginPostCombatLootCollection SKIP | alreadyTriggered=true | waiting={WaitingForLootCollection}");
            return;
        }

        _postCombatLootCollectionTriggered = true;

        RunPostFight(new PostFightContext { Fighters = new List<CharacterController>(_fightersThisCombat) },
            ScenarioHooks.PostFightDecider ?? UiPostFightDecider.Instance);
    }

    /// <summary>
    /// The characters an encounter's XP is divided among (DMG p.37 step 4): every active PC, taken when the fight starts
    /// (StartCombat; PostFightContext.Fighters). Each one's award is looked up at its own level
    /// (ExperienceCalculator.PreviewXPForCombat, CHR-004).
    /// </summary>
    public List<CharacterController> GetPartyForXP()
    {
        List<CharacterController> partyMembers = new List<CharacterController>();
        if (PCs == null)
            return partyMembers;

        for (int i = 0; i < PCs.Count; i++)
        {
            CharacterController pc = PCs[i];
            if (pc == null || pc.Stats == null || !IsActiveCombatant(pc))
                continue;

            partyMembers.Add(pc);
        }

        return partyMembers;
    }

    private List<LootCollectionUI.LootStackEntry> GatherPostCombatLootEntries()
    {
        Debug.Log("[LootFlow] GatherPostCombatLootEntries START");

        List<LootCollectionUI.LootStackEntry> ordered = new List<LootCollectionUI.LootStackEntry>();

        GatherLootFromDefeatedEnemies(ordered);
        GatherLootFromGround(ordered);

        ordered.Sort((a, b) =>
        {
            if (a == null && b == null) return 0;
            if (a == null) return 1;
            if (b == null) return -1;

            int sourceCmp = string.Compare(a.SourceLabel, b.SourceLabel, StringComparison.OrdinalIgnoreCase);
            if (sourceCmp != 0)
                return sourceCmp;

            string aName = a.Prototype != null ? a.Prototype.Name : string.Empty;
            string bName = b.Prototype != null ? b.Prototype.Name : string.Empty;
            return string.Compare(aName, bName, StringComparison.OrdinalIgnoreCase);
        });

        Debug.Log($"[LootFlow] GatherPostCombatLootEntries END | stackCount={ordered.Count} | itemCount={CountTotalItems(ordered)}");
        return ordered;
    }

    /// <summary>
    /// The carried gear of the enemies this fight defeated, the same list as the XP award and the treasure roll: treasure
    /// comes from defeating the enemies that have it (DMG p.51), so a sleeping, knocked out or charmed one gives up its gear
    /// as a dead one does (the charmed or controlled one by a delegated RAW reading, 2026-12-23, RULES_COVERAGE.md 4.1). A
    /// creature turned to stone keeps its gear: it is stone too (Flesh to Stone, PHB p.232).
    /// </summary>
    private void GatherLootFromDefeatedEnemies(List<LootCollectionUI.LootStackEntry> ordered)
    {
        List<CharacterController> defeated = GetDefeatedEnemiesForXP();
        Debug.Log($"[LootCollection] Gathering loot from battlefield | defeated={defeated.Count}");

        int defeatedEnemyCount = 0;
        int foundItemCount = 0;

        for (int i = 0; i < defeated.Count; i++)
        {
            CharacterController enemy = defeated[i];
            if (enemy == null || enemy.Stats == null)
                continue;

            var stats = enemy.Stats;
            if (_defeatedEnemiesTurnedToStone.Contains(enemy))
            {
                Debug.Log($"[Loot] {stats.CharacterName} is petrified: its gear is stone (PHB p.232), nothing to loot.");
                continue;
            }

            int enemyInstanceId = enemy.GetInstanceID();
            defeatedEnemyCount++;

            Inventory inventory = GetCharacterInventory(enemy);
            if (inventory == null)
            {
                Debug.LogWarning($"[LootFlow] Defeated enemy '{enemy.name}' has no inventory component.");
                continue;
            }

            string sourceLabel = $"From {stats.CharacterName}";
            string sourceGroupKey = $"enemy:{enemyInstanceId}";
            int enemyItemCount = 0;

            foreach (EquipSlot slot in Inventory.AllEquipmentSlots)
            {
                ItemData equipped = inventory.GetEquipped(slot);
                if (!IsValidLootItem(equipped))
                    continue;

                enemyItemCount++;
                foundItemCount++;
                Debug.Log($"[Loot] + {equipped.Name} from {stats.CharacterName}'s equipment ({slot})");
                AddLootInstance(ordered, sourceGroupKey, sourceLabel, equipped, LootCollectionUI.LootSourceType.Enemy, enemy, Vector2Int.zero);
            }

            if (inventory.GeneralSlots != null)
            {
                for (int slotIndex = 0; slotIndex < inventory.GeneralSlots.Length; slotIndex++)
                {
                    ItemData item = inventory.GeneralSlots[slotIndex];
                    if (!IsValidLootItem(item))
                        continue;

                    enemyItemCount++;
                    foundItemCount++;
                    Debug.Log($"[Loot] + {item.Name} from {stats.CharacterName}'s inventory slot {slotIndex}");
                    AddLootInstance(ordered, sourceGroupKey, sourceLabel, item, LootCollectionUI.LootSourceType.Enemy, enemy, Vector2Int.zero);
                }
            }

            Debug.Log($"[Loot] Collected {enemyItemCount} item(s) from {stats.CharacterName}");
        }

        Debug.Log($"[LootCollection] GatherLootFromDefeatedEnemies complete | defeatedEnemies={defeatedEnemyCount} | itemInstances={foundItemCount}");
    }

    private void GatherLootFromGround(List<LootCollectionUI.LootStackEntry> ordered)
    {
        if (Grid == null || Grid.Cells == null)
        {
            Debug.Log("[LootFlow] GatherLootFromGround skipped: grid/cells unavailable.");
            return;
        }

        int occupiedGroundCells = 0;
        int foundGroundItemCount = 0;

        foreach (KeyValuePair<Vector2Int, SquareCell> kvp in Grid.Cells)
        {
            SquareCell cell = kvp.Value;
            if (cell == null || cell.GroundItems == null || cell.GroundItems.Count == 0)
                continue;

            occupiedGroundCells++;

            string sourceLabel = $"Items on Ground ({kvp.Key.x},{kvp.Key.y})";
            string sourceGroupKey = $"ground:{kvp.Key.x}:{kvp.Key.y}";

            for (int i = 0; i < cell.GroundItems.Count; i++)
            {
                ItemData item = cell.GroundItems[i];
                if (!IsValidLootItem(item))
                    continue;

                foundGroundItemCount++;
                Debug.Log($"[Loot] Collecting ground item: {item.Name} at ({kvp.Key.x},{kvp.Key.y})");
                AddLootInstance(ordered, sourceGroupKey, sourceLabel, item, LootCollectionUI.LootSourceType.Ground, null, kvp.Key);
            }
        }

        Debug.Log($"[LootCollection] GatherLootFromGround complete | occupiedCells={occupiedGroundCells} | itemInstances={foundGroundItemCount}");
    }

    /// <summary>
    /// Add converted treasure items (gems, art, mundane, magic) to the loot entry list.
    /// These items use the "Treasure" source type and can be looted to party stash like
    /// any other equipment.
    /// </summary>
    private void GatherTreasureItemLootEntries(List<ItemData> treasureItems, List<LootCollectionUI.LootStackEntry> ordered)
    {
        if (treasureItems == null || treasureItems.Count == 0)
            return;

        string sourceLabel = "From Treasure Hoard";
        string sourceGroupKey = "treasure:hoard";

        for (int i = 0; i < treasureItems.Count; i++)
        {
            ItemData item = treasureItems[i];
            if (item == null || item.IsDestroyed)
                continue;

            string valueStr = item.IsAppraised
                ? $" (appraised: {item.AppraisedValueGp:N0} gp)"
                : $" (value: {item.BasePriceGp:N0} gp)";
            Debug.Log($"[Loot] + Treasure item: {item.Name}{valueStr}");
            AddLootInstance(ordered, sourceGroupKey, sourceLabel, item, LootCollectionUI.LootSourceType.Treasure, null, Vector2Int.zero);
        }

        Debug.Log($"[LootCollection] GatherTreasureItemLootEntries complete | items={treasureItems.Count}");
    }

    private void AddLootInstance(
        List<LootCollectionUI.LootStackEntry> ordered,
        string sourceGroupKey,
        string sourceLabel,
        ItemData item,
        LootCollectionUI.LootSourceType sourceType,
        CharacterController sourceEnemy,
        Vector2Int groundPos)
    {
        if (!IsValidLootItem(item))
            return;

        string itemIdentity = !string.IsNullOrWhiteSpace(item.Id) ? item.Id : item.Name;
        string stackKey = $"{sourceGroupKey}|{itemIdentity}|{ordered.Count}";

        LootCollectionUI.LootStackEntry stack = new LootCollectionUI.LootStackEntry
        {
            StackKey = stackKey,
            SourceGroupKey = sourceGroupKey,
            SourceLabel = sourceLabel,
            Prototype = item
        };

        stack.RemainingInstances.Add(new LootCollectionUI.LootItemInstance
        {
            Item = item,
            SourceType = sourceType,
            SourceEnemy = sourceEnemy,
            GroundPosition = groundPos,
            SourceLabel = sourceLabel
        });

        ordered.Add(stack);
    }

    private void TryTransferLootItemInstanceToStash(LootCollectionUI.LootItemInstance lootInstance, Action<bool> done)
    {
        bool success = false;

        if (lootInstance == null || !lootInstance.IsValid)
        {
            Debug.LogWarning("[LootFlow] Rejecting loot transfer: loot instance is null/invalid.");
            done?.Invoke(false);
            return;
        }

        if (PartyStash == null)
            PartyStash = new PartyStash();

        if (PartyStash.IsLocked)
            PartyStash.Unlock();

        bool removedFromSource = RemoveItemFromLootSource(lootInstance);
        if (!removedFromSource)
        {
            Debug.LogWarning($"[LootFlow] Failed removing '{lootInstance.Item.Name}' from source '{lootInstance.SourceLabel}'.");
            done?.Invoke(false);
            return;
        }

        success = PartyStash.AddItem(lootInstance.Item);
        if (!success)
        {
            Debug.LogWarning($"[LootFlow] Failed adding '{lootInstance.Item.Name}' to stash. Restoring item to source.");
            RestoreItemToLootSource(lootInstance);
        }
        else
        {
            Debug.Log($"[LootFlow] Looted '{lootInstance.Item.Name}' from '{lootInstance.SourceLabel}' into stash.");
        }

        done?.Invoke(success);
    }

    private bool RemoveItemFromLootSource(LootCollectionUI.LootItemInstance lootInstance)
    {
        if (lootInstance == null || lootInstance.Item == null)
            return false;

        switch (lootInstance.SourceType)
        {
            case LootCollectionUI.LootSourceType.Enemy:
            {
                CharacterController enemy = lootInstance.SourceEnemy;
                Inventory inv = GetCharacterInventory(enemy);
                return inv != null && inv.RemoveItem(lootInstance.Item);
            }

            case LootCollectionUI.LootSourceType.Ground:
            {
                SquareCell cell = Grid != null ? Grid.GetCell(lootInstance.GroundPosition) : null;
                return cell != null && cell.RemoveGroundItem(lootInstance.Item);
            }

            case LootCollectionUI.LootSourceType.Treasure:
                // Treasure items exist only in the loot list — no world source to remove from.
                return true;

            default:
                return false;
        }
    }

    private void RestoreItemToLootSource(LootCollectionUI.LootItemInstance lootInstance)
    {
        if (lootInstance == null || lootInstance.Item == null)
            return;

        switch (lootInstance.SourceType)
        {
            case LootCollectionUI.LootSourceType.Enemy:
            {
                CharacterController enemy = lootInstance.SourceEnemy;
                Inventory inv = GetCharacterInventory(enemy);
                if (inv != null)
                    inv.AddItem(lootInstance.Item);
                break;
            }

            case LootCollectionUI.LootSourceType.Ground:
            {
                SquareCell cell = Grid != null ? Grid.GetCell(lootInstance.GroundPosition) : null;
                cell?.AddGroundItem(lootInstance.Item);
                break;
            }

            case LootCollectionUI.LootSourceType.Treasure:
                // Treasure items have no world source — nothing to restore.
                break;
        }
    }

    private Inventory GetCharacterInventory(CharacterController character)
    {
        if (character == null)
            return null;

        InventoryComponent inventoryComponent = character.InventoryComp;
        return inventoryComponent != null ? inventoryComponent.CharacterInventory : null;
    }

    private static bool IsValidLootItem(ItemData item)
    {
        if (item == null)
            return false;

        if (item.IsDestroyed)
            return false;

        return true;
    }

    internal static int CountTotalItems(List<LootCollectionUI.LootStackEntry> entries)
    {
        if (entries == null)
            return 0;

        int total = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            LootCollectionUI.LootStackEntry entry = entries[i];
            if (entry == null)
                continue;

            total += Mathf.Max(0, entry.RemainingQuantity);
        }

        return total;
    }
}
