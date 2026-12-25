using System;
using System.Collections.Generic;
using DND35.AI.Knowledge;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Utilities
{
/// <summary>
/// A few creatures under fair information, for the suites of batch 17 step 15b: the provider in force knows them alone, and
/// what happens to them is witnessed by them (OutcomeRecorder.TestField). Disposing it destroys them and restores both. Play
/// mode only (CharacterController.Init needs Awake, TST-009).
/// </summary>
internal sealed class FairBoard : IDisposable
{
    public readonly List<CharacterController> Creatures = new List<CharacterController>();
    public readonly PerceivedKnowledgeProvider Provider;
    private readonly IKnowledgeProvider _before = KnowledgeService.Provider;

    public FairBoard(bool trueNumbers = false)
    {
        Provider = new PerceivedKnowledgeProvider(trueNumbers, () => new List<CharacterController>(Creatures));
        KnowledgeService.Provider = Provider;
        OutcomeRecorder.TestField = Creatures;
    }

    public void Dispose()
    {
        KnowledgeService.Provider = _before;
        OutcomeRecorder.TestField = null;
        TestHelpers.DestroyCharacters(Creatures.ToArray());
        Creatures.Clear();
    }

    public CharacterController Add(string name, CharacterTeam team, int x, int y = 60, string cls = "Fighter", int level = 5, int intelligence = 10,
        int str = 14, int dex = 12, int wis = 10)
    {
        CharacterController c = TestHelpers.CreateCharacter(name, cls, level: level, str: str, dex: dex, wis: wis, intelligence: intelligence, gridPosition: new Vector2Int(x, y));
        c.SetTeam(team);
        TestHelpers.SetGridPosition(c, x, y);
        StatusEffectManager effects = c.StatusEffectManager != null ? c.StatusEffectManager : c.gameObject.AddComponent<StatusEffectManager>();
        effects.Init(c.Stats);
        Creatures.Add(c);
        return c;
    }

    public CharacterController Watcher(int intelligence = 10) => Add("Watcher", CharacterTeam.Player, 60, intelligence: intelligence);
    public CharacterController Foe(int x = 63) => Add("Foe", CharacterTeam.Enemy, x);

    public static void Wear(CharacterController c, ItemID item, EquipSlot slot)
    {
        global::Inventory inventory = c.GetComponent<InventoryComponent>().CharacterInventory;
        inventory.DirectEquip(ItemDatabase.CloneItem(item), slot);
        inventory.RecalculateStats();
    }

    public static void Vanish(CharacterController c)
    {
        c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.INVISIBILITY).Clone(), c.Stats.CharacterName, 10);
        c.ApplyInvisibilityEffect(10, c, isMoving: false);
    }

    /// <summary>The observer sees the foe where it stands, as SightRecorder writes it.</summary>
    public static LastKnownPositionTracker Saw(CharacterController observer, CharacterController foe)
    {
        LastKnownPositionTracker tracker = LastKnownPositionTracker.Ensure(observer);
        tracker.UpdateLastKnownPosition(foe);
        return tracker;
    }

    public static void Hit(CharacterController target, int amount, DamageType type, AttackSource source = AttackSource.Weapon, DamageBypassTag tags = DamageBypassTag.Slashing)
        => target.Stats.ApplyIncomingDamage(amount, new DamagePacket { RawDamage = amount, Types = new HashSet<DamageType> { type }, AttackTags = tags, Source = source });

    public static void Attack(CharacterController target, int total, bool hit)
        => OutcomeRecorder.OnAttacks(target, new List<CombatResult> { new CombatResult { DieRoll = 10, TotalRoll = total, Hit = hit } });
}
}
