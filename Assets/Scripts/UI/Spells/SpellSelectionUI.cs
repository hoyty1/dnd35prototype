using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Spell selection UI for character creation (Step 1: Build Spellbook).
/// Wizards: All cantrips auto-added to spellbook, then select higher-level spells.
/// Clerics: Select orisons (cantrips), higher-level spells are all available.
///
/// D&D 3.5e Spell Rules (PHB p.57):
///   - Wizards: All cantrips automatic, 3 + INT mod 1st-level, 2 2nd-level spells
///   - Clerics: Select 4 orisons, have access to all 1st &amp; 2nd level spells
///   - After spellbook is built, Step 2 (SpellPreparationUI) lets wizard prepare spells into slots.
///
/// Usage: Called from CharacterCreationUI after feat selection for spellcasters.
/// </summary>
public class SpellSelectionUI : MonoBehaviour
{
    // ========== PUBLIC ==========
    /// <summary>Callback when spell selection is confirmed. Returns list of selected SpellIds.</summary>
    public Action<List<string>> OnSpellsConfirmed;

    /// <summary>Whether the spell selection panel is currently open.</summary>
    public bool IsOpen { get; private set; }

    // ========== PRIVATE UI ==========
    private Font _font;
    private GameObject _rootPanel;
    private GameObject _overlayPanel;
    private CanvasGroup _canvasGroup;
    private Text _titleText;
    private Text _subtitleText;
    private Text _selectionCountText;
    private Text _spellDetailText;
    private Button _confirmButton;

    // Filter buttons
    private Button _filterAllButton;
    private Button _filter0Button;
    private Button _filter1Button;
    private Button _filter2Button;

    // Scroll area for spell list
    private GameObject _scrollContent;
    private RectTransform _scrollContentRT;

    // State
    private string _className;
    private int _intMod;
    private int _maxCantrips;    // Max cantrips/orisons to select (4 at level 3)
    private int _maxSpells1st;
    private int _maxSpells2nd;
    private int _currentFilterLevel = -1; // -1 = all, 0/1/2 = specific level
    private bool _cantripSelectionRequired; // true if player must select cantrips
    private int _autoAddedCantripCount;    // number of cantrips auto-added (wizard mode)
    private WizardSpecialization _wizardSpecializationFilter;

    private List<SpellData> _availableSpells = new List<SpellData>();

    /// <summary>
    /// The spell's level on the selecting class's list (R5; batch 15 step 4, SPL-008): the level the spell is learned,
    /// counted and shown at (SpellcastingComponent.SpellLevelForClass, the level slots and casting read).
    /// </summary>
    private int LevelOf(SpellData spell) => SpellcastingComponent.SpellLevelForClass(spell, _className);
    private HashSet<string> _selectedSpellIds = new HashSet<string>();
    private Dictionary<string, SpellRowUI> _spellRows = new Dictionary<string, SpellRowUI>();

    // Level-up mode state
    private bool _isLevelUpMode;
    private CharacterController _levelUpCharacter;
    private SpellcastingComponent _levelUpSpellcasting;
    private HashSet<string> _alreadyKnownSpellIds = new HashSet<string>();
    private int _levelUpSpellsToSelect;
    /// <summary>
    /// The picks of a sorcerer's or bard's level-up by spell level: the open places of each level's own number of spells
    /// known (PHB p.28, p.54; SPL-531). Empty for a wizard, whose new spells are free among the levels she can cast (PHB p.57).
    /// </summary>
    private readonly Dictionary<int, int> _levelUpPicksByLevel = new Dictionary<int, int>();
    private int _levelUpMaxSpellLevel;
    private bool _isWizardInitialSpellbookSelection;
    private readonly HashSet<int> _levelUpAvailableSpellLevels = new HashSet<int>();

    // Layout constants
    private const float PANEL_W = 1020f;
    private const float PANEL_H = 720f;
    private const float ROW_H = 56f;
    private const float ROW_SPACING = 4f;
    private const float LIST_W = 460f;
    private const float DETAIL_W = 460f;
    private const float GAP = 20f; // gap between list and detail panel

    private class SpellRowUI
    {
        public GameObject Row;
        public Button SelectButton;
        public Text ButtonText;
        public Text NameText;
        public Text InfoText;
        public Image Background;
        public SpellData Spell;
        public bool IsSelected;
    }

    // ========== BUILD UI ==========

    public void BuildUI(Canvas canvas)
    {
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 14);

        // Dark overlay — fills entire screen
        _overlayPanel = MakePanel(canvas.transform, "SpellSelOverlay",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.85f));
        var overlayRT = _overlayPanel.GetComponent<RectTransform>();
        overlayRT.offsetMin = Vector2.zero;
        overlayRT.offsetMax = Vector2.zero;
        _canvasGroup = _overlayPanel.AddComponent<CanvasGroup>();

        // Main panel - fullscreen
        _rootPanel = MakePanel(_overlayPanel.transform, "SpellSelPanel",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.12f, 0.12f, 0.18f, 0.98f));
        RectTransform rootRT = _rootPanel.GetComponent<RectTransform>();
        rootRT.offsetMin = Vector2.zero;
        rootRT.offsetMax = Vector2.zero;

        Debug.Log("[Spellbook] Panel: (0,0) to (1,1) - FULLSCREEN");

        // ── Header area (top 100px) ──
        float headerTop = PANEL_H / 2f;

        // Title
        _titleText = MakeText(_rootPanel.transform, "Title",
            new Vector2(0, headerTop - 30), new Vector2(PANEL_W - 40, 40),
            "SPELL SELECTION", 24, Color.white, TextAnchor.MiddleCenter);

        // Subtitle
        _subtitleText = MakeText(_rootPanel.transform, "Subtitle",
            new Vector2(0, headerTop - 62), new Vector2(PANEL_W - 40, 24),
            "", 14, new Color(0.7f, 0.8f, 1f), TextAnchor.MiddleCenter);

        // Selection counts (left-aligned under subtitle)
        _selectionCountText = MakeText(_rootPanel.transform, "Count",
            new Vector2(-PANEL_W / 6, headerTop - 90), new Vector2(PANEL_W * 0.55f, 24),
            "", 14, new Color(0.9f, 0.9f, 0.5f), TextAnchor.MiddleLeft);
        _selectionCountText.supportRichText = true;

        // Filter buttons (right side of header row, well-spaced, taller)
        float filterY = headerTop - 90;
        float filterBtnH = 30f;
        float filterBtnSpacing = 8f;
        float filterStartX = PANEL_W / 2 - 330; // right-aligned area

        _filterAllButton = MakeButton(_rootPanel.transform, "FilterAll",
            new Vector2(filterStartX, filterY), new Vector2(60, filterBtnH),
            "All", new Color(0.3f, 0.3f, 0.5f), Color.white, 13);
        _filterAllButton.onClick.AddListener(() => SetFilter(-1));

        _filter0Button = MakeButton(_rootPanel.transform, "Filter0",
            new Vector2(filterStartX + 60 + filterBtnSpacing, filterY), new Vector2(80, filterBtnH),
            "Cantrips", new Color(0.3f, 0.3f, 0.5f), Color.white, 12);
        _filter0Button.onClick.AddListener(() => SetFilter(0));

        _filter1Button = MakeButton(_rootPanel.transform, "Filter1",
            new Vector2(filterStartX + 60 + 80 + filterBtnSpacing * 2, filterY), new Vector2(60, filterBtnH),
            "1st", new Color(0.3f, 0.3f, 0.5f), Color.white, 13);
        _filter1Button.onClick.AddListener(() => SetFilter(1));

        _filter2Button = MakeButton(_rootPanel.transform, "Filter2",
            new Vector2(filterStartX + 60 + 80 + 60 + filterBtnSpacing * 3, filterY), new Vector2(60, filterBtnH),
            "2nd", new Color(0.3f, 0.3f, 0.5f), Color.white, 13);
        _filter2Button.onClick.AddListener(() => SetFilter(2));

        // ── Content area (below header, above confirm button) ──
        float contentTop = headerTop - 115;             // start below header area
        float contentBottom = -PANEL_H / 2f + 65;       // leave room for confirm button
        float contentH = contentTop - contentBottom;

        // Calculate left/right panel positions to avoid overlap
        float totalContentW = LIST_W + GAP + DETAIL_W;
        float listCenterX = -totalContentW / 2f + LIST_W / 2f;
        float detailCenterX = totalContentW / 2f - DETAIL_W / 2f;
        float contentCenterY = (contentTop + contentBottom) / 2f;

        // Scroll area for spell list (left side)
        GameObject scrollArea = MakePanel(_rootPanel.transform, "ScrollArea",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(listCenterX, contentCenterY), new Vector2(LIST_W, contentH),
            new Color(0.08f, 0.08f, 0.12f, 0.9f));

        // ScrollRect with proper viewport and mask
        GameObject viewport = new GameObject("Viewport");
        viewport.transform.SetParent(scrollArea.transform, false);
        var vpRT = viewport.AddComponent<RectTransform>();
        vpRT.anchorMin = Vector2.zero;
        vpRT.anchorMax = Vector2.one;
        vpRT.offsetMin = new Vector2(4, 4);   // small inner padding
        vpRT.offsetMax = new Vector2(-4, -4);
        // Mask image needs non-zero alpha so the stencil buffer is written;
        // showMaskGraphic = false hides the image visually while keeping the mask functional.
        viewport.AddComponent<Image>().color = Color.white;
        viewport.AddComponent<Mask>().showMaskGraphic = false;

        _scrollContent = new GameObject("Content");
        _scrollContent.transform.SetParent(viewport.transform, false);
        _scrollContentRT = _scrollContent.AddComponent<RectTransform>();
        _scrollContentRT.anchorMin = new Vector2(0, 1);
        _scrollContentRT.anchorMax = new Vector2(1, 1);
        _scrollContentRT.pivot = new Vector2(0.5f, 1);
        _scrollContentRT.anchoredPosition = Vector2.zero;
        _scrollContentRT.sizeDelta = new Vector2(0, 0);

        var scrollRect = scrollArea.AddComponent<ScrollRect>();
        scrollRect.content = _scrollContentRT;
        scrollRect.viewport = vpRT;
        scrollRect.vertical = true;
        scrollRect.horizontal = false;
        scrollRect.scrollSensitivity = 30f;

        // Vertical scrollbar for the spell list
        ScrollbarHelper.CreateVerticalScrollbar(scrollRect, scrollArea.transform);

        // Spell detail panel (right side) — no overlap with list
        GameObject detailPanel = MakePanel(_rootPanel.transform, "DetailPanel",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(detailCenterX, contentCenterY), new Vector2(DETAIL_W, contentH),
            new Color(0.1f, 0.1f, 0.15f, 0.9f));

        _spellDetailText = MakeText(detailPanel.transform, "DetailText",
            new Vector2(0, 0), new Vector2(DETAIL_W - 30, contentH - 24),
            "Click a spell to see its details.", 14, new Color(0.85f, 0.85f, 0.8f), TextAnchor.UpperLeft);

        // Confirm button — clearly at the bottom with space around it
        _confirmButton = MakeButton(_rootPanel.transform, "ConfirmBtn",
            new Vector2(0, -PANEL_H / 2 + 32), new Vector2(280, 46),
            "Confirm Spell Selection ✓", new Color(0.2f, 0.6f, 0.2f), Color.white, 18);
        _confirmButton.onClick.AddListener(OnConfirm);

        _overlayPanel.SetActive(false);
    }

    // ========== OPEN / CLOSE ==========

    /// <summary>
    /// Open spell selection for Wizard (select spells for spellbook).
    /// D&D 3.5e PHB: All cantrips are automatically added to the spellbook.
    /// At 1st level: 3 + INT modifier 1st-level spells chosen.
    /// Each level after 1st: 2 additional spells of any level the wizard can cast.
    /// At level 3: All cantrips (auto) + (3 + INT mod) 1st-level + 2 2nd-level.
    /// </summary>
    public void OpenForWizard(int intModifier, int characterLevel)
    {
        OpenForWizard(intModifier, characterLevel, null);
    }

    public void OpenForWizard(int intModifier, int characterLevel, WizardSpecialization specialization)
    {
        _isLevelUpMode = false;
        _className = "Wizard";
        _wizardSpecializationFilter = specialization ?? WizardSpecialization.CreateGeneralist();
        _wizardSpecializationFilter.Normalize();
        _intMod = intModifier;

        int safeCharacterLevel = Mathf.Max(1, characterLevel);

        // D&D 3.5e PHB p.57: All cantrips are automatically in the spellbook (no selection needed)
        // At level 1: 3 + INT mod 1st-level spells.
        // Level 2+ gains are handled by level-up flow; during creation we must respect current level.
        _maxCantrips = 0; // Cantrips are auto-added, no selection needed
        _maxSpells1st = Mathf.Max(1, 3 + intModifier);
        _maxSpells2nd = safeCharacterLevel >= 3 ? 2 : 0;
        _cantripSelectionRequired = false; // Cantrips auto-added

        _selectedSpellIds.Clear();

        SpellDatabase.Init();
        _availableSpells.Clear();

        // Auto-add wizard cantrips excluding prohibited schools.
        var allCantrips = SpellDatabase.GetSpellsForClassAtLevel("Wizard", 0)
            .Where(s => s != null && !IsBlockedByWizardSpecialization(s))
            .ToList();
        foreach (var cantrip in allCantrips)
            _selectedSpellIds.Add(cantrip.SpellId);
        _autoAddedCantripCount = allCantrips.Count;

        // Only show spells currently available at this creation level, excluding prohibited schools.
        _availableSpells.AddRange(SpellDatabase.GetSpellsForClassAtLevel("Wizard", 1).Where(s => s != null && !IsBlockedByWizardSpecialization(s)));
        if (_maxSpells2nd > 0)
            _availableSpells.AddRange(SpellDatabase.GetSpellsForClassAtLevel("Wizard", 2).Where(s => s != null && !IsBlockedByWizardSpecialization(s)));

        // Sort: by level, then by name
        _availableSpells = _availableSpells
            .Where(s => s != null)
            .GroupBy(s => s.SpellId)
            .Select(g => g.First())
            .OrderBy(s => LevelOf(s))
            .ThenBy(s => s.Name)
            .ToList();

        _titleText.text = "WIZARD SPELLBOOK SELECTION";
        _subtitleText.text = _maxSpells2nd > 0
            ? $"All {_autoAddedCantripCount} cantrips auto-added. Select {_maxSpells1st} 1st-level and {_maxSpells2nd} 2nd-level spells."
            : $"All {_autoAddedCantripCount} cantrips auto-added. Select {_maxSpells1st} 1st-level spells.";

        _overlayPanel.SetActive(true);
        IsOpen = true;

        _currentFilterLevel = -1;

        // Hide cantrip filter button when cantrips are auto-added
        if (_filter0Button != null)
            _filter0Button.gameObject.SetActive(false);
        if (_filter1Button != null)
            _filter1Button.gameObject.SetActive(true);
        if (_filter2Button != null)
            _filter2Button.gameObject.SetActive(_maxSpells2nd > 0);

        PopulateSpellList();
        RefreshUI();
    }

    /// <summary>
    /// Open for Cleric — select 4 orisons, higher-level spells are all available.
    /// D&D 3.5e PHB: Clerics prepare from the full list, but only know 4 orisons at level 3.
    /// </summary>
    public void OpenForCleric()
    {
        _isLevelUpMode = false;
        _className = "Cleric";
        _wizardSpecializationFilter = WizardSpecialization.CreateGeneralist();
        _maxCantrips = 4;
        _maxSpells1st = 0; // Clerics don't select higher-level spells (they know all)
        _maxSpells2nd = 0;
        _cantripSelectionRequired = true;
        _selectedSpellIds.Clear();

        SpellDatabase.Init();
        _availableSpells.Clear();
        _availableSpells.AddRange(SpellDatabase.GetSpellsForClassAtLevel("Cleric", 0));
        _availableSpells.AddRange(SpellDatabase.GetSpellsForClassAtLevel("Cleric", 1));
        _availableSpells.AddRange(SpellDatabase.GetSpellsForClassAtLevel("Cleric", 2));
        _availableSpells.Sort((a, b) =>
        {
            int cmp = LevelOf(a).CompareTo(LevelOf(b));
            return cmp != 0 ? cmp : string.Compare(a.Name, b.Name, StringComparison.Ordinal);
        });

        _titleText.text = "CLERIC SPELL SELECTION";
        _subtitleText.text = $"Select {_maxCantrips} orisons (cantrips). Higher-level spells are prepared from the full list each day.";

        _overlayPanel.SetActive(true);
        IsOpen = true;

        _currentFilterLevel = -1;
        _autoAddedCantripCount = 0;

        // Show cantrip filter button for cleric
        if (_filter0Button != null)
            _filter0Button.gameObject.SetActive(true);

        PopulateSpellList();
        RefreshUI();
    }

    /// <summary>
    /// Open for a spontaneous caster (Sorcerer, Bard, etc.) — select known spells.
    /// The number of each level is the class's spells known table (PHB p.54, Table 3-17; p.28, Table 3-5), and a
    /// Charisma (<paramref name="charisma"/>, after the racial adjustment) under 10 + the spell level gives none
    /// (BonusSpellRules.KnownFor, the numbers SpontaneousCastingData.LearnSpell holds the character to; UI-003).
    /// Spontaneous casters cast from their known spell list without preparation.
    /// </summary>
    public void OpenForSorcerer(int characterLevel, int charisma, string className = "Sorcerer")
    {
        _isLevelUpMode = false;
        _className = className;
        _wizardSpecializationFilter = WizardSpecialization.CreateGeneralist();

        int safeLevel = Mathf.Max(1, characterLevel);

        _maxCantrips = BonusSpellRules.KnownFor(className, safeLevel, 0, charisma);
        _maxSpells1st = BonusSpellRules.KnownFor(className, safeLevel, 1, charisma);
        _maxSpells2nd = BonusSpellRules.KnownFor(className, safeLevel, 2, charisma);
        _cantripSelectionRequired = true;
        _autoAddedCantripCount = 0;

        _selectedSpellIds.Clear();

        SpellDatabase.Init();
        _availableSpells.Clear();
        if (_maxCantrips > 0)
            _availableSpells.AddRange(SpellDatabase.GetSpellsForClassAtLevel(className, 0));
        if (_maxSpells1st > 0)
            _availableSpells.AddRange(SpellDatabase.GetSpellsForClassAtLevel(className, 1));
        if (_maxSpells2nd > 0)
            _availableSpells.AddRange(SpellDatabase.GetSpellsForClassAtLevel(className, 2));

        // De-duplicate and sort
        _availableSpells = _availableSpells
            .Where(s => s != null)
            .GroupBy(s => s.SpellId)
            .Select(g => g.First())
            .OrderBy(s => LevelOf(s))
            .ThenBy(s => s.Name)
            .ToList();

        _titleText.text = $"{className.ToUpper()} KNOWN SPELLS";
        var parts = new List<string>();
        if (_maxCantrips > 0) parts.Add($"{_maxCantrips} cantrips");
        if (_maxSpells1st > 0) parts.Add($"{_maxSpells1st} 1st-level");
        if (_maxSpells2nd > 0) parts.Add($"{_maxSpells2nd} 2nd-level");
        _subtitleText.text = parts.Count > 0
            ? $"Select known spells: {string.Join(", ", parts)}."
            : $"Charisma {charisma} is too low to learn any spell yet.";

        _overlayPanel.SetActive(true);
        IsOpen = true;

        _currentFilterLevel = -1;

        if (_filter0Button != null)
            _filter0Button.gameObject.SetActive(_maxCantrips > 0);
        if (_filter1Button != null)
            _filter1Button.gameObject.SetActive(_maxSpells1st > 0);
        if (_filter2Button != null)
            _filter2Button.gameObject.SetActive(_maxSpells2nd > 0);

        PopulateSpellList();
        RefreshUI();
    }

    /// <summary>Close the spell selection UI.</summary>
    public void Close()
    {
        if (_overlayPanel != null)
            _overlayPanel.SetActive(false);
        IsOpen = false;

        _isLevelUpMode = false;
        _levelUpCharacter = null;
        _levelUpSpellcasting = null;
        _alreadyKnownSpellIds.Clear();
        _levelUpSpellsToSelect = 0;
        _levelUpPicksByLevel.Clear();
        _levelUpMaxSpellLevel = 0;
        _isWizardInitialSpellbookSelection = false;
        _levelUpAvailableSpellLevels.Clear();
        _wizardSpecializationFilter = WizardSpecialization.CreateGeneralist();
    }

    /// <summary>
    /// Reuses the creation spell selection panel during level-up.
    /// Wizards select 2 new spells from any spell level they can currently cast.
    /// </summary>
    public void ShowForLevelUp(CharacterController character, string progressionClass, Action<List<string>> onComplete)
    {
        if (character == null || character.Stats == null)
        {
            Debug.LogWarning("[SpellSelection] ShowForLevelUp called with null character/stats.");
            onComplete?.Invoke(new List<string>());
            return;
        }

        OnSpellsConfirmed = selected => onComplete?.Invoke(selected ?? new List<string>());

        _isLevelUpMode = true;
        _levelUpCharacter = character;
        _levelUpSpellcasting = character.Spellcasting;

        string className = string.IsNullOrWhiteSpace(progressionClass)
            ? (character.Stats.CharacterClass ?? string.Empty)
            : progressionClass;
        string characterName = !string.IsNullOrWhiteSpace(character.Stats.CharacterName) ? character.Stats.CharacterName : character.name;
        Debug.Log($"[SpellSelection] ShowForLevelUp called for {characterName} ({className})");

        if (_levelUpSpellcasting == null)
        {
            Debug.LogError($"[SpellSelection] {characterName} has no SpellcastingComponent!");
            _isLevelUpMode = false;
            onComplete?.Invoke(new List<string>());
            return;
        }

        if (string.Equals(className, "Wizard", StringComparison.OrdinalIgnoreCase))
        {
            _wizardSpecializationFilter = character.Stats != null
                ? (character.Stats.WizardSpecialization ?? WizardSpecialization.CreateGeneralist())
                : WizardSpecialization.CreateGeneralist();
            _wizardSpecializationFilter.Normalize();
            OpenForLevelUpWizard();
            return;
        }

        _wizardSpecializationFilter = WizardSpecialization.CreateGeneralist();

        if (string.Equals(className, "Sorcerer", StringComparison.OrdinalIgnoreCase)
            || string.Equals(className, "Bard", StringComparison.OrdinalIgnoreCase))
        {
            OpenForLevelUpSpontaneous(className);
            return;
        }

        Debug.Log($"[SpellSelection] Level-up spell selection not required for class '{className}'.");
        _isLevelUpMode = false;
        onComplete?.Invoke(new List<string>());
    }

    public static bool IsInitialWizardSpellbookSelectionLevel(CharacterStats stats)
    {
        return stats != null && stats.GetClassLevel("Wizard") == 1;
    }

    public static int GetInitialWizardSpellbookSpellCount(int intModifier)
    {
        return Mathf.Max(1, 3 + intModifier);
    }

    public static int GetWizardLevelUpSpellSelectionCount(CharacterStats stats)
    {
        if (stats == null)
            return 0;

        return IsInitialWizardSpellbookSelectionLevel(stats)
            ? GetInitialWizardSpellbookSpellCount(stats.INTMod)
            : 2;
    }

    private void OpenForLevelUpWizard()
    {
        if (_levelUpCharacter == null || _levelUpCharacter.Stats == null || _levelUpSpellcasting == null)
        {
            Debug.LogWarning("[SpellSelection] OpenForLevelUpWizard missing character/spellcasting state.");
            OnSpellsConfirmed?.Invoke(new List<string>());
            return;
        }

        _className = "Wizard";
        _intMod = _levelUpCharacter.Stats.INTMod;
        _maxCantrips = 0;
        _maxSpells1st = 0;
        _maxSpells2nd = 0;
        _cantripSelectionRequired = false;
        _autoAddedCantripCount = 0;
        _selectedSpellIds.Clear();

        _isWizardInitialSpellbookSelection = IsInitialWizardSpellbookSelectionLevel(_levelUpCharacter.Stats);
        _levelUpSpellsToSelect = GetWizardLevelUpSpellSelectionCount(_levelUpCharacter.Stats);
        _levelUpPicksByLevel.Clear();

        LoadExistingLevelUpSpells();

        if (_isWizardInitialSpellbookSelection)
        {
            _levelUpAvailableSpellLevels.Clear();
            _levelUpAvailableSpellLevels.Add(1);
            _levelUpMaxSpellLevel = 1;
        }
        else
        {
            DetermineLevelUpSpellRange();
        }

        SpellDatabase.Init();
        _availableSpells.Clear();
        foreach (int level in _levelUpAvailableSpellLevels.OrderBy(l => l))
        {
            _availableSpells.AddRange(SpellDatabase.GetSpellsForClassAtLevel("Wizard", level));
        }

        _availableSpells = _availableSpells
            .Where(s => s != null && !IsBlockedByWizardSpecialization(s))
            .GroupBy(s => s.SpellId)
            .Select(g => g.First())
            .OrderBy(s => LevelOf(s))
            .ThenBy(s => s.Name)
            .ToList();

        // Never ask for more spells than the list still holds: the screen has no way back, so Confirm must be reachable.
        _levelUpSpellsToSelect = Mathf.Min(_levelUpSpellsToSelect, _availableSpells.Count(s => !IsKnownInLevelUpMode(s)));
        if (_levelUpSpellsToSelect <= 0)
        {
            Debug.Log("[SpellSelection] Wizard has no new spell to choose at this level.");
            _isLevelUpMode = false;
            OnSpellsConfirmed?.Invoke(new List<string>());
            return;
        }

        string characterName = !string.IsNullOrWhiteSpace(_levelUpCharacter.Stats.CharacterName) ? _levelUpCharacter.Stats.CharacterName : _levelUpCharacter.name;
        Debug.Log($"[SpellSelection] Wizard {characterName} leveling up:");
        Debug.Log($"[SpellSelection] - Current spellbook: {_alreadyKnownSpellIds.Count} spells");
        Debug.Log($"[SpellSelection] - Can select: {_levelUpSpellsToSelect} new spells");
        Debug.Log($"[SpellSelection] - Can choose from levels: {string.Join(",", _levelUpAvailableSpellLevels.OrderBy(l => l))}");

        foreach (string knownSpellId in _alreadyKnownSpellIds.OrderBy(id => id))
        {
            SpellData knownSpell = SpellDatabase.GetSpell(knownSpellId);
            string knownLabel = knownSpell != null ? knownSpell.Name : knownSpellId;
            Debug.Log($"[SpellSelection] - Already knows: {knownLabel}");
        }

        _titleText.text = _isWizardInitialSpellbookSelection ? "INITIAL WIZARD SPELLBOOK" : "SPELL SELECTION - LEVEL UP";
        _subtitleText.text = _isWizardInitialSpellbookSelection
            ? $"Select {_levelUpSpellsToSelect} 1st-level spells for your wizard spellbook."
            : $"Select {_levelUpSpellsToSelect} new spells for your spellbook.";

        _overlayPanel.SetActive(true);
        IsOpen = true;

        _currentFilterLevel = -1;
        if (_filter0Button != null) _filter0Button.gameObject.SetActive(_levelUpAvailableSpellLevels.Contains(0));
        if (_filter1Button != null) _filter1Button.gameObject.SetActive(_levelUpAvailableSpellLevels.Contains(1));
        if (_filter2Button != null) _filter2Button.gameObject.SetActive(_levelUpAvailableSpellLevels.Contains(2));

        PopulateSpellList();
        RefreshUI();
    }

    /// <summary>
    /// Opens spell selection for spontaneous casters (Sorcerer/Bard) during level-up.
    /// Determines how many new spells the character can learn based on their
    /// SpontaneousCastingData progression table, then presents available spells.
    /// </summary>
    private void OpenForLevelUpSpontaneous(string className)
    {
        if (_levelUpCharacter == null || _levelUpCharacter.Stats == null || _levelUpSpellcasting == null)
        {
            Debug.LogWarning($"[SpellSelection] OpenForLevelUpSpontaneous missing character/spellcasting state.");
            OnSpellsConfirmed?.Invoke(new List<string>());
            return;
        }

        _className = className;
        _intMod = 0;
        _maxCantrips = 0;
        _maxSpells1st = 0;
        _maxSpells2nd = 0;
        _cantripSelectionRequired = false;
        _autoAddedCantripCount = 0;
        _selectedSpellIds.Clear();
        _isWizardInitialSpellbookSelection = false;

        // Load already-known spells
        LoadExistingLevelUpSpells();

        // Determine how many new spells can be learned by comparing
        // current known counts vs the new level's max known counts.
        // The class that levelled up (a Bard/Sorcerer learns each class's spells; batch 15 step 7, SPL-011).
        SpontaneousCastingData spontData = _levelUpSpellcasting.GetSpontaneousData(_className) ?? _levelUpSpellcasting.SpontaneousData;
        // Each level has its own number of spells known, so each open place takes a spell of that level only (SPL-531);
        // a level whose list holds fewer new spells than open places asks for those only, so Confirm stays reachable.
        SpellDatabase.Init();
        int totalNewSpells = 0;
        _levelUpAvailableSpellLevels.Clear();
        _levelUpPicksByLevel.Clear();
        _levelUpMaxSpellLevel = 0;

        if (spontData != null && spontData.IsInitialized)
        {
            for (int spellLevel = 0; spellLevel <= 9; spellLevel++)
            {
                int openSlots = spontData.GetAvailableSlots(spellLevel);
                if (openSlots > 0)
                {
                    openSlots = Mathf.Min(openSlots, SpellDatabase.GetSpellsForClassAtLevel(className, spellLevel)
                        .Where(s => s != null && !IsKnownInLevelUpMode(s)).Select(s => s.SpellId).Distinct().Count());
                }

                if (openSlots > 0)
                {
                    totalNewSpells += openSlots;
                    _levelUpPicksByLevel[spellLevel] = openSlots;
                    _levelUpAvailableSpellLevels.Add(spellLevel);
                    if (spellLevel > _levelUpMaxSpellLevel)
                        _levelUpMaxSpellLevel = spellLevel;
                }
            }
        }

        if (totalNewSpells <= 0)
        {
            Debug.Log($"[SpellSelection] {className} has no new spell slots to fill at this level.");
            _isLevelUpMode = false;
            OnSpellsConfirmed?.Invoke(new List<string>());
            return;
        }

        _levelUpSpellsToSelect = totalNewSpells;

        // Build available spell list from the class spell list
        _availableSpells.Clear();
        foreach (int level in _levelUpAvailableSpellLevels.OrderBy(l => l))
        {
            var spellsAtLevel = SpellDatabase.GetSpellsForClassAtLevel(className, level);
            if (spellsAtLevel != null)
                _availableSpells.AddRange(spellsAtLevel);
        }

        // Remove already-known spells and duplicates
        _availableSpells = _availableSpells
            .Where(s => s != null)
            .GroupBy(s => s.SpellId)
            .Select(g => g.First())
            .OrderBy(s => LevelOf(s))
            .ThenBy(s => s.Name)
            .ToList();

        string characterName = !string.IsNullOrWhiteSpace(_levelUpCharacter.Stats.CharacterName)
            ? _levelUpCharacter.Stats.CharacterName : _levelUpCharacter.name;
        Debug.Log($"[SpellSelection] {className} {characterName} leveling up:");
        Debug.Log($"[SpellSelection] - Already knows {_alreadyKnownSpellIds.Count} spells");
        Debug.Log($"[SpellSelection] - Can select: {_levelUpSpellsToSelect} new spells");
        Debug.Log($"[SpellSelection] - Can choose from levels: {string.Join(",", _levelUpAvailableSpellLevels.OrderBy(l => l))}");

        _titleText.text = $"NEW SPELLS KNOWN - {className.ToUpper()}";
        _subtitleText.text = "Select new spells known: "
            + string.Join(", ", _levelUpPicksByLevel.OrderBy(p => p.Key).Select(p => $"{p.Value} of level {p.Key}")) + ".";

        _overlayPanel.SetActive(true);
        IsOpen = true;

        _currentFilterLevel = -1;
        if (_filter0Button != null) _filter0Button.gameObject.SetActive(_levelUpAvailableSpellLevels.Contains(0));
        if (_filter1Button != null) _filter1Button.gameObject.SetActive(_levelUpAvailableSpellLevels.Contains(1));
        if (_filter2Button != null) _filter2Button.gameObject.SetActive(_levelUpAvailableSpellLevels.Contains(2));

        PopulateSpellList();
        RefreshUI();
    }

    /// <summary>
    /// The spells the advancing class (<see cref="_className"/>) already knows. Only that class's own list counts: each
    /// class of a multiclass character has its own spells (PHB p.59), so a cleric's spell can still go into her wizard's
    /// spellbook, and a wizard's cantrip can still be a sorcerer's spell known (SPL-529).
    /// </summary>
    private void LoadExistingLevelUpSpells()
    {
        _alreadyKnownSpellIds.Clear();

        if (_levelUpSpellcasting == null)
            return;

        Debug.Log($"[SpellSelection] Loading the spells known as a {_className}");

        SpontaneousCastingData spontaneous = _levelUpSpellcasting.GetSpontaneousData(_className);
        List<string> knownSpellIds = spontaneous != null
            ? spontaneous.GetAllKnownSpellIds()
            : _levelUpSpellcasting.GetKnownSpellsForClass(_className).Select(s => s.SpellId).ToList();
        for (int i = 0; i < knownSpellIds.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(knownSpellIds[i]))
                _alreadyKnownSpellIds.Add(knownSpellIds[i]);
        }

        Debug.Log($"[SpellSelection] Character already knows {_alreadyKnownSpellIds.Count} {_className} spells");
    }

    private void DetermineLevelUpSpellRange()
    {
        _levelUpMaxSpellLevel = 0;
        _levelUpAvailableSpellLevels.Clear();

        if (_levelUpSpellcasting == null)
            return;

        int highestSlotLevel = _levelUpSpellcasting.GetHighestSlotLevel();
        for (int level = 0; level <= Mathf.Max(0, highestSlotLevel); level++)
        {
            if (_levelUpSpellcasting.GetSpellSlotsPerDay(level) > 0)
                _levelUpAvailableSpellLevels.Add(level);
        }

        if (_levelUpAvailableSpellLevels.Count == 0)
            _levelUpAvailableSpellLevels.Add(0);

        _levelUpMaxSpellLevel = _levelUpAvailableSpellLevels.Max();

        while (_levelUpMaxSpellLevel > 0)
        {
            var spellsAtLevel = SpellDatabase.GetSpellsForClassAtLevel("Wizard", _levelUpMaxSpellLevel);
            if (spellsAtLevel != null && spellsAtLevel.Count > 0)
                break;

            _levelUpAvailableSpellLevels.Remove(_levelUpMaxSpellLevel);
            _levelUpMaxSpellLevel--;
        }

        if (_levelUpAvailableSpellLevels.Count == 0)
            _levelUpAvailableSpellLevels.Add(0);

        _levelUpMaxSpellLevel = _levelUpAvailableSpellLevels.Max();

        Debug.Log($"[SpellSelection] Wizard level-up: Select {_levelUpSpellsToSelect} new spells (levels: {string.Join(",", _levelUpAvailableSpellLevels.OrderBy(l => l))})");
    }

    private bool IsKnownInLevelUpMode(SpellData spell)
    {
        if (!_isLevelUpMode || spell == null)
            return false;

        return _alreadyKnownSpellIds.Contains(spell.SpellId);
    }

    private bool IsBlockedByWizardSpecialization(SpellData spell)
    {
        if (spell == null)
            return false;

        if (_wizardSpecializationFilter == null || _wizardSpecializationFilter.IsGeneralist)
            return false;

        string school = WizardSpecialization.NormalizeSchoolName(spell.School);
        return _wizardSpecializationFilter.IsProhibitedSchool(school);
    }

    // ========== POPULATE LIST ==========

    private void PopulateSpellList()
    {
        // Clear existing rows
        foreach (var row in _spellRows.Values)
        {
            if (row.Row != null) Destroy(row.Row);
        }
        _spellRows.Clear();

        // Also destroy any leftover headers
        foreach (Transform child in _scrollContent.transform)
        {
            Destroy(child.gameObject);
        }

        float yPos = -ROW_SPACING; // start with a small top margin
        int lastLevel = -1;

        foreach (var spell in _availableSpells)
        {
            // Filter
            if (_currentFilterLevel >= 0 && LevelOf(spell) != _currentFilterLevel)
                continue;

            // Level header
            if (LevelOf(spell) != lastLevel)
            {
                if (lastLevel >= 0) yPos -= 6; // extra spacing between level groups
                lastLevel = LevelOf(spell);
                string cantripLabel = _className == "Cleric" ? "ORISONS" : "CANTRIPS";
                string headerLabel;
                if (_isLevelUpMode)
                {
                    int knownAtLevel = _availableSpells.Count(s => LevelOf(s) == LevelOf(spell) && IsKnownInLevelUpMode(s));
                    int totalAtLevel = _availableSpells.Count(s => LevelOf(s) == LevelOf(spell));
                    headerLabel = $"═══ LEVEL {LevelOf(spell)} SPELLS — Known {knownAtLevel}/{totalAtLevel}"
                        + (_levelUpPicksByLevel.TryGetValue(LevelOf(spell), out int picks) ? $", Select {picks} ═══" : " ═══");
                }
                else if (LevelOf(spell) == 0)
                {
                    int selectCount = _cantripSelectionRequired ? _maxCantrips : 0;
                    headerLabel = selectCount > 0 ? $"═══ {cantripLabel} (Level 0) — Select {selectCount} ═══" :
                                                    $"═══ {cantripLabel} (Level 0) — All auto-added ═══";
                }
                else
                {
                    int maxAtLevel = LevelOf(spell) == 1 ? _maxSpells1st : _maxSpells2nd;
                    headerLabel = $"═══ LEVEL {LevelOf(spell)} SPELLS — Select {maxAtLevel} ═══";
                }
                var headerGO = new GameObject("Header" + LevelOf(spell));
                headerGO.transform.SetParent(_scrollContent.transform, false);
                var hRT = headerGO.AddComponent<RectTransform>();
                hRT.anchorMin = new Vector2(0, 1);
                hRT.anchorMax = new Vector2(1, 1);
                hRT.pivot = new Vector2(0.5f, 1);
                hRT.anchoredPosition = new Vector2(0, yPos);
                hRT.sizeDelta = new Vector2(0, 30);
                var hText = headerGO.AddComponent<Text>();
                hText.text = headerLabel;
                hText.font = _font;
                hText.fontSize = 13;
                hText.color = new Color(0.7f, 0.8f, 1f);
                hText.alignment = TextAnchor.MiddleCenter;
                hText.supportRichText = true;
                hText.raycastTarget = false; // don't block clicks
                yPos -= 32;
            }

            // Spell row with spacing
            var rowUI = CreateSpellRow(spell, yPos);
            _spellRows[spell.SpellId] = rowUI;
            yPos -= (ROW_H + ROW_SPACING);
        }

        _scrollContentRT.sizeDelta = new Vector2(0, Mathf.Abs(yPos) + 12);
    }

    private SpellRowUI CreateSpellRow(SpellData spell, float yPos)
    {
        var row = new SpellRowUI();
        row.Spell = spell;

        // Row container
        row.Row = new GameObject("Row_" + spell.SpellId);
        row.Row.transform.SetParent(_scrollContent.transform, false);
        var rt = row.Row.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(0.5f, 1);
        rt.anchoredPosition = new Vector2(0, yPos);
        rt.sizeDelta = new Vector2(0, ROW_H);

        // Background — acts as the row-click area to show spell details
        row.Background = row.Row.AddComponent<Image>();
        bool isCantrip = LevelOf(spell) == 0;
        row.Background.color = isCantrip ? new Color(0.12f, 0.14f, 0.12f, 0.6f) : new Color(0.1f, 0.1f, 0.15f, 0.6f);

        // Row button for showing detail (on the background).
        // IMPORTANT: Add this BEFORE child buttons so children are layered on top and
        // receive clicks first in Unity's event system.
        var rowButton = row.Row.AddComponent<Button>();
        rowButton.transition = Selectable.Transition.None;
        rowButton.targetGraphic = row.Background;
        string sid = spell.SpellId;
        rowButton.onClick.AddListener(() => ShowSpellDetail(sid));

        bool isAlreadyKnown = IsKnownInLevelUpMode(spell);
        if (_isLevelUpMode)
        {
            if (isAlreadyKnown)
                Debug.Log($"[SpellSelection] {spell.Name} - Already Known (grayed out)");
            else
                Debug.Log($"[SpellSelection] {spell.Name} - Available to select");
        }

        // Select button — shown for level-up and existing creation modes.
        // Must cover all class/level combinations where spells need to be selected.
        bool showSelect = false;
        if (_isLevelUpMode)
            showSelect = true;
        else if (LevelOf(spell) == 0 && _cantripSelectionRequired)
            showSelect = true;
        else if (LevelOf(spell) > 0 && (_maxSpells1st > 0 || _maxSpells2nd > 0))
            showSelect = true;

        // Layout: [SelectBtn 48px] [8px gap] [Name/Info text fills remaining width]
        float selectBtnW = 48f;
        float selectBtnH = 42f;
        float textLeftPadding = 10f;
        float textStartX;

        if (showSelect)
        {
            // Select button positioned at the left edge of the row
            float btnX = -LIST_W / 2f + selectBtnW / 2f + 8f; // 8px left margin
            row.SelectButton = MakeButton(row.Row.transform, "SelBtn",
                new Vector2(btnX, 0), new Vector2(selectBtnW, selectBtnH),
                isAlreadyKnown ? "✓" : "○", new Color(0.2f, 0.2f, 0.35f), Color.white, 20);

            if (!isAlreadyKnown)
            {
                string spellId = spell.SpellId;
                row.SelectButton.onClick.AddListener(() => ToggleSpell(spellId));
            }

            row.ButtonText = row.SelectButton.GetComponentInChildren<Text>();
            textStartX = btnX + selectBtnW / 2f + textLeftPadding;

            if (isAlreadyKnown)
            {
                row.SelectButton.interactable = false;
            }
        }
        else
        {
            textStartX = -LIST_W / 2f + 14f;
        }

        // Available width for text content
        float textW = LIST_W / 2f + (LIST_W / 2f - (textStartX + LIST_W / 2f)) - 10f;
        // Simplify: text goes from textStartX to right edge with 10px right padding
        float textRightEdge = LIST_W / 2f - 10f;
        float textCenterX = (textStartX + textRightEdge) / 2f;
        textW = textRightEdge - textStartX;

        // Spell name (upper portion of row)
        string placeholderTag = spell.IsPlaceholder ? " <color=#FF8800>★</color>" : "";
        string levelTag = LevelOf(spell) == 0 ? "<color=#888888>[C]</color>" :
                          $"<color=#AABBFF>[{LevelOf(spell)}]</color>";

        row.NameText = MakeText(row.Row.transform, "Name",
            new Vector2(textCenterX, 10), new Vector2(textW, 22),
            $"{levelTag} {spell.Name}{placeholderTag}", 14,
            spell.IsPlaceholder ? new Color(0.7f, 0.7f, 0.6f) : Color.white, TextAnchor.MiddleLeft);
        row.NameText.raycastTarget = false; // don't block row/button clicks

        // Info line (lower portion of row — school, effect)
        string effectStr = GetEffectString(spell);
        string knownTag = isAlreadyKnown ? " | <color=#A0A0A0>Already Known</color>" : string.Empty;
        row.InfoText = MakeText(row.Row.transform, "Info",
            new Vector2(textCenterX, -10), new Vector2(textW, 18),
            $"<color=#888888>{spell.School}</color> | {effectStr}{knownTag}", 11,
            new Color(0.65f, 0.65f, 0.6f), TextAnchor.MiddleLeft);
        row.InfoText.raycastTarget = false; // don't block row/button clicks

        return row;
    }

    private string GetEffectString(SpellData spell)
    {
        switch (spell.EffectType)
        {
            case SpellEffectType.Damage:
                if (spell.AutoHit && spell.MissileCount > 0)
                    return $"<color=#FF6644>1d{spell.DamageDice}+{spell.BonusDamage} {spell.DamageType} per missile (1, +1 per 2 levels above 1st, max 5)</color>";
                if (spell.DamageCount > 0 || spell.BonusDamage > 0 || spell.LevelBonusPerLevels > 0)
                    return $"<color=#FF6644>{SpellDiceRules.Describe(spell)} {spell.DamageType}</color>";
                return "<color=#FF6644>Damage</color>";

            case SpellEffectType.Healing:
                if (spell.HealCount > 0 || spell.BonusHealing > 0 || spell.LevelBonusPerLevels > 0)
                    return $"<color=#44FF44>Heals {SpellDiceRules.Describe(spell)}</color>";
                return "<color=#44FF44>Healing</color>";

            case SpellEffectType.Buff:
                var parts = new List<string>();
                if (spell.BuffACBonus > 0) parts.Add($"+{spell.BuffACBonus} AC");
                if (spell.BuffShieldBonus > 0) parts.Add($"+{spell.BuffShieldBonus} Shield");
                if (spell.BuffDeflectionBonus > 0) parts.Add($"+{spell.BuffDeflectionBonus} Deflect");
                if (spell.BuffAttackBonus > 0) parts.Add($"+{spell.BuffAttackBonus} Atk");
                if (spell.BuffDamageBonus > 0) parts.Add($"+{spell.BuffDamageBonus} Dmg");
                if (spell.BuffSaveBonus > 0) parts.Add($"+{spell.BuffSaveBonus} Saves");
                if (spell.BuffStatBonus > 0 && !string.IsNullOrEmpty(spell.BuffStatName))
                    parts.Add($"+{spell.BuffStatBonus} {spell.BuffStatName}");
                if (spell.BuffTempHP > 0) parts.Add($"+{spell.BuffTempHP} THP");
                string buffStr = parts.Count > 0 ? string.Join(", ", parts) : "Buff";
                return $"<color=#44AAFF>{buffStr}</color>";

            case SpellEffectType.Debuff:
                return "<color=#FFAA44>Debuff</color>";

            case SpellEffectType.Control:
                return "<color=#FF44AA>Control</color>";

            case SpellEffectType.Summon:
                return "<color=#88CC44>Summon</color>";

            case SpellEffectType.Illusion:
                return "<color=#AA44FF>Illusion</color>";

            case SpellEffectType.Wall:
                return "<color=#CC8833>Area Denial</color>";

            case SpellEffectType.Dispel:
                return "<color=#CCCC44>Dispel</color>";

            case SpellEffectType.Escape:
                return "<color=#44CCCC>Escape</color>";

            case SpellEffectType.Divination:
                return "<color=#AAAAFF>Divination</color>";

            case SpellEffectType.Utility:
                return "<color=#AAAAAA>Utility</color>";

            default:
                return "";
        }
    }

    // ========== SELECTION LOGIC ==========

    private void ToggleSpell(string spellId)
    {
        SpellData spell = SpellDatabase.GetSpell(spellId);
        if (spell == null) return;

        if (_isLevelUpMode)
        {
            if (IsKnownInLevelUpMode(spell))
            {
                Debug.Log($"[SpellSelection] {spell.Name} is already known and cannot be selected.");
                return;
            }

            if (_selectedSpellIds.Contains(spellId))
            {
                _selectedSpellIds.Remove(spellId);
                Debug.Log($"[SpellSelection] Deselected {spell.Name}, {_selectedSpellIds.Count}/{_levelUpSpellsToSelect} selected");
            }
            else
            {
                if (_selectedSpellIds.Count >= _levelUpSpellsToSelect)
                {
                    Debug.Log($"[SpellSelection] Already selected {_levelUpSpellsToSelect} spells, cannot select more");
                    return;
                }

                if (!HasOpenLevelUpPick(LevelOf(spell)))
                {
                    Debug.Log($"[SpellSelection] Every new level {LevelOf(spell)} spell is already selected; {spell.Name} cannot be added");
                    return;
                }

                _selectedSpellIds.Add(spellId);
                Debug.Log($"[SpellSelection] Selected {spell.Name}, {_selectedSpellIds.Count}/{_levelUpSpellsToSelect} selected");
            }

            RefreshUI();
            return;
        }

        // Clerics can only toggle cantrips/orisons (level 0), not higher-level spells
        if (_className == "Cleric" && LevelOf(spell) > 0) return;

        if (_selectedSpellIds.Contains(spellId))
        {
            _selectedSpellIds.Remove(spellId);
        }
        else
        {
            // Check if we can select more at this level
            int currentCount = CountSelectedAtLevel(LevelOf(spell));
            int maxCount;
            if (LevelOf(spell) == 0)
                maxCount = _maxCantrips;
            else if (LevelOf(spell) == 1)
                maxCount = _maxSpells1st;
            else
                maxCount = _maxSpells2nd;

            if (currentCount >= maxCount)
            {
                Debug.Log($"[SpellSelectionUI] Cannot select more level {LevelOf(spell)} spells (max {maxCount})");
                return;
            }

            _selectedSpellIds.Add(spellId);
        }

        RefreshUI();
    }

    /// <summary>
    /// Whether the level-up still takes a spell of <paramref name="level"/>: a pick is left, and for a sorcerer or bard
    /// one of that level's own places (SPL-531).
    /// </summary>
    private bool HasOpenLevelUpPick(int level)
    {
        if (_selectedSpellIds.Count >= _levelUpSpellsToSelect) return false;
        if (_levelUpPicksByLevel.Count == 0) return true; // a wizard's picks are not tied to a level
        return _levelUpPicksByLevel.TryGetValue(level, out int picks) && CountSelectedAtLevel(level) < picks;
    }

    private int CountSelectedAtLevel(int level)
    {
        int count = 0;
        foreach (string id in _selectedSpellIds)
        {
            SpellData s = SpellDatabase.GetSpell(id);
            if (s != null && LevelOf(s) == level) count++;
        }
        return count;
    }

    // ========== REFRESH ==========

    private void RefreshUI()
    {
        int sel0 = CountSelectedAtLevel(0);
        int sel1 = CountSelectedAtLevel(1);
        int sel2 = CountSelectedAtLevel(2);

        if (_isLevelUpMode)
        {
            int selectedCount = _selectedSpellIds.Count;
            int knownInCurrentSelectionPool = _availableSpells.Count(spell => spell != null && _alreadyKnownSpellIds.Contains(spell.SpellId));
            string selectedColor = selectedCount >= _levelUpSpellsToSelect ? "#44FF44" : "#FFDD44";
            // One line only: the counts per spell level take the place of the known count, which the level headers show too.
            string rest = _levelUpPicksByLevel.Count > 0
                ? string.Join("   |   ", _levelUpPicksByLevel.OrderBy(p => p.Key)
                    .Select(p => $"Level {p.Key}: {CountSelectedAtLevel(p.Key)}/{p.Value}"))
                : $"<color=#AAAAAA>Already Known (in list): {knownInCurrentSelectionPool}</color>";
            _selectionCountText.text = $"<color={selectedColor}>Selected: {selectedCount}/{_levelUpSpellsToSelect}</color>   |   {rest}";
            _confirmButton.interactable = selectedCount == _levelUpSpellsToSelect;
        }
        else if (_className == "Wizard")
        {
            if (_autoAddedCantripCount > 0)
            {
                // New mode: cantrips auto-added, only selecting higher-level spells
                string c1 = sel1 >= _maxSpells1st ? "#44FF44" : "#FFDD44";
                string c2 = sel2 >= _maxSpells2nd ? "#44FF44" : "#FFDD44";
                _selectionCountText.text = $"<color=#44FF44>Cantrips: {_autoAddedCantripCount} (all auto-added)</color>   |   " +
                                           $"<color={c1}>1st Level: {sel1}/{_maxSpells1st}</color>   |   " +
                                           $"<color={c2}>2nd Level: {sel2}/{_maxSpells2nd}</color>";

                bool allSelected = (sel1 >= _maxSpells1st && sel2 >= _maxSpells2nd);
                _confirmButton.interactable = allSelected;
            }
            else
            {
                // Legacy mode: selecting cantrips too
                string c0 = sel0 >= _maxCantrips ? "#44FF44" : "#FFDD44";
                string c1 = sel1 >= _maxSpells1st ? "#44FF44" : "#FFDD44";
                string c2 = sel2 >= _maxSpells2nd ? "#44FF44" : "#FFDD44";
                _selectionCountText.text = $"<color={c0}>Cantrips: {sel0}/{_maxCantrips}</color>   |   " +
                                           $"<color={c1}>1st Level: {sel1}/{_maxSpells1st}</color>   |   " +
                                           $"<color={c2}>2nd Level: {sel2}/{_maxSpells2nd}</color>";

                bool allSelected = (sel0 >= _maxCantrips && sel1 >= _maxSpells1st && sel2 >= _maxSpells2nd);
                _confirmButton.interactable = allSelected;
            }
        }
        else if (_className == "Cleric")
        {
            string c0 = sel0 >= _maxCantrips ? "#44FF44" : "#FFDD44";
            _selectionCountText.text = $"<color={c0}>Orisons: {sel0}/{_maxCantrips}</color>   |   " +
                                       "1st & 2nd level spells: All available";
            _confirmButton.interactable = (sel0 >= _maxCantrips);
        }
        else if (_className == "Sorcerer" || _className == "Bard")
        {
            string c0 = sel0 >= _maxCantrips ? "#44FF44" : "#FFDD44";
            string c1 = sel1 >= _maxSpells1st ? "#44FF44" : "#FFDD44";
            string statusText = $"<color={c0}>Cantrips: {sel0}/{_maxCantrips}</color>   |   " +
                                $"<color={c1}>1st Level: {sel1}/{_maxSpells1st}</color>";
            if (_maxSpells2nd > 0)
            {
                string c2 = sel2 >= _maxSpells2nd ? "#44FF44" : "#FFDD44";
                statusText += $"   |   <color={c2}>2nd Level: {sel2}/{_maxSpells2nd}</color>";
            }
            _selectionCountText.text = statusText;
            bool allSelected = (sel0 >= _maxCantrips && sel1 >= _maxSpells1st && sel2 >= _maxSpells2nd);
            _confirmButton.interactable = allSelected;
        }
        else
        {
            _selectionCountText.text = "All spells available";
            _confirmButton.interactable = true;
        }

        // Update spell row visuals
        foreach (var kvp in _spellRows)
        {
            var row = kvp.Value;
            bool isSelected = _selectedSpellIds.Contains(kvp.Key);
            bool isCantrip = LevelOf(row.Spell) == 0;
            bool isKnown = IsKnownInLevelUpMode(row.Spell);
            row.IsSelected = isSelected;

            if (row.SelectButton != null)
            {
                if (_isLevelUpMode)
                {
                    if (isKnown)
                    {
                        row.ButtonText.text = "✓";
                        row.SelectButton.interactable = false;
                    }
                    else
                    {
                        row.ButtonText.text = isSelected ? "✓" : "○";
                        row.SelectButton.interactable = isSelected || HasOpenLevelUpPick(LevelOf(row.Spell));
                    }
                }
                else
                {
                    row.ButtonText.text = isSelected ? "✓" : "○";

                    // Disable if max reached and not selected
                    if (!isSelected)
                    {
                        int lvl = LevelOf(row.Spell);
                        int max;
                        if (lvl == 0) max = _maxCantrips;
                        else if (lvl == 1) max = _maxSpells1st;
                        else max = _maxSpells2nd;
                        row.SelectButton.interactable = CountSelectedAtLevel(lvl) < max;
                    }
                    else
                    {
                        row.SelectButton.interactable = true;
                    }
                }

                var colors = row.SelectButton.colors;
                if (isKnown)
                    colors.normalColor = new Color(0.35f, 0.35f, 0.35f, 0.85f);
                else
                    colors.normalColor = isSelected ? new Color(0.15f, 0.45f, 0.15f) : new Color(0.2f, 0.2f, 0.35f);
                colors.highlightedColor = colors.normalColor * 1.2f;
                row.SelectButton.colors = colors;
            }

            // Row background
            if (isKnown)
                row.Background.color = new Color(0.24f, 0.24f, 0.24f, 0.5f);
            else if (isSelected)
                row.Background.color = new Color(0.12f, 0.30f, 0.12f, 0.85f);
            else if (isCantrip)
                row.Background.color = new Color(0.12f, 0.14f, 0.12f, 0.6f);
            else
                row.Background.color = new Color(0.1f, 0.1f, 0.15f, 0.6f);
        }

        // Update filter button colors
        UpdateFilterButtons();
    }

    private void UpdateFilterButtons()
    {
        Button[] buttons = { _filterAllButton, _filter0Button, _filter1Button, _filter2Button };
        int[] levels = { -1, 0, 1, 2 };

        for (int i = 0; i < buttons.Length; i++)
        {
            var c = buttons[i].colors;
            c.normalColor = (levels[i] == _currentFilterLevel) ?
                new Color(0.4f, 0.4f, 0.15f) : new Color(0.3f, 0.3f, 0.5f);
            c.highlightedColor = c.normalColor * 1.2f;
            buttons[i].colors = c;
        }
    }

    private void SetFilter(int level)
    {
        _currentFilterLevel = level;
        PopulateSpellList();
        RefreshUI();
    }

    // ========== DETAIL ==========

    private void ShowSpellDetail(string spellId)
    {
        SpellData spell = SpellDatabase.GetSpell(spellId);
        if (spell == null) return;

        string detail = "";
        string levelStr = LevelOf(spell) == 0 ? "Cantrip" : $"Level {LevelOf(spell)}";
        string rangeStr = spell.RangeSquares < 0 ? "Self" :
                          spell.RangeSquares == 0 ? "Touch" :
                          (spell.RangeIncreasePerLevels > 0 && spell.RangeIncreaseSquares > 0)
                              ? $"{spell.RangeSquares} + {spell.RangeIncreaseSquares}/{spell.RangeIncreasePerLevels} lv sq"
                              : spell.RangeSquares == 1
                                  ? "Touch (1 sq)"
                                  : $"{spell.RangeSquares} sq ({spell.RangeSquares * 5} ft)";

        detail += $"<color=#FFDD44><b>{spell.Name}</b></color>\n";
        detail += $"<color=#AABBFF>{levelStr} | {spell.School}</color>\n\n";
        detail += $"{spell.Description}\n\n";

        // Mechanics
        detail += "<color=#CCCCCC>--- Mechanics ---</color>\n";
        detail += $"Range: {rangeStr}\n";

        if (spell.EffectType == SpellEffectType.Damage)
        {
            if (spell.AutoHit && spell.MissileCount > 0)
                detail += $"Damage: 1d{spell.DamageDice}+{spell.BonusDamage} {spell.DamageType} per missile (1, +1 per 2 levels above 1st, max 5)\n";
            else if (spell.DamageCount > 0 || spell.BonusDamage > 0 || spell.LevelBonusPerLevels > 0)
                detail += $"Damage: {SpellDiceRules.Describe(spell)} {spell.DamageType}\n";
        }

        if (spell.EffectType == SpellEffectType.Healing)
        {
            if (spell.HealCount > 0 || spell.BonusHealing > 0 || spell.LevelBonusPerLevels > 0)
                detail += $"Healing: {SpellDiceRules.Describe(spell)}\n";
        }

        if (spell.AllowsSavingThrow)
            detail += $"Save: {spell.SavingThrowType}{(spell.SaveHalves ? " (half)" : " (negates)")}\n";

        if (spell.DurationType != DurationType.Instantaneous)
            detail += $"Duration: {SpellDurationRules.Describe(spell)}\n"; // the PHB duration (SPL-002)

        if (spell.AreaRadius > 0)
            detail += $"Area: {spell.AreaRadius} sq radius\n";

        detail += $"Action: {spell.ActionType}\n";
        detail += $"Provokes AoO: {(spell.ProvokesAoO ? "Yes" : "No")}\n";

        // Buff details
        if (spell.EffectType == SpellEffectType.Buff || spell.EffectType == SpellEffectType.Debuff)
        {
            var buffParts = new List<string>();
            if (spell.BuffACBonus != 0) buffParts.Add($"AC {spell.BuffACBonus:+#;-#} ({spell.BuffType})");
            if (spell.BuffShieldBonus != 0) buffParts.Add($"Shield AC {spell.BuffShieldBonus:+#;-#}");
            if (spell.BuffDeflectionBonus != 0) buffParts.Add($"Deflection AC {spell.BuffDeflectionBonus:+#;-#}");
            if (spell.BuffAttackBonus != 0) buffParts.Add($"Attack {spell.BuffAttackBonus:+#;-#}");
            if (spell.BuffDamageBonus != 0) buffParts.Add($"Damage {spell.BuffDamageBonus:+#;-#}");
            if (spell.BuffSaveBonus != 0) buffParts.Add($"Saves {spell.BuffSaveBonus:+#;-#}");
            if (spell.BuffStatBonus != 0 && !string.IsNullOrEmpty(spell.BuffStatName))
                buffParts.Add($"{spell.BuffStatName} {spell.BuffStatBonus:+#;-#}");
            if (spell.BuffTempHP > 0) buffParts.Add($"Temp HP +{spell.BuffTempHP}");

            if (buffParts.Count > 0)
                detail += $"\nEffects: {string.Join(", ", buffParts)}\n";
        }

        // Status
        if (spell.IsPlaceholder)
        {
            detail += $"\n<color=#FF8800>⚠ {spell.PlaceholderReason}</color>\n";
        }
        else
        {
            detail += "\n<color=#44FF44>✓ FUNCTIONAL — Full mechanics implemented</color>\n";
        }

        // Target type
        detail += $"\nTarget: {spell.TargetType}";

        _spellDetailText.text = detail;
    }

    // ========== CONFIRM ==========

    private void OnConfirm()
    {
        List<string> result = new List<string>(_selectedSpellIds);

        if (_isLevelUpMode)
        {
            if (result.Count < _levelUpSpellsToSelect)
            {
                Debug.Log($"[SpellSelection] Not enough spells selected: {result.Count}/{_levelUpSpellsToSelect}");
                return;
            }

            if (result.Count > _levelUpSpellsToSelect)
            {
                result = result.Take(_levelUpSpellsToSelect).ToList();
            }

            string characterName = _levelUpCharacter != null && _levelUpCharacter.Stats != null && !string.IsNullOrWhiteSpace(_levelUpCharacter.Stats.CharacterName)
                ? _levelUpCharacter.Stats.CharacterName
                : (_levelUpCharacter != null ? _levelUpCharacter.name : "Unknown");
            Debug.Log($"[SpellSelection] Confirm clicked");
            Debug.Log($"[SpellSelection] Applying {result.Count} new spells to {characterName}");
            foreach (string spellId in result)
            {
                SpellData spell = SpellDatabase.GetSpell(spellId);
                Debug.Log($"[SpellSelection] Adding spell: {(spell != null ? spell.Name : spellId)}");
            }
        }
        else
        {
            int cantripCount = 0;
            int spell1Count = 0;
            int spell2Count = 0;
            foreach (string id in result)
            {
                SpellData s = SpellDatabase.GetSpell(id);
                if (s == null) continue;
                if (LevelOf(s) == 0) cantripCount++;
                else if (LevelOf(s) == 1) spell1Count++;
                else if (LevelOf(s) == 2) spell2Count++;
            }

            Debug.Log($"[SpellSelectionUI] Confirmed {result.Count} spells for {_className}: " +
                      $"{cantripCount} cantrips, {spell1Count} 1st-level, {spell2Count} 2nd-level");
        }

        Close();

        if (OnSpellsConfirmed != null)
            OnSpellsConfirmed.Invoke(result);
    }

    // ========== UI HELPERS ==========

    private Text MakeText(Transform parent, string name, Vector2 pos, Vector2 size,
        string text, int fontSize, Color color, TextAnchor align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Text t = go.AddComponent<Text>();
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.font = _font;
        t.supportRichText = true;
        return t;
    }

    private Button MakeButton(Transform parent, string name, Vector2 pos, Vector2 size,
        string label, Color bgColor, Color textColor, int fontSize)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = go.AddComponent<Image>();
        img.color = bgColor;

        Button btn = go.AddComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor = bgColor;
        cb.highlightedColor = bgColor * 1.3f;
        cb.pressedColor = bgColor * 0.7f;
        cb.disabledColor = new Color(0.2f, 0.2f, 0.2f, 0.5f);
        btn.colors = cb;

        var labelText = MakeText(go.transform, name + "Label", Vector2.zero, size,
            label, fontSize, textColor, TextAnchor.MiddleCenter);
        labelText.raycastTarget = false; // label should not intercept clicks from the button

        return btn;
    }

    private GameObject MakePanel(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        if (color.a > 0)
        {
            Image img = go.AddComponent<Image>();
            img.color = color;
        }

        return go;
    }
}
