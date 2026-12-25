using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Character
{
/// <summary>
/// CRE-046: a controller reused for a new creature (the enemy pool SceneBootstrap builds once, reused by every
/// encounter) must not keep anything from the creature it held before. Each test spawns a creature into a
/// controller through the real spawn path (GameManager.InitializeNPCFromDefinition, which starts with
/// GameManager.ResetCharacterSlotForSpawn), dirties its runtime state, spawns another creature into the same controller
/// and compares the result with the same creature spawned into a fresh controller. Party slots go through
/// GameManager.ResetPCSlotForNewCharacter, the same reset, before Init.
/// Needs Play mode (a scene GameManager). The test controllers sit off the grid and are destroyed afterwards; the
/// scene's own pool slots are not touched (the scenario rules/slot-reuse-* pair covers them, docs/TESTING.md 3.4).
/// </summary>
public static class NpcSlotReuseTests
{
    private static int _passed;
    private static int _failed;

    private static readonly Vector2Int SlotPos = new Vector2Int(-40, -40);
    private static readonly Vector2Int PartnerPos = new Vector2Int(-42, -40);
    private static readonly Vector2Int FreshPos = new Vector2Int(-44, -40);

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        NPCDatabase.Init();
        ItemDatabase.Init();
        SpellDatabase.Init();
        FeatDefinitions.Init();

        Debug.Log("========== NPC SLOT REUSE TESTS (CRE-046) ==========");

        if (GameManager.Instance == null)
        {
            Assert(false, "NPC slot reuse tests need Play mode with a scene GameManager");
        }
        else
        {
            TestTraitCreatureThenPlainCreature();
            TestCasterThenPlainCreature();
            TestPlainCreatureThenTraitCreature();
            TestRespawnClearsOthersMemoryOfSlot();
            TestPartySlotGetsNewCharacter();
            TestAuraSaveImmunityForgottenWithSource();
            TestFrightfulPresenceImmunityForgottenWithSource();
            TestReusedSlotDestroysOldProfile();
            TestTotalDefenseClearedOnRespawn();
            TestRetrievedItemClearedOnRespawn();
            TestDamageMemoryClearedOnRespawn();
            TestCreatureMemoryAndNumberOnRespawn();
            TestCreatureMemoryClearedAtEncounterReset();
            TestPersonalityClearedOnRespawn();
            TestElevationClearedOnRespawn();
            TestElevationClearedAtEncounterReset();
            TestFlightStateClearedOnRespawn();
            TestFlightStateClearedAtEncounterReset();
        }

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
    }

    private static void Assert(bool condition, string testName)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}");
        }
    }

    /// <summary>
    /// AI-017: a spawn creates the creature's profile through GameManager.CreateRuntimeAIProfile, so it is tracked and
    /// has its type's defaults and name (AI-053); respawning the slot gives it a new profile and destroys the old one
    /// (no longer tracked). Object.Destroy runs at the end of the frame, so the test reads the tracking set.
    /// </summary>
    private static void TestReusedSlotDestroysOldProfile()
    {
        CharacterController slot = NewController("AI017_ProfileSlot");
        try
        {
            FieldInfo trackedField = typeof(GameManager).GetField("_runtimeCreatedAIProfiles", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert(trackedField != null, "AI-017: GameManager._runtimeCreatedAIProfiles exists");
            if (trackedField == null)
                return;
            var tracked = (HashSet<DND35.AI.AIProfile>)trackedField.GetValue(GameManager.Instance);

            Spawn(slot, Def("wolf_pack_hunter"), SlotPos);
            DND35.AI.AIProfile first = slot.aiProfile;
            Assert(first is DND35.AI.Profiles.AnimalAIProfile && tracked.Contains(first),
                "AI-017: a spawned wolf gets a tracked runtime Animal profile");
            Assert(first != null && first.ProfileName == "Animal" && first.CombatStyle == DND35.AI.CombatStyle.Melee
                    && Mathf.Approximately(first.Aggression, 0.75f),
                "AI-017, AI-053: the runtime profile carries the Animal defaults and name (" + (first != null ? first.ProfileName : "null") + ")");

            Spawn(slot, Def("orc_warrior"), SlotPos);
            DND35.AI.AIProfile second = slot.aiProfile;
            Assert(second != null && second != first && tracked.Contains(second),
                "AI-017: the respawned slot gets a new tracked profile");
            Assert(first != null && !tracked.Contains(first),
                "AI-017: the reused slot's old profile is destroyed (no longer tracked)");
        }
        finally
        {
            Cleanup(slot);
        }
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    private static CharacterController NewController(string name)
    {
        var go = new GameObject(name);
        return go.AddComponent<CharacterController>();
    }

    private static void Spawn(CharacterController cc, NPCDefinition def, Vector2Int pos)
    {
        GameManager.Instance.InitializeNPCFromDefinition(cc, def, pos, null, null);
    }

    /// <summary>
    /// Drops the test controller's runtime profile from the GameManager's tracking set and destroys it, so a test's spawn
    /// leaves no stale tracked profile for later checks in the same Play session (AI-017).
    /// </summary>
    private static void DestroyTrackedProfile(GameManager gm, CharacterController cc)
    {
        DND35.AI.AIProfile profile = cc.aiProfile;
        if (gm == null || profile == null)
            return;
        FieldInfo trackedField = typeof(GameManager).GetField("_runtimeCreatedAIProfiles", BindingFlags.Instance | BindingFlags.NonPublic);
        var tracked = trackedField != null ? trackedField.GetValue(gm) as HashSet<DND35.AI.AIProfile> : null;
        if (tracked == null || !tracked.Remove(profile))
            return;
        cc.aiProfile = null;
        Object.DestroyImmediate(profile);
    }

    private static NPCDefinition Def(string id)
    {
        NPCDefinition template = NPCDatabase.Get(id);
        return template != null ? template.Clone() : null;
    }

    private static void Cleanup(params CharacterController[] controllers)
    {
        GameManager gm = GameManager.Instance;
        foreach (CharacterController cc in controllers)
        {
            if (cc == null)
                continue;
            cc.ReleaseGrappleState("NpcSlotReuseTests cleanup");
            if (gm != null && gm.Grid != null)
                gm.Grid.ClearCreatureOccupancy(cc);
            AIService.ForgetAuraSaveImmunities(cc);
            FrightfulPresenceLedger.Forget(cc);
            DestroyTrackedProfile(gm, cc);
            Object.DestroyImmediate(cc.gameObject);
        }
    }

    /// <summary>
    /// The gibbering mouther (gibbering aura, engulf, spittle, ground manipulation, blood drain) with every other
    /// conditional trait copied in from database clones: the allip's incorporeality and Babble aura, the hell hound's
    /// breath weapon, a dragon's secondary breath weapon and frightful presence, the ghast's stench and the troll's
    /// regeneration. The base is the mouther, a living grappler (the allip spawned dead until CRE-044's fix, and a grapple
    /// with a dead creature ends at once). Templates are never mutated: every source is a Clone.
    /// </summary>
    private static NPCDefinition KitchenSink(out string missing)
    {
        var gaps = new List<string>();
        NPCDefinition def = Def("gibbering_mouther");
        if (def == null || def.Engulf == null || def.RangedSpecialAttack == null || def.TerrainManipulation == null || def.BloodDrain == null)
        {
            missing = "gibbering_mouther";
            return null;
        }

        def.Id = "cre046_kitchen_sink";
        def.Name = "Kitchen Sink";

        NPCDefinition hound = Def("hell_hound");
        if (hound?.BreathWeapon != null) def.BreathWeapon = hound.BreathWeapon; else gaps.Add("hell_hound breath");

        // A second breath mode (a metallic dragon's gas; batch 16 step 10): the hound's breath stays mode 0.
        NPCDefinition secondary = NPCDatabase.AllNPCs.FirstOrDefault(d => d != null && d.BreathModes != null && d.BreathModes.Count > 1)?.Clone();
        if (secondary != null && def.BreathModes != null) def.BreathModes.Add(secondary.BreathModes[1]); else gaps.Add("secondary breath");

        NPCDefinition fearsome = NPCDatabase.AllNPCs.FirstOrDefault(d => d != null && d.FrightfulPresence != null)?.Clone();
        if (fearsome != null) def.FrightfulPresence = fearsome.FrightfulPresence; else gaps.Add("frightful presence");

        NPCDefinition allip = Def("allip");
        if (allip != null && allip.IsIncorporeal && allip.AuraAbility != null)
        {
            def.IsIncorporeal = true;
            def.AuraAbility = allip.AuraAbility;
        }
        else gaps.Add("allip incorporeality and aura");

        NPCDefinition ghast = Def("ghast");
        if (ghast != null && ghast.Stench != null && ghast.Stench.SaveDC > 0)
        {
            def.Stench = ghast.Stench.Clone(); // never the template itself (CRE-023)
        }
        else gaps.Add("ghast stench");

        NPCDefinition troll = Def("troll");
        if (troll != null && troll.RegenerationAmount > 0)
        {
            def.RegenerationAmount = troll.RegenerationAmount;
            def.RegenerationSuppressedBy = troll.RegenerationSuppressedBy;
        }
        else gaps.Add("troll regeneration");

        missing = gaps.Count > 0 ? string.Join(", ", gaps) : null;
        return def;
    }

    private static List<string> TraitsOf(CharacterController cc)
    {
        var t = new List<string>();
        if (cc.IsIncorporeal) t.Add("incorporeal");
        if (cc.HasAuraAbility) t.Add("aura");
        if (cc.HasBreathWeapon) t.Add("breath");
        if (cc.BreathModeCount > 1) t.Add("secondary breath");
        if (cc.HasFrightfulPresence) t.Add("frightful presence");
        if (cc.HasEngulf) t.Add("engulf");
        if (cc.HasRangedSpecialAttack) t.Add("ranged special");
        if (cc.HasBloodDrain) t.Add("blood drain");
        if (cc.HasTerrainManipulation) t.Add("terrain manipulation");
        if (cc.HasStenchAura) t.Add("stench");
        if (cc.HasRegeneration) t.Add("regeneration");
        if (!cc.HasBombardierAcidSprayReady) t.Add("acid spray used this round");
        if (cc.CleaveUsedThisRound) t.Add("cleave used this round");
        if (cc.FreeRangedSpecialUsedThisRound) t.Add("spittle used this round");
        if (cc.GazeStance != GazeStance.Normal) t.Add("gaze stance");
        if (cc.ReadiedAction != null) t.Add("readied action");
        if (cc.ChargeInProgress) t.Add("charging");
        if (cc.StartedFullRound != null) t.Add("started full-round action");
        return t;
    }

    private static string ComponentSet(CharacterController cc)
        => string.Join(",", cc.GetComponents<Component>().Select(c => c.GetType().Name).OrderBy(n => n, System.StringComparer.Ordinal));

    private static string TagSet(CharacterController cc)
        => string.Join(",", cc.Tags.GetAllTags().OrderBy(n => n, System.StringComparer.Ordinal));

    // ── Tests ───────────────────────────────────────────────────────────

    /// <summary>
    /// Kitchen sink creature, dirtied at runtime (grapple, spell effect, condition, haste, Power Attack, spent move,
    /// tag, AI tracker component, sprite tint, acid spray, Cleave and spittle used this round, target priority), then an orc warrior in the same
    /// controller: none of it may remain, and the controller must match an orc warrior spawned into a fresh one.
    /// </summary>
    private static void TestTraitCreatureThenPlainCreature()
    {
        NPCDefinition sink = KitchenSink(out string missing);
        Assert(sink != null && missing == null, "CRE-046: the kitchen-sink creature has every conditional trait source" + (missing != null ? " (missing: " + missing + ")" : ""));
        if (sink == null)
            return;

        CharacterController slot = NewController("CRE046_Slot");
        CharacterController partner = NewController("CRE046_Partner");
        CharacterController fresh = NewController("CRE046_Fresh");
        try
        {
            Spawn(slot, sink, SlotPos);
            Spawn(partner, Def("orc_warrior"), PartnerPos);

            List<string> before = TraitsOf(slot);
            Assert(before.Count >= 11, "CRE-046 control: the kitchen sink spawns with 11 traits (has " + string.Join(", ", before) + ")");

            // Dirty the runtime state the way a fight would.
            MethodInfo establish = typeof(CharacterController).GetMethod("EstablishGrappleWith", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert(establish != null, "CRE-046: CharacterController.EstablishGrappleWith exists for the grapple-link check");
            if (establish != null)
                establish.Invoke(slot, new object[] { partner });
            Assert(slot.IsGrappling() && partner.IsGrappling(), "CRE-046 control: the slot and its partner grapple before the reuse");

            ActiveSpellEffect bulls = slot.StatusEffectManager != null
                ? slot.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.BULLS_STRENGTH)?.Clone(), "Test", 5)
                : null;
            Assert(bulls != null && slot.StatusEffectManager.ActiveEffects.Count > 0, "CRE-046 control: a spell effect sits on the slot before the reuse");
            slot.ApplyCondition(CombatConditionType.Shaken, 5, "CRE-046 test");
            slot.ApplyHasteEffect(5, slot);
            slot.Stats.BaseAttackBonusOverride = 4;
            slot.SetPowerAttack(2);
            slot.SetRapidShot(true);
            slot.HasMovedThisTurn = true;
            slot.Actions.MoveActionUsed = true;
            slot.CurrentTurnStart.Compulsion = new TurnCompulsion { Turned = true };
            slot.Tags.AddTag("ScenarioOverride:CRE046");
            LastKnownPositionTracker oldTracker = slot.GetComponent<LastKnownPositionTracker>();
            Assert(oldTracker != null, "CMB-094: a spawned creature has a LastKnownPositionTracker from Init");
            if (oldTracker != null)
            {
                oldTracker.UpdateLastKnownPosition(partner);
                oldTracker.Pinpoint(partner);
                oldTracker.RegisterLastKnownAutoMiss(partner);
            }
            Assert(oldTracker != null && oldTracker.HasLastKnownPosition(partner) && oldTracker.IsPinpointedThisRound(partner)
                    && oldTracker.GetConsecutiveLastKnownAutoMisses(partner) == 1,
                "CMB-094 control: the old creature tracks its partner's square, has pinpointed it and counts an auto-miss");
            slot.SetAcidSprayUsedThisRound(true);
            slot.SetCleaveUsedThisRound(true);
            slot.SetFreeRangedSpecialUsedThisRound(true);
            GazeRules.SetStance(slot, GazeStance.Averted, null); // batch 16 step 13: the stance is per-creature state (CRE-046)
            // Combat basics step 16: the readied action and the charge marker are per-creature state (CRE-046).
            slot.ReadiedAction = new ReadiedAction { Trigger = ReadyTrigger.CreatureMoves, Kind = ReadiedActionKind.Attack, Watched = partner };
            slot.ChargeInProgress = true;
            // Combat basics step 22: the started full-round action is per-creature state (CRE-046).
            slot.StartedFullRound = new StartedFullRoundAction { Kind = StartedFullRoundKind.CoupDeGrace, Target = partner };
            FrightfulPresenceLedger.GrantImmunity(partner, slot);
            FrightfulPresenceLedger.GrantImmunity(slot, partner);
            slot.PriorityTargetName = "Someone";
            SpriteRenderer sr = slot.GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = Color.red;

            Spawn(slot, Def("orc_warrior"), SlotPos);
            Spawn(fresh, Def("orc_warrior"), FreshPos);

            List<string> after = TraitsOf(slot);
            Assert(after.Count == 0, "CRE-046: an orc warrior in the reused slot has none of the kitchen sink's traits (left: " + string.Join(", ", after) + ")");
            Assert(!slot.IsGrappling() && !partner.IsGrappling() && !partner.HasCondition(CombatConditionType.Grappled),
                "CRE-046: the reuse ends the old creature's grapple and frees its partner");
            Assert(slot.StatusEffectManager != null && slot.StatusEffectManager.ActiveEffects.Count == 0, "CRE-046: no spell effect of the old creature remains");
            Assert(!slot.HasCondition(CombatConditionType.Shaken) && slot.GetActiveConditions().Count == fresh.GetActiveConditions().Count,
                "CRE-046: no condition of the old creature remains");
            Assert(slot.ActiveHasteEffect == null, "CRE-046: the old creature's Haste record is gone");
            Assert(slot.PowerAttackValue == 0 && !slot.RapidShotEnabled && slot.CurrentAttackDamageMode == fresh.CurrentAttackDamageMode,
                "CRE-046: Power Attack, Rapid Shot and the damage mode start from the defaults");
            Assert(!slot.HasMovedThisTurn && !slot.Actions.MoveActionUsed, "CRE-046: turn and action-economy state start fresh");
            Assert(slot.CurrentTurnStart.Compulsion == null, "CRE-046: the old creature's turn-start compulsions are gone (batch 12 step 7)");
            Assert(!slot.Tags.HasTag("ScenarioOverride:CRE046") && TagSet(slot) == TagSet(fresh),
                "CRE-046: the tags equal a fresh orc warrior's (" + TagSet(slot) + " vs " + TagSet(fresh) + ")");
            Assert(slot.GetComponents<LastKnownPositionTracker>().Length == 1 && slot.GetComponent<LastKnownPositionTracker>().IsEmpty,
                "CRE-046, CMB-094: the reused slot keeps one position tracker, cleared of the old creature's squares, pinpoints and auto-miss counts");
            Assert(ComponentSet(slot) == ComponentSet(fresh),
                "CRE-046: the reused slot has the components of a fresh spawn (" + ComponentSet(slot) + " vs " + ComponentSet(fresh) + ")");
            Assert(slot.PriorityTargetName == null && slot.aiProfile != null && fresh.aiProfile != null && slot.aiProfile.GetType() == fresh.aiProfile.GetType(),
                "CRE-046: the AI profile and target priority are the orc warrior's");
            Assert(sr == null || sr.color == Color.white, "CRE-046: the old creature's sprite tint is gone");
            Assert(slot.Stats.STR == fresh.Stats.STR && slot.Stats.BaseAttackBonus == fresh.Stats.BaseAttackBonus,
                "CRE-046: STR and BAB equal a fresh orc warrior's (no Bull's Strength, no BAB override)");
            Assert(!FrightfulPresenceLedger.IsImmune(partner, slot) && !FrightfulPresenceLedger.IsImmune(slot, partner),
                "CRE-046, D12: no frightful-presence immunity of or against the old creature remains (FrightfulPresenceLedger.Forget)");
            Assert(!slot.IsDead && slot.CurrentHPState == fresh.CurrentHPState, "CRE-046: the HP state is the new creature's");
        }
        finally
        {
            Cleanup(slot, partner, fresh);
        }
    }

    /// <summary>A prepared caster, then an orc warrior: no spellcasting component and none of the caster's gear stays.</summary>
    private static void TestCasterThenPlainCreature()
    {
        CharacterController slot = NewController("CRE046_CasterSlot");
        try
        {
            NPCDefinition adept = Def("arcane_missile_adept");
            Assert(adept != null, "CRE-046: arcane_missile_adept exists");
            if (adept == null)
                return;

            Spawn(slot, adept, SlotPos);
            Assert(slot.Spellcasting != null, "CRE-046 control: the adept spawns with a SpellcastingComponent");
            Assert(slot.AIControl == DND35.AI.Knowledge.AIControlFlags.MagicMissileOnly,
                "batch 13 step 7 control: the adept's AI:MagicMissileOnly tag gives its slot the MagicMissileOnly control flag");

            Spawn(slot, Def("orc_warrior"), SlotPos);
            Assert(slot.Spellcasting == null && slot.GetComponent<SpellcastingComponent>() == null,
                "CRE-046: an orc warrior in the adept's slot has no SpellcastingComponent");
            Assert(slot.AIControl == DND35.AI.Knowledge.AIControlFlags.None,
                "CRE-046: an orc warrior in the adept's slot has no AI control flag (batch 13 step 7)");

            global::Inventory inv = slot.InventoryComp != null ? slot.InventoryComp.CharacterInventory : null;
            ItemData main = inv != null ? inv.RightHandSlot : null;
            Assert(main != null && main.Id != null && !main.Id.Contains("quarterstaff"),
                "CRE-046: the orc warrior wields its own weapon, not the adept's quarterstaff (" + (main != null ? main.Id : "none") + ")");
        }
        finally
        {
            Cleanup(slot);
        }
    }

    /// <summary>The reset must not get in the way of the next creature's own traits: an orc, then an allip.</summary>
    private static void TestPlainCreatureThenTraitCreature()
    {
        CharacterController slot = NewController("CRE046_PlainSlot");
        try
        {
            Spawn(slot, Def("orc_warrior"), SlotPos);
            Spawn(slot, Def("allip"), SlotPos);
            Assert(slot.IsIncorporeal && slot.HasAuraAbility, "CRE-046: an allip spawned into an orc's slot is incorporeal and has its Babble aura");
        }
        finally
        {
            Cleanup(slot);
        }
    }

    /// <summary>
    /// Respawning a slot clears what other characters keep on it: the observer (registered in GameManager.NPCs so
    /// that ResetCharacterSlotForSpawn's loop over other characters reaches it) loses its remembered square, its feint
    /// window against the slot and a counterspell readied against it.
    /// </summary>
    private static void TestRespawnClearsOthersMemoryOfSlot()
    {
        GameManager gm = GameManager.Instance;
        CharacterController observer = NewController("CRE046_Observer");
        CharacterController slot = NewController("CRE046_Seen");
        bool listed = false;
        try
        {
            Spawn(observer, Def("orc_warrior"), PartnerPos);
            Spawn(slot, Def("orc_warrior"), SlotPos);
            gm.NPCs.Add(observer);
            listed = true;

            LastKnownPositionTracker tracker = observer.GetComponent<LastKnownPositionTracker>();
            Assert(tracker != null, "CMB-094: the observer has a LastKnownPositionTracker from Init");
            if (tracker == null)
                return;
            tracker.UpdateLastKnownPosition(slot);
            Assert(tracker.HasLastKnownPosition(slot), "CRE-046 control: the observer remembers the creature's square");

            MethodInfo feint = typeof(CharacterController).GetMethod("RegisterSuccessfulFeint", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert(feint != null, "CRE-046: CharacterController.RegisterSuccessfulFeint exists for the feint-window check");
            if (feint != null)
                feint.Invoke(observer, new object[] { slot });
            Assert(FeintWindowCount(observer) == 1, "CRE-046 control: the observer holds a feint window against the creature");

            PropertyInfo readied = typeof(CharacterController).GetProperty("ReadiedCounterspell", BindingFlags.Instance | BindingFlags.Public);
            if (readied != null)
                readied.SetValue(observer, new DND35.Magic.CounterspellData { Counterspeller = observer, WatchedCaster = slot });
            Assert(observer.ReadiedCounterspell != null && observer.ReadiedCounterspell.WatchedCaster == slot,
                "CRE-046 control: the observer has a counterspell readied against the creature");

            Spawn(slot, Def("orc_warrior"), SlotPos);

            Assert(!tracker.HasLastKnownPosition(slot), "CRE-046: the respawn drops the observer's remembered square");
            Assert(FeintWindowCount(observer) == 0, "CRE-046: the respawn drops the observer's feint window against the old creature");
            Assert(observer.ReadiedCounterspell == null, "CRE-046: the respawn drops a counterspell readied against the old creature");
        }
        finally
        {
            if (listed)
                gm.NPCs.Remove(observer);
            Cleanup(observer, slot);
        }
    }

    /// <summary>Number of feint windows <paramref name="cc"/> holds (private list, read by name; TST-006).</summary>
    private static int FeintWindowCount(CharacterController cc)
    {
        FieldInfo f = typeof(CharacterController).GetField("_activeFeintWindows", BindingFlags.Instance | BindingFlags.NonPublic);
        return f != null && f.GetValue(cc) is System.Collections.ICollection list ? list.Count : -1;
    }

    private static CharacterStats PcStats(string name)
    {
        return new CharacterStats(name, 3, "Fighter",
            16, 12, 14, 10, 10, 10,
            3, 0, 0,
            8, 1, 0,
            6, 1, 24,
            "Human");
    }

    /// <summary>Builds a party character in <paramref name="cc"/> the way the presets and the harness do.</summary>
    private static void SetupParty(CharacterController cc, CharacterStats stats)
    {
        GameManager.Instance.ResetPCSlotForNewCharacter(cc);
        cc.Init(stats, SlotPos, null, null);
        InventoryComponent inv = cc.GetComponent<InventoryComponent>() ?? cc.gameObject.AddComponent<InventoryComponent>();
        inv.Init(stats);
        StatusEffectManager sem = cc.StatusEffectManager;
        if (sem == null)
            sem = cc.gameObject.AddComponent<StatusEffectManager>();
        sem.Init(stats);
    }

    /// <summary>
    /// A party slot that gets a different character (character creation, a test-party preset, the scenario harness)
    /// goes through GameManager.ResetPCSlotForNewCharacter: the old character's feat toggles, turn state, tags, AI
    /// tracker, feint window and spell effects must not carry over to the new one.
    /// </summary>
    private static void TestPartySlotGetsNewCharacter()
    {
        CharacterController pc = NewController("CRE046_PartySlot");
        CharacterController partner = NewController("CRE046_PartyPartner");
        try
        {
            SetupParty(pc, PcStats("Old Fighter"));
            Spawn(partner, Def("orc_warrior"), PartnerPos);

            pc.SetPowerAttack(2);
            pc.SetFightingDefensively(true);
            pc.SetRapidShot(true);
            pc.HasMovedThisTurn = true;
            pc.Tags.AddTag("ScenarioOverride:CRE046Party");
            LastKnownPositionTracker pcTracker = pc.GetComponent<LastKnownPositionTracker>();
            Assert(pcTracker != null, "CMB-094: a party character has a LastKnownPositionTracker from Init, as an NPC does");
            if (pcTracker != null)
                pcTracker.Pinpoint(partner);
            Assert(pcTracker != null && pcTracker.IsPinpointedThisRound(partner), "CMB-094 control: the old party character has pinpointed its partner");
            MethodInfo feint = typeof(CharacterController).GetMethod("RegisterSuccessfulFeint", BindingFlags.Instance | BindingFlags.NonPublic);
            if (feint != null)
                feint.Invoke(pc, new object[] { partner });
            ActiveSpellEffect bulls = pc.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.BULLS_STRENGTH)?.Clone(), "Test", 5);
            Assert(pc.PowerAttackValue == 2 && pc.IsFightingDefensively && FeintWindowCount(pc) == 1 && bulls != null,
                "CRE-046 control: the old party character has Power Attack 2, fights defensively, holds a feint window and has Bull's Strength");

            SetupParty(pc, PcStats("New Fighter"));

            Assert(pc.PowerAttackValue == 0 && !pc.IsFightingDefensively && !pc.RapidShotEnabled,
                "CRE-046: the new party character starts without the old one's Power Attack, Fighting Defensively and Rapid Shot");
            Assert(!pc.HasMovedThisTurn, "CRE-046: the new party character's turn state starts fresh");
            Assert(!pc.Tags.HasTag("ScenarioOverride:CRE046Party"), "CRE-046: the old party character's tag is gone");
            Assert(pc.GetComponents<LastKnownPositionTracker>().Length == 1 && pc.GetComponent<LastKnownPositionTracker>().IsEmpty,
                "CRE-046, CMB-094: the party slot keeps one position tracker, cleared of the old character's squares");
            Assert(FeintWindowCount(pc) == 0, "CRE-046: the old party character's feint window is gone");
            Assert(pc.StatusEffectManager != null && pc.StatusEffectManager.ActiveEffects.Count == 0 && pc.Stats.STR == 16,
                "CRE-046: no spell effect of the old party character remains (STR 16, no Bull's Strength)");
            Assert(pc.GetComponents<InventoryComponent>().Length == 1 && pc.InventoryComp != null
                    && pc.InventoryComp.CharacterInventory != null && pc.InventoryComp.CharacterInventory.OwnerStats == pc.Stats,
                "CRE-046: the slot keeps one InventoryComponent, re-initialised for the new character");
        }
        finally
        {
            Cleanup(pc, partner);
        }
    }

    /// <summary>
    /// CMB-179 (batch 13 step 4): a creature that took total defense (PHB p.142) and whose slot is respawned before its
    /// next turn leaves the new creature neither the state nor the dodge bonus, and the new creature makes AoOs.
    /// </summary>
    private static void TestTotalDefenseClearedOnRespawn()
    {
        CharacterController slot = NewController("CRE046_TotalDefenseSlot");
        try
        {
            Spawn(slot, Def("orc_warrior"), SlotPos);
            slot.BeginTotalDefense(TotalDefenseRules.DodgeBonus(slot.Stats));
            CharacterStats oldStats = slot.Stats;
            Assert(slot.IsInTotalDefense && oldStats.TotalDefenseACBonus == 4 && !ThreatSystem.CanMakeAoO(slot),
                "CRE-046 control: the old orc is in total defense (+4 dodge AC, no AoOs)");

            Spawn(slot, Def("orc_warrior"), SlotPos);
            Assert(!slot.IsInTotalDefense && slot.Stats.TotalDefenseACBonus == 0,
                "CRE-046, CMB-179: the respawned slot is not in total defense and has no total defense bonus");
            Assert(ThreatSystem.CanMakeAoO(slot) == slot.IsArmedAgainstUnarmedAttacks(),
                "CMB-179: the respawned creature makes AoOs again (as being armed allows, PHB p.139)");
        }
        finally
        {
            Cleanup(slot);
        }
    }

    /// <summary>
    /// Batch 13 step 14 (D7, CRE-046): an item a creature retrieved stays in its hand (CharacterController.RetrievedItem);
    /// a respawned slot holds nothing, so the new creature retrieves its own items (PHB p.141).
    /// </summary>
    private static void TestRetrievedItemClearedOnRespawn()
    {
        CharacterController slot = NewController("CRE046_RetrievedItemSlot");
        try
        {
            Spawn(slot, Def("orc_warrior"), SlotPos);
            var potion = new ItemData { Id = "slot_reuse_test_potion", Name = "Test Potion", IsPotion = true };
            slot.SetRetrievedItem(potion);
            Assert(ReferenceEquals(slot.RetrievedItem, potion), "D7 control: the old orc holds the retrieved potion");

            Spawn(slot, Def("orc_warrior"), SlotPos);
            Assert(slot.RetrievedItem == null && !slot.IsHoldingRetrievedItem(potion),
                "CRE-046, D7: the respawned slot holds no retrieved item");
        }
        finally
        {
            Cleanup(slot);
        }
    }

    /// <summary>
    /// Batch 14 step 2 (CRE-046): the AI damage memory (who hurt this creature since its previous turn started) is
    /// cleared when the slot gets a new creature; a turn start rolls it over, so it lasts until the second turn start.
    /// </summary>
    private static void TestDamageMemoryClearedOnRespawn()
    {
        CharacterController slot = NewController("CRE046_DamageMemorySlot");
        CharacterController partner = NewController("CRE046_DamageMemoryPartner");
        try
        {
            Spawn(slot, Def("orc_warrior"), SlotPos);
            Spawn(partner, Def("orc_warrior"), PartnerPos);
            slot.DamageMemory.Record(slot, partner, 5);
            Assert(slot.DamageMemory.WasDamagedBy(partner) && slot.DamageMemory.DamageFrom(partner) == 5,
                "batch 14 control: the old orc remembers 5 damage from its partner");

            Spawn(slot, Def("orc_warrior"), SlotPos);
            Assert(slot.DamageMemory.Count == 0 && !slot.DamageMemory.WasDamagedBy(partner),
                "CRE-046, batch 14 step 2: the respawned slot remembers no damage");

            slot.DamageMemory.Record(slot, partner, 3);
            slot.StartNewTurn();
            Assert(slot.DamageMemory.WasDamagedBy(partner) && slot.DamageMemory.DamageFrom(partner) == 3,
                "batch 14 step 2: the damage memory survives the creature's next turn start (roll-over)");
            slot.StartNewTurn();
            Assert(slot.DamageMemory.Count == 0, "batch 14 step 2: the damage memory is forgotten at the second turn start");
        }
        finally
        {
            Cleanup(slot);
            Cleanup(partner);
        }
    }

    /// <summary>
    /// Batch 17 step 14 (CRE-046): the creature in a reused slot has a new running number, has learned nothing about the
    /// others, and they have learned nothing about it; a party slot that gets a new character likewise.
    /// </summary>
    private static void TestCreatureMemoryAndNumberOnRespawn()
    {
        GameManager gm = GameManager.Instance;
        CharacterController slot = NewController("CRE046_MemorySlot");
        CharacterController partner = NewController("CRE046_MemoryPartner");
        CharacterController pc = NewController("CRE046_MemoryPartySlot");
        try
        {
            Spawn(slot, Def("orc_warrior"), SlotPos);
            Spawn(partner, Def("orc_warrior"), PartnerPos);
            gm.NPCs.Add(partner);
            int number = slot.EncounterEntityId;
            slot.Memory.Open(partner).NoteHit(15);
            partner.Memory.Open(slot).NoteHit(15);
            Assert(slot.Memory.Count == 1 && partner.Memory.About(slot) != null && number != partner.EncounterEntityId,
                "batch 17 step 14 control: the two orcs have learned something about each other");

            Spawn(slot, Def("orc_warrior"), SlotPos);
            Assert(slot.Memory.Count == 0, "CRE-046, batch 17 step 14: the respawned slot has learned nothing");
            Assert(slot.EncounterEntityId > number, "batch 17 step 14: the new creature has a new running number");
            Assert(partner.Memory.Count == 0 && partner.Memory.About(slot) == null, "CRE-046, batch 17 step 14: nobody remembers the old creature");

            SetupParty(pc, PcStats("Old Fighter"));
            number = pc.EncounterEntityId;
            pc.Memory.Open(partner).NoteHit(15);
            SetupParty(pc, PcStats("New Fighter"));
            Assert(pc.Memory.Count == 0 && pc.EncounterEntityId > number, "batch 17 step 14: a new character in a party slot has a new number and an empty memory");
        }
        finally
        {
            gm.NPCs.Remove(partner);
            Cleanup(slot, partner, pc);
        }
    }

    /// <summary>Batch 17 step 14 (DC12): the encounter reset empties the memory of every combatant and party member. A source check, as below.</summary>
    private static void TestCreatureMemoryClearedAtEncounterReset()
    {
        string path = System.IO.Path.Combine(Application.dataPath, "Scripts", "_Core/GameManager.cs");
        string src = System.IO.File.Exists(path) ? Tests.Combat.CombatPacingTests.StripComments(path) : "";
        string body = Tests.Combat.CombatPacingTests.MethodBody(src, "ResetCombatStateForNextEncounter") ?? "";
        Assert(body.Contains("c?.Memory.Clear()") && body.Contains("PCs[i].Memory.Clear()"),
            "batch 17 step 14: ResetCombatStateForNextEncounter empties what the combatants and the party members learned");
    }

    /// <summary>
    /// Batch 14 step 4 (CRE-046): the slot's personality is built from the new creature's definition: an orc sadist's
    /// traits (Sadistic .7, Berserker .3) are gone when the slot gets a plain orc warrior, and come back with the next
    /// orc sadist.
    /// </summary>
    private static void TestPersonalityClearedOnRespawn()
    {
        CharacterController slot = NewController("CRE046_PersonalitySlot");
        try
        {
            Spawn(slot, Def("orc_sadist"), SlotPos);
            DND35.AI.Personality.PersonalityProfile p = slot.Personality;
            Assert(p != null && Mathf.Abs(p.WeightOf("Sadistic") - 0.7f) < 1e-4f && Mathf.Abs(p.WeightOf("Berserker") - 0.3f) < 1e-4f,
                "batch 14 step 4: an orc sadist spawns with Sadistic .7 and Berserker .3");

            Spawn(slot, Def("orc_warrior"), SlotPos);
            Assert(slot.Personality == null, "CRE-046, batch 14 step 4: the slot's next creature, a plain orc warrior, has no personality");

            Spawn(slot, Def("orc_sadist"), SlotPos);
            Assert(slot.Personality != null && slot.Personality != p,
                "batch 14 step 4: the next orc sadist in the slot gets its own new personality");
        }
        finally
        {
            Cleanup(slot);
        }
    }

    /// <summary>
    /// Batch 16 step 3 (CRE-046, DR7): a creature's elevation belongs to it. A lantern archon raised to 15 ft leaves the
    /// slot's next creature on the ground (ResetForNewCreature through GameManager.ResetCharacterSlotForSpawn), and the
    /// token's badge shows the new creature (a flier at the ground, then a walker with no badge).
    /// </summary>
    private static void TestElevationClearedOnRespawn()
    {
        CharacterController slot = NewController("CRE046_ElevationSlot");
        try
        {
            Spawn(slot, Def("lantern_archon"), SlotPos);
            slot.SetElevation(15, "test");
            Assert(slot.ElevationFeet == 15 && AerialMovementRules.IsFlying(slot), "batch 16 step 3 control: the lantern archon flies at 15 ft");

            Spawn(slot, Def("lantern_archon"), SlotPos);
            Assert(slot.ElevationFeet == 0, "CRE-046, batch 16 step 3: the slot's next lantern archon starts on the ground (elevation 0)");
            TokenPicture pic = TokenPicture.Capture(slot.View);
            Assert(pic != null && pic.ElevationFeet == 0 && pic.IsFlying, "batch 16 step 3: its token picture shows a flier at 0 ft");

            slot.SetElevation(10, "test");
            Spawn(slot, Def("orc_warrior"), SlotPos);
            Assert(slot.ElevationFeet == 0 && !AerialMovementRules.IsFlying(slot), "CRE-046, batch 16 step 3: an orc warrior in the slot walks on the ground");
            slot.View?.SyncFromModel();
            Assert(slot.View == null || slot.View.ElevationBadge == null || !slot.View.ElevationBadge.IsShown,
                "batch 16 step 3: the orc's token shows no flight or elevation badge");
        }
        finally
        {
            Cleanup(slot);
        }
    }

    /// <summary>
    /// Batch 16 step 3 (DR7): a continuing party member is never slot-reused, so the encounter reset grounds it
    /// (GameManager.ResetCombatStateForNextEncounter calls SetElevation(0, ...) for each party member) and it starts the
    /// next encounter on the ground. A source check: the reset needs a whole encounter loop to run.
    /// </summary>
    private static void TestElevationClearedAtEncounterReset()
    {
        string path = System.IO.Path.Combine(Application.dataPath, "Scripts", "_Core/GameManager.cs");
        string src = System.IO.File.Exists(path) ? Tests.Combat.CombatPacingTests.StripComments(path) : "";
        string body = Tests.Combat.CombatPacingTests.MethodBody(src, "ResetCombatStateForNextEncounter") ?? "";
        Assert(body.Contains("PCs[i].SetElevation(0,"),
            "batch 16 step 3: ResetCombatStateForNextEncounter grounds every continuing party member (SetElevation(0, ...))");
    }

    /// <summary>
    /// Batch 16 step 7 (CRE-046, DMG p.20): a creature's flight state belongs to it. A gargoyle (average flier) that landed,
    /// flew this turn, owes level flight after a dive and has movement left leaves the slot's next creature with none of it
    /// (ResetForNewCreature through GameManager.ResetCharacterSlotForSpawn clears AerialFlightState).
    /// </summary>
    private static void TestFlightStateClearedOnRespawn()
    {
        CharacterController slot = NewController("CRE046_FlightSlot");
        try
        {
            Spawn(slot, Def("gargoyle"), SlotPos);
            slot.AerialFlight.Landed = true;
            slot.AerialFlight.ForwardSquaresThisTurn = 3;
            slot.AerialFlight.LevelFeetOwedBeforeClimb = 5;
            slot.AerialFlight.UnspentMoveSquares = 4;
            Spawn(slot, Def("gargoyle"), SlotPos);
            AerialFlightState f = slot.AerialFlight;
            Assert(!f.Landed && f.ForwardSquaresThisTurn == 0 && f.LevelFeetOwedBeforeClimb == 0 && f.UnspentMoveSquares == 0,
                "CRE-046, batch 16 step 7: the slot's next gargoyle has not landed, flown, dived or kept movement");
        }
        finally
        {
            Cleanup(slot);
        }
    }

    /// <summary>
    /// Batch 16 step 7 (CRE-046): a continuing party member is never slot-reused, so the encounter reset clears its flight
    /// state (GameManager.ResetCombatStateForNextEncounter calls AerialFlight.Clear() for each party member). A source
    /// check, as for the elevation: the reset needs a whole encounter loop to run.
    /// </summary>
    private static void TestFlightStateClearedAtEncounterReset()
    {
        string path = System.IO.Path.Combine(Application.dataPath, "Scripts", "_Core/GameManager.cs");
        string src = System.IO.File.Exists(path) ? Tests.Combat.CombatPacingTests.StripComments(path) : "";
        string body = Tests.Combat.CombatPacingTests.MethodBody(src, "ResetCombatStateForNextEncounter") ?? "";
        Assert(body.Contains("PCs[i].AerialFlight.Clear()"),
            "batch 16 step 7: ResetCombatStateForNextEncounter clears every continuing party member's flight state (AerialFlight.Clear())");
        var state = new AerialFlightState { Landed = true, ForwardSquaresThisTurn = 2, ForwardDiagonalsThisTurn = 1, LevelFeetOwedBeforeClimb = 10, RecoveringThisTurn = true, UnspentMoveSquares = 3 };
        state.Clear();
        Assert(!state.Landed && state.ForwardSquaresThisTurn == 0 && state.ForwardDiagonalsThisTurn == 0 && state.LevelFeetOwedBeforeClimb == 0
               && !state.RecoveringThisTurn && state.UnspentMoveSquares == 0,
            "batch 16 step 7: AerialFlightState.Clear() clears the landing, the turn's flight, the level flight owed and the movement left");
    }

    /// <summary>
    /// A creature that saved against a slot's aura is immune to that creature's aura only (MM: 24 hours against the
    /// same creature); the immunity must not carry over to the next creature in the slot.
    /// </summary>
    private static void TestAuraSaveImmunityForgottenWithSource()
    {
        MethodInfo grant = typeof(AIService).GetMethod("GrantAuraSaveImmunity", BindingFlags.Static | BindingFlags.NonPublic);
        MethodInfo has = typeof(AIService).GetMethod("HasAuraSaveImmunity", BindingFlags.Static | BindingFlags.NonPublic);
        Assert(grant != null && has != null, "CRE-046: AIService aura immunity helpers exist");
        if (grant == null || has == null)
            return;

        CharacterController target = NewController("CRE046_AuraTarget");
        CharacterController slot = NewController("CRE046_AuraSource");
        try
        {
            Spawn(target, Def("orc_warrior"), PartnerPos);
            Spawn(slot, Def("allip"), SlotPos);
            grant.Invoke(null, new object[] { target, slot, "Babble" });
            Assert((bool)has.Invoke(null, new object[] { target, slot, "Babble" }), "CRE-046 control: the target is immune to this allip's Babble");

            Spawn(slot, Def("allip"), SlotPos);
            Assert(!(bool)has.Invoke(null, new object[] { target, slot, "Babble" }),
                "CRE-046: a new allip in the same slot is a new creature, so the old immunity does not apply");
        }
        finally
        {
            Cleanup(target, slot);
        }
    }

    /// <summary>
    /// The frightful-presence twin (batch 13 step 19, D12): a creature that saved against a slot's frightful presence is
    /// immune to that creature's presence only (MM p.309: 24 hours against the same creature); a new dragon in the slot is a
    /// new creature, so the immunity is gone, and so is the one the slot's old creature held against the target's presence.
    /// The GameManager's spawn reset forgets it (ResetCharacterSlotForSpawn, FrightfulPresenceLedger.Forget).
    /// </summary>
    private static void TestFrightfulPresenceImmunityForgottenWithSource()
    {
        CharacterController target = NewController("CRE046_FearTarget");
        CharacterController slot = NewController("CRE046_FearSource");
        try
        {
            Spawn(target, Def("orc_warrior"), PartnerPos);
            Spawn(slot, Def("dragon_white_young_adult"), SlotPos);
            Assert(slot.HasFrightfulPresence, "D12 control: the young adult white dragon carries a frightful presence (MM p.69)");
            FrightfulPresenceLedger.GrantImmunity(target, slot);
            FrightfulPresenceLedger.GrantImmunity(slot, target);
            Assert(FrightfulPresenceLedger.IsImmune(target, slot) && FrightfulPresenceLedger.IsImmune(slot, target),
                "CRE-046 control: the orc is immune to this dragon's frightful presence (and the reverse is recorded)");

            Spawn(slot, Def("dragon_white_young_adult"), SlotPos);
            Assert(!FrightfulPresenceLedger.IsImmune(target, slot),
                "CRE-046: a new dragon in the same slot is a new creature, so the old frightful-presence immunity does not apply");
            Assert(!FrightfulPresenceLedger.IsImmune(slot, target),
                "CRE-046: the slot's old creature's immunity against another bearer is gone too");
        }
        finally
        {
            Cleanup(target, slot);
        }
    }
}
}
