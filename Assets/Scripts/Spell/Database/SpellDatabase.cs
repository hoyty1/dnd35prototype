// ============================================================================
// SpellDatabase.cs — Core infrastructure for the spell database
// Contains: Init(), GetSpell(), GetAllSpells(), Count, Register() helper
// Registration methods are in separate partial class files by starting letter.
// ============================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Static database of all spells in the game.
/// D&D 3.5e PHB spell definitions for Wizard and Cleric (levels 0-2).
///
/// Spell Status Key:
///   FUNCTIONAL = Full mechanics implemented (damage, healing, buffs, saves)
///   PLACEHOLDER = Description only, mechanics not yet implemented
///
/// Total spells: ~140 (Wizard 0/1/2 + Cleric 0/1/2)
/// Functional: ~60-70% (combat-relevant spells)
/// Placeholder: ~30-40% (summoning, illusions, complex utility)
///
/// This is a partial class — registration methods are split across alphabetical files:
///   SpellDatabase_A.cs ... SpellDatabase_Z.cs (as needed)
/// </summary>
public static partial class SpellDatabase
{
    private static Dictionary<string, SpellData> _spells;
    private static Dictionary<string, string> _spellAliases;
    private static bool _initialized;
    private static readonly List<string> _legacyDurationSpellIds = new List<string>();

    /// <summary>Spells registration had to give a duration because they set only the legacy BuffDurationRounds (SPL-002); empty when every spell sets its own.</summary>
    public static IReadOnlyList<string> LegacyDurationSpellIds => _legacyDurationSpellIds;

    public static void Init()
    {
        if (_initialized) return;
        _initialized = true;
        _spells = new Dictionary<string, SpellData>();
        _legacyDurationSpellIds.Clear();
        _unregisteredDescriptorIds.Clear();
        _spellAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);


        // ================================================================
        //  SPELL REGISTRATION (ALPHABETICAL FILES)
        // ================================================================
        RegisterSpellsA();
        RegisterSpellsB();
        RegisterSpellsC();
        RegisterSpellsD();
        RegisterSpellsE();
        RegisterSpellsF();
        RegisterSpellsG();
        RegisterSpellsH();
        RegisterSpellsI();
        RegisterSpellsJ();
        RegisterSpellsK();
        RegisterSpellsL();
        RegisterSpellsM();
        RegisterSpellsN();
        RegisterSpellsO();
        RegisterSpellsP();
        RegisterSpellsR();
        RegisterSpellsS();
        RegisterSpellsT();
        RegisterSpellsU();
        RegisterSpellsV();
        RegisterSpellsW();
        RegisterSpellsZ();

        AnnotateDomainAvailabilityFromDomainDatabase();
        AnnotateSpellDescriptors();

        // The adept list (DMG p.108; batch 15 step 10, CHR-024, CHR-110): an "Adept" class entry on every listed spell the
        // database holds, so the adept's spell levels are read like any class's. The spells the game lacks are SPL-347.
        List<string> adeptMissing = AdeptSpellList.AnnotateSpellDatabase(GetSpellQuiet);
        if (adeptMissing.Count > 0)
            Debug.Log($"[SpellDatabase] Adept list (DMG p.108): {adeptMissing.Count} spells not in the database (SPL-347): {string.Join(", ", adeptMissing)}");

        // Initialize the spell component system (tracks costly material components)
        SpellComponentRegistry.Init();

        // Reclassify spells into expanded effect types for AI tactical awareness
        SpellCategoryClassifier.ReclassifyAll();

        int total = _spells.Count;
        int functional = 0;
        int placeholder = 0;
        foreach (var s in _spells.Values)
        {
            if (s.IsPlaceholder) placeholder++;
            else functional++;
        }
        Debug.Log($"[SpellDatabase] Initialized with {total} spells ({functional} functional, {placeholder} placeholders).");
    }

    private static void Register(SpellData spell)
    {
        if (spell == null || string.IsNullOrWhiteSpace(spell.SpellId))
        {
            Debug.LogWarning("[SpellDatabase] Attempted to register a null/invalid spell.");
            return;
        }

        spell.EnsureAvailabilityFromLegacyClassList();

        // The material, focus and divine focus flags come from the spell's PHB Components line (batch 11 step 17).
        if (!SpellComponentLines.Apply(spell))
            Debug.LogWarning($"[SpellDatabase] {spell.SpellId} has no Components line in SpellComponentLines; it is cast with no material, focus or divine focus component. Add its PHB line.");

        // SPL-002: a spell that sets only the legacy BuffDurationRounds would keep the Instantaneous default and get a
        // 0-round effect. Every registered spell now sets its PHB duration; this catches a new one that does not.
        if (SpellDurationRules.NormalizeLegacyDuration(spell))
        {
            _legacyDurationSpellIds.Add(spell.SpellId);
            Debug.LogWarning($"[SpellDatabase] {spell.SpellId} sets only the legacy BuffDurationRounds; treated as {SpellDurationRules.Describe(spell)}. Set DurationType, DurationValue and DurationScalesWithLevel.");
        }

        _spells[spell.SpellId] = spell;
    }

    private static void RegisterAlias(string aliasSpellId, string canonicalSpellId)
    {
        if (string.IsNullOrWhiteSpace(aliasSpellId) || string.IsNullOrWhiteSpace(canonicalSpellId))
            return;

        if (string.Equals(aliasSpellId, canonicalSpellId, StringComparison.OrdinalIgnoreCase))
            return;

        _spellAliases[aliasSpellId] = canonicalSpellId;
    }

    private static void RegisterClassSpellAlias(string aliasSpellId, string canonicalSpellId, string className, int spellLevel, string domain = null)
    {
        RegisterAlias(aliasSpellId, canonicalSpellId);

        if (_spells.TryGetValue(canonicalSpellId, out SpellData canonicalSpell))
        {
            canonicalSpell.AddAvailability(className, spellLevel, domain);
        }
        else
        {
            Debug.LogWarning($"[SpellDatabase] Could not register alias '{aliasSpellId}' -> '{canonicalSpellId}' because canonical spell is missing.");
        }
    }

    private static void AnnotateDomainAvailabilityFromDomainDatabase()
    {
        DomainDatabase.Init();
        List<DomainData> domains = DomainDatabase.GetAllDomains();
        foreach (DomainData domain in domains)
        {
            if (domain?.DomainSpells == null)
                continue;

            foreach (KeyValuePair<int, string> entry in domain.DomainSpells)
            {
                SpellData spell = GetSpell(entry.Value);
                if (spell == null)
                    continue;

                spell.AddAvailability("Cleric", entry.Key, domain.Name);
            }
        }
    }

    /// <summary>
    /// Annotate spells with D&D 3.5e descriptors used for domain caster level bonuses.
    /// Auto-detects from school/properties, then applies explicit overrides per PHB.
    /// </summary>
    private static void AnnotateSpellDescriptors()
    {
        // === Pass 1: Auto-detect descriptors from spell properties ===
        foreach (var spell in _spells.Values)
        {
            if (spell == null) continue;

            // Divination school → Divination descriptor (for Knowledge domain +1 CL)
            if (string.Equals(spell.School, "Divination", StringComparison.OrdinalIgnoreCase))
                spell.Descriptors |= SpellDescriptor.Divination;

            // Healing subschool: Conjuration(Healing) spells that heal HP
            if (spell.EffectType == SpellEffectType.Healing &&
                string.Equals(spell.School, "Conjuration", StringComparison.OrdinalIgnoreCase))
                spell.Descriptors |= SpellDescriptor.Healing;

            // Fire damage type
            if (!string.IsNullOrEmpty(spell.DamageType))
            {
                string dt = spell.DamageType.ToLowerInvariant();
                if (dt.Contains("fire")) spell.Descriptors |= SpellDescriptor.Fire;
                if (dt.Contains("cold")) spell.Descriptors |= SpellDescriptor.Cold;
                if (dt.Contains("acid")) spell.Descriptors |= SpellDescriptor.Acid;
                if (dt.Contains("electric") || dt.Contains("lightning")) spell.Descriptors |= SpellDescriptor.Electricity;
                if (dt.Contains("sonic")) spell.Descriptors |= SpellDescriptor.Sonic;
                if (dt.Contains("force")) spell.Descriptors |= SpellDescriptor.Force;
            }
        }

        // === Pass 2: Explicit [Good] descriptor spells (PHB) ===
        // Bless and Aid carry no alignment descriptor (PHB p.205, p.196: Enchantment (Compulsion) [Mind-Affecting]); they
        // were listed [Good] until batch 15 step 6, which made a cleric's alignment ban (R6) read these passes (SPL-191,
        // SPL-228). Their [Mind-Affecting] is in the pass below.
        SetDescriptor(SpellNames.CONSECRATE, SpellDescriptor.Good);
        SetDescriptor(SpellNames.HOLY_SMITE, SpellDescriptor.Good);
        SetDescriptor(SpellNames.PROTECTION_FROM_EVIL, SpellDescriptor.Good);
        // The Magic Circle ids are magic_circle_against_*: the old "magic_circle_vs_*" literals named no spell, so the four
        // circles had no alignment descriptor (PHB p.249-250; SPL-035, batch 15 step 5).
        SetDescriptor(SpellNames.MAGIC_CIRCLE_AGAINST_EVIL, SpellDescriptor.Good);
        SetDescriptor("dispel_evil", SpellDescriptor.Good);
        SetDescriptor("holy_aura", SpellDescriptor.Good);
        SetDescriptor("holy_word", SpellDescriptor.Good);

        // === [Evil] descriptor spells ===
        SetDescriptor(SpellNames.DESECRATE, SpellDescriptor.Evil);
        SetDescriptor("desecrate", SpellDescriptor.Evil);
        SetDescriptor("unholy_blight", SpellDescriptor.Evil);
        SetDescriptor(SpellNames.DEATH_KNELL, SpellDescriptor.Evil | SpellDescriptor.Death);
        SetDescriptor(SpellNames.CONTAGION, SpellDescriptor.Evil);
        SetDescriptor(SpellNames.DEATHWATCH, SpellDescriptor.Evil); // Necromancy [Evil] (PHB p.217; batch 15 step 6)
        SetDescriptor("animate_dead", SpellDescriptor.Evil);
        SetDescriptor("create_undead", SpellDescriptor.Evil);
        SetDescriptor("unholy_aura", SpellDescriptor.Evil);
        SetDescriptor("blasphemy", SpellDescriptor.Evil);
        // Fix: Protection from Good has [Evil] descriptor per PHB
        SetDescriptor(SpellNames.PROTECTION_FROM_GOOD, SpellDescriptor.Evil);
        SetDescriptor(SpellNames.MAGIC_CIRCLE_AGAINST_GOOD, SpellDescriptor.Evil);
        SetDescriptor("dispel_good", SpellDescriptor.Evil);

        // === [Lawful] descriptor spells ===
        SetDescriptor("order_wrath", SpellDescriptor.Lawful);
        SetDescriptor("orders_wrath", SpellDescriptor.Lawful);
        SetDescriptor(SpellNames.PROTECTION_FROM_CHAOS, SpellDescriptor.Lawful);
        SetDescriptor(SpellNames.MAGIC_CIRCLE_AGAINST_CHAOS, SpellDescriptor.Lawful);
        SetDescriptor("dispel_chaos", SpellDescriptor.Lawful);
        SetDescriptor("shield_of_law", SpellDescriptor.Lawful);
        SetDescriptor("dictum", SpellDescriptor.Lawful);

        // === [Chaotic] descriptor spells ===
        SetDescriptor(SpellNames.CHAOS_HAMMER, SpellDescriptor.Chaotic);
        SetDescriptor(SpellNames.PROTECTION_FROM_LAW, SpellDescriptor.Chaotic);
        SetDescriptor(SpellNames.MAGIC_CIRCLE_AGAINST_LAW, SpellDescriptor.Chaotic);
        SetDescriptor("dispel_law", SpellDescriptor.Chaotic);
        SetDescriptor("cloak_of_chaos", SpellDescriptor.Chaotic);
        SetDescriptor("word_of_chaos", SpellDescriptor.Chaotic);

        // === [Healing] descriptor — explicit cure spells ===
        SetDescriptor(SpellNames.CURE_MINOR_WOUNDS, SpellDescriptor.Healing);
        SetDescriptor(SpellNames.CURE_LIGHT_WOUNDS, SpellDescriptor.Healing);
        SetDescriptor(SpellNames.CURE_MODERATE_WOUNDS, SpellDescriptor.Healing);
        SetDescriptor(SpellNames.CURE_SERIOUS_WOUNDS, SpellDescriptor.Healing);
        SetDescriptor(SpellNames.CURE_CRITICAL_WOUNDS, SpellDescriptor.Healing);
        SetDescriptor("mass_cure_light_wounds", SpellDescriptor.Healing);
        SetDescriptor("mass_cure_moderate_wounds", SpellDescriptor.Healing);
        SetDescriptor("mass_cure_serious_wounds", SpellDescriptor.Healing);
        SetDescriptor("mass_cure_critical_wounds", SpellDescriptor.Healing);
        SetDescriptor("heal", SpellDescriptor.Healing);
        SetDescriptor("mass_heal", SpellDescriptor.Healing);
        SetDescriptor("remove_blindness_deafness", SpellDescriptor.Healing);
        SetDescriptor(SpellNames.REMOVE_DISEASE, SpellDescriptor.Healing);
        SetDescriptor("remove_paralysis", SpellDescriptor.Healing);
        SetDescriptor("lesser_restoration", SpellDescriptor.Healing);
        SetDescriptor("restoration_lesser", SpellDescriptor.Healing);
        SetDescriptor(SpellNames.NEUTRALIZE_POISON, SpellDescriptor.Healing);
        SetDescriptor("restoration", SpellDescriptor.Healing);
        SetDescriptor("regenerate", SpellDescriptor.Healing);
        SetDescriptor(SpellNames.DELAY_POISON, SpellDescriptor.Healing); // Conjuration (Healing), PHB p.217

        // === [Death] descriptor ===
        SetDescriptor("slay_living", SpellDescriptor.Death);
        SetDescriptor("finger_of_death", SpellDescriptor.Death);
        SetDescriptor("destruction", SpellDescriptor.Death);
        SetDescriptor("wail_of_the_banshee", SpellDescriptor.Death);
        SetDescriptor(SpellNames.CIRCLE_OF_DEATH, SpellDescriptor.Death); // PHB p.209
        SetDescriptor(SpellNames.CAUSE_FEAR, SpellDescriptor.Fear | SpellDescriptor.MindAffecting);

        // === [Sonic] and [Language-Dependent] (PHB spell headers): a bard's countersong covers saves against them
        // (PHB p.29; CHR-026). Sound Burst also gets [Sonic] from its damage type above. A [Language-Dependent] spell has
        // no effect on a target that cannot understand the caster (PHB p.174; LanguageDependentRules, SPL-334).
        SetDescriptor(SpellNames.SOUND_BURST, SpellDescriptor.Sonic);
        SetDescriptor(SpellNames.SHOUT, SpellDescriptor.Sonic);
        SetDescriptor(SpellNames.SHATTER, SpellDescriptor.Sonic);
        SetDescriptor("wail_of_the_banshee", SpellDescriptor.Sonic);
        SetDescriptor("holy_word", SpellDescriptor.Sonic);
        SetDescriptor("blasphemy", SpellDescriptor.Sonic);
        SetDescriptor("dictum", SpellDescriptor.Sonic);
        SetDescriptor("word_of_chaos", SpellDescriptor.Sonic);
        SetDescriptor(SpellNames.ENTHRALL, SpellDescriptor.Sonic | SpellDescriptor.LanguageDependent | SpellDescriptor.MindAffecting);
        SetDescriptor(SpellNames.COMMAND, SpellDescriptor.LanguageDependent);
        SetDescriptor(SpellNames.MASS_SUGGESTION, SpellDescriptor.LanguageDependent | SpellDescriptor.MindAffecting);
        SetDescriptor(SpellNames.SUGGESTION, SpellDescriptor.LanguageDependent | SpellDescriptor.MindAffecting); // PHB p.285 (batch 16 step 8c)

        // === [Fear] / [Mind-Affecting] ===
        SetDescriptor(SpellNames.DOOM, SpellDescriptor.Fear | SpellDescriptor.MindAffecting);
        // Bane is Enchantment (Compulsion) [Fear, Mind-Affecting], with no alignment descriptor (PHB p.203; it was
        // listed [Evil] until the batch 11 step 23 review).
        SetDescriptor(SpellNames.BANE, SpellDescriptor.Fear | SpellDescriptor.MindAffecting);
        SetDescriptor(SpellNames.COMMAND, SpellDescriptor.MindAffecting);
        SetDescriptor(SpellNames.HOLD_PERSON, SpellDescriptor.MindAffecting);
        SetDescriptor(SpellNames.CHARM_PERSON, SpellDescriptor.MindAffecting);
        SetDescriptor(SpellNames.CONFUSION, SpellDescriptor.MindAffecting);
        SetDescriptor(SpellNames.SLEEP, SpellDescriptor.MindAffecting);
        SetDescriptor(SpellNames.DAZE, SpellDescriptor.MindAffecting);
        SetDescriptor(SpellNames.DAZE_MONSTER, SpellDescriptor.MindAffecting);
        SetDescriptor(SpellNames.BLESS, SpellDescriptor.MindAffecting); // PHB p.205 (SPL-191)
        SetDescriptor(SpellNames.AID, SpellDescriptor.MindAffecting);   // PHB p.196 (SPL-228)
        SetDescriptor(SpellNames.COLOR_SPRAY, SpellDescriptor.MindAffecting); // PHB p.210
        SetDescriptor(SpellNames.CRUSHING_DESPAIR, SpellDescriptor.MindAffecting); // PHB p.215
        SetDescriptor(SpellNames.DEEP_SLUMBER, SpellDescriptor.MindAffecting); // PHB p.217
        SetDescriptor(SpellNames.DETECT_THOUGHTS, SpellDescriptor.MindAffecting); // PHB p.220
        SetDescriptor(SpellNames.DOMINATE_ANIMAL, SpellDescriptor.MindAffecting); // PHB p.224
        SetDescriptor(SpellNames.DOMINATE_PERSON, SpellDescriptor.MindAffecting); // PHB p.224
        SetDescriptor(SpellNames.HEROISM, SpellDescriptor.MindAffecting); // PHB p.240
        SetDescriptor(SpellNames.HOLD_ANIMAL, SpellDescriptor.MindAffecting); // PHB p.241
        SetDescriptor(SpellNames.HOLD_MONSTER, SpellDescriptor.MindAffecting); // PHB p.241
        SetDescriptor(SpellNames.HYPNOTIC_PATTERN, SpellDescriptor.MindAffecting); // PHB p.242
        SetDescriptor(SpellNames.HYPNOTISM, SpellDescriptor.MindAffecting); // PHB p.242
        SetDescriptor(SpellNames.LULLABY, SpellDescriptor.MindAffecting); // PHB p.249
        SetDescriptor(SpellNames.MIND_FOG, SpellDescriptor.MindAffecting); // PHB p.253
        SetDescriptor(SpellNames.PRAYER, SpellDescriptor.MindAffecting); // PHB p.264
        SetDescriptor(SpellNames.RAGE, SpellDescriptor.MindAffecting); // PHB p.268
        SetDescriptor(SpellNames.RAINBOW_PATTERN, SpellDescriptor.MindAffecting); // PHB p.268
        SetDescriptor(SpellNames.HIDEOUS_LAUGHTER, SpellDescriptor.MindAffecting); // PHB p.292
        SetDescriptor(SpellNames.TOUCH_OF_IDIOCY, SpellDescriptor.MindAffecting); // PHB p.294
        SetDescriptor(SpellNames.ZONE_OF_TRUTH, SpellDescriptor.MindAffecting); // PHB p.303
        SetDescriptor(SpellNames.PHANTASMAL_KILLER, SpellDescriptor.Fear | SpellDescriptor.MindAffecting); // PHB p.260

        // === [Light] ===
        SetDescriptor(SpellNames.CONTINUAL_FLAME, SpellDescriptor.Light);
        SetDescriptor(SpellNames.LIGHT, SpellDescriptor.Light);          // PHB p.248 (batch 17 step 5b)
        SetDescriptor(SpellNames.DANCING_LIGHTS, SpellDescriptor.Light); // PHB p.216
        SetDescriptor(SpellNames.FLARE, SpellDescriptor.Light);
        SetDescriptor(SpellNames.DAYLIGHT, SpellDescriptor.Light);    // PHB p.216 (SPL-213; batch 16 step 8b)
        SetDescriptor(SpellNames.FAERIE_FIRE, SpellDescriptor.Light); // PHB p.229 (batch 16 step 8b)
        // Flame Strike is Evocation [Fire] only (PHB p.231; its [Fire] comes from the damage type above); it was listed
        // [Good] until batch 15 step 6 (SPL-107).

        // === [Darkness] ===
        SetDescriptor(SpellNames.DARKNESS, SpellDescriptor.Darkness);
        SetDescriptor(SpellNames.DEEPER_DARKNESS, SpellDescriptor.Darkness); // PHB p.217 (batch 16 step 8b)

        // === Energy, element and [Force] descriptors that no damage type above gives ===
        SetDescriptor(SpellNames.ACID_FOG, SpellDescriptor.Acid); // PHB p.196
        SetDescriptor(SpellNames.CREATE_WATER, SpellDescriptor.Water); // PHB p.215
        SetDescriptor(SpellNames.FLAME_ARROW, SpellDescriptor.Fire); // PHB p.231
        SetDescriptor(SpellNames.RESILIENT_SPHERE, SpellDescriptor.Force); // PHB p.258
        SetDescriptor(SpellNames.SLEET_STORM, SpellDescriptor.Cold); // PHB p.280
        SetDescriptor(SpellNames.WALL_OF_FORCE, SpellDescriptor.Force); // PHB p.298
        SetDescriptor(SpellNames.WALL_OF_ICE, SpellDescriptor.Cold); // PHB p.299
        SetDescriptor(SpellNames.WHISPERING_WIND, SpellDescriptor.Air); // PHB p.301
        SetDescriptor(SpellNames.WIND_WALL, SpellDescriptor.Air); // PHB p.302

        int annotated = 0;
        foreach (var spell in _spells.Values)
        {
            if (spell != null && spell.Descriptors != SpellDescriptor.None)
                annotated++;
        }
        Debug.Log($"[SpellDatabase] Annotated {annotated} spells with descriptors.");
        if (_unregisteredDescriptorIds.Count > 0)
            Debug.Log($"[SpellDatabase] {_unregisteredDescriptorIds.Count} descriptor ids name no registered spell (not built yet): {string.Join(", ", _unregisteredDescriptorIds)}.");
    }

    private static readonly List<string> _unregisteredDescriptorIds = new List<string>();

    /// <summary>
    /// The ids AnnotateSpellDescriptors names that no registered spell has (spells not built yet), so a misspelt id shows
    /// here instead of being skipped silently (SPL-035: the Magic Circle literals named no spell; pinned by
    /// Tests.Combat.MagicCircleRulesTests).
    /// </summary>
    internal static IReadOnlyList<string> UnregisteredDescriptorIds
    {
        get { Init(); return _unregisteredDescriptorIds; }
    }

    /// <summary>Add a descriptor to a spell by ID or alias; an id with no registered spell is listed in <see cref="UnregisteredDescriptorIds"/>.</summary>
    private static void SetDescriptor(string spellId, SpellDescriptor descriptor)
    {
        if (string.IsNullOrEmpty(spellId)) return;
        if (_spells.TryGetValue(spellId, out SpellData spell)
            || (_spellAliases.TryGetValue(spellId, out string canonical) && _spells.TryGetValue(canonical, out spell)))
            spell.Descriptors |= descriptor;
        else if (!_unregisteredDescriptorIds.Contains(spellId))
            _unregisteredDescriptorIds.Add(spellId);
    }

    /// <summary>Get a spell by ID. Returns null if not found.</summary>
    public static SpellData GetSpell(string spellId)
    {
        Init();

        if (string.IsNullOrWhiteSpace(spellId))
            return null;

        if (_spells.TryGetValue(spellId, out SpellData spell))
            return spell;

        if (_spellAliases.TryGetValue(spellId, out string canonicalId) &&
            _spells.TryGetValue(canonicalId, out spell))
            return spell;

        Debug.LogWarning($"[SpellDatabase] Spell not found: {spellId}");
        return null;
    }

    /// <summary>
    /// <see cref="GetSpell"/> without the warning for an id with no spell: for data that names spells the game may lack
    /// on purpose (the DMG sample lists, NpcSpellLoadouts DR4; batch 15 step 8). Returns null if not found.
    /// </summary>
    public static SpellData GetSpellQuiet(string spellId)
    {
        Init();
        if (string.IsNullOrWhiteSpace(spellId))
            return null;
        if (_spells.TryGetValue(spellId, out SpellData spell))
            return spell;
        if (_spellAliases.TryGetValue(spellId, out string canonicalId) && _spells.TryGetValue(canonicalId, out spell))
            return spell;
        return null;
    }

    /// <summary>Get a spell by display name (case-insensitive). Returns null if not found.</summary>
    public static SpellData GetSpellByName(string spellName)
    {
        Init();
        if (string.IsNullOrWhiteSpace(spellName))
            return null;

        foreach (var spell in _spells.Values)
        {
            if (string.Equals(spell.Name, spellName, System.StringComparison.OrdinalIgnoreCase))
                return spell;
        }

        Debug.LogWarning($"[SpellDatabase] Spell not found by name: {spellName}");
        return null;
    }
    private static bool SpellMatchesClass(SpellData spell, string className)
    {
        if (spell == null || string.IsNullOrWhiteSpace(className))
            return false;

        if (spell.AvailableFor != null && spell.AvailableFor.Count > 0)
        {
            return spell.AvailableFor.Any(a =>
                a != null &&
                a.MatchesClass(className) &&
                string.IsNullOrWhiteSpace(a.Domain));
        }

        if (spell.ClassList == null)
            return false;

        for (int i = 0; i < spell.ClassList.Length; i++)
        {
            string cls = spell.ClassList[i];
            if (string.Equals(cls, className, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Get all spells available to a specific class.</summary>
    public static List<SpellData> GetSpellsForClass(string className)
    {
        Init();

        var result = new List<SpellData>();
        foreach (var spell in _spells.Values)
        {
            if (SpellMatchesClass(spell, className))
                result.Add(spell);
        }

        result.Sort((a, b) =>
        {
            int aLevel = a.GetSpellLevelFor(className);
            int bLevel = b.GetSpellLevelFor(className);
            int levelCmp = aLevel.CompareTo(bLevel);
            if (levelCmp != 0) return levelCmp;
            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });

        return result;
    }

    /// <summary>Get all non-placeholder spells available to a specific class.</summary>
    public static List<SpellData> GetImplementedSpellsForClass(string className)
    {
        var result = GetSpellsForClass(className);
        result.RemoveAll(spell => spell == null || spell.IsPlaceholder);
        return result;
    }

    /// <summary>Get all spells of a specific level for a class.</summary>
    public static List<SpellData> GetSpellsForClassAtLevel(string className, int spellLevel)
    {
        Init();
        var result = new List<SpellData>();
        foreach (var spell in _spells.Values)
        {
            if (spell != null && spell.IsAvailableFor(className, spellLevel))
                result.Add(spell);
        }

        result.Sort((a, b) => string.Compare(a.Name, b.Name, System.StringComparison.OrdinalIgnoreCase));
        return result;
    }

    /// <summary>Compatibility alias used by some UIs.</summary>
    public static List<SpellData> GetSpellsByLevelAndClass(int spellLevel, string className)
    {
        return GetSpellsForClassAtLevel(className, spellLevel);
    }

    /// <summary>Get all spells for a specific domain at a spell level.</summary>
    public static List<SpellData> GetDomainSpells(string domainName, int spellLevel)
    {
        Init();

        var result = new List<SpellData>();
        foreach (SpellData spell in _spells.Values)
        {
            if (spell == null || spell.AvailableFor == null)
                continue;

            bool matches = spell.AvailableFor.Any(a =>
                a != null &&
                a.MatchesClass("Cleric") &&
                a.Level == spellLevel &&
                a.MatchesDomain(domainName));

            if (matches)
                result.Add(spell);
        }

        result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return result;
    }

    /// <summary>Returns true if a spell belongs to a domain spell list.</summary>
    public static bool IsSpellInDomain(string spellIdOrName, string domainName)
    {
        if (string.IsNullOrWhiteSpace(spellIdOrName) || string.IsNullOrWhiteSpace(domainName))
            return false;

        SpellData spell = GetSpell(spellIdOrName) ?? GetSpellByName(spellIdOrName);
        if (spell == null || spell.AvailableFor == null)
            return false;

        return spell.AvailableFor.Any(a =>
            a != null &&
            a.MatchesClass("Cleric") &&
            a.MatchesDomain(domainName));
    }

    /// <summary>Get all non-placeholder spells of a specific level for a class.</summary>
    public static List<SpellData> GetImplementedSpellsForClassAtLevel(string className, int spellLevel)
    {
        var result = GetSpellsForClassAtLevel(className, spellLevel);
        result.RemoveAll(spell => spell == null || spell.IsPlaceholder);
        return result;
    }

    /// <summary>Get all registered spells.</summary>
    public static List<SpellData> GetAllSpells()
    {
        Init();
        return new List<SpellData>(_spells.Values);
    }

    /// <summary>Get count of all registered spells.</summary>
    public static int Count
    {
        get
        {
            Init();
            return _spells.Count;
        }
    }
}