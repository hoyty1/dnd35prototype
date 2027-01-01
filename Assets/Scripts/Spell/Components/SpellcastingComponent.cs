using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Manages spellcasting for a character: known/prepared spells, spell slots, and casting.
/// Attached to a character GameObject alongside CharacterController and InventoryComponent.
///
/// D&D 3.5e Spell Preparation System:
///   Both Wizards and Clerics use slot-based preparation.
///   Each slot holds ONE specific spell. The same spell can fill multiple slots.
///   Example: Level 3 wizard with 3 level-1 slots: [Magic Missile, Magic Missile, Shield]
///   Casting consumes a specific prepared slot. After rest, slots are restored.
///   0-level spells (cantrips, orisons) are spells per day like any other level: casting one spends its slot
///   (PHB p.31, p.35, p.55 tables; p.177 example; SPL-138).
///
///   Wizards prepare from their spellbook (limited selection).
///   Clerics prepare from the FULL list of cleric spells at each level.
///
/// D&D 3.5e Spell Slots at Level 3:
///   Wizard: 4/2+bonus/1+bonus (cantrips/1st/2nd)
///   Cleric: 4/2+1domain+bonus/1+1domain+bonus (cantrips/1st/2nd)
///
/// Bonus spell slots from ability score:
///   Wizard: INT modifier determines bonus slots
///   Cleric: WIS modifier determines bonus slots
///   Bonus = 1 extra slot per spell level where (ability mod >= spell level)
/// </summary>
public class SpellcastingComponent : MonoBehaviour
{
    /// <summary>Reference to the character stats.</summary>
    public CharacterStats Stats { get; private set; }

    /// <summary>List of all spells this character knows/has in spellbook.</summary>
    public List<SpellData> KnownSpells = new List<SpellData>();

    /// <summary>
    /// List of spells currently prepared for casting (backward compatibility).
    /// For both Wizards and Clerics, the primary system is SpellSlots.
    /// This list is synced from SpellSlots for UI and combat system backward compatibility.
    /// </summary>
    public List<SpellData> PreparedSpells { get; private set; } = new List<SpellData>();

    /// <summary>
    /// D&D 3.5e Spell Slots for both Wizards and Clerics.
    /// Each slot holds a specific spell and tracks whether it's been cast.
    /// Wizards fill slots from their spellbook. Clerics fill from the full cleric spell list.
    /// The same spell can be prepared in multiple slots.
    /// Casting a spell marks its slot used, 0-level slots included (SPL-138).
    /// </summary>
    public List<SpellSlot> SpellSlots { get; private set; } = new List<SpellSlot>();

    /// <summary>
    /// Spell slots remaining per spell level. Index = spell level.
    /// [0] = cantrip slots, [1] = 1st level slots, [2] = 2nd level slots, etc.
    /// Derived from SpellSlots for both Wizards and Clerics.
    /// </summary>
    public int[] SlotsRemaining;

    /// <summary>Maximum spell slots per level.</summary>
    public int[] SlotsMax;

    /// <summary>Active buffs from spells (spell ID → rounds remaining, -1 = permanent/long duration).</summary>
    public Dictionary<string, int> ActiveBuffs = new Dictionary<string, int>();

    /// <summary>Mage Armor AC bonus currently active.</summary>
    public int MageArmorACBonus { get; set; }

    /// <summary>Whether Mage Armor buff is currently active.</summary>
    public bool MageArmorActive { get; set; }

    /// <summary>
    /// D&D 3.5e Rule: Only one quickened spell per round.
    /// Tracks whether this character has already cast a quickened spell this round.
    /// Reset at the start of each new round (when PC1's turn begins after NPC turn).
    /// </summary>
    public bool HasCastQuickenedSpellThisRound { get; set; }


    // ========== HELD TOUCH SPELL CHARGE ==========
    /// <summary>Currently held melee touch spell charge (if any).</summary>
    public SpellData HeldTouchSpell { get; private set; }

    /// <summary>Metamagic data that was applied when the held touch spell was cast.</summary>
    public MetamagicData HeldTouchMetamagic { get; private set; }

    /// <summary>
    /// The caster's choices made when the held touch spell was cast (the energy type of a held Resist Energy or
    /// Protection from Energy; batch 11 step 15): a copy, which each delivery copies again. Null with no charge held.
    /// </summary>
    public CastChoices HeldTouchChoices { get; private set; }

    /// <summary>
    /// The caster level of a held charge from a spell-like ability (MM p.315: the stated level or the Hit Dice; batch 16
    /// step 15), which its delivery keeps (CastSource.SpellLikeCasterLevel on the HeldChargeDelivery source, read by
    /// CasterLevelRules.For); null for a spell's charge, whose delivery takes the caster's own caster level.
    /// </summary>
    public int? HeldTouchSpellLikeCasterLevel { get; private set; }

    /// <summary>Whether this character is currently holding a melee touch spell charge.</summary>
    public bool HasHeldTouchCharge => HeldTouchSpell != null;

    /// <summary>
    /// The caster's turn (CharacterController.TurnsStartedCount) whose casting comes with a touch of its own, or -1: set
    /// when the charge is held by a Discharge Later hold (its casting's touch not made yet, PHB p.140-141: in the round of
    /// casting the caster may touch, moving first if it likes), cleared when that touch is used or the charge ends. A
    /// charge kept by a missed touch in its casting round has used it (-1). Batch 12 step 18, SPL-156.
    /// </summary>
    public int HeldTouchCastingRoundTurn { get; private set; } = -1;

    /// <summary>
    /// True while the held charge's casting-round touch is unused and <paramref name="caster"/> is still in the turn it was
    /// cast in: delivering it then costs no action (PHB p.140-141; HeldChargeDeliveryRules). Every later touch is an attack.
    /// </summary>
    public bool IsCastingRoundTouchAvailable(CharacterController caster)
        => HeldTouchSpell != null && HeldTouchCastingRoundTurn >= 0 && caster != null && caster.TurnsStartedCount == HeldTouchCastingRoundTurn;

    /// <summary>The casting round's touch is used (a delivery made with it, hit or miss).</summary>
    public void UseCastingRoundTouch() => HeldTouchCastingRoundTurn = -1;
    /// <summary>Whether this character has any supported spellcasting ability.</summary>
    public bool CanCastSpells => UsesPreparedSlotSystem || IsSpontaneousCaster || IsPartialCaster;

    /// <summary>
    /// The first spontaneous class's casting data (the sorcerer's, else the bard's; <see cref="SpontaneousClasses"/>
    /// holds every one). Null for a caster with no spontaneous class (Wizard/Cleric/Druid).
    /// </summary>
    public SpontaneousCastingData SpontaneousData { get; private set; }

    /// <summary>
    /// Every spontaneous class's own casting data (batch 15 step 7, SPL-011): a Bard/Sorcerer has two, each with its own
    /// spells known, spells per day and key ability (PHB p.59: a multiclass character gains spells from all of its
    /// spellcasting classes and keeps track of which class it casts a spell as). In the order Sorcerer, Bard.
    /// </summary>
    public IReadOnlyList<SpontaneousCastingData> SpontaneousClasses => _spontaneousClasses;
    private readonly List<SpontaneousCastingData> _spontaneousClasses = new List<SpontaneousCastingData>();

    /// <summary>The spontaneous casting data of <paramref name="className"/>, or null when the caster has no such class.</summary>
    public SpontaneousCastingData GetSpontaneousData(string className)
    {
        if (string.IsNullOrWhiteSpace(className))
            return null;
        for (int i = 0; i < _spontaneousClasses.Count; i++)
        {
            SpontaneousCastingData d = _spontaneousClasses[i];
            if (d != null && d.IsInitialized && string.Equals(d.CasterClassName, className, System.StringComparison.OrdinalIgnoreCase))
                return d;
        }
        return null;
    }

    /// <summary>Whether this character uses the spontaneous casting system (Sorcerer, Bard) for at least one class.</summary>
    public bool IsSpontaneousCaster => SpontaneousData != null && SpontaneousData.IsInitialized;

    /// <summary>True when the caster has prepared slots (a wizard, cleric or druid class with slots built).</summary>
    public bool HasPreparedSlots => UsesPreparedSlotSystem && SpellSlots.Count > 0;

    /// <summary>
    /// Partial caster data for Ranger and Paladin (WIS-based, max 4th-level spells).
    /// Null for full casters and non-casters.
    /// </summary>
    public PartialCasterData PartialData { get; private set; }

    /// <summary>Whether this character uses the partial caster system (Ranger, Paladin).</summary>
    public bool IsPartialCaster => PartialData != null && PartialData.IsInitialized;

    /// <summary>
    /// The prepared casting classes in their fixed order (CasterClassRegistry's Prepared kind: wizard, cleric, druid and,
    /// since batch 15 step 10, the adept; R8, CHR-024): the classes that get slots, in the order Init builds them.
    /// </summary>
    internal static readonly string[] PreparedClassOrder = CasterClassRegistry.All
        .Where(c => c.Kind == CasterKind.Prepared).Select(c => c.ClassName).ToArray();

    /// <summary>True when <paramref name="stats"/> has a level of a prepared casting class (<see cref="PreparedClassOrder"/>).</summary>
    internal static bool HasPreparedCastingClass(CharacterStats stats)
        => stats != null && PreparedClassOrder.Any(c => stats.HasClass(c));

    private bool UsesPreparedSlotSystem => HasPreparedCastingClass(Stats);

    private string GetActivePreparedCasterClass(CharacterStats stats)
    {
        if (stats == null)
            return string.Empty;

        string currentClass = stats.CharacterClass ?? string.Empty;
        if (PreparedClassOrder.Any(c => string.Equals(currentClass, c, System.StringComparison.OrdinalIgnoreCase)))
            return currentClass;

        string[] preparedClasses = PreparedClassOrder;
        string best = string.Empty;
        int bestLevel = -1;
        for (int i = 0; i < preparedClasses.Length; i++)
        {
            int classLevel = stats.GetClassLevel(preparedClasses[i]);
            if (classLevel > bestLevel)
            {
                best = preparedClasses[i];
                bestLevel = classLevel;
            }
        }

        return bestLevel > 0 ? best : string.Empty;
    }

    private int GetActivePreparedCasterLevel(CharacterStats stats, string className)
    {
        if (stats == null || string.IsNullOrWhiteSpace(className))
            return 0;

        int classLevel = stats.GetClassLevel(className);
        return Mathf.Max(1, classLevel);
    }

    private readonly Dictionary<string, List<SpellData>> _knownSpellsByClass = new Dictionary<string, List<SpellData>>(System.StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int[]> _slotsMaxByClass = new Dictionary<string, int[]>(System.StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int[]> _slotsRemainingByClass = new Dictionary<string, int[]>(System.StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int[]> _regularSlotsMaxByClass = new Dictionary<string, int[]>(System.StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int[]> _domainSlotsMaxByClass = new Dictionary<string, int[]>(System.StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _preparedCasterClasses = new List<string>();
    private string _activePreparationClassName = string.Empty;

    public List<string> GetPreparedCasterClassNames()
    {
        if (_preparedCasterClasses.Count > 0)
            return new List<string>(_preparedCasterClasses);

        var result = new List<string>();
        if (Stats == null)
            return result;

        foreach (string className in PreparedClassOrder)
        {
            if (Stats.GetClassLevel(className) > 0) result.Add(className);
        }
        return result;
    }

    public bool HasPreparedCasterClass(string className)
    {
        if (string.IsNullOrWhiteSpace(className))
            return false;
        return GetPreparedCasterClassNames().Any(c => string.Equals(c, className, System.StringComparison.OrdinalIgnoreCase));
    }

    public bool HasPreparedSpellForClass(string className)
    {
        if (string.IsNullOrWhiteSpace(className))
            return false;

        return SpellSlots.Any(slot =>
            slot != null &&
            string.Equals(slot.CasterClassName, className, System.StringComparison.OrdinalIgnoreCase) &&
            slot.HasSpell &&
            !slot.DisabledByNegativeLevel);
    }

    public List<string> GetUnpreparedCasterClassNames()
    {
        List<string> result = new List<string>();
        foreach (string className in GetPreparedCasterClassNames())
        {
            if (!HasPreparedSpellForClass(className))
                result.Add(className);
        }

        return result;
    }

    public List<SpellData> GetKnownSpellsForClass(string className)
    {
        if (string.IsNullOrWhiteSpace(className))
            return new List<SpellData>();

        if (_knownSpellsByClass.TryGetValue(className, out List<SpellData> spells) && spells != null)
            return spells.Where(s => s != null).ToList();

        return KnownSpells.Where(s => s != null).ToList();
    }

    public List<SpellSlot> GetSlotsForClass(string className)
    {
        if (string.IsNullOrWhiteSpace(className))
            return new List<SpellSlot>();

        return SpellSlots
            .Where(s => s != null && string.Equals(s.CasterClassName, className, System.StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s.Level)
            .ThenBy(s => s.IsDomainSlot ? 2 : s.IsSpecialistSlot ? 1 : 0)
            .ToList();
    }

    public List<SpellSlot> GetSlotsForClassAtLevel(string className, int level)
    {
        return GetSlotsForClass(className)
            .Where(s => s.Level == level)
            .ToList();
    }

    public int[] GetSlotsMaxForClass(string className)
    {
        if (string.IsNullOrWhiteSpace(className))
            return new int[0];

        if (_slotsMaxByClass.TryGetValue(className, out int[] slots) && slots != null)
            return (int[])slots.Clone();

        return new int[0];
    }

    public int[] GetSlotsRemainingForClass(string className)
    {
        if (string.IsNullOrWhiteSpace(className))
            return new int[0];

        if (_slotsRemainingByClass.TryGetValue(className, out int[] slots) && slots != null)
            return (int[])slots.Clone();

        return new int[0];
    }

    public int GetMaxSpellSlotsAtLevelForClass(string className, int spellLevel)
    {
        if (string.IsNullOrWhiteSpace(className))
            return 0;

        if (!_regularSlotsMaxByClass.TryGetValue(className, out int[] regular) || regular == null)
            return 0;

        if (spellLevel < 0 || spellLevel >= regular.Length)
            return 0;

        return regular[spellLevel];
    }

    public int GetMaxDomainSlotsAtLevelForClass(string className, int spellLevel)
    {
        if (string.IsNullOrWhiteSpace(className))
            return 0;

        if (!_domainSlotsMaxByClass.TryGetValue(className, out int[] domain) || domain == null)
            return 0;

        if (spellLevel < 0 || spellLevel >= domain.Length)
            return 0;

        return domain[spellLevel];
    }

    private bool IsSpellKnownByClass(string className, SpellData spell)
    {
        if (spell == null || string.IsNullOrWhiteSpace(className))
            return false;

        List<SpellData> classKnown = GetKnownSpellsForClass(className);
        return classKnown.Any(s => s != null && s.SpellId == spell.SpellId);
    }

    public bool ClassKnowsAllSpells(string className)
    {
        if (string.IsNullOrWhiteSpace(className))
            return false;

        // A cleric, a druid and an adept prepare from their whole class list (PHB p.32, p.35; DMG p.108: "like a cleric").
        return string.Equals(className, "Cleric", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(className, "Druid", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(className, "Adept", System.StringComparison.OrdinalIgnoreCase);
    }

    public void ResetKnownSpellsForClass(string className, bool keepCantrips)
    {
        if (string.IsNullOrWhiteSpace(className))
            return;

        if (!_knownSpellsByClass.TryGetValue(className, out List<SpellData> classKnown) || classKnown == null)
            classKnown = new List<SpellData>();

        if (keepCantrips)
        {
            SpellDatabase.Init();
            classKnown = SpellDatabase.GetSpellsForClassAtLevel(className, 0)
                .Where(s => s != null)
                .GroupBy(s => s.SpellId)
                .Select(g => g.First())
                .ToList();
        }
        else
        {
            classKnown = new List<SpellData>();
        }

        _knownSpellsByClass[className] = classKnown;

        KnownSpells.Clear();
        foreach (var kvp in _knownSpellsByClass)
        {
            if (kvp.Value == null)
                continue;

            for (int i = 0; i < kvp.Value.Count; i++)
            {
                SpellData spell = kvp.Value[i];
                if (spell != null && !KnownSpells.Any(s => s != null && s.SpellId == spell.SpellId))
                    KnownSpells.Add(spell);
            }
        }
    }


    private void SyncDomainsFromStats()
    {
        Domains.Clear();
        if (Stats?.ChosenDomains == null)
            return;

        for (int i = 0; i < Stats.ChosenDomains.Count; i++)
        {
            string domain = Stats.ChosenDomains[i];
            if (!string.IsNullOrWhiteSpace(domain) && !Domains.Contains(domain))
                Domains.Add(domain);
        }

        if (Domains.Count > 0)
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: Domains loaded [{string.Join(", ", Domains)}]");
    }

    /// <summary>
    /// SpellIds selected during character creation.
    /// For Wizards: includes cantrips + 1st/2nd level spells for the spellbook.
    /// For Clerics: includes selected orisons only (higher-level spells are always available).
    /// If set before Init(), only these spells will be known (plus all higher-level Cleric spells).
    /// If null, all available spells are added (backwards compatibility).
    /// </summary>
    public List<string> SelectedSpellIds { get; set; }

    /// <summary>
    /// Legacy prepared spell ids (character creation data, NPC definitions). If set before Init() and
    /// <see cref="PreparedEntries"/> is not, they are read by id, not by position (batch 15 step 6, SPL-015:
    /// <see cref="PreparationPlan.EntriesFromIds"/>); empty strings are dropped. The slot each spell lands in is
    /// PreparationPlan's choice, whatever the list's order.
    /// </summary>
    public List<string> PreparedSpellSlotIds { get; set; }

    /// <summary>
    /// The spells to prepare, as entries (batch 15 step 6). Set before Init(); wins over <see cref="PreparedSpellSlotIds"/>.
    /// </summary>
    public List<PreparedSpellEntry> PreparedEntries { get; set; }

    /// <summary>
    /// What Init() does with the slots an explicit list (<see cref="PreparedEntries"/> or <see cref="PreparedSpellSlotIds"/>)
    /// leaves empty: <see cref="FillRule.LeaveOpen"/> by default (PC creation, PHB p.177-178), FillByPreference for NPCs.
    /// With no list every slot is filled by preference.
    /// </summary>
    public FillRule PreparationFillRule { get; set; } = FillRule.LeaveOpen;

    /// <summary>The report of the last preparation Init() or an Auto-prepare ran (placed, refused with a reason, filled).</summary>
    public PreparationReport LastPreparationReport { get; private set; }

    /// <summary>
    /// Cleric domain names for this character (e.g., "Good", "Healing").
    /// Derived from CharacterStats.ChosenDomains when available.
    /// </summary>
    public List<string> Domains { get; private set; } = new List<string>();

    /// <summary>Regular (non-domain) slots by spell level.</summary>
    private int[] _regularSlotsMax = new int[0];

    /// <summary>Domain slots by spell level (typically 1 at each level 1+ that the cleric can cast).</summary>
    private int[] _domainSlotsMax = new int[0];

    /// <summary>
    /// Initialize spellcasting for a character based on their class and level.
    /// Supports multiclass prepared casters by tracking slots/spells per class.
    /// </summary>
    public void Init(CharacterStats stats)
    {
        Stats = stats;
        SyncDomainsFromStats();
        SpellDatabase.Init();

        KnownSpells.Clear();
        PreparedSpells.Clear();
        SpellSlots.Clear();
        _knownSpellsByClass.Clear();
        _slotsMaxByClass.Clear();
        _slotsRemainingByClass.Clear();
        _regularSlotsMaxByClass.Clear();
        _domainSlotsMaxByClass.Clear();
        _preparedCasterClasses.Clear();

        // ── Spontaneous caster initialization (Sorcerer, Bard) ──
        // Must be done before prepared casters so SpontaneousData is available
        SpontaneousData = null;
        _spontaneousClasses.Clear();
        if (SpontaneousCastingData.IsSpontaneousCasterClass(stats))
        {
            InitSpontaneousCaster(stats);
        }

        // ── Partial caster initialization (Ranger, Paladin) ──
        PartialData = null;
        if (PartialCasterData.IsPartialCasterClass(stats))
        {
            InitPartialCaster(stats);
        }

        string[] classOrder = PreparedClassOrder;
        for (int i = 0; i < classOrder.Length; i++)
        {
            string className = classOrder[i];
            int classLevel = GetActivePreparedCasterLevel(stats, className);
            if (classLevel <= 0)
                continue;

            if (stats == null || stats.GetClassLevel(className) <= 0)
                continue;

            InitializePreparedCasterClass(className, classLevel);
            _preparedCasterClasses.Add(className);
        }

        _activePreparationClassName = _preparedCasterClasses.Count > 0
            ? _preparedCasterClasses[0]
            : string.Empty;

        // Preparation by entry (batch 15 step 6, SPL-015): explicit entries, else the legacy id list read by id (never by
        // index), placed by PreparationPlan's maximum matching for every prepared class; with neither, every slot is
        // filled by preference. The fill rule of an explicit list is the caller's: LeaveOpen for PC creation (and any
        // caller that sets none), FillByPreference for NPCs (GameManager.InitializeNPCFromDefinition).
        LastPreparationReport = null;
        if (_preparedCasterClasses.Count > 0)
        {
            List<PreparedSpellEntry> entries = PreparedEntries
                ?? (PreparedSpellSlotIds != null ? PreparationPlan.EntriesFromIds(PreparedSpellSlotIds) : null);
            FillRule rule = entries != null ? PreparationFillRule : FillRule.FillByPreference;
            LastPreparationReport = PreparationPlan.Apply(this, entries, rule);
        }

        ApplyNegativeLevelSlotLoss();
        SyncPreparedSpellsFromSlots();
        SyncPrimaryClassLegacyView();

        string classSummary = _preparedCasterClasses.Count > 0 ? string.Join("/", _preparedCasterClasses) : "None";
        if (IsSpontaneousCaster)
            classSummary = (classSummary == "None" ? "" : classSummary + "/") + SpontaneousData.CasterClassName;
        if (IsPartialCaster)
            classSummary = (classSummary == "None" ? "" : classSummary + "/") + PartialData.ClassName + "(partial)";
        Debug.Log($"[Spellcasting] {stats.CharacterName} ({classSummary}): {KnownSpells.Count} known, {PreparedSpells.Count} prepared, slots: {GetSlotSummary()}");

        if (_preparedCasterClasses.Count > 0)
            Debug.Log($"[Spellcasting] {stats.CharacterName} slot details: {GetSlotDetails()}");

        if (IsSpontaneousCaster)
            Debug.Log($"[Spellcasting] {stats.CharacterName} spontaneous: {SpontaneousData.GetDebugSummary()}");

        if (IsPartialCaster)
            Debug.Log($"[Spellcasting] {stats.CharacterName} partial caster: {PartialData.GetDebugSummary()}");
    }

    private void InitializePreparedCasterClass(string className, int level)
    {
        if (string.IsNullOrWhiteSpace(className))
            return;

        if (!_knownSpellsByClass.ContainsKey(className))
            _knownSpellsByClass[className] = new List<SpellData>();

        if (string.Equals(className, "Wizard", System.StringComparison.OrdinalIgnoreCase))
            InitWizard(level, className);
        else if (string.Equals(className, "Cleric", System.StringComparison.OrdinalIgnoreCase))
            InitCleric(level, className);
        else if (string.Equals(className, "Druid", System.StringComparison.OrdinalIgnoreCase))
            InitDruid(level, className);
        else if (string.Equals(className, "Adept", System.StringComparison.OrdinalIgnoreCase))
            InitAdept(level, className);
    }

    /// <summary>
    /// The first spontaneous casting class (the one whose spells per day SpontaneousData holds): the sorcerer, else the
    /// bard, or null. A Bard/Sorcerer has both (SpontaneousClasses; batch 15 step 7, SPL-011).
    /// </summary>
    private static string GetSpontaneousCasterClass(CharacterStats stats, out int classLevel)
    {
        classLevel = 0;
        List<string> classes = GetSpontaneousCasterClasses(stats);
        if (classes.Count == 0) return null;
        classLevel = stats.GetClassLevel(classes[0]);
        return classes[0];
    }

    /// <summary>The order the spontaneous classes' data is kept in (<see cref="SpontaneousClasses"/>).</summary>
    private static readonly string[] SpontaneousClassOrder = { "Sorcerer", "Bard" };

    /// <summary>Every spontaneous casting class <paramref name="stats"/> has a level in, in <see cref="SpontaneousClassOrder"/>.</summary>
    private static List<string> GetSpontaneousCasterClasses(CharacterStats stats)
    {
        var result = new List<string>();
        if (stats == null) return result;
        for (int i = 0; i < SpontaneousClassOrder.Length; i++)
        {
            if (stats.HasClass(SpontaneousClassOrder[i]) && stats.GetClassLevel(SpontaneousClassOrder[i]) > 0)
                result.Add(SpontaneousClassOrder[i]);
        }
        return result;
    }

    /// <summary>
    /// Spells known by class, set before Init() for a caster with two spontaneous classes (a Bard/Sorcerer; batch 15
    /// step 7, SPL-011): each class learns only its own list. Without an entry for a class, that class learns from
    /// <see cref="SelectedSpellIds"/> (<see cref="InitSpontaneousCaster"/>).
    /// </summary>
    public Dictionary<string, List<string>> SelectedSpellIdsByClass { get; set; }

    /// <summary>
    /// Initializes one SpontaneousCastingData per spontaneous class (batch 15 step 7, SPL-011; PHB p.59: each class has
    /// its own spells per day, spells known and key ability). Known spells come from <see cref="SelectedSpellIdsByClass"/>
    /// for a class that has an entry; else from <see cref="SelectedSpellIds"/>: with one spontaneous class every listed
    /// spell on its list (as before), with two a spell on one class's list only goes to that class, and a spell on both
    /// lists to the class with more room left among its spells known of that level (the sorcerer on a tie), so the flat
    /// list is never learned twice (delegated RAW reading, RULES_COVERAGE 4.1, 2026-11-30).
    /// </summary>
    private void InitSpontaneousCaster(CharacterStats stats)
    {
        if (stats == null) return;

        List<string> classes = GetSpontaneousCasterClasses(stats);
        foreach (string className in classes)
        {
            int classLevel = stats.GetClassLevel(className);
            if (classLevel <= 0) continue;

            // The class's own key ability, Charisma for the sorcerer and the bard, whatever the character's other classes
            // (PHB p.54, p.28, p.59; CHR-117): its score gives the bonus spells and the minimum score of each level (R2, R3).
            int keyScore = CasterClassRegistry.KeyScore(stats, className);
            var data = new SpontaneousCastingData();
            data.Initialize(className, classLevel, keyScore);
            _spontaneousClasses.Add(data);
        }
        if (_spontaneousClasses.Count == 0) return;
        SpontaneousData = _spontaneousClasses[0];

        // Known spells: per class when given, else from the flat creation list (SelectedSpellIds).
        var flat = new List<string>();
        if (SelectedSpellIds != null)
            flat.AddRange(SelectedSpellIds);
        foreach (SpontaneousCastingData data in _spontaneousClasses)
        {
            if (SelectedSpellIdsByClass != null && SelectedSpellIdsByClass.TryGetValue(data.CasterClassName, out List<string> own) && own != null)
            {
                foreach (string spellId in own)
                    LearnSpontaneousAtInit(data, spellId);
            }
        }
        foreach (string spellId in flat)
        {
            SpellData spell = SpellDatabase.GetSpell(spellId);
            if (spell == null) continue;
            SpontaneousCastingData home = null;
            int bestRoom = int.MinValue;
            foreach (SpontaneousCastingData data in _spontaneousClasses)
            {
                if (SelectedSpellIdsByClass != null && SelectedSpellIdsByClass.ContainsKey(data.CasterClassName))
                    continue; // that class's list was given
                int level = spell.GetSpellLevelFor(data.CasterClassName);
                if (level < 0) continue; // only spells on the class's own list
                int room = data.GetAvailableSlots(level);
                if (home == null || room > bestRoom)
                {
                    home = data;
                    bestRoom = room;
                }
            }
            if (home != null)
                LearnSpontaneousAtInit(home, spellId);
        }

        foreach (SpontaneousCastingData data in _spontaneousClasses)
        {
            if (data.GetAllKnownSpellIds().Count > 0)
                Debug.Log($"[Spellcasting] {stats.CharacterName}: Loaded {data.GetAllKnownSpellIds().Count} known spells for {data.CasterClassName} spontaneous casting.");
        }

        // Set up legacy SlotsMax/SlotsRemaining arrays for UI compatibility
        SlotsMax = SpontaneousData.GetSlotsMaxArray();
        SlotsRemaining = SpontaneousData.GetSlotsRemainingArray();
    }

    /// <summary>
    /// Learns <paramref name="spellId"/> into <paramref name="data"/> at its level on that class's list, if it is on it.
    /// It is kept by the spell's own id, also when a class alias names it ("daze_brd"): casting and level-ups ask for that one.
    /// </summary>
    private void LearnSpontaneousAtInit(SpontaneousCastingData data, string spellId)
    {
        SpellData spell = SpellDatabase.GetSpell(spellId);
        if (spell == null || data == null) return;

        // Only learn spells that are on this class's spell list
        int spellLevelForClass = spell.GetSpellLevelFor(data.CasterClassName);
        if (spellLevelForClass < 0) return;

        // A spell over the class's number of spells known of its level is not known at all (PHB p.28, p.54; SPL-531)
        if (!data.LearnSpell(spell.SpellId, spellLevelForClass) && !data.IsSpellKnown(spell.SpellId, spellLevelForClass)) return;

        // Also add to the shared KnownSpells list for UI compatibility
        if (!KnownSpells.Any(s => s != null && s.SpellId == spell.SpellId))
            KnownSpells.Add(spell);
    }

    /// <summary>
    /// Initialize partial caster system for Ranger/Paladin.
    /// Partial casters are prepared divine casters with WIS-based slots, max 4th-level spells.
    /// They begin casting at class level 4 (first actual slots at level 5 with sufficient WIS).
    /// </summary>
    private void InitPartialCaster(CharacterStats stats)
    {
        string className = null;
        int classLevel = 0;

        if (stats.IsRanger)
        {
            className = "Ranger";
            classLevel = stats.GetClassLevel("Ranger");
        }
        else if (stats.IsPaladin)
        {
            className = "Paladin";
            classLevel = stats.GetClassLevel("Paladin");
        }

        if (className == null || classLevel <= 0) return;

        // Wisdom, the ranger's and paladin's key ability (PHB p.44, p.48): bonus spells and the minimum score (R2, R3).
        int wisScore = CasterClassRegistry.KeyScore(stats, className);
        PartialData = new PartialCasterData();
        PartialData.Initialize(className, classLevel, wisScore);

        Debug.Log($"[Spellcasting] {stats.CharacterName}: Initialized {className} partial caster " +
                  $"(L{classLevel}, WIS {wisScore}). Highest spell level: {PartialData.GetHighestSpellLevel()}");
    }

    private void SyncPrimaryClassLegacyView()
    {
        if (_preparedCasterClasses.Count == 0)
        {
            SlotsMax = new int[0];
            SlotsRemaining = new int[0];
            _regularSlotsMax = new int[0];
            _domainSlotsMax = new int[0];
            return;
        }

        string className = _preparedCasterClasses[0];
        _activePreparationClassName = className;
        SlotsMax = GetSlotsMaxForClass(className);
        SlotsRemaining = GetSlotsRemainingForClass(className);
        _regularSlotsMax = _regularSlotsMaxByClass.TryGetValue(className, out int[] regular) ? (int[])regular.Clone() : new int[0];
        _domainSlotsMax = _domainSlotsMaxByClass.TryGetValue(className, out int[] domain) ? (int[])domain.Clone() : new int[0];
    }

    private void AddKnownSpellForClass(string className, SpellData spell)
    {
        if (string.IsNullOrWhiteSpace(className) || spell == null)
            return;

        if (!_knownSpellsByClass.TryGetValue(className, out List<SpellData> classKnown) || classKnown == null)
        {
            classKnown = new List<SpellData>();
            _knownSpellsByClass[className] = classKnown;
        }

        if (!classKnown.Any(s => s != null && s.SpellId == spell.SpellId))
            classKnown.Add(spell);

        if (!KnownSpells.Any(s => s != null && s.SpellId == spell.SpellId))
            KnownSpells.Add(spell);
    }

    private void AppendSpellSlotsForClass(string className)
    {
        int[] slotsMax = GetSlotsMaxForClass(className);
        if (slotsMax == null || slotsMax.Length == 0)
            return;

        // The extra slot per level is a specialist's school slot for a class with specialist slots (the wizard, PHB p.57)
        // and a domain slot otherwise (the cleric, PHB p.32); CasterClassRegistry says which (batch 15 step 3).
        CasterClassInfo casterInfo = CasterClassRegistry.Get(className);
        bool isWizardSpecialist = casterInfo != null && casterInfo.HasSpecialistSlots
            && Stats != null && Stats.IsWizardSpecialist;

        for (int spellLevel = 0; spellLevel < slotsMax.Length; spellLevel++)
        {
            int regularSlots = GetMaxSpellSlotsAtLevelForClass(className, spellLevel);
            int bonusSlots = GetMaxDomainSlotsAtLevelForClass(className, spellLevel);

            for (int i = 0; i < regularSlots; i++)
                SpellSlots.Add(new SpellSlot(spellLevel, isDomainSlot: false, casterClassName: className));

            for (int i = 0; i < bonusSlots; i++)
            {
                if (isWizardSpecialist)
                {
                    // Wizard specialist bonus slots: marked as specialist, not domain
                    SpellSlots.Add(new SpellSlot(spellLevel, isDomainSlot: false, casterClassName: className, isSpecialistSlot: true));
                }
                else
                {
                    // Cleric/Druid domain slots
                    SpellSlots.Add(new SpellSlot(spellLevel, isDomainSlot: true, casterClassName: className));
                }
            }
        }
    }

    /// <summary>
    /// Initialize Wizard spellcasting with D&D 3.5e slot-based preparation.
    /// Creates individual SpellSlot objects for each available slot.
    /// </summary>
    private void InitWizard(int level, string className = "Wizard")
    {
        int safeLevel = Mathf.Max(1, level);
        int[] slots = GetWizardSlotsForLevel(safeLevel);
        _slotsMaxByClass[className] = (int[])slots.Clone();
        _slotsRemainingByClass[className] = (int[])slots.Clone();
        _regularSlotsMaxByClass[className] = (int[])_regularSlotsMax.Clone();
        _domainSlotsMaxByClass[className] = (int[])_domainSlotsMax.Clone();
        AppendSpellSlotsForClass(className);

        Debug.Log($"[Spellcasting] {className} created {GetSlotsForClass(className).Count} spell slots at level {safeLevel}: {GetSlotArrayDebugString(slots)}");

        if (SelectedSpellIds != null && SelectedSpellIds.Count > 0)
        {
            int loadedCount = 0;
            foreach (string spellId in SelectedSpellIds)
            {
                SpellData spell = SpellDatabase.GetSpell(spellId);
                // On the Sor/Wiz list at any level (R5): Bestow Curse (Sor/Wiz 4, Clr 3) is a wizard spell (SPL-008).
                if (spell == null || !IsOnClassList(spell, "Wizard"))
                    continue;

                AddKnownSpellForClass(className, spell);
                loadedCount++;
            }
            Debug.Log($"[Spellcasting] {className} loaded {loadedCount} selected wizard spells into spellbook.");
        }
        else
        {
            // Always grant wizard cantrips.
            foreach (SpellData spell in SpellDatabase.GetSpellsForClassAtLevel("Wizard", 0))
                AddKnownSpellForClass(className, spell);

            bool hasOtherPreparedCaster = Stats != null &&
                ((Stats.GetClassLevel("Cleric") > 0) || (Stats.GetClassLevel("Druid") > 0));

            if (!hasOtherPreparedCaster)
            {
                // Backward-compatible fallback for single-class wizard initialization only.
                foreach (SpellData spell in SpellDatabase.GetSpellsForClassAtLevel("Wizard", 1)) AddKnownSpellForClass(className, spell);
                foreach (SpellData spell in SpellDatabase.GetSpellsForClassAtLevel("Wizard", 2)) AddKnownSpellForClass(className, spell);
                Debug.Log("[Spellcasting] Wizard: no spell selection found, added fallback level 1-2 spells for single-class initialization.");
            }
            else
            {
                Debug.Log("[Spellcasting] Wizard multiclass init: cantrips granted, higher-level spells must be learned via wizard progression.");
            }
        }
    }

    /// <summary>
    /// Initialize Cleric spellcasting with D&D 3.5e slot-based preparation.
    /// Clerics can prepare ANY cleric spell of appropriate level (no spellbook restriction).
    /// </summary>
    private void InitCleric(int level, string className = "Cleric")
    {
        int safeLevel = Mathf.Max(1, level);
        int[] slots = GetClericSlotsForLevel(safeLevel);
        _slotsMaxByClass[className] = (int[])slots.Clone();
        _slotsRemainingByClass[className] = (int[])slots.Clone();
        _regularSlotsMaxByClass[className] = (int[])_regularSlotsMax.Clone();
        _domainSlotsMaxByClass[className] = (int[])_domainSlotsMax.Clone();
        AppendSpellSlotsForClass(className);

        Debug.Log($"[Spellcasting] {className} created {GetSlotsForClass(className).Count} spell slots at level {safeLevel}: {GetSlotArrayDebugString(slots)}");

        if (SelectedSpellIds != null && SelectedSpellIds.Count > 0)
        {
            int loadedOrisons = 0;
            foreach (string spellId in SelectedSpellIds)
            {
                SpellData spell = SpellDatabase.GetSpell(spellId);
                if (spell != null && spell.IsAvailableFor("Cleric", 0))
                {
                    AddKnownSpellForClass(className, spell);
                    loadedOrisons++;
                }
            }
            Debug.Log($"[Spellcasting] {className} loaded {loadedOrisons} selected orisons.");
        }
        else
        {
            foreach (SpellData spell in SpellDatabase.GetSpellsForClassAtLevel("Cleric", 0)) AddKnownSpellForClass(className, spell);
            Debug.Log("[Spellcasting] Cleric: no orison selection found, added all orisons.");
        }

        // A cleric may prepare any spell of the cleric list (PHB p.32), so the whole list of every level of the slot
        // table is available, not only 1st and 2nd (CRE-062, SPL-041). Each spell at its cleric level (R5; batch 15
        // step 4, SPL-008): Blindness/Deafness (Sor/Wiz 2, Clr 3) is known from the 3rd-level list and prepared in a
        // 3rd-level slot, since slots read the cleric level.
        for (int spellLevel = 1; spellLevel < slots.Length; spellLevel++)
        {
            foreach (SpellData spell in SpellDatabase.GetSpellsForClassAtLevel("Cleric", spellLevel))
            {
                if (spell != null)
                    AddKnownSpellForClass(className, spell);
            }
        }
    }

    private void InitDruid(int level, string className = "Druid")
    {
        int safeLevel = Mathf.Max(1, level);
        int[] slots = GetDruidSlotsForLevel(safeLevel);
        _slotsMaxByClass[className] = (int[])slots.Clone();
        _slotsRemainingByClass[className] = (int[])slots.Clone();
        _regularSlotsMaxByClass[className] = (int[])_regularSlotsMax.Clone();
        _domainSlotsMaxByClass[className] = (int[])_domainSlotsMax.Clone();
        AppendSpellSlotsForClass(className);

        Debug.Log($"[Spellcasting] {className} created {GetSlotsForClass(className).Count} spell slots at level {safeLevel}: {GetSlotArrayDebugString(slots)}");

        if (SelectedSpellIds != null && SelectedSpellIds.Count > 0)
        {
            foreach (string spellId in SelectedSpellIds)
            {
                SpellData spell = SpellDatabase.GetSpell(spellId);
                if (spell != null)
                    AddKnownSpellForClass(className, spell);
            }
            Debug.Log($"[Spellcasting] {className} loaded {SelectedSpellIds.Count} selected spells.");
        }
        else
        {
            foreach (SpellData spell in SpellDatabase.GetSpellsForClassAtLevel("Druid", 0)) AddKnownSpellForClass(className, spell);
            foreach (SpellData spell in SpellDatabase.GetSpellsForClassAtLevel("Druid", 1)) AddKnownSpellForClass(className, spell);
            foreach (SpellData spell in SpellDatabase.GetSpellsForClassAtLevel("Druid", 2)) AddKnownSpellForClass(className, spell);
            // A druid may prepare any spell of the druid list of a level she can cast (PHB p.35), so the list of every
            // higher level of her slot table is available too (batch 15 step 3, SPL-041; the cleric's rule since CRE-062),
            // each spell at its druid level (R5; batch 15 step 4, SPL-008): Flame Strike is a druid's 4th-level spell.
            for (int spellLevel = 3; spellLevel < slots.Length; spellLevel++)
            {
                foreach (SpellData spell in SpellDatabase.GetSpellsForClassAtLevel("Druid", spellLevel))
                {
                    if (spell != null)
                        AddKnownSpellForClass(className, spell);
                }
            }
            Debug.Log($"[Spellcasting] Druid: no spell selection found, added all available spells (Lv0-{slots.Length - 1}).");
        }
    }

    /// <summary>
    /// The adept (R8; batch 15 step 10, CHR-024; DMG p.107-108): a prepared divine caster with Wisdom as its key ability
    /// that, like a cleric, chooses and prepares its spells from the whole adept list (AdeptSpellList, carried as the
    /// spells' "Adept" class entries): every listed spell of each level its table reaches is known. No spontaneous cure or
    /// inflict conversion (DMG p.108; CasterClassRegistry gives the adept none).
    /// </summary>
    private void InitAdept(int level, string className = "Adept")
    {
        int safeLevel = Mathf.Max(1, level);
        int[] slots = GetAdeptSlotsForLevel(safeLevel);
        _slotsMaxByClass[className] = (int[])slots.Clone();
        _slotsRemainingByClass[className] = (int[])slots.Clone();
        _regularSlotsMaxByClass[className] = (int[])_regularSlotsMax.Clone();
        _domainSlotsMaxByClass[className] = (int[])_domainSlotsMax.Clone();
        AppendSpellSlotsForClass(className);

        Debug.Log($"[Spellcasting] {className} created {GetSlotsForClass(className).Count} spell slots at level {safeLevel}: {GetSlotArrayDebugString(slots)}");

        for (int spellLevel = 0; spellLevel < slots.Length; spellLevel++)
        {
            foreach (SpellData spell in SpellDatabase.GetSpellsForClassAtLevel("Adept", spellLevel))
            {
                if (spell != null)
                    AddKnownSpellForClass(className, spell);
            }
        }
    }

    /// <summary>
    /// Re-initialize SpontaneousData for the character's current class level.
    /// This updates MaxSpellsKnownByLevel and spell slots without clearing
    /// already-learned spells (SpellsKnownByLevel is preserved by Initialize).
    /// Call after a level-up so the new level's spell caps are reflected.
    /// Spells already cast today stay cast, as a prepared caster's used slots do (RestoreSlotStateFromSnapshot): only the
    /// day's rest gives them back (PHB p.179; gameplay loop step 33).
    /// </summary>
    public void RefreshSpontaneousSlots()
    {
        if (Stats == null) return;
        if (!SpontaneousCastingData.IsSpontaneousCasterClass(Stats)) return;

        // Every spontaneous class, each with its own data (batch 15 step 7, SPL-011): a class gained at this level gets
        // new data; one already held keeps its known spells.
        foreach (string className in GetSpontaneousCasterClasses(Stats))
        {
            int classLevel = Stats.GetClassLevel(className);
            if (classLevel <= 0) continue;

            // The class's own key score (Charisma; CHR-117), as InitSpontaneousCaster reads it.
            int keyScore = CasterClassRegistry.KeyScore(Stats, className);

            SpontaneousCastingData data = GetSpontaneousData(className);
            if (data == null)
            {
                data = new SpontaneousCastingData();
                int at = 0;
                while (at < _spontaneousClasses.Count
                       && System.Array.IndexOf(SpontaneousClassOrder, _spontaneousClasses[at].CasterClassName) < System.Array.IndexOf(SpontaneousClassOrder, className))
                    at++;
                _spontaneousClasses.Insert(at, data);
            }

            // Re-initialize updates SlotsMax, SlotsRemaining, MaxSpellsKnownByLevel
            // but does NOT clear SpellsKnownByLevel, so existing known spells are preserved.
            int[] cast = new int[data.SlotsMax.Length]; // new data has cast nothing
            for (int i = 0; i < cast.Length; i++)
                cast[i] = Mathf.Max(0, data.SlotsMax[i] - data.SlotsRemaining[i]);
            data.Initialize(className, classLevel, keyScore);
            for (int i = 0; i < cast.Length; i++)
                data.SlotsRemaining[i] = Mathf.Max(0, data.SlotsMax[i] - cast[i]);

            Debug.Log($"[Spellcasting] RefreshSpontaneousSlots: {Stats.CharacterName} {className} L{classLevel} — " +
                $"MaxKnown={string.Join(",", data.MaxSpellsKnownByLevel)}");
        }
        if (_spontaneousClasses.Count == 0) return;
        SpontaneousData = _spontaneousClasses[0];

        // Update legacy arrays for UI compatibility
        SlotsMax = SpontaneousData.GetSlotsMaxArray();
        SlotsRemaining = SpontaneousData.GetSlotsRemainingArray();
    }

    public void RefreshSpellSlots()
    {
        if (Stats == null)
        {
            Debug.LogWarning("[Spellcasting] RefreshSpellSlots called with null Stats.");
            return;
        }

        // ── Spontaneous classes (Sorcerer, Bard): refresh their data, then the prepared classes of a multiclass caster
        //    (a Wizard/Sorcerer's wizard slots too; batch 15 step 7, SPL-011) ──
        if (SpontaneousCastingData.IsSpontaneousCasterClass(Stats))
        {
            RefreshSpontaneousSlots();
            if (!HasPreparedCastingClass(Stats))
                return;
        }

        if (!HasPreparedCastingClass(Stats))
        {
            Debug.Log($"[Spellcasting] RefreshSpellSlots skipped for non-prepared caster {Stats.CharacterClass}.");
            return;
        }

        string characterName = !string.IsNullOrWhiteSpace(Stats.CharacterName) ? Stats.CharacterName : gameObject.name;
        SyncDomainsFromStats();

        var previousSlots = SpellSlots
            .Where(slot => slot != null)
            .Select(slot => new SpellSlotSnapshot
            {
                ClassName = slot.CasterClassName,
                Level = slot.Level,
                PreparedSpell = slot.PreparedSpell,
                IsUsed = slot.IsUsed,
                DisabledByNegativeLevel = slot.DisabledByNegativeLevel,
                IsDomainSlot = slot.IsDomainSlot,
                IsSpecialistSlot = slot.IsSpecialistSlot
            })
            .ToList();

        var previousKnownByClass = new Dictionary<string, List<SpellData>>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in _knownSpellsByClass)
            previousKnownByClass[kvp.Key] = kvp.Value != null ? kvp.Value.Where(s => s != null).ToList() : new List<SpellData>();

        KnownSpells.Clear();
        PreparedSpells.Clear();
        SpellSlots.Clear();
        _knownSpellsByClass.Clear();
        _slotsMaxByClass.Clear();
        _slotsRemainingByClass.Clear();
        _regularSlotsMaxByClass.Clear();
        _domainSlotsMaxByClass.Clear();
        _preparedCasterClasses.Clear();

        string[] classOrder = PreparedClassOrder;
        for (int i = 0; i < classOrder.Length; i++)
        {
            string className = classOrder[i];
            int classLevel = GetActivePreparedCasterLevel(Stats, className);
            if (classLevel <= 0 || Stats.GetClassLevel(className) <= 0)
                continue;

            InitializePreparedCasterClass(className, classLevel);
            _preparedCasterClasses.Add(className);

            if (previousKnownByClass.TryGetValue(className, out List<SpellData> prevKnown) && prevKnown != null && prevKnown.Count > 0)
            {
                // A wizard's known list is his spellbook, restored as it was. A cleric or druid knows the whole list of
                // every level his table now reaches (PHB p.32, p.35), so the rebuilt list keeps the levels a level-up
                // added and gains the spells known before (a merge, not a replace: batch 15 step 3 review).
                IEnumerable<SpellData> merged = prevKnown;
                if (!string.Equals(className, "Wizard", System.StringComparison.OrdinalIgnoreCase)
                    && _knownSpellsByClass.TryGetValue(className, out List<SpellData> rebuilt) && rebuilt != null)
                    merged = rebuilt.Concat(prevKnown);
                _knownSpellsByClass[className] = merged
                    .Where(s => s != null)
                    .GroupBy(s => s.SpellId)
                    .Select(g => g.First())
                    .ToList();
            }
        }

        KnownSpells.Clear();
        foreach (var kvp in _knownSpellsByClass)
        {
            for (int i = 0; i < kvp.Value.Count; i++)
            {
                SpellData spell = kvp.Value[i];
                if (spell != null && !KnownSpells.Any(s => s != null && s.SpellId == spell.SpellId))
                    KnownSpells.Add(spell);
            }
        }

        RestoreSlotStateFromSnapshot(previousSlots);
        SyncPreparedSpellsFromSlots();
        ApplyNegativeLevelSlotLoss();
        SyncPrimaryClassLegacyView();

        Debug.Log($"[Spellcasting] Refresh complete for {characterName}: {GetSlotSummary()}");
    }

    /// <summary>
    /// The slots of <paramref name="className"/> at <paramref name="level"/> from the one table and bonus-spell rule
    /// (SpellSlotTables, BonusSpellRules; batch 15 step 3, SPL-041, CHR-116): per spell level up to the highest the class
    /// table gives, the table's number plus the bonus spells of the class's own key ability (CasterClassRegistry, R3),
    /// nothing at a level the key score does not reach (10 + the level, R2). Fills <see cref="_regularSlotsMax"/>
    /// (regular slots) and <see cref="_domainSlotsMax"/> (a cleric's domain slot, a specialist wizard's school slot, at
    /// each level that has a regular slot) and returns their sum per level.
    /// </summary>
    private int[] BuildPreparedClassSlots(string className, int level, bool extraSlotPerLevel, int extraFromLevel)
    {
        int safeLevel = Mathf.Max(1, level);
        int keyScore = CasterClassRegistry.KeyScore(Stats, className);
        int highest = SpellSlotTables.HighestSpellLevel(className, safeLevel);
        int length = Mathf.Max(1, highest + 1);

        _regularSlotsMax = new int[length];
        _domainSlotsMax = new int[length];
        for (int spellLevel = 0; spellLevel < length; spellLevel++)
        {
            _regularSlotsMax[spellLevel] = BonusSpellRules.SlotsFor(className, safeLevel, spellLevel, keyScore);
            // The extra slot comes at every level the caster can cast (PHB p.32 domain spells from 1st, p.57 the
            // specialty school at every level); a 0 entry with no bonus spell gives none.
            _domainSlotsMax[spellLevel] = extraSlotPerLevel && spellLevel >= extraFromLevel && _regularSlotsMax[spellLevel] > 0 ? 1 : 0;
        }

        int[] totalSlots = new int[length];
        for (int i = 0; i < length; i++)
            totalSlots[i] = _regularSlotsMax[i] + _domainSlotsMax[i];
        return totalSlots;
    }

    private int[] GetWizardSlotsForLevel(int level)
    {
        // PHB Table 3-18 p.55 with Intelligence bonus spells (Table 1-1) at every level the wizard casts (SPL-041, CHR-116).
        // A specialist gets one more slot of the specialty school at each level it can cast, 0 level included (PHB p.57),
        // fillable only with that school's spells (kept in _domainSlotsMax, marked specialist by AppendSpellSlotsForClass).
        bool isSpecialist = Stats != null && Stats.IsWizardSpecialist;
        BuildPreparedClassSlots("Wizard", level, isSpecialist, 0);

        // ── Ring of Wizardry bonus (DMG p.233) ──
        // Doubles arcane (regular) spell slots at the specified level.
        // Only affects levels the wizard can already cast (baseSlots > 0).
        // Does NOT double specialist/domain bonus slots (the ability bonus slots are still doubled, ITM-334).
        int wizardryBonusLevel = GetEquippedWizardryRingLevel();
        if (wizardryBonusLevel > 0 && wizardryBonusLevel < _regularSlotsMax.Length && _regularSlotsMax[wizardryBonusLevel] > 0)
        {
            int bonusSlots = _regularSlotsMax[wizardryBonusLevel]; // Double = add same amount again
            _regularSlotsMax[wizardryBonusLevel] += bonusSlots;
            Debug.Log($"[Spellcasting] Ring of Wizardry {wizardryBonusLevel}: doubled level-{wizardryBonusLevel} slots ({bonusSlots} → {_regularSlotsMax[wizardryBonusLevel]})");
        }

        int[] totalSlots = new int[_regularSlotsMax.Length];
        for (int i = 0; i < totalSlots.Length; i++)
            totalSlots[i] = _regularSlotsMax[i] + _domainSlotsMax[i];

        if (isSpecialist)
        {
            Debug.Log($"[Spellcasting] Wizard specialist ({Stats.WizardSpecialization.specializationSchool}) bonus slots: " +
                      string.Join(", ", _domainSlotsMax.Select((s, i) => $"L{i}={s}")));
        }

        return totalSlots;
    }

    /// <summary>
    /// Check if the owner has a Ring of Wizardry equipped and return the doubled spell level (1-4), or 0 if none.
    /// D&D 3.5e DMG p.233: Only affects arcane casters (Wizard, Sorcerer, Bard).
    /// Two rings of the same type don't stack (use highest).
    /// </summary>
    private int GetEquippedWizardryRingLevel()
    {
        if (Stats == null) return 0;

        // Only arcane casters benefit
        bool isArcane = CasterClassRegistry.All.Any(c => c.Tradition == SpellcastingType.Arcane && Stats.HasClass(c.ClassName));
        if (!isArcane) return 0;

        var owner = GetComponent<CharacterController>();
        if (owner == null) return 0;

        var invComp = owner.Inventory;
        if (invComp == null) return 0;
        var inv = invComp.GetInventory();
        if (inv == null) return 0;

        int highestLevel = 0;

        // Check both ring slots for highest wizardry level
        if (inv.LeftRingSlot != null && inv.LeftRingSlot.IsRing && inv.LeftRingSlot.RingWizardryLevel > 0)
            highestLevel = Mathf.Max(highestLevel, inv.LeftRingSlot.RingWizardryLevel);
        if (inv.RightRingSlot != null && inv.RightRingSlot.IsRing && inv.RightRingSlot.RingWizardryLevel > 0)
            highestLevel = Mathf.Max(highestLevel, inv.RightRingSlot.RingWizardryLevel);

        return highestLevel;
    }

    private int[] GetClericSlotsForLevel(int level)
    {
        // PHB Table 3-6 p.31 to 20th level (CHR-159) with Wisdom bonus spells (Table 1-1) on the regular slots, and one
        // domain slot at each spell level from 1st the cleric can cast (PHB p.32; the domain slot takes no bonus spell).
        int safeLevel = Mathf.Max(1, level);
        bool hasAnyDomains = Domains != null && Domains.Count > 0;
        int[] totalSlots = BuildPreparedClassSlots("Cleric", safeLevel, hasAnyDomains, 1);

        Debug.Log($"[Spellcasting] Calculating Cleric spell slots for level {safeLevel}");
        for (int spellLevel = 0; spellLevel < totalSlots.Length; spellLevel++)
        {
            if (totalSlots[spellLevel] <= 0)
                continue;

            int regular = GetMaxSpellSlotsAtLevel(spellLevel);
            int domain = GetMaxDomainSlotsAtLevel(spellLevel);
            Debug.Log($"[Spellcasting] Level {spellLevel}: {regular} regular slots");
            if (domain > 0)
                Debug.Log($"[Spellcasting] Level {spellLevel}: {domain} domain slot");
        }

        return totalSlots;
    }

    /// <summary>
    /// The adept's slots (R8; batch 15 step 10, CHR-024): DMG Table 4-2 p.107 with Wisdom bonus spells (Table 1-1; DMG
    /// p.108: a 0 entry gives only the bonus spells) and the Wisdom minimum of 10 + the spell level (DMG p.108). No domain
    /// or specialist slot.
    /// </summary>
    private int[] GetAdeptSlotsForLevel(int level)
    {
        return BuildPreparedClassSlots("Adept", level, false, 1);
    }

    private int[] GetDruidSlotsForLevel(int level)
    {
        // PHB Table 3-8 p.35 to 20th level (SPL-041; orisons are spells per day since SPL-138) with Wisdom bonus spells.
        return BuildPreparedClassSlots("Druid", level, false, 1);
    }

    private void InitializeSpellSlotCollection()
    {
        SpellSlots.Clear();
        if (SlotsMax == null)
            return;

        for (int spellLevel = 0; spellLevel < SlotsMax.Length; spellLevel++)
        {
            int regularSlots = GetMaxSpellSlotsAtLevel(spellLevel);
            int domainSlots = GetMaxDomainSlotsAtLevel(spellLevel);

            for (int i = 0; i < regularSlots; i++)
                SpellSlots.Add(new SpellSlot(spellLevel, isDomainSlot: false));

            // Keep domain slots last within each level for stable indexing and clear UI labeling.
            for (int i = 0; i < domainSlots; i++)
                SpellSlots.Add(new SpellSlot(spellLevel, isDomainSlot: true));
        }
    }

    private void RestoreSlotStateFromSnapshot(List<SpellSlotSnapshot> previousSlots)
    {
        if (previousSlots == null || previousSlots.Count == 0)
            return;

        var previousByClassLevel = previousSlots
            .GroupBy(s => $"{s.ClassName}|{s.Level}|{(s.IsDomainSlot ? "D" : s.IsSpecialistSlot ? "S" : "R")}")
            .ToDictionary(g => g.Key, g => g.ToList());

        var currentByClassLevel = SpellSlots
            .Where(s => s != null)
            .GroupBy(s => $"{s.CasterClassName}|{s.Level}|{(s.IsDomainSlot ? "D" : s.IsSpecialistSlot ? "S" : "R")}")
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var kvp in currentByClassLevel)
        {
            if (!previousByClassLevel.TryGetValue(kvp.Key, out List<SpellSlotSnapshot> previousGroup))
                continue;

            List<SpellSlot> currentGroup = kvp.Value;
            int sharedCount = Mathf.Min(currentGroup.Count, previousGroup.Count);
            for (int i = 0; i < sharedCount; i++)
            {
                SpellSlot current = currentGroup[i];
                SpellSlotSnapshot previous = previousGroup[i];

                current.PreparedSpell = previous.PreparedSpell;
                current.IsUsed = previous.IsUsed;
                current.DisabledByNegativeLevel = previous.DisabledByNegativeLevel;
            }
        }
    }

    private string GetSlotArrayDebugString(int[] slots)
    {
        if (slots == null || slots.Length == 0)
            return "none";

        var parts = new List<string>();
        for (int i = 0; i < slots.Length; i++)
            parts.Add($"L{i}={slots[i]}");

        return string.Join(", ", parts);
    }

    private sealed class SpellSlotSnapshot
    {
        public string ClassName;
        public int Level;
        public SpellData PreparedSpell;
        public bool IsUsed;
        public bool DisabledByNegativeLevel;
        public bool IsDomainSlot;
        public bool IsSpecialistSlot;
    }

    // ========== SPELL SLOT PREPARATION ==========

    /// <summary>
    /// The Auto-prepare of one class (the PC preparation screen's Auto-Prepare button; batch 15 step 6): its slots cleared
    /// and filled by preference (<see cref="PreparationPlan.Apply"/> with no entries, <see cref="FillRule.FillByPreference"/>),
    /// the rule an NPC's preparation uses. Each slot takes its class's spells of its level, cycling (a cleric's and a
    /// druid's functional spells first), a domain slot its domains' spells, a specialist slot its school's.
    /// </summary>
    public void AutoPrepareWizardSlots()
    {
        AutoPrepareWizardSlots("Wizard");
    }

    public void AutoPrepareWizardSlots(string className) => AutoPrepareClass(className);

    public void AutoPrepareClericSlots()
    {
        AutoPrepareClericSlots("Cleric");
    }

    public void AutoPrepareClericSlots(string className) => AutoPrepareClass(className);

    public void AutoPrepareDruidSlots()
    {
        AutoPrepareDruidSlots("Druid");
    }

    public void AutoPrepareDruidSlots(string className) => AutoPrepareClass(className);

    /// <summary>The Auto-prepare of <paramref name="className"/>'s slots (see <see cref="AutoPrepareWizardSlots()"/>).</summary>
    public PreparationReport AutoPrepareClass(string className)
    {
        if (Stats == null || string.IsNullOrWhiteSpace(className) || Stats.GetClassLevel(className) <= 0)
            return null;
        LastPreparationReport = PreparationPlan.Apply(this, null, FillRule.FillByPreference, className);
        return LastPreparationReport;
    }

    // ========== PREPARATION BY ENTRY (batch 15 step 6, SPL-015) ==========

    /// <summary>
    /// Why <paramref name="slot"/> does not take <paramref name="spell"/> (with <paramref name="metamagic"/>), or null when
    /// it does: the one slot rule <see cref="PreparationPlan"/>, PrepareSpellInSlot, PrepareSpellInSlotWithMetamagic and
    /// the PC preparation screen share. A plain spell: <see cref="SlotRefusal"/>. A metamagic spell (PHB p.88): no domain
    /// or specialist slot, on the slot's class list, its adjusted level at most the slot's, the alignment ban and the key
    /// score at the adjusted level. The domain and specialist refusal is the old metamagic-slot path's rule, kept as it
    /// was: PHB p.32, p.57 and p.88 do not state it, so it waits on the owner (SPL-343).
    /// </summary>
    internal string PreparationRefusal(SpellData spell, MetamagicData metamagic, SpellSlot slot)
    {
        if (spell == null || slot == null)
            return "no spell or slot";
        if (metamagic == null || !metamagic.HasAnyMetamagic)
            return SlotRefusal(spell, slot);

        if (slot.IsDomainSlot || slot.IsSpecialistSlot)
            return "a metamagic spell goes in no domain or specialist slot";
        if (!string.IsNullOrWhiteSpace(slot.CasterClassName) && !IsSpellKnownByClass(slot.CasterClassName, spell))
            return $"{spell.Name} is not in {slot.CasterClassName}'s available spell list";
        int baseLevel = SpellLevelForClass(spell, slot.CasterClassName);
        int effective = metamagic.GetEffectiveSpellLevel(baseLevel);
        if (effective > slot.Level)
            return $"{metamagic.GetDisplayName()} {spell.Name} (level {baseLevel}+{effective - baseLevel}={effective}) does not fit a level {slot.Level} slot";
        string ban = SpellAlignmentRules.Refusal(spell, Stats, slot.CasterClassName);
        if (ban != null)
            return ban;
        if (!CasterClassRegistry.KeyScoreAllows(Stats, slot.CasterClassName, effective))
            return KeyScorePrepareRefusal(spell, slot.CasterClassName, effective);
        return null;
    }

    /// <summary>
    /// The level <paramref name="spell"/> is prepared as in <paramref name="slot"/>: a metamagic spell's adjusted level
    /// (PHB p.88), a domain spell of the slot's level that level, else the spell's level for the slot's class (R5).
    /// <see cref="PreparationPlan"/> prefers slots of this level to higher ones (R4).
    /// </summary>
    internal int PreparedLevelFor(SpellData spell, MetamagicData metamagic, SpellSlot slot)
    {
        if (spell == null)
            return -1;
        if (metamagic != null && metamagic.HasAnyMetamagic)
            return metamagic.GetEffectiveSpellLevel(SpellLevelForClass(spell, slot != null ? slot.CasterClassName : null));
        return SpellLevelInSlot(spell, slot);
    }

    /// <summary>
    /// The preference candidates for an empty <paramref name="slot"/> (<see cref="FillRule.FillByPreference"/>; the DC1
    /// orders of NpcSpellLoadouts come with batch 15 step 8): a domain slot its domains' spells of its level, a specialist
    /// slot its school's spells of its level from the spellbook, any other slot its class's known spells of its level (a
    /// cleric's and a druid's functional spells first, as the old auto-preparation had it); each one a spell the slot
    /// takes (<see cref="CanPrepareInSlot"/>: the alignment ban and the key score included).
    /// </summary>
    internal List<SpellData> PreferenceCandidates(SpellSlot slot)
    {
        if (slot == null)
            return new List<SpellData>();
        string className = slot.CasterClassName;
        List<SpellData> list;
        if (slot.IsDomainSlot)
            list = GetAvailableDomainSpells(slot.Level);
        else if (slot.IsSpecialistSlot)
            list = GetAvailableSpecialistSpells(slot.Level);
        else
        {
            list = GetKnownSpellsForClass(className)
                .Where(s => s != null && SpellLevelForClass(s, className) == slot.Level) // R5
                .ToList();
            bool functionalFirst = string.Equals(className, "Cleric", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(className, "Druid", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(className, "Adept", System.StringComparison.OrdinalIgnoreCase);
            if (functionalFirst)
            {
                List<SpellData> functional = list.Where(s => !s.IsPlaceholder && CanPrepareInSlot(s, slot)).ToList();
                if (functional.Count > 0)
                    return functional;
            }
        }
        return list.Where(s => CanPrepareInSlot(s, slot)).ToList();
    }

    /// <summary>Puts <paramref name="spell"/> (with <paramref name="metamagic"/>) in <paramref name="slot"/>, recording a metamagic spell's class level.</summary>
    internal void PlaceInSlot(SpellSlot slot, SpellData spell, MetamagicData metamagic)
    {
        if (slot == null)
            return;
        if (metamagic != null && metamagic.HasAnyMetamagic)
        {
            slot.PrepareWithMetamagic(spell, metamagic);
            slot.BaseSpellLevel = SpellLevelForClass(spell, slot.CasterClassName);
        }
        else
        {
            slot.Prepare(spell);
        }
    }

    /// <summary>
    /// The lowest level from 1 to <paramref name="maxLevel"/> at which <paramref name="spell"/> is a domain spell of one of
    /// the cleric's domains, or -1. A domain slot takes a domain spell of its level or lower (DR5: PHB p.178 lets any
    /// slot hold a lower spell and PHB p.32 restricts only the list; delegated RAW reading, RULES_COVERAGE 4.1).
    /// </summary>
    private int DomainSpellLevelFor(SpellData spell, int maxLevel)
    {
        for (int level = 1; level <= maxLevel; level++)
        {
            if (IsDomainSpellForCharacter(spell, level))
                return level;
        }
        return -1;
    }

    private string KeyScorePrepareRefusal(SpellData spell, string className, int level)
    {
        CasterClassInfo info = CasterClassRegistry.Get(className);
        int score = CasterClassRegistry.KeyScore(Stats, className);
        string ability = info != null ? info.KeyAbility.ToString() : "its key ability";
        return $"a {className} needs {ability} {10 + level} to prepare a level-{level} spell ({spell.Name}) and has {score} (PHB p.8, p.178)";
    }

    /// <summary>
    /// True when the spell is the domain spell of <paramref name="domainLevel"/> of one of the cleric's domains. A domain
    /// slot of a level holds that level's domain spell (PHB p.32), whatever the spell's level on other lists: Identify
    /// (Sor/Wiz 1) is the Magic domain's 2nd-level spell and Resist Energy (Sor/Wiz 2) the Fire domain's 3rd (CRE-062).
    /// </summary>
    private bool IsDomainSpellForCharacter(SpellData spell, int domainLevel)
        => IsDomainSpellOf(spell, Domains, domainLevel);

    /// <summary>
    /// True when <paramref name="spell"/> is the domain spell of <paramref name="domainLevel"/> of one of
    /// <paramref name="domains"/> (PHB p.32): the domain slot's test, shared with the DMG casters' loadout builder
    /// (NpcSpellLoadoutBuilder, batch 15 step 8) so the two cannot drift apart.
    /// </summary>
    public static bool IsDomainSpellOf(SpellData spell, IList<string> domains, int domainLevel)
    {
        if (spell == null || spell.AvailableFor == null || domains == null || domains.Count == 0)
            return false;

        return spell.AvailableFor.Any(a =>
            a != null &&
            a.MatchesClass("Cleric") &&
            a.Level == domainLevel &&
            domains.Any(d => a.MatchesDomain(d)));
    }

    private bool IsValidSpellForSlot(SpellData spell, SpellSlot slot, bool logOnFailure)
    {
        string refusal = SlotRefusal(spell, slot);
        if (refusal != null && logOnFailure)
            Debug.LogWarning($"[Spellcasting] {refusal}.");
        return refusal == null;
    }

    /// <summary>
    /// Why <paramref name="slot"/> does not take <paramref name="spell"/> without metamagic, or null when it does (batch 15
    /// step 6: the slot rule of <see cref="PreparationPlan"/> and of every preparation path, PC and NPC alike):
    /// <list type="bullet">
    /// <item>a domain slot: a spell of one of the cleric's domains (PHB p.32; it need not be on the cleric list: Wall of
    /// Fire, Fire 4, CRE-062) at the slot's level or lower (DR5, delegated RAW reading, RULES_COVERAGE 4.1);</item>
    /// <item>any other slot: the spell's level for the slot's class (R5) at most the slot's (R4, PHB p.178), and on that
    /// class's list (the spellbook for a wizard); a specialist slot only its school (PHB p.57);</item>
    /// <item>the alignment ban of a cleric or druid (R6; PHB p.32, p.35; <see cref="SpellAlignmentRules"/>, CHR-078);</item>
    /// <item>the key score: 10 + the level the spell is prepared as (R2, PHB p.8; PHB p.178: a caster whose score fell
    /// still has the slots but fills them with lower spells; CHR-116).</item>
    /// </list>
    /// The cast's level (GetCastingSpellLevel, the save DC's SpellSaveDCRules.GetClassSpellLevel) takes the cleric-list
    /// level before the domain level, so a domain spell also on the cleric list at a lower level is cast at that level
    /// (Resist Energy, Clr 2, from a Fire 3 slot).
    /// </summary>
    private string SlotRefusal(SpellData spell, SpellSlot slot)
    {
        if (slot == null || spell == null)
            return null;

        if (slot.IsDomainSlot)
        {
            if (DomainSpellLevelFor(spell, slot.Level) < 1)
                return $"{spell.Name} is not a spell of any chosen domain of level {slot.Level} or lower for the domain slot Lv{slot.Level}";
        }
        else
        {
            int classLevel = SpellLevelForClass(spell, slot.CasterClassName);
            if (classLevel > slot.Level)
                return $"Cannot prepare level {classLevel} spell {spell.Name} in level {slot.Level} slot";
        }

        if (slot.IsSpecialistSlot && !IsSpecialistSchoolSpell(spell))
        {
            string school = Stats != null && Stats.IsWizardSpecialist ? Stats.WizardSpecialization.specializationSchool : "?";
            return $"{spell.Name} ({spell.School}) is not from specialist school ({school}) for specialist slot Lv{slot.Level}";
        }

        if (!slot.IsDomainSlot && !string.IsNullOrWhiteSpace(slot.CasterClassName) && !IsSpellKnownByClass(slot.CasterClassName, spell))
            return $"{spell.Name} is not available for {slot.CasterClassName} slots";

        string ban = SpellAlignmentRules.Refusal(spell, Stats, slot.CasterClassName);
        if (ban != null)
            return ban;

        int preparedAs = SpellLevelInSlot(spell, slot);
        if (!string.IsNullOrWhiteSpace(slot.CasterClassName) && !CasterClassRegistry.KeyScoreAllows(Stats, slot.CasterClassName, preparedAs))
            return KeyScorePrepareRefusal(spell, slot.CasterClassName, preparedAs);

        return null;
    }

    /// <summary>
    /// Returns true if the spell belongs to the wizard's specialist school.
    /// </summary>
    private bool IsSpecialistSchoolSpell(SpellData spell)
    {
        if (spell == null || Stats == null || !Stats.IsWizardSpecialist)
            return false;

        string specSchool = Stats.WizardSpecialization.specializationSchool;
        if (string.IsNullOrWhiteSpace(specSchool))
            return false;

        return string.Equals(spell.School, specSchool, System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Get available spells for specialist slots at a given level.
    /// Returns only spells from the wizard's specialization school that are in the spellbook.
    /// </summary>
    public List<SpellData> GetAvailableSpecialistSpells(int spellLevel)
    {
        if (Stats == null || !Stats.IsWizardSpecialist)
            return new List<SpellData>();

        string specSchool = Stats.WizardSpecialization.specializationSchool;
        List<SpellData> known = GetKnownSpellsForClass("Wizard");

        return known
            .Where(s => s != null && SpellLevelForClass(s, "Wizard") == spellLevel && // R5
                        string.Equals(s.School, specSchool, System.StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s.Name)
            .ToList();
    }

    /// <summary>
    /// Prepare a specific spell into a specific slot.
    /// For Wizards: spell must be in the spellbook. For Clerics: any cleric spell of matching level.
    /// Domain slots can only contain domain spells.
    /// </summary>
    public bool PrepareSpellInSlot(int slotIndex, SpellData spell)
    {
        if (slotIndex < 0 || slotIndex >= SpellSlots.Count) return false;
        var slot = SpellSlots[slotIndex];

        if (!IsValidSpellForSlot(spell, slot, logOnFailure: true))
            return false;

        // Enforce class-specific availability (wizard spellbook vs class full-list casters); a domain slot's spell was
        // checked against the domains above (PHB p.32).
        if (spell != null && !slot.IsDomainSlot && !string.IsNullOrWhiteSpace(slot.CasterClassName) && !IsSpellKnownByClass(slot.CasterClassName, spell))
        {
            Debug.LogWarning($"[Spellcasting] {spell.Name} is not in {slot.CasterClassName}'s available spell list!");
            return false;
        }

        slot.Prepare(spell);
        SyncSlotsRemainingFromSpellSlots();
        SyncPreparedSpellsFromSlots();
        return true;
    }

    /// <summary>
    /// Prepare a spell with metamagic into a specific slot (prepared casters only).
    /// D&D 3.5e PHB p.88: The metamagic-enhanced spell occupies a slot of the effective level.
    /// The base spell level + metamagic adjustment must equal the slot level.
    /// </summary>
    public bool PrepareSpellInSlotWithMetamagic(int slotIndex, SpellData spell, MetamagicData metamagic)
    {
        if (slotIndex < 0 || slotIndex >= SpellSlots.Count) return false;
        var slot = SpellSlots[slotIndex];

        if (spell == null)
        {
            slot.Clear();
            SyncSlotsRemainingFromSpellSlots();
            SyncPreparedSpellsFromSlots();
            return true;
        }

        if (metamagic == null || !metamagic.HasAnyMetamagic)
        {
            // No metamagic — use normal preparation
            return PrepareSpellInSlot(slotIndex, spell);
        }

        // The shared rule (PreparationRefusal, batch 15 step 6): no domain or specialist slot, the class list, the spell's
        // level for the slot's class (R5) + the metamagic adjustment at most the slot's level (PHB p.88; a lower spell may
        // fill a higher slot, R4, PHB p.178), the alignment ban (R6) and the key score at the adjusted level (R2).
        string refusal = PreparationRefusal(spell, metamagic, slot);
        if (refusal != null)
        {
            Debug.LogWarning($"[Spellcasting] {refusal}.");
            return false;
        }
        int baseLevel = SpellLevelForClass(spell, slot.CasterClassName);
        int effectiveLevel = metamagic.GetEffectiveSpellLevel(baseLevel);

        slot.PrepareWithMetamagic(spell, metamagic);
        slot.BaseSpellLevel = baseLevel;
        SyncSlotsRemainingFromSpellSlots();
        SyncPreparedSpellsFromSlots();
        Debug.Log($"[Spellcasting] Prepared {metamagic.GetDisplayName()} {spell.Name} (Lv{baseLevel}→{effectiveLevel}) in slot {slotIndex}");
        return true;
    }

    public List<SpellData> GetAllAvailableSpells()
    {
        SpellDatabase.Init();

        return KnownSpells
            .Where(s => s != null)
            .GroupBy(s => s.SpellId)
            .Select(g => g.First())
            .OrderBy(s => s.SpellLevel)
            .ThenBy(s => s.Name)
            .ToList();
    }

    /// <summary>
    /// Returns all known spell IDs in the spellbook grouped across spell levels.
    /// </summary>
    public List<string> GetAllKnownSpells()
    {
        Debug.Log("[Spellcasting] Getting all known spells");

        var allSpells = new List<string>();

        // Include spontaneous known spells (Sorcerer/Bard)
        if (IsSpontaneousCaster && SpontaneousData != null)
        {
            var spontaneousKnown = SpontaneousData.GetAllKnownSpellIds();
            allSpells.AddRange(spontaneousKnown);
            Debug.Log($"[Spellcasting] Spontaneous known: {spontaneousKnown.Count} spells");
        }

        // Include prepared caster known spells (Wizard spellbook, Cleric/Druid full lists)
        for (int level = 0; level <= 9; level++)
        {
            List<string> spellsAtLevel = GetKnownSpellsAtLevel(level);
            if (spellsAtLevel.Count > 0)
            {
                // Avoid duplicates if a spell is in both systems (multiclass edge case)
                foreach (string sid in spellsAtLevel)
                {
                    if (!allSpells.Contains(sid))
                        allSpells.Add(sid);
                }
                Debug.Log($"[Spellcasting] Level {level}: {spellsAtLevel.Count} spells");
            }
        }

        Debug.Log($"[Spellcasting] Total: {allSpells.Count} spells known");
        return allSpells;
    }

    /// <summary>
    /// Returns known spell IDs at the requested spell level.
    /// </summary>
    public List<string> GetKnownSpellsAtLevel(int spellLevel)
    {
        return KnownSpells
            .Where(s => s != null && GetCastingSpellLevel(s) == spellLevel && !string.IsNullOrWhiteSpace(s.SpellId)) // R5
            .GroupBy(s => s.SpellId)
            .Select(g => g.First().SpellId)
            .ToList();
    }

    /// <summary>
    /// Learns a new spell for the currently active primary class.
    /// Accepts spell ID (preferred) or spell name.
    /// </summary>
    public void LearnSpell(string spellIdOrName)
    {
        LearnSpellForClass(_activePreparationClassName, spellIdOrName);
    }

    /// <summary>
    /// Learns a new spell for a specific caster class (e.g. Wizard during wizard level-up).
    /// </summary>
    public void LearnSpellForClass(string className, string spellIdOrName)
    {
        if (string.IsNullOrWhiteSpace(spellIdOrName))
            return;

        SpellDatabase.Init();

        SpellData spell = SpellDatabase.GetSpell(spellIdOrName);
        if (spell == null)
        {
            spell = SpellDatabase.GetAllSpells()
                .FirstOrDefault(s => s != null &&
                                     string.Equals(s.Name, spellIdOrName, System.StringComparison.OrdinalIgnoreCase));
        }

        if (spell == null)
        {
            Debug.LogError($"[Spellcasting] Spell not found: {spellIdOrName}");
            return;
        }

        string targetClass = className;
        if (string.IsNullOrWhiteSpace(targetClass))
        {
            targetClass = GetPreparedCasterClassNames().FirstOrDefault(c => IsOnClassList(spell, c)); // R5
        }

        if (string.IsNullOrWhiteSpace(targetClass))
        {
            Debug.LogWarning($"[Spellcasting] No eligible caster class found to learn {spell.Name}.");
            return;
        }

        if (!IsOnClassList(spell, targetClass))
        {
            Debug.LogWarning($"[Spellcasting] {spell.Name} is not on the {targetClass} spell list.");
            return;
        }

        // A spontaneous class learns it in its own SpontaneousCastingData first (batch 15 step 7, SPL-011: each
        // spontaneous class has its own spells known; a prepared class's spell is never a sorcerer's known spell). One over
        // the class's number of spells known of that level is refused and must not join any list (PHB p.28, p.54; SPL-531).
        SpontaneousCastingData spontaneous = GetSpontaneousData(targetClass);
        if (spontaneous != null)
        {
            int spellLevelForClass = spell.GetSpellLevelFor(targetClass);
            if (spellLevelForClass >= 0
                && !spontaneous.LearnSpell(spell.SpellId, spellLevelForClass)
                && !spontaneous.IsSpellKnown(spell.SpellId, spellLevelForClass))
            {
                Debug.LogWarning($"[Spellcasting] {spell.Name} not learned: no {targetClass} spell known of level {spellLevelForClass} is open.");
                return;
            }
        }

        bool alreadyKnownForClass = IsSpellKnownByClass(targetClass, spell);
        if (!alreadyKnownForClass)
            AddKnownSpellForClass(targetClass, spell);

        if (SelectedSpellIds == null)
            SelectedSpellIds = new List<string>();
        if (!SelectedSpellIds.Contains(spell.SpellId))
            SelectedSpellIds.Add(spell.SpellId);

        Debug.Log($"[Spellcasting] ✓ Added {spell.Name} (level {SpellLevelForClass(spell, targetClass)}) to {targetClass} spell list");

        if (string.Equals(targetClass, "Wizard", System.StringComparison.OrdinalIgnoreCase))
            AutoPrepareNewWizardSpell(spell);

        SyncPreparedSpellsFromSlots();
    }

    private void AutoPrepareNewWizardSpell(SpellData spell)
    {
        if (spell == null || SpellSlots == null || SpellSlots.Count == 0)
            return;

        SpellSlot emptySlot = SpellSlots.FirstOrDefault(s =>
            s != null &&
            string.Equals(s.CasterClassName, "Wizard", System.StringComparison.OrdinalIgnoreCase) &&
            s.Level == SpellLevelForClass(spell, "Wizard") && !s.HasSpell && !s.DisabledByNegativeLevel); // R5

        if (emptySlot == null)
            return;

        emptySlot.Prepare(spell);
        Debug.Log($"[Spellcasting] Auto-prepared {spell.Name}");
    }

    public List<SpellData> GetPreparedSpellsAtLevel(int level)
    {
        if (SpellSlots == null || SpellSlots.Count == 0)
            return new List<SpellData>();

        return SpellSlots
            .Where(s => s != null && s.Level == level && s.HasSpell)
            .Select(s => s.PreparedSpell)
            .ToList();
    }

    public int GetSpellSlotsPerDay(int level)
    {
        if (level < 0)
            return 0;

        return GetSlotsForLevel(level).Count;
    }

    public void PrepareSpell(SpellData spell, int level, int slotIndex)
    {
        if (spell == null)
        {
            Debug.LogWarning("[SpellPrep] Cannot prepare null spell.");
            return;
        }

        var slotsAtLevel = GetSlotsForLevel(level);
        if (slotIndex < 0 || slotIndex >= slotsAtLevel.Count)
        {
            Debug.LogWarning($"[SpellPrep] Invalid slot index {slotIndex} for level {level} (slots={slotsAtLevel.Count}).");
            return;
        }

        // The slot test (IsValidSpellForSlot, below) reads the spell's level for the slot's class, at most the slot's (R4, R5).

        if (!GetAllAvailableSpells().Any(s => s.SpellId == spell.SpellId))
        {
            Debug.LogWarning($"[SpellPrep] Spell {spell.Name} is not available for {Stats?.CharacterName}.");
            return;
        }

        SpellSlot slot = slotsAtLevel[slotIndex];
        if (!IsValidSpellForSlot(spell, slot, logOnFailure: true))
            return;

        Debug.Log($"[SpellPrep] Preparing {spell.Name} in level {level} slot {slotIndex} (domain={slot.IsDomainSlot})");

        slot.Prepare(spell);
        SyncSlotsRemainingFromSpellSlots();
        SyncPreparedSpellsFromSlots();
    }

    public void ClearPreparedSpells()
    {
        if (SpellSlots == null)
            return;

        for (int i = 0; i < SpellSlots.Count; i++)
            SpellSlots[i]?.Clear();

        PreparedSpells.Clear();
        SyncSlotsRemainingFromSpellSlots();
        SyncPreparedSpellsFromSlots();
    }

    /// <summary>
    /// Clear all prepared spells from wizard slots (but keep the slots).
    /// </summary>
    public void ClearAllWizardSlots()
    {
        foreach (var slot in SpellSlots.Where(s => s != null && string.Equals(s.CasterClassName, "Wizard", System.StringComparison.OrdinalIgnoreCase)))
            slot.Clear();
        SyncSlotsRemainingFromSpellSlots();
        SyncPreparedSpellsFromSlots();
    }

    /// <summary>
    /// Get all spell slots for a specific spell level.
    /// Domain slots are always placed last in the returned list for stable indexing.
    /// </summary>
    public List<SpellSlot> GetSlotsForLevel(int level)
    {
        return SpellSlots
            .Where(s => s != null && s.Level == level)
            .OrderBy(s => s.IsDomainSlot ? 2 : s.IsSpecialistSlot ? 1 : 0)
            .ToList();
    }

    /// <summary>Get max regular (non-domain) slots for a spell level.</summary>
    public int GetMaxSpellSlotsAtLevel(int spellLevel)
    {
        if (_regularSlotsMax == null || spellLevel < 0 || spellLevel >= _regularSlotsMax.Length)
            return 0;
        return _regularSlotsMax[spellLevel];
    }

    /// <summary>Get max domain slots for a spell level.</summary>
    public int GetMaxDomainSlotsAtLevel(int spellLevel)
    {
        if (_domainSlotsMax == null || spellLevel < 0 || spellLevel >= _domainSlotsMax.Length)
            return 0;
        return _domainSlotsMax[spellLevel];
    }

    /// <summary>
    /// Returns true if a level-local slot index points to a domain slot.
    /// Domain slots are the last slot(s) at each spell level.
    /// </summary>
    public bool IsDomainSlot(int spellLevel, int slotIndex)
    {
        List<SpellSlot> slotsAtLevel = GetSlotsForLevel(spellLevel);
        if (slotIndex < 0 || slotIndex >= slotsAtLevel.Count)
            return false;

        SpellSlot slot = slotsAtLevel[slotIndex];
        return slot != null && slot.IsDomainSlot;
    }

    /// <summary>
    /// Returns true if a level-local slot index points to a specialist slot.
    /// Specialist slots are bonus slots for wizard specialists, restricted to specialist school spells.
    /// </summary>
    public bool IsSpecialistSlot(int spellLevel, int slotIndex)
    {
        List<SpellSlot> slotsAtLevel = GetSlotsForLevel(spellLevel);
        if (slotIndex < 0 || slotIndex >= slotsAtLevel.Count)
            return false;

        SpellSlot slot = slotsAtLevel[slotIndex];
        return slot != null && slot.IsSpecialistSlot;
    }

    /// <summary>Get the prepared spell name at the provided level-local slot index.</summary>
    public string GetPreparedSpellAtSlot(int spellLevel, int slotIndex)
    {
        List<SpellSlot> slotsAtLevel = GetSlotsForLevel(spellLevel);
        if (slotIndex < 0 || slotIndex >= slotsAtLevel.Count)
            return string.Empty;

        SpellData prepared = slotsAtLevel[slotIndex]?.PreparedSpell;
        return prepared != null ? prepared.Name : string.Empty;
    }

    /// <summary>Prepare spell by display name at the provided level-local slot index.</summary>
    public bool PrepareSpellAtSlot(int spellLevel, int slotIndex, string spellName)
    {
        if (string.IsNullOrWhiteSpace(spellName))
            return false;

        SpellData spell = SpellDatabase.GetSpellByName(spellName);
        if (spell == null)
            return false;

        List<SpellSlot> slotsAtLevel = GetSlotsForLevel(spellLevel);
        if (slotIndex < 0 || slotIndex >= slotsAtLevel.Count)
            return false;

        int globalSlotIndex = SpellSlots.IndexOf(slotsAtLevel[slotIndex]);
        if (globalSlotIndex < 0)
            return false;

        bool success = PrepareSpellInSlot(globalSlotIndex, spell);
        if (success)
            Debug.Log($"[Spellcasting] Prepared {spell.Name} in level {spellLevel} slot {slotIndex}");
        return success;
    }

    /// <summary>
    /// Returns all domain spells available for this cleric at a spell level.
    /// </summary>
    public List<SpellData> GetAvailableDomainSpells(int spellLevel)
    {
        var result = new List<SpellData>();

        if (Stats == null || !Stats.IsCleric)
            return result;

        Debug.Log($"[Spellcasting] Getting available domain spells for level {spellLevel}");

        for (int i = 0; i < Domains.Count; i++)
        {
            string domain = Domains[i];
            List<SpellData> domainSpells = SpellDatabase.GetDomainSpells(domain, spellLevel);
            Debug.Log($"[Spellcasting] Domain '{domain}' level {spellLevel}: {domainSpells.Count} spells");
            result.AddRange(domainSpells);
        }

        List<SpellData> deduped = result
            .Where(s => s != null)
            .GroupBy(s => s.SpellId)
            .Select(g => g.First())
            .OrderBy(s => s.Name)
            .ToList();

        Debug.Log($"[Spellcasting] Total domain spells available: {deduped.Count}");
        return deduped;
    }

    /// <summary>
    /// Get available (not used, has spell) slots for a specific level.
    /// </summary>
    public List<SpellSlot> GetAvailableSlotsForLevel(int level)
    {
        return SpellSlots.Where(s => s.Level == level && s.CanCast).ToList();
    }

    /// <summary>
    /// Count how many times a specific spell is prepared and available (not used) in spell slots.
    /// 0-level spells count their unused slots like any other level (SPL-138).
    /// </summary>
    public int CountAvailablePreparedSpell(SpellData spell)
    {
        if (spell == null) return 0;

        // D&D 3.5e: a prepared metamagic slot's spell counts only the slots with matching metamagic. Only such a spell
        // (SpellData.IsPreparedMetamagicSlotSpell): a cast's clone stamped with the metamagic the caster applies at the
        // cast (SpellCaster.ApplyMetamagicToSpellData, batch 11 step 19) counts as the plain spell it was before.
        if (spell.IsPreparedMetamagicSlotSpell && spell.MetamagicDataRef != null && spell.MetamagicDataRef.HasAnyMetamagic)
        {
            // The slot key includes a Heighten's target level (MetamagicData.GetSlotKey), as the spend matches it.
            string metamagicKey = spell.MetamagicDataRef.GetSlotKey();
            return SpellSlots.Count(s => s.PreparedSpell != null &&
                s.PreparedSpell.SpellId == spell.SpellId && s.CanCast && KeyScoreAllowsSlot(s) &&
                s.HasMetamagic && s.AppliedMetamagic.GetSlotKey() == metamagicKey);
        }

        // Normal spell: count only non-metamagic slots that can be cast (SpellSlot.CanCast: an Imbue lock too; the slots
        // CastSpellFromSlot spends, batch 11 step 21, SPL-012), at a level the class's key score reaches (R2, CHR-116)
        return SpellSlots.Count(s => s.PreparedSpell != null &&
                                     s.PreparedSpell.SpellId == spell.SpellId && s.CanCast && KeyScoreAllowsSlot(s) &&
                                     !s.HasMetamagic);
    }

    /// <summary>
    /// Count how many times a specific spell is prepared (total, regardless of used status).
    /// </summary>
    public int CountTotalPreparedSpell(SpellData spell)
    {
        if (spell == null) return 0;
        return SpellSlots.Count(s => s.PreparedSpell != null &&
                                     s.PreparedSpell.SpellId == spell.SpellId);
    }

    /// <summary>
    /// Get unique spells that are prepared and available for casting (slot-based system).
    /// Each spell appears once with its available count tracked separately.
    /// Only unused slots count, 0-level slots included (SPL-138).
    /// Works for both Wizards and Clerics.
    /// </summary>
    public List<SpellData> GetUniqueAvailableSpells(int level)
    {
        var seen = new HashSet<string>();
        var result = new List<SpellData>();

        foreach (var slot in SpellSlots)
        {
            if (slot.Level != level || !slot.HasSpell) continue;

            if (!slot.CanCast) continue; // 0-level slots too (SPL-138)

            // D&D 3.5e: Metamagic-enhanced prepared spells are distinct from their base versions.
            // Use SpellId + the metamagic's slot key (its feats and a Heighten's target level) to differentiate them.
            string metamagicKey = slot.HasMetamagic ? slot.AppliedMetamagic.GetSlotKey() : "";
            string uniqueKey = slot.PreparedSpell.SpellId + "|" + metamagicKey;

            if (!seen.Contains(uniqueKey))
            {
                seen.Add(uniqueKey);
                result.Add(slot.HasMetamagic ? BuildPreparedMetamagicSlotSpell(slot) : slot.PreparedSpell);
            }
        }

        return result;
    }

    /// <summary>
    /// The spell a slot prepared with metamagic holds, as the spell menu and the AI's candidate list show it: a clone of the
    /// prepared spell carrying the slot's metamagic (MetamagicDataRef) and the prepared-slot flag
    /// (SpellData.IsPreparedMetamagicSlotSpell, so it counts that slot, CountAvailablePreparedSpell). A cast of it carries
    /// that metamagic (CombatUI passes it to the cast callback; SpellCastRequest.ForAI takes it for an NPC, batch 11
    /// step 21) and spends that slot (CastWizardSpellWithMetamagic).
    /// </summary>
    private static SpellData BuildPreparedMetamagicSlotSpell(SpellSlot slot)
    {
        var metamagicSpell = slot.PreparedSpell.Clone();
        metamagicSpell.MetamagicDataRef = slot.AppliedMetamagic.Clone();
        metamagicSpell.IsPreparedMetamagicSlotSpell = true;
        metamagicSpell.BaseSpellLevel = slot.BaseSpellLevel;
        // The adjusted level the spell is prepared as (PHB p.88), which is the slot's level unless the spell sits in a
        // higher slot (R4, PHB p.178; batch 15 step 4): the conversion reads it (ConversionSlotLevel).
        metamagicSpell.EffectiveSpellLevel = slot.BaseSpellLevel >= 0 && slot.AppliedMetamagic != null
            ? Mathf.Min(slot.Level, slot.AppliedMetamagic.GetEffectiveSpellLevel(slot.BaseSpellLevel))
            : slot.Level;
        if (metamagicSpell.AppliedMetamagics == null)
            metamagicSpell.AppliedMetamagics = new System.Collections.Generic.List<MetamagicFeatId>();
        foreach (var feat in slot.AppliedMetamagic.AppliedMetamagic)
        {
            if (!metamagicSpell.AppliedMetamagics.Contains(feat))
                metamagicSpell.AppliedMetamagics.Add(feat);
        }
        return metamagicSpell;
    }

    /// <summary>Backward compat alias — calls GetUniqueAvailableSpells.</summary>
    public List<SpellData> GetUniqueAvailableWizardSpells(int level)
    {
        return GetUniqueAvailableSpells(level);
    }

    /// <summary>The spell id of the most recent cast this component spent a slot for (SPL-001).</summary>
    public string LastCastSpellId { get; private set; }

    /// <summary>The casting class of that slot, or of the spontaneous caster; empty when unknown (SPL-001).</summary>
    public string LastCastClassName { get; private set; }

    private void RecordCastClass(string spellId, string className)
    {
        LastCastSpellId = spellId ?? string.Empty;
        LastCastClassName = className ?? string.Empty;
    }

    /// <summary>
    /// The class whose spell level and key ability set <paramref name="spell"/>'s save DC (PHB p.177): the class of
    /// the slot this caster last spent on that spell (the slot is already used by the time a cast resolves its DC),
    /// else the class of an unused prepared slot that holds it, else empty (the rule then uses the class lists).
    /// </summary>
    public string GetCastingClassForSpellDC(SpellData spell)
    {
        if (spell == null)
            return string.Empty;
        if (!string.IsNullOrWhiteSpace(LastCastClassName) && string.Equals(LastCastSpellId, spell.SpellId, System.StringComparison.Ordinal))
            return LastCastClassName;
        return GetPreferredCastingClassForSpell(spell);
    }

    /// <summary>
    /// The casting class of an unused prepared slot that holds <paramref name="spell"/>, or empty when none does
    /// (spontaneous casters, or the slot is already spent).
    /// </summary>
    public string GetPreferredCastingClassForSpell(SpellData spell)
    {
        if (spell == null)
            return string.Empty;

        // A class whose key score reaches the slot's level first (R2, CHR-116), so the spend takes the slot the cast test
        // counted; without one, any class holding the spell (the save DC's class of a refused cast, as before).
        List<string> candidates = PreparedClassesHolding(spell, requireKeyScore: true);
        if (candidates.Count == 0)
            candidates = PreparedClassesHolding(spell, requireKeyScore: false);

        if (candidates.Count == 0)
            return string.Empty;

        if (candidates.Count == 1)
            return candidates[0];

        foreach (string className in candidates)
        {
            if (IsOnClassList(spell, className))
                return className;
        }

        return candidates[0];
    }

    private List<string> PreparedClassesHolding(SpellData spell, bool requireKeyScore)
    {
        List<string> candidates = new List<string>();
        foreach (string className in GetPreparedCasterClassNames())
        {
            bool classHasPrepared = SpellSlots.Any(s =>
                s != null &&
                string.Equals(s.CasterClassName, className, System.StringComparison.OrdinalIgnoreCase) &&
                s.PreparedSpell != null &&
                s.PreparedSpell.SpellId == spell.SpellId &&
                !s.IsUsed && !s.DisabledByNegativeLevel &&
                (!requireKeyScore || KeyScoreAllowsSlot(s)));

            if (classHasPrepared)
                candidates.Add(className);
        }
        return candidates;
    }

    /// <summary>
    /// Cast a spell by consuming the first available slot with that spell.
    /// The one spend path for PCs and NPCs, prepared and spontaneous casters: a 0-level spell spends a slot like
    /// any other level (PHB p.27, p.31, p.35, p.52, p.55 spells-per-day tables; SPL-138).
    /// Works for both Wizards and Clerics.
    /// Returns true if successful.
    /// </summary>
    public bool CastSpellFromSlot(SpellData spell) => CastSpellFromSlot(spell, null);

    /// <summary>
    /// <see cref="CastSpellFromSlot(SpellData)"/> as <paramref name="className"/> when it is given (the class the PC's
    /// spell menu entry or the cast's source names, PHB p.59; batch 15 step 7, SPL-011), else from the class
    /// <see cref="CastingClassFor"/> picks: a prepared slot holding the spell, else a spontaneous class's spell per day.
    /// A named class that cannot cast the spell spends nothing.
    /// </summary>
    public bool CastSpellFromSlot(SpellData spell, string className)
    {
        if (spell == null) return false;

        // ── Spontaneous class: spend a spell per day at the spell's level for that class ──
        string castClass = CastingClassFor(spell, null, className);
        SpontaneousCastingData spontaneous = GetSpontaneousData(castClass);
        if (spontaneous != null)
        {
            // The level the class knows the spell at (R5; SPL-008): a bard's See Invisibility spends a 3rd-level spell.
            // 0-level spells spend a spell per day like any other level (PHB p.52, p.27; SPL-138).
            int knownLevel = SpontaneousLevelFor(spontaneous, spell);
            SpendSpontaneous(spontaneous, spell, knownLevel);
            Debug.Log($"[Spellcasting] {Stats.CharacterName} cast {spell.Name} (spontaneous {spontaneous.CasterClassName} Lv{knownLevel}). " +
                      $"Remaining at Lv{knownLevel}: {spontaneous.GetSlotsRemaining(knownLevel)}/{spontaneous.GetMaxSlots(knownLevel)}");
            return true;
        }
        if ((!string.IsNullOrWhiteSpace(className) && castClass == null) || (IsSpontaneousCaster && !HasPreparedSlots))
        {
            Debug.LogWarning($"[Spellcasting] {Stats.CharacterName} cannot cast {spell.Name}{(string.IsNullOrWhiteSpace(className) ? "" : " as a " + className)} — no slots, not known or key score too low!");
            return false;
        }

        // ── Prepared caster: original slot-based logic ──
        string preferredClass = !string.IsNullOrWhiteSpace(className) ? className : GetPreferredCastingClassForSpell(spell);

        // Every spell, 0-level included, consumes a prepared slot (SPL-138). Only a slot that can be cast (SpellSlot.CanCast:
        // unused, not lost to a negative level, DMG p.293, not locked by Imbue with Spell Ability, PHB p.243) and that
        // holds the plain spell: a slot prepared with metamagic holds a different, higher-level spell (PHB p.88), which a
        // plain cast does not spend (batch 11 step 21, SPL-012).
        var slot = SpellSlots.FirstOrDefault(s =>
            s.PreparedSpell != null &&
            s.PreparedSpell.SpellId == spell.SpellId && s.CanCast && KeyScoreAllowsSlot(s) && !s.HasMetamagic &&
            (string.IsNullOrWhiteSpace(preferredClass) || string.Equals(s.CasterClassName, preferredClass, System.StringComparison.OrdinalIgnoreCase)));

        if (slot == null)
        {
            Debug.LogWarning($"[Spellcasting] No available slot for {spell.Name}!");
            return false;
        }

        slot.Cast();
        RecordCastClass(spell.SpellId, slot.CasterClassName);
        SyncSlotsRemainingFromSpellSlots();
        SyncPreparedSpellsFromSlots();

        Debug.Log($"[Spellcasting] {Stats.CharacterName} cast {spell.Name} from slot " +
                  $"(Lv{slot.Level}). Remaining at Lv{slot.Level}: " +
                  $"{GetAvailableSlotsForLevel(slot.Level).Count}/{GetSlotsForLevel(slot.Level).Count}");

        return true;
    }

    // ========== THE CASTING CLASS OF A CAST (batch 15 step 7; SPL-011, SPL-159; PHB p.59) ==========

    /// <summary>
    /// The class a cast of <paramref name="spell"/> (with <paramref name="metamagic"/>) is cast as, and so the slot or
    /// spell per day it spends, its key ability and its spell level (PHB p.59: a multiclass caster gains spells from each
    /// of its casting classes and tracks which class it prepares and casts a spell as; batch 15 step 7, SPL-011, SPL-159).
    /// The one rule the spend (<see cref="CastSpellFromSlot(SpellData, string)"/>,
    /// <see cref="CastWizardSpellWithMetamagic(SpellData, MetamagicData, string)"/>), the cast tests (<see cref="CanCast"/>,
    /// <see cref="CanCastWithMetamagic(SpellData, MetamagicData, string)"/>) and the cast's source
    /// (<see cref="CastSource.SlotKindFor"/>, PHB p.88, p.98) read:
    /// <list type="bullet">
    /// <item><paramref name="requestedClass"/>, when given (the PC's spell menu entry of that class, a scenario's step),
    /// if that class can cast the spell now; else null, and nothing else is tried.</item>
    /// <item>Else a prepared class with an unspent slot holding the spell (prepared with that metamagic for a metamagic
    /// cast), the class picked by the class lists (<see cref="GetPreferredCastingClassForSpell"/>).</item>
    /// <item>Else a spontaneous class that knows the spell and has a spell per day of its (adjusted) level left: of two,
    /// the one with the higher caster level, then the more spells per day of that level left, then the sorcerer (a
    /// default and AI choice, RULES_COVERAGE 4.1, 2026-11-30; the PC menu names the class).</item>
    /// </list>
    /// A spell prepared and also known spontaneously is cast from the prepared slot (an AI and default choice, not a rule,
    /// RULES_COVERAGE 4.1, 2026-11-30:
    /// the prepared slot is already committed to that spell, the spontaneous spell per day keeps its choice open; the PC
    /// menu offers both entries). Null when no class can cast it now.
    /// </summary>
    public string CastingClassFor(SpellData spell, MetamagicData metamagic = null, string requestedClass = null)
    {
        if (spell == null)
            return null;
        metamagic = NormalizeCastMetamagic(spell, metamagic);
        if (!string.IsNullOrWhiteSpace(requestedClass))
            return CanCastAsClass(spell, metamagic, requestedClass) ? CanonicalClassName(requestedClass) : null;
        string prepared = PreparedClassFor(spell, metamagic);
        if (!string.IsNullOrWhiteSpace(prepared))
            return prepared;
        return SpontaneousSourceFor(spell, metamagic, requireKeyScore: true)?.CasterClassName;
    }

    /// <summary>True when <paramref name="className"/> is one of this caster's spontaneous classes (a sorcerer or bard).</summary>
    public bool IsSpontaneousCastingClass(string className) => GetSpontaneousData(className) != null;

    /// <summary>
    /// The metamagic a cast of <paramref name="spell"/> carries: <paramref name="metamagic"/>, else a prepared metamagic
    /// slot's spell's own (SpellData.IsPreparedMetamagicSlotSpell), else null.
    /// </summary>
    private static MetamagicData NormalizeCastMetamagic(SpellData spell, MetamagicData metamagic)
    {
        if (metamagic != null && metamagic.HasAnyMetamagic)
            return metamagic;
        if (spell != null && spell.IsPreparedMetamagicSlotSpell && spell.MetamagicDataRef != null && spell.MetamagicDataRef.HasAnyMetamagic)
            return spell.MetamagicDataRef;
        return null;
    }

    private string CanonicalClassName(string className)
    {
        SpontaneousCastingData d = GetSpontaneousData(className);
        if (d != null)
            return d.CasterClassName;
        foreach (string prepared in GetPreparedCasterClassNames())
            if (string.Equals(prepared, className, System.StringComparison.OrdinalIgnoreCase))
                return prepared;
        return className;
    }

    /// <summary>Whether <paramref name="className"/> (one of this caster's classes) can cast <paramref name="spell"/> now.</summary>
    private bool CanCastAsClass(SpellData spell, MetamagicData metamagic, string className)
    {
        SpontaneousCastingData d = GetSpontaneousData(className);
        if (d != null)
            return SpontaneousCanCast(d, spell, metamagic, requireKeyScore: true);
        if (metamagic != null && metamagic.HasAnyMetamagic)
            return PreparedMetamagicSlotFor(spell, metamagic, className) != null;
        return SpellSlots.Any(s => s != null && s.PreparedSpell != null && s.PreparedSpell.SpellId == spell.SpellId
                                   && s.CanCast && KeyScoreAllowsSlot(s) && !s.HasMetamagic
                                   && string.Equals(s.CasterClassName, className, System.StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The prepared class whose unspent slot holds <paramref name="spell"/> (with <paramref name="metamagic"/>), or null.</summary>
    private string PreparedClassFor(SpellData spell, MetamagicData metamagic)
    {
        if (SpellSlots.Count == 0)
            return null;
        if (metamagic != null && metamagic.HasAnyMetamagic)
            return PreparedMetamagicSlotFor(spell, metamagic, null)?.CasterClassName;
        if (CountAvailablePreparedSpell(spell) <= 0)
            return null;
        string cls = GetPreferredCastingClassForSpell(spell);
        return string.IsNullOrWhiteSpace(cls) ? null : cls;
    }

    /// <summary>
    /// The slot a prepared metamagic cast of <paramref name="spell"/> spends (batch 11 step 21; PHB p.88): prepared with
    /// that metamagic, at the adjusted level or higher (R4, PHB p.178), the lowest first; of <paramref name="className"/>
    /// when given. Null when there is none.
    /// </summary>
    private SpellSlot PreparedMetamagicSlotFor(SpellData spell, MetamagicData metamagic, string className)
    {
        if (spell == null || metamagic == null)
            return null;
        return SpellSlots.Where(s => s != null && s.CanCast && KeyScoreAllowsSlot(s)
                && s.PreparedSpell != null && s.PreparedSpell.SpellId == spell.SpellId
                && s.HasMetamagic && SameMetamagic(s.AppliedMetamagic, metamagic)
                && s.Level >= MetamagicSlotLevel(SpellLevelInSlot(spell, s), metamagic)
                && (string.IsNullOrWhiteSpace(className) || string.Equals(s.CasterClassName, className, System.StringComparison.OrdinalIgnoreCase)))
            .OrderBy(s => s.Level)
            .FirstOrDefault();
    }

    /// <summary>
    /// The spontaneous class that can cast <paramref name="spell"/> (with <paramref name="metamagic"/>) now: it knows the
    /// spell and has a spell per day of its (adjusted) level left, and (with <paramref name="requireKeyScore"/>) its key
    /// score reaches that level (R2). Of two, the higher caster level, then the more spells per day of that level left,
    /// then the order Sorcerer, Bard. Null when none can.
    /// </summary>
    private SpontaneousCastingData SpontaneousSourceFor(SpellData spell, MetamagicData metamagic, bool requireKeyScore)
    {
        if (spell == null)
            return null;
        SpontaneousCastingData best = null;
        int bestCasterLevel = -1;
        int bestLeft = -1;
        for (int i = 0; i < _spontaneousClasses.Count; i++)
        {
            SpontaneousCastingData d = _spontaneousClasses[i];
            if (d == null || !d.IsInitialized || !SpontaneousCanCast(d, spell, metamagic, requireKeyScore))
                continue;
            int left = d.GetSlotsRemaining(SpontaneousSlotLevel(d, spell, metamagic));
            if (best == null || d.CasterLevel > bestCasterLevel || (d.CasterLevel == bestCasterLevel && left > bestLeft))
            {
                best = d;
                bestCasterLevel = d.CasterLevel;
                bestLeft = left;
            }
        }
        return best;
    }

    /// <summary>A spontaneous class that knows <paramref name="spell"/> (slots or not), as <see cref="SpontaneousSourceFor"/> orders them; null when none does.</summary>
    private SpontaneousCastingData SpontaneousClassKnowing(SpellData spell)
    {
        if (spell == null)
            return null;
        SpontaneousCastingData best = null;
        for (int i = 0; i < _spontaneousClasses.Count; i++)
        {
            SpontaneousCastingData d = _spontaneousClasses[i];
            if (d == null || !d.IsInitialized || !d.IsSpellKnown(spell.SpellId, SpontaneousLevelFor(d, spell)))
                continue;
            if (best == null || d.CasterLevel > best.CasterLevel)
                best = d;
        }
        return best;
    }

    /// <summary>
    /// Whether spontaneous class <paramref name="d"/> can cast <paramref name="spell"/> now: known at its level for the
    /// class (R5), a spell per day of that level (or the adjusted level with <paramref name="metamagic"/>, PHB p.88) left,
    /// and the key score reaching that level (R2) when <paramref name="requireKeyScore"/>.
    /// </summary>
    private bool SpontaneousCanCast(SpontaneousCastingData d, SpellData spell, MetamagicData metamagic, bool requireKeyScore)
    {
        if (d == null || spell == null)
            return false;
        int knownLevel = SpontaneousLevelFor(d, spell);
        if (!d.IsSpellKnown(spell.SpellId, knownLevel))
            return false;
        int level = metamagic != null && metamagic.HasAnyMetamagic ? metamagic.GetEffectiveSpellLevel(knownLevel) : knownLevel;
        if (d.GetSlotsRemaining(level) <= 0)
            return false;
        return !requireKeyScore || CasterClassRegistry.KeyScoreAllows(Stats, d.CasterClassName, level);
    }

    /// <summary>The spell-per-day level a cast of <paramref name="spell"/> spends from <paramref name="d"/>: its known level, adjusted by <paramref name="metamagic"/>.</summary>
    private int SpontaneousSlotLevel(SpontaneousCastingData d, SpellData spell, MetamagicData metamagic)
    {
        int knownLevel = SpontaneousLevelFor(d, spell);
        return metamagic != null && metamagic.HasAnyMetamagic ? metamagic.GetEffectiveSpellLevel(knownLevel) : knownLevel;
    }

    /// <summary>
    /// Spends a spell per day of <paramref name="level"/> from spontaneous class <paramref name="d"/> and records the cast's
    /// class; the legacy SlotsRemaining view follows it only for a caster with no prepared slots (whose view it is).
    /// </summary>
    private void SpendSpontaneous(SpontaneousCastingData d, SpellData spell, int level)
    {
        RecordCastClass(spell.SpellId, d.CasterClassName);
        d.SpendSlot(level);
        if (!HasPreparedSlots && d == SpontaneousData)
            SlotsRemaining = d.GetSlotsRemainingArray(); // Sync legacy arrays
    }

    // ========== SPONTANEOUS CONVERSION (cleric PHB p.32, druid PHB p.35; R6, R7) ==========
    // One rule for both conversions (batch 15 step 7, SPL-108): the class loses a prepared spell that is not a domain spell
    // to cast its conversion spell of the same level instead: a cleric's cure or inflict spell (Stats.SpontaneousCasting),
    // a druid's summon nature's ally (CasterClassRegistry's CasterConversion). Every member takes the class
    // (className); null means the cleric, as before batch 15 step 7. PHB p.32 and p.35 also allow a conversion spell of a
    // lower level than the spell given up: not built yet (SPL-340).

    /// <summary>The class a null <c>className</c> means for the conversion members (the cleric, as before batch 15 step 7).</summary>
    private const string DefaultConversionClass = "Cleric";

    private static string ConversionClassOrDefault(string className)
        => string.IsNullOrWhiteSpace(className) ? DefaultConversionClass : className;

    /// <summary>
    /// True when <paramref name="className"/> converts prepared spells for this caster: a cleric with a cure or inflict
    /// choice (PHB p.32), a druid (PHB p.35; CasterClassRegistry, CasterConversion.SummonNatureAlly).
    /// </summary>
    public bool HasConversion(string className)
    {
        if (Stats == null)
            return false;
        string cls = ConversionClassOrDefault(className);
        CasterClassInfo info = CasterClassRegistry.Get(cls);
        if (info == null || !Stats.HasClass(cls))
            return false;
        switch (info.Conversion)
        {
            case CasterConversion.CureInflict: return Stats.SpontaneousCasting != SpontaneousCastingType.None;
            case CasterConversion.SummonNatureAlly: return true;
            default: return false;
        }
    }

    /// <summary>
    /// The class whose conversion casts <paramref name="castSpell"/>: "Druid" for a summon nature's ally of a druid,
    /// "Cleric" for the cure or inflict spell of a cleric's choice, else null.
    /// </summary>
    public string ConversionClassOf(SpellData castSpell)
    {
        if (castSpell == null || string.IsNullOrEmpty(castSpell.SpellId))
            return null;
        if (HasConversion("Druid") && SpontaneousCastingHelper.GetSummonNaturesAllyLevel(castSpell.SpellId) >= 1)
            return "Druid";
        if (HasConversion("Cleric"))
        {
            for (int level = 0; level <= 9; level++)
                if (string.Equals(SpontaneousCastingHelper.GetSpontaneousSpellId(Stats.SpontaneousCasting, level), castSpell.SpellId, System.StringComparison.Ordinal))
                    return "Cleric";
        }
        return null;
    }

    /// <summary>
    /// The class that may give up its prepared <paramref name="sacrificed"/> for a conversion (the Convert button's class):
    /// the cleric, else the druid, whose convertible slot holds it; null when none may.
    /// </summary>
    public string ConversionClassForSacrifice(SpellData sacrificed)
    {
        if (CanConvertSpellToSpontaneous(sacrificed, "Cleric"))
            return "Cleric";
        if (CanConvertSpellToSpontaneous(sacrificed, "Druid"))
            return "Druid";
        return null;
    }

    /// <summary>
    /// Whether this caster can spontaneously cast <paramref name="className"/>'s conversion spell at the given spell level.
    /// Requires: the class converts (<see cref="HasConversion"/>), a conversion spell exists at that level and can be cast
    /// in the caster's form (<see cref="IsBlockedByWildShape"/>: a wild-shaped druid without Natural Spell, PHB p.37), and
    /// an unused convertible slot of that level.
    /// At 0 level an unused orison slot is spent for Cure or Inflict Minor Wounds (PHB p.32; SPL-138); a druid has no
    /// 0-level summon nature's ally, so its orisons never convert (PHB p.35). With <paramref name="metamagic"/> the slot is
    /// one of the adjusted level (PHB p.88; batch 11 step 21, SPL-148).
    /// </summary>
    public bool CanSpontaneousCast(int spellLevel, MetamagicData metamagic = null, string className = null)
    {
        if (!HasConversion(className)) return false;

        SpellData spontSpell = GetSpontaneousSpell(spellLevel, className);
        if (spontSpell == null) return false;
        // The conversion spell's components in the caster's form (a wild-shaped druid without Natural Spell, PHB p.37) and
        // bardic music (PHB p.29), as every other cast test reads them (batch 15 step 7).
        if (IsBlockedByWildShape(spontSpell, metamagic)) return false;

        // Need at least one convertible slot at the (adjusted) level, 0-level included (SPL-138).
        return HasConvertibleSlotAtLevel(MetamagicSlotLevel(spellLevel, metamagic), className);
    }

    /// <summary>
    /// True when this caster has a prepared spell of <paramref name="slotLevel"/> that <paramref name="className"/> may give
    /// up for its conversion spell (PHB p.32, p.35): the combat metamagic panel asks it for a conversion's adjusted level
    /// (PHB p.88). The level is the one the spell is prepared as (<see cref="PreparedAsLevel"/>), not its slot's: a Bless
    /// in a 2nd-level slot is a 1st-level spell given up (delegated RAW reading, RULES_COVERAGE 4.1, 2026-11-30).
    /// </summary>
    public bool HasConvertibleSlotAtLevel(int slotLevel, string className = null)
    {
        string cls = ConversionClassOrDefault(className);
        return slotLevel >= 0 && SpellSlots.Any(s => IsConvertibleSlot(s, cls) && PreparedAsLevel(s) == slotLevel);
    }

    /// <summary>
    /// The convertible slot (<see cref="IsConvertibleSlot"/>) a conversion of <paramref name="level"/> gives up: one
    /// whose spell is prepared as that level (<see cref="PreparedAsLevel"/>), holding <paramref name="spellId"/> when it is
    /// given, the lowest slot first so a higher slot stays for a higher spell. Null when there is none. The PC's Convert
    /// button and the AI's conversion spend through it (SpontaneousCastFromSlot, SpontaneousCastFromSpecificSpell).
    /// </summary>
    private SpellSlot ConvertibleSlotFor(int level, string spellId, string className)
    {
        if (level < 0)
            return null;
        string cls = ConversionClassOrDefault(className);
        return SpellSlots
            .Where(s => IsConvertibleSlot(s, cls) && PreparedAsLevel(s) == level
                        && (string.IsNullOrEmpty(spellId) || (s.PreparedSpell != null && s.PreparedSpell.SpellId == spellId)))
            .OrderBy(s => s.Level)
            .FirstOrDefault();
    }

    /// <summary>
    /// The SpellIds of the prepared spells of <paramref name="slotLevel"/> that <paramref name="className"/> may give up
    /// for its conversion spell (PHB p.32, p.35: any prepared spell but a domain spell; <see cref="IsConvertibleSlot"/>),
    /// one entry per convertible slot in slot order (a spell prepared twice appears twice). Empty when there is none. The
    /// AI picks its sacrifice from it (AiConversionPlanner; CHR-070).
    /// </summary>
    public List<string> GetConvertiblePreparedSpellIds(int slotLevel, string className = null)
    {
        var ids = new List<string>();
        string cls = ConversionClassOrDefault(className);
        if (!HasConversion(cls) || slotLevel < 0)
            return ids;
        foreach (SpellSlot s in SpellSlots)
        {
            if (IsConvertibleSlot(s, cls) && PreparedAsLevel(s) == slotLevel && s.PreparedSpell != null && !string.IsNullOrEmpty(s.PreparedSpell.SpellId))
                ids.Add(s.PreparedSpell.SpellId);
        }
        return ids;
    }

    /// <summary>The slot level a spell of <paramref name="spellLevel"/> takes with <paramref name="metamagic"/> (PHB p.88), or the spell's level.</summary>
    private static int MetamagicSlotLevel(int spellLevel, MetamagicData metamagic)
    {
        return metamagic != null && metamagic.HasAnyMetamagic ? metamagic.GetEffectiveSpellLevel(spellLevel) : spellLevel;
    }

    /// <summary>
    /// The conversion spell of <paramref name="className"/> at <paramref name="spellLevel"/>: the cleric's cure or inflict
    /// spell (PHB p.32), the druid's summon nature's ally (PHB p.35). Null when the class does not convert or the game has
    /// no such spell (summon nature's ally V and higher are not built).
    /// </summary>
    public SpellData GetSpontaneousSpell(int spellLevel, string className = null)
    {
        string cls = ConversionClassOrDefault(className);
        if (!HasConversion(cls)) return null;

        CasterClassInfo info = CasterClassRegistry.Get(cls);
        string spontSpellId = info != null && info.Conversion == CasterConversion.SummonNatureAlly
            ? SpontaneousCastingHelper.GetSummonNaturesAllySpellId(spellLevel)
            : SpontaneousCastingHelper.GetSpontaneousSpellId(Stats.SpontaneousCasting, spellLevel);
        if (string.IsNullOrEmpty(spontSpellId)) return null;

        return SpellDatabase.GetSpell(spontSpellId);
    }

    /// <summary>
    /// Perform a spontaneous cast: consume a convertible slot (<see cref="IsConvertibleSlot"/>) of
    /// <paramref name="className"/> and cast its conversion spell of <paramref name="spellLevel"/> instead. With
    /// <paramref name="metamagic"/> the slot given up is one of the adjusted level (PHB p.88: an 11th-level cleric gives up
    /// a prepared 6th-level spell for an empowered cure critical wounds; batch 11 step 21, SPL-148).
    /// Returns true if successful.
    /// </summary>
    public bool SpontaneousCastFromSlot(int spellLevel, MetamagicData metamagic = null, string className = null)
    {
        if (!CanSpontaneousCast(spellLevel, metamagic, className))
        {
            Debug.LogWarning($"[Spellcasting] Cannot spontaneously cast at level {spellLevel}!");
            return false;
        }

        // Consume a convertible slot at the (adjusted) level, an orison slot included (SPL-138).
        int slotLevel = MetamagicSlotLevel(spellLevel, metamagic);
        var slot = ConvertibleSlotFor(slotLevel, null, className); // a spell prepared as that level (PreparedAsLevel)
        if (slot == null)
        {
            Debug.LogWarning($"[Spellcasting] No available slot at level {slotLevel} for spontaneous casting!");
            return false;
        }

        SpellData spontSpell2 = GetSpontaneousSpell(spellLevel, className);
        string replacedSpell = slot.PreparedSpell?.Name ?? "empty";
        slot.Cast();
        RecordCastClass(spontSpell2?.SpellId, slot.CasterClassName);
        SyncSlotsRemainingFromSpellSlots();
        SyncPreparedSpellsFromSlots();

        Debug.Log($"[Spellcasting] {Stats.CharacterName} spontaneously converted {replacedSpell} → {spontSpell2?.Name} " +
                  $"(Lv{spellLevel}, given up as Lv{slotLevel}, slot Lv{slot.Level}). Remaining at Lv{slot.Level}: " +
                  $"{GetAvailableSlotsForLevel(slot.Level).Count}/{GetSlotsForLevel(slot.Level).Count}");

        return true;
    }

    /// <summary>
    /// Perform a spontaneous cast by sacrificing a SPECIFIC prepared spell slot.
    /// D&D 3.5e: Clerics can convert a specific prepared spell (except domain spells) into a cure/inflict spell of the same
    /// level (PHB p.32); druids any prepared spell into a summon nature's ally of the same level (PHB p.35).
    /// Finds a convertible slot of <paramref name="className"/> with the given spell ID whose spell is prepared as
    /// <paramref name="slotLevel"/> when it is 0 or more (<see cref="PreparedAsLevel"/>: the conversion's level, or its
    /// adjusted level with metamagic, PHB p.88; so a cleric's Bless prepared plain and extended gives up the one the cast
    /// needs, and a Bless in a 2nd-level slot is given up as a 1st-level spell, delegated RAW reading, RULES_COVERAGE 4.1,
    /// 2026-11-30), the lowest slot first, and consumes it.
    /// Returns true if successful.
    /// </summary>
    public bool SpontaneousCastFromSpecificSpell(string sacrificedSpellId, int slotLevel = -1, string className = null)
    {
        string cls = ConversionClassOrDefault(className);
        if (!HasConversion(cls)) return false;
        if (string.IsNullOrEmpty(sacrificedSpellId)) return false;

        // Find the specific slot with this spell that is unused
        var slot = slotLevel >= 0
            ? ConvertibleSlotFor(slotLevel, sacrificedSpellId, cls)
            : SpellSlots.Where(s => IsConvertibleSlot(s, cls) && s.PreparedSpell.SpellId == sacrificedSpellId)
                .OrderBy(s => s.Level).FirstOrDefault();

        if (slot == null)
        {
            Debug.LogWarning($"[Spellcasting] No available slot with spell '{sacrificedSpellId}' for spontaneous conversion!");
            return false;
        }

        int spellLevel = PreparedAsLevel(slot);

        // The sacrificed slot is spent at every level, 0 included (SPL-138).
        SpellData spontSpell2 = GetSpontaneousSpell(spellLevel, cls);
        string replacedSpell = slot.PreparedSpell?.Name ?? "empty";
        slot.Cast();
        RecordCastClass(spontSpell2?.SpellId, slot.CasterClassName);
        SyncSlotsRemainingFromSpellSlots();
        SyncPreparedSpellsFromSlots();

        Debug.Log($"[Spellcasting] {Stats.CharacterName} sacrificed {replacedSpell} → {spontSpell2?.Name} " +
                  $"(Lv{spellLevel}, slot Lv{slot.Level}). Remaining at Lv{slot.Level}: " +
                  $"{GetAvailableSlotsForLevel(slot.Level).Count}/{GetSlotsForLevel(slot.Level).Count}");

        return true;
    }

    /// <summary>
    /// Check if a specific prepared spell can be spontaneously converted by <paramref name="className"/> (the cleric with
    /// none given).
    /// Domain spell slots cannot be converted (D&D 3.5e cleric spontaneous casting rule).
    /// The spell must have an available (unused) slot. The level is the one the spell is prepared as
    /// (<see cref="ConversionSlotLevel(SpellData, string)"/>): a prepared metamagic slot's spell (an Extended Bless) gives
    /// up its slot for a conversion spell of its adjusted level (PHB p.32, p.88), and a plain spell its plain slot for one
    /// of the spell's own level, even from a higher slot (a Bless in a 2nd-level slot converts into Cure Light Wounds;
    /// delegated RAW reading, RULES_COVERAGE 4.1, 2026-11-30). A druid's orison converts into nothing (no 0-level summon
    /// nature's ally, PHB p.35).
    /// </summary>
    public bool CanConvertSpellToSpontaneous(SpellData spell, string className = null)
    {
        if (spell == null) return false;
        string cls = ConversionClassOrDefault(className);
        if (!HasConversion(cls)) return false;

        int slotLevel = ConversionSlotLevel(spell, cls);

        // Check that a spontaneous spell exists at this level
        SpellData spontSpell = GetSpontaneousSpell(slotLevel, cls);
        if (spontSpell == null) return false;
        // Castable in the caster's form (PHB p.37 Natural Spell) and not during bardic music (PHB p.29), as CanSpontaneousCast.
        if (IsBlockedByWildShape(spontSpell)) return false;

        // Domain slots cannot be converted (D&D 3.5e rule).
        // If the same spell appears in both regular and domain slots, conversion is allowed only when
        // at least one regular prepared slot exists and is unused; 0-level slots too (SPL-138).
        // A slot whose spell is prepared as that level (PreparedAsLevel), whatever the slot's own level (R4): the same slot
        // the spend gives up (ConvertibleSlotFor) and the AI's list counts (GetConvertiblePreparedSpellIds).
        return ConvertibleSlotFor(slotLevel, spell.SpellId, cls) != null;
    }

    /// <summary>
    /// The level a spell-menu entry is prepared as for the cleric (<see cref="ConversionSlotLevel(SpellData, string)"/>).
    /// </summary>
    public static int ConversionSlotLevel(SpellData spell) => ConversionSlotLevel(spell, DefaultConversionClass);

    /// <summary>
    /// The level a spell-menu entry is prepared as for <paramref name="className"/>: a prepared metamagic slot's spell
    /// (SpellData.IsPreparedMetamagicSlotSpell) its adjusted level (SpellData.EffectiveSpellLevel,
    /// BuildPreparedMetamagicSlotSpell), any other spell its own level for that class. The Convert button converts at this
    /// level and gives up a slot whose spell is prepared as it (CombatUI.CreateSpellButtonWithConvert; PreparedAsLevel).
    /// </summary>
    public static int ConversionSlotLevel(SpellData spell, string className)
    {
        if (spell == null) return -1;
        // A plain spell's level is its level for the converting class (R5; the conversion is that class's, PHB p.32, p.35; SPL-008).
        int own = spell.GetSpellLevelFor(ConversionClassOrDefault(className));
        int plain = own >= 0 ? own : spell.SpellLevel;
        return spell.IsPreparedMetamagicSlotSpell && spell.EffectiveSpellLevel > plain
            ? spell.EffectiveSpellLevel
            : plain;
    }

    /// <summary>
    /// A slot of <paramref name="className"/> holding a prepared spell that its conversion may spend (PHB p.32, p.35: any
    /// prepared spell but a domain spell, a metamagic one included): a slot that can be cast (SpellSlot.CanCast: unused,
    /// not lost to a negative level, DMG p.293, not locked by Imbue with Spell Ability, PHB p.243; batch 11 step 21,
    /// SPL-012) whose key score allows it.
    /// </summary>
    private bool IsConvertibleSlot(SpellSlot s, string className)
    {
        return s != null &&
               string.Equals(s.CasterClassName, className, System.StringComparison.OrdinalIgnoreCase) &&
               s.CanCast && !s.IsDomainSlot && KeyScoreAllowsSlot(s);
    }

    /// <summary>
    /// R2 at the cast (PHB p.8 and each caster class; batch 15 step 3, CHR-116): the slot's class's key score is at least
    /// 10 + the level its spell is prepared as (<see cref="PreparedAsLevel"/>). A slot of a level the score does not reach
    /// is never built (BonusSpellRules.SlotsFor, CHR-192), so this refuses only after the score drops (ability damage or
    /// drain). The level tested is the prepared spell's, not the slot's (delegated RAW reading, RULES_COVERAGE 4.1, revised
    /// 2026-11-30 at batch 15 step 4): PHB p.178 lets a caster whose score is too low for a level still fill those slots with
    /// lower spells, so the score bars the spell's level, and PHB p.88 has a metamagic spell prepared and cast as a spell of
    /// its adjusted level, which the score must reach. A 3rd-level spell in a 4th-level slot still casts after Int falls to
    /// 13. The cast tests, the conversion and the spends all read this, so a spend takes only a slot a test counted. A slot
    /// without a casting class is not tested.
    /// </summary>
    private bool KeyScoreAllowsSlot(SpellSlot s)
        => s != null && CasterClassRegistry.KeyScoreAllows(Stats, s.CasterClassName, PreparedAsLevel(s));

    /// <summary>
    /// R2 for a slot of <see cref="SpellSlot.Level"/> as such (HasSlotAtLevel, ConsumeSlot: a cast of that level that names
    /// no prepared spell): the slot's class's key score reaches 10 + the slot's level.
    /// </summary>
    private bool KeyScoreAllowsSlotLevel(SpellSlot s)
        => s != null && CasterClassRegistry.KeyScoreAllows(Stats, s.CasterClassName, s.Level);

    /// <summary>
    /// The level the spell in <paramref name="s"/> is prepared as: a plain spell its own level for the slot's class (R5;
    /// a lower spell in a higher slot keeps its level, R4, PHB p.178), a metamagic one its adjusted level (PHB p.88: it is
    /// "prepared and cast as a higher-level spell"); an empty slot its own level. The key score test reads it, and so does
    /// a cleric's conversion (PHB p.32: a cure spell of the same level as the spell given up; delegated RAW reading,
    /// RULES_COVERAGE 4.1, 2026-11-30).
    /// </summary>
    private int PreparedAsLevel(SpellSlot s)
    {
        if (s == null)
            return -1;
        if (s.PreparedSpell == null)
            return s.Level;
        int own = SpellLevelInSlot(s.PreparedSpell, s);
        if (own < 0)
            return s.Level;
        return s.HasMetamagic ? MetamagicSlotLevel(own, s.AppliedMetamagic) : own;
    }

    // ========== SPELL LEVEL BY CASTING CLASS (R5; batch 15 step 4, SPL-008) ==========

    /// <summary>
    /// <paramref name="spell"/>'s level for <paramref name="className"/> (R5; PHB p.177, "the spell level applicable to
    /// your class"): its level on that class's list (Sor/Wiz share one), else the lowest domain level recorded for the
    /// class (a cleric's domain-only spell), else <see cref="SpellData.SpellLevel"/> (a spell off every list of the class:
    /// an innate caster's, or a test's). The one level slots, preparation, the cast tests and the AI's slot accounting read
    /// (SpellSaveDCRules.GetClassSpellLevel, the level the save DC already used, SPL-001).
    /// </summary>
    public static int SpellLevelForClass(SpellData spell, string className)
    {
        if (spell == null)
            return -1;
        int level = string.IsNullOrWhiteSpace(className) ? -1 : SpellSaveDCRules.GetClassSpellLevel(spell, className);
        return level >= 0 ? level : spell.SpellLevel;
    }

    /// <summary>
    /// True when <paramref name="spell"/> is on <paramref name="className"/>'s own list (not a domain list) at some level
    /// (Sor/Wiz share one list): what a wizard's spellbook and a prepared class's known list may hold.
    /// </summary>
    public static bool IsOnClassList(SpellData spell, string className)
    {
        if (spell == null || string.IsNullOrWhiteSpace(className))
            return false;
        if (spell.GetSpellLevelFor(className) >= 0)
            return true;
        if (string.Equals(className, "Wizard", System.StringComparison.OrdinalIgnoreCase))
            return spell.GetSpellLevelFor("Sorcerer") >= 0;
        if (string.Equals(className, "Sorcerer", System.StringComparison.OrdinalIgnoreCase))
            return spell.GetSpellLevelFor("Wizard") >= 0;
        return false;
    }

    /// <summary>
    /// The level <paramref name="spell"/> has for this caster's cast of it (R5): for a spontaneous caster the level it
    /// knows the spell at (SpontaneousData, learned at its class's level), else its class's level; for a prepared caster
    /// the level for the class of an unused slot holding it (<see cref="GetPreferredCastingClassForSpell"/>); else the
    /// level for the class the save DC would use (SpellSaveDCRules.ResolveCastingClass), else SpellData.SpellLevel. A
    /// prepared spell in a higher slot (R4, PHB p.178) keeps its own level: the slot's level is the slot's, not the spell's.
    /// </summary>
    public int GetCastingSpellLevel(SpellData spell) => GetCastingSpellLevel(spell, null);

    /// <summary>
    /// <see cref="GetCastingSpellLevel(SpellData)"/> for a cast as <paramref name="className"/> when it is given (a
    /// spontaneous class's known level, a prepared class's list level; PHB p.59, batch 15 step 7). Without one: a caster
    /// with only spontaneous classes reads its first class's known level (as before); a multiclass caster the class of an
    /// unspent prepared slot holding the spell, else a spontaneous class that can cast it or knows it, else the save DC's
    /// class (SpellSaveDCRules.ResolveCastingClass).
    /// </summary>
    public int GetCastingSpellLevel(SpellData spell, string className)
    {
        if (spell == null)
            return -1;
        if (!string.IsNullOrWhiteSpace(className))
        {
            SpontaneousCastingData d = GetSpontaneousData(className);
            return d != null ? SpontaneousLevelFor(d, spell) : SpellLevelForClass(spell, className);
        }
        if (IsSpontaneousCaster && SpontaneousData != null && !HasPreparedSlots && _spontaneousClasses.Count <= 1)
            return SpontaneousLevel(spell);
        string preparedClass = GetPreferredCastingClassForSpell(spell);
        if (!string.IsNullOrWhiteSpace(preparedClass))
            return SpellLevelForClass(spell, preparedClass);
        SpontaneousCastingData spontaneous = SpontaneousSourceFor(spell, null, requireKeyScore: true) ?? SpontaneousClassKnowing(spell);
        if (spontaneous != null)
            return SpontaneousLevelFor(spontaneous, spell);
        if (IsSpontaneousCaster && SpontaneousData != null && !HasPreparedSlots)
            return SpontaneousLevel(spell);
        return SpellLevelForClass(spell, SpellSaveDCRules.ResolveCastingClass(Stats, spell));
    }

    /// <summary>
    /// The level the spontaneous class knows <paramref name="spell"/> at (SpontaneousData.SpellsKnownByLevel), else the
    /// spell's level for that class (R5).
    /// </summary>
    private int SpontaneousLevel(SpellData spell) => SpontaneousLevelFor(SpontaneousData, spell);

    /// <summary>
    /// The level spontaneous class <paramref name="d"/> knows <paramref name="spell"/> at (its SpellsKnownByLevel), else
    /// the spell's level for that class (R5); the spell's own level with no class.
    /// </summary>
    private int SpontaneousLevelFor(SpontaneousCastingData d, SpellData spell)
    {
        if (spell == null)
            return -1;
        if (d == null)
            return spell.SpellLevel;
        int classLevel = SpellLevelForClass(spell, d.CasterClassName);
        if (d.IsSpellKnown(spell.SpellId, classLevel))
            return classLevel;
        for (int level = 0; level < 10; level++)
        {
            if (d.IsSpellKnown(spell.SpellId, level))
                return level;
        }
        return classLevel;
    }

    /// <summary>
    /// The level <paramref name="spell"/> is prepared as in <paramref name="slot"/>: a domain slot's spell its domain level
    /// (the slot's own level when a chosen domain grants it there, PHB p.32; else the lowest level at which a chosen domain
    /// grants it below the slot, DR5, <see cref="DomainSpellLevelFor"/>), any other slot's spell its level for the slot's
    /// class (R5). The key score test (R2) and PreparationPlan's placement read it, so a lower domain spell is tested at
    /// its chosen domain's level, never at its cleric-list level or an unchosen domain's (batch 15 step 6 review). The cast's
    /// level is GetCastingSpellLevel's (cleric list first), not this one.
    /// </summary>
    private int SpellLevelInSlot(SpellData spell, SpellSlot slot)
    {
        if (spell == null)
            return -1;
        if (slot != null && slot.IsDomainSlot)
        {
            if (IsDomainSpellForCharacter(spell, slot.Level))
                return slot.Level;
            int domainLevel = DomainSpellLevelFor(spell, slot.Level);
            if (domainLevel >= 1)
                return domainLevel;
        }
        return SpellLevelForClass(spell, slot != null ? slot.CasterClassName : null);
    }

    /// <summary>
    /// Whether <paramref name="spell"/> may be prepared in <paramref name="slot"/> (the PC preparation screen asks it, as
    /// PrepareSpellInSlot does): the slot's list, at a level no higher than the slot's (R4, PHB p.178).
    /// </summary>
    public bool CanPrepareInSlot(SpellData spell, SpellSlot slot)
        => spell != null && slot != null && IsValidSpellForSlot(spell, slot, logOnFailure: false);

    /// <summary>
    /// When the key score is what refuses <paramref name="spell"/> (R2; CHR-116), the log line saying so, else null: a
    /// spontaneous caster knows the spell and has a slot of its level left, or an unspent prepared slot holds it, but the
    /// class's key score is below 10 + that level (ability damage or drain after the slots were set). The cast core's
    /// Legality stage gives this reason instead of "no slot" (GameManager.CheckCastCasterLegality). The slots looked at
    /// are the ones the spend would take: for a prepared metamagic cast, slots of the adjusted level prepared with that
    /// metamagic; for a plain cast, plain slots of the spell; for a cleric's conversion (<paramref name="conversion"/>),
    /// the convertible slots of <paramref name="conversionLevel"/>, or of the adjusted level with metamagic (PHB p.32, p.88).
    /// The score is the reason only when such a slot exists and every one of them is refused on the score alone.
    /// </summary>
    public string KeyScoreRefusal(SpellData spell, MetamagicData metamagic, bool conversion = false, int conversionLevel = -1, string className = null)
    {
        if (spell == null || Stats == null)
            return null;

        bool withMetamagic = metamagic != null && metamagic.HasAnyMetamagic;
        string requestedClass = className;
        int level;
        // A spontaneous class's spell (the named one, or one that knows the spell with a spell per day left whatever its
        // score; batch 15 step 7, SPL-011), unless a prepared slot holds it (CastingClassFor takes that first).
        SpontaneousCastingData spontaneous = null;
        if (!conversion)
        {
            if (!string.IsNullOrWhiteSpace(requestedClass))
                spontaneous = GetSpontaneousData(requestedClass);
            else if (IsSpontaneousCaster && (!HasPreparedSlots || PreparedClassFor(spell, NormalizeCastMetamagic(spell, metamagic)) == null))
                spontaneous = SpontaneousSourceFor(spell, metamagic, requireKeyScore: false);
        }
        if (spontaneous != null || (IsSpontaneousCaster && !HasPreparedSlots && !conversion))
        {
            if (spontaneous == null)
                return null;
            int knownLevel = SpontaneousLevelFor(spontaneous, spell); // R5
            level = withMetamagic ? metamagic.GetEffectiveSpellLevel(knownLevel) : knownLevel;
            if (!spontaneous.IsSpellKnown(spell.SpellId, knownLevel) || spontaneous.GetSlotsRemaining(level) <= 0)
                return null;
            className = spontaneous.CasterClassName;
        }
        else
        {
            List<SpellSlot> candidates;
            if (conversion)
            {
                // The conversion's class: a cleric's cure or inflict spell, a druid's summon nature's ally (R6, R7).
                string conversionClass = !string.IsNullOrWhiteSpace(requestedClass) ? requestedClass : ConversionClassOf(spell) ?? "Cleric";
                int slotLevel = withMetamagic ? MetamagicSlotLevel(SpellLevelForClass(spell, conversionClass), metamagic) : conversionLevel;
                candidates = SpellSlots.Where(s => s != null && PreparedAsLevel(s) == slotLevel && s.CanCast && !s.IsDomainSlot
                    && string.Equals(s.CasterClassName, conversionClass, System.StringComparison.OrdinalIgnoreCase)).ToList();
            }
            else if (withMetamagic)
            {
                candidates = SpellSlots.Where(s => s != null && s.Level >= MetamagicSlotLevel(SpellLevelInSlot(spell, s), metamagic) && s.CanCast && s.PreparedSpell != null
                    && s.PreparedSpell.SpellId == spell.SpellId && s.HasMetamagic && SameMetamagic(s.AppliedMetamagic, metamagic)).ToList();
            }
            else
            {
                candidates = SpellSlots.Where(s => s != null && s.CanCast && s.PreparedSpell != null
                    && s.PreparedSpell.SpellId == spell.SpellId && !s.HasMetamagic).ToList();
            }
            if (!conversion && !string.IsNullOrWhiteSpace(requestedClass))
                candidates = candidates.Where(s => string.Equals(s.CasterClassName, requestedClass, System.StringComparison.OrdinalIgnoreCase)).ToList();
            if (candidates.Count == 0 || candidates.Any(KeyScoreAllowsSlot))
                return null;
            // The level the score is tested at: the one the slot's spell is prepared as (KeyScoreAllowsSlot), not the slot's.
            className = candidates[0].CasterClassName;
            level = PreparedAsLevel(candidates[0]);
        }

        if (CasterClassRegistry.KeyScoreAllows(Stats, className, level))
            return null;
        CasterClassInfo info = CasterClassRegistry.Get(className);
        int score = CasterClassRegistry.KeyScore(Stats, className);
        return $"{Stats.CharacterName} cannot cast {spell.Name}: a {className} needs {info.KeyAbility} {10 + level} for a level-{level} spell and has {score} (PHB p.8).";
    }

    /// <summary>Backward compat alias — calls CastSpellFromSlot.</summary>
    public bool CastWizardSpellFromSlot(SpellData spell)
    {
        return CastSpellFromSlot(spell);
    }

    /// <summary>
    /// Cast a spell with metamagic, spending what the metamagic spell takes (batch 11 step 21; PHB p.88):
    /// - a spontaneous caster (sorcerer, bard) spends a spell per day of the effective (adjusted) level for a spell it
    ///   knows (SpontaneousData; SPL-040);
    /// - a prepared caster spends the slot it prepared that spell in with that metamagic (SpellSlot.AppliedMetamagic, at
    ///   the effective level, and a slot that can be cast: SpellSlot.CanCast). A plain slot of the spell, or another
    ///   spell's slot of the effective level, is not a metamagic spell and is never spent for one (SPL-012).
    /// Returns true if successful.
    /// </summary>
    public bool CastWizardSpellWithMetamagic(SpellData spell, MetamagicData metamagic) => CastWizardSpellWithMetamagic(spell, metamagic, null);

    /// <summary>
    /// <see cref="CastWizardSpellWithMetamagic(SpellData, MetamagicData)"/> as <paramref name="className"/> when it is
    /// given, else as the class <see cref="CastingClassFor"/> picks (batch 15 step 7, SPL-011): a slot prepared with that
    /// metamagic, else a spontaneous class's spell per day of the adjusted level.
    /// </summary>
    public bool CastWizardSpellWithMetamagic(SpellData spell, MetamagicData metamagic, string className)
    {
        if (spell == null) return false;
        if (metamagic == null || !metamagic.HasAnyMetamagic)
            return CastSpellFromSlot(spell, className);

        string metamagicKey = metamagic.GetDisplayName();
        string castClass = CastingClassFor(spell, metamagic, className);

        // ── Spontaneous class: a known spell, a spell per day of the adjusted level (PHB p.88, p.54) ──
        SpontaneousCastingData spontaneous = GetSpontaneousData(castClass);
        if (spontaneous != null)
        {
            int spontaneousLevel = metamagic.GetEffectiveSpellLevel(SpontaneousLevelFor(spontaneous, spell));
            SpendSpontaneous(spontaneous, spell, spontaneousLevel);
            Debug.Log($"[Spellcasting] {Stats.CharacterName} cast {metamagicKey} {spell.Name} (spontaneous {spontaneous.CasterClassName}, effective Lv{spontaneousLevel}). " +
                      $"Remaining at Lv{spontaneousLevel}: {spontaneous.GetSlotsRemaining(spontaneousLevel)}/{spontaneous.GetMaxSlots(spontaneousLevel)}");
            return true;
        }

        // The spell's level for this caster (R5; SPL-008) + the metamagic adjustment (PHB p.88).
        int effectiveLevel = metamagic.GetEffectiveSpellLevel(GetCastingSpellLevel(spell, castClass));
        if ((!string.IsNullOrWhiteSpace(className) && castClass == null) || (IsSpontaneousCaster && !HasPreparedSlots))
        {
            Debug.LogWarning($"[Spellcasting] {Stats.CharacterName} cannot cast {metamagicKey} {spell.Name} — not known or no level {effectiveLevel} spell per day left!");
            return false;
        }

        // ── Prepared caster: the slot prepared with this spell and this metamagic ──
        // Of the adjusted level or higher (a lower spell in a higher slot, R4, PHB p.178), the lowest first.
        var slot = PreparedMetamagicSlotFor(spell, metamagic, className);

        if (slot == null)
        {
            Debug.LogWarning($"[Spellcasting] No level {effectiveLevel} slot prepared with {metamagicKey} {spell.Name}!");
            return false;
        }

        slot.Cast();
        RecordCastClass(spell.SpellId, slot.CasterClassName);
        SyncSlotsRemainingFromSpellSlots();
        SyncPreparedSpellsFromSlots();

        Debug.Log($"[Spellcasting] {Stats.CharacterName} cast {metamagicKey} {spell.Name} " +
                  $"(effective Lv{effectiveLevel}) from slot.");

        return true;
    }

    /// <summary>
    /// True when a slot's preparation metamagic is the cast's: the same feats, and for Heighten the same target level
    /// (the slot's level already matches the effective level).
    /// </summary>
    private static bool SameMetamagic(MetamagicData prepared, MetamagicData cast)
    {
        if (prepared == null || cast == null)
            return false;
        if (!prepared.AppliedMetamagic.SetEquals(cast.AppliedMetamagic))
            return false;
        return !cast.Has(MetamagicFeatId.HeightenSpell) || prepared.HeightenToLevel == cast.HeightenToLevel;
    }

    /// <summary>
    /// Sync the SlotsRemaining array from actual SpellSlot states.
    /// A slot counts as remaining while it can be cast, 0-level slots included (SPL-138).
    /// Called after any slot state change.
    /// </summary>
    private void SyncSlotsRemainingFromSpellSlots()
    {
        foreach (string className in GetPreparedCasterClassNames())
        {
            if (!_slotsMaxByClass.TryGetValue(className, out int[] classSlotsMax) || classSlotsMax == null)
                continue;

            int[] remaining = new int[classSlotsMax.Length];
            for (int level = 0; level < classSlotsMax.Length; level++)
            {
                remaining[level] = SpellSlots.Count(s =>
                    s != null &&
                    string.Equals(s.CasterClassName, className, System.StringComparison.OrdinalIgnoreCase) &&
                    s.Level == level && s.CanCast);
            }

            _slotsRemainingByClass[className] = remaining;
        }

        if (_preparedCasterClasses.Count > 0)
        {
            string primary = _preparedCasterClasses[0];
            SlotsMax = GetSlotsMaxForClass(primary);
            SlotsRemaining = GetSlotsRemainingForClass(primary);
            _regularSlotsMax = _regularSlotsMaxByClass.TryGetValue(primary, out int[] regular) ? (int[])regular.Clone() : new int[0];
            _domainSlotsMax = _domainSlotsMaxByClass.TryGetValue(primary, out int[] domain) ? (int[])domain.Clone() : new int[0];
        }
    }

    /// <summary>
    /// Sync PreparedSpells list from SpellSlots for backward compatibility.
    /// PreparedSpells contains unique spells that have at least one available slot.
    /// Also syncs SlotsRemaining array from actual slot states.
    /// </summary>
    public void SyncPreparedSpellsFromSlots()
    {
        SyncSlotsRemainingFromSpellSlots();

        PreparedSpells.Clear();
        var seen = new HashSet<string>();

        foreach (var slot in SpellSlots)
        {
            if (!slot.HasSpell) continue;

            if (slot.CanCast && !seen.Contains(slot.PreparedSpell.SpellId)) // 0-level slots too (SPL-138)
            {
                seen.Add(slot.PreparedSpell.SpellId);
                PreparedSpells.Add(slot.PreparedSpell);
            }
        }
    }

    public void ApplyNegativeLevelSlotLoss()
    {
        if (SpellSlots == null || SpellSlots.Count == 0)
            return;

        int toDisable = Stats != null ? Mathf.Max(0, Stats.NegativeLevelCount) : 0;

        for (int i = 0; i < SpellSlots.Count; i++)
            SpellSlots[i].DisabledByNegativeLevel = false;

        if (toDisable > 0)
        {
            // Lose highest-level slots first (D&D 3.5e negative levels).
            for (int level = 9; level >= 0 && toDisable > 0; level--)
            {
                for (int i = 0; i < SpellSlots.Count && toDisable > 0; i++)
                {
                    SpellSlot slot = SpellSlots[i];
                    if (slot == null || slot.Level != level || slot.DisabledByNegativeLevel)
                        continue;

                    slot.DisabledByNegativeLevel = true;
                    toDisable--;
                }
            }
        }

        SyncPreparedSpellsFromSlots();
    }

    /// <summary>
    /// Get a detailed string showing spell slot preparation.
    /// Works for both Wizards and Clerics.
    /// </summary>
    public string GetSlotDetails()
    {
        if (SpellSlots == null || SpellSlots.Count == 0) return "No spell slots";

        var parts = new List<string>();
        int slotNum = 1;
        foreach (var slot in SpellSlots)
        {
            string status = slot.IsUsed ? "✗" : "✓"; // 0-level slots are spent too (SPL-138)

            string spellName = slot.HasSpell ? slot.PreparedSpell.Name : "(empty)";
            string slotLabel = slot.IsDomainSlot
                ? $"DomainSlot{slotNum}(L{slot.Level})"
                : slot.IsSpecialistSlot
                    ? $"SpecSlot{slotNum}(L{slot.Level})"
                    : $"Slot{slotNum}(L{slot.Level})";
            parts.Add($"{status} {slotLabel}: {spellName}");
            slotNum++;
        }
        return string.Join(", ", parts);
    }

    /// <summary>Backward compat alias — calls GetSlotDetails.</summary>
    public string GetWizardSlotDetails()
    {
        return GetSlotDetails();
    }

    // ========== CLERIC SPELL PREPARATION (LEGACY COMPAT) ==========

    /// <summary>
    /// Prepare spells for Cleric casting (legacy compat — now routes to slot system).
    /// </summary>
    public void PrepareSpellsCleric()
    {
        AutoPrepareClericSlots();
        SyncPreparedSpellsFromSlots();
        Debug.Log($"[Spellcasting] {(Stats != null ? Stats.CharacterName : "?")} (Cleric) prepared {PreparedSpells.Count} spells via slot system");
    }

    /// <summary>
    /// Prepare spells for casting. Routes to appropriate system based on class.
    /// Both Wizards and Clerics now use slot-based preparation.
    /// </summary>
    public void PrepareSpells()
    {
        if (Stats != null && Stats.IsWizard)
        {
            AutoPrepareWizardSlots();
            SyncPreparedSpellsFromSlots();
        }
        else if (Stats != null && Stats.IsCleric)
        {
            AutoPrepareClericSlots();
            SyncPreparedSpellsFromSlots();
        }
    }

    /// <summary>
    /// Get prepared spells filtered by spell level.
    /// Uses slot-based system for both Wizards and Clerics.
    /// Returns unique spells that have available slots at that level, 0-level included (SPL-138).
    /// </summary>
    public List<SpellData> GetPreparedSpellsByLevel(int level)
    {
        if (UsesPreparedSlotSystem && SpellSlots.Count > 0)
        {
            return GetUniqueAvailableSpells(level);
        }
        return PreparedSpells.Where(s => GetCastingSpellLevel(s) == level).ToList();
    }

    /// <summary>
    /// True while the caster is in a wild shape without Natural Spell and <paramref name="spell"/> has a verbal or
    /// somatic component left after its metamagic (a prepared slot's, or the spell's own MetamagicDataRef: Silent and
    /// Still Spell remove them) (WildShapeRules.CanCastInCurrentForm; PHB p.37, p.98; CHR-020): one test for the PC menu, the
    /// AI candidate list, the NPC executor and counterspelling. Also true while the caster performs bardic music, which
    /// forbids casting (PHB p.29; BardicMusicRules.BlocksSpellcasting, CHR-026).
    /// </summary>
    private bool IsBlockedByWildShape(SpellData spell, MetamagicData metamagic = null)
    {
        if (spell == null)
            return false;
        var owner = GetComponent<CharacterController>();
        if (owner == null || owner.Stats == null)
            return false;
        return !WildShapeRules.CanCastInCurrentForm(owner.Stats, spell, metamagic) || BardicMusicRules.BlocksSpellcasting(owner.Stats);
    }

    /// <summary>
    /// Check if a specific spell can be cast right now.
    /// Uses slot-based system for both Wizards and Clerics. A 0-level spell needs an unspent slot (SPL-138).
    /// </summary>
    public bool CanCastSpell(SpellData spell)
    {
        if (spell == null) return false;
        if (IsBlockedByWildShape(spell)) return false;

        // ── Silence check (PHB p.279) ──
        // The one Silence rule of every cast (CastComponentRules.SilenceBlocks, batch 11 step 13): a verbal component left
        // after the spell's own prepared metamagic (a prepared Silent Spell has none).
        var owner = GetComponent<CharacterController>();
        if (CastComponentRules.SilenceBlocks(owner, spell, null, null))
        {
            UnityEngine.Debug.Log($"[Silence] {owner.Stats.CharacterName} cannot cast {spell.Name} — silenced and spell has verbal component");
            return false;
        }

        // ── Spontaneous class check (Sorcerer/Bard): the same rule as the NPC executor's CanCast (SPL-123); a multiclass
        //    caster's prepared slots are tested below as well (batch 15 step 7, SPL-011) ──
        if (SpontaneousSourceFor(spell, null, requireKeyScore: true) != null)
            return true;
        if (IsSpontaneousCaster && !HasPreparedSlots)
            return false;

        // ── Prepared caster check (Wizard/Cleric/Druid) ──
        // The slots decide, as in CanCast (SPL-160): the legacy SlotsRemaining view is the primary prepared class's and
        // as long as its own table, so a second class's higher slot (Wizard 1/Cleric 3) would be refused by it.
        if (UsesPreparedSlotSystem && SpellSlots.Count > 0)
        {
            return CountAvailablePreparedSpell(spell) > 0;
        }

        if (SlotsRemaining == null) return false;
        int level = GetCastingSpellLevel(spell);
        if (level < 0 || level >= SlotsRemaining.Length) return false;

        return PreparedSpells.Contains(spell) && SlotsRemaining[level] > 0;
    }

    /// <summary>
    /// The prepared (or known) spells the creature can cast now (the AI's candidate list): a slot or spell per day left
    /// (a 0-level spell only while one of its slots is unspent, SPL-138), a form that can cast
    /// them (wild shape), and the components the spell needs (SpellComponentRules, batch 11 step 17: the one rule the
    /// cast core's Legality stage applies, so the AI never picks a spell it would be refused for want of a pouch or a
    /// divine focus).
    /// </summary>
    public List<SpellData> GetCastablePreparedSpells()
    {
        List<SpellData> castable = CollectCastablePreparedSpells();
        var owner = GetComponent<CharacterController>();
        if (owner != null)
            castable.RemoveAll(spell => spell != null && SpellComponentRules.Refusal(owner, spell, null, out _) != null);
        return castable;
    }

    private List<SpellData> CollectCastablePreparedSpells()
    {
        var castable = new List<SpellData>();

        // ── Spontaneous caster: return all known spells that have available slots ──
        // The same predicate as the NPC cast executor and counterspelling (CanCast, SPL-123).
        if (IsSpontaneousCaster && !HasPreparedSlots)
        {
            AddCastableSpontaneousSpells(castable);
            return castable;
        }

        // ── Prepared caster: check slot system ──
        // One entry per spell and preparation metamagic, as the spell menu lists them (GetUniqueAvailableSpells): a slot
        // prepared with metamagic gives its metamagic spell (BuildPreparedMetamagicSlotSpell), which the AI casts with that
        // metamagic and that slot (batch 11 step 21); a plain slot gives the plain spell.
        if (UsesPreparedSlotSystem && SpellSlots.Count > 0)
        {
            var seen = new HashSet<string>();
            foreach (var slot in SpellSlots)
            {
                if (!slot.HasSpell) continue;

                string key = slot.PreparedSpell.SpellId + "|" + (slot.HasMetamagic ? slot.AppliedMetamagic.GetSlotKey() : "");
                if (slot.CanCast && KeyScoreAllowsSlot(slot) && !seen.Contains(key) // 0-level slots too (SPL-138)
                    && !IsBlockedByWildShape(slot.PreparedSpell, slot.AppliedMetamagic))
                {
                    seen.Add(key);
                    castable.Add(slot.HasMetamagic ? BuildPreparedMetamagicSlotSpell(slot) : slot.PreparedSpell);
                }
            }
        }
        else
        {
            foreach (var spell in PreparedSpells)
            {
                if (CanCastSpell(spell))
                    castable.Add(spell);
            }
        }

        // A multiclass caster's spontaneous classes too (batch 15 step 7, SPL-011): their known spells with a spell per
        // day left, after the prepared ones; a spell already listed as prepared is listed once (the cast takes the
        // prepared slot first, CastingClassFor).
        if (IsSpontaneousCaster)
            AddCastableSpontaneousSpells(castable);
        return castable;
    }

    /// <summary>
    /// Adds every spontaneous class's known spells that can be cast now (<see cref="CanCast"/>) to
    /// <paramref name="castable"/>, the classes in order (Sorcerer, Bard), each spell once.
    /// </summary>
    private void AddCastableSpontaneousSpells(List<SpellData> castable)
    {
        for (int c = 0; c < _spontaneousClasses.Count; c++)
        {
            SpontaneousCastingData d = _spontaneousClasses[c];
            if (d == null || !d.IsInitialized)
                continue;
            foreach (string spellId in d.GetAllKnownSpellIds())
            {
                if (castable.Any(s => s != null && s.SpellId == spellId && !s.IsPreparedMetamagicSlotSpell))
                    continue;
                SpellData spell = SpellDatabase.GetSpell(spellId);
                if (spell != null && CanCast(spell))
                    castable.Add(spell);
            }
        }
    }

    /// <summary>
    /// Whether the creature can cast at least one spell now: a slot or spell per day left, a form that can cast it, and
    /// its components (SpellComponentRules, batch 11 step 17), for a prepared and a spontaneous caster alike; the same
    /// answer as a non-empty <see cref="GetCastablePreparedSpells"/>. The AI's "can still cast" tests ask it. The PC's
    /// Cast Spell button asks <see cref="HasAnySpellWithSlotLeft"/> instead, so a spell refused for its components is
    /// refused with a log line when picked (GameManager.OnSpellSelectedWithMetamagic).
    /// </summary>
    public bool HasAnyCastablePreparedSpell()
    {
        var owner = GetComponent<CharacterController>();
        if (UsesPreparedSlotSystem && SpellSlots.Count > 0)
        {
            // Any slot, 0-level included, with a spell and not used (SPL-138), that the current form can cast; or a
            // multiclass caster's spontaneous spell (batch 15 step 7, SPL-011)
            if (SpellSlots.Any(s => s.CanCast && KeyScoreAllowsSlot(s) && !IsBlockedByWildShape(s.PreparedSpell, s.AppliedMetamagic)
                                       && (owner == null || SpellComponentRules.Refusal(owner, s.PreparedSpell, null, out _) == null)))
                return true;
            return IsSpontaneousCaster && GetCastablePreparedSpells().Count > 0;
        }
        return GetCastablePreparedSpells().Count > 0;
    }

    /// <summary>
    /// <see cref="HasAnyCastablePreparedSpell"/> without the component test: a slot or spell per day left that the
    /// current form can cast. The PC's Cast Spell button (ActionButtonPanel, GameManager.OnCastSpellButtonPressed) asks
    /// it, so the spell menu opens and a spell the PC lacks the components for is refused with its reason when picked.
    /// </summary>
    public bool HasAnySpellWithSlotLeft()
    {
        if (UsesPreparedSlotSystem && SpellSlots.Count > 0)
            return SpellSlots.Any(s => s.CanCast && KeyScoreAllowsSlot(s) && !IsBlockedByWildShape(s.PreparedSpell, s.AppliedMetamagic))
                   || (IsSpontaneousCaster && CollectCastablePreparedSpells().Count > 0); // a multiclass caster's spontaneous spells (SPL-011)
        return CollectCastablePreparedSpells().Count > 0;
    }

    // ========== SLOT MANAGEMENT ==========

    /// <summary>
    /// Check if the character can cast a specific spell (has slots remaining), 0-level spells included (SPL-138).
    /// One availability predicate for PCs and NPCs (SPL-123): the NPC cast executor and the counterspell
    /// availability check (CharacterController.HasSpellAvailableForCounter) ask it directly; the PC combat menu's
    /// Cast Spell button (ActionButtonPanel, through HasAnySpellWithSlotLeft) and the AI candidate list
    /// (AIService.SelectSpell) go through <see cref="GetCastablePreparedSpells"/>, and the character sheet through
    /// <see cref="CanCastSpell"/> (which adds the Silence test), both of which call it for a spontaneous caster.
    /// </summary>
    public bool CanCast(SpellData spell)
    {
        if (spell == null) return false;
        if (IsBlockedByWildShape(spell)) return false;

        // A spontaneous caster (sorcerer, bard, a dragon casting as a sorcerer) casts any spell it knows
        // by spending a slot of that level (PHB p.54, p.28; MM p.69). Its known spells and slots live in
        // SpontaneousData, which CastSpellFromSlot spends from; the legacy SlotsRemaining view is empty
        // until the first cast, so reading it refused every spell on the NPC path (SPL-123).
        // A key score below 10 + the spell level casts nothing of that level (PHB p.54, p.28; R2, CHR-116), checked here
        // too, so a score lowered after the slots were set (ability damage) also refuses the cast.
        // The level the class knows the spell at (R5; SPL-008): a bard's See Invisibility is a 3rd-level bard spell.
        // A multiclass caster may cast from either: a spontaneous class's spell per day or a prepared slot (PHB p.59;
        // batch 15 step 7, SPL-011), as CastingClassFor picks.
        if (SpontaneousSourceFor(spell, null, requireKeyScore: true) != null)
            return true;
        if (IsSpontaneousCaster && !HasPreparedSlots)
            return false;

        // A prepared caster's slots decide, as its spend does (CastSpellFromSlot reads SpellSlots): the legacy
        // SlotsRemaining view is as long as the caster's own slot table, so a slot above it (one a test or a scenario
        // adds) would be refused here though the spend takes it (batch 12 step 9: the cast core's slot test, SPL-160).
        if (UsesPreparedSlotSystem && SpellSlots.Count > 0)
        {
            return CountAvailablePreparedSpell(spell) > 0;
        }

        if (SlotsRemaining == null) return false;
        int legacyLevel = GetCastingSpellLevel(spell);
        if (legacyLevel < 0 || legacyLevel >= SlotsRemaining.Length) return false;

        return SlotsRemaining[legacyLevel] > 0;
    }

    /// <summary>
    /// Check if the character can cast a spell with metamagic applied: what CastWizardSpellWithMetamagic would spend
    /// (batch 11 step 21): a spontaneous caster's known spell with a spell per day of the effective level left (SPL-040),
    /// or a prepared slot holding the spell with that metamagic (SPL-012).
    /// </summary>
    public bool CanCastWithMetamagic(SpellData spell, MetamagicData metamagic) => CanCastWithMetamagic(spell, metamagic, null);

    /// <summary>
    /// <see cref="CanCastWithMetamagic(SpellData, MetamagicData)"/> as <paramref name="className"/> when it is given (the
    /// cast's source names the class; batch 15 step 7, SPL-011): what CastWizardSpellWithMetamagic would spend as it.
    /// </summary>
    public bool CanCastWithMetamagic(SpellData spell, MetamagicData metamagic, string className)
    {
        if (spell == null) return false;
        if (!string.IsNullOrWhiteSpace(className))
            return !IsBlockedByWildShape(spell, metamagic) && CastingClassFor(spell, metamagic, className) != null;
        if (metamagic == null || !metamagic.HasAnyMetamagic)
            return CanCast(spell);
        if (IsBlockedByWildShape(spell, metamagic)) return false;

        // The spell's level for this caster (R5; SPL-008) + the adjustment; a prepared metamagic spell may sit in a higher
        // slot (R4, PHB p.178), as CastWizardSpellWithMetamagic spends. A multiclass caster may cast from either (SPL-011).
        if (SpontaneousSourceFor(spell, metamagic, requireKeyScore: true) != null)
            return true;
        if (IsSpontaneousCaster && !HasPreparedSlots)
            return false;

        return PreparedMetamagicSlotFor(spell, metamagic, null) != null;
    }

    /// <summary>
    /// Get the highest spell slot level available to this caster.
    /// </summary>
    public int GetHighestSlotLevel()
    {
        if (SpellSlots == null || SpellSlots.Count == 0)
            return -1;

        int highest = -1;
        for (int i = 0; i < SpellSlots.Count; i++)
        {
            SpellSlot slot = SpellSlots[i];
            if (slot == null)
                continue;
            highest = Mathf.Max(highest, slot.Level);
        }

        return highest;
    }

    /// <summary>
    /// Check if a slot at a specific level is available: a spontaneous caster's spell per day of that level
    /// (SpontaneousData, the slots its metamagic casts spend, PHB p.88; batch 11 step 21, SPL-040), else a prepared slot
    /// that can be cast. The combat metamagic panel asks it for the effective level.
    /// </summary>
    public bool HasSlotAtLevel(int level) => HasSlotAtLevel(level, null);

    /// <summary>
    /// <see cref="HasSlotAtLevel(int)"/> for <paramref name="className"/> when it is given (the metamagic panel of a
    /// spontaneous class's menu entry; batch 15 step 7, SPL-011), else for any of the caster's classes: a spontaneous
    /// class's spell per day of that level, or a prepared slot of it.
    /// </summary>
    public bool HasSlotAtLevel(int level, string className)
    {
        if (level < 0)
            return false;

        for (int i = 0; i < _spontaneousClasses.Count; i++)
        {
            SpontaneousCastingData d = _spontaneousClasses[i];
            if (d == null || !d.IsInitialized)
                continue;
            if (!string.IsNullOrWhiteSpace(className) && !string.Equals(d.CasterClassName, className, System.StringComparison.OrdinalIgnoreCase))
                continue;
            if (CasterClassRegistry.KeyScoreAllows(Stats, d.CasterClassName, level) && d.GetSlotsRemaining(level) > 0)
                return true;
        }
        if (IsSpontaneousCaster && !HasPreparedSlots)
            return false;

        return SpellSlots.Any(s => s != null && s.Level == level && s.CanCast && KeyScoreAllowsSlotLevel(s)
            && (string.IsNullOrWhiteSpace(className) || string.Equals(s.CasterClassName, className, System.StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    /// Get the maximum spell level this caster can cast, considering class and ability scores.
    /// For prepared casters: highest slot level. For spontaneous: highest castable level.
    /// For partial casters: highest spell level from progression. Returns 0 if not a caster.
    /// </summary>
    public int GetMaxCastableSpellLevel()
    {
        int best = 0;

        // Prepared caster (Wizard, Cleric, Druid)
        int slotLevel = GetHighestSlotLevel();
        if (slotLevel > best) best = slotLevel;

        // Spontaneous classes (Sorcerer, Bard), each its own (SPL-011)
        for (int i = 0; i < _spontaneousClasses.Count; i++)
        {
            SpontaneousCastingData d = _spontaneousClasses[i];
            if (d == null || !d.IsInitialized) continue;
            int spontLevel = d.GetHighestCastableLevel();
            if (spontLevel > best) best = spontLevel;
        }

        // Partial caster (Ranger, Paladin)
        if (IsPartialCaster && PartialData != null)
        {
            int partialLevel = PartialData.GetHighestSpellLevel();
            if (partialLevel > best) best = partialLevel;
        }

        return best;
    }

    /// <summary>
    /// Get the list of metamagic feats the character knows (from CharacterStats.Feats).
    /// </summary>
    public List<MetamagicFeatId> GetKnownMetamagicFeats()
    {
        var result = new List<MetamagicFeatId>();
        if (Stats == null || Stats.Feats == null) return result;

        foreach (var mmId in MetamagicData.AllMetamagicFeats)
        {
            string featName = MetamagicData.GetFeatName(mmId);
            if (Stats.HasFeat(featName))
                result.Add(mmId);
        }
        return result;
    }

    /// <summary>
    /// Check if the character knows any metamagic feats.
    /// </summary>
    public bool HasAnyMetamagicFeat()
    {
        return GetKnownMetamagicFeats().Count > 0;
    }

    /// <summary>
    /// Consume a spell slot for the given spell level, 0-level included (SPL-138).
    /// For both Wizards and Clerics: uses slot-based system.
    /// Returns true if successful.
    /// </summary>
    public bool ConsumeSlot(int spellLevel)
    {
        if (spellLevel < 0 || SlotsRemaining == null) return false;
        if (spellLevel >= SlotsRemaining.Length || SlotsRemaining[spellLevel] <= 0)
            return false;

        if (SpellSlots.Count > 0)
        {
            // Use slot-based system for both Wizards and Clerics
            var slot = SpellSlots.FirstOrDefault(s => s.Level == spellLevel && s.CanCast && KeyScoreAllowsSlotLevel(s));
            if (slot == null) return false;
            slot.Cast();
            SyncSlotsRemainingFromSpellSlots();
            SyncPreparedSpellsFromSlots();
            return true;
        }

        SlotsRemaining[spellLevel]--;
        return true;
    }

    /// <summary>
    /// Get the spell save DC for this caster through the shared rule (<see cref="SpellSaveDCRules"/>, SPL-001),
    /// with the casting class from <see cref="GetCastingClassForSpellDC"/>.
    /// </summary>
    public int GetSpellDC(SpellData spell)
    {
        string castingClass = GetCastingClassForSpellDC(spell);
        return SpellSaveDCRules.Compute(Stats, spell, null, string.IsNullOrWhiteSpace(castingClass) ? null : castingClass);
    }

    /// <summary>
    /// Get the ranged touch attack bonus for spells.
    /// = BAB + DEX modifier + size modifier.
    /// </summary>
    public int GetRangedTouchAttackBonus()
    {
        return Stats.BaseAttackBonus + Stats.DEXMod + Stats.SizeModifier;
    }

    /// <summary>
    /// Get the melee touch attack bonus for spells.
    /// = BAB + STR modifier + size modifier.
    /// </summary>
    public int GetMeleeTouchAttackBonus()
    {
        return Stats.BaseAttackBonus + Stats.MeleeAttackAbilityModifier + Stats.SizeModifier; // Dex without Str (MM p.312; CRE-044)
    }

    /// <summary>
    /// Touch AC of a target for a spell touch attack: <see cref="CharacterStats.TouchArmorClass"/>, the same value weapon
    /// touch attacks and domain powers use (no armor, shield or natural armor; Dexterity, size, deflection, dodge, monk,
    /// rage, condition and Slow terms). A target denied its Dexterity bonus (flat-footed at the start of a battle,
    /// stunned, ...) loses it and its dodge bonuses (CMB-028).
    /// </summary>
    public static int GetTouchAC(CharacterStats target)
    {
        return target.TouchArmorClass;
    }

    /// <summary>
    /// Apply a buff from a spell (e.g., Mage Armor, Shield, stat buffs).
    /// </summary>
    public void ApplyBuff(SpellData spell)
    {
        int duration = spell.BuffDurationRounds;

        if (spell.SpellId == SpellNames.MAGE_ARMOR)
        {
            MageArmorACBonus = spell.BuffACBonus;
            ActiveBuffs[SpellNames.MAGE_ARMOR] = duration;
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: Mage Armor active, +{spell.BuffACBonus} AC (armor)");
        }
        else if (spell.SpellId == SpellNames.SHIELD)
        {
            ActiveBuffs[SpellNames.SHIELD] = duration;
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: Shield active, +{spell.BuffShieldBonus} shield AC");
        }
        else if (!string.IsNullOrEmpty(spell.BuffStatName) && spell.BuffStatBonus != 0)
        {
            // Stat buff (Bull's Strength, Cat's Grace, etc.)
            ActiveBuffs[spell.SpellId] = duration;
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: {spell.Name} active, " +
                      $"+{spell.BuffStatBonus} {spell.BuffStatName} for {duration} rounds");
        }
        else if (spell.BuffAttackBonus != 0 || spell.BuffSaveBonus != 0 || spell.BuffDamageBonus != 0)
        {
            // Combat buff (Bless, Divine Favor, etc.)
            ActiveBuffs[spell.SpellId] = duration;
            string bonuses = "";
            if (spell.BuffAttackBonus != 0) bonuses += $"attack {spell.BuffAttackBonus:+#;-#} ";
            if (spell.BuffDamageBonus != 0) bonuses += $"damage {spell.BuffDamageBonus:+#;-#} ";
            if (spell.BuffSaveBonus != 0) bonuses += $"saves {spell.BuffSaveBonus:+#;-#} ";
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: {spell.Name} active, {bonuses.Trim()}");
        }
        else if (spell.BuffDeflectionBonus != 0 || spell.BuffACBonus != 0)
        {
            ActiveBuffs[spell.SpellId] = duration;
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: {spell.Name} active");
        }
        else if (spell.BuffTempHP > 0)
        {
            ActiveBuffs[spell.SpellId] = duration;
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: {spell.Name} active, +{spell.BuffTempHP} temp HP");
        }
        else
        {
            // Generic buff tracking
            ActiveBuffs[spell.SpellId] = duration;
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: {spell.Name} active");
        }
    }

    /// <summary>
    /// Apply Mage Armor to a target character's SpellcastingComponent.
    /// </summary>
    public static void ApplyMageArmor(CharacterController target, SpellData spell)
    {
        var sc = target.Spellcasting;
        if (sc != null)
        {
            sc.MageArmorACBonus = spell.BuffACBonus;
            sc.ActiveBuffs[SpellNames.MAGE_ARMOR] = -1;
        }
        else
        {
            // Target doesn't have SpellcastingComponent, add one just for the buff
            sc = target.gameObject.AddComponent<SpellcastingComponent>();
            sc.Stats = target.Stats;
            sc.SlotsMax = new int[0];
            sc.SlotsRemaining = new int[0];
            sc.MageArmorACBonus = spell.BuffACBonus;
            sc.ActiveBuffs[SpellNames.MAGE_ARMOR] = -1;
        }
        Debug.Log($"[Spellcasting] Mage Armor applied to {target.Stats.CharacterName}: +{spell.BuffACBonus} AC");
    }

    /// <summary>
    /// Tick buff durations at the start of the caster's turn.
    /// Removes expired buffs.
    /// </summary>
    public void TickBuffs()
    {
        var expired = new List<string>();
        var keys = new List<string>(ActiveBuffs.Keys);
        foreach (string key in keys)
        {
            if (ActiveBuffs[key] > 0)
            {
                ActiveBuffs[key]--;
                if (ActiveBuffs[key] <= 0)
                    expired.Add(key);
            }
            // -1 = indefinite (hours/level), don't tick
        }

        foreach (string key in expired)
        {
            RemoveBuff(key);
        }
    }

    /// <summary>Remove a specific buff.</summary>
    public void RemoveBuff(string spellId)
    {
        if (spellId == SpellNames.MAGE_ARMOR)
        {
            MageArmorACBonus = 0;
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: Mage Armor expired");
        }
        else
        {
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: {spellId} buff expired");
        }
        ActiveBuffs.Remove(spellId);
    }

    /// <summary>
    /// Store a held melee touch spell charge on this caster, with the metamagic and a copy of the choices it was cast with.
    /// <paramref name="castingRoundTurn"/> is the caster's turn whose casting's touch is still to come (a Discharge Later
    /// hold), or -1 (the casting's touch was made and missed, or the charge is not from a casting this turn).
    /// </summary>
    public void SetHeldTouchCharge(SpellData spell, MetamagicData metamagic, CastChoices choices = null, int castingRoundTurn = -1,
        int? spellLikeCasterLevel = null)
    {
        HeldTouchSpell = spell;
        HeldTouchMetamagic = metamagic;
        HeldTouchSpellLikeCasterLevel = spell != null ? spellLikeCasterLevel : null;
        HeldTouchChoices = spell != null && choices != null ? choices.Clone() : null;
        HeldTouchCastingRoundTurn = spell != null ? castingRoundTurn : -1;

        if (HeldTouchSpell != null)
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: holding touch charge ({HeldTouchSpell.Name})");
    }

    /// <summary>
    /// Clear any held melee touch charge.
    /// </summary>
    public void ClearHeldTouchCharge(string reason = null)
    {
        if (HeldTouchSpell != null)
        {
            string reasonText = string.IsNullOrEmpty(reason) ? "" : $" ({reason})";
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: held touch charge cleared{reasonText}");
        }

        HeldTouchSpell = null;
        HeldTouchMetamagic = null;
        HeldTouchChoices = null;
        HeldTouchSpellLikeCasterLevel = null;
        HeldTouchCastingRoundTurn = -1;
    }

    /// <summary>
    /// Get the number of Magic Missile missiles at the current caster level.
    /// D&D 3.5: 1 missile at CL1, +1 per 2 CL above 1st (max 5 at CL9).
    /// CL3 = 2 missiles.
    /// </summary>
    public int GetMagicMissileCount()
    {
        int cl = Mathf.Max(1, Stats != null ? Stats.GetCasterLevel("Wizard") : 1);
        return Mathf.Min(5, 1 + (cl - 1) / 2);
    }

    /// <summary>Get a summary string of remaining spell slots.</summary>
    public string GetSlotSummary()
    {
        var classParts = new List<string>();

        // ── Spontaneous classes (Sorcerer/Bard), each its own (SPL-011) ──
        for (int c = 0; c < _spontaneousClasses.Count; c++)
        {
            SpontaneousCastingData d = _spontaneousClasses[c];
            if (d == null || !d.IsInitialized) continue;
            var parts = new List<string>();
            int highest = d.GetHighestKnownSpellLevel();
            for (int i = 0; i <= Mathf.Max(0, highest); i++)
                parts.Add($"L{i}:{d.SlotsRemaining[i]}/{d.SlotsMax[i]}"); // 0-level too (SPL-138)
            classParts.Add($"{d.CasterClassName}[{string.Join(", ", parts)}]");
        }

        // ── Partial caster (Ranger/Paladin) ──
        if (IsPartialCaster && PartialData != null)
        {
            var parts = new List<string>();
            for (int i = 1; i <= 4; i++)
            {
                int max = PartialData.SlotsMax[i];
                if (max <= 0) continue;
                parts.Add($"L{i}:{PartialData.SlotsRemaining[i]}/{max}");
            }
            if (parts.Count > 0)
                classParts.Add($"{PartialData.ClassName}[{string.Join(", ", parts)}]");
        }

        // ── Prepared casters (Wizard/Cleric/Druid) ──
        List<string> classNames = GetPreparedCasterClassNames();
        for (int c = 0; c < classNames.Count; c++)
        {
            string className = classNames[c];
            int[] classMax = GetSlotsMaxForClass(className);
            int[] classRemaining = GetSlotsRemainingForClass(className);
            if (classMax == null || classRemaining == null || classMax.Length == 0)
                continue;

            var parts = new List<string>();
            for (int i = 0; i < classMax.Length; i++)
                parts.Add($"L{i}:{classRemaining[i]}/{classMax[i]}"); // 0-level too (SPL-138)

            classParts.Add($"{className}[{string.Join(", ", parts)}]");
        }

        return classParts.Count > 0 ? string.Join(" | ", classParts) : "None";
    }

    /// <summary>
    /// Get list of spells the character can currently cast (has slots for).
    /// </summary>
    public List<SpellData> GetCastableSpells()
    {
        var castable = new List<SpellData>();
        foreach (var spell in KnownSpells)
        {
            if (CanCast(spell))
                castable.Add(spell);
        }
        return castable;
    }

    /// <summary>Whether the character has at least one spell they can currently cast.</summary>
    public bool HasAnyCastableSpell()
    {
        return GetCastableSpells().Count > 0;
    }

    /// <summary>Get remaining slots for a specific spell level.</summary>
    public int GetSlotsRemaining(int level)
    {
        if (level < 0)
            return 0;

        int total = 0;
        foreach (string className in GetPreparedCasterClassNames())
        {
            int[] classRemaining = GetSlotsRemainingForClass(className);
            if (classRemaining != null && level < classRemaining.Length)
                total += classRemaining[level];
        }

        return total;
    }

    /// <summary>Get maximum slots for a specific spell level.</summary>
    public int GetMaxSlots(int level)
    {
        if (level < 0)
            return 0;

        int total = 0;
        foreach (string className in GetPreparedCasterClassNames())
        {
            int[] classMax = GetSlotsMaxForClass(className);
            if (classMax != null && level < classMax.Length)
                total += classMax[level];
        }

        return total;
    }

    /// <summary>
    /// Reset the quickened spell tracking for a new round.
    /// Called at the start of each combat round (when PC1's turn begins).
    /// </summary>
    public void ResetQuickenedSpellTracking()
    {
        HasCastQuickenedSpellThisRound = false;
    }

    /// <summary>
    /// Record that this character has cast a quickened spell this round.
    /// </summary>
    public void MarkQuickenedSpellCast()
    {
        HasCastQuickenedSpellThisRound = true;
        Debug.Log($"[Spellcasting] {Stats.CharacterName}: Quickened spell cast this round (limit reached)");
    }

    /// <summary>
    /// Check if this character can use Quicken Spell metamagic this round.
    /// D&D 3.5e: Only one quickened spell per round.
    /// </summary>
    public bool CanUseQuickenSpell()
    {
        return !HasCastQuickenedSpellThisRound;
    }

    /// <summary>
    /// Rest to restore all spell slots to maximum.
    /// For both Wizards and Clerics: restores all SpellSlot.IsUsed to false.
    /// Prepared spells stay the same unless re-prepared.
    /// </summary>
    public void RestoreAllSlots()
    {
        // Every casting subsystem a character has is restored (batch 15 step 7, SPL-011): a Wizard/Sorcerer regains its
        // wizard slots and a Cleric/Paladin its cleric slots too (PHB p.59).
        bool restoredOther = false;

        // ── Spontaneous classes: restore each one's spells per day ──
        if (IsSpontaneousCaster && SpontaneousData != null)
        {
            for (int c = 0; c < _spontaneousClasses.Count; c++)
            {
                SpontaneousCastingData d = _spontaneousClasses[c];
                if (d == null) continue;
                for (int i = 0; i < 10; i++)
                    d.SlotsRemaining[i] = d.SlotsMax[i];
            }
            // Sync legacy arrays (the prepared primary class's view when there is one, below)
            SlotsMax = SpontaneousData.GetSlotsMaxArray();
            SlotsRemaining = SpontaneousData.GetSlotsRemainingArray();
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: Spontaneous spell slots restored - {GetSlotSummary()}");
            restoredOther = true;
        }

        // ── Partial caster: restore PartialData slots ──
        if (IsPartialCaster && PartialData != null)
        {
            for (int i = 0; i < PartialData.SlotsRemaining.Length; i++)
                PartialData.SlotsRemaining[i] = PartialData.SlotsMax[i];
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: Partial caster spell slots restored - {GetSlotSummary()}");
            restoredOther = true;
        }

        if (restoredOther && SpellSlots.Count == 0)
            return;

        // ── Prepared caster: restore via slot system ──
        if (SpellSlots.Count > 0)
        {
            foreach (var slot in SpellSlots)
            {
                slot.Rest(); // Marks as not used, keeps prepared spell
            }
            SyncSlotsRemainingFromSpellSlots();
            SyncPreparedSpellsFromSlots();
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: Spell slots restored - {GetSlotSummary()}");
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: Prepared spells unchanged: {GetSlotDetails()}");
        }
        else
        {
            if (SlotsMax == null) return;
            SlotsRemaining = (int[])SlotsMax.Clone();
            Debug.Log($"[Spellcasting] {Stats.CharacterName}: All spell slots restored - {GetSlotSummary()}");
        }
    }

    /// <summary>
    /// Calculate the effective spell slot level cost for a spell with metamagic.
    /// Used by CombatUI for displaying slot cost.
    /// </summary>
    public int CalculateSpellSlotCost(SpellData spell, MetamagicData metamagic)
    {
        int level = GetCastingSpellLevel(spell); // R5
        if (metamagic == null || !metamagic.HasAnyMetamagic) return level;
        return metamagic.GetEffectiveSpellLevel(level);
    }

#if UNITY_EDITOR
    /// <summary>
    /// Scenario harness seam (editor only, batch 11 step 25): widens <paramref name="className"/>'s slot table to
    /// <paramref name="level"/>, so a slot a scenario added at that level counts for the slot test (CanCast reads the
    /// table, SpellSlotTables, which has no slot above the class level's highest spell level). Then resyncs the remaining counts from the slots.
    /// </summary>
    internal void Harness_WidenClassSlotTable(string className, int level)
    {
        if (string.IsNullOrEmpty(className) || level < 0)
            return;
        _slotsMaxByClass.TryGetValue(className, out int[] max);
        if (max == null || max.Length <= level)
        {
            int[] widened = new int[level + 1];
            if (max != null)
                System.Array.Copy(max, widened, max.Length);
            _slotsMaxByClass[className] = widened;
        }
        int[] table = _slotsMaxByClass[className];
        table[level] = Mathf.Max(table[level], SpellSlots.Count(sl => sl != null && sl.Level == level
            && string.Equals(sl.CasterClassName, className, System.StringComparison.OrdinalIgnoreCase)));
        SyncSlotsRemainingFromSpellSlots();
    }
#endif
}
