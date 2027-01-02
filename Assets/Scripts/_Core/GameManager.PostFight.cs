using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DND35e.Treasure;

// The way from a won fight to the next one, as a list of stages (gameplay loop step 5): what happens is here, who answers
// is an IPostFightDecider. The gathering and the transfer of loot are in GameManager.LootCollection.cs.
public partial class GameManager
{
    /// <summary>The party members of the current or last fight, taken at its start (StartCombat).</summary>
    private readonly List<CharacterController> _fightersThisCombat = new List<CharacterController>();

    /// <summary>What each fighter had with him when the fight began, and whose it is (<see cref="ReturnOwnGear"/>).</summary>
    private readonly Dictionary<ItemData, CharacterController> _gearAtStart = new Dictionary<ItemData, CharacterController>();

    /// <summary>What a won fight hands to <see cref="RunPostFight"/>: who fought it, and whether the full rest follows.</summary>
    private PostFightContext NewPostFightContext() => new PostFightContext
    {
        Fighters = new List<CharacterController>(_fightersThisCombat),
        FullRest = Mode == SessionMode.Skirmish || Campaign.NextDay.Fought + 1 >= Campaign.NextDay.Fights.Count // this one is not counted yet
    };

    /// <summary>
    /// The stages after a won fight, in order: spoils, the gate and the aftermath, loot, XP, level-ups, the rest (or without
    /// one only the way off the field, <see cref="PostFightContext.FullRest"/>), the reset and what comes next. Each question
    /// goes to <paramref name="decider"/>, whose answer runs the next stage, at once or later. The stages from the gate on may
    /// touch creatures, the spoils stage may not: a scenario job takes its last snapshot between the two. A lost fight never
    /// gets here (HandleCombatDefeatDetected); in a campaign a won one can still end in a defeat, when nobody of the party comes
    /// back from it (PassMinute, step 31).
    /// </summary>
    private void RunPostFight(PostFightContext ctx, IPostFightDecider decider)
    {
        CloseInventoryIfOpen(); // the player's window, left open during the last attack; it touches no creature
        RollSpoils(ctx);
        bool aftermath = false;
        AskPostFight(decider, "aftermath", answer => decider.AskAftermath(this, ctx, run => { aftermath = run; answer(); }), () =>
        {
            void Loot() => AskPostFight(decider, "loot", answer => decider.ChooseLoot(this, ctx, answer), () => RunPostFightExperience(ctx, decider));
            if (aftermath)
                RunAftermath(ctx);
            if (aftermath && Mode == SessionMode.Campaign)
                PassMinute(decider.Aftermath, Loot);
            else
                Loot();
        });
    }

    private void RunPostFightExperience(PostFightContext ctx, IPostFightDecider decider)
    {
        WaitingForLootCollection = false;
        PartyStash?.Unlock();
        Debug.Log($"[LootFlow] Loot collection complete, {ctx.LootedCount} items looted | stashLocked={PartyStash != null && PartyStash.IsLocked} | phase={CurrentPhase} | subPhase={CurrentSubPhase}");

        AwardExperience(ctx);
        if (ctx.Experience == null)
            FinishPostFight(ctx, decider);
        else
            AskPostFight(decider, "XP", answer => decider.ShowExperience(this, ctx, answer), () => RunPostFightLevelUps(ctx, decider));
    }

    private void RunPostFightLevelUps(PostFightContext ctx, IPostFightDecider decider)
    {
        Debug.Log("[LootFlow] XP shown, checking for level-ups");
        ctx.LevelledUp.AddRange(ctx.Experience.CharacterLeveledUp.Where(kvp => kvp.Value && kvp.Key != null && kvp.Key.Stats != null).Select(kvp => kvp.Key));
        Debug.Log($"[LevelUp] Total characters who leveled up: {ctx.LevelledUp.Count} {string.Join(", ", ctx.LevelledUp.Select(c => c.Stats.CharacterName))}");

        if (ctx.LevelledUp.Count == 0)
            FinishPostFight(ctx, decider);
        else
            AskPostFight(decider, "level-ups", answer => decider.RunLevelUps(this, ctx, answer), () => FinishPostFight(ctx, decider));
    }

    private void FinishPostFight(PostFightContext ctx, IPostFightDecider decider)
    {
        void End()
        {
            EndPostFight();
            decider.OnFinished(this, ctx);
        }

        TakeFallenOffField(); // after the XP stage
        if (!ctx.FullRest)
        {
            Debug.Log("[LootFlow] Continuing without a rest");
            LeaveFieldWithoutRest();
            End();
            return;
        }

        Debug.Log("[LootFlow] Continuing to rest");
        List<CampaignMember> fallen = PutFallenBack();
        RestorePartyAfterCombat();
        ctx.LevelledUp.Clear(); // theirs are done
        ctx.LevelledUp.AddRange(WelcomeBack(fallen));
        if (ctx.LevelledUp.Count == 0)
            End();
        else
            AskPostFight(decider, "level-ups", answer => decider.RunLevelUps(this, ctx, answer), End);
    }

    /// <summary>
    /// Asks one question and goes on with <paramref name="next"/> when it is answered. A second answer to the same question
    /// is ignored, so that no stage runs twice; a synchronous decider that has not answered is an error, because the game
    /// would stand still.
    /// </summary>
    private static void AskPostFight(IPostFightDecider decider, string stage, Action<Action> question, Action next)
    {
        bool answered = false;
        question(() =>
        {
            if (answered)
            {
                Debug.LogWarning($"[LootFlow] A second answer to the {stage} stage is ignored.");
                return;
            }
            answered = true;
            next();
        });
        if (!answered && decider.IsSynchronous)
            Debug.LogError($"[LootFlow] {decider.GetType().Name} did not answer the {stage} stage.");
    }

    /// <summary>
    /// The spoils, in this order of dice: the treasure roll, then the appraisal. The coins go into the purse at once, the
    /// treasure's items and the gear of the defeated into <see cref="PostFightContext.Loot"/>. From here on the game waits
    /// for the loot to be collected.
    /// </summary>
    private void RollSpoils(PostFightContext ctx)
    {
        // Generate random treasure based on encounter level (D&D 3.5e Treasure Generation).
        ctx.Treasure = GeneratePostCombatTreasure();
        bool hasTreasure = ctx.Treasure != null && !ctx.Treasure.IsEmpty;
        if (hasTreasure)
        {
            Debug.Log($"[LootFlow] Treasure generated: {ctx.Treasure.TotalGPValue:N0} gp total");
            string coinSummary = GetTreasureCoinSummary();
            int itemCount = ctx.Treasure.Gems.Count + ctx.Treasure.ArtObjects.Count +
                            ctx.Treasure.MundaneItems.Count + ctx.Treasure.MagicItems.Count;
            CombatUI?.ShowCombatLog(CombatLogHelper.Special("💎", $"Treasure found! {coinSummary}" +
                (itemCount > 0 ? $" + {itemCount} item(s) worth {ctx.Treasure.TotalGPValue:N0} gp" : "")));
        }
        else
        {
            Debug.Log("[LootFlow] No random treasure generated; there is equipment only.");
        }

        if (ctx.Treasure != null && ctx.Treasure.CoinsGPValue > 0)
        {
            ctx.CoinsGp = ctx.Treasure.CoinsGPValue;
            int previousGold = PartyGold;
            AddGold(ctx.CoinsGp);
            Debug.Log($"[LootFlow] Treasure coins auto-collected: {ctx.CoinsGp} gp added to party gold ({previousGold} → {PartyGold})");
            CombatUI?.ShowCombatLog(CombatLogHelper.Special("🪙", $"{ctx.CoinsGp} gp in coins collected automatically. Party gold: {PartyGold} gp"));
        }

        if (hasTreasure)
            AppraiseTreasure(ctx);

        EnsurePartyStashInitialized();
        PartyStash?.Unlock();

        // Gather equipment loot from defeated enemies and ground, then the converted treasure items (gems, art, mundane, magic).
        ctx.Loot = GatherPostCombatLootEntries();
        if (ctx.Converted != null && ctx.Converted.Items.Count > 0)
        {
            GatherTreasureItemLootEntries(ctx.Converted.Items, ctx.Loot);
            Debug.Log($"[LootFlow] Added {ctx.Converted.Items.Count} treasure items to loot grid");
        }

        Debug.Log($"[LootFlow] Gather complete | stacks={ctx.Loot.Count} | totalItems={CountTotalItems(ctx.Loot)} | " +
                  $"hasTreasure={hasTreasure} | treasureItems={(ctx.Converted != null ? ctx.Converted.Items.Count : 0)}");
        WaitingForLootCollection = true;
    }

    /// <summary>
    /// The party members who can appraise: it takes a minute of full-round actions (PHB p.67), so nobody who is dead, dying, stable,
    /// unconscious or helpless (ITM-559).
    /// </summary>
    internal List<CharacterController> Appraisers()
        => PCs != null ? PCs.Where(pc => pc != null && pc.Stats != null && !CombatEndRules.IsOutOfFight(pc) && !pc.IsHelplessLikeConditionState()).ToList() : new List<CharacterController>();

    /// <summary>Turns the treasure's gems, art and items into ItemData; the best appraiser of the party checks the gems and art.</summary>
    private void AppraiseTreasure(PostFightContext ctx)
    {
        ctx.Converted = TreasureItemConverter.ConvertAll(ctx.Treasure, Appraisers());

        if (ctx.Converted.AppraiseLog.Count > 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🔍",
                $"{ctx.Converted.BestAppraiserName} examines the treasure (Appraise +{ctx.Converted.BestAppraiseModifier})..."));

            // Count successful vs failed appraisals
            int gemsAndArt = ctx.Treasure.Gems.Count + ctx.Treasure.ArtObjects.Count;
            int successCount = 0;
            int failCount = 0;
            foreach (string logEntry in ctx.Converted.AppraiseLog)
            {
                if (logEntry.Contains("SUCCESS")) successCount++;
                else if (logEntry.Contains("FAILED")) failCount++;
            }
            if (gemsAndArt > 0)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("🔍",
                    $"Appraised {gemsAndArt} item(s): {successCount} accurate, {failCount} uncertain."));
            }
        }

        Debug.Log($"[LootFlow] Treasure conversion complete | convertedItems={ctx.Converted.Items.Count} | " +
                  $"appraiser={ctx.Converted.BestAppraiserName} (+{ctx.Converted.BestAppraiseModifier})");
    }

    /// <summary>
    /// What happens to the party between the last blow and the looting (gameplay loop step 28), before the minute after the fight in a
    /// campaign (<see cref="PassMinute"/>, step 31): the hours the fight crossed are worked off (step 29), the party leaves the spells
    /// that lie on the field, whoever stayed behind is back, the states of the fight end, the links to the creatures of this fight are
    /// cut, crossbows are loaded and the party's own gear is picked up. The enemies stay as they are, but for a grapple or a feint they shared.
    /// </summary>
    private void RunAftermath(PostFightContext ctx)
    {
        ctx.AftermathRan = true;
        Campaign.Clock.ReportFightTime(); // the hours and the dawn that fell inside the fight; its rounds the fight has ticked itself
        ClearFieldEffects(); // a web or a cloud must not work on the party any longer
        RejoinParty();
        List<CharacterController> party = PCs.Where(IsMemberOnField).ToList();
        BardicMusicRules.EndAllPerformances(party); // the songs, and what lingers of them in the party (PHB p.29)
        foreach (CharacterController member in party)
            FightAftermath.EndFightStates(this, member);
        CutLinks(party);
        ReturnOwnGear(ctx);
        foreach (CharacterController member in party)
            FightAftermath.LoadCrossbows(member);
        UpdateAllStatsUI();
    }

    /// <summary>
    /// Nothing on <paramref name="party"/> points any more at a creature that is no member of it or is dead: neither who commands
    /// a dominated member, nor the source of a condition or of a spell record, nor whose count a duration ticks at. The
    /// enemies' controllers are used again for the next fight, and a goblin in the old vampire's place must not command the
    /// hero (R13).
    /// </summary>
    private void CutLinks(List<CharacterController> party)
    {
        bool Stays(CharacterController c) => PCs.Contains(c) && !c.IsDead;
        foreach (CharacterController member in party)
        {
            CommandUndeadEffectData link = member.ActiveCommandUndeadEffect;
            if (link != null && (link.Caster == null || !Stays(link.Caster)))
                member.LoseController();
            _conditionService?.CutSources(member, Stays);
            member.CutSpellRecordSources(Stays);
        }
        foreach (CharacterController other in GetAllCharacters())
        {
            if (!PCs.Contains(other))
                TurnDurations.Reanchor(party, other, null);
        }
    }

    /// <summary>Notes what the fighters have with them, worn, held and packed, as the fight begins (StartCombat).</summary>
    private void NoteGearAtStart()
    {
        _gearAtStart.Clear();
        foreach (CharacterController fighter in _fightersThisCombat)
        {
            Inventory inventory = GetCharacterInventory(fighter);
            if (inventory == null)
                continue;
            foreach (ItemData item in FightAftermath.ItemsOf(inventory))
                _gearAtStart[item] = fighter;
        }
    }

    /// <summary>
    /// The party's own gear among the loot, thrown, dropped or disarmed in the fight, on the ground or in a fallen foe's hand,
    /// goes back into its owner's pack without a question, or into the stash (R23). What else the party leaves is gone
    /// (<see cref="ClearGroundItems"/>).
    /// </summary>
    private void ReturnOwnGear(PostFightContext ctx)
    {
        for (int i = ctx.Loot.Count - 1; i >= 0; i--)
        {
            List<LootCollectionUI.LootItemInstance> instances = ctx.Loot[i].RemainingInstances;
            for (int j = instances.Count - 1; j >= 0; j--)
            {
                ItemData item = instances[j].Item;
                if (item == null || !_gearAtStart.TryGetValue(item, out CharacterController owner) || !RemoveItemFromLootSource(instances[j]))
                    continue;
                instances.RemoveAt(j);
                Inventory pack = GetCharacterInventory(owner);
                if (pack != null && pack.AddItem(item))
                    CombatUI?.ShowCombatLog(CombatLogHelper.Info("🎒", $"{PartyLog.Who(owner)} picks up {item.Name} again."));
                else
                    PartyStash.AddItem(item);
            }
            if (instances.Count == 0)
                ctx.Loot.RemoveAt(i);
        }
    }

    /// <summary>Moves one item of <see cref="PostFightContext.Loot"/> from where it is into the party's stash; false when it cannot be taken.</summary>
    internal bool TakeLoot(PostFightContext ctx, LootCollectionUI.LootItemInstance instance)
    {
        bool taken = false;
        TryTransferLootItemInstanceToStash(instance, success => taken = success);
        if (taken)
            ctx.LootedCount++;
        return taken;
    }

    /// <summary>
    /// Credits the fight's XP to the ones who fought it (ExperienceCalculator, DMG p.37-38). It looks at the enemies once
    /// more first: one that died since the victory counts too. No award without fighters or without a defeated enemy. In a campaign the
    /// share of a fighter who is dead now is held for his return (R6; DMG p.41): the division is the same.
    /// </summary>
    private void AwardExperience(PostFightContext ctx)
    {
        Debug.Log("[LootFlow] Starting XP flow");
        RegisterCombatLoopCompletion(ctx.LootedCount);

        CaptureDefeatedEnemiesSnapshotForXP("PostLoot.XPFlow");

        List<CharacterController> fighters = ctx.Fighters.Where(c => c != null && c.Stats != null).ToList();
        List<CharacterController> defeatedEnemies = GetDefeatedEnemiesForXP();
        Debug.Log($"[XP] Preparing post-combat XP flow | party={fighters.Count} | defeatedTracked={defeatedEnemies.Count}");

        if (fighters.Count == 0 || defeatedEnemies.Count == 0)
        {
            Debug.Log("[XP] Skipping XP UI because party or defeated-enemy list is empty.");
            return;
        }

        Dictionary<CharacterController, Fallen> fallen = Campaign.Dead().Where(m => fighters.Contains(m.Controller)).ToDictionary(m => m.Controller, m => m.Fallen);
        ctx.Experience = ExperienceCalculator.Instance.CalculateXPForCombat(fighters, defeatedEnemies, fallen.Keys);
        foreach (KeyValuePair<CharacterController, Fallen> dead in fallen)
            dead.Value.HeldXp = ctx.Experience.CharacterXPAward[dead.Key];
        Debug.Log($"[LootFlow] XP calculated for {ctx.Experience.CharacterXPAward.Count} characters");
    }
}
