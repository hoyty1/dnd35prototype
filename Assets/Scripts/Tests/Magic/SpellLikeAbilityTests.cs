#if UNITY_EDITOR
using System.Collections.Generic;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Magic
{
/// <summary>
/// Batch 16 step 15 (docs/designs/mm_specials_batch16.md, b16-spell-like-core; SPL-114, SPL-319 narrowed): the spell-like
/// ability core (SpellLikeAbility, SpellLikeAbilityState, SpellLikeAbilityRules, CastSourceKind.SpellLike) and the
/// gnome's spell-like abilities (PHB p.17). RAW applied: an SLA works like its spell with no components, no arcane spell
/// failure, no silence or deafness, no counterspell, no slot and no metamagic (PHB p.180, MM p.315; DR2); its caster level
/// is the stated one, else the Hit Dice, less negative levels (DMG p.293); its DC is 10 + the spell's level + the Charisma
/// modifier (MM p.315, PHB p.17); its uses reset at a full rest or a spawn (DR1); a cast from it ends a maintained
/// concentration and dissipates a held charge (PHB p.176, p.141; SPL-114). The data and source checks run in edit or Play
/// mode; the creature checks build characters and run in the Play pass (skipped, not failed, without a scene GameManager).
/// </summary>
public static class SpellLikeAbilityTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== SPELL-LIKE ABILITY TESTS (batch 16 step 15) ======");

        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();

        TestState();
        TestRaceData();
        TestNpcDefinition();
        TestSourceRules();
        TestTemplates();

        if (GameManager.Instance != null)
        {
            TestGnome();
            TestCreatureCasterLevel();
            TestSpellLevelDiceAndHeldCharge();
            TestGrappleAndSpawn();
        }
        else
            Debug.Log("  SKIP: the gnome and creature checks (no scene GameManager; they run in the Play pass)");

        Debug.Log($"====== Results: {_passed} passed, {_failed} failed ======");
    }

    private static void TestState()
    {
        var state = new SpellLikeAbilityState();
        Assert(state.Count == 0 && !state.CanUse(SpellNames.GHOST_SOUND) && state.UsesLeft(SpellNames.GHOST_SOUND) == 0,
            "An empty state has no ability and no use");
        var daily = new SpellLikeAbility { SpellId = SpellNames.GHOST_SOUND, UsesPerDay = 2, CasterLevel = 1, Source = "test" };
        var atWill = new SpellLikeAbility { SpellId = SpellNames.DANCING_LIGHTS, UsesPerDay = 0, Source = "test" };
        Assert(state.Grant(daily) && state.Grant(atWill) && state.Count == 2, "Grant adds both abilities");
        daily.UsesPerDay = 9;
        Assert(state.Get(SpellNames.GHOST_SOUND).UsesPerDay == 2, "A granted ability is a copy (the granter's list is never shared)");
        Assert(state.UsesLeft(SpellNames.GHOST_SOUND) == 2 && state.UsesLeft(SpellNames.DANCING_LIGHTS) == -1,
            "A 2/day ability starts with 2 uses; an at-will one reports -1");
        Assert(state.Spend(SpellNames.GHOST_SOUND) && state.UsesLeft(SpellNames.GHOST_SOUND) == 1, "Spend takes one use");
        Dictionary<string, int> snapshot = state.SnapshotUses();
        Assert(state.Spend(SpellNames.GHOST_SOUND) && state.UsesLeft(SpellNames.GHOST_SOUND) == 0 && !state.CanUse(SpellNames.GHOST_SOUND),
            "The second use spends the last");
        Assert(!state.Spend(SpellNames.GHOST_SOUND), "A spent ability cannot be used (MM p.315: uses per day)");
        state.RestoreUses(snapshot);
        Assert(state.UsesLeft(SpellNames.GHOST_SOUND) == 1, "The cancel snapshot puts the use back (CastResourceSnapshot)");
        state.Refund(SpellNames.GHOST_SOUND);
        state.Refund(SpellNames.GHOST_SOUND);
        Assert(state.UsesLeft(SpellNames.GHOST_SOUND) == 2, "Refund never raises the uses above the ability's");
        for (int i = 0; i < 5; i++)
            state.Spend(SpellNames.DANCING_LIGHTS);
        Assert(state.CanUse(SpellNames.DANCING_LIGHTS) && state.UsesLeft(SpellNames.DANCING_LIGHTS) == -1, "An at-will ability is never spent");
        state.Spend(SpellNames.GHOST_SOUND);
        state.Spend(SpellNames.GHOST_SOUND);
        state.ResetForRest();
        Assert(state.UsesLeft(SpellNames.GHOST_SOUND) == 2, "A full rest gives the day's uses back (DR1)");
        state.Grant(new SpellLikeAbility { SpellId = SpellNames.PRESTIDIGITATION, UsesPerDay = 1, Source = "other" });
        state.RemoveFromSource("test");
        Assert(state.Count == 1 && state.Has(SpellNames.PRESTIDIGITATION) && !state.Has(SpellNames.GHOST_SOUND),
            "RemoveFromSource removes only that source's grants");
        state.Clear();
        Assert(state.Count == 0 && state.UsesLeft(SpellNames.PRESTIDIGITATION) == 0, "Clear removes every ability (a reused slot, CRE-046)");
        Assert(daily.DescribeFrequency() == "9/day" && atWill.DescribeFrequency() == "at will"
               && new SpellLikeAbility { UsesPerDay = 1, PerHour = true }.DescribeFrequency() == "1/hour",
            "The frequency text");
    }

    private static void TestRaceData()
    {
        RaceData gnome = RaceDatabase.GetRace("Gnome");
        List<SpellLikeAbility> list = gnome != null ? gnome.SpellLikeAbilities : null;
        Assert(list != null && list.Count == 3, "The gnome has three spell-like abilities (PHB p.17; speak with animals left out, DR4)",
            list != null ? list.Count.ToString() : "null");
        if (list == null)
            return;
        var ids = new HashSet<string>();
        bool allMatch = true;
        foreach (SpellLikeAbility a in list)
        {
            ids.Add(a.SpellId);
            allMatch &= a.UsesPerDay == 1 && a.CasterLevel == 1 && a.MinCharisma == 10 && a.Source == SpellLikeAbility.SourceRace;
        }
        Assert(ids.Contains(SpellNames.DANCING_LIGHTS) && ids.Contains(SpellNames.GHOST_SOUND) && ids.Contains(SpellNames.PRESTIDIGITATION),
            "Dancing lights, ghost sound and prestidigitation (PHB p.17)");
        Assert(allMatch, "Each 1/day at caster level 1 with Charisma 10 (PHB p.17)");
        Assert(SpellDatabase.GetSpell("speak_with_animals") == null && !ids.Contains("speak_with_animals"),
            "Speak with animals is not in SpellDatabase, so it is left out (DR4, SPL-363)");
        RaceData copy = gnome.Clone();
        Assert(copy.SpellLikeAbilities != null && copy.SpellLikeAbilities.Count == 3
               && !ReferenceEquals(copy.SpellLikeAbilities, list) && !ReferenceEquals(copy.SpellLikeAbilities[0], list[0]),
            "RaceData.Clone copies the list entry by entry");
        RaceData svirf = RaceDatabase.GetRace("Svirfneblin");
        Assert(svirf != null && (svirf.SpellLikeAbilities == null || svirf.SpellLikeAbilities.Count == 0),
            "The svirfneblin does not inherit the gnome's list (MM p.132 gives it others; batch 16 step 17)");
        RaceData human = RaceDatabase.GetRace("Human");
        Assert(human != null && (human.SpellLikeAbilities == null || human.SpellLikeAbilities.Count == 0), "A human has none");
    }

    private static void TestNpcDefinition()
    {
        var def = new NPCDefinition
        {
            Id = "sla_fixture",
            SpellLikeAbilities = new List<SpellLikeAbility> { new SpellLikeAbility { SpellId = SpellNames.MAGIC_MISSILE, UsesPerDay = 3 } }
        };
        NPCDefinition clone = def.Clone();
        Assert(clone.SpellLikeAbilities != null && clone.SpellLikeAbilities.Count == 1
               && !ReferenceEquals(clone.SpellLikeAbilities, def.SpellLikeAbilities)
               && !ReferenceEquals(clone.SpellLikeAbilities[0], def.SpellLikeAbilities[0]),
            "NPCDefinition.Clone copies the spell-like abilities entry by entry (CRE-023)");
        Assert(new NPCDefinition().Clone().SpellLikeAbilities == null, "No list stays no list");
    }

    private static void TestSourceRules()
    {
        CastSource sla = new CastSource { Kind = CastSourceKind.SpellLike, SpellLikeId = SpellNames.MAGIC_MISSILE, SpellLikeCasterLevel = 3 };
        CastSource slot = new CastSource { Kind = CastSourceKind.PreparedSlot };
        Assert(sla.IsSpellLike && !slot.IsSpellLike && CastComponentRules.IsSpellLike(sla), "CastSource.IsSpellLike");
        Assert(SpellComponentRules.IsExempt(sla) && !SpellComponentRules.IsExempt(slot),
            "No component, focus or XP cost for a spell-like use (MM p.315)");
        Assert(ConcentrationRules.CastEndsConcentration(sla),
            "A spell-like use is casting a spell: it ends a concentration and a held charge (PHB p.176, p.141; SPL-114)");
        SpellData missile = SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE);
        var quicken = new MetamagicData();
        quicken.Toggle(MetamagicFeatId.QuickenSpell);
        Assert(MetamagicSystem.ValidateMetamagicApplication(missile, quicken, null, sla) == MetamagicSystem.RefusalSpellLike,
            "No metamagic on a spell-like ability (DR2)");
        Assert(MetamagicSystem.ValidateMetamagicApplication(missile, null, null, sla) == null, "No metamagic, no refusal");

        SpellData tagged = missile.Clone();
        tagged.AiSpellLikeSource = sla;
        Assert(tagged.Clone().AiSpellLikeSource == null, "SpellData.Clone drops the AI's spell-like tag (a clone is a fresh candidate)");
        Assert(SpellSaveDCRules.GetSpellLikeAbilityLevel(SpellDatabase.GetSpell(SpellNames.GHOST_SOUND)) == 0,
            "Ghost sound is a 0-level spell for the spell-like DC");
    }

    private static void TestGnome()
    {
        CharacterController gnome = null, dull = null, mage = null;
        try
        {
            gnome = Create("SLA Gnome", "Fighter", 3, cha: 12, race: "Gnome");
            dull = Create("SLA Dull Gnome", "Fighter", 3, cha: 8, race: "Gnome");
            mage = Create("SLA Human", "Fighter", 3, cha: 12, race: "Human");

            Assert(gnome.Stats.SpellLikeAbilities.Count == 3, "Init grants the gnome its race's abilities", "" + gnome.Stats.SpellLikeAbilities.Count);
            Assert(SpellLikeAbilityRules.HasAny(gnome) && SpellLikeAbilityRules.HasUsable(gnome)
                   && SpellLikeAbilityRules.Listed(gnome).Count == 3,
                "A Cha 12 gnome fighter has, may use and is offered all three (no casting class needed)");
            Assert(SpellLikeAbilityRules.Refusal(gnome, SpellNames.GHOST_SOUND) == null, "Ghost sound is usable");
            Assert(dull.Stats.SpellLikeAbilities.Count == 3 && !SpellLikeAbilityRules.HasAny(dull)
                   && SpellLikeAbilityRules.Refusal(dull, SpellNames.GHOST_SOUND) == SpellLikeAbilityRules.RefusalCharisma,
                "A Cha 8 gnome has none it may use (PHB p.17: Charisma 10 or higher)");
            Assert(!SpellLikeAbilityRules.HasAny(mage) && SpellLikeAbilityRules.Refusal(mage, SpellNames.GHOST_SOUND) == SpellLikeAbilityRules.RefusalNotGranted,
                "A human has none");

            ActionDefinition cast = ActionCatalog.Get(ActionIds.CastSpell);
            Assert(cast != null && cast.Availability != null && cast.Availability(gnome) && !cast.Availability(dull) && !cast.Availability(mage),
                "The catalog's cast entry is offered to the gnome fighter, not to the Cha 8 gnome or the human fighter");

            SpellData template = SpellDatabase.GetSpell(SpellNames.GHOST_SOUND);
            int templateDc = template.SaveDC;
            SpellData built = SpellLikeAbilityRules.BuildSpell(gnome, SpellNames.GHOST_SOUND);
            Assert(built != null && !ReferenceEquals(built, template) && built.SaveDC == 11 && template.SaveDC == templateDc,
                "The use's spell is a clone with DC 11 (10 + 0 + Cha 1; PHB p.17, MM p.315); the template is untouched",
                built != null ? "" + built.SaveDC : "null");

            SpellCastRequest ui = SpellCastRequest.ForUiSpellLike(gnome, SpellNames.GHOST_SOUND);
            Assert(ui != null && ui.Source.IsSpellLike && ui.Source.SpellLikeId == SpellNames.GHOST_SOUND && ui.Spell.SaveDC == 11
                   && (ui.Metamagic == null || !ui.Metamagic.HasAnyMetamagic),
                "ForUiSpellLike: the spell-like source, the DC preset, no metamagic");
            Assert(CasterLevelRules.For(ui) == 1, "The gnome's abilities are caster level 1 (PHB p.17)", "" + CasterLevelRules.For(ui));
            Assert(CasterLevelRules.RequestCastingClass(ui) == null, "A spell-like use has no casting class");

            SpellData candidate = SpellLikeAbilityRules.AiCandidate(gnome, SpellNames.GHOST_SOUND);
            CastSource aiSource = SpellCastRequest.AiSourceFor(gnome, candidate);
            Assert(aiSource != null && aiSource.IsSpellLike && aiSource.SpellLikeId == SpellNames.GHOST_SOUND,
                "The AI candidate's source is the ability (AiSourceFor)");
            SpellCastRequest ai = SpellCastRequest.ForAI(gnome, gnome, candidate);
            Assert(ai.Source.IsSpellLike && ai.Spell.SaveDC == 11 && CasterLevelRules.For(ai) == 1 && !ReferenceEquals(ai.Spell, candidate),
                "ForAI keeps the candidate's spell-like source and DC on its own clone");

            gnome.Stats.SilenceActive = true;
            gnome.Stats.SilenceRoundsRemaining = 10;
            Assert(!CastComponentRules.SilenceBlocks(gnome, template, null, ui.Source)
                   && CastComponentRules.SilenceBlocks(gnome, template, null, new CastSource { Kind = CastSourceKind.PreparedSlot }),
                "Silence blocks the spell but not the spell-like use (no verbal component; PHB p.180)");
            gnome.Stats.SilenceActive = false;
            gnome.Stats.SilenceRoundsRemaining = 0;
            gnome.ApplyCondition(CombatConditionType.Deafened, 10, "test");
            Assert(CastComponentRules.DeafenedFailureChance(gnome, template, null, ui.Source) == 0,
                "A deafened creature's spell-like use has no failure chance (PHB p.307 is for verbal components)");
            Assert(!CastComponentRules.ArcaneFailureApplies(gnome, template, null, ui.Source), "No arcane spell failure (MM p.315)");

            GameManager gm = GameManager.Instance;
            Assert(gm.TryResolveCounterspell(gnome, built, true) == null, "No counterspell can touch a spell-like use (PHB p.180)");

            Assert(SpellLikeAbilityRules.Spend(gnome, SpellNames.GHOST_SOUND)
                   && SpellLikeAbilityRules.Refusal(gnome, SpellNames.GHOST_SOUND) == SpellLikeAbilityRules.RefusalNoUsesLeft
                   && SpellLikeAbilityRules.DescribeUses(gnome, gnome.Stats.SpellLikeAbilities.Get(SpellNames.GHOST_SOUND)) == "0/1 today",
                "One use spends the 1/day; a second is refused");
            Assert(SpellLikeAbilityRules.HasUsable(gnome), "The other two are still usable");
            RacialTraitRules.GrantSpellLikeAbilities(gnome.Stats);
            SpellLikeAbilityRules.ResetForRest(gnome.Stats);
            Assert(gnome.Stats.SpellLikeAbilities.Count == 3 && SpellLikeAbilityRules.Refusal(gnome, SpellNames.GHOST_SOUND) == null,
                "The full rest grants the race's list again with the day's uses (DR1)");

            gnome.ResetForNewCreature("test");
            Assert(gnome.Stats == null || gnome.Stats.SpellLikeAbilities.Count == 0, "A reused slot drops the old creature's abilities (CRE-046)");
        }
        finally
        {
            TestHelpers.Cleanup(Go(gnome), Go(dull), Go(mage));
        }
    }

    private static void TestCreatureCasterLevel()
    {
        CharacterController ogre = null;
        try
        {
            ogre = Create("SLA Fixture", "Fighter", 5, cha: 14, race: "Human");
            var list = new List<SpellLikeAbility>
            {
                new SpellLikeAbility { SpellId = SpellNames.MAGIC_MISSILE, UsesPerDay = 1 },
                new SpellLikeAbility { SpellId = SpellNames.INVISIBILITY, UsesPerDay = 0, CasterLevel = 9 },
                new SpellLikeAbility { SpellId = "no_such_spell", UsesPerDay = 1 }
            };
            int granted = SpellLikeAbilityRules.GrantAll(ogre.Stats, list, SpellLikeAbility.SourceCreature);
            Assert(granted == 2 && !ogre.Stats.SpellLikeAbilities.Has("no_such_spell"),
                "GrantAll leaves out an ability whose spell is missing (DR4)", "" + granted);
            SpellCastRequest hd = SpellCastRequest.ForUiSpellLike(ogre, SpellNames.MAGIC_MISSILE);
            SpellCastRequest stated = SpellCastRequest.ForUiSpellLike(ogre, SpellNames.INVISIBILITY);
            Assert(CasterLevelRules.For(hd) == 5, "No stated caster level: the Hit Dice (MM p.315)", "" + CasterLevelRules.For(hd));
            Assert(CasterLevelRules.For(stated) == 9, "A stated caster level wins (MM p.315)", "" + CasterLevelRules.For(stated));
            Assert(hd.Spell.SaveDC == 10 + 1 + 2, "Magic missile's spell-like DC: 10 + 1 + Cha 2 (MM p.315)", "" + hd.Spell.SaveDC);
            Assert(SpellLikeAbilityRules.CasterLevel(ogre.Stats, new SpellLikeAbility { CasterLevel = 1 }) == 1,
                "A stated caster level is at least 1");
        }
        finally
        {
            TestHelpers.Cleanup(Go(ogre));
        }
    }

    /// <summary>The skeleton and zombie lose the base's spell-like abilities (MM p.226, p.266); the template is untouched (CRE-023).</summary>
    private static void TestTemplates()
    {
        NPCDefinition ogre = NPCDatabase.Get("ogre");
        if (ogre == null)
        {
            Assert(false, "The ogre exists in NPCDatabase");
            return;
        }
        NPCDefinition withList = ogre.Clone();
        withList.SpellLikeAbilities = new List<SpellLikeAbility> { new SpellLikeAbility { SpellId = SpellNames.MAGIC_MISSILE, UsesPerDay = 1 } };
        NPCDefinition skeleton = SkeletonTemplate.Apply(withList);
        NPCDefinition zombie = ZombieTemplate.Apply(withList);
        Assert(skeleton != null && skeleton.SpellLikeAbilities == null && zombie != null && zombie.SpellLikeAbilities == null,
            "A skeleton and a zombie lose the base's spell-like abilities (MM p.226, p.266)");
        Assert(withList.SpellLikeAbilities != null && withList.SpellLikeAbilities.Count == 1 && ogre.SpellLikeAbilities == null,
            "Applying the templates leaves the base definition and the database template as they were (CRE-023)");
    }

    /// <summary>
    /// Step 15 review: a use's clone has the spell-like level (MM p.315: the sorcerer/wizard version's first) for every
    /// level check, even for a caster that also casts the spell from a class list at another level; its dice are fixed at
    /// the ability's caster level; a held spell-like charge's delivery keeps that caster level; a worn item's caster level
    /// bonus raises a stated level as it raises the Hit Dice level (RULES_COVERAGE 4.1 readings 12 and 13).
    /// </summary>
    private static void TestSpellLevelDiceAndHeldCharge()
    {
        CharacterController cleric = null, low = null;
        GameManager gm = GameManager.Instance;
        try
        {
            cleric = Create("SLA Cleric", "Cleric", 5, cha: 14, race: "Human");
            low = Create("SLA Low", "Fighter", 1, cha: 10, race: "Human");
            SpellLikeAbilityRules.GrantAll(cleric.Stats, new List<SpellLikeAbility>
            {
                new SpellLikeAbility { SpellId = SpellNames.HOLD_PERSON, UsesPerDay = 1 },
                new SpellLikeAbility { SpellId = SpellNames.SHOCKING_GRASP, UsesPerDay = 1, CasterLevel = 7 }
            }, SpellLikeAbility.SourceCreature);
            SpellLikeAbilityRules.GrantAll(low.Stats, new List<SpellLikeAbility>
            {
                new SpellLikeAbility { SpellId = SpellNames.BURNING_HANDS, UsesPerDay = 1, CasterLevel = 5 },
                new SpellLikeAbility { SpellId = SpellNames.MAGIC_MISSILE, UsesPerDay = 1 }
            }, SpellLikeAbility.SourceCreature);

            SpellData hold = SpellLikeAbilityRules.BuildSpell(cleric, SpellNames.HOLD_PERSON);
            Assert(hold != null && hold.SpellLevel == 3 && SpellDatabase.GetSpell(SpellNames.HOLD_PERSON).SpellLevel == 2,
                "A spell-like hold person is a 3rd-level spell (the sorcerer/wizard level, MM p.315); the template keeps its level",
                hold != null ? "" + hold.SpellLevel : "null");
            Assert(hold != null && ConcentrationService.GetDefensiveCastingDC(hold.SpellLevel) == 18
                   && ConcentrationService.GetGrappledCastingDC(hold.SpellLevel) == 23,
                "Its defensive DC is 15 + 3 = 18 and its grappled DC 20 + 3 = 23 (PHB p.156, p.180), for a cleric too");

            SpellData candidate = SpellLikeAbilityRules.AiCandidate(cleric, SpellNames.HOLD_PERSON);
            CastContext open = gm.BeginCast(SpellCastRequest.ForAI(cleric, cleric, candidate));
            int slaEntangled;
            try
            {
                slaEntangled = GameManager.GetEntangledCastingSpellLevel(cleric, open.Request.Spell, null);
            }
            finally
            {
                gm.EndCast(open);
            }
            CastContext slotCast = gm.BeginCast(SpellCastRequest.ForAI(cleric, cleric, SpellCastRequest.CloneForCast(SpellDatabase.GetSpell(SpellNames.HOLD_PERSON))));
            int clericEntangled;
            try
            {
                clericEntangled = GameManager.GetEntangledCastingSpellLevel(cleric, slotCast.Request.Spell, null);
            }
            finally
            {
                gm.EndCast(slotCast);
            }
            Assert(slaEntangled == 3 && clericEntangled == 2,
                "The entangled check reads level 3 for the spell-like use (DC 18) and the cleric list's 2 for the cleric's own cast",
                slaEntangled + " / " + clericEntangled);

            SpellData hands = SpellLikeAbilityRules.BuildSpell(low, SpellNames.BURNING_HANDS);
            SpellData handsTemplate = SpellDatabase.GetSpell(SpellNames.BURNING_HANDS);
            Assert(hands != null && hands.DamageCount == 5 && hands.ScalingDicePerLevels == 0 && handsTemplate.ScalingDicePerLevels > 0,
                "A 1-HD creature's burning hands at a stated caster level 5 rolls 5d4, not 1d4 (MM p.315; dice fixed at the ability's level)",
                hands != null ? hands.DamageCount + "d" + hands.DamageDice : "null");
            Assert(SpellLikeAbilityRules.BuildSpell(low, SpellNames.MAGIC_MISSILE).MissileCount == SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE).MissileCount,
                "A spell with no scaling dice keeps its data");

            low.Stats.WondrousCasterLevelBonus = 1;
            int stated = SpellLikeAbilityRules.CasterLevel(low.Stats, low.Stats.SpellLikeAbilities.Get(SpellNames.BURNING_HANDS));
            int hitDice = SpellLikeAbilityRules.CasterLevel(low.Stats, low.Stats.SpellLikeAbilities.Get(SpellNames.MAGIC_MISSILE));
            low.Stats.WondrousCasterLevelBonus = 0;
            Assert(stated == 6 && hitDice == 2, "A worn +1 caster level item raises a stated and a Hit Dice caster level alike (reading 13)",
                stated + " / " + hitDice);

            // The test character has no SpellcastingComponent; give it one, as ClericSpellcastingRulesTests does.
            SpellcastingComponent sc = cleric.Spellcasting;
            if (sc == null)
            {
                sc = cleric.gameObject.AddComponent<SpellcastingComponent>();
                sc.Init(cleric.Stats);
            }
            Assert(sc != null, "The cleric has a SpellcastingComponent");
            if (sc != null)
            {
                SpellData grasp = SpellLikeAbilityRules.BuildSpell(cleric, SpellNames.SHOCKING_GRASP);
                sc.SetHeldTouchCharge(grasp, null, null, -1, 7);
                try
                {
                    SpellCastRequest uiDelivery = GameManager.BuildHeldChargeDeliveryRequest(cleric, sc);
                    SpellCastRequest aiDelivery = SpellCastRequest.ForAIHeldChargeDelivery(cleric, low);
                    Assert(CasterLevelRules.For(uiDelivery) == 7 && CasterLevelRules.For(aiDelivery) == 7,
                        "A held spell-like charge's delivery keeps the ability's caster level 7, not the cleric's 5 (MM p.315)",
                        CasterLevelRules.For(uiDelivery) + " / " + CasterLevelRules.For(aiDelivery));
                }
                finally
                {
                    sc.ClearHeldTouchCharge("SpellLikeAbilityTests");
                }
                Assert(sc.HeldTouchSpellLikeCasterLevel == null, "Clearing the charge clears its caster level");
                sc.SetHeldTouchCharge(SpellCastRequest.CloneForCast(SpellDatabase.GetSpell(SpellNames.SHOCKING_GRASP)), null);
                try
                {
                    Assert(CasterLevelRules.For(GameManager.BuildHeldChargeDeliveryRequest(cleric, sc)) == 5,
                        "A held spell's delivery takes the caster's own caster level");
                }
                finally
                {
                    sc.ClearHeldTouchCharge("SpellLikeAbilityTests");
                }
            }
        }
        finally
        {
            TestHelpers.Cleanup(Go(cleric), Go(low));
        }
    }

    /// <summary>
    /// Step 15 review: the grapple rule refuses a spell's somatic or (pinned) verbal component but not a spell-like use's
    /// (reading 5 of 4.1); an NPC entry's spell-like abilities are granted at its spawn with full uses (DR1).
    /// </summary>
    private static void TestGrappleAndSpawn()
    {
        GameManager gm = GameManager.Instance;
        CharacterController caster = null;
        GameObject spawned = null;
        try
        {
            caster = Create("SLA Grappled", "Fighter", 3, cha: 10, race: "Human");
            SpellData missile = SpellCastRequest.CloneForCast(SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE));
            var sla = new CastSource { Kind = CastSourceKind.SpellLike, SpellLikeId = SpellNames.MAGIC_MISSILE };
            var slot = new CastSource { Kind = CastSourceKind.PreparedSlot };
            caster.ApplyCondition(CombatConditionType.Grappled, 10, "SpellLikeAbilityTests");
            string grappledSla = gm.GrappleSpellcastRefusal(caster, missile, null, sla);
            string grappledSlot = gm.GrappleSpellcastRefusal(caster, missile, null, slot);
            caster.ApplyCondition(CombatConditionType.Pinned, 10, "SpellLikeAbilityTests");
            string pinnedSla = gm.GrappleSpellcastRefusal(caster, missile, null, sla);
            string pinnedSlot = gm.GrappleSpellcastRefusal(caster, missile, null, slot);
            caster.RemoveCondition(CombatConditionType.Pinned);
            caster.RemoveCondition(CombatConditionType.Grappled);
            Assert(missile.HasSomaticComponent && grappledSla == null && grappledSlot != null && pinnedSla == null && pinnedSlot != null,
                "Grappled or pinned, a spell-like magic missile is allowed (no components, PHB p.180) and the spell is refused (PHB p.156)",
                "grappled sla=" + grappledSla + " slot=" + grappledSlot + " pinned sla=" + pinnedSla + " slot=" + pinnedSlot);

            NPCDefinition def = NPCDatabase.Get("goblin")?.Clone();
            if (def == null)
            {
                Assert(false, "The goblin exists in NPCDatabase");
                return;
            }
            def.SpellLikeAbilities = new List<SpellLikeAbility>
            {
                new SpellLikeAbility { SpellId = SpellNames.MAGIC_MISSILE, UsesPerDay = 2 },
                new SpellLikeAbility { SpellId = SpellNames.RAY_OF_FROST, UsesPerDay = 0, CasterLevel = 4 }
            };
            spawned = new GameObject("SpellLikeAbilityTests_goblin");
            CharacterController gob = spawned.AddComponent<CharacterController>();
            gm.InitializeNPCFromDefinition(gob, def, new Vector2Int(-60, -60), null, null);
            SpellLikeAbilityState state = SpellLikeAbilityRules.StateOf(gob);
            Assert(state != null && state.Count == 2 && state.UsesLeft(SpellNames.MAGIC_MISSILE) == 2
                   && state.Get(SpellNames.MAGIC_MISSILE).Source == SpellLikeAbility.SourceCreature,
                "A spawned NPC is granted its entry's spell-like abilities with full uses (DR1)", state != null ? "" + state.Count : "null");
            Assert(CasterLevelRules.For(SpellCastRequest.ForUiSpellLike(gob, SpellNames.MAGIC_MISSILE)) == gob.Stats.GetHitDice()
                   && CasterLevelRules.For(SpellCastRequest.ForUiSpellLike(gob, SpellNames.RAY_OF_FROST)) == 4,
                "Its caster levels: the Hit Dice, or the stated 4 (MM p.315)");
            Assert(!ReferenceEquals(state.Get(SpellNames.MAGIC_MISSILE), def.SpellLikeAbilities[0]),
                "The granted ability is a copy of the definition's (CRE-023)");
        }
        finally
        {
            TestHelpers.Cleanup(Go(caster), spawned);
        }
    }

    private static CharacterController Create(string name, string cls, int level, int cha, string race)
    {
        var go = new GameObject(name + "_TestGO");
        var controller = go.AddComponent<CharacterController>();
        var inventory = go.AddComponent<InventoryComponent>();
        CharacterStats stats = TestHelpers.CreateStats(name: name, level: level, characterClass: cls, cha: cha, bab: level, raceName: race);
        controller.Init(stats, Vector2Int.zero, null, null);
        inventory.Init(stats);
        return controller;
    }

    private static GameObject Go(CharacterController c) => c != null ? c.gameObject : null;

    private static void Assert(bool condition, string name, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log("  PASS: " + name);
        }
        else
        {
            _failed++;
            Debug.LogError("  FAIL: " + name + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }
}
}
#endif
