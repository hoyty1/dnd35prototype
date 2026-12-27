using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// The player's answers after a won fight: the loot window, the XP window, the level-up windows, then the encounter list
/// (gameplay loop step 5). A window that cannot be built is skipped, so that the game goes on.
/// </summary>
public sealed class UiPostFightDecider : IPostFightDecider
{
    public static readonly UiPostFightDecider Instance = new UiPostFightDecider();

    private UiPostFightDecider() { }

    public bool IsSynchronous => false;

    public void AskAftermath(GameManager gm, PostFightContext ctx, Action<bool> run) => run(true);

    // ── Loot ────────────────────────────────────────────────────────────

    public void ChooseLoot(GameManager gm, PostFightContext ctx, Action done)
    {
        EnsureLootWindow(gm);
        if (gm.LootCollectionUI == null)
        {
            Debug.LogError("[LootFlow] LootCollectionUI is null after initialization attempt. Cannot open loot window.");
            SkipLootWindow(gm, done);
            return;
        }

        int totalItems = GameManager.CountTotalItems(ctx.Loot);
        bool hasTreasure = ctx.Treasure != null && !ctx.Treasure.IsEmpty;
        if (hasTreasure && totalItems > 0)
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Special("💰", $"Treasure & loot available: {totalItems} item(s). Collect loot before continuing."));
        else if (totalItems > 0)
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Special("💰", $"Loot available: {totalItems} item(s). Collect loot before continuing."));
        else if (hasTreasure)
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Special("💎", "Coins collected! No other treasure or loot. Close window to continue."));
        else
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "📭 No loot found. Review results and close loot window to continue."));

        Debug.Log($"[LootFlow] Opening unified loot window | waitingForLootCollection={gm.WaitingForLootCollection} | hasTreasure={hasTreasure} | totalItems={totalItems}");
        // The dice, the gold, the log lines and WaitingForLootCollection stay at rules time; only the window opens after a
        // group's playback has shown the fight's end (grouped AI turns step 9, S4; at once when nothing is queued).
        LootCollectionUI window = gm.LootCollectionUI;
        CombatPresentation.WhenDrained(() =>
        {
            if (window == null)
                return;
            window.Open(
                ctx.Loot,
                ctx.Treasure,
                onLootSingle: (instance, answer) => answer(gm.TakeLoot(ctx, instance)),
                onClosed: lootedCount =>
                {
                    Debug.Log($"[LootFlow] Unified loot window closed | lootedCount={lootedCount}");
                    if (lootedCount > 0)
                        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"📦 {lootedCount} item(s) looted to party stash. Stash unlocked."));
                    else
                        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "📦 Loot window closed. Party stash unlocked."));
                    done();
                },
                onExitLoop: gm.ExitCombatLoopToMenu);
            if (!window.IsOpen)
                SkipLootWindow(gm, done); // it could not be built, and has logged why
        });
    }

    private static void SkipLootWindow(GameManager gm, Action done)
    {
        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Loot window unavailable. Stash unlocked."));
        done();
    }

    private static void EnsureLootWindow(GameManager gm)
    {
        if (gm.LootCollectionUI != null)
        {
            Debug.Log($"[LootFlow] LootCollectionUI already assigned on GameManager | object='{gm.LootCollectionUI.gameObject.name}'");
            return;
        }

        gm.LootCollectionUI = Object.FindObjectOfType<LootCollectionUI>();
        if (gm.LootCollectionUI != null)
        {
            Debug.Log($"[LootFlow] Found existing LootCollectionUI in scene | object='{gm.LootCollectionUI.gameObject.name}'");
            return;
        }

        Canvas canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[LootFlow] Unable to initialize LootCollectionUI because no Canvas was found.");
            return;
        }

        gm.LootCollectionUI = canvas.gameObject.AddComponent<LootCollectionUI>();
        Debug.Log($"[LootFlow] Created LootCollectionUI on Canvas '{canvas.name}'");
    }

    // ── XP ──────────────────────────────────────────────────────────────

    public void ShowExperience(GameManager gm, PostFightContext ctx, Action done)
    {
        CombatEndXPUI window = FindOrCreateXPWindow();
        if (window == null)
        {
            Debug.LogWarning("[XP UI] Unable to create/find XP display. Continuing without XP panel.");
            done();
            return;
        }

        window.ShowXPAwards(ctx.Experience, done);
    }

    private static CombatEndXPUI FindOrCreateXPWindow()
    {
        CombatEndXPUI xpUi = Object.FindObjectOfType<CombatEndXPUI>();
        if (xpUi != null)
        {
            Debug.Log($"[GameManager][XP UI] Using existing active CombatEndXPUI on '{xpUi.gameObject.name}' (parent={xpUi.transform.parent?.name})");
            return xpUi;
        }

        Debug.Log("[GameManager][XP UI] No active CombatEndXPUI found. Creating or recovering one.");

        Canvas canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[GameManager][XP UI] No Canvas found!");
            return null;
        }

        Debug.Log($"[GameManager][XP UI] Canvas found: {canvas.name}, active={canvas.gameObject.activeInHierarchy}, enabled={canvas.enabled}, renderMode={canvas.renderMode}, sortingOrder={canvas.sortingOrder}");

        xpUi = canvas.GetComponentInChildren<CombatEndXPUI>(true);
        if (xpUi != null)
        {
            Debug.Log($"[GameManager][XP UI] Recovered existing inactive CombatEndXPUI on '{xpUi.gameObject.name}'");
            return xpUi;
        }

        xpUi = CreateFullScreen<CombatEndXPUI>("CombatEndXPUI", canvas);
        Debug.Log($"[GameManager][XP UI] CombatEndXPUI created and parented to {canvas.name}");
        return xpUi;
    }

    // ── Level-ups ───────────────────────────────────────────────────────

    public void RunLevelUps(GameManager gm, PostFightContext ctx, Action done) => ShowLevelUps(ctx.LevelledUp, done);

    /// <summary>
    /// The level-up windows for each of <paramref name="characters"/> in turn, then <paramref name="done"/>. Character
    /// creation uses it too (GameManager.ProcessCreationLevelUpsThenPromptEncounterSelection).
    /// </summary>
    public static void ShowLevelUps(List<CharacterController> characters, Action done) => ShowLevelUp(characters, 0, done);

    private static void ShowLevelUp(List<CharacterController> characters, int index, Action done)
    {
        if (index >= characters.Count)
        {
            Debug.Log("[LevelUp] All level-ups processed");
            done?.Invoke();
            return;
        }

        CharacterController character = characters[index];
        string charName = character != null && character.Stats != null && !string.IsNullOrWhiteSpace(character.Stats.CharacterName)
            ? character.Stats.CharacterName
            : "Unknown";

        Debug.Log($"[LevelUp] Showing level-up UI for {charName} ({index + 1}/{characters.Count})");

        LevelUpUI window = FindOrCreateLevelUpWindow();
        if (window == null)
        {
            Debug.LogError("[LevelUp] Failed to find/create LevelUpUI!");
            done?.Invoke();
            return;
        }

        window.ShowForCharacter(character, () =>
        {
            Debug.Log($"[LevelUp] Level-up complete for {charName}");
            ShowLevelUp(characters, index + 1, done);
        });
    }

    private static LevelUpUI FindOrCreateLevelUpWindow()
    {
        Debug.Log("[LevelUp] Finding or creating LevelUpUI");

        LevelUpUI levelUpUI = Object.FindObjectOfType<LevelUpUI>();
        if (levelUpUI != null)
        {
            Debug.Log("[LevelUp] Using existing LevelUpUI");
            return levelUpUI;
        }

        Debug.Log("[LevelUp] LevelUpUI not found, creating new one");
        Canvas canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[LevelUp] No Canvas found!");
            return null;
        }

        levelUpUI = CreateFullScreen<LevelUpUI>("LevelUpUI", canvas);
        Debug.Log("[LevelUp] LevelUpUI created");
        return levelUpUI;
    }

    /// <summary>A new object over the whole of <paramref name="canvas"/>, in front of everything on it, with one window component.</summary>
    private static T CreateFullScreen<T>(string name, Canvas canvas) where T : Component
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsLastSibling();

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        return go.AddComponent<T>();
    }

    // ── What comes next ─────────────────────────────────────────────────

    public void OnFinished(GameManager gm, PostFightContext ctx) => gm.PromptEncounterSelection();
}
