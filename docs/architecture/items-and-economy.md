> Verified against commit f29d07f (2026-11-16) on 2026-11-16 (every claim re-checked in the code; not verified in Play mode).

# Items & economy

This part covers `Assets/Scripts/Equipment/**`, `Assets/Scripts/Crafting/`, `Assets/Scripts/TreasureGenerator/` and the GameManager partials that use them. Two points shape everything below:

- Items are data. Most item effects are applied by other systems: `CharacterController` (enchantment and specific-item combat hooks), `GameManager` (scroll, wand, staff and ring use), and `CharacterStats` (the fields that `Inventory.RecalculateStats` writes).
- The catalogs hold far more than gameplay can reach. Rods, staves, specific named items, ring and wondrous activation, and treasure magic items are mostly data-only. Check the reachability table in "Rings, rods, wondrous items, staves, specific items" before assuming an item does something.

Nothing in this area is saved. Items, gold, the stash and crafting time all reset when the session ends. Comments that mention "save compatibility" (for example the `[Obsolete]` string overloads and the `EquipSlot` numbering) refer to a save system that does not exist.

## Item model: ItemData, ItemDatabase, ids

**ItemData** (`Equipment/Items/ItemData.cs`, about 3,080 lines) is one `[Serializable]`, mutable class used for every item. It has about 430 public instance fields (441 before the value corrections of 2026-12-23); most are single-item payloads for rings, rods and wondrous items. It also holds pricing (`GetEnhancedPriceGp`), naming (`FullDisplayName`; `FullNameWithEnhancement` is an alias), `CanEquipIn`, `GetQualityColor` and a roughly 960-line tooltip builder (`GetStatSummary`, from ItemData.cs:2143).

An item's kind is recorded in two ways: the `ItemType` enum and a set of bool flags. The two can disagree. `ItemType` has only these values: Weapon, Armor, Shield, Consumable, Misc, Ammunition, Ring, Wondrous. There is no Rod or Staff value. Commit afd2df5 fixed a compile error caused by code that assumed an `ItemType.Rod` existed.

| Kind | `Type` | Flag and payload | `Slot` | Created by |
|---|---|---|---|---|
| Weapon, armor, shield | Weapon / Armor / Shield | (none) | EitherHand (gauntlets: Hands) / legacy `Armor` (aliased to ArmorRobe) / LeftHand | `ItemDatabase.Register*`, `ItemMaterialFactory`, `EnchantmentFactory` |
| Potion | Consumable | `IsPotion` | None | `PotionFactory`; 4 hand-registered in `ItemDatabase.RegisterConsumablesAndMisc`; `CraftingExecutor.CreatePotion` (through `PotionFactory.BuildPotion`) |
| Scroll | Consumable | `IsScroll`, `Scroll` (ScrollData) | None | `ScrollFactory`, `CraftingExecutor.CreateScroll` |
| Wand | Consumable | `IsWand`, `Wand` (WandData) | None | `WandFactory`, `CraftingExecutor.CreateWand` |
| Staff | (none) | `IsStaff`, `StaffId` | (none) | nothing; see Staves below |
| Ring | Ring | `IsRing`, `RingId` | EitherRing | `RingFactory` |
| Rod | **Wondrous** | `IsRod`, `RodId`; `IsWondrous` is **false** | EitherHand | `RodFactory.CreateBaseRod` |
| Wondrous | Wondrous | `IsWondrous`, `WondrousId` | body slot or Slotless | `WondrousItemFactory.CreateBaseWondrous` |
| DMG named item | per base item | `IsSpecificItem`, `SpecificItemBehavior` | per base item | `SpecificItemDatabase.CreateSpecificItem`, which has no callers |
| Treasure placeholder | from the rolled kind | `IsTreasureItem` | varies | `TreasureItemConverter` |

Pairs of accessors read different sources. `IsConsumable`, `IsRingItem` and `IsWondrousItem` test `Type`, while `IsRing` and `IsWondrous` are the flags; `IsRodItem` is only an alias for `IsRod`. Because rods have `IsWondrousItem == true` but `IsWondrous == false`, all code that keys on the `IsWondrous` flag skips rods: wondrous bonuses, wondrous hooks and quality color. Rods therefore show white.

**Enhancement** is stored twice: in `EnhancementBonus` and in the lowercase `enhancementBonus` (ItemData.cs:282, :295). `ResolveEnhancementBonus` (ItemData.cs:1526) takes the larger of the two, clamped to 0-5. If both are 0, it parses "+N" from `Name`, so renaming an item can change its stats. `ItemDatabase.Register` syncs the two fields and clamps both to 0-5. `EnchantmentFactory`, `CraftingExecutor` and `TreasureItemConverter` write both fields.

**EquipSlot** mixes legacy `Armor = 1`, the hand slots (2-4), the 3.5e body slots (5-18) and creature aliases `MainHand/OffHand/Ranged` (19-21). `CanEquipIn` accepts the aliases Armor<->ArmorRobe, EitherHand->Left/RightHand and EitherRing->Left/RightRing, and checks a creature alias target as the hand it stands for (`ItemData.ResolveHandAlias`: MainHand and Ranged the right hand, OffHand the left hand; ITM-004, fixed 2026-10-08). `SetEquipSlot` and `GetEquipped` resolve the aliases themselves, so `EquipFromInventory` and `Unequip` work with them too; `DirectEquip` equips the MainHand or OffHand hand, refuses the Ranged alias (where a carried ranged weapon goes is a loadout decision, and replacing the right hand would drop its weapon), returns whether it equipped the item and warns when it did not. NPC definitions in `Character/Creatures/NPCDatabase_*.cs` use the aliases in 58 of their 97 `EquipmentSlotPair` entries; `NPCDatabaseCustom.cs` (68 entries) uses none. `GameManager.InitializeNPCFromDefinition` passes the entries to `Inventory.EquipStartingLoadout`: MainHand and OffHand go to the hands; the first Ranged weapon is held (the melee weapon moving to the pack, and a shield too through the two-handed rule of `RecalculateStats`) when the AI runs the creature through the ranged routine (`AIService.RoutesToRangedTurn`: any `HealerAIProfile`; otherwise, never a `DragonAIProfile` or DefensiveMelee, a RangedKiter or Ranged behavior or a profile whose `CombatStyle` is Ranged), and otherwise carried in the pack (drawn later through the draw entry, batch 13 step 15); an item that cannot be equipped goes to the pack. Verified in Play mode on 2026-10-08 (`rules/npc-spawn-alignment-gear`, `NpcAlignmentGearTests`).

**ItemDatabase** (`Equipment/Items/ItemDatabase.cs`) is a static `Dictionary<string, ItemData>` with the default (case-sensitive) comparer. Use `Get`, `HasItem`, `AllItems` and `CloneItem` to read it; `Register` and `RegisterExternal` add to it. It returns **shared templates**. Mutating the result of `Get` changes the item for everyone, and `StoreInventory` already does this to `BasePriceGp` (see [Store, pricing and gold](#store-pricing-and-gold)). Always call `CloneItem` for an instance you will mutate or give to a character.

`CloneItem(string)` (ItemDatabase.cs:1756 to the end of the file) is a hand-written, field-by-field copy. **Every new ItemData field must be added there, or it is silently dropped on every clone.** At 0dd8e76, 437 of the 441 fields are copied. The four missing are the treasure fields `TrueValueGp`, `AppraisedValueGp`, `IsAppraised` and `IsTreasureItem`. Other behavior:

- Subclasses need explicit handling. `RopeItemData` is the only one today.
- `SpecificItemBehavior` is copied by reference, so clones share one stateful behavior object (ItemDatabase.cs:1796).
- Runtime counters are reset: rod and wondrous daily, weekly and monthly uses, absorbed levels and activation states.
- New `RingInstanceId` and `WondrousInstanceId` values are generated.
- `ItemBuilder.CopyBaseProperties` is a second, smaller copy list. `ItemBuilder.Build` runs it only when `FromBase` set a base id, and only a test calls `FromBase`.
- `BaseItemId` is not a plain copy: the clone gets the source's `KindId` (its `BaseItemId`, else its own id), so a variant that takes a new id after cloning still names its plain item. Proficiency and the weapon feats read it. A new way of making a copy must start from `CloneItem` or set the field itself.

`Get(string)` and `CloneItem(string)` are `[Obsolete]` in favor of the `ItemID` overloads. However, `DND35e.Identifiers.ItemID` (`Equipment/Items/ItemID.cs`) only covers potions (1000+), base gear (2000+) and 84 `PlusN` variants (7000+). Scrolls, wands, rings, rods, wondrous items and material variants are string-only, so the string overloads are used everywhere and produce CS0618 warnings. `ItemIDs.cs` has 90 string constants (base weapons, armor and shields plus the legacy potions, ammo, rope and spell components), and `Utilities/IdentifierExtensions.cs` maps between `ItemID` and strings. `ItemBuilder` is used only for `ItemBuilder.Weapon/Armor` inside `ItemDatabase`; its other builders have no callers.

Id schemes (snake_case, matched case-insensitively by Inventory stacking and by the store price lookup, but case-sensitively by `ItemDatabase` itself):

| Pattern | Source |
|---|---|
| `longsword`, `chain_shirt` ... | `ItemIDs` constants |
| `{id}_plus{N}` | `ItemDatabase.RegisterEnhancedEquipmentVariants`, `IdentifierExtensions` |
| `{id}_plus{N}_{ability...}[_{banetype}]` | `EnchantmentFactory` |
| `mw_{id}`; `adamantine_`, `mithral_`, `cold_iron_`, `silver_`, `darkwood_{id}`; `mw_cold_iron_`, `mw_silver_{id}` for their masterwork copies | `ItemMaterialFactory` (prefix from `MaterialProperties.GetMaterialPrefix`) |
| `scroll_{arcane\|divine}_{spellId}`, `potion_{spellId}`, `wand_{spellId}` | Scroll/Potion/WandFactory |
| `crafted_{scroll\|wand}_{spellId}_{guid}`, `crafted_potion_{spellId}_cl{casterLevel}` (a brewed potion identical to the store's takes the store id `potion_{spellId}`; a debug brew adds `_debug`) | `CraftingExecutor`; the `crafted_` ids are not in ItemDatabase |
| `ring_of_*`, `rod_*`, wondrous ids | `RingNames`, `RodNames`, `WondrousItemNames`; `test_wondrous_{slot}` for test items |
| `treasure_{gem\|art\|mundane\|magic}_{n}_{rand}` | `TreasureItemConverter`; not in ItemDatabase |
| `specific_{SpecificItemType}` | `SpecificItemDatabase` (never runs) |

## Catalog initialization order

All catalogs are static classes with lazy `Init()` (or `Initialize()`) guarded by an `_initialized` flag. The order is set in `_Core/SceneBootstrap.cs`:

```
SceneBootstrap (SceneBootstrap.cs:1037-1080)
  RingDatabase.Init, WondrousItemDatabase.Init, RodDatabase.Init, StaffDatabase.Init
  ItemDatabase.Init()                              :1060
     PHB weapons/armor/shields, default prices, +1/+2 variants, legacy potions and gear
     ScrollFactory / PotionFactory / WandFactory   (each calls SpellDatabase.Init itself)
     ItemMaterialFactory.RegisterAllMaterialVariants
     EnchantmentProperties.Initialize; RegisterCommonEnchantedItems (16 items)
  RingDatabase.RegisterAllRingsInItemDatabase      :1061
  WondrousItemDatabase.RegisterAllInItemDatabase   :1062
  RodDatabase.RegisterAllInItemDatabase            :1063
  ...
  SpellDatabase.Init; CraftableItemRegistry.Init   :1079-1080
```

Rules that follow from this:

- After `ItemDatabase.Init()` alone, rings, wondrous items and rods are **not** in ItemDatabase. Tests or tools that call only `ItemDatabase.Init` will not find them. `StoreInventory.AddRings/Rods/WondrousItemsToStore` repeats the push as a fallback.
- Staves and specific items are never pushed into ItemDatabase.
- `CraftableItemRegistry.Init` reads rings from `RingDatabase.GetAllRings()`, but reads rods, wondrous items and staves from `ItemDatabase.AllItems`. If it runs before the push, those categories stay empty for the session, because `_initialized` blocks a second Init. `CraftableItemRegistry.Reset()` exists for tests.
- `ItemDatabase.Init` sets `_initialized = true` before it populates (ItemDatabase.cs:21-22). This stops factories that call `Get` from recursing. The cost is that an exception mid-Init leaves a half-built catalog for the session.
- Many classes call `ItemDatabase.Init()` defensively (class kits, `InventoryComponent`, `PartyStash`, `GameManager.TestConfigs`). That is harmless because Init is idempotent. The `RegisterAll*InItemDatabase` calls are made only by `SceneBootstrap` and by the `StoreInventory` fallback above.

## Inventory, equipment slots and stat recalculation

Three similarly named types are easy to confuse:

| Type | What it is | How to reach it |
|---|---|---|
| `Inventory` (`Equipment/Inventory/Inventory.cs`) | Plain `[Serializable]` class with slots, stacking and `RecalculateStats` | `actor.InventoryComp.CharacterInventory` or `actor.GetInventoryData()` |
| `InventoryComponent` (`Equipment/Inventory/InventoryComponent.cs`) | MonoBehaviour whose **field** `CharacterInventory` is the `Inventory`. Also holds hardcoded starting kits `SetupAldric`/`SetupLyra` | `actor.InventoryComp` |
| `CharacterInventory` (`Equipment/Inventory/CharacterInventory.cs`) | MonoBehaviour **adapter** added by `CharacterController.EnsureInventory`. Has disarm and sunder helpers, `GetAllItems` and `GetConsumableCount` | `actor.Inventory` (this returns the adapter, not an `Inventory`) |

**Slots.** `Inventory` has 12 body slots (Head, FaceEyes, Neck, Torso, ArmorRobe, Waist, Back, Wrists, Hands, LeftRing, RightRing, Feet) and 2 hand slots. `SlotlessItems` holds up to 10 items (`MaxSlotlessItems`). `GeneralSlots` is the backpack: it starts at 20 and grows by 20 when full. Wondrous robes use `Torso`, which is a separate slot from `ArmorRobe`. A character can therefore wear a robe and armor together, which deviates from the DMG body-slot rule.

**AddItem** (Inventory.cs:85) merges a stackable item into existing stacks with the same `Id` (case-insensitive) up to `MaxStackSize`. For a stackable item, any new stack is made from `ItemDatabase.CloneItem(item.Id)` (Inventory.cs:131), which discards per-instance state on the incoming item. It falls back to the item itself only when the Id is unknown. Non-stackable items (wands, gear) are stored as the passed instance. Other gaps:

- `RemoveItem` (:179) searches equipped and general slots but not `SlotlessItems`. `RemoveUnits` (:221) takes N units of one held instance: it lowers a stackable item's `StackCount` and removes the item only when none remain (used by store selling, ITM-003).
- `GetTotalCarriedWeightLbs` ignores `StackCount` and ammo `Quantity`. Pack items weigh `ItemData.WeightFor(owner's normal size)` (`AlterSelfRules.NormalSize`: the size the gear was made for, not that of an Alter Self form): the goods flagged `IsLighterWhenSmall` a quarter for a Small owner (PHB Table 7-8, footnote 1); nothing else asks for the size yet (ITM-222).

**Equip flow.** The UI (`UI/Inventory/PreCombatInventoryUI.cs`, `InventoryUI.cs`) calls `EquipFromInventory`, `Unequip`, `DirectEquip` or the slotless methods; since batch 13 step 15 (D8, Q5's default) the character sheet's `InventoryUI.OnEquipSlotClicked` goes through `GameManager.TryInventoryEquip` and `TryInventoryUnequip`, which outside combat take the time of `GameManager.ChangeWornItem` (gameplay loop step 34, 2027-01-02; the pre-combat inventory goes the same way, and asks for an armor whether it is put on in haste) and in combat run the catalog's draw, sheathe or ready-shield entry at its RAW cost (armor and worn slots locked, ITM-095); `TryDropInventoryItemToGround` drops only a held item in combat (the drop entry). The body and hand slot methods run `SetEquipSlot` (Inventory.cs:538) and then `RecalculateStats`; `EquipSlotless`/`UnequipSlotless` edit `SlotlessItems` directly. `SetEquipSlot` calls `RingActivationManager.OnRingUnequipped/OnRingEquipped` only for rings with `HasActiveRingAbility`. It calls `WondrousItemActivation.OnWondrousEquipped`, which only sets an instance id and logs. For body slots the previous item's unequip hook is a no-op stub (Inventory.cs:585-591); `OnWondrousUnequipped` (also log-only) is called only from `UnequipSlotless` and from `MeldAllEquipment` (wild shape melds every worn item).

**RecalculateStats** (Inventory.cs:605) runs after every add, remove and equip. In order, it does the following:

1. Two-handed enforcement: the other hand is pushed back into the backpack.
2. `ArmorBonus` and `ShieldBonus`.
3. Max Dex, taking the most restrictive of armor and encumbrance.
4. ACP and ASF. These use `ItemData.Effective*`, which includes material effects.
5. `ApplyAdamantineArmorDR`.
6. `ResetRingBonuses`, then `ApplyRingBonuses` for each ring slot. The Ring of Force Shield's bonus does not stack with a physical shield; the higher one wins.
7. `ApplyAllWondrousItemBonuses`, which covers body slots and slotless items.
8. Weapon stats from the right hand, the left hand or a spiked gauntlet. If there is none, it falls back to the primary natural attack or 1d3 unarmed.
9. `OwnerCharacter.RefreshEquipmentTags()`.

**Bonus stacking.** Ring and wondrous bonuses are reset to 0 on each recalculation and reapplied with "highest wins per bonus type" (`Mathf.Max`). Boolean grants are OR'ed. Ring deflection has its own field, `CharacterStats.RingDeflectionBonus`; the AC formulas read `EffectiveDeflectionBonus`, the higher of it and the spell field `DeflectionBonus`, which StatusEffectManager sets to the highest applied spell deflection (ITM-001, fixed 2026-10-08; checked in Play mode by `rules/ring-deflection`). The Stone of Good Luck's save bonus goes to the luck field `WondrousLuckSaveBonus`, not the resistance field `WondrousSaveAllBonus`; the luckstone, the Robe of Stars and a luck blade are read as luck bonuses by `CharacterStats.EffectSaveBonus`, so only the best of them and of a luck spell such as Prayer applies (PHB glossary p.310, 2026-10-09). Boots of striding and springing (`WondrousSpeedBonus`) and spell land-speed bonuses are enhancement bonuses, the best one applies (`LandSpeedEnhancementWithItemsFeet`); an item's ability enhancement counts only above a spell's (`EnhancementBeyondSpells`); two Orange Prisms give +1 caster level, not +2 (same source). A Protection from Evil ward adds only what exceeds the target's own deflection and resistance bonuses (`AlignmentProtectionRules.DeflectionAcIncrease`, `ResistanceSaveIncrease`). These writes still break the pattern; all are tracked in [KNOWN_ISSUES.md](../KNOWN_ISSUES.md):

- The Shield spell adds +4 into `ShieldBonus`, which every recalculation rebuilds from the held shield, so a recalculation during the spell erases it (ITM-073).
- `FreedomOfMovementActive` (Inventory.cs:1147) is set by a ring and never cleared.
- Wondrous spell resistance raises `SpellResistance` with `Max` and is never reverted.

Several `Ring*`/`Wondrous*` flags on `CharacterStats` are written here but never read by gameplay: feather fall, water walking, sustenance, mind shielding, flight, spider climb, levitation, caster-level bonus, see invisible and others. Grep for a reader before relying on one.

**PartyStash** (`Equipment/Inventory/PartyStash.cs`) is a plain `List<ItemData>` with no stacking; the party's is `GameManager.Campaign.Stash`, which `GameManager.PartyStash` and `EconomyService.PartyStash` return (gameplay loop step 13); an entry can still carry `StackCount` > 1 when a character's merged stack is moved in. When it is locked, `AddItem`, `RemoveItem` and `RemoveUnits` fail; `RemoveUnits` takes part of a stack as `Inventory.RemoveUnits` does. `GameManager` locks it when combat starts (`ForceStartEncounterFromPreCombat`, GameManager.cs:1611) and unlocks it in the pre-combat menus and during post-combat loot collection. `SeedDefaultItemsIfEmpty` adds starter gear, including 30 separate Cure Light Wounds potions.

## Consumables: potions, scrolls, wands, staves

| Factory (`Equipment/Inventory/`) | Spells | Price (DMG) | Stack | Notes |
|---|---|---|---|---|
| `ScrollFactory` | every non-placeholder spell on a class list (domain-only spells count as divine), arcane and/or divine copy | SL x CL x 25 (0-level: ceil, 13 gp) | 20 | DC defaults to the magic-item DC, 10 + SL + SL/2 (`ScrollData.Create` via `SpellSaveDCRules.ForMagicItem`, at the level on the scroll's arcane or divine list, raised by Heighten) |
| `PotionFactory` | SL <= 3, filtered by `IsOfferedAsPotion` (no placeholder; `IsEligibleForPotion`: not personal or self-only, no Area, ranged-touch, Shield Other or listed object/effect-target spells; `CanResolveAsPotion`: only hit-point healing, Buff, Debuff, Control or Illusion) | SL x CL x 50 | 20 | Healing spells become `ConsumableEffect = HealHP` |
| `WandFactory` | SL <= 4 | SL x CL x 750 | no | 50 charges; DC 10 + SL + SL/2; every wand is a `SpellEffect` (2026-12-31) |

All three use the minimum caster level for the spell level and iterate `SpellDatabase.GetAllSpells()`, so their counts depend on the spell data. `TreasureData`'s scroll lists are a hand-kept part of the DMG tables without their d% weights (ITM-198).

**ScrollData and WandData** (`Equipment/Items/ScrollData.cs`, `WandData.cs`) are the canonical payloads (commits d80e7c1, 0982d08). They hold the spell id, caster level, base and effective level, baked save DC, heighten level, metamagic feats, the arcane flag and gold value. Every creator still fills the legacy flat fields on ItemData as well (`ScrollSpellLevel`, `ScrollSavedDC`, `WandSpellId`, `WandCasterLevel`, `CurrentCharges`/`MaxCharges`, `ConsumableSpellName` and others).

**Wand charges are stored twice**: `ItemData.CurrentCharges/MaxCharges` and `WandData.CurrentCharges/MaxCharges`. All three consume sites decrement both by hand (GameManager.cs: `ConsumeWandChargeAfterCast`, and in `TryUseWand` a spell lost to the item cast checks and the direct use). `WandValidator` checks only the legacy field, and the store sell price prefers the `WandData` values. If you add a charge write, update both. A wand at 0 charges stays in the inventory.

**Use pipeline.** In combat every use is the catalog's use-item entry (batch 13 step 14, D7), for PCs and NPCs alike: `UseItemActionExecutor` over `GameManager.ActionCore_UseItem` (`Combat/Actions/Executors/GameManager.ItemActions.cs`), with the costs of `ItemUseRules` (`Combat/Actions/ItemUseRules.cs`). A stored item is retrieved first (`ActionCore_RetrieveItem`, a move action that provokes; the retrieve-item entry runs it alone), except a wand, which is drawn (`DrawWeaponNow`: a move action that does not provoke, free with a regular move at BAB +1; batch 13 step 15, D8, ITM-092); the item then stays in hand (`CharacterController.RetrievedItem`, cleared on use, at the encounter reset and on slot reuse). A scroll's or wand's aimed spell then enters the cast core, whose Cost stage pays the casting action (`CastActionRules.CastingAction`) and whose Provocation stage provokes for a scroll only; any other use pays its action in the core (`PayItemUse`) and provokes as `ItemUseRules.UseProvocation` says (a potion always, a scroll unless free), each hit forcing a Concentration check (`ItemUseConcentrationHolds`, DMG p.229). The AI and the harness run the entry through `RunAIAction`; an AI scroll or wand cast aims through `RunItemCastForAI` (the cast core with the AI decider); variant `administer` gives a potion to an adjacent unconscious creature (a full round). The PC panel's call:

```
InventoryUI / QuickItemUsePanel
 -> GameManager.TryUseConsumableFromInventory   (rejects !IsConsumable)
      in combat: active PC, ChoosingAction, CanUseItemManipulationAction -> RunPlayerAction(use-item)
      outside:   RunOutOfFight(use-item): the same executor, on himself, and the clock moves (gameplay loop step 30)
 -> ActionCore_UseItem -> UseItemNow
 -> ApplyConsumableEffectAndConsume             (:5431) switch ConsumableEffect
      IsWand first, whatever its effect -> TryUseWand (WandValidator: class list, Magic domain, UMD 20)
      HealHP      roll healing (potions)
      SpellEffect IsScroll -> TryUseScroll  (ScrollValidator: class list, ability, CL check, Magic domain, UMD 20+CL)
                  IsStaff  -> TryUseStaff   (:6471)            unreachable, see Staves
                  IsRing / IsWondrous branches                 unreachable (Type is not Consumable)
                  otherwise (potions) -> TryApplySpellConsumableEffect (:5641)
      None        HealAmount fallback, else "has no implemented consumable effect yet"
 -> ConsumeOneFromStack (:5622)
```

`TryUseScroll` and `TryUseWand` send a spell that needs a target into the cast core, in a fight and outside one (gameplay loop step 30): the player's use in a fight by the normal targeting pipeline, any other by a request made before (`BuildItemCastRequest`). That covers effect types Damage, Summon, Escape, Dispel, Wall, Divination and Utility, and target types SingleEnemy, SingleAlly, Area and Touch. The path is `Initiate{Scroll,Wand}CastThroughPipeline`, which opens the item's own cast (a `Scroll` or `Wand` `CastSource` with the item, its pack slot, caster level and DC; batch 11 step 4), then `BeginPendingSpellTargeting`. The action and the scroll or charge are consumed only after the cast resolves: `ConsumePendingSpellSlot` (Spell/Resolution/GameManager.SpellCasting.cs) calls `ConsumeScrollAfterCast` or `ConsumeWandChargeAfterCast` for the cast's caster in place of spending a spell slot; the caster needs no `SpellcastingComponent` (a rogue with Use Magic Device, 2026-12-31). A cancelled item cast ends with its own state, so its scroll or wand can no longer be spent by a later cast (SPL-116, closed in batch 11 step 13, when scroll casts also began to roll arcane spell failure for a somatic spell of an arcane scroll, DMG p.238; a wand rolls none and cannot be used inside a Silence, delegated RAW readings in `docs/systems/RULES_COVERAGE.md` 4.1). Since the step 13 review a scroll or wand use first meets the Silence refusal (`ItemUseSilenceRefusal`, before Use Magic Device, the caster level check and the mishap), and a use that resolves outside the pipeline (a spell with no target to pick, through `TryApplySpellConsumableEffect`) first makes the cast core's Distraction and Failure checks through `ResolveDirectItemCastChecks` (entangled and grappled Concentration for a scroll, arcane spell failure, Blink, deafness); a spell lost to them spends the scroll or the charge. `TryUseStaff` refuses a silenced user (spell trigger) and makes no other casting check (ITM-087). A charmed creature heals its charmer with an item only by administering a potion to it while it is unconscious (`CharmedBehaviorController.AdministerHealingPotion`, the retrieve-item and use-item entries through `RunAIAction`), never a scroll or a wand.

Everything else goes through `TryApplySpellConsumableEffect`, which affects only the user. It handles healing, Mirror Image, and Buff/Debuff/Illusion/Control spells through `StatusEffectManager.AddEffect`. Any other effect returns "not supported for consumable use yet". `BuildConsumableSpellVariant` (GameManager.cs:6728) applies the stored metamagic with its own approximations. The spell pipeline itself is described in [Cast pipelines](spells.md#cast-pipelines).

Known deviations (details in [KNOWN_ISSUES.md](../KNOWN_ISSUES.md)):

- Scrolls and wands use the DMG item DC, 10 + SL + SL/2 (`SpellSaveDCRules.ForMagicItem`, DMG p.214, since 2026-10-09) at the level on the item's arcane or divine list (prices still use the lowest level on any list, ITM-074). Scrolls crafted in the workshop bake the item DC too (`CraftingExecutor.CraftedScrollSaveDC`, which the workshop label shows; heightened scrolls at the heightened level), never the crafter's own DC (owner ruling 2026-10-11, ITM-008); the crafted scroll's type and DC level follow the scribe's class (`CraftingExecutor.CraftedScrollClass`, DMG p.238-239: a wizard's Hold Person scroll is arcane at DC 14, a cleric's divine at DC 13), but its price and minimum caster level still use the template level (ITM-079).
- Potions exist only for spells the drink path resolves (hit-point healing, Buff, Debuff, Control, Illusion; `PotionFactory.IsOfferedAsPotion`), and a potion's spell goes to `StatusEffectManager.AddEffect` rather than the cast's `ApplySpellBuff` dispatch; there are no oils (ITM-080).

## Enchantments and materials

| File | Role |
|---|---|
| `Equipment/Items/ItemMaterial.cs` | `ItemMaterialType` (Standard, Adamantine, Mithral, ColdIron, AlchemicalSilver, Darkwood) and the per-item `ItemMaterial` (on `ItemData.Material`) |
| `Equipment/Materials/MaterialProperties.cs` | Single source of material rules: costs, modifiers, prefixes, `IsMaterialValidForItem`, `GetMasterworkCost` (300 weapon, 600 quarterstaff, 150 armor/shield, 6 a missile) |
| `Equipment/Enchantments/ItemMaterialFactory.cs` | Registers `mw_*` and material variants during `ItemDatabase.Init`; `ApplyMaterial` mutates in place |
| `Equipment/Enchantments/EnchantmentType.cs`, `EnchantmentStats.cs`, `EnchantmentProperties.cs` | 73 special abilities (plus `None`) and their registry rows (bonus equivalent or flat cost, slot, incompatibilities) |
| `Equipment/Enchantments/EnchantmentFactory.cs` | `CreateEnchantedVariant`: validate, check incompatibilities, cap the total at +10, apply side effects, **register into ItemDatabase**. Used by `ItemDatabase.RegisterCommonEnchantedItems` (16 items) |
| `Equipment/Enchantments/EnchantmentEffects.cs` | Combat math. `AdvancedEnchantmentEffects` is a second class in the same file. Called only from `CharacterController` (14 call sites) |
| `Equipment/Enchantments/ItemEnchantmentData.cs` | Per-item ability list (on `ItemData.Enchantment`) |

Price for weapons is base + (effective bonus)^2 x 2000, and for armor and shields base + (effective bonus)^2 x 1000, plus flat-cost abilities. Effective bonus is the enhancement plus the abilities' bonus equivalents (`ItemData.GetEnhancedPriceGp`).

**Materials wired in play:**

- `CharacterController` applies the masterwork +1 attack and the silver -1 damage (CharacterController.cs:8212-8214 for the attack bonus; the damage term is `ItemData.MaterialDamageModifier` in `BuildWeaponDamageBonus`, CharacterController.cs:6415), and DR bypass through `ItemData.GetBypassTags`.
- `Inventory` applies ACP, max Dex, ASF and weight through `ItemData.Effective*`, and adamantine armor DR.
- `CharacterStats` uses the mithral category shift for armor proficiency, the Barbarian fast-movement check and the armor speed reduction (`CharacterStats.ArmorReducesSpeed`, PHB p.123).

There is a data gap: base shields never set `ArmorMaterial`, so no mithral or darkwood shield variant can be created.

Reachability: since 2026-12-23 `StoreInventory.AddMaterialStoreVariants` lists the cold iron, silver and adamantine copies of the melee and thrown weapons, and `AddMasterworkStoreVariants` the masterwork copy of every weapon, armor and shield row that is not magic (ITM-466, fixed 2026-12-23). The store lists no mithral or darkwood item, no material armor, no masterwork or material ammunition and none of the 16 enchanted items from `RegisterCommonEnchantedItems`. Some NPC entries name `mw_*` items too, which can be looted after combat; a spawn never upgrades its listed gear (CRE-378, fixed 2026-12-23). No code path found gives a player the 16 enchanted items (read from code, not verified in Play mode).

**Enchantments wired in play.** These run in `CharacterController` attack resolution:

- extra-dice abilities: Flaming, Frost, Shock, Corrosive and Merciful
- burst and Thundering crit dice
- Holy, Unholy, Axiomatic and Anarchic (damage plus alignment bypass)
- Bane, Vicious, Vorpal and Brilliant Energy
- Wounding, which only logs
- Fortification (armor and shield percentages summed)

Keen, Throwing and Distance act only at creation time, in `EnchantmentFactory.ApplyAbilitySideEffects`. The remaining roughly 49 abilities are data only, including Speed, Ghost Touch, armor energy resistance, SR and skill bonuses. Their helpers in `EnchantmentEffects` have no callers, so grep for a call site before assuming an ability works.

Several combat defects are tracked in [KNOWN_ISSUES.md](../KNOWN_ISSUES.md): enchantment energy damage is resolved as physical damage, the Fortification percentages are wrong (ITM-078), and Keen stacks with Improved Critical. Since 2026-10-14 Fortification is rolled before the damage, so a negated critical gets no burst dice, `OnCriticalHit` or Vorpal (ITM-067). `MagicItemLootGenerator` (`Equipment/SpecificItems/`) also uses enchantments, but it is dead code.

## Rings, rods, wondrous items, staves, specific items

| System | Catalog | Obtainable in play | What works | What does not |
|---|---|---|---|---|
| Rings (`Equipment/Rings/`) | 54 variants: 37 passive, 9 active, 8 complex (`RingDatabase.Init`) | Store, crafting | Passive bonuses in `Inventory.ApplyRingBonuses`; Ring of Wizardry slots (`SpellcastingComponent.cs:1008-1018`); Ring of Counterspells hook (`CounterspellManager.TryRingCounterspell`, called from the cast core in `GameManager.CastCore.cs:1451`); Spell Turning pool and Ram charges on rest | Active abilities (`RingActivationManager.TryActivateRing`) are unreachable: the only entry is the consumable path, which rejects `Type == Ring`. Spell Storing/Counterspells cannot be loaded (`SpellStorageUI` is never opened). Ring of Regeneration never attaches `RegenerationEffect`, because it has no `RingAbilities` |
| Rods (`Equipment/Rods/`) | 33 (21 metamagic, 7 combat, 5 utility; comments saying 36 are wrong) | Store, crafting; held in a hand slot | Tooltip only | `MetamagicRodActivation` is called only by `Tests/Equipment/RodTests.cs`. No casting or combat code reads rod fields; only tooltips, the store and the crafting registry do. The spell-side hook `MetamagicData.ApplyFromRod` is also called only by tests. Rod daily uses are never reset (`RodDatabase.ResetDailyUses/ResetWeeklyUses` are called only by tests) |
| Wondrous (`Equipment/Wondrous/`) | 180 registration calls: about 170 real items plus 10 `TEST` items (WondrousItemDatabase.cs:266-277), which also appear in the store and crafting | Store, crafting | Passive bonuses in `Inventory.ApplyAllWondrousItemBonuses`; daily-use reset on rest | `WondrousItemActivation.TryActivate` is unreachable (`Type == Wondrous`). Even if reached it only spends a use and logs, except that Boots of Speed set haste flags (`CharacterStats.WondrousHasteActive`) that nothing reads. Boots of Speed haste, summons, Cubic Gate, Iron Cobra and similar items are data and tooltip only. `OnWeeklyReset` and `OnMonthlyReset` have no callers |
| Staves (`Equipment/Staves/`) | 20 `StaffDefinition`s (status labels: 2 Full, 13 Partial, 5 Stub) | No | `StaffValidator`, `StaffSpellSelectionPanel` and `TryUseStaff` exist | No code creates an ItemData with `IsStaff = true`. The only writes are the clone copy and the expiry (`ConvertStaffToMundane`, GameManager.cs:6673). Craft Staff lists nothing |
| Specific items (`Equipment/SpecificItems/`) | 60 definitions, 28 `SpecificItemBehavior` subclasses in `Equipment/Weapons` and `Equipment/Armor` | No | `CharacterController.cs:8083-9115` invokes `OnPreAttackRoll`, `OnDamageRoll`, `OnCriticalHit`, `OnHitApplied`, `OnKill` and defender `OnAttackedBy` | `CreateSpecificItem` has no callers. `OnEquip`, `Activate`, `OnLongRest` and other hooks are never called, so `IsEquipped`/`Wielder` guards stay false. The store "Specific" filter is always empty |

Rest resets happen in `GameManager.RenewItemUses` (`_Core/GameManager.Rest.cs`), a part of `RestorePartyAfterCombat`, which calls `RingActivationManager.OnRest` and `WondrousItemActivation.OnRest`. Nothing resets rods or weekly or monthly wondrous uses. A new session (`GameManager.BeginSession`) resets `RingUseTracker` and `CraftingTimeTracker`.

Despite its name, `Equipment/SpellStorage/` holds the Ring of Spell Storing and Ring of Counterspells code. It has nothing to do with scrolls or wands, which live in `Equipment/Items` (data) and `Equipment/Inventory` (factories and validators).

## Store, pricing and gold

`StoreInventory` (`Equipment/Store/StoreInventory.cs`) is a singleton MonoBehaviour on the GameManager GameObject. `EconomyService.EnsureStoreInventoryInitialized` creates it. `Awake` calls `InitializeStore` (:49), which builds `_availableItems` (rows of `StoreItemEntry`: ItemId, Category, PriceGp) and `_priceLookup`:

- hardcoded mundane weapons, armor and shields with prices
- their +1/+2 variants under "Magic Weapons/Armor/Shields", the cold iron, silver and adamantine weapons under "Mundane Weapons", and a masterwork (`mw_*`) copy of each mundane, cold iron and silver row beside it (`AddMasterworkStoreVariants`)
- 2 potions, 11 spell components (pouch, diamond dust, holy and unholy symbols, holly and mistletoe, the priced foci; batch 11 step 17) and gear
- then every generated scroll, potion and wand, and every ring, rod and wondrous item

`StoreUI` (`Equipment/Store/StoreUI.cs`, about 2,510 lines of code-built uGUI; the sell logic is in `StoreSelling.cs`) is opened from the pre-combat hub, and in a campaign from the screen between fights (gameplay loop steps 23 and 24; then without its start button), through `GameManager.OpenStoreFromPreCombat` (GameManager.cs:1502).

```
Buy  StoreUI.BuyItem (:2046)
       CreateItemInstance(entry.ItemId) -> CloneItem
       GameManager.SpendGold(entry.PriceGp) -> PartyStash.AddItem   (refund if the stash is locked)
Sell StoreUI.BuildSellStacks (:1436)  stash, or the chosen character's GeneralSlots only
       StoreSelling.AddToStacks: rows keyed by name + unrounded unit sell value (+ charges for wands);
       Quantity = sum of StackCount units (Equipment/Store/StoreSelling.cs, ITM-003)
     StoreUI.SellStackItems (:2266)  StoreSelling.RemoveUnits(N units) -> GameManager.AddGold(SellStack.LotPrice(N))
```

**Pricing.** The buy price is `StoreItemEntry.PriceGp`. The sell value is `StoreInventory.GetSellValue` (:404), which is `StoreSelling.SellValue(ResolveBaseValue)`: half the base value as an unrounded `decimal`, and for wands times current/max charges, preferring the `WandData` values (DMG p.214). `GetSellPrice` (:394) is one unit rounded down. A sale pays `SellStack.LotPrice(N)`, the lot's value rounded down once, because gold is kept in whole gp (three 25 gp scrolls pay 37 gp). `ResolveBaseValue` takes the first match in this order:

1. The appraised value, for appraised treasure items such as gems and art. They sell at 50% of it, although PHB p.112 makes them trade goods sold at full value (ITM-082).
2. The listed store price for the item's `Id`.
3. `GetEnhancedPriceGp(BasePriceGp)`.
4. A flat fallback by `ItemType`.

Store quirks (tracked in [KNOWN_ISSUES.md](../KNOWN_ISSUES.md)):

- `Add` writes the store price into a template's `BasePriceGp` when it is 0 (:294), and `AddEnhancedStoreVariants` overwrites the +1/+2 templates' `BasePriceGp` (:175). Prices seen elsewhere can therefore depend on whether the store has been opened.
- Treasure magic weapons and armor already include their enhancement in `BasePriceGp`, and `GetEnhancedPriceGp` adds it again.
- Only wands are prorated by charges; charged rings and wondrous items sell at half their full price whatever their charges (ITM-083).
- `EconomyService` has its own `GetBuyPrice`, `GetSellPrice`/`GetSellValue` (base price or appraised value, then `StoreSelling.SellValue`), `BuyItem` and `SellItem`. `BuyItem` and `SellItem` have no game callers (only `Tests/Inventory/StoreSellingRulesTests.cs` calls `SellItem`); `SellItem` sells one unit of a stack (ITM-003). The EconomyService price methods and `CalculateTotalSellValue` are used only by tests (`Tests/Services/EconomyServiceTests.cs`, `Tests/Inventory/StoreSellingRulesTests.cs`), so those EconomyService checks do not cover the real store.

**Starting kits** (gameplay loop step 19, 2026-12-28; `Campaign/Start/StartingKits.cs`). A creation record names what the character starts with (`CharacterCreationData.Kit`), and `GameManager.GiveStartingKit` gives it: `Legacy`, the default, is the class's own `SetupStartingEquipment` and the component kit, and stays so for the skirmish, the presets and the scenario harness, whose hashes depend on it; `Package` is a PHB starting package (`StartingKits.GivePackage(PackageId, inv)`; `StartingKits.For(className)` lists a class's); `RolledGold` is nothing at all (PHB p.111). Every package holds the same travel gear (`TravelGear`: backpack, waterskin, rations, bedroll, sack, flint and steel; `ItemDatabase.RegisterPlainGoods`), first in the pack, because `InventoryUI` shows only 20 pack slots (UI-077) and the wizard's package fills 25: what it hides are five of his ten candles. The pack itself grows, and the pre-combat inventory shows all of it. What the packages still lack is the wizard's spellbook (SPL-324). Since step 20 (2026-12-28) a campaign's characters choose: a hero built step by step in the step "Starting Equipment" (`CharacterCreationUI.RefreshStartingEquipment`, which shows list, gold and load), a ready-made one gets his class's first package (`CharacterCreationUI.ReadyMade`). `CharacterCreationData.TakePackage`, `TakeRolledGold` (rolls once for each class, `RolledGold` keeps the number) and `ForgetKit` (another class) write the record. `GameManager.GiveStartingGold` puts the gold in the party's purse when the character joins and rolls a package's own then. The purse is empty and the stash marked as seeded before that (`BeginSession`), so no caller of `EnsurePartyStashInitialized` fills it. What a caster lacks of his component kit, `SpellComponentKit.Missing`, stands on the pre-combat hub.

**One purse** (gameplay loop step 16, 2026-12-28; `Campaign/Purse.cs`). `Purse` counts copper (PHB p.112): `TrySpend(cp)` takes all or nothing, `Add(cp)`, `WholeGp` (rounded down), `Changed`, and `Purse.Format(cp)` for a text like "3 gp 2 sp".

| Purse | Whose | Used by |
|---|---|---|
| `GameManager.Campaign.Purse` | The party's; 1,000 gp at the start of a skirmish, in a campaign the gold of the characters' packages or their rolled gold (`GiveStartingGold`, gameplay loop step 20) | Store buy and sell and treasure coins, in whole gp through `EconomyService.PartyGold` (`GameManager.PartyGold/SpendGold/AddGold` go there); crafting and the priced material components no item stands for, of every member |
| `CharacterStats.OwnPurse` | A creature's own, empty at the start | The same components and crafting of a creature that is no member of the party |

`PurseOf.Of(stats)` picks the one that pays: the party's when `Campaign.MemberOf` knows the creature, whoever controls it, else its own (also in a static test without a campaign, which gives its characters money with `stats.OwnPurse.Add`). Rules code asks `PurseOf`, never one of the two by name. A refund goes through the same call. `EconomyService.OnGoldChanged` follows the purse, so the store's gold line also moves when a member crafts. Setting `PartyGold` makes the purse exactly that many gp and drops silver and copper; `SpendGold` and `AddGold` keep them. Item prices are whole gp (ITM-155, ITM-124).

## Crafting

The crafting files are `Assets/Scripts/Crafting/` (10 files) and the UI in `UI/Crafting/CraftingWorkshopUI.cs`. The workshop is opened from the "Crafting Workshop" button in `UI/Encounter/PreCombatHubUI.cs`, which calls `GameManager.OpenCraftingWorkshopFromPreCombat` (GameManager.cs:1442). Only the **first** party member with any item creation feat can craft. If no one has one, nothing is shown to the player (TODO at GameManager.cs:1458).

```
CraftingWorkshopUI.Open(stats, spellcasting, Inventory)
  list: CraftableItemRegistry.GetItemsForFeat (rings, rods, wondrous, staves, +1..+5 arms/armor tiers)
        or Generate{Scroll,Potion,Wand}Definitions(known spells)   (debug mode: all spells)
  CraftingValidator.Validate   (:154) feat by name -> crafter CL -> cost -> CheckSpellSources
        (crafter, party, scroll substitute) -> purse (PurseOf) -> XP floor -> upgrade target
  metamagic overlay for scrolls and wands (CraftingWorkshopUI.cs ~955-1050) recomputes level, DC and cost
  CraftingExecutor.Execute     purse, SpendXP (with rollback)
        -> ApplyEnhancementUpgrade | CreateScroll/CreatePotion/CreateWand | ItemDatabase.CloneItem(def.ItemId)
        -> crafter's Inventory.AddItem -> CraftingTimeTracker.AdvanceDays
```

Costs come from `CraftingCostCalculator.FromMarketPrice`: market/2 gp, market/25 XP, and max(1, market/1000) days. Gold comes from the purse that pays for the crafter (`PurseOf`): the party's. `CraftingValidator.DebugMode` is a static property set from the workshop's debug toggle; it makes crafting free and instant, skips every check and shows all spells. The toggle state is a static field (`CraftingWorkshopUI._debugMode`) that is copied into `DebugMode` on every `Open`, so it persists across workshop opens.

What each feat produces in practice:

- **Scribe Scroll, Craft Wand:** work, including metamagic scrolls and wands with a baked DC.
- **Brew Potion:** works. `CreatePotion` builds the potion with `PotionFactory.BuildPotion`, the builder of the store potions (spells that restore hit points as HealHP dice at the potion's caster level, others as a SpellEffect; ITM-002, fixed 2026-10-14). A brewed potion identical to the store's potion of that spell (`CraftingExecutor.MatchesStorePotion`) takes the store id `potion_<spellId>` and stacks with it; any other gets `crafted_potion_<spellId>_cl<N>`, so equal brewed potions stack. In debug mode a stackable crafted item's id gets `CraftingExecutor.DebugIdSuffix` (`_debug`) next to the `[DEBUG] ` name, so it never joins a paid stack. Both brew lists keep only spells that pass `PotionFactory.IsOfferedAsPotion`, the store's test (PHB p.89, DMG p.286; ITM-080). The potion is always made at the minimum caster level, and its gate, price and minimum caster level use `SpellData.SpellLevel` (ITM-079).
- **Forge Ring, Craft Rod, Craft Wondrous Item:** produce catalog clones. There are no spell prerequisites, because `AddSpellPrereqsFromItemDescription` is an empty stub.
- **Craft Magic Arms and Armor:** never succeeds. All tiers are upgrades, and the UI never sets an upgrade target, so `Validate` stops at the upgrade-target check.
- **Craft Staff:** lists nothing.

Other gaps:

- The Spellcraft DC for a missing spell is displayed but never rolled.
- Scroll substitution charges gold but consumes no scroll.
- The metamagic overlay overwrites `GoldCost`, dropping the substitution cost.
- `CraftingTimeTracker.OnDaysAdvanced` has no subscribers.

All of these are tracked in [KNOWN_ISSUES.md](../KNOWN_ISSUES.md).

## Treasure generation and post-combat loot

```
GameManager.BeginPostCombatLootCollection (GameManager.LootCollection.cs) -> RunPostFight -> RollSpoils (GameManager.PostFight.cs)
  GeneratePostCombatTreasure (GameManager.TreasureGeneration.cs)
     EL = EncounterService.CalculateEncounterLevel(GetDefeatedEnemiesForXP(), this fight's defeated enemies)
     DND35e.Treasure.TreasureGenerator.Generate(el)      coins, goods, items per DMG Table 3-5
        MagicItemGenerator.Generate(tier) -> MagicItemResult (name, type string, price, enhancement,
                                             ability names, scroll spells; no ItemData)
  coins -> AddGold (party gold, automatic)
  TreasureItemConverter.ConvertAll (:58)                  best party Appraise modifier
  GatherPostCombatLootEntries (enemy equipment, ground) + GatherTreasureItemLootEntries -> PostFightContext.Loot
  IPostFightDecider.ChooseLoot -> LootCollectionUI (UI/Inventory/LootCollectionUI.cs) -> GameManager.TakeLoot -> PartyStash
  ... later RestorePartyAfterCombat (ring and wondrous rest resets)
```

`TreasureGenerator.Generate` accepts a `monsterGearGP` deduction, but the caller never passes one. It uses unseeded `UnityEngine.Random`.

Converted treasure items are **value-only placeholders**. Each has a name, price, `Type`, `Slot` and an enhancement number. Weapons have no damage dice. Potions and scrolls have no spell or `ConsumableEffect`. Rings have `IsRing = false`. Wands, rods and staves become `ItemType.Wondrous` with no flags set. Their ids are not in ItemDatabase, so they are only useful for selling. Gems and art get an Appraise check (DC 12/15/20/25 by value); a failure skews the appraised value by 10-80%. Magic items are not appraised.

Dead code to ignore: `Equipment/SpecificItems/MagicItemLootGenerator.cs`, an older CR-budget generator, and `TreasureGenerator/TreasureUI.cs` with `GameManager.GenerateAndShowTreasure`. Neither has callers, and `LootCollectionUI` replaced the second.

## Tests that touch this area

The tests are static `RunAll()` harnesses run by hand (see [TESTING.md](../TESTING.md)). Coverage of this area:

- `Tests/Crafting/CraftingSystemTests.cs`: cost formulas, minimum caster levels, constants, `SpendXP` and the crafted scroll's DC and class (`CraftingExecutor.CraftedScrollSaveDC`, `Execute` in debug mode); no `Validate` run.
- `Tests/Crafting/BrewedPotionRulesTests.cs`: brewed potions (`PotionFactory.BuildPotion`, `CraftingExecutor` ids and stacking, the brew list, drinking).
- `Tests/Inventory/StoreSellingRulesTests.cs`: sell stacks, lot rounding, wand proration, `EconomyService.SellItem`, `StoreInventory` sell prices, and the masterwork copies and their store rows.
- `Tests/Equipment/RodTests.cs`: rod data and `MetamagicRodActivation`.
- `Tests/Services/EconomyServiceTests.cs`: the unused EconomyService pricing.
- `Tests/Inventory/PostCombatLootCollectionTests.cs`: loot, stash and inventory transfer.
- `Tests/Encounters/PostFightFlowTests.cs`: the after-fight stages without a window: their order, coins, the dice of treasure and appraisal, taking an item, who shares the XP.
- `Tests/Character/EncumbranceTests.cs`, `Tests/Maneuvers/SunderInventoryRemovalTests.cs`: inventory weight and removal.

Other suites reach parts of this area in passing: the scroll and wand factories and `ScrollData`/`WandData` (`Tests/Magic`, `Tests/Combat/MirrorImageRulesTests.cs`, the cast-pipeline scenarios), `RingFactory` and `WondrousItemFactory` (the save, bonus-stacking and class suites), `EnchantmentFactory`, `MaterialProperties`, `WandValidator` and `StaffValidator`. No test references `ScrollValidator`, `StaffDatabase`, `WondrousItemDatabase`, or the treasure tables themselves (`TreasureGenerator`, `MagicItemGenerator`, `TreasureItemConverter`: `PostFightFlowTests` checks only the order of their dice and that the loot list holds what they give). Changes there need a manual Play-mode check. Item recipes (weapons, abilities, rings, rods, staves, wondrous items, consumables, store, crafting) are in [DEVELOPMENT_RECIPES.md](../DEVELOPMENT_RECIPES.md).
