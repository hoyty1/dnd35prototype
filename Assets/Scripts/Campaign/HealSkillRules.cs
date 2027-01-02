using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

/// <summary>
/// The Heal skill outside a fight (PHB p.75-76; gameplay loop step 34) and its one check, first aid's included, for any creature:
/// long-term care, a day's work for up to six patients, and the treatment of a disease. What they bring is read elsewhere: the care by
/// the night's rest (gameplay loop step 35), the treatment by the disease's next save (CharacterController.ProcessDiseaseEffectsDaily).
/// Poison and the wounds of caltrops and spikes are not treated yet (CHR-190).
/// </summary>
public static class HealSkillRules
{
    /// <summary>The DiceService contexts of the two checks (a test can force them).</summary>
    public const string CareContext = "Long-term care check", DiseaseContext = "Disease treatment check";

    public const int CareDc = 15, MostPatients = 6;

    /// <summary>Eight hours of light work, and ten minutes.</summary>
    public const int CareRounds = 8 * SpellDurationRules.RoundsPerHour, DiseaseRounds = 10 * SpellDurationRules.RoundsPerMinute;

    /// <summary>A healer's kit gives +2 on a Heal check, ten times (PHB p.130).</summary>
    public const int KitBonus = 2, KitUses = 10;

    // ── The check ───────────────────────────────────────────────────────

    public static bool IsKit(ItemData item) => item != null && item.KindId == ItemIDs.HEALERS_KIT;

    /// <summary>The kit <paramref name="healer"/> has with him, the most used one first, or null, also when he cannot handle any item, in a wild shape for one.</summary>
    public static ItemData KitOf(CharacterController healer)
        => GameManager.ItemManipulationConditionRefusal(healer) != null ? null : EquipmentActionRules.InventoryOf(healer)?.GeneralSlots.Where(i => IsKit(i) && i.CurrentCharges > 0).OrderBy(i => i.CurrentCharges).FirstOrDefault();

    /// <summary>The DC of first aid for <paramref name="patient"/>: who bleeds only needs less than who is dying.</summary>
    public static int FirstAidDcFor(CharacterController patient) => RecoveryRules.NeedsFirstAid(patient) ? GameManager.FirstAidDc : BleedingRules.HealCheckDc;

    /// <summary>What <paramref name="healer"/> adds to his roll against <paramref name="dc"/>, a kit he would use included: for a choice or a label, and it uses nothing up.</summary>
    public static int BonusAgainst(CharacterController healer, int dc)
    {
        int bonus = healer.Stats.GetSkillBonus("Heal");
        return bonus + (1 + bonus < dc && KitOf(healer) != null ? KitBonus : 0);
    }

    /// <summary>
    /// <paramref name="healer"/>'s Heal check against <paramref name="dc"/>, which the skill names and he knows. He takes 10 when he may and that is enough, else he rolls. His
    /// kit helps, and loses a use, when he could fail without it; using it is part of the check (delegated RAW reading 2027-01-02,
    /// RULES_COVERAGE 4.1: the book gives it no action of its own).
    /// </summary>
    public static int Check(CharacterController healer, int dc, bool mayTakeTen, string context, out bool withKit)
    {
        CharacterStats stats = healer.Stats;
        int bonus = stats.GetSkillBonus("Heal");
        ItemData kit = (mayTakeTen ? 10 : 1) + bonus < dc ? KitOf(healer) : null;
        withKit = kit != null;
        return Made(healer, kit, mayTakeTen && 10 + bonus + (withKit ? KitBonus : 0) >= dc, context);
    }

    private static int Made(CharacterController healer, ItemData kit, bool takeTen, string context)
    {
        if (kit != null)
            UseUp(healer, kit);
        return (takeTen ? healer.Stats.TakeTen("Heal") : healer.Stats.RollSkillCheck("Heal", context)) + (kit != null ? KitBonus : 0);
    }

    private static void UseUp(CharacterController healer, ItemData kit)
    {
        if (--kit.CurrentCharges > 0)
            return;
        EquipmentActionRules.InventoryOf(healer).RemoveItem(kit);
        GameManager.Instance?.CombatUI?.ShowCombatLog(CombatLogHelper.Info("🩹", $"{PartyLog.Who(healer)}'s healer's kit is used up."));
    }

    // ── Long-term care ──────────────────────────────────────────────────

    /// <summary>
    /// A day of <paramref name="healer"/>'s care for <paramref name="patients"/>, six at most and never himself: who of them heals twice as
    /// fast from it. One check for each.
    /// </summary>
    public static List<CharacterController> LongTermCare(CharacterController healer, IEnumerable<CharacterController> patients)
        => PatientsOf(healer, patients).Where(p => Check(healer, CareDc, true, CareContext, out _) >= CareDc).ToList();

    private static IEnumerable<CharacterController> PatientsOf(CharacterController healer, IEnumerable<CharacterController> patients)
        => patients.Where(p => p != null && p != healer && p.Stats != null && !p.IsDead && !p.Stats.IsDead).Distinct().Take(MostPatients);

    /// <summary>
    /// Why no care can be begun now, or null: it is work of the day, so its eight hours end by 22:00 (delegated RAW reading R25 of
    /// docs/designs/gameplay_loop.md): there is time for it after a day of three fights, not after one of four.
    /// </summary>
    public static string CareRefusal(CampaignClock clock)
        => clock.HourOfDay < CampaignClock.DawnHour || clock.HourOfDay >= CampaignClock.NightHour || clock.RoundsUntil(CampaignClock.NightHour) < CareRounds
            ? $"Long-term care takes 8 hours, and it is too late in the day for them ({CampaignClock.NightHour}:00 at the latest)." : null;

    /// <summary>
    /// The care as a task of the healer's (CampTasks.Start). Whoever it helps has the day of it in
    /// <see cref="CharacterController.LongTermCareDay"/>: that day's bed rest and the night after it heal twice as much (R28).
    /// One who became stable below 0 alone has been tended now: he loses nothing more and heals as others do (PHB p.146).
    /// </summary>
    public static CampTask CareTask(GameManager gm, CharacterController healer, IReadOnlyList<CharacterController> patients)
    {
        int day = gm.Campaign.Clock.Day;
        return new CampTask
        {
            Actor = healer,
            Rounds = CareRounds,
            Begin = () => CareRefusal(gm.Campaign.Clock) ?? WhyNoHealer(healer) ?? (PatientsOf(healer, patients).Any() ? null : "There is nobody to care for."),
            Finish = () =>
            {
                List<CharacterController> cared = LongTermCare(healer, patients);
                foreach (CharacterController patient in cared)
                {
                    patient.LongTermCareDay = day;
                    if (RecoveryRules.NeedsFirstAid(patient))
                        patient.Stabilize($"{PartyLog.Who(healer)}'s long-term care");
                }
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("🩹", $"{PartyLog.Who(healer)} gives long-term care: "
                    + (cared.Count == 0 ? "it helps nobody." : string.Join(", ", cared.Select(c => PartyLog.Who(c))) + " will heal twice as fast.")));
                return null;
            }
        };
    }

    private static string WhyNoHealer(CharacterController healer) => healer.Stats.CanAttemptSkill("Heal") ? null : healer.Stats.CharacterName + " cannot make a Heal check.";

    // ── A disease ───────────────────────────────────────────────────────

    /// <summary>What ails <paramref name="patient"/> that can be treated now: not what nobody has noticed yet, nor what has been treated since its last save.</summary>
    public static IEnumerable<ActiveDisease> Treatable(CharacterController patient)
        => patient.ActiveDiseases.Where(d => d != null && d.DiseaseData != null && !d.IsIncubating && !d.Treated);

    public static string TreatRefusal(CharacterController healer, CharacterController patient)
        => patient == null || patient.Stats == null || patient.IsDead || patient.Stats.IsDead ? "There is nobody to treat."
            : WhyNoHealer(healer) ?? (Treatable(patient).Any() ? null : $"{patient.Stats.CharacterName} has no disease that can be treated now.");

    /// <summary>
    /// The check of ten minutes' treatment stands in for the next save of each disease of his, if it is higher. The healer does not know the
    /// disease's DC, so nothing here depends on it: he takes 10 unless <paramref name="roll"/> says otherwise, and uses a kit if he has one
    /// (delegated RAW reading 2027-01-02, RULES_COVERAGE 4.1).
    /// </summary>
    public static void TreatDisease(CharacterController healer, CharacterController patient, bool roll = false)
    {
        foreach (ActiveDisease disease in Treatable(patient).ToList())
        {
            ItemData kit = KitOf(healer);
            bool withKit = kit != null;
            disease.HealCheck = Made(healer, kit, !roll, DiseaseContext);
            disease.Treated = true;
            GameManager.Instance?.CombatUI?.ShowCombatLog(CombatLogHelper.Info("🩹", $"{PartyLog.Who(healer)} treats {PartyLog.Who(patient)}'s {disease.DiseaseData.Name}: Heal {disease.HealCheck}{(withKit ? " with the healer's kit" : "")}, in the place of the next save if it is higher."));
        }
    }

    /// <summary>The treatment as a task of the healer's. The patient must have rested for the eight hours before it, which the caller knows.</summary>
    public static CampTask DiseaseTask(CharacterController healer, CharacterController patient, bool roll = false) => new CampTask
    {
        Actor = healer,
        Rounds = DiseaseRounds,
        Begin = () => TreatRefusal(healer, patient),
        Finish = () =>
        {
            string refusal = TreatRefusal(healer, patient); // he may have died of it meanwhile
            if (refusal == null)
                TreatDisease(healer, patient, roll);
            return refusal;
        }
    };
}
