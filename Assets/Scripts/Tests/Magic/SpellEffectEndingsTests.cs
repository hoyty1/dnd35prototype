#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Magic
{
/// <summary>
/// A spell's end ends all of it (gameplay loop step 27; SPL-058; PHB p.176, p.223). For every row of
/// <see cref="SpellEffectEndings"/> the spell is applied by the game's own handler, each field the row owns is seen to change, and
/// after the end the subject reads as before, whatever ended the spell: its removal, its time, a dispel, the rest's clearing, and a
/// second casting over a running one. A scan of the spell code finds every number and flag it writes on
/// <see cref="CharacterStats"/>, and one of the controller's records: each must have a row or stand below with the reason why not.
/// The seven cleric flags with a counter end with their tracked effect, not before it, and Divine Power never adds up (part 2).
/// Play only (a scene GameManager and grid).
/// </summary>
public static class SpellEffectEndingsTests
{
    private const string Effect = "the tracked effect applies and reverses it by itself (StatusEffectManager)";
    private const string Lasting = "a score, hit points or a state of the creature, no spell's flag";
    private const string Domain = "a domain power's, not a spell's";
    private const string Form = "part of the Alter Self form, which ActiveAlterSelf remembers and gives back";

    /// <summary>What the spell code writes on CharacterStats: the spell whose row ends it, or a reason why no row does.</summary>
    private static readonly Dictionary<string, string> StatsFields = new Dictionary<string, string>
    {
        ["HasteAttackBonus"] = SpellNames.HASTE, ["HasteACBonus"] = SpellNames.HASTE, ["HasteReflexBonus"] = SpellNames.HASTE,
        ["SlowAttackPenalty"] = SpellNames.SLOW, ["SlowACPenalty"] = SpellNames.SLOW, ["SlowReflexPenalty"] = SpellNames.SLOW, ["SlowSpeedMultiplier"] = SpellNames.SLOW,
        ["MagicVestmentACBonus"] = SpellNames.MAGIC_VESTMENT,
        ["ActiveProtectionFromArrowsEffect"] = SpellNames.PROTECTION_FROM_ARROWS, ["ActiveStoneskinEffect"] = SpellNames.STONESKIN,
        ["EntropicShieldActive"] = SpellNames.ENTROPIC_SHIELD, ["EntropicShieldCasterLevel"] = SpellNames.ENTROPIC_SHIELD,
        ["FireShieldActive"] = SpellNames.FIRE_SHIELD, ["FireShieldIsWarm"] = SpellNames.FIRE_SHIELD, ["FireShieldCasterLevel"] = SpellNames.FIRE_SHIELD, ["FireShieldDurationRounds"] = SpellNames.FIRE_SHIELD,
        ["SanctuaryActive"] = SpellNames.SANCTUARY, ["SanctuaryDC"] = SpellNames.SANCTUARY, ["SanctuaryCasterLevel"] = SpellNames.SANCTUARY, ["ActiveSanctuaryEffect"] = SpellNames.SANCTUARY,
        ["HideFromUndeadActive"] = SpellNames.HIDE_FROM_UNDEAD, ["HideFromUndeadDC"] = SpellNames.HIDE_FROM_UNDEAD, ["HideFromUndeadCasterLevel"] = SpellNames.HIDE_FROM_UNDEAD, ["ActiveHideFromUndeadEffect"] = SpellNames.HIDE_FROM_UNDEAD,
        ["RemoveFearMoraleBonus"] = SpellNames.REMOVE_FEAR,
        ["ShieldOtherProtectedActive"] = SpellNames.SHIELD_OTHER, ["ShieldOtherProtector"] = SpellNames.SHIELD_OTHER,
        ["ActiveDimensionalAnchorEffect"] = SpellNames.DIMENSIONAL_ANCHOR,
        ["DeathKnellActive"] = SpellNames.DEATH_KNELL, ["DeathKnellStrBonus"] = SpellNames.DEATH_KNELL, ["DeathKnellCLBonus"] = SpellNames.DEATH_KNELL, ["DeathKnellRoundsRemaining"] = SpellNames.DEATH_KNELL,
        ["SilenceActive"] = SpellNames.SILENCE, ["SilenceRoundsRemaining"] = SpellNames.SILENCE,
        ["AlignWeaponActive"] = SpellNames.ALIGN_WEAPON, ["AlignWeaponAlignment"] = SpellNames.ALIGN_WEAPON, ["AlignWeaponRoundsRemaining"] = SpellNames.ALIGN_WEAPON,
        ["PrayerActive"] = SpellNames.PRAYER, ["PrayerRoundsRemaining"] = SpellNames.PRAYER,
        ["DeathWardActive"] = SpellNames.DEATH_WARD, ["DeathWardRoundsRemaining"] = SpellNames.DEATH_WARD,
        ["DivinePowerActive"] = SpellNames.DIVINE_POWER, ["DivinePowerRoundsRemaining"] = SpellNames.DIVINE_POWER, ["DivinePowerStrBonus"] = SpellNames.DIVINE_POWER,
        ["DivinePowerTempHP"] = SpellNames.DIVINE_POWER, ["DivinePowerBABBonus"] = SpellNames.DIVINE_POWER,
        ["BaseAttackBonus"] = "raised by Divine Power, whose row takes DivinePowerBABBonus back; for a character with class levels neither shows (CHR-068)",
        ["FreedomOfMovementActive"] = SpellNames.FREEDOM_OF_MOVEMENT, ["FreedomOfMovementRoundsRemaining"] = SpellNames.FREEDOM_OF_MOVEMENT,
        ["SpellImmunityActive"] = SpellNames.SPELL_IMMUNITY, ["SpellImmunityRoundsRemaining"] = SpellNames.SPELL_IMMUNITY, ["SpellImmunitySpellId"] = SpellNames.SPELL_IMMUNITY,
        ["RepelVerminActive"] = SpellNames.REPEL_VERMIN, ["RepelVerminRoundsRemaining"] = SpellNames.REPEL_VERMIN,
        ["NeutralizePoisonImmunityActive"] = SpellNames.NEUTRALIZE_POISON, ["NeutralizePoisonImmunityRoundsRemaining"] = SpellNames.NEUTRALIZE_POISON,
        ["MagicStoneActive"] = SpellNames.MAGIC_STONE, ["MagicStoneCharges"] = SpellNames.MAGIC_STONE, ["MagicStoneCasterLevel"] = SpellNames.MAGIC_STONE,
        ["SpiritualWeaponActive"] = SpellNames.SPIRITUAL_WEAPON, ["SpiritualWeaponTarget"] = SpellNames.SPIRITUAL_WEAPON, ["SpiritualWeaponCasterLevel"] = SpellNames.SPIRITUAL_WEAPON, ["SpiritualWeaponRoundsRemaining"] = SpellNames.SPIRITUAL_WEAPON,
        ["ActiveAlterSelf"] = SpellNames.ALTER_SELF,

        ["ShieldOtherProtected"] = "the protector's side of Shield Other, ended by the subject's row (TestShieldOther)",
        ["ShieldOtherProtectorActive"] = "the protector's side of Shield Other, ended by the subject's row (TestShieldOther)",
        ["ShieldOfFaithDeflectionBonus"] = "an indicator that follows the best copy left (StatusEffectManager.RemoveEffect; ITM-001)",
        ["ImbueCaster"] = "Imbue with Spell Ability lasts until its spells are cast, whatever becomes of the tracked effect (PHB p.243); a dispel ends the link itself",
        ["ImbueTarget"] = "as ImbueCaster", ["ImbueWithSpellAbilityCasterActive"] = "as ImbueCaster", ["ImbueWithSpellAbilityTargetActive"] = "as ImbueCaster",
        ["ConsecrateActive"] = "the area's, taken away with it (GameManager_HolyAreas)", ["DesecrateActive"] = "the area's, taken away with it (GameManager_HolyAreas)",
        ["SpellACBonus"] = Effect, ["ShieldBonus"] = Effect, ["DeflectionBonus"] = Effect, ["SpellNaturalArmorEnhancementBonus"] = Effect,
        ["ResistanceSaveBonusFromSpells"] = Effect, ["CompetenceSaveBonusFromSpells"] = Effect, ["FearMoraleSaveBonusFromSpells"] = Effect,
        ["SpellRageACPenalty"] = Effect, ["FlySpellActive"] = Effect, ["DisguiseCompetenceBonus"] = Effect,
        ["STR"] = Lasting, ["DEX"] = Lasting, ["CON"] = Lasting, ["INT"] = Lasting, ["WIS"] = Lasting, ["CHA"] = Lasting,
        ["CurrentHP"] = Lasting, ["BonusMaxHP"] = Lasting, ["TempHP"] = Lasting, ["ExperiencePoints"] = Lasting, ["CharacterAlignment"] = Lasting,
        ["DeathCause"] = "a note beside a death, which goes when the creature lives again (CharacterController.OnHPStateChanged)",
        ["StrengthDomainBonusRounds"] = Domain, ["TemporarySTRBonus"] = Domain, ["DestructionSmiteActive"] = Domain, ["GreaterTurningActive"] = Domain,
        ["TravelDomainFreedomRounds"] = Domain, ["LuckRerollPending"] = Domain,
        ["NaturalArmorBonus"] = Form, ["BaseSpeed"] = Form, ["FlySpeedFeet"] = Form, ["FlyManeuverability"] = Form, ["IsTallCreature"] = Form, ["IsQuadruped"] = Form, ["IsExceptionallyStable"] = Form,
    };

    /// <summary>The records of single spells on the controller (its public Active...Effect properties): the spells whose row ends them, or a reason.</summary>
    private static readonly Dictionary<string, string[]> Records = new Dictionary<string, string[]>
    {
        ["ActiveDisguiseSelfEffect"] = new[] { SpellNames.DISGUISE_SELF },
        ["ActiveExpeditiousRetreatEffect"] = new[] { SpellNames.EXPEDITIOUS_RETREAT },
        ["ActiveSeeInvisibilityEffect"] = new[] { SpellNames.SEE_INVISIBLE },
        ["ActiveGlitterdustEffect"] = new[] { SpellNames.GLITTERDUST },
        ["ActiveHasteEffect"] = new[] { SpellNames.HASTE },
        ["ActiveSlowEffect"] = new[] { SpellNames.SLOW },
        ["ActiveFalseLifeEffect"] = new[] { SpellNames.FALSE_LIFE },
        ["ActiveSpectralHandEffect"] = new[] { SpellNames.SPECTRAL_HAND },
        ["ActiveAlignmentDetectionEffect"] = new[] { SpellNames.DETECT_CHAOS, SpellNames.DETECT_EVIL, SpellNames.DETECT_GOOD, SpellNames.DETECT_LAW, SpellNames.DETECT_UNDEAD },
    };

    private static readonly Dictionary<string, string> RecordsWithoutRow = new Dictionary<string, string>
    {
        ["ActiveInvisibilityEffect"] = Effect,
        ["ActiveMelfsAcidArrowEffect"] = "no tracked effect: it burns out by its own count",
        ["ActiveEnfeeblementEffect"] = "no tracked effect: it ends with its condition",
        ["ActiveTouchOfIdiocyEffect"] = "no tracked effect: it ends with its condition",
        ["ActiveBlindnessDeafnessEffect"] = "no tracked effect: it ends with its condition (SPL-523)",
        ["ActiveScareEffect"] = "no tracked effect: it stands for a condition with a duration of its own, and ends with it (step 29)",
        ["ActiveGhoulTouchEffect"] = "it stands for the Paralyzed condition, which has a duration of its own (CMB-034), and ends with it (step 29)",
        ["ActiveCommandUndeadEffect"] = "no tracked effect: the control link has a clock of its own (SPL-140)",
    };

    /// <summary>The rows whose spell keeps something in another place than those two.</summary>
    private static readonly HashSet<string> KeptElsewhere = new HashSet<string>
    {
        SpellNames.MAGE_ARMOR, SpellNames.GLOBE_OF_INVULNERABILITY, SpellNames.INVISIBILITY_PURGE, SpellNames.INVISIBILITY_SPHERE,
        SpellNames.MAGIC_CIRCLE_AGAINST_CHAOS, SpellNames.MAGIC_CIRCLE_AGAINST_EVIL, SpellNames.MAGIC_CIRCLE_AGAINST_GOOD, SpellNames.MAGIC_CIRCLE_AGAINST_LAW
    };

    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> Created = new List<CharacterController>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== SPELL EFFECT ENDINGS TESTS (SPL-058, gameplay loop step 27) ======");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Spell effect endings tests need Play mode with a scene GameManager and grid");
        }
        else
        {
            Random.State dice = Random.state;
            _ = AreaEffectManager.Instance; // it makes itself on first use, and a globe registers only with one that exists
            foreach (string id in SpellEffectEndings.SpellIds.OrderBy(x => x, StringComparer.Ordinal))
                Run(() => TestRow(gm, id));
            Run(TestEveryStatsFieldHasAnOwner);
            Run(TestEveryRecordHasAnOwner);
            Run(() => TestShieldOther(gm));
            Run(() => TestPrayerOfFriendAndFoe(gm));
            Run(() => TestRingOfFreedomOfMovement(gm));
            Run(() => TestNewerDetectionStays(gm));
            Run(() => TestNewerMagicCircleStays(gm));
            Run(TestWeakerMageArmorTakesOver);
            foreach (string id in CounterSpells)
                Run(() => TestEffectOwnsTheDuration(gm, id));
            Run(() => TestFoesPrayerHoldsNoFlag(gm));
            Run(() => TestDivinePowerNeverAddsUp(gm));
            Run(() => TestPotionOfHasteOverHaste(gm));
            Run(() => TestFalseLifeLeavesVampiricTouch(gm));
            Run(() => TestVampiricTouchAndTheRest(gm));
            Random.state = dice;
        }

        Debug.Log($"====== Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Run(Action test)
    {
        try
        {
            Random.InitState(27);
            test();
        }
        finally
        {
            ScenarioHooks.RollFilter = null;
            foreach (CharacterController c in Created)
            {
                if (c == null)
                    continue;
                c.StatusEffectManager?.RemoveAllEffects();
                EffectService.UnregisterEmanation(c);
            }
            TestHelpers.DestroyCharacters(Created.ToArray());
            Created.Clear();
        }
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

    private static CharacterController Make(string name, string cls, int x, CharacterTeam team = CharacterTeam.Player)
    {
        CharacterController c = TestHelpers.CreateCharacter(name: "Endings " + name, characterClass: cls, level: 7, con: 14, wis: 16, intelligence: 16, cha: 16, bab: 5, gridPosition: new Vector2Int(x, 0));
        Created.Add(c);
        c.SetTeam(team);
        c.Stats.EnsureMulticlassDataInitialized();
        if (c.Spellcasting == null)
            c.gameObject.AddComponent<SpellcastingComponent>().Init(c.Stats);
        (c.StatusEffectManager ?? c.gameObject.AddComponent<StatusEffectManager>()).Init(c.Stats);
        c.InventoryComp.CharacterInventory.RecalculateStats(); // bare hands from the start: an Alter Self form counts the gear anew
        return c;
    }

    private static SpellData Spell(string id) => SpellDatabase.GetSpell(id).Clone();

    /// <summary>Puts the spell on <paramref name="subject"/> through the code that a cast of it runs, short of the casting itself.</summary>
    private static void Cast(GameManager gm, string id, CharacterController caster, CharacterController subject, CharacterController foe)
    {
        SpellData spell = Spell(id);
        int rounds = SpellCastingHelper.CalculateDuration(spell, 7);
        switch (id)
        {
            case SpellNames.DEATH_KNELL: // on the caster, when the victim dies
                EffectService.ApplyDeathKnellBonus(subject, spell, 7, rounds, 6);
                return;
            case SpellNames.SILENCE:
                EffectService.ApplySilence(subject, spell, caster.Stats.CharacterName, 7, rounds);
                return;
            case SpellNames.ALIGN_WEAPON:
                EffectService.ApplyAlignWeapon(subject, spell, caster.Stats.CharacterName, 7, rounds, "Good");
                return;
            case SpellNames.GLITTERDUST: // an area
                subject.StatusEffectManager.AddEffect(spell, caster.Stats.CharacterName, 7);
                subject.ApplyGlitterdustEffect(rounds, caster, false);
                return;
            case SpellNames.ALTER_SELF: // the form is chosen in the cast
                subject.StatusEffectManager.RemoveEffectsBySpellId(id);
                subject.StatusEffectManager.AddEffect(spell, caster.Stats.CharacterName, 7);
                AlterSelfRules.Apply(subject, NPCDatabase.Get("lizardfolk"));
                return;
            case SpellNames.PRAYER: // a burst: one creature's share of it
                gm.Harness_ApplySpellBuff(caster, subject, spell);
                return;
            case SpellNames.SLOW: // several creatures, each with a save
                gm.ApplySlowedState(caster, subject, spell, caster.Stats.CharacterName, 7, rounds, rounds);
                return;
        }

        // Fire Shield and Disguise Self read their choice from the open cast. The subject casts by himself but for Shield Other:
        // many of the spells are for the caster alone.
        SpellCastRequest request = SpellCastRequest.ForUiPrebuilt(subject, spell, null, new CastSource());
        CastContext open = gm.BeginCast(request);
        try
        {
            open.Request.Choices.FireShieldWarm = true;
            open.Request.Choices.DisguiseRace = "Elf";
            CharacterController from = id == SpellNames.SHIELD_OTHER ? caster : subject;
            CharacterController at = id == SpellNames.SPIRITUAL_WEAPON ? foe : subject;
            if (!gm.Harness_RunSingleTargetHandler(from, at, spell))
                gm.Harness_ApplySpellBuff(from, at, spell, new SpellResult { Spell = spell, Success = true, AttackHit = true });
        }
        finally { gm.EndCast(open); }
    }

    /// <summary>Every public number, flag, text and reference of the subject's stats, the controller's records, and the areas round him.</summary>
    private static Dictionary<string, string> Read(CharacterController c)
    {
        var read = new Dictionary<string, string>();
        foreach (FieldInfo f in typeof(CharacterStats).GetFields(BindingFlags.Public | BindingFlags.Instance))
            read[f.Name] = Text(f.GetValue(c.Stats));
        foreach (PropertyInfo p in typeof(CharacterStats).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            Type t = p.PropertyType;
            if (p.CanRead && p.GetIndexParameters().Length == 0 && (t.IsPrimitive || t.IsEnum || t == typeof(string)))
                read[p.Name] = Text(p.GetValue(c.Stats));
        }
        foreach (PropertyInfo p in RecordProperties())
            read["record " + p.Name] = Text(p.GetValue(c));
        read["race shown"] = c.DisplayedRace;
        read["mage armor"] = c.Spellcasting.MageArmorActive + " " + c.Spellcasting.MageArmorACBonus;
        read["buffs listed"] = c.Spellcasting.ActiveBuffs.Count.ToString();
        read["tracked effects"] = c.StatusEffectManager.ActiveEffects.Count.ToString();
        read["ledger"] = c.Stats.Bonuses.Total(BonusTarget.AttackRoll) + " " + c.Stats.Bonuses.Total(BonusTarget.WeaponDamage) + " " + c.Stats.Bonuses.Total(BonusTarget.AllSaves) + " " + c.Stats.Bonuses.Total(BonusTarget.LandSpeedFeet);
        read["emanations"] = string.Join(",", EffectService.GetActiveEmanations().Where(e => e.CenterCreature == c && !e.ShouldRemove()).Select(e => e.SourceSpellId).OrderBy(x => x, StringComparer.Ordinal));
        read["globes"] = AreaEffectManager.HasInstance
            ? (AreaEffectManager.Instance.GetEffectsOfType<LesserGlobeOfInvulnerabilityAreaEffect>()?.Count(g => g != null && g.Caster == c) ?? 0).ToString() : "0";
        return read;
    }

    private static IEnumerable<PropertyInfo> RecordProperties()
        => typeof(CharacterController).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.Name.StartsWith("Active", StringComparison.Ordinal) && p.Name.EndsWith("Effect", StringComparison.Ordinal));

    private static string Text(object value)
    {
        if (value == null || (value is UnityEngine.Object o && o == null))
            return "none";
        if (value is string || value.GetType().IsPrimitive || value.GetType().IsEnum)
            return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        return value is ICollection items ? items.Count + " items" : value.GetType().Name;
    }

    private static string Differences(Dictionary<string, string> before, Dictionary<string, string> after)
        => string.Join("; ", before.Keys.Where(k => before[k] != after[k]).Select(k => $"{k}: {before[k]} -> {after[k]}"));

    /// <summary>Which places of <paramref name="id"/>'s own do not read differently from <paramref name="before"/>: "" while the spell runs in full.</summary>
    private static string NotRunning(string id, Dictionary<string, string> before, Dictionary<string, string> now)
    {
        IEnumerable<string> own = StatsFields.Where(f => f.Value == id).Select(f => f.Key)
            .Concat(Records.Where(r => r.Value.Contains(id)).Select(r => "record " + r.Key));
        if (id == SpellNames.MAGE_ARMOR)
            own = own.Append("mage armor");
        else if (id == SpellNames.GLOBE_OF_INVULNERABILITY)
            own = own.Append("globes");
        else if (KeptElsewhere.Contains(id))
            own = own.Append("emanations");
        string[] places = own.ToArray();
        return places.Length == 0 ? "no place is named for it" : string.Join(", ", places.Where(k => before[k] == now[k]));
    }

    private static void Dispel(GameManager gm, CharacterController dispeller, CharacterController subject)
    {
        ScenarioHooks.RollFilter = (sides, context, natural) => context == DispelMagicService.DispelCheckContext ? 20 : natural;
        try { gm.PerformTargetedDispel(dispeller, subject, 10); }
        finally { ScenarioHooks.RollFilter = null; }
    }

    // ── The rows ────────────────────────────────────────────────────────

    private static void TestRow(GameManager gm, string id)
    {
        // A cleric of 7th level is the subject: his base attack bonus is below his level, so Divine Power has something to add.
        CharacterController subject = Make("Subject", "Cleric", 1), caster = Make("Caster", "Wizard", 2);
        CharacterController foe = Make("Foe", "Fighter", 3, CharacterTeam.Enemy), dispeller = Make("Dispeller", "Sorcerer", 4);
        StatusEffectManager effects = subject.StatusEffectManager;
        ActiveSpellEffect Tracked() => effects.ActiveEffects.Find(e => e.Spell != null && e.Spell.SpellId == id);

        var ways = new (string Name, Action End)[]
        {
            ("its removal", () => effects.RemoveEffect(Tracked())),
            ("its time", () => { Tracked().RemainingRounds = 1; effects.TickAllEffects(); }),
            ("a dispel", () => Dispel(gm, dispeller, subject)),
            ("the rest's clearing", effects.RemoveAllEffects),
        };
        Dictionary<string, string> before = Read(subject);
        var faults = new List<string>();
        foreach ((string name, Action end) in ways)
        {
            if (name == "a dispel" && Spell(id).DurationType == DurationType.Instantaneous)
                continue; // Death Knell, whose timed part no dispel check looks at
            Cast(gm, id, caster, subject, foe);
            string missing = Tracked() == null ? "the tracked effect" : NotRunning(id, before, Read(subject));
            if (missing != "")
            {
                faults.Add($"(before {name}) does not run: {missing}");
                break;
            }
            end();
            string left = Differences(before, Read(subject));
            if (left != "")
            {
                faults.Add($"(after {name}) {left}");
                break;
            }
        }
        Assert(faults.Count == 0, $"{id}: nothing is left of it, whatever ends it", string.Join(" | ", faults));
        if (faults.Count > 0)
            return;

        // A round later the same spell again: the new copy replaces the running one, whose end must not take the new one's fields.
        Cast(gm, id, caster, subject, foe);
        Tracked().RemainingRounds--;
        Cast(gm, id, caster, subject, foe);
        string off = NotRunning(id, before, Read(subject));
        int copies = effects.ActiveEffects.Count(e => e.Spell != null && e.Spell.SpellId == id);
        effects.RemoveEffect(Tracked());
        string after = Differences(before, Read(subject));
        Assert(off == "" && copies == 1 && after == "", $"{id}: cast again while it runs, it runs once and ends whole", $"not running: {off}; {copies} copies; left: {after}");

        // The same spell from a potion or a staff, which adds the tracked effect alone (ITM-080): what runs goes on, and ends whole.
        // The item's copy replaces the running one, but for two spells whose bonus only their own code gives: there it runs beside it.
        bool beside = id == SpellNames.PRAYER || id == SpellNames.DEATH_KNELL;
        Cast(gm, id, caster, subject, foe);
        ActiveSpellEffect running = Tracked();
        running.RemainingRounds = 1;
        ActiveSpellEffect item = effects.AddEffect(Spell(id), "Item", 7, sideStateGoesOn: true);
        off = NotRunning(id, before, Read(subject));
        bool replaced = item != null && !effects.ActiveEffects.Contains(running);
        effects.RemoveAllEffects();
        after = Differences(before, Read(subject));
        Assert(off == "" && after == "" && item != null && replaced == !beside, $"{id}: a copy from an item takes nothing of the running one away, and its end ends all", $"replaced {replaced}; not running: {off}; left: {after}");
    }

    // ── Is every field somebody's? ──────────────────────────────────────

    private static void TestEveryStatsFieldHasAnOwner()
    {
        var write = new Regex(@"(?<![A-Za-z])_?[sS]tats\.([A-Z]\w*)\s*(=|\+=|-=)(?!=)\s*([^;]*)");
        var nothing = new HashSet<string> { "false", "null", "0", "0f", "1f" };
        var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts/Spell"), "*.cs", SearchOption.AllDirectories))
        {
            foreach (string line in File.ReadAllLines(file))
            {
                if (line.TrimStart().StartsWith("//", StringComparison.Ordinal))
                    continue;
                foreach (Match m in write.Matches(line))
                    if (m.Groups[2].Value != "=" || !nothing.Contains(m.Groups[3].Value.Trim()))
                        found[m.Groups[1].Value] = Path.GetFileName(file);
            }
        }
        Assert(found.Count > 60, "Control: the scan reads the spell code", $"({found.Count} fields)");
        Assert(found.Keys.All(StatsFields.ContainsKey), "Every field that spell code writes on CharacterStats has a row that ends it, or a reason why none does",
            "New: " + string.Join(", ", found.Where(f => !StatsFields.ContainsKey(f.Key)).Select(f => f.Key + " in " + f.Value)) + ". Give its spell a row in SpellEffectEndings.");
        Assert(StatsFields.Keys.All(found.ContainsKey), "The list names no field that spell code no longer writes", string.Join(", ", StatsFields.Keys.Where(f => !found.ContainsKey(f))));

        string[] spells = StatsFields.Values.Where(v => !v.Contains(" ")).Concat(Records.Values.SelectMany(v => v)).Concat(KeptElsewhere).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray();
        string[] rows = SpellEffectEndings.SpellIds.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert(spells.SequenceEqual(rows), "The spells named here are the rows of the table",
            $"no row: {string.Join(", ", spells.Except(rows))}; not named here: {string.Join(", ", rows.Except(spells))}");
    }

    private static void TestEveryRecordHasAnOwner()
    {
        string[] records = RecordProperties().Select(p => p.Name).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        string[] named = Records.Keys.Concat(RecordsWithoutRow.Keys).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert(records.SequenceEqual(named), "Every record of a spell on the controller has a row that ends it, or a reason why none does",
            $"new: {string.Join(", ", records.Except(named))}; gone: {string.Join(", ", named.Except(records))}");
    }

    // ── What one row cannot show ────────────────────────────────────────

    private static void TestShieldOther(GameManager gm)
    {
        CharacterController subject = Make("Warded", "Fighter", 1), protector = Make("Protector", "Cleric", 2);
        Cast(gm, SpellNames.SHIELD_OTHER, protector, subject, null);
        bool linked = protector.Stats.ShieldOtherProtectorActive && protector.Stats.ShieldOtherProtected == subject;
        subject.StatusEffectManager.RemoveAllEffects();
        Assert(linked && !protector.Stats.ShieldOtherProtectorActive && protector.Stats.ShieldOtherProtected == null && !subject.Stats.ShieldOtherProtectedActive,
            "Shield Other's end frees the protector too (PHB p.278)");
    }

    private static void TestPrayerOfFriendAndFoe(GameManager gm)
    {
        CharacterController subject = Make("Prayed for", "Fighter", 1), friend = Make("Friend", "Cleric", 2), foe = Make("Foe", "Cleric", 3, CharacterTeam.Enemy);
        Cast(gm, SpellNames.PRAYER, friend, subject, null);
        Cast(gm, SpellNames.PRAYER, foe, subject, null);
        List<ActiveSpellEffect> prayers = subject.StatusEffectManager.ActiveEffects.FindAll(e => e.Spell.SpellId == SpellNames.PRAYER);
        ActiveSpellEffect bonus = prayers.Find(e => e.AppliedAttackBonus > 0), penalty = prayers.Find(e => e.AppliedAttackBonus < 0);
        Assert(bonus != null && penalty != null && subject.Stats.PrayerActive, "Control: a friend's Prayer and a foe's run side by side (PHB p.264)", $"({prayers.Count})");
        if (bonus == null || penalty == null)
            return;
        subject.StatusEffectManager.RemoveEffect(penalty);
        bool flagKept = subject.Stats.PrayerActive;
        Cast(gm, SpellNames.PRAYER, foe, subject, null);
        subject.StatusEffectManager.RemoveEffect(bonus);
        Assert(flagKept && !subject.Stats.PrayerActive, "The end of the foe's Prayer leaves the friend's, and the friend's ends beside the foe's", $"({flagKept}, {subject.Stats.PrayerActive})");
    }

    // ── The seven cleric flags with a counter (part 2) ──────────────────

    private static readonly string[] CounterSpells =
    {
        SpellNames.PRAYER, SpellNames.DEATH_WARD, SpellNames.DIVINE_POWER, SpellNames.FREEDOM_OF_MOVEMENT, SpellNames.SPELL_IMMUNITY, SpellNames.REPEL_VERMIN, SpellNames.NEUTRALIZE_POISON
    };

    private static FieldInfo Field(string id, string ending)
        => typeof(CharacterStats).GetField(StatsFields.Single(f => f.Value == id && f.Key.EndsWith(ending, StringComparison.Ordinal)).Key);

    /// <summary>One round boundary for the subject's flags; the lines it writes.</summary>
    private static List<string> Boundary(CharacterController c)
    {
        var lines = new List<string>();
        EffectService.TickClericSpell3Durations(c, lines.Add);
        EffectService.TickClericSpell4Durations(c, lines.Add);
        return lines;
    }

    /// <summary>The tracked effect owns the duration and the counter mirrors it (PHB p.138, p.176): the round boundary ends nothing while the effect runs.</summary>
    private static void TestEffectOwnsTheDuration(GameManager gm, string id)
    {
        CharacterController subject = Make("Subject", "Cleric", 1), caster = Make("Caster", "Cleric", 2);
        FieldInfo flag = Field(id, "Active"), count = Field(id, "RoundsRemaining");
        bool On() => (bool)flag.GetValue(subject.Stats);
        int Count() => (int)count.GetValue(subject.Stats);
        ActiveSpellEffect Tracked() => subject.StatusEffectManager.ActiveEffects.Find(e => e.Spell.SpellId == id);

        Cast(gm, id, caster, subject, null);
        int full = Tracked().RemainingRounds;
        bool atCast = On() && Count() == full;
        Tracked().RemainingRounds = 3;
        List<string> first = Boundary(subject);
        bool mirrors = On() && Count() == 3;
        Tracked().RemainingRounds = 1;
        count.SetValue(subject.Stats, 1);
        List<string> last = Boundary(subject);
        bool stays = On() && Count() == 1;
        subject.StatusEffectManager.TickAllEffects(); // the caster's count comes up
        bool ended = !On() && Count() == 0 && Tracked() == null;
        int lines = first.Count + last.Count + Boundary(subject).Count;
        Assert(atCast && mirrors && stays && ended && lines == 0, $"{id}: the flag stands until the tracked effect ends, and its counter shows that effect's rounds",
            $"(cast {atCast}, mirrors {mirrors}, stays {stays}, ended {ended}, {lines} lines)");

        // A running copy that lasts longer is kept, and the counter shows its rounds, not the second casting's.
        Cast(gm, id, caster, subject, null);
        ActiveSpellEffect running = Tracked();
        running.RemainingRounds = full + 5;
        Cast(gm, id, caster, subject, null);
        bool kept = Tracked() == running && Count() == full + 5;
        subject.StatusEffectManager.RemoveAllEffects();
        Assert(kept && !On() && Count() == 0, $"{id}: cast again while a longer copy runs, the counter keeps that copy's rounds", $"(kept {kept}, {Count()})");

        // With no tracked effect the flag counts down alone and says when it ends; one without a count does not run out.
        flag.SetValue(subject.Stats, true);
        count.SetValue(subject.Stats, 2);
        int early = Boundary(subject).Count;
        bool between = On() && Count() == 1;
        int atEnd = Boundary(subject).Count;
        bool gone = !On() && Count() == 0;
        flag.SetValue(subject.Stats, true);
        int silent = Boundary(subject).Count;
        bool open = On();
        flag.SetValue(subject.Stats, false);
        Assert(between && early == 0 && gone && atEnd == 1 && open && silent == 0, $"{id}: a flag with no tracked effect counts down alone, and one without a count stays",
            $"({between}, {early}; {gone}, {atEnd}; {open}, {silent})");
    }

    /// <summary>A foe's Prayer is a penalty and holds no flag up: beside it a friend's flag that lost its effect still counts down (PHB p.264).</summary>
    private static void TestFoesPrayerHoldsNoFlag(GameManager gm)
    {
        CharacterController subject = Make("Prayed for", "Fighter", 1), foe = Make("Foe", "Cleric", 3, CharacterTeam.Enemy);
        Cast(gm, SpellNames.PRAYER, foe, subject, null);
        bool none = !subject.Stats.PrayerActive;
        subject.Stats.PrayerActive = true;
        subject.Stats.PrayerRoundsRemaining = 1;
        int lines = Boundary(subject).Count;
        Assert(none && lines == 1 && !subject.Stats.PrayerActive && subject.StatusEffectManager.HasEffect(SpellNames.PRAYER),
            "A foe's Prayer sets no flag and holds none up", $"({none}, {lines}, {subject.Stats.PrayerActive})");
    }

    /// <summary>Divine Power cast again while it runs is refreshed and never adds up (PHB p.172, p.224).</summary>
    private static void TestDivinePowerNeverAddsUp(GameManager gm)
    {
        CharacterController cleric = Make("Mighty", "Cleric", 1);
        StatusEffectManager effects = cleric.StatusEffectManager;
        Dictionary<string, string> before = Read(cleric);
        void Again() => Cast(gm, SpellNames.DIVINE_POWER, cleric, cleric, null);

        Again();
        ActiveSpellEffect running = effects.ActiveEffects.Find(e => e.Spell.SpellId == SpellNames.DIVINE_POWER);
        Dictionary<string, string> once = Read(cleric);
        bool gives = cleric.Stats.DivinePowerStrBonus == 6 && cleric.Stats.DivinePowerTempHP == 7 && cleric.Stats.DivinePowerBABBonus > 0;
        Again(); // as long as the running copy, which is kept
        string equal = Differences(once, Read(cleric));
        bool same = effects.ActiveEffects.Contains(running);
        effects.RemoveAllEffects();
        string left = Differences(before, Read(cleric));
        Assert(gives && same && equal == "" && left == "", "Divine Power cast again in the same round adds nothing and ends whole", $"(gives {gives}, kept {same}; added: {equal}; left: {left})");

        // A casting in force whose tracked effect is gone without its end: its bonuses are given back before the new ones come.
        Again();
        effects.ActiveEffects.Clear();
        Again();
        string twice = Differences(once, Read(cleric));
        effects.RemoveAllEffects();
        left = Differences(before, Read(cleric));
        Assert(twice == "" && left == "", "Divine Power over a casting with no tracked effect does not add up either", $"(added: {twice}; left: {left})");
    }

    /// <summary>A potion of Haste drunk while a Haste runs: its longer copy replaces the running one, whose +1s and extra attack go on until that copy ends (PHB p.172, p.239).</summary>
    private static void TestPotionOfHasteOverHaste(GameManager gm)
    {
        CharacterController fighter = Make("Drinker", "Fighter", 1), wizard = Make("Caster", "Wizard", 2);
        ItemData potion = ItemDatabase.CloneItem(ItemID.PotionHaste);
        Assert(potion != null, "Control: the store has a potion of Haste");
        if (potion == null)
            return;
        CharacterStats s = fighter.Stats;
        ActiveSpellEffect Tracked() => fighter.StatusEffectManager.ActiveEffects.Find(e => e.Spell.SpellId == SpellNames.HASTE);
        Cast(gm, SpellNames.HASTE, wizard, fighter, null);
        ActiveSpellEffect cast = Tracked();
        cast.RemainingRounds = 2;
        bool drunk = gm.Harness_ApplyItemSpell(fighter, potion);
        ActiveSpellEffect after = Tracked();
        Assert(drunk && after != null && after != cast && after.RemainingRounds > 2, "Control: the potion's longer copy replaces the running one", $"({drunk}, {after?.RemainingRounds})");
        Assert(s.HasteAttackBonus == 1 && s.HasteACBonus == 1 && s.HasteReflexBonus == 1 && fighter.HasHasteExtraAttack,
            "A hasted drinker keeps the +1 on attack rolls, armor class and Reflex saves and the extra attack", $"({s.HasteAttackBonus}, {s.HasteACBonus}, {s.HasteReflexBonus}, {fighter.HasHasteExtraAttack})");
        fighter.StatusEffectManager.RemoveEffect(after);
        Assert(s.HasteAttackBonus == 0 && s.HasteACBonus == 0 && s.HasteReflexBonus == 0 && !fighter.HasHasteExtraAttack, "... and loses them with the potion's copy");
    }

    /// <summary>Vampiric Touch keeps its points in False Life's record; they last their own hour (PHB p.298), whatever becomes of an older False Life.</summary>
    private static void TestFalseLifeLeavesVampiricTouch(GameManager gm)
    {
        CharacterController wizard = Make("Drainer", "Wizard", 1), dispeller = Make("Dispeller", "Sorcerer", 2);
        Cast(gm, SpellNames.FALSE_LIFE, wizard, wizard, null);
        int first = wizard.Stats.TempHP, drained = first + 5;
        wizard.ApplyFalseLifeEffect(FalseLifeEffectData.CreateGenericTempHP(SpellNames.VAMPIRIC_TOUCH, "Vampiric Touch", drained, 7, 600, wizard));
        Dispel(gm, dispeller, wizard);
        Assert(first > 0 && !wizard.StatusEffectManager.HasEffect(SpellNames.FALSE_LIFE) && wizard.Stats.TempHP == drained && wizard.ActiveFalseLifeEffect?.SourceSpellId == SpellNames.VAMPIRIC_TOUCH,
            "The end of False Life leaves the hit points a later Vampiric Touch drained", $"({first}, {drained}, {wizard.Stats.TempHP})");
    }

    private static void TestRingOfFreedomOfMovement(GameManager gm)
    {
        CharacterController subject = Make("Ring bearer", "Fighter", 1), caster = Make("Caster", "Cleric", 2);
        CharacterStats s = subject.Stats;
        s.RingGrantsFreedomOfMovement = s.FreedomOfMovementActive = true; // as Inventory sets them for the worn ring
        Cast(gm, SpellNames.FREEDOM_OF_MOVEMENT, caster, subject, null);
        subject.StatusEffectManager.RemoveAllEffects();
        bool afterSpell = s.FreedomOfMovementActive && s.FreedomOfMovementRoundsRemaining == 0;
        s.FreedomOfMovementRoundsRemaining = 1; // a flag with no tracked effect counts down alone
        EffectService.TickClericSpell4Durations(subject);
        Assert(afterSpell && s.FreedomOfMovementActive, "The spell's end leaves a worn ring's freedom of movement, by either clock");
    }

    private static void TestNewerDetectionStays(GameManager gm)
    {
        CharacterController cleric = Make("Detector", "Cleric", 1);
        Cast(gm, SpellNames.DETECT_EVIL, cleric, cleric, null);
        Cast(gm, SpellNames.DETECT_GOOD, cleric, cleric, null);
        cleric.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.DETECT_EVIL);
        Assert(cleric.ActiveAlignmentDetectionEffect != null && cleric.ActiveAlignmentDetectionEffect.SourceSpellId == SpellNames.DETECT_GOOD, "The end of an older detection leaves the newer one");
    }

    private static void TestNewerMagicCircleStays(GameManager gm)
    {
        CharacterController subject = Make("Center", "Fighter", 1), cleric = Make("Caster", "Cleric", 2);
        string Circle() => EffectService.GetMagicCircleOnCreature(subject)?.SourceSpellId ?? "none";
        Cast(gm, SpellNames.MAGIC_CIRCLE_AGAINST_EVIL, cleric, subject, null);
        Cast(gm, SpellNames.MAGIC_CIRCLE_AGAINST_GOOD, cleric, subject, null);
        subject.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.MAGIC_CIRCLE_AGAINST_EVIL);
        string first = Circle();
        subject.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.MAGIC_CIRCLE_AGAINST_GOOD);
        Assert(first == SpellNames.MAGIC_CIRCLE_AGAINST_GOOD && Circle() == "none", "The end of one magic circle leaves another round the same creature", $"({first}, {Circle()})");
    }

    /// <summary>Two copies of a spell that only gives a bonus run side by side (PHB p.172): the fields go with the last one.</summary>
    private static void TestWeakerMageArmorTakesOver()
    {
        CharacterController wizard = Make("Armored", "Wizard", 1);
        SpellData strong = Spell(SpellNames.MAGE_ARMOR);
        strong.BuffACBonus = 6;
        ActiveSpellEffect better = wizard.StatusEffectManager.AddEffect(strong, "Other", 7, durationRounds: 10);
        wizard.StatusEffectManager.AddEffect(Spell(SpellNames.MAGE_ARMOR), "Other", 7, durationRounds: 20);
        int both = wizard.Spellcasting.MageArmorACBonus;
        wizard.StatusEffectManager.RemoveEffect(better);
        SpellcastingComponent spells = wizard.Spellcasting;
        bool weaker = spells.MageArmorActive && spells.MageArmorACBonus == 4 && wizard.Stats.SpellACBonus == 4;
        wizard.StatusEffectManager.RemoveAllEffects();
        Assert(both == 6 && weaker && !spells.MageArmorActive && spells.MageArmorACBonus == 0 && wizard.Stats.SpellACBonus == 0,
            "Mage Armor's fields follow the copy that is left and go with the last one", $"({both}, {weaker}, {spells.MageArmorACBonus})");
    }

    /// <summary>Vampiric Touch's temporary hit points have a record and no tracked effect: the rest takes the record too, or it refuses the next casting's (SPL-484).</summary>
    private static void TestVampiricTouchAndTheRest(GameManager gm)
    {
        CharacterController wizard = Make("Drainer", "Wizard", 1), victim = Make("Victim", "Fighter", 2, CharacterTeam.Enemy);
        victim.Stats.CurrentHP = victim.Stats.TotalMaxHP;
        var scene = new List<CharacterController>(gm.PCs);
        gm.PCs.Clear();
        gm.PCs.Add(wizard);
        try
        {
            gm.Harness_RunSingleTargetHandler(wizard, victim, Spell(SpellNames.VAMPIRIC_TOUCH));
            int first = wizard.Stats.TempHP;
            gm.Harness_RestorePartyAfterCombat();
            bool gone = wizard.ActiveFalseLifeEffect == null && wizard.Stats.TempHP == 0;
            victim.Stats.CurrentHP = victim.Stats.TotalMaxHP;
            Random.InitState(27); // the same dice, so the same hit points: the old record would refuse them
            gm.Harness_RunSingleTargetHandler(wizard, victim, Spell(SpellNames.VAMPIRIC_TOUCH));
            Assert(first > 0 && gone && wizard.Stats.TempHP > 0, "The rest ends the record of Vampiric Touch's temporary hit points, and the next casting gives its own", $"({first}, {gone}, {wizard.Stats.TempHP})");
        }
        finally
        {
            gm.PCs.Clear();
            gm.PCs.AddRange(scene);
        }
    }
}
}
#endif
