using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;
using DND35e.Identifiers;

namespace Tests.Combat
{
/// <summary>
/// Batch 15 step 17 (b15-wards-and-control; SPL-137, SPL-140, R15, DC5): wards against control and the control links.
/// <list type="bullet">
/// <item>The "grants ongoing control" flag (SpellData.BlockedByProtectionFromAlignment) after the audit: Charm Person,
/// Charm Monster, Dominate Person, Dominate Animal, Command Undead and Command Plants carry it; Sleep, Deep Slumber, Hold
/// Person, Hold Monster and Hypnotism do not (PHB p.266).</item>
/// <item>The summoned-contact table (AlignmentProtectionRules.BlocksSummonedContactFrom; PHB p.266-267, p.249-250;
/// delegated RAW reading 2026-11-30 for the mirrored spells) and the ward's three effects apart: the bonuses by the
/// alignment match, the control block from any source, the contact block by the table.</item>
/// <item>Suppression (R15, PHB p.266): a control link and a charm under a ward of any alignment are suppressed (no
/// controller, no charm link, not counted by the combat-end predicate) and take hold again once the ward ends; a
/// Command Plants link is suppressed like a Command Undead one; a suppressed charm compels no save choice
/// (SpellSaveRules.IsHarmlessOrBeneficialTo) and is not an active charm (CharmRules.HasUnsuppressedCharm).</item>
/// <item>The summon barrier at the shared gate (AttackLegality.IsSummonBarredAttempt, Ward bar): a neutral summoned
/// creature's melee and natural attacks on a Protection from Evil target are refused, its ranged attack is not, and a good
/// summon or an unsummoned neutral creature is not refused (PHB p.266; owner 2026-10-29).</item>
/// <item>DC5: a creature under an active control link refuses to harm its controller (CharmRules.RefusesToHarm, the
/// attack gate's Charm bar) and keeps its team.</item>
/// <item>SPL-140: a control link takes the duration anchor current at its creation, ticks only at that count, runs out
/// and is removed (ControlWardRules.TickControlLink), passes to an heir with TurnDurations.Reanchor, and keeps ticking
/// while suppressed.</item>
/// </list>
/// Play mode only: CharacterController.Init needs Awake (TST-009).
/// </summary>
public static class ControlWardTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== CONTROL WARD TESTS ======");
        SpellDatabase.Init();

        CharacterController savedAnchor = TurnDurations.CurrentAnchor;
        try
        {
            TestControlFlagAudit();
            TestSummonedContactTable();
            TestWardEffectsApart();
            TestControlLinkSuppressedAndResumed();
            TestCharmSuppressedAndResumed();
            TestControllerRefusalKeepsTeam();
            TestControlLinkClock();
            TestSuppressionNote();
            TestSuppressedCharmCompelsNothing();
            TestSummonBarrierAtTheGate();
        }
        finally
        {
            TurnDurations.SetCurrentAnchor(savedAnchor);
            foreach (CharacterController c in _created)
                if (c != null)
                    Object.DestroyImmediate(c.gameObject);
            _created.Clear();
        }

        Debug.Log($"====== Control Ward Results: {_passed} passed, {_failed} failed ======");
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

    /// <summary>A level 5 human fighter of <paramref name="alignment"/> on <paramref name="team"/>, with a StatusEffectManager.</summary>
    private static CharacterController Create(string name, CharacterTeam team, Alignment alignment)
    {
        var go = new GameObject($"{name}_GO");
        var controller = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(name, 5, "Fighter", 14, 12, 12, 10, 10, 10, 5, 0, 0, 8, 1, 0, 6, 1, 30);
        stats.CharacterAlignment = alignment;
        controller.Init(stats, Vector2Int.zero, null, null);
        controller.SetTeam(team);
        if (controller.StatusEffectManager == null)
            go.AddComponent<StatusEffectManager>().Init(stats);
        _created.Add(controller);
        return controller;
    }

    private static ActiveSpellEffect Ward(CharacterController c, string spellId)
        => c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(spellId), "Ward Caster", 5);

    private static CommandUndeadEffectData Link(CharacterController controller, CharacterController controlled, string spellId, int rounds)
    {
        var link = new CommandUndeadEffectData { IsActive = true, DurationRemainingRounds = rounds, CasterLevel = 9, SourceSpellId = spellId, SourceName = spellId };
        link.SetCaster(controller);
        link.SetControlledUndead(controlled);
        controlled.ApplyCommandUndeadEffect(link);
        return link;
    }

    private static void TestControlFlagAudit()
    {
        string[] control = { SpellNames.CHARM_PERSON, SpellNames.CHARM_MONSTER, SpellNames.DOMINATE_PERSON, SpellNames.DOMINATE_ANIMAL,
            SpellNames.COMMAND_UNDEAD, SpellNames.COMMAND_PLANTS };
        string[] noControl = { SpellNames.SLEEP, SpellNames.DEEP_SLUMBER, SpellNames.HOLD_PERSON, SpellNames.HOLD_MONSTER, SpellNames.HYPNOTISM };
        foreach (string id in control)
            Assert(ControlWardRules.GrantsOngoingControl(id), $"{id} grants ongoing control: a ward suppresses it (PHB p.266)");
        foreach (string id in noControl)
            Assert(!ControlWardRules.GrantsOngoingControl(id), $"{id} grants no ongoing control: a ward does not touch it (PHB p.266)");
        Assert(!ControlWardRules.GrantsOngoingControl((string)null) && !ControlWardRules.GrantsOngoingControl("no_such_spell"),
            "No spell or an unknown id is no control spell");
    }

    private static void TestSummonedContactTable()
    {
        Assert(AlignmentProtectionRules.BlocksSummonedContactFrom(AlignmentProtectionType.Evil, Alignment.ChaoticEvil)
            && AlignmentProtectionRules.BlocksSummonedContactFrom(AlignmentProtectionType.Evil, Alignment.TrueNeutral)
            && !AlignmentProtectionRules.BlocksSummonedContactFrom(AlignmentProtectionType.Evil, Alignment.LawfulGood),
            "Protection from Evil keeps out every summoned creature that is not good (PHB p.266)");
        Assert(AlignmentProtectionRules.BlocksSummonedContactFrom(AlignmentProtectionType.Good, Alignment.NeutralGood)
            && !AlignmentProtectionRules.BlocksSummonedContactFrom(AlignmentProtectionType.Good, Alignment.TrueNeutral)
            && !AlignmentProtectionRules.BlocksSummonedContactFrom(AlignmentProtectionType.Good, Alignment.NeutralEvil),
            "Protection from Good keeps out good summoned creatures only (PHB p.267; delegated RAW reading 2026-11-30)");
        Assert(AlignmentProtectionRules.BlocksSummonedContactFrom(AlignmentProtectionType.Law, Alignment.LawfulNeutral)
            && !AlignmentProtectionRules.BlocksSummonedContactFrom(AlignmentProtectionType.Law, Alignment.TrueNeutral)
            && !AlignmentProtectionRules.BlocksSummonedContactFrom(AlignmentProtectionType.Law, Alignment.ChaoticNeutral),
            "Protection from Law keeps out lawful summoned creatures only (PHB p.267)");
        Assert(AlignmentProtectionRules.BlocksSummonedContactFrom(AlignmentProtectionType.Chaos, Alignment.ChaoticGood)
            && !AlignmentProtectionRules.BlocksSummonedContactFrom(AlignmentProtectionType.Chaos, Alignment.LawfulEvil),
            "Protection from Chaos keeps out chaotic summoned creatures only (PHB p.266)");
        Assert(!AlignmentProtectionRules.BlocksSummonedContactFrom(AlignmentProtectionType.None, Alignment.ChaoticEvil),
            "No ward keeps out nothing");
    }

    private static void TestWardEffectsApart()
    {
        CharacterController target = Create("CW_Warded", CharacterTeam.Player, Alignment.TrueNeutral);
        Assert(!ControlWardRules.IsWardedAgainstControl(target), "No ward: not warded against control");

        Ward(target, SpellNames.PROTECTION_FROM_GOOD);
        Assert(ControlWardRules.IsWardedAgainstControl(target, out string wardName) && !string.IsNullOrEmpty(wardName),
            "Protection from Good wards against control from any source (PHB p.266: regardless of alignment)", wardName);

        AlignmentProtectionBenefits vsNeutral = AlignmentProtectionRules.GetBenefitsAgainst(target, Alignment.TrueNeutral);
        AlignmentProtectionBenefits vsGood = AlignmentProtectionRules.GetBenefitsAgainst(target, Alignment.LawfulGood);
        AlignmentProtectionBenefits vsEvil = AlignmentProtectionRules.GetBenefitsAgainst(target, Alignment.ChaoticEvil);
        Assert(!vsNeutral.HasMatch && vsNeutral.DeflectionAcBonus == 0 && vsNeutral.ResistanceSaveBonus == 0,
            "Protection from Good: no bonus against a neutral source");
        Assert(vsGood.HasMatch && vsGood.DeflectionAcBonus == 2 && vsGood.ResistanceSaveBonus == 2,
            "Protection from Good: +2 deflection and +2 resistance against a good source");
        Assert(vsNeutral.BlocksMentalControl && vsGood.BlocksMentalControl && vsEvil.BlocksMentalControl,
            "Protection from Good blocks mental control from neutral, good and evil sources alike");
        Assert(vsGood.BlocksSummonedContact && !vsNeutral.BlocksSummonedContact && !vsEvil.BlocksSummonedContact,
            "Protection from Good keeps out a good summoned creature, not a neutral or evil one");
    }

    private static void TestControlLinkSuppressedAndResumed()
    {
        CharacterController enchanter = Create("CW_Enchanter", CharacterTeam.Enemy, Alignment.TrueNeutral);
        CharacterController hero = Create("CW_Hero", CharacterTeam.Player, Alignment.LawfulGood);
        Link(enchanter, hero, SpellNames.DOMINATE_PERSON, 100);

        Assert(ControlWardRules.ActiveController(hero) == enchanter && ControlWardRules.IsControlledBy(hero, enchanter),
            "An unwarded dominated hero obeys its controller");
        Assert(CombatEndRules.IsControlledByTeam(hero, CharacterTeam.Enemy, null), "The dominated hero is out of the party side (CORE-038)");

        ActiveSpellEffect ward = Ward(hero, SpellNames.PROTECTION_FROM_EVIL);
        Assert(ControlWardRules.ActiveController(hero) == null && !ControlWardRules.IsControlledBy(hero, enchanter),
            "A neutral caster's domination is suppressed by Protection from Evil (any source, PHB p.266)");
        Assert(ControlWardRules.HasSuppressedControlLink(hero) && hero.ActiveCommandUndeadEffect != null && hero.ActiveCommandUndeadEffect.IsActive,
            "Suppressed, not ended: the link stays on the hero");
        Assert(!CombatEndRules.IsControlledByTeam(hero, CharacterTeam.Enemy, null), "While suppressed, the hero counts for the party side");
        Assert(!CharmRules.RefusesToHarm(hero, enchanter), "While suppressed, the hero may attack the would-be controller");

        hero.StatusEffectManager.RemoveEffect(ward);
        Assert(ControlWardRules.ActiveController(hero) == enchanter && CombatEndRules.IsControlledByTeam(hero, CharacterTeam.Enemy, null),
            "The ward ends before the domination: the controller commands the hero again (R15, PHB p.266)");

        // Command Plants gives the same control as Command Undead (PHB p.211): the ward suppresses it alike.
        CharacterController druid = Create("CW_Druid", CharacterTeam.Enemy, Alignment.TrueNeutral);
        CharacterController treant = Create("CW_Plant", CharacterTeam.Player, Alignment.TrueNeutral);
        Link(druid, treant, SpellNames.COMMAND_PLANTS, 100);
        Assert(ControlWardRules.ActiveController(treant) == druid, "An unwarded commanded plant obeys its controller");
        ActiveSpellEffect plantWard = Ward(treant, SpellNames.PROTECTION_FROM_EVIL);
        Assert(ControlWardRules.ActiveController(treant) == null && ControlWardRules.HasSuppressedControlLink(treant)
            && ControlWardRules.HasSuppressedControl(treant, null),
            "A Command Plants link is suppressed by the ward, as a Command Undead one (PHB p.211, p.266)");
        treant.StatusEffectManager.RemoveEffect(plantWard);
        Assert(ControlWardRules.ActiveController(treant) == druid && !ControlWardRules.HasSuppressedControl(treant, null),
            "The ward ends: the commanded plant obeys again (R15)");
    }

    private static void TestCharmSuppressedAndResumed()
    {
        CharacterController charmer = Create("CW_Charmer", CharacterTeam.Enemy, Alignment.NeutralEvil);
        CharacterController victim = Create("CW_Charmed", CharacterTeam.Player, Alignment.TrueNeutral);
        var charmData = new CharmedConditionData { Caster = charmer, CasterName = charmer.Stats.CharacterName, RemainingRounds = 10, SourceSpellId = SpellNames.CHARM_PERSON };
        var byCharmPerson = new List<ConditionService.ActiveCondition>
        {
            new ConditionService.ActiveCondition { Type = CombatConditionType.Charmed, RemainingRounds = 10, Source = charmer, SourceId = SpellNames.CHARM_PERSON, Data = charmData }
        };
        var byDataOnly = new List<ConditionService.ActiveCondition>
        {
            new ConditionService.ActiveCondition { Type = CombatConditionType.Charmed, RemainingRounds = 10, Source = charmer, Data = charmData }
        };
        var byHarness = new List<ConditionService.ActiveCondition>
        {
            new ConditionService.ActiveCondition { Type = CombatConditionType.Charmed, RemainingRounds = 10, Source = charmer }
        };

        Assert(CombatEndRules.IsControlledByTeam(victim, CharacterTeam.Enemy, byCharmPerson), "An unwarded charmed hero is out of the party side");
        ActiveSpellEffect ward = Ward(victim, SpellNames.MAGIC_CIRCLE_AGAINST_LAW);
        Assert(!CombatEndRules.IsControlledByTeam(victim, CharacterTeam.Enemy, byCharmPerson)
            && !CombatEndRules.IsControlledByTeam(victim, CharacterTeam.Enemy, byDataOnly),
            "A Magic Circle against Law suppresses an evil caster's Charm Person (by the condition's id or the charm data's spell)");
        Assert(CombatEndRules.IsControlledByTeam(victim, CharacterTeam.Enemy, byHarness),
            "A Charmed condition with no source spell is not a suppressible charm");

        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            gm.ApplyCondition(victim, CombatConditionType.Charmed, 10, charmer, charmData, sourceNameOverride: "Charm Person",
                sourceCategory: "Spell", sourceId: SpellNames.CHARM_PERSON);
            Assert(victim.HasCondition(CombatConditionType.Charmed) && !CharmRules.IsCharmedBy(victim, charmer) && !CharmRules.RefusesToHarm(victim, charmer),
                "While warded, the charm link is off: the hero may attack its would-be charmer");
            victim.StatusEffectManager.RemoveEffect(ward);
            Assert(CharmRules.IsCharmedBy(victim, charmer) && CharmRules.RefusesToHarm(victim, charmer),
                "The ward ends before the charm: the charm link holds again (R15)");
            gm.RemoveCondition(victim, CombatConditionType.Charmed);
        }
        else
        {
            victim.StatusEffectManager.RemoveEffect(ward);
        }
        Assert(CombatEndRules.IsControlledByTeam(victim, CharacterTeam.Enemy, byCharmPerson), "Without the ward the charm counts again");
    }

    private static void TestControllerRefusalKeepsTeam()
    {
        CharacterController wizard = Create("CW_PartyWizard", CharacterTeam.Player, Alignment.TrueNeutral);
        CharacterController fighter = Create("CW_PartyFighter", CharacterTeam.Player, Alignment.TrueNeutral);
        CharacterController orc = Create("CW_Orc", CharacterTeam.Enemy, Alignment.ChaoticEvil);
        Link(wizard, orc, SpellNames.DOMINATE_PERSON, 100);

        Assert(orc.Team == CharacterTeam.Enemy, "A dominated foe keeps its side (DC5)");
        Assert(CharmRules.RefusesToHarm(orc, wizard) && !CharmRules.RefusesToHarm(orc, fighter),
            "The dominated foe refuses to harm its controller and no one else (DC5)");
        Legality vsController = AttackLegality.Check(orc, wizard, DirectAttackKind.Weapon, null, AttackLegalityChecks.Charm);
        Legality vsOther = AttackLegality.Check(orc, fighter, DirectAttackKind.Weapon, null, AttackLegalityChecks.Charm);
        Assert(!vsController.Ok && vsController.Bar == LegalityBar.Charm && vsOther.Ok,
            "The shared attack gate refuses its attack on the controller with the Charm bar", vsController.Reason);
        Assert(!string.IsNullOrEmpty(vsController.Reason) && vsController.Reason.Contains("controlled by"), "The refusal names the control link", vsController.Reason);

        Ward(orc, SpellNames.PROTECTION_FROM_CHAOS);
        Assert(!CharmRules.RefusesToHarm(orc, wizard), "A ward on the dominated foe suppresses the refusal too");
    }

    private static void TestControlLinkClock()
    {
        CharacterController caster = Create("CW_ClockCaster", CharacterTeam.Enemy, Alignment.TrueNeutral);
        CharacterController other = Create("CW_ClockOther", CharacterTeam.Enemy, Alignment.TrueNeutral);
        CharacterController heir = Create("CW_ClockHeir", CharacterTeam.Enemy, Alignment.TrueNeutral);
        CharacterController subject = Create("CW_ClockSubject", CharacterTeam.Player, Alignment.TrueNeutral);

        TurnDurations.SetCurrentAnchor(caster);
        CommandUndeadEffectData link = Link(caster, subject, SpellNames.COMMAND_UNDEAD, 2);
        TurnDurations.ClearCurrentAnchor();
        Assert(link.DurationAnchor == caster, "A control link takes the initiative count current at its creation as its anchor");

        System.Func<CharacterController, bool> atOther = a => TurnDurations.TicksAtCount(a, other);
        System.Func<CharacterController, bool> atCaster = a => TurnDurations.TicksAtCount(a, caster);
        Assert(ControlWardRules.TickControlLink(subject, atOther) == null && link.DurationRemainingRounds == 2,
            "Another creature's count does not tick the link");

        Ward(subject, SpellNames.PROTECTION_FROM_EVIL);
        Assert(ControlWardRules.TickControlLink(subject, atCaster) == null && link.DurationRemainingRounds == 1,
            "The caster's count ticks it, also while a ward suppresses it (the ward suppresses the control, not its duration)");

        int moved = TurnDurations.Reanchor(new List<CharacterController> { subject }, caster, heir);
        Assert(moved >= 1 && link.DurationAnchor == heir, "When the anchor leaves the order the link passes to the heir's count");

        CommandUndeadEffectData ended = ControlWardRules.TickControlLink(subject, a => TurnDurations.TicksAtCount(a, heir));
        Assert(ended == link && !link.IsActive && subject.ActiveCommandUndeadEffect == null && !caster.CommandedUndeadList.Contains(link),
            "The last round runs out: the link ends and leaves both creatures (SPL-140)");

        var unanchored = new CommandUndeadEffectData { IsActive = true, DurationRemainingRounds = 1, SourceSpellId = SpellNames.DOMINATE_PERSON };
        Assert(unanchored.DurationAnchor == null, "A link created outside any count has no anchor (it ticks at the round boundary)");
    }

    private static void TestSuppressionNote()
    {
        CharacterController target = Create("CW_NoteTarget", CharacterTeam.Player, Alignment.TrueNeutral);
        SpellData dominate = SpellDatabase.GetSpell(SpellNames.DOMINATE_PERSON);
        SpellData hold = SpellDatabase.GetSpell(SpellNames.HOLD_PERSON);
        Assert(ControlWardRules.SuppressionNote(target, dominate) == null && !ControlWardRules.WouldSuppress(target, dominate),
            "No ward: nothing is suppressed");
        Ward(target, SpellNames.PROTECTION_FROM_LAW);
        string note = ControlWardRules.SuppressionNote(target, dominate);
        Assert(ControlWardRules.WouldSuppress(target, dominate) && note != null && note.Contains("suppressed"),
            "Under a ward a Dominate Person takes hold suppressed, and says so", note);
        Assert(!ControlWardRules.WouldSuppress(target, hold) && ControlWardRules.SuppressionNote(target, hold) == null,
            "Hold Person is not suppressed by the ward (no ongoing control)");
    }

    private static void TestSuppressedCharmCompelsNothing()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            Assert(false, "TestSuppressedCharmCompelsNothing needs the scene's GameManager (Play mode)");
            return;
        }
        CharacterController charmer = Create("CW_SaveCharmer", CharacterTeam.Enemy, Alignment.ChaoticEvil);
        CharacterController hero = Create("CW_SaveHero", CharacterTeam.Player, Alignment.TrueNeutral);
        CharacterController cleric = Create("CW_SaveCleric", CharacterTeam.Player, Alignment.TrueNeutral);
        SpellData cure = SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS);
        var charmData = new CharmedConditionData { Caster = charmer, CasterName = charmer.Stats.CharacterName, RemainingRounds = 10, SourceSpellId = SpellNames.CHARM_PERSON };
        gm.ApplyCondition(hero, CombatConditionType.Charmed, 10, charmer, charmData, sourceNameOverride: "Charm Person",
            sourceCategory: "Spell", sourceId: SpellNames.CHARM_PERSON);
        try
        {
            Assert(CharmRules.HasUnsuppressedCharm(hero) && !SpellSaveRules.IsHarmlessOrBeneficialTo(hero, cleric, cure),
                "An unwarded charmed hero does not give up its save against its side's healing (compelled)");
            ActiveSpellEffect ward = Ward(hero, SpellNames.PROTECTION_FROM_GOOD);
            Assert(!CharmRules.HasUnsuppressedCharm(hero) && SpellSaveRules.IsHarmlessOrBeneficialTo(hero, cleric, cure),
                "Under a ward the charm is suppressed: the hero acts freely and gives up its save against its side's healing");
            Assert(ControlWardRules.HasSuppressedControl(hero, gm.GetActiveConditions(hero)),
                "The suppressed charm is recorded as suppressed control (the resumption log's test)");
            hero.StatusEffectManager.RemoveEffect(ward);
            Assert(CharmRules.HasUnsuppressedCharm(hero) && !ControlWardRules.HasSuppressedControl(hero, gm.GetActiveConditions(hero)),
                "The ward ends: the charm holds again (R15)");
        }
        finally
        {
            gm.RemoveCondition(hero, CombatConditionType.Charmed);
        }
    }

    private static void TestSummonBarrierAtTheGate()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            Assert(false, "TestSummonBarrierAtTheGate needs the scene's GameManager (Play mode)");
            return;
        }
        CharacterController warded = Create("CW_GateWarded", CharacterTeam.Player, Alignment.TrueNeutral);
        CharacterController neutralSummon = Create("CW_GateNeutralSummon", CharacterTeam.Enemy, Alignment.TrueNeutral);
        CharacterController goodSummon = Create("CW_GateGoodSummon", CharacterTeam.Enemy, Alignment.NeutralGood);
        CharacterController unsummoned = Create("CW_GateUnsummoned", CharacterTeam.Enemy, Alignment.TrueNeutral);
        Ward(warded, SpellNames.PROTECTION_FROM_EVIL);

        object neutralEntry = RegisterSummon(gm, neutralSummon);
        object goodEntry = RegisterSummon(gm, goodSummon);
        try
        {
            Legality natural = AttackLegality.Check(neutralSummon, warded, DirectAttackKind.Natural, null, AttackLegalityChecks.Ward);
            Assert(!natural.Ok && natural.Bar == LegalityBar.Ward,
                "A neutral summon's natural attack on a Protection from Evil target is refused at the gate (Ward bar; PHB p.266)", natural.Reason);
            Assert(!AttackLegality.Check(neutralSummon, warded, DirectAttackKind.Weapon, AttackIntent.ForMode(AttackMode.Melee), AttackLegalityChecks.Ward).Ok
                && !AttackLegality.Check(neutralSummon, warded, DirectAttackKind.Maneuver, AttackIntent.ForManeuver(SpecialAttackType.Grapple), AttackLegalityChecks.Ward).Ok,
                "Its melee attack and its grapple are refused too (the attempts the resolvers fail)");
            Assert(AttackLegality.IsSummonBarredAttempt(neutralSummon, warded, DirectAttackKind.Weapon, null),
                "With no intent, the AI's target filter reads the same refusal (an unarmed summon attacks in melee)");
            Assert(AttackLegality.Check(neutralSummon, warded, DirectAttackKind.Weapon, AttackIntent.ForMode(AttackMode.Ranged), AttackLegalityChecks.Ward).Ok,
                "A summon's ranged attack makes no bodily contact: not refused");
            Assert(AttackLegality.Check(neutralSummon, warded, DirectAttackKind.Maneuver, AttackIntent.ForManeuver(SpecialAttackType.Feint), AttackLegalityChecks.Ward).Ok,
                "A feint makes no bodily contact: not refused");
            Assert(AttackLegality.Check(goodSummon, warded, DirectAttackKind.Natural, null, AttackLegalityChecks.Ward).Ok,
                "A good summon is immune to Protection from Evil's barrier (PHB p.266)");
            Assert(AttackLegality.Check(unsummoned, warded, DirectAttackKind.Natural, null, AttackLegalityChecks.Ward).Ok,
                "A creature that was not summoned is not kept out");
        }
        finally
        {
            UnregisterSummon(gm, neutralEntry);
            UnregisterSummon(gm, goodEntry);
        }
        Assert(!gm.IsSummonedCreature(neutralSummon) && !gm.IsSummonedCreature(goodSummon), "The test's summons are unregistered");
    }

    private static System.Collections.IList ActiveSummons(GameManager gm)
        => typeof(GameManager).GetField("_activeSummons", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(gm) as System.Collections.IList;

    /// <summary>Registers <paramref name="summon"/> as an active summon of the scene's GameManager (reflection, as ProtectionFromAlignmentTests).</summary>
    private static object RegisterSummon(GameManager gm, CharacterController summon)
    {
        Type entryType = typeof(GameManager).GetNestedType("ActiveSummonInstance", BindingFlags.NonPublic);
        System.Collections.IList list = ActiveSummons(gm);
        if (entryType == null || list == null)
        {
            Assert(false, "Reflection found ActiveSummonInstance and _activeSummons");
            return null;
        }
        object entry = Activator.CreateInstance(entryType);
        entryType.GetField("Controller")?.SetValue(entry, summon);
        entryType.GetField("Caster")?.SetValue(entry, summon);
        entryType.GetField("RemainingRounds")?.SetValue(entry, 5);
        entryType.GetField("TotalDurationRounds")?.SetValue(entry, 5);
        list.Add(entry);
        Assert(gm.IsSummonedCreature(summon), $"{summon.Stats.CharacterName} is registered as a summoned creature");
        return entry;
    }

    private static void UnregisterSummon(GameManager gm, object entry)
    {
        if (entry != null)
            ActiveSummons(gm)?.Remove(entry);
    }
}
}
