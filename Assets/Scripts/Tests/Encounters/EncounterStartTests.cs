#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using Tests.Campaign;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Encounters
{
/// <summary>
/// An encounter without a creature the game knows does not start (ENC-005, gameplay loop step 21): nobody else is put in its
/// place, the field stays as it was, and the player is back at the encounter list, which says why. Every way into a random
/// encounter: the DMG tables' screen (with the one row that spawns nothing, level 6, d% 53-54), the callback the random
/// generator and the custom builder use, and GameManager.StartDungeonEncounterFromResult. Nor does an encounter leave its
/// stat blocks in the creature list (ENC-004), or its icon on the panel of the next. Play only (a scene GameManager, grid and canvas): the party slots hold the suite's own characters, and session and screens are put back.
/// </summary>
public static class EncounterStartTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== ENCOUNTER START TESTS (ENC-005) ==========");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Encounter start tests need Play mode with a scene GameManager and grid");
        }
        else
        {
            Random.State dice = Random.state;
            NPCDatabase.Init();
            List<NPCDefinition> known = NPCDatabase.AllNPCs.ToList();
            gm.Harness_KeepScreens(() => gm.Harness_KeepSession(() => CampaignStateTests.WithParty(gm, party =>
            {
                try
                {
                    TestFromTheList(gm);
                    TestFromCode(gm);
                }
                finally
                {
                    gm.PromptEncounterSelection(); // shuts the hub
                    ClearField(gm);
                }
            })));
            Assert(NPCDatabase.AllNPCs.SequenceEqual(known), "No encounter leaves a creature in the list (ENC-004)",
                "(" + string.Join(", ", NPCDatabase.AllNPCs.Except(known).Select(d => d.Id)) + ")");
            Random.state = dice;
        }

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
    }

    private static void Assert(bool condition, string testName, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  PASS: {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  FAIL: {testName} {detail}");
        }
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    private static List<CharacterController> Enemies(GameManager gm) => gm.NPCs.Where(n => n != null && n.gameObject.activeSelf).ToList();

    private static string Names(GameManager gm) => string.Join(", ", Enemies(gm).Select(n => n.Stats?.CharacterName));

    private static void ClearField(GameManager gm)
    {
        foreach (CharacterController n in Enemies(gm))
        {
            gm.Grid.ClearCreatureOccupancy(n);
            n.gameObject.SetActive(false);
        }
    }

    private static bool HubOpen(GameManager gm) => gm.WaitingForPreCombatInventory || (gm.PreCombatHubUI != null && gm.PreCombatHubUI.IsOpen);

    private static void CheckRefused(GameManager gm, string what)
    {
        Assert(Enemies(gm).Count == 0, what + " puts no enemy on the field", "(" + Names(gm) + ")");
        Assert(!HubOpen(gm) && gm.WaitingForEncounterSelection && gm.EncounterSelectionUI.IsOpen, what + " leads back to the encounter list",
            $"(hub {HubOpen(gm)}, waiting {gm.WaitingForEncounterSelection}, list {gm.EncounterSelectionUI.IsOpen})");
        Assert(gm.EncounterSelectionUI.Harness_SaysNothingToFight, what + ": the list says that nothing started");
    }

    // ── Tests ───────────────────────────────────────────────────────────

    private static void TestFromTheList(GameManager gm)
    {
        if (!DungeonEncounterTableManager.IsLoaded)
            DungeonEncounterTableManager.LoadTables();

        gm.PromptEncounterSelection();
        ClearField(gm);
        EncounterSelectionUI list = gm.EncounterSelectionUI;
        Assert(!list.Harness_SaysNothingToFight, "Control: a list just opened says nothing of the kind");
        list.Harness_StartFromTables(DungeonEncounterTableManager.GenerateEncounterForRoll(6, 53));
        CheckRefused(gm, "The half-dragon's row");

        // The refused row left the list open for the next choice; so does every refusal below. Opening it takes seconds.
        list.Harness_StartWith(new List<string> { "no_such_npc", "", null });
        CheckRefused(gm, "A list of unknown creatures");

        list.Harness_StartWith(new List<string> { "goblin" });
        Assert(Enemies(gm).Count == 1 && HubOpen(gm) && !list.IsOpen && !gm.WaitingForEncounterSelection, "Control: a goblin starts, and the hub opens", "(" + Names(gm) + ")");
        UnityEngine.UI.Image icon = gm.CombatUI.NPCPanels[0].IconImage;
        Assert(icon.enabled && icon.sprite != null, "Control: the goblin's panel shows its icon");

        // A refused encounter touches nothing: the goblin of the fight before still stands there.
        CharacterController goblin = Enemies(gm).FirstOrDefault();
        gm.PromptEncounterSelection();
        Assert(!list.Harness_SaysNothingToFight, "Opened anew, the list no longer says it");
        list.Harness_StartWith(new List<string>());
        Assert(goblin != null && Enemies(gm).SequenceEqual(new[] { goblin }) && gm.Grid.GetCell(goblin.GridPosition).ContainsOccupant(goblin),
            "A refused encounter leaves the field as it was", "(" + Names(gm) + ")");
        Assert(!HubOpen(gm) && list.IsOpen && list.Harness_SaysNothingToFight, "An empty list of enemies is refused too");

        ClearField(gm);
        list.Harness_StartFromTables(DungeonEncounterTableManager.GenerateEncounterForRoll(6, 15));
        Assert(Enemies(gm).Count > 0 && HubOpen(gm), "Control: another row of the same table starts", "(" + Names(gm) + ")");
        Assert(!NPCDatabase.AllNPCs.Any(d => d.Id.StartsWith("spawn_", System.StringComparison.Ordinal)), "Its creatures are on the field and not in the creature list (ENC-004)");
        Assert(!icon.enabled && icon.sprite == null, "A creature without an icon does not show the goblin's");
    }

    private static void TestFromCode(GameManager gm)
    {
        ClearField(gm);
        bool row = gm.StartDungeonEncounterFromResult(DungeonEncounterSpawner.PrepareEncounter(DungeonEncounterTableManager.GenerateEncounterForRoll(6, 53)));
        bool empty = gm.StartDungeonEncounterFromResult(new DungeonEncounterSpawner.SpawnResult());
        Assert(!row && !empty && Enemies(gm).Count == 0, "A prepared result without a creature gets a no and places nobody", $"({row}, {empty}; {Names(gm)})");

        DungeonEncounterSpawner.SpawnResult goblins = DungeonEncounterSpawner.PrepareEncounter(DungeonEncounterSpawner.BuildFromStrings("Goblins", new List<string> { "goblin", "goblin" }));
        bool started = gm.StartDungeonEncounterFromResult(goblins);
        Assert(started && Enemies(gm).Count == 2, "Control: a prepared result with two goblins starts", $"({started}; {Names(gm)})");
        gm.StartDungeonEncounterFromResult(null);
        Assert(Enemies(gm).Count == 2, "No result at all changes nothing");
        Assert(!NPCDatabase.AllNPCs.Any(d => goblins.EnemyIds.Contains(d.Id)), "The two goblins are on the field and not in the creature list");
    }
}
}
#endif
