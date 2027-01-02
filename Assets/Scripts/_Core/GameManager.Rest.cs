using UnityEngine;

// The way off the battlefield after a won fight, in three groups of named parts (gameplay loop steps 8 and 26):
// EndBattlefield is no rest and stays; MakePartyFresh is the full rest, which the rules of the day take over piece by piece
// (docs/designs/gameplay_loop.md, steps 27 to 57): in a campaign it follows only the last fight of a day, in place of the day off
// (step 33). ReadyForNextFight comes last. The order of the groups, of the parts and of the lines in them is behaviour.
public partial class GameManager
{
    /// <summary>Where the party stands at the start of a fight, by place in the party.</summary>
    private static readonly Vector2Int[] PartyStartSquares =
    {
        new Vector2Int(3, 6),
        new Vector2Int(3, 9),
        new Vector2Int(3, 12),
        new Vector2Int(3, 15)
    };

    /// <summary>
    /// The full rest after a fight (CORE-015): the field is cleared, every member on it loses all effects, conditions and
    /// curses, has all hit points, slots and daily uses again and stands on his start square. The scenario harness starts each
    /// job of a session from here (Harness_RestorePartyAfterCombat), so this stays the full restore for good.
    /// </summary>
    public void RestorePartyAfterCombat()
    {
        EnsurePartyStashInitialized();

        EndBattlefield();
        MakePartyFresh(readyEach: true);
        if (PCs == null || PCs.Count == 0)
            return;

        if (Mode == SessionMode.Campaign)
        {
            CombatUI?.SetTurnIndicator("The fight day is over.");
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("💖", "The fight day is over. Until the day off has its own rules a full rest stands in for it: everybody has all hit points, spells and uses again, every effect is over, and the dead live."));
        }
        else
        {
            CombatUI?.SetTurnIndicator("Party Rested and Restored!");
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("✅", "Party Rested and Restored!"));
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("💖", "HP and abilities fully recovered."));
            CombatUI?.ShowCombatLog(CombatLogHelper.Buff("⚔", "Ready for next encounter."));
        }

        UpdateAllStatsUI();
    }

    /// <summary>
    /// The way to the next fight when the party does not rest (<see cref="PostFightContext.FullRest"/> false): the field is
    /// cleared and everybody stands on his start square with a fresh turn; hit points, slots, uses, effects and conditions
    /// stay as the fight left them. So it is between two fights of a campaign's day.
    /// </summary>
    private void LeaveFieldWithoutRest()
    {
        EndBattlefield();
        if (PCs == null || PCs.Count == 0)
            return;
        ReadyForNextFight();
        UpdateAllStatsUI();
    }

    // ── The three groups ────────────────────────────────────────────────

    /// <summary>
    /// What ends with the battlefield, rest or no rest: spells and items that lie on the field, the summons, the party's
    /// squares, a started action and the poisons. Wounds, spells on a creature, conditions and spent uses stay.
    /// </summary>
    private void EndBattlefield()
    {
        ClearFieldEffects();
        ClearGroundItems();
        DismissSummons();

        if (PCs == null)
            return;

        ReleasePartySquares();
        foreach (CharacterController pc in PCs)
        {
            if (!IsMemberOnField(pc))
                continue;
            DropStartedAction(pc);
            ClearPoisons(pc);
        }
    }

    /// <summary>
    /// The full restore of every member on the field; without a party nobody rests. Later steps of the gameplay loop replace it
    /// by the rules of the day; the skirmish and the scenario harness keep it. With <paramref name="readyEach"/> each member
    /// is also made ready for the next fight, right after his own restore and before the next one's: the order that the whole
    /// rest has always had, and that a rest inside a scenario's fight shows in its trace. Without it
    /// <see cref="ReadyForNextFight"/> follows for the whole party.
    /// </summary>
    private void MakePartyFresh(bool readyEach = false)
    {
        ClearFightRecords();

        if (PCs == null || PCs.Count == 0)
            return;

        for (int i = 0; i < PCs.Count; i++)
        {
            CharacterController pc = PCs[i];
            if (!IsMemberOnField(pc))
                continue;
            EndEffects(pc);
            RenewSpellSlots(pc);
            EndSpellRecords(pc);
            LiftCurses(pc);
            RenewDailyUses(pc);
            EndItemSpells(pc);
            RestoreHitPoints(pc);
            pc.RenewAbilityScoreZeroEffects(); // last: the parts above end every condition and set the hit point state
            if (readyEach)
                PlaceForNextFight(pc, i);
        }

        RenewItemUses();
        Campaign.RestsTaken++;
    }

    /// <summary>
    /// Every member on the field stands on his start square with a fresh turn. Last, because a turn's start reads hit points
    /// and conditions, and because an enlarged member may find no room there (decision c2).
    /// </summary>
    private void ReadyForNextFight()
    {
        if (PCs == null)
            return;

        // Again: an enlargement or a wild shape that ended in MakePartyFresh has put its bearer back on his old squares, and a
        // start square among them would be refused to its owner.
        ReleasePartySquares();
        for (int i = 0; i < PCs.Count; i++)
        {
            if (IsMemberOnField(PCs[i]))
                PlaceForNextFight(PCs[i], i);
        }
    }

    // ── The parts ───────────────────────────────────────────────────────

    private static bool IsMemberOnField(CharacterController pc)
        => pc != null && pc.Stats != null && pc.gameObject != null && pc.gameObject.activeInHierarchy;

    /// <summary>What spells left on the field goes: areas, winds, holy ground, spheres and difficult terrain.</summary>
    private void ClearFieldEffects()
    {
        if (AreaEffectManager.HasInstance)
            AreaEffectManager.Instance.ClearAllEffects();
        if (WindEffectManager.HasInstance)
            WindEffectManager.Instance.ClearAllWindEffects();
        ClearAllHolyAreas(); // Consecrate and Desecrate (batch 11 step 23, SPL-042)
        ClearAllFlamingSpheres(); // no sphere outlives its encounter (batch 15 step 14)
        ClearAreaDifficultTerrain(); // the cleared areas' difficult squares (batch 11 step 25)
    }

    /// <summary>What nobody took lies where it is, and the party does not come back to a field (R23, ITM-561). Its own gear it has already (ReturnOwnGear).</summary>
    private void ClearGroundItems()
    {
        if (Grid == null || Grid.Cells == null)
            return;
        foreach (SquareCell cell in Grid.Cells.Values)
        {
            for (int i = cell != null ? cell.GroundItems.Count - 1 : -1; i >= 0; i--)
                cell.RemoveGroundItem(cell.GroundItems[i]);
        }
    }

    /// <summary>The summoned creatures of the fight leave, each one's grapple and feint links first (CRE-311).</summary>
    private void DismissSummons()
    {
        for (int i = _activeSummons.Count - 1; i >= 0; i--)
        {
            ActiveSummonInstance activeSummon = _activeSummons[i];
            if (activeSummon?.Controller == null)
                continue;

            // Its grapple and feint links end now, before the parts that read the party, not at the end-of-frame
            // OnDestroy (CRE-311).
            activeSummon.Controller.ReleaseLinksOnLeavingPlay("summon dismissed after combat");
            Grid?.ClearCreatureOccupancy(activeSummon.Controller);
            Destroy(activeSummon.Controller.gameObject);
        }
        _activeSummons.Clear();
        _summonedAllies.Clear();
        _summonedEnemies.Clear();
        DestroyUnusedSummonAIProfiles(); // the despawned summons' AI profiles (AI-017)
    }

    /// <summary>Mirror images and melee reactions go, everybody's.</summary>
    private void ClearFightRecords()
    {
        ClearAllMirrorImageEffects("combat reset");
        MeleeReactionService.ClearAll();
    }

    /// <summary>The whole party gives up its squares, members off the field too, before the first one is put back.</summary>
    private void ReleasePartySquares()
    {
        if (Grid == null)
            return;

        for (int i = 0; i < PCs.Count; i++)
        {
            CharacterController pc = PCs[i];
            if (pc != null)
                Grid.ClearCreatureOccupancy(pc);
        }
    }

    /// <summary>
    /// A full-round action started in the fight is dropped without loss (combat basics step 22 review), before the slots come
    /// back and <see cref="PlaceForNextFight"/> starts a turn, whose rule would otherwise spend the restored slot.
    /// </summary>
    private static void DropStartedAction(CharacterController pc)
    {
        pc.StartedFullRound = null;
    }

    /// <summary>Rage, a wild shape (its day's uses come back with it), every tracked spell effect and a held touch charge end.</summary>
    private static void EndEffects(CharacterController pc)
    {
        CharacterStats stats = pc.Stats;
        if (stats.IsRaging)
            stats.DeactivateRage();

        // The rest outlasts a wild shape (1 hour per druid level): the druid is in her own form, her gear back on,
        // before the effects here and the size and gear in later parts are reset; the day's uses return (PHB p.37; CHR-020).
        WildShapeRules.RefreshForRest(pc);

        StatusEffectManager statusMgr = pc.StatusEffectManager;
        statusMgr?.RemoveAllEffects();
        // Death Knell, Silence and Align Weapon flags with no tracked effect left (SPL-003).
        EffectService.ClearAllClericSpell2Flags(stats);

        SpellcastingComponent spellComp = pc.Spellcasting;
        if (spellComp != null)
            spellComp.ClearHeldTouchCharge("full rest");
    }

    /// <summary>Every spell slot is full again.</summary>
    private static void RenewSpellSlots(CharacterController pc)
    {
        SpellcastingComponent spellComp = pc.Spellcasting;
        if (spellComp != null)
            spellComp.RestoreAllSlots();
    }

    /// <summary>
    /// The second half of <see cref="EndEffects"/>, after the slots: what spells keep outside the tracked effects, every
    /// condition, a hostile domination and a changed size end.
    /// </summary>
    private void EndSpellRecords(CharacterController pc)
    {
        CharacterStats stats = pc.Stats;
        SpellcastingComponent spellComp = pc.Spellcasting;
        if (spellComp != null)
        {
            spellComp.ActiveBuffs?.Clear();
            spellComp.MageArmorActive = false;
            spellComp.MageArmorACBonus = 0;
        }

        RemoveAllConditions(pc);
        pc.ClearAllConditions();
        // A hostile Dominate Person (stored as a Command Undead effect) ends with the other conditions under the
        // CORE-015 full-rest stand-in; left in place it would keep the PC out of the party side in the next fight
        // (CombatEndRules.IsControlledByTeam, CORE-038): its 1 day per level outlasts the encounter (PHB p.224;
        // the link's clock, SPL-140, runs only in combat rounds).
        pc.RemoveCommandUndeadEffect();

        pc.ClearDisguiseSelfEffect();
        pc.ClearExpeditiousRetreatEffect();
        pc.ClearInvisibilityEffect();
        pc.ClearSeeInvisibilityEffect();
        pc.ClearGlitterdustEffect();
        pc.ClearMelfsAcidArrowEffect();
        pc.ClearEnfeeblementEffects();
        pc.ClearTouchOfIdiocyEffect();
        pc.RemoveFalseLifeEffect(); // Vampiric Touch's record, which no tracked effect holds (SPL-484)
        stats.ResetCurrentSizeToBase();
        pc.UpdateVisualSize(false);

        stats.ActiveResistEnergyEffects?.Clear();
        stats.ActiveProtectionFromEnergyEffects?.Clear();
        stats.ActiveProtectionFromArrowsEffect = null;
        stats.ActiveStoneskinEffect = null;
        stats.ActiveDimensionalAnchorEffect = null;
    }

    /// <summary>
    /// The full rest lifts the member's curses as Remove Curse does, penalty and record together; by the rule nothing but a
    /// spell ends one (PHB p.203; CORE-015). An enemy keeps its curses until its slot is reused (ResetCharacterSlotForSpawn).
    /// </summary>
    private static void LiftCurses(CharacterController pc)
    {
        CurseTracker.LiftAll(pc, out _);
    }

    /// <summary>The uses that count by the day come back, and what was declared or performed with them ends.</summary>
    private static void RenewDailyUses(CharacterController pc)
    {
        CharacterStats stats = pc.Stats;
        stats.TemplateSmiteUsed = false;
        // Paladin smites and Lay on Hands pool, and any declared smite (CHR-020).
        stats.RefreshPaladinDailyUses();
        stats.RagesUsedToday = 0;
        stats.RagedThisEncounter = false;
        stats.TurnUndeadAttemptsUsedToday = 0;
        // Stunning Fist: the day's attempts return with the rest, as the other per-day uses do (PHB p.101; CHR-057).
        // Unset (-1), so the first check counts them at the creature's level then (a level gained after this counts).
        stats.StunningFistUsesRemaining = -1;
        stats.StunningFistDeclared = false;
        stats.StunningFistAttemptedThisRound = false;
        // Bardic music: the day's uses return and every song ends; after an ordinary victory OnCombatEnded does not
        // run (CORE-002), so this is where the party's songs end (BardicMusicRules, CHR-026).
        stats.BardBardicMusic?.RefreshUses();
        stats.HasInspireCourageBonus = false;
        stats.AppliedInspireCourageValue = 0;
        // Inspire Courage, Inspire Competence and a pounce's charge bonus are ledger entries of their own (CharacterStats.Bonuses).
        stats.Bonuses.RemoveOwner(CharacterStats.InspireCourageBonusSource);
        stats.Bonuses.RemoveOwner(BardicMusicRules.CompetenceBonusSource);
        stats.Bonuses.RemoveOwner(CharacterStats.ChargeBonusSource);
        // The race's spell-like abilities are granted again and every spell-like ability gets its day's uses back
        // (a full rest; batch 16 step 15, DR1).
        RacialTraitRules.GrantSpellLikeAbilities(stats);
        SpellLikeAbilityRules.ResetForRest(stats);
        // Reset domain power daily uses
        stats.StrengthDomainUsesToday = 0;
        stats.DestructionDomainUsesToday = 0;
        stats.DeathDomainUsesToday = 0;
        stats.SunDomainUsesToday = 0;
        stats.TravelDomainUsesToday = 0;
        stats.LuckDomainUsesToday = 0;
        stats.LuckRerollPending = false;
        stats.DestructionSmiteActive = false;
        stats.StrengthDomainBonusRounds = 0;
        stats.TravelDomainFreedomRounds = 0;
        stats.GreaterTurningActive = false;
        stats.TemporarySTRBonus = 0;
        stats.IsFatigued = false;
    }

    /// <summary>Poisons still in the blood go: their second saves were made at the fight's end.</summary>
    private static void ClearPoisons(CharacterController pc)
    {
        if (pc.ActivePoisons != null)
            pc.ActivePoisons.Clear();
    }

    /// <summary>Spells on worn and carried items end, armor sits as it should after the night without it (DonArmorRules), and the gear's bonuses are counted anew.</summary>
    private static void EndItemSpells(CharacterController pc)
    {
        Inventory inventory = pc.InventoryComp?.CharacterInventory;
        if (inventory == null)
            return;

        ClearTemporaryItemSpellEffects(inventory.RightHandSlot);
        ClearTemporaryItemSpellEffects(inventory.LeftHandSlot);
        ClearTemporaryItemSpellEffects(inventory.HandsSlot);
        ClearTemporaryItemSpellEffects(inventory.HeadSlot);
        ClearTemporaryItemSpellEffects(inventory.FaceEyesSlot);
        ClearTemporaryItemSpellEffects(inventory.NeckSlot);
        ClearTemporaryItemSpellEffects(inventory.TorsoSlot);
        ClearTemporaryItemSpellEffects(inventory.ArmorRobeSlot);
        if (inventory.ArmorRobeSlot != null)
            inventory.ArmorRobeSlot.DonnedHastily = false;
        ClearTemporaryItemSpellEffects(inventory.WaistSlot);
        ClearTemporaryItemSpellEffects(inventory.BackSlot);
        ClearTemporaryItemSpellEffects(inventory.WristsSlot);
        ClearTemporaryItemSpellEffects(inventory.LeftRingSlot);
        ClearTemporaryItemSpellEffects(inventory.RightRingSlot);
        ClearTemporaryItemSpellEffects(inventory.FeetSlot);

        if (inventory.GeneralSlots != null)
        {
            for (int slotIndex = 0; slotIndex < inventory.GeneralSlots.Length; slotIndex++)
                ClearTemporaryItemSpellEffects(inventory.GeneralSlots[slotIndex]);
        }

        inventory.RecalculateStats();
    }

    /// <summary>All hit points, no nonlethal damage and nothing temporary. The dead stand up again too (CORE-015).</summary>
    private static void RestoreHitPoints(CharacterController pc)
    {
        CharacterStats stats = pc.Stats;
        stats.ClearNonlethalDamage();
        stats.TempHP = 0;
        stats.BonusMaxHP = 0;
        stats.CurrentHP = stats.TotalMaxHP;
        pc.SyncHPStateFromCurrentHP(emitLog: false);
    }

    /// <summary>
    /// The member stands on the start square of his place in the party, with a fresh turn. Nothing else puts him back: without
    /// it the next fight would begin where the last one ended. The turn's start reads hit points and conditions, so it is last.
    /// </summary>
    private void PlaceForNextFight(CharacterController pc, int partyIndex)
    {
        if (Grid != null && partyIndex < PartyStartSquares.Length)
        {
            SquareCell restCell = Grid.GetCell(PartyStartSquares[partyIndex]);
            if (restCell != null)
                pc.MoveToCell(restCell, markAsMoved: false);
        }

        pc.StartNewTurn();
    }

    /// <summary>The uses of rings and wondrous items come back, for the whole party at once; a rest counts once (rings' weekly uses).</summary>
    private void RenewItemUses()
    {
        RingActivationManager.OnRest(PCs);
        WondrousItemActivation.OnRest(PCs);
    }

    private static void ClearTemporaryItemSpellEffects(ItemData item)
    {
        if (item == null || item.ActiveSpellEffects == null || item.ActiveSpellEffects.Count == 0)
            return;

        item.ActiveSpellEffects.Clear();
    }
}
