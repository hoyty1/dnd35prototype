using System;
using System.Collections.Generic;
using System.Linq;
using DND35.AI;
using DND35.AI.Profiles;
using DND35.Magic;
using UnityEngine;
using UnityEngine.UI;
using DND35e.Identifiers;

/// <summary>
/// GameManager partial class: NPC/Enemy Setup &amp; Initialization
/// 
/// Contains all NPC spawning and configuration logic:
/// - SetupEnemyEncounter: Spawns enemies from encounter definition
/// - SetupNPCIcons: Creates visual representations for NPCs
/// - InitializeNPCFromDefinition: Configures NPC from database definition (after ResetCharacterSlotForSpawn, CRE-046)
/// - ApplyScenarioSpawnOverrides: Test-specific NPC overrides
/// - AI profile assignment
/// 
/// Extracted from main GameManager.cs to reduce file size.
/// </summary>
public partial class GameManager
{
    // ═══════════════════════════════════════════════════════════════════
    //  NPC/ENEMY SETUP &amp; INITIALIZATION
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Creates one controller of the encounter enemy pool, named NPC_Enemy_<paramref name="index"/>, on the Enemy team
    /// and not controllable, marked <see cref="CharacterController.IsEncounterPoolSlot"/>. SceneBootstrap builds the
    /// first 15 with it; <see cref="EnsureNPCPoolSize"/> adds more for a larger encounter (ENC-001). The new
    /// controller's Awake draws from UnityEngine.Random (a visual offset), so the RNG state is put back afterwards: a
    /// pool that grows mid-session does not shift the dice of a seeded fight.
    /// </summary>
    internal static CharacterController CreateNPCPoolSlot(int index)
    {
        UnityEngine.Random.State saved = UnityEngine.Random.state;
        GameObject go = new GameObject($"NPC_Enemy_{index}");
        go.AddComponent<SpriteRenderer>();
        CharacterController cc = go.AddComponent<CharacterController>();
        cc.ConfigureTeamControl(CharacterTeam.Enemy, controllable: false);
        cc.IsEncounterPoolSlot = true;
        UnityEngine.Random.state = saved;
        return cc;
    }

    /// <summary>
    /// Makes room in <see cref="NPCs"/> for <paramref name="count"/> enemies (ENC-001). First every entry that is not a
    /// pool slot leaves the list: a destroyed controller, or a creature still alive from the last fight that was never
    /// a pool slot, such as the Greater Lion's Shield lion, which only the dormant SummoningService tracks (CRE-005).
    /// Such a creature leaves the grid and the summon records and is destroyed (no summon outlasts the fight it was
    /// called in), so it is never taken over as an enemy. Then pool slots are added through
    /// <see cref="CreateNPCPoolSlot"/> until the list holds <paramref name="count"/>, so the list is exactly the pool
    /// and every enemy ID gets a slot. Before the fix a 16th and later enemy was dropped without a word. Added slots
    /// stay for the session and go through the same per-spawn reset (CRE-046) as the first 15.
    /// <c>_npcAIBehaviors</c> loses the same index as <see cref="NPCs"/> (AI-015).
    /// </summary>
    internal void EnsureNPCPoolSize(int count)
    {
        if (NPCs == null)
            NPCs = new List<CharacterController>();

        int evicted = 0;
        for (int i = NPCs.Count - 1; i >= 0; i--)
        {
            CharacterController n = NPCs[i];
            if (n != null && n.IsEncounterPoolSlot)
                continue;

            if (n != null)
            {
                EvictNonPoolNPC(n);
                evicted++;
            }
            NPCs.RemoveAt(i);
            if (i < _npcAIBehaviors.Count)
                _npcAIBehaviors.RemoveAt(i);
        }
        if (evicted > 0)
            Debug.Log($"[GameManager] Removed {evicted} creature(s) left in the NPC list that are not enemy pool slots (ENC-001, CRE-005).");

        int added = 0;
        while (NPCs.Count < count)
        {
            NPCs.Add(CreateNPCPoolSlot(NPCs.Count));
            added++;
        }
        if (added > 0)
            Debug.Log($"[GameManager] Enemy pool grown by {added} to {NPCs.Count} slots for a {count}-creature encounter (ENC-001).");
    }

    /// <summary>
    /// Takes a creature that is in <see cref="NPCs"/> but is not a pool slot out of play before an encounter is set up
    /// (<see cref="EnsureNPCPoolSize"/>): off the grid, out of both summon trackers, destroyed. The caller removes it
    /// from <see cref="NPCs"/>.
    /// </summary>
    private void EvictNonPoolNPC(CharacterController npc)
    {
        Debug.Log($"[GameManager] Removing {(npc.Stats != null ? npc.Stats.CharacterName : npc.name)} before the encounter: it is not an enemy pool slot (ENC-001).");
        npc.ReleaseLinksOnLeavingPlay("removed before the encounter"); // its grapple and feint links end now (CRE-311)
        Grid?.ClearCreatureOccupancy(npc);
        Summoning?.RemoveSummonByController(npc);
        _activeSummons.RemoveAll(s => s != null && s.Controller == npc);
        _summonedAllies.Remove(npc);
        _summonedEnemies.Remove(npc);
        DestroyRuntimeAIProfileIfUnused(npc.aiProfile, npc); // its runtime profile goes with it (AI-017)
        if (npc.gameObject != null)
            Destroy(npc.gameObject);
    }

    /// <summary>
    /// The square <paramref name="npc"/> spawns on (ENC-001), through <see cref="EncounterSpawnPlacement"/>: the
    /// preferred square when the creature's whole footprint fits there on the grid on squares no other creature holds,
    /// else the nearest such square. Whether a square is free is the grid's own rule, SquareGrid.CanPlaceCreature (dead
    /// creatures do not hold a square), the one movement and summon placement use. Every pool slot has left the grid
    /// before placement starts and a hidden party member holds no square (SetPCActiveState), so only creatures in
    /// play count. False when the footprint fits nowhere.
    /// </summary>
    private bool TryResolveSpawnSquare(CharacterController npc, Vector2Int? preferred, int formationIndex, int sizeSquares, out Vector2Int square)
    {
        int width = Grid != null ? Grid.Width : 20;
        int height = Grid != null ? Grid.Height : 20;

        bool IsFree(Vector2Int p) => Grid == null || Grid.CanPlaceCreature(p, 1, npc);

        return EncounterSpawnPlacement.TryFindSpawnSquare(preferred, formationIndex, sizeSquares, width, height, IsFree, out square);
    }

    private void SetupEnemyEncounter(List<string> enemyIds)
    {
        NPCDatabase.Init();
        ItemDatabase.Init();

        _npcAIBehaviors.Clear();
        _activeTurnUndeadTrackers.Clear();

        Sprite npcAliveFallback = LoadSprite("Sprites/npc_enemy_alive");
        Sprite npcDead = LoadSprite("Sprites/npc_enemy_dead");

        // Every enemy gets a slot (ENC-001), and every slot leaves the grid first: each is placed again below or
        // deactivated, so last fight's creatures (and an unused slot) never hold a square of this one.
        EnsureNPCPoolSize(enemyIds != null ? enemyIds.Count : 0);
        if (Grid != null)
        {
            for (int i = 0; i < NPCs.Count; i++)
                if (NPCs[i] != null)
                    Grid.ClearCreatureOccupancy(NPCs[i]);
        }

        int spawnCount = enemyIds != null ? Mathf.Min(enemyIds.Count, NPCs.Count) : 0;
        int formationIndex = 0;

        for (int i = 0; i < NPCs.Count; i++)
        {
            CharacterController npc = NPCs[i];
            if (npc == null) continue;

            if (i >= spawnCount)
            {
                npc.gameObject.SetActive(false);
                if (CombatUI != null && i < CombatUI.NPCPanels.Count && CombatUI.NPCPanels[i].Panel != null)
                    CombatUI.NPCPanels[i].Panel.SetActive(false);
                continue;
            }

            string enemyId = enemyIds[i];
            NPCDefinition sourceDef = NPCDatabase.Get(enemyId);
            NPCDefinition def = BuildEncounterDefinitionForSpawn(enemyId, sourceDef, i);
            if (def == null)
            {
                Debug.LogError($"[GameManager] Unknown enemy ID: {enemyId}");
                _npcAIBehaviors.Add(NPCAIBehavior.AggressiveMelee); // placeholder: keeps the list index-parallel to NPCs (AI-015)
                npc.gameObject.SetActive(false);
                if (CombatUI != null && i < CombatUI.NPCPanels.Count && CombatUI.NPCPanels[i].Panel != null)
                    CombatUI.NPCPanels[i].Panel.SetActive(false);
                continue;
            }

            npc.gameObject.SetActive(true);
            if (CombatUI != null && i < CombatUI.NPCPanels.Count && CombatUI.NPCPanels[i].Panel != null)
                CombatUI.NPCPanels[i].Panel.SetActive(true);

            // The square the preset, the custom layout or the harness asks for; null = the default layout.
            Vector2Int? preferred = null;
            if ((_isGrappleTestEncounter || _isFeintSneakTestEncounter) && i == 0 && PC1 != null)
            {
                // Spawn adjacent in dedicated mechanics test encounters.
                preferred = PC1.GridPosition + Vector2Int.right;
            }
            else if (_isGreaseTestEncounter && i < GreaseTestSpawnPositions.Length)
            {
                // Cluster all enemies into a tight 2x2 for 10-ft grease area and repeated grapple attempts.
                preferred = GreaseTestSpawnPositions[i];
            }
            else if (_isTurnUndeadTestEncounter && i < TurnUndeadTestSpawnPositions.Length)
            {
                // Explicit 15-undead test formation (front skeletons, mid wights, back skeletons).
                preferred = TurnUndeadTestSpawnPositions[i];
            }
            else if (_isArmorTargetingTestEncounter && i < ArmorTargetingTestSpawnPositions.Length)
            {
                // Position skeleton archers at range so armor-priority targeting is easy to observe.
                preferred = ArmorTargetingTestSpawnPositions[i];
            }
            else if (_isTigerHuntTestEncounter && i < TigerHuntTestSpawnPositions.Length)
            {
                // Place tiger with enough lane length to charge wounded prey and trigger pounce behavior.
                preferred = TigerHuntTestSpawnPositions[i];
            }
            else if (_isOgreBattleTestEncounter && i < OgreBattleTestSpawnPositions.Length)
            {
                // Spawn controllable dire tiger near the wizard with both ogres advancing from the far side.
                preferred = OgreBattleTestSpawnPositions[i];
            }
            else if (_isShieldBashTestEncounter && i < ShieldBashTestSpawnPositions.Length)
            {
                // Keep one melee enemy adjacent to each test fighter so shield-bash AC differences are obvious.
                preferred = ShieldBashTestSpawnPositions[i];
            }
            else if (_isCelestialTemplateTestEncounter && i < CelestialTemplateTestSpawnPositions.Length)
            {
                // Keep celestial allies close to the cleric and undead on the opposite side.
                preferred = CelestialTemplateTestSpawnPositions[i];
            }
            else if (_isFiendishTemplateTestEncounter && i < FiendishTemplateTestSpawnPositions.Length)
            {
                // Keep fiendish allies near the necromancer with good enemies opposite for Smite Good demonstrations.
                preferred = FiendishTemplateTestSpawnPositions[i];
            }
            else if (_isSummonMonsterTestEncounter && i < SummonMonsterTestSpawnPositions.Length)
            {
                // Keep targets spread so summon placement and command behavior can be observed.
                preferred = SummonMonsterTestSpawnPositions[i];
            }
            else if (_isProtectionFromEvilTestEncounter && i < ProtectionFromEvilTestSpawnPositions.Length)
            {
                // Place enemies so all three protection clauses are exercised quickly (charm spell, summoned contact, regular melee).
                preferred = ProtectionFromEvilTestSpawnPositions[i];
            }
            else if (_isWindDispersionTestEncounter && i < WindDispersionTestSpawnPositions.Length)
            {
                // Build a straight wind lane + one off-axis archer to validate line-of-effect and concealment interactions.
                preferred = WindDispersionTestSpawnPositions[i];
            }
            else if (_isObscuringMistRangedOnlyTestEncounter && i < ObscuringMistRangedOnlySpawnPositions.Length)
            {
                // Place six ranged attackers around the central mist zone to test concealed-target ranged AI behavior.
                preferred = ObscuringMistRangedOnlySpawnPositions[i];
            }
            else if (_isWizardSpellTestEncounter && i < WizardSpellTestSpawnPositions.Length)
            {
                // Keep the dummy in a clean line with the wizard for single-target + AoE validation.
                preferred = WizardSpellTestSpawnPositions[i];
            }
            else if (_isClericSpellTestEncounter && i < ClericSpellTestSpawnPositions.Length)
            {
                // Mirror wizard test spacing so cleric spell coverage can be compared directly.
                preferred = ClericSpellTestSpawnPositions[i];
            }
            else if (_isMirrorImageTestEncounter && i < MirrorImageTestSpawnPositions.Length)
            {
                // Cardinal ring around the central wizard (≈25 ft) keeps all archers in LOS for clone-target validation.
                preferred = MirrorImageTestSpawnPositions[i];
            }
            else if (_isCustomEncounter && _customEncounterSpawnPositions != null && i < _customEncounterSpawnPositions.Length)
            {
                // Custom encounter: use pre-computed spawn positions; a negative one (the scenario harness's
                // game-placed actors) asks for the default layout.
                Vector2Int custom = _customEncounterSpawnPositions[i];
                if (custom.x >= 0 && custom.y >= 0)
                    preferred = custom;
            }

            // Every spawn path ends here (ENC-001): the creature's whole footprint goes on the grid, on squares no
            // other creature holds; a preferred square that does not fit gives way to the nearest one that does.
            int sizeSquares = Mathf.Max(1, def.SizeCategory.GetSpaceWidthSquares());
            int creatureFormationIndex = preferred.HasValue ? -1 : formationIndex++;
            if (!TryResolveSpawnSquare(npc, preferred, creatureFormationIndex, sizeSquares, out Vector2Int pos))
            {
                Debug.LogError($"[GameManager] No room on the grid for {def.Name} ({sizeSquares}x{sizeSquares} squares); it does not spawn (ENC-001).");
                _npcAIBehaviors.Add(def.AIBehavior); // keeps the list index-parallel to NPCs (AI-015)
                npc.gameObject.SetActive(false);
                if (CombatUI != null && i < CombatUI.NPCPanels.Count && CombatUI.NPCPanels[i].Panel != null)
                    CombatUI.NPCPanels[i].Panel.SetActive(false);
                continue;
            }
            if (preferred.HasValue && preferred.Value != pos)
                Debug.Log($"[GameManager] Spawn square ({preferred.Value.x},{preferred.Value.y}) does not fit {def.Name} ({sizeSquares}x{sizeSquares}); placed at ({pos.x},{pos.y}) instead (ENC-001).");

            // Try class-specific monster token; fallback to generic NPC sprite
            string monsterType = IconLoader.DetermineMonsterType(def.Name);
            Sprite npcAlive = null;
            if (!string.IsNullOrEmpty(monsterType))
                npcAlive = IconLoader.GetToken(monsterType);
            if (npcAlive == null)
                npcAlive = npcAliveFallback;

            InitializeNPCFromDefinition(npc, def, pos, npcAlive, npcDead);

            if (npc.Stats != null && string.Equals(enemyId, "target_dummy", StringComparison.Ordinal))
            {
                // Force extremely low saves for deterministic save-or-suck / save-for-half spell validation.
                npc.Stats.Bonuses.Set("test:target_dummy", BonusTarget.AllSaves, BonusType.Untyped, -10, "target dummy");
                Debug.Log($"[SpellTest] Applied target dummy save penalty: F={npc.Stats.FortitudeSave}, R={npc.Stats.ReflexSave}, W={npc.Stats.WillSave}");
            }

            _npcAIBehaviors.Add(def.AIBehavior);

            ApplyScenarioSpawnOverrides(enemyId, npc, i);
            ApplyDisruptUndeadTestEasyHitOverrides(enemyId, npc);

            if (_isArmorTargetingTestEncounter && string.Equals(enemyId, "skeleton_archer", StringComparison.Ordinal))
            {
                ReplaceRuntimeAIProfile(npc, CreateRuntimeAIProfile<RangedAIProfile>());
                AddAIControlTag(npc, DND35.AI.Knowledge.AIControlFlagRules.ArmorPriorityTargetingTag);
                Debug.Log($"[ArmorTargetingTest] Overriding {npc.Stats.CharacterName} to Ranged profile for armor-priority targeting validation.");
            }

            if (_isShieldBashTestEncounter)
            {
                // Keep shield bash validation deterministic: basic melee pressure only, no trip/disarm/grapple maneuver selection.
                ReplaceRuntimeAIProfile(npc, CreateRuntimeAIProfile<UndeadMindlessAIProfile>());
                AddAIControlTag(npc, DND35.AI.Knowledge.AIControlFlagRules.ShieldBashTestTag);
                Debug.Log($"[ShieldBashTest] Overriding {npc.Stats.CharacterName} to simple melee-only AI profile.");
            }

            // Only apply color tint if using the generic fallback sprite
            SpriteRenderer sr = npc.GetComponent<SpriteRenderer>();
            if (sr != null && npcAlive == npcAliveFallback) sr.color = def.SpriteColor;

            if (i < CombatUI.NPCPanels.Count)
            {
                var panelUI = CombatUI.NPCPanels[i];
                if (panelUI.Panel != null)
                {
                    Image panelImg = panelUI.Panel.GetComponent<UnityEngine.UI.Image>();
                    if (panelImg != null) panelImg.color = def.PanelColor;
                }
                if (panelUI.NameText != null) panelUI.NameText.color = def.NameColor;
            }

            string templateLog = (def.AppliedTemplateIds != null && def.AppliedTemplateIds.Count > 0)
                ? $" | Templates: {string.Join(",", def.AppliedTemplateIds)}"
                : string.Empty;
            Debug.Log($"[GameManager] Spawned NPC {i}: {def.Name} (Lv {def.Level} {def.CharacterClass}) at ({pos.x},{pos.y}) — AI: {def.AIBehavior}{templateLog}");
            if (!string.IsNullOrWhiteSpace(def.AITargetPriority))
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"  {npc.Stats.CharacterName} priority target: {def.AITargetPriority}"));

            if (_isGreaseTestEncounter && npc.Stats != null)
            {
                int grappleMod = npc.GetGrappleModifier();
                string weaponLabel = "unarmed";
                if (def.EquipmentIds != null)
                {
                    for (int eqIndex = 0; eqIndex < def.EquipmentIds.Count; eqIndex++)
                    {
                        EquipmentSlotPair eq = def.EquipmentIds[eqIndex];
                        if (eq != null && eq.Slot == EquipSlot.RightHand && !string.IsNullOrWhiteSpace(eq.ItemId))
                        {
                            weaponLabel = eq.ItemId;
                            break;
                        }
                    }
                }

                CombatUI?.ShowCombatLog(CombatLogHelper.Success("✓", $"{npc.Stats.CharacterName}: Grapple {CharacterStats.FormatMod(grappleMod)}, Reflex {CharacterStats.FormatMod(npc.Stats.ReflexSave)}, Weapon {weaponLabel}"));
            }
        }

        if (_isGreaseTestEncounter)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("🧪", "Grease scenario loaded: enemies are clustered in a 2x2 square (12,5) to (13,6)."));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "   Use Grease (Armor) on Slippery Sam first, then validate Area and Object modes."));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "   Enemies are scripted to prioritize Slippery Sam for grapple pressure."));
        }

        if (_isMirrorImageTestEncounter)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "🪞 Mirror Image Test Arena enemy ring: 4 goblin archers spawned at N/E/S/W ~25 ft from center."));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "   Expected flow: cast Mirror Image, then watch each arrow pick a random figure: an image hit vanishes, a 1 in (images + 1) strikes the caster."));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "   Repeat until every image is gone; a goblin that hits the real figure attacks it directly until the caster moves."));
        }

        if (_isProtectionFromEvilTestEncounter)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "╔═══════════════════════════════════════════════════════╗"));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "║   CONTROL TESTS (Non-Evil + Evil Save Comparison)    ║"));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "╚═══════════════════════════════════════════════════════╝"));
            CombatUI?.ShowCombatLog("");
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("✓", "Neutral Bandit (TRUE NEUTRAL): NO AC bonus from ward expected."));
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("✓", "Neutral Mage (TRUE NEUTRAL): Daze allows normal save (no +2 bonus)."));
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("✓", "Evil Acolyte (NEUTRAL EVIL): Daze allows save with +2 protection bonus."));
            CombatUI?.ShowCombatLog("");
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "AC BONUS TEST:"));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "  Evil Goblin      → Player AC includes +2 deflection"));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "  Neutral Bandit   → Player AC has no protection deflection bonus"));
            CombatUI?.ShowCombatLog("");
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "SAVE BONUS TEST:"));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "  Evil Acolyte Daze   → Will save gains +2 resistance bonus"));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "  Neutral Mage Daze   → Will save remains base value (no +2)"));
            CombatUI?.ShowCombatLog("");
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "MENTAL CONTROL TEST:"));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "  Evil Enchanter Charm Person → BLOCKED completely by protection"));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "  Daze (both evil/neutral casters) → NOT blocked, only save mechanics apply"));
            CombatUI?.ShowCombatLog("");
        }

        // Legacy NPC field points to first active enemy
        NPC = null;
        for (int i = 0; i < NPCs.Count; i++)
        {
            if (NPCs[i] != null && NPCs[i].gameObject.activeSelf)
            {
                NPC = NPCs[i];
                break;
            }
        }

        // Hide legacy single-NPC panel since we're using multi-panels
        if (CombatUI.NPCNameText != null)
            CombatUI.NPCNameText.transform.parent.gameObject.SetActive(false);
    }

    private void ApplyDisruptUndeadTestEasyHitOverrides(string enemyId, CharacterController npc)
    {
        if (!_isDisruptUndeadTestEncounter || npc == null || npc.Stats == null)
            return;

        CharacterStats stats = npc.Stats;

        // Test-only override: lower all defenses so Disrupt Undead ranged touch attacks land consistently.
        stats.BaseDEX = 1;
        stats.DEX = 1;
        stats.ArmorBonus = 0;
        stats.ShieldBonus = 0;
        stats.SpellACBonus = 0;
        stats.DeflectionBonus = 0;
        stats.NaturalArmorBonus = 1;

        int loweredAC = stats.ArmorClass;
        int loweredTouchAC = SpellcastingComponent.GetTouchAC(stats);

        string enemyLabel = string.IsNullOrEmpty(stats.CharacterName) ? enemyId : stats.CharacterName;
        CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("🧪", $"Test Mode - Easy to Hit: {enemyLabel} defenses lowered (AC {loweredAC}, Touch AC {loweredTouchAC})."));
        Debug.Log($"[DisruptUndeadTest] Easy-hit override applied to {enemyLabel}: AC={loweredAC}, TouchAC={loweredTouchAC}");
    }

    private void ApplyScenarioSpawnOverrides(string enemyId, CharacterController npc, int spawnIndex)
    {
        if (npc == null)
            return;

        if (_isOgreBattleTestEncounter
            && spawnIndex == 0
            && string.Equals(enemyId, "dire_tiger", StringComparison.Ordinal))
        {
            // IMPORTANT: Keep NPCDatabase definitions scenario-agnostic.
            // Ogre Battle needs an allied/controllable tiger, so we override allegiance/control at spawn time
            // instead of baking scenario flags (IsAlly/IsControllable) into the shared NPC record.
            npc.ConfigureTeamControl(CharacterTeam.Player, controllable: true);
            AddAIControlTag(npc, "ScenarioOverride:OgreBattleAlly");
            Debug.Log("[OgreBattleTest] Applied spawn-time override for dire_tiger: Team=Player, IsControllable=true.");
        }

        if (_isCelestialTemplateTestEncounter)
        {
            if (spawnIndex == 0 || spawnIndex == 1)
            {
                npc.ConfigureTeamControl(CharacterTeam.Player, controllable: true);
                npc.Stats.CharacterAlignment = Alignment.NeutralGood;
                AddAIControlTag(npc, "ScenarioOverride:CelestialTemplateAlly");
                Debug.Log($"[CelestialTemplateTest] Ally override applied to {enemyId}: Team=Player, IsControllable=true, Alignment=NeutralGood.");
            }
            else
            {
                npc.ConfigureTeamControl(CharacterTeam.Enemy, controllable: false);
                npc.Stats.CharacterAlignment = Alignment.NeutralEvil;
                AddAIControlTag(npc, "ScenarioOverride:CelestialTemplateUndeadEnemy");
                Debug.Log($"[CelestialTemplateTest] Enemy override applied to {enemyId}: Team=Enemy, Alignment=NeutralEvil.");
            }
        }

        if (_isFiendishTemplateTestEncounter)
        {
            if (spawnIndex == 0 || spawnIndex == 1)
            {
                npc.ConfigureTeamControl(CharacterTeam.Player, controllable: true);
                npc.Stats.CharacterAlignment = Alignment.NeutralEvil;
                AddAIControlTag(npc, "ScenarioOverride:FiendishTemplateAlly");
                Debug.Log($"[FiendishTemplateTest] Ally override applied to {enemyId}: Team=Player, IsControllable=true, Alignment=NeutralEvil.");
            }
            else
            {
                npc.ConfigureTeamControl(CharacterTeam.Enemy, controllable: false);
                npc.Stats.CharacterAlignment = spawnIndex == 2 ? Alignment.LawfulGood : Alignment.NeutralGood;
                AddAIControlTag(npc, "ScenarioOverride:FiendishTemplateGoodEnemy");
                Debug.Log($"[FiendishTemplateTest] Enemy override applied to {enemyId}: Team=Enemy, Alignment={npc.Stats.CharacterAlignment}.");
            }
        }

        if (_isSummonMonsterTestEncounter)
        {
            npc.ConfigureTeamControl(CharacterTeam.Enemy, controllable: false);

            Alignment summonTestAlignment = Alignment.NeutralEvil;
            if (string.Equals(enemyId, "orc_berserker", StringComparison.Ordinal))
                summonTestAlignment = Alignment.ChaoticEvil;
            else if (string.Equals(enemyId, "goblin_warchief", StringComparison.Ordinal))
                summonTestAlignment = Alignment.LawfulEvil;
            else if (string.Equals(enemyId, "skeleton_archer", StringComparison.Ordinal))
                summonTestAlignment = Alignment.NeutralEvil;

            npc.Stats.CharacterAlignment = summonTestAlignment;
            AddAIControlTag(npc, "ScenarioOverride:SummonMonsterTestEvilEnemy");
            Debug.Log($"[SummonMonsterTest] Enemy override applied to {enemyId}: Team=Enemy, Alignment={npc.Stats.CharacterAlignment}.");
        }

        if (_isProtectionFromEvilTestEncounter)
        {
            npc.ConfigureTeamControl(CharacterTeam.Enemy, controllable: false);

            if (string.Equals(enemyId, "evil_enchanter_test", StringComparison.Ordinal))
            {
                npc.Stats.CharacterAlignment = Alignment.NeutralEvil;
                AddAIControlTag(npc, "ScenarioOverride:ProtectionFromEvilEnchanter");
                Debug.Log("[ProtectionFromEvilTest] Enchanter override applied: Team=Enemy, Alignment=NeutralEvil, Charm Person loadout active.");
            }
            else if (string.Equals(enemyId, "fiendish_wolf", StringComparison.Ordinal))
            {
                npc.Stats.CharacterAlignment = Alignment.NeutralEvil;
                AddAIControlTag(npc, "ScenarioOverride:ProtectionFromEvilSummonedFiend");

                CharacterController summonCaster = null;
                if (NPCs != null && NPCs.Count > 0)
                    summonCaster = NPCs[0];
                if (summonCaster == null)
                    summonCaster = npc;

                RegisterScenarioSummonedCreature(npc, summonCaster, durationRounds: 50, sourceSpellId: "scenario_setup_protection_from_evil_test");
                Debug.Log("[ProtectionFromEvilTest] Fiendish wolf registered as summoned creature for barrier validation.");
            }
            else if (string.Equals(enemyId, "evil_goblin_test", StringComparison.Ordinal))
            {
                npc.Stats.CharacterAlignment = Alignment.NeutralEvil;
                AddAIControlTag(npc, "ScenarioOverride:ProtectionFromEvilMeleeEnemy");
            }
            else if (string.Equals(enemyId, "neutral_bandit_test", StringComparison.Ordinal))
            {
                npc.Stats.CharacterAlignment = Alignment.TrueNeutral;
                AddAIControlTag(npc, "ScenarioOverride:ProtectionFromEvilNeutralMeleeControl");
                Debug.Log("[ProtectionFromEvilTest] Neutral bandit control applied: no deflection bonus should trigger.");
            }
            else if (string.Equals(enemyId, "neutral_mage_test", StringComparison.Ordinal))
            {
                npc.Stats.CharacterAlignment = Alignment.TrueNeutral;
                AddAIControlTag(npc, "ScenarioOverride:ProtectionFromEvilNeutralCasterControl");
                Debug.Log("[ProtectionFromEvilTest] Neutral mage control applied: Daze should not grant +2 protection save bonus.");
            }
            else if (string.Equals(enemyId, "evil_acolyte_test", StringComparison.Ordinal))
            {
                npc.Stats.CharacterAlignment = Alignment.NeutralEvil;
                AddAIControlTag(npc, "ScenarioOverride:ProtectionFromEvilEvilCasterControl");
                Debug.Log("[ProtectionFromEvilTest] Evil acolyte control applied: Daze should grant +2 protection save bonus.");
            }
            else
            {
                npc.Stats.CharacterAlignment = Alignment.NeutralEvil;
                AddAIControlTag(npc, "ScenarioOverride:ProtectionFromEvilFallbackEnemy");
            }
        }

        // The overrides above may change a cleric's alignment, which decides its spontaneous casting (PHB p.32); a cleric
        // that is now neutral keeps the conversion it had.
        ApplyNpcSpontaneousCasting(npc.Stats, npc.Stats != null ? npc.Stats.SpontaneousCasting : SpontaneousCastingType.None);
    }

    /// <summary>
    /// Sets an NPC cleric's spontaneous casting (PHB p.32), as character creation does for a PC: a good cleric converts
    /// into cure spells and an evil one into inflict spells; a cleric neutral on the good-evil axis converts as it chose,
    /// <paramref name="neutralChoice"/> (NPCDefinition.ClericSpontaneousChoice at spawn; CRE-062, CHR-070). PHB p.32 gives
    /// a neutral cleric no "no choice" state, so a neutral cleric left at None is a data error: it converts nothing and a
    /// warning is logged. Called at spawn and again after the preset overrides, which may change the alignment.
    /// </summary>
    private static void ApplyNpcSpontaneousCasting(CharacterStats stats, SpontaneousCastingType neutralChoice)
    {
        if (stats == null || !stats.IsCleric)
            return;
        SpontaneousCastingType byAlignment = SpontaneousCastingHelper.GetDefaultForAlignment(stats.CharacterAlignment);
        stats.SpontaneousCasting = byAlignment != SpontaneousCastingType.None ? byAlignment : neutralChoice;
        if (stats.SpontaneousCasting == SpontaneousCastingType.None)
            Debug.LogWarning($"[GameManager] {stats.CharacterName}: neutral cleric has no spontaneous choice (PHB p.32, CHR-070); set NPCDefinition.ClericSpontaneousChoice.");
    }

    /// <summary>
    /// Runtime AI profile instances this GameManager created for spawned creatures (<see cref="CreateRuntimeAIProfile{T}"/>:
    /// BuildRuntimeAIProfile, the preset spawn overrides and the swarm summons). It destroys a profile only when it is in
    /// this set, so a profile someone else owns (a persistent asset, or one the scenario harness assigned and tracks) is
    /// never destroyed here (AI-017).
    /// </summary>
    private readonly HashSet<DND35.AI.AIProfile> _runtimeCreatedAIProfiles = new HashSet<DND35.AI.AIProfile>();

    /// <summary>
    /// The tracked profiles of summoned creatures. A summon is its own GameObject, destroyed when it leaves, not a pool
    /// slot that a later spawn resets, so <see cref="DestroyUnusedSummonAIProfiles"/> destroys these profiles once the
    /// summons are despawned and no live creature uses them (AI-017).
    /// </summary>
    private readonly HashSet<DND35.AI.AIProfile> _runtimeSummonAIProfiles = new HashSet<DND35.AI.AIProfile>();

    /// <summary>
    /// The one way the game creates an AI profile at runtime: <see cref="DND35.AI.AIProfile.CreateRuntime{T}"/> (the
    /// instance with its type's tuning defaults) recorded as an instance this GameManager owns (AI-017).
    /// </summary>
    internal T CreateRuntimeAIProfile<T>() where T : DND35.AI.AIProfile
    {
        T profile = DND35.AI.AIProfile.CreateRuntime<T>();
        TrackRuntimeAIProfile(profile);
        return profile;
    }

    /// <summary>Records <paramref name="profile"/> as a runtime instance this GameManager owns, and returns it.</summary>
    private DND35.AI.AIProfile TrackRuntimeAIProfile(DND35.AI.AIProfile profile)
    {
        if (profile != null)
            _runtimeCreatedAIProfiles.Add(profile);
        return profile;
    }

    /// <summary>
    /// Gives <paramref name="character"/> <paramref name="profile"/> and destroys the profile it replaces when this
    /// GameManager created that one and no other character uses it (AI-017). A summon's replacement stays marked as a
    /// summon profile.
    /// </summary>
    private void ReplaceRuntimeAIProfile(CharacterController character, DND35.AI.AIProfile profile)
    {
        if (character == null)
            return;
        DND35.AI.AIProfile old = character.aiProfile;
        character.aiProfile = profile;
        if (old == null || old == profile)
            return;
        if (_runtimeSummonAIProfiles.Contains(old) && profile != null && _runtimeCreatedAIProfiles.Contains(profile))
            _runtimeSummonAIProfiles.Add(profile);
        DestroyRuntimeAIProfileIfUnused(old, character);
    }

    /// <summary>Marks a new summon's tracked profile for <see cref="DestroyUnusedSummonAIProfiles"/>.</summary>
    private void MarkSummonAIProfile(CharacterController summon)
    {
        DND35.AI.AIProfile profile = summon != null ? summon.aiProfile : null;
        if (profile != null && _runtimeCreatedAIProfiles.Contains(profile))
            _runtimeSummonAIProfiles.Add(profile);
    }

    /// <summary>
    /// Destroys <paramref name="profile"/> when this GameManager created it and no character but
    /// <paramref name="exclude"/> uses it (party, enemy slots, summons).
    /// </summary>
    private void DestroyRuntimeAIProfileIfUnused(DND35.AI.AIProfile profile, CharacterController exclude)
    {
        if (profile == null || !_runtimeCreatedAIProfiles.Contains(profile) || IsAIProfileUsedByOther(profile, exclude))
            return;
        _runtimeCreatedAIProfiles.Remove(profile);
        _runtimeSummonAIProfiles.Remove(profile);
        Destroy(profile);
    }

    private bool IsAIProfileUsedByOther(DND35.AI.AIProfile profile, CharacterController exclude)
    {
        bool Uses(CharacterController c) => c != null && c != exclude && c.aiProfile == profile;
        if (PCs != null)
            foreach (CharacterController c in PCs)
                if (Uses(c)) return true;
        if (NPCs != null)
            foreach (CharacterController c in NPCs)
                if (Uses(c)) return true;
        foreach (ActiveSummonInstance s in _activeSummons)
            if (s != null && Uses(s.Controller)) return true;
        foreach (CharacterController c in _summonedAllies)
            if (Uses(c)) return true;
        foreach (CharacterController c in _summonedEnemies)
            if (Uses(c)) return true;
        return false;
    }

    /// <summary>
    /// Destroys the tracked summon profiles that no live creature uses any more (the summon left or was despawned).
    /// Called by <see cref="ResetCombatStateForNextEncounter"/> and again right after each despawn loop that clears the
    /// summon lists (the post-combat rest, the defeat screen's new party, the scenario harness reset); it is idempotent
    /// (AI-017).
    /// </summary>
    private void DestroyUnusedSummonAIProfiles()
    {
        _runtimeSummonAIProfiles.RemoveWhere(p => p == null);
        foreach (DND35.AI.AIProfile profile in new List<DND35.AI.AIProfile>(_runtimeSummonAIProfiles))
            DestroyRuntimeAIProfileIfUnused(profile, null);
    }

    /// <summary>
    /// Adds control tag <paramref name="tag"/> to <paramref name="npc"/> (kept for the tooltip and the tag tests) and sets
    /// the AI switch it stands for (DND35.AI.Knowledge.AIControlFlagRules; batch 13 step 7): the AI reads the switch.
    /// </summary>
    internal static void AddAIControlTag(CharacterController npc, string tag)
    {
        if (npc == null || string.IsNullOrWhiteSpace(tag))
            return;
        npc.Tags.AddTag(tag);
        npc.AIControl |= DND35.AI.Knowledge.AIControlFlagRules.FromTag(tag);
    }

    /// <summary>
    /// Clears everything a character controller kept from the character it held before, so that a reused slot starts
    /// as a fresh controller (CRE-046). SceneBootstrap builds the enemy pool and the four party slots once; every
    /// encounter re-initialises the enemy slots, and character creation, the test-party presets and the scenario
    /// harness put new characters into the party slots. Before this a slot kept the previous creature's
    /// incorporeality, aura, breath weapons, feat toggles and the rest. Callers: <see cref="InitializeNPCFromDefinition"/>
    /// (encounters, test presets' enemies, the scenario harness's enemies, summons) for every spawn, and
    /// <see cref="ResetPCSlotForNewCharacter"/> for a party slot that gets a different character (SetupCreatedCharacters,
    /// the Configure*TestParty presets, Harness_SetupPartySlot). Never called between encounters for a continuing party
    /// member. Here: links other characters and services keep to the controller (feint windows, readied counterspells
    /// and last-known squares other creatures hold on it, concentration of others on spell effects it carries, a
    /// summon registration, Mirror Image, a Turn Undead tracker, the synced condition record, aura save immunities, AI
    /// spell plans and lessons, curses, emanations centred on it, melee reaction effects); then
    /// <see cref="CharacterController.ResetForNewCreature"/> clears the controller and its components, and the old
    /// AI profile is destroyed when it is a runtime instance this GameManager created and no other character shares
    /// it (AI-017).
    /// </summary>
    internal void ResetCharacterSlotForSpawn(CharacterController npc)
    {
        if (npc == null)
            return;

        // The record of hostile actions against the slot's old creature and of its attack noise (bardic Fascinate's
        // nearby combat; CRE-046).
        _lastHostileActionRound.Remove(npc);
        _lastWeaponAttackNoise.Remove(npc);
        // The melee attacks by and on the slot's old creature (PHB p.140's "actually being attacked"; combat basics step 10).
        ForgetMeleeAttacksOf(npc);

        // The slot's old creature's ward saves, as attacker and as warded creature (WardSaveLedger, D6).
        WardSaveLedger.ForgetAttacker(npc);
        if (npc.Stats != null)
            WardSaveLedger.ForgetWard(npc.Stats);

        var others = new List<CharacterController>();
        if (PCs != null) others.AddRange(PCs);
        if (NPCs != null) others.AddRange(NPCs);
        for (int i = 0; i < _activeSummons.Count; i++)
            if (_activeSummons[i] != null) others.Add(_activeSummons[i].Controller);

        StatusEffectManager slotEffects = npc.GetComponent<StatusEffectManager>();
        for (int i = 0; i < others.Count; i++)
        {
            CharacterController other = others[i];
            if (other == null || other == npc)
                continue;

            other.ForgetCreature(npc);
            // Another bard's links to the slot's old creature: inspired, fascinated, suggested, resisted today, the
            // competence ally (CHR-026).
            BardicMusicRules.ForgetCreature(other.Stats, npc);

            // A spell another creature concentrates on whose effect sits on this creature ends with it.
            ConcentrationManager conc = other.GetComponent<ConcentrationManager>();
            if (slotEffects != null && conc != null && conc.IsConcentrating && slotEffects.ActiveEffects.Contains(conc.ConcentratingOn))
                conc.EndConcentration(silent: true);
        }

        for (int i = _activeSummons.Count - 1; i >= 0; i--)
            if (_activeSummons[i] != null && _activeSummons[i].Controller == npc)
                _activeSummons.RemoveAt(i);
        _summonedAllies.Remove(npc);
        _summonedEnemies.Remove(npc);

        ClearMirrorImageForCaster(npc, "slot reused", removeStatusEffect: false, log: false);
        _activeTurnUndeadTrackers.Remove(npc);
        _conditionService?.ForgetCharacter(npc);
        AIService.ForgetAuraSaveImmunities(npc);
        FrightfulPresenceLedger.Forget(npc); // the frightful-presence twin (batch 13 step 19, D12)
#pragma warning disable CS0618 // the strategist keys its memory by GetInstanceID
        AISpellcastingStrategist.ForgetCharacter(npc.GetInstanceID());
#pragma warning restore CS0618
        CurseTracker.ClearForCharacter(npc);
        EffectService.UnregisterEmanation(npc);
        MeleeReactionService.UnregisterAllOn(npc);

        // The runtime AI profile is a per-creature ScriptableObject instance (AI-017); destroy the old creature's one
        // when this GameManager created it and no other character still uses the same instance.
        DND35.AI.AIProfile oldProfile = npc.aiProfile;

        npc.ResetForNewCreature("slot reused");

        _runtimeCreatedAIProfiles.RemoveWhere(p => p == null);
        DestroyRuntimeAIProfileIfUnused(oldProfile, npc);
    }

    /// <summary>
    /// Prepares party slot <paramref name="pc"/> for a different character: runs
    /// <see cref="ResetCharacterSlotForSpawn"/> when the slot already held one (Stats set), and does nothing for a slot
    /// that was never initialised. Call it right before <c>Init</c> wherever a party slot gets a new character
    /// (character creation, the test-party presets, the scenario harness); never for a continuing party member.
    /// </summary>
    internal void ResetPCSlotForNewCharacter(CharacterController pc)
    {
        if (pc != null && pc.Stats != null)
            ResetCharacterSlotForSpawn(pc);
    }

    /// <summary>
    /// Builds a creature from <paramref name="def"/> in <paramref name="npc"/>: first
    /// <see cref="ResetCharacterSlotForSpawn"/> (CRE-046), then stats, Init, every innate ability (each Configure* call
    /// takes the definition's value, so a missing trait is configured as none), alignment (CRE-002), team, inventory
    /// (<see cref="Inventory.EquipStartingLoadout"/>, ITM-004), spellcasting, effect and concentration managers and the
    /// AI profile.
    /// </summary>
    internal void InitializeNPCFromDefinition(CharacterController npc, NPCDefinition def,
        Vector2Int pos, Sprite alive, Sprite dead)
    {
        ResetCharacterSlotForSpawn(npc);

        int hitDice = def.ResolveTotalHitDice();
        CreatureTypeProgression creatureProgression = CreatureTypeProgressionDatabase.GetFromString(def.CreatureType);

        // Only the constructor's fallback. BAB and base saves are set below by CreatureTypeProgressionDatabase.ApplyToStats:
        // racial Hit Dice by the creature type's progressions (or the entry's overrides) plus the real class levels by
        // the class tables, summed by the same CharacterStats formulas a PC uses (MM p.290, PHB p.59; CRE-004).
        int resolvedBab = def.BaseAttackBonusOverride
            ?? ProgressionCalculator.CalculateRacialBAB(def.BABOverride ?? creatureProgression.BAB, def.ResolveRacialHitDice());
        // The definition total is final (MM total, CON and feats included, plus template and class-level HP); without
        // one, the pooled average of the type's die plus CON per Hit Die. The constructor's own CON term is replaced
        // below (CHR-001), and the feat hit points the total counts are left out of MaxHP (CRE-041).
        int creatureMaxHp = ClassProgression.CreatureMaxHitPoints(def.BaseHitDieHP, creatureProgression.HitDie, hitDice, def.CON);
        int computedBaseHitDieHp = creatureMaxHp;

        CharacterStats stats = new CharacterStats(
            name: def.Name,
            level: def.Level,
            characterClass: def.CharacterClass,
            str: def.STR, dex: def.DEX, con: def.CON,
            wis: def.WIS, intelligence: def.INT, cha: def.CHA,
            bab: resolvedBab,
            armorBonus: 0,
            shieldBonus: 0,
            damageDice: 0,
            damageCount: 1,
            bonusDamage: 0,
            baseSpeed: def.BaseSpeed,
            atkRange: 1,
            baseHitDieHP: computedBaseHitDieHp
        );

        // MaxHP is the creature total; the constructor added CON per Level on top of it, so set it back (CHR-001).
        stats.AdjustMaxHP(creatureMaxHp - stats.MaxHP);
        stats.CurrentHP = stats.MaxHP;

        stats.SetNaturalAttacks(def.NaturalAttacks);
        // The MM entry's fly speed and maneuverability (MM p.312; batch 16 step 2, GRID-027); BaseSpeed is its land speed.
        stats.FlySpeedFeet = Mathf.Max(0, def.FlySpeedFeet);
        stats.FlyManeuverability = def.FlySpeedFeet > 0 ? def.FlyManeuverability : FlyManeuverability.None;

        stats.HitDice = hitDice;
        CreatureTypeProgressionDatabase.ApplyToStats(stats, def);

        foreach (string tag in def.CreatureTags)
            stats.CreatureTags.Add(tag);

        // Each entry is a bare name or the stat-block form "Name (param)": "Weapon Focus (bite)" gives Weapon Focus with the
        // bite, "Skill Focus (Hide)" Skill Focus in Hide, a second "Toughness" a second +3 (combat basics step 4, CHR-008).
        foreach (string featName in def.Feats)
            stats.AddFeat(featName);
        // A ranger's combat style and favored enemies: the definition's, or the DMG p.122 sample ranger's (CHR-020).
        RangerRules.ApplyNpcChoices(stats, def);
        // An NPC bard's Perform ranks (the class-skill maximum, as the DMG's NPC bard), which bardic music needs (CHR-026).
        BardicMusicRules.ApplyNpcChoices(stats);
        if (!string.IsNullOrEmpty(def.WeaponFocusChoice))
            stats.WeaponFocusChoice = def.WeaponFocusChoice;

        // The definition total already counts Toughness (MM totals do), so MaxHP leaves it out and TotalMaxHP, which
        // adds feat hit points, equals the total (CRE-041).
        ClassProgression.ExcludeCountedFeatHitPoints(stats, def.BaseHitDieHP);
        FeatManager.ApplyPassiveFeats(stats);
        stats.SourceNpcDefinitionId = def.Id;
        stats.BaseCreatureId = string.IsNullOrEmpty(def.BaseCreatureId) ? def.Id : def.BaseCreatureId; // the gaze rule's own kind (batch 16 step 12)
        stats.ChallengeRating = def.ChallengeRating;
        stats.CompanionOfNpc = def.CompanionOfNpc; // an NPC's companion: no XP of its own (batch 15 step 8, DC8)
        stats.CreatureType = string.IsNullOrEmpty(def.CreatureType) ? "Humanoid" : def.CreatureType;
        // The racial traits of an NPC of a PC race or an MM subrace, without re-applying its ability adjustments,
        // size or speed (CRE-038, CHR-019).
        RacialTraitRules.AttachNpcRace(stats, def);
        // The entry's skill ranks, its MM racial skill bonuses (typed, in Bonuses) and its conditional bonuses (off the
        // total); the race's own bonuses, size, feats and armor are added at each check (CHR-067, combat basics step 10b).
        NpcSkillRules.ApplyFromDefinition(stats, def);
        // The MM entry's alignment (after any template, which may set it), so smite, aligned weapons, Protection from
        // Evil and the alignment spells see the creature (CRE-002). A summon or a test preset may override it after.
        stats.CharacterAlignment = def.CharacterAlignment;
        // Weapon and armor proficiency from the creature type and the MM entry; real class levels add the class
        // tables in CharacterStats (CHR-072).
        CreatureProficiency.ApplyFromDefinition(stats, def);
        stats.MaterialComposition = def.MaterialComposition;
        stats.SetBaseSizeCategory(def.SizeCategory);
        stats.IsTallCreature = def.IsTallCreature;
        stats.IsQuadruped = def.IsQuadruped;
        stats.NaturalArmorBonus = def.NaturalArmorBonus;
        stats.HasTripAttack = def.HasTripAttack;
        stats.TripAttackCheckBonus = def.TripAttackCheckBonus;
        stats.TripTriggerAttackName = def.TripTriggerAttackName;
        stats.IsExceptionallyStable = def.IsExceptionallyStable;
        stats.Beheading = def.Beheading;
        stats.HasImprovedGrab = def.HasImprovedGrab;
        stats.ImprovedGrabTriggerAttackName = def.ImprovedGrabTriggerAttackName;
        stats.ImprovedGrabMaxTargetSize = def.ImprovedGrabMaxTargetSize;
        stats.HasPounce = def.HasPounce;
        stats.HasRake = def.HasRake;
        stats.HasScent = def.HasScent;
        stats.SetRakeAttack(def.RakeAttack);

        // Ensure size-derived natural reach is respected for creatures larger than Medium.
        if (stats.AttackRange < stats.NaturalReachSquares)
            stats.AttackRange = stats.NaturalReachSquares;

        // Apply innate mitigation profile from enemy definition
        if (def.DamageReductionAmount > 0)
            stats.AddDamageReduction(def.DamageReductionAmount, def.DamageReductionBypass, def.DamageReductionRangedOnly);

        if (def.DamageResistances != null)
        {
            foreach (var res in def.DamageResistances)
            {
                if (res != null && res.Amount > 0)
                    stats.AddDamageResistance(res.Type, res.Amount);
            }
        }

        if (def.DamageImmunities != null)
        {
            foreach (var imm in def.DamageImmunities)
                stats.AddDamageImmunity(imm);
        }

        if (def.Immunities != null)
            stats.Immunities.MergeFrom(def.Immunities);

        stats.ApplyMindlessTrait(def.IsMindless);
        stats.IsSingleActionsOnly = def.IsSingleActionsOnly;
        stats.IsSwarm = def.IsSwarm || (def.SwarmTraits != null && def.SwarmTraits.IsSwarm);
        stats.SwarmTraits = def.SwarmTraits != null
            ? new SwarmTraits
            {
                IsSwarm = def.SwarmTraits.IsSwarm,
                SwarmDamageDice = def.SwarmTraits.SwarmDamageDice,
                DistractionDC = def.SwarmTraits.DistractionDC,
                HasPoison = def.SwarmTraits.HasPoison,
                HasDisease = def.SwarmTraits.HasDisease,
                HasWounding = def.SwarmTraits.HasWounding,
                SwarmDamageType = def.SwarmTraits.SwarmDamageType,
                PoisonId = def.SwarmTraits.PoisonId,
                PoisonDcModifier = def.SwarmTraits.PoisonDcModifier,
                DiseaseType = def.SwarmTraits.DiseaseType,
                DiseaseDcModifier = def.SwarmTraits.DiseaseDcModifier
            }
            : new SwarmTraits();

        if (stats.IsSwarm)
            stats.SwarmTraits.IsSwarm = true;

        stats.CanMakeAttacksOfOpportunity = def.CanMakeAttacksOfOpportunity;

        stats.SpellResistance = Mathf.Max(0, def.SpellResistance);

        bool hasCelestialTemplate = false;
        bool hasFiendishTemplate = false;
        if (def.AppliedTemplateIds != null)
        {
            for (int i = 0; i < def.AppliedTemplateIds.Count; i++)
            {
                string templateId = def.AppliedTemplateIds[i];
                if (string.IsNullOrWhiteSpace(templateId))
                    continue;

                if (string.Equals(templateId, "celestial", StringComparison.OrdinalIgnoreCase))
                    hasCelestialTemplate = true;
                else if (string.Equals(templateId, "fiendish", StringComparison.OrdinalIgnoreCase))
                    hasFiendishTemplate = true;
            }
        }

        stats.IsCelestialTemplate = hasCelestialTemplate;
        stats.IsFiendishTemplate = hasFiendishTemplate;
        stats.HasTemplateSmiteEvil = def.GainsSmiteEvil;
        stats.HasTemplateSmiteGood = def.GainsSmiteGood;
        stats.TemplateSmiteUsed = false;

        if (def.SpecialAbilities != null)
        {
            for (int i = 0; i < def.SpecialAbilities.Count; i++)
                stats.AddSpecialAbility(def.SpecialAbilities[i]);
        }

        npc.Init(stats, pos, alive, dead);
        npc.SetAcidSprayUsedThisRound(false);
        npc.SetCleaveUsedThisRound(false);
        npc.ConfigureRegeneration(def.RegenerationAmount, def.RegenerationSuppressedBy);

        // Monster special abilities (Tiers 1-3). Each call takes the definition's value, so a trait the definition
        // lacks is set to none (null, false or 0) on a reused pool slot as well (CRE-046).
        npc.ConfigureIncorporeal(def.IsIncorporeal);
        npc.ConfigureBreathModes(def.BreathModes);
        npc.ConfigureFrightfulPresence(def.FrightfulPresence);
        npc.ConfigureEngulf(def.Engulf);
        npc.ConfigureRangedSpecialAttack(def.RangedSpecialAttack);
        npc.ConfigureBloodDrain(def.BloodDrain);
        npc.ConfigureTerrainManipulation(def.TerrainManipulation);
        npc.ConfigureStench(def.Stench); // StenchRules (batch 16 step 14, CRE-031)
        // The entry's spell-like abilities with full uses (MM p.315; batch 16 step 15, DR1: a spawn is a new creature).
        // Init granted the race's (RacialTraitRules.GrantSpellLikeAbilities).
        SpellLikeAbilityRules.GrantAll(stats, def.SpellLikeAbilities, SpellLikeAbility.SourceCreature);
        npc.ConfigureAuraAbility(def.AuraAbility);

        CharacterTeam npcTeam = def.IsAlly ? CharacterTeam.Player : CharacterTeam.Enemy;
        npc.ConfigureTeamControl(npcTeam, def.IsControllable);

        InventoryComponent inv = npc.InventoryComp;
        if (inv == null) inv = npc.gameObject.AddComponent<InventoryComponent>();
        inv.Init(stats);

        // Parse CR for material variant selection
        int npcCR = 0;
        if (!string.IsNullOrWhiteSpace(def.ChallengeRating))
        {
            string crStr = def.ChallengeRating.Trim();
            if (crStr.Contains("/"))
                npcCR = 0; // Fractional CR (e.g., "1/2") → treat as CR 0
            else
                int.TryParse(crStr, out npcCR);
        }

        // Starting gear (ITM-004): MainHand and OffHand entries are the right and left hand; a weapon listed under
        // Ranged is held by a creature whose AI runs the ranged routine and carried in the pack by any other.
        var startingGear = new List<KeyValuePair<ItemData, EquipSlot>>();
        foreach (var eq in def.EquipmentIds)
        {
            ItemData item = null;

            // D&D 3.5e: NPCs at higher CRs may have masterwork or special material equipment.
            // Only attempt upgrade for standard equipment (not already a material variant).
            if (npcCR >= 1 && eq.ItemId != null && !eq.ItemId.StartsWith("mw_") && !eq.ItemId.StartsWith("adamantine_")
                && !eq.ItemId.StartsWith("mithral_") && !eq.ItemId.StartsWith("cold_iron_") && !eq.ItemId.StartsWith("silver_"))
            {
                ItemData baseItem = ItemDatabase.Get(eq.ItemId);
                if (baseItem != null && baseItem.IsWeapon)
                    item = ItemMaterialFactory.GetRandomMaterialWeapon(eq.ItemId, npcCR);
                else if (baseItem != null && (baseItem.IsArmor || baseItem.IsShield))
                    item = ItemMaterialFactory.GetRandomMaterialArmor(eq.ItemId, npcCR);
            }

            // Fall back to standard item
            if (item == null)
                item = ItemDatabase.CloneItem(eq.ItemId);

            if (item != null)
                startingGear.Add(new KeyValuePair<ItemData, EquipSlot>(item, eq.Slot));
            else
                Debug.LogWarning($"[GameManager] Item not found: {eq.ItemId} for {def.Name}");
        }
        // The AI profile is built here so the held weapon follows the same test the AI uses to pick its routine
        // (AIService.RoutesToRangedTurn); it is assigned to the creature further down, as before.
        DND35.AI.AIProfile runtimeProfile = BuildRuntimeAIProfile(def, stats);
        bool wieldsRangedWeapon = AIService.RoutesToRangedTurn(def.AIBehavior, runtimeProfile);
        inv.CharacterInventory.EquipStartingLoadout(startingGear, wieldsRangedWeapon);

        foreach (string itemId in def.BackpackItemIds)
        {
            ItemData item = ItemDatabase.CloneItem(itemId);
            if (item == null)
                continue;
            // A charged item in an NPC's gear has its charges rolled as for a random magic item (DMG p.110: d% / 2,
            // at least 1, DMG p.214; batch 15 step 16), on the clone only, in both charge fields (ITM-034).
            if (item.IsWand)
            {
                int charges = WandChargeRules.RollNpcGearCharges(item);
                Debug.Log($"[GameManager] {def.Name}: {item.Name} has {charges} of {WandChargeRules.FullCharges} charges (NPC gear, DMG p.110, p.214)");
            }
            inv.CharacterInventory.AddItem(item);
        }

        GrantDefaultAmmunition(inv.CharacterInventory, def.Name);

        inv.CharacterInventory.RecalculateStats();

        // --- Innate spellcasting (a true dragon casts as a sorcerer of its age's caster level, MM p.68-69) ---
        // The definition carries the class and caster level (CRE-016). The class entry exists only so the shared
        // spellcasting system gives the creature that class's spells per day; it is a caster level, not class levels: no
        // BAB, saves, Hit Dice (CRE-004) or character level (CharacterStats.Level stays the Hit Dice; CRE-016).
        if (!string.IsNullOrEmpty(def.InnateSpellcastingClass) && def.InnateCasterLevel > 0)
        {
            stats.ClassLevels.Add(new ClassLevelEntry(def.InnateSpellcastingClass, def.InnateCasterLevel));
            stats.InnateSpellcastingClass = def.InnateSpellcastingClass;
            stats.EnsureMulticlassDataInitialized();

            Debug.Log($"[GameManager] {def.Name}: casts as a {def.InnateSpellcastingClass} of caster level {def.InnateCasterLevel} ({def.KnownSpellIds?.Count ?? 0} spells known)");
        }

        // A cleric's domains and spontaneous casting, as character creation sets them for a PC (PHB p.32): the domains
        // give the domain slots and the passive domain effects (caster-level bonuses), the War domain its weapon feats
        // through the same grant a PC gets (PHB p.189), and a good cleric converts prepared spells into cure spells, an
        // evil one into inflict spells, and a neutral one as its definition chose (ClericSpontaneousChoice; CRE-062, CHR-070).
        if (def.ClericDomains != null && def.ClericDomains.Count > 0)
        {
            stats.ChosenDomains = new List<string>(def.ClericDomains);
            if (stats.ChosenDomains.Contains("War"))
                GrantWarDomainFeats(stats);
            foreach (string domain in stats.ChosenDomains)
            {
                if (!ClericDomainMatchesAlignment(domain, stats.CharacterAlignment))
                    Debug.LogWarning($"[GameManager] {def.Name} ({def.Id}) has the {domain} domain, which a {stats.CharacterAlignment} cleric cannot take (PHB p.32, CHR-078).");
            }
        }
        ApplyNpcSpontaneousCasting(stats, def.ClericSpontaneousChoice);

        // The component kit every caster carries, as a PC gets it (batch 11 step 17, decision D3; SpellComponentKit): a
        // pouch, and the divine focus of a cleric, adept, paladin, druid or ranger. No priced components: an NPC has those
        // only from its gear wealth or as treasure, so it starts with no component gold (ITM-029). The inventory and the
        // stats are new for every spawn, so a reused slot keeps none of the last creature's kit (CRE-046).
        stats.ComponentGold = 0;
        if (SpellComponentKit.Give(stats, inv.CharacterInventory) > 0)
            inv.CharacterInventory.RecalculateStats();

        // The same test that picked a Caster creature's profile above (DefinitionGivesSpells, AI-004, AI-038), so the two
        // cannot drift apart; the innate class entry is in place now, so IsSpellcaster covers innate casting.
        // Since batch 16 step 16 the profile test also counts spell-like abilities (DefinitionGivesSpells); a
        // SpellcastingComponent comes only from a spell list (DefinitionGivesSpellList): an SLA is cast without one (F3).
        bool shouldInitSpellcasting = stats.IsSpellcaster && DefinitionGivesSpellList(def, stats);

        if (!shouldInitSpellcasting && NpcClassGrantsSpells(stats))
            Debug.LogWarning($"[GameManager] {def.Name} ({def.Id}) has a spellcasting class level that grants spells but its definition lists none, so it spawns without spellcasting (CRE-062, ENC-021).");

        if (shouldInitSpellcasting)
        {
            SpellcastingComponent spellComp = npc.Spellcasting
                ?? npc.gameObject.AddComponent<SpellcastingComponent>();
            spellComp.KnownSpells.Clear();
            spellComp.SelectedSpellIds = def.KnownSpellIds != null && def.KnownSpellIds.Count > 0
                ? new List<string>(def.KnownSpellIds)
                : null;
            spellComp.PreparedSpellSlotIds = def.PreparedSpellSlotIds != null && def.PreparedSpellSlotIds.Count > 0
                ? new List<string>(def.PreparedSpellSlotIds)
                : null;
            // Entries win over the legacy ids, which are read by id (batch 15 step 6, SPL-015); an NPC fills the slots its
            // list leaves by preference (FillRule.FillByPreference), a PC leaves them open.
            spellComp.PreparedEntries = def.PreparedSpellEntries != null && def.PreparedSpellEntries.Count > 0
                ? def.PreparedSpellEntries.Where(e => e != null).Select(e => e.Clone()).ToList()
                : null;
            spellComp.PreparationFillRule = FillRule.FillByPreference;
            spellComp.Init(stats);

            Debug.Log($"[GameManager] Initialized NPC spellcasting for {def.Name}: {spellComp.GetSlotSummary()}");
        }

        // Initialize StatusEffectManager for NPC duration tracking
        var statusMgr = npc.StatusEffectManager;
        if (statusMgr == null)
            statusMgr = npc.gameObject.AddComponent<StatusEffectManager>();
        statusMgr.Init(stats);

        // Initialize ConcentrationManager for NPC concentration tracking
        var concMgr = npc.Concentration;
        if (concMgr == null)
            concMgr = npc.gameObject.AddComponent<ConcentrationManager>();
        concMgr.Init(stats, npc);

        npc.aiProfile = runtimeProfile; // tracked by CreateRuntimeAIProfile (AI-017)
        npc.EnemyUseCoupDeGraceOverride = def.UseCoupDeGrace;
        npc.PriorityTargetName = string.IsNullOrWhiteSpace(def.AITargetPriority) ? null : def.AITargetPriority;
        // The definition's control tags ("AI:MagicMissileOnly", ...) become the creature's AI switches (batch 13 step 7).
        npc.AIControl = DND35.AI.Knowledge.AIControlFlagRules.FromTags(stats.CreatureTags);
        // The definition's weighted traits (batch 14 step 4): validated against the creature's cognition tier and
        // alignment and its spells (HasCastableSpellForPersonality: the test that gave it spellcasting above, shared with
        // the scenario harness), warned once per definition through Debug.LogWarning; null when the definition has none
        // or none survives (the creature plays as its Role alone).
        npc.Personality = DND35.AI.Personality.PersonalityFactory.Create(def.AIPersonality, stats, def.Id,
            hasCastableSpell: HasCastableSpellForPersonality(def, npc));

        Debug.Log($"[GameManager] {def.Name}: HP {stats.MaxHP} AC {stats.ArmorClass} " +
                  $"Atk {CharacterStats.FormatMod(stats.AttackBonus)} Speed {stats.MoveRange}sq " +
                  $"Type={stats.CreatureType} HD={stats.HitDice} RacialHD={stats.RacialHitDice} BABProg={stats.CreatureBABProgression} BAB={CharacterStats.FormatMod(stats.BaseAttackBonus)} " +
                  $"Saves(F/R/W)={stats.ClassFortSave}/{stats.ClassRefSave}/{stats.ClassWillSave}");
    }

    /// <summary>
    /// False when <paramref name="domain"/> is an alignment domain (Chaos, Evil, Good, Law) that does not match
    /// <paramref name="alignment"/>: a cleric may take one only if his alignment matches it (PHB p.32). Used to warn at
    /// spawn about a definition that breaks this (CHR-078).
    /// </summary>
    internal static bool ClericDomainMatchesAlignment(string domain, Alignment alignment)
    {
        if (string.Equals(domain, "Good", StringComparison.OrdinalIgnoreCase)) return AlignmentHelper.IsGood(alignment);
        if (string.Equals(domain, "Evil", StringComparison.OrdinalIgnoreCase)) return AlignmentHelper.IsEvil(alignment);
        if (string.Equals(domain, "Law", StringComparison.OrdinalIgnoreCase)) return AlignmentHelper.IsLawful(alignment);
        if (string.Equals(domain, "Chaos", StringComparison.OrdinalIgnoreCase)) return AlignmentHelper.IsChaotic(alignment);
        return true;
    }

    /// <summary>
    /// True when the creature has a class level that gives it spells per day: any level of a full caster class
    /// (wizard, cleric, druid, sorcerer, bard; PHB chapter 3) or of the adept NPC class (DMG p.107); or paladin or
    /// ranger level 6 or higher with Wisdom 11 or more (a base 1st-level spell from 6th level, PHB p.44 and p.48), or
    /// level 4 or 5 with a Wisdom bonus (spells at those levels come only from bonus spells). A class spell needs Wisdom
    /// 10 + spell level (PHB p.44, p.48). Used only to warn at spawn about a definition without spell lists (CRE-062).
    /// </summary>
    internal static bool NpcClassGrantsSpells(CharacterStats stats)
    {
        if (stats == null)
            return false;
        foreach (string full in new[] { "Wizard", "Cleric", "Druid", "Sorcerer", "Bard", "Adept" })
        {
            if (stats.GetClassLevel(full) > 0)
                return true;
        }
        int partial = Math.Max(stats.GetClassLevel("Paladin"), stats.GetClassLevel("Ranger"));
        if (partial >= 6 && stats.WIS >= 11)
            return true;
        return partial >= 4 && stats.WISMod >= 1;
    }

    /// <summary>
    /// Whether the creature this definition spawns has something to cast: its spell list
    /// (<see cref="DefinitionGivesSpellList"/>) or a spell-like ability the AI casts (an entry whose spell is in the game
    /// and has a modelled combat effect, AiSpellLikeCandidates.DefinitionHasCombatAbility; batch 16 step 16, DC5). Picks a
    /// Caster creature's profile (<see cref="BuildRuntimeAIProfile"/>, AI-004): a Caster archetype with such an ability
    /// gets SpellcasterAIProfile, one with none keeps the Brute fallback (batch 13's rule, AI-038). The personality's
    /// spells check reads it too (<see cref="HasCastableSpellForPersonality"/>).
    /// </summary>
    internal static bool DefinitionGivesSpells(NPCDefinition def, CharacterStats stats)
        => DefinitionGivesSpellList(def, stats) || AiSpellLikeCandidates.DefinitionHasCombatAbility(def);

    /// <summary>
    /// Whether the creature this definition spawns has spells: a spell list (known spells or prepared slots) and a way
    /// to cast them, a spellcasting class level or the innate spellcasting a true dragon has (it can be read before the
    /// innate class entry is added). A class level that grants spells with no spell list gives none (the spawn warns,
    /// CRE-062, ENC-021), so it does not count. The spawn gives the creature its SpellcastingComponent by it, with the
    /// caster test; the profile test (<see cref="DefinitionGivesSpells"/>) is it or a spell-like ability.
    /// </summary>
    internal static bool DefinitionGivesSpellList(NPCDefinition def, CharacterStats stats)
    {
        if (def == null)
            return false;
        bool hasList = (def.KnownSpellIds != null && def.KnownSpellIds.Count > 0)
            || (def.PreparedSpellSlotIds != null && def.PreparedSpellSlotIds.Count > 0)
            || (def.PreparedSpellEntries != null && def.PreparedSpellEntries.Count > 0); // batch 15 step 6
        if (!hasList)
            return false;
        bool innate = !string.IsNullOrEmpty(def.InnateSpellcastingClass) && def.InnateCasterLevel > 0;
        return innate || (stats != null && stats.IsSpellcaster);
    }

    /// <summary>
    /// The spells check of a personality (batch 14 step 4, design choice C1): whether <paramref name="c"/> has a castable
    /// spell, so a Caster or Healer trait warns when it has none. A creature spawned from <paramref name="def"/> gives the
    /// spawn's own test (the caster test and <see cref="DefinitionGivesSpells"/>, which decided whether it got
    /// spellcasting), not the component, since a reused slot keeps an earlier creature's SpellcastingComponent. With no
    /// definition (a party character) it is the caster test and a SpellcastingComponent with a known or prepared spell.
    /// One test for the spawn and the scenario harness.
    /// </summary>
    internal static bool HasCastableSpellForPersonality(NPCDefinition def, CharacterController c)
    {
        CharacterStats stats = c != null ? c.Stats : null;
        if (stats == null)
            return false;
        // A definition's spell list with a casting class, or a spell-like ability the AI casts (batch 16 step 16).
        if (def != null)
            return (stats.IsSpellcaster && DefinitionGivesSpellList(def, stats)) || AiSpellLikeCandidates.DefinitionHasCombatAbility(def);
        // No definition (a Stats-built actor: a party member, a scenario fixture): its granted abilities, the runtime twin
        // of the definition's test (batch 16 step 16 review), so both branches count a spell-like ability alike.
        if (AiSpellLikeCandidates.HasUsableCombatAbility(c))
            return true;
        if (!stats.IsSpellcaster)
            return false;
        SpellcastingComponent spells = c.Spellcasting;
        return spells != null && (spells.KnownSpells.Count > 0 || spells.PreparedSpells.Count > 0);
    }

    /// <summary>
    /// The runtime AI profile of a spawned creature (<see cref="RuntimeAIProfileTypeFor"/>), created through
    /// <see cref="CreateRuntimeAIProfile{T}"/>'s tracking (AI-017); null for an archetype of None.
    /// </summary>
    internal DND35.AI.AIProfile BuildRuntimeAIProfile(NPCDefinition def, CharacterStats stats)
    {
        Type type = RuntimeAIProfileTypeFor(def, stats);
        return type != null ? TrackRuntimeAIProfile(DND35.AI.AIProfile.CreateRuntime(type)) : null;
    }

    /// <summary>
    /// The AI profile type of a spawned creature, by its definition's archetype (an Animal-type definition without one is
    /// an Animal). Batch 13 step 8 (AI-004; owner question Q4's default, 2026-10-29, a design default the owner may
    /// overrule): Brute gets the plain <see cref="BruteAIProfile"/>; Caster gets <see cref="SpellcasterAIProfile"/>
    /// only when the creature has spells or a combat spell-like ability (<see cref="DefinitionGivesSpells"/>; batch 16 step 16), else BruteAIProfile, chosen because a
    /// casting profile without spells then held at its casting distance and never fought (AI-038, fixed by batch 15 step
    /// 2: AiRangeRules now reports its reach on a melee routine); the Brute fallback stays as the batch 13 Q4 default. Only
    /// None gives no profile.
    /// </summary>
    internal static Type RuntimeAIProfileTypeFor(NPCDefinition def, CharacterStats stats)
    {
        if (def == null)
            return null;

        NPCAIProfileArchetype archetype = def.AIProfileArchetype;

        // Legacy fallback for old definitions that don't explicitly set an archetype.
        if (archetype == NPCAIProfileArchetype.None
            && string.Equals(def.CreatureType, "Animal", StringComparison.OrdinalIgnoreCase))
        {
            archetype = NPCAIProfileArchetype.Animal;
        }

        switch (archetype)
        {
            case NPCAIProfileArchetype.Animal: return typeof(AnimalAIProfile);
            case NPCAIProfileArchetype.Humanoid: return typeof(HumanoidAIProfile);
            case NPCAIProfileArchetype.Berserk: return typeof(BerserkAIProfile);
            case NPCAIProfileArchetype.Grappler: return typeof(GrapplerAIProfile);
            case NPCAIProfileArchetype.Ranged: return typeof(RangedAIProfile);
            case NPCAIProfileArchetype.Healer: return typeof(HealerAIProfile);
            case NPCAIProfileArchetype.Spellcaster: return typeof(SpellcasterAIProfile);
            case NPCAIProfileArchetype.Evoker: return typeof(EvokerAIProfile);
            case NPCAIProfileArchetype.Abjurer: return typeof(AbjurerAIProfile);
            case NPCAIProfileArchetype.Necromancer: return typeof(NecromancerAIProfile);
            case NPCAIProfileArchetype.UndeadMindless: return typeof(UndeadMindlessAIProfile);
            case NPCAIProfileArchetype.Swarm: return typeof(SwarmAI);
            case NPCAIProfileArchetype.IndiscriminateSwarm: return typeof(IndiscriminateSwarmAI);
            case NPCAIProfileArchetype.Dragon: return typeof(DragonAIProfile);
            case NPCAIProfileArchetype.Undead:
            case NPCAIProfileArchetype.UndeadTactical: return typeof(UndeadTacticalAIProfile);
            case NPCAIProfileArchetype.UndeadBrute: return typeof(UndeadBruteAIProfile);
            case NPCAIProfileArchetype.UndeadIncorporeal: return typeof(UndeadIncorporealAIProfile);
            case NPCAIProfileArchetype.Vampire: return typeof(VampireAIProfile);
            case NPCAIProfileArchetype.Lich: return typeof(LichAIProfile);
            case NPCAIProfileArchetype.Brute: return typeof(BruteAIProfile);
            case NPCAIProfileArchetype.Caster:
                return DefinitionGivesSpells(def, stats) ? typeof(SpellcasterAIProfile) : typeof(BruteAIProfile);
            default:
                return null;
        }
    }


    /// <summary>
    /// Every attack spends its ammunition for PCs and NPCs alike since batch 12 step 14 (PHB p.113; CMB-019), and most
    /// creature entries list a bow, crossbow or sling without ammunition. A creature whose starting gear has a projectile
    /// weapon and no ammunition for it carries one stack of it from the item database (20 arrows, 20 bolts, 10 sling
    /// bullets). Delegated RAW reading 2026-10-28 (docs/systems/RULES_COVERAGE.md 4.1):
    /// the MM lists weapons but no ammunition counts, and a monster that carries a bow is read as carrying its normal
    /// load of arrows. A creature whose entry lists ammunition keeps exactly that.
    /// </summary>
    private static void GrantDefaultAmmunition(Inventory inventory, string creatureName)
    {
        if (inventory == null)
            return;

        var seen = new HashSet<AmmunitionType>();
        var carried = new List<ItemData> { inventory.RightHandSlot, inventory.LeftHandSlot };
        if (inventory.GeneralSlots != null)
            carried.AddRange(inventory.GeneralSlots);
        foreach (ItemData item in carried)
        {
            if (item == null || !item.IsProjectileWeapon || !seen.Add(item.RequiresAmmoType))
                continue;
            if (inventory.GetTotalAmmoCount(item.RequiresAmmoType) > 0)
                continue;

            ItemID? ammoId = DefaultAmmunitionId(item.RequiresAmmoType);
            ItemData ammo = ammoId.HasValue ? ItemDatabase.CloneItem(ammoId.Value) : null;
            if (ammo == null)
                continue;
            inventory.AddItem(ammo);
            Debug.Log($"[NPCSetup] {creatureName}: no {item.RequiresAmmoType} ammunition listed for {item.Name}; carries {ammo.Name} (delegated RAW reading 2026-10-28, CMB-019).");
        }
    }

    private static ItemID? DefaultAmmunitionId(AmmunitionType type)
    {
        switch (type)
        {
            case AmmunitionType.Arrow: return ItemID.AmmoArrow;
            case AmmunitionType.Bolt: return ItemID.AmmoBolt;
            case AmmunitionType.SlingBullet: return ItemID.AmmoSlingBullet;
            default: return null;
        }
    }
}
