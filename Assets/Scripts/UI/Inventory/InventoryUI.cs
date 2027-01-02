using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Inventory UI panel showing equipment slots and general inventory grid.
/// Toggle with "I" key during the active PC's turn.
/// Click-to-equip/unequip functionality.
/// </summary>
public class InventoryUI : MonoBehaviour
{
    // Panel root
    public GameObject PanelRoot;

    // References
    public CharacterController CurrentCharacter;

    private readonly Dictionary<EquipSlot, Image> _equipSlotBgs = new Dictionary<EquipSlot, Image>();
    private readonly Dictionary<EquipSlot, Text> _equipSlotTexts = new Dictionary<EquipSlot, Text>();

    private struct EquipSlotDisplay
    {
        public EquipSlot Slot;
        public string Label;

        public EquipSlotDisplay(EquipSlot slot, string label)
        {
            Slot = slot;
            Label = label;
        }
    }

    // D&D 3.5e body slots + legacy combat hand slots.
    private static readonly EquipSlotDisplay[] VisibleEquipSlots =
    {
        new EquipSlotDisplay(EquipSlot.Head, "HEAD"),
        new EquipSlotDisplay(EquipSlot.FaceEyes, "FACE/EYES"),
        new EquipSlotDisplay(EquipSlot.Neck, "NECK"),
        new EquipSlotDisplay(EquipSlot.Torso, "TORSO"),
        new EquipSlotDisplay(EquipSlot.ArmorRobe, "ARMOR/ROBE"),
        new EquipSlotDisplay(EquipSlot.Waist, "WAIST"),
        new EquipSlotDisplay(EquipSlot.Back, "BACK"),

        new EquipSlotDisplay(EquipSlot.Wrists, "WRISTS"),
        new EquipSlotDisplay(EquipSlot.Hands, "HANDS"),
        new EquipSlotDisplay(EquipSlot.LeftRing, "L RING"),
        new EquipSlotDisplay(EquipSlot.RightRing, "R RING"),
        new EquipSlotDisplay(EquipSlot.Feet, "FEET"),
        new EquipSlotDisplay(EquipSlot.LeftHand, "L HAND"),
        new EquipSlotDisplay(EquipSlot.RightHand, "R HAND")
    };

    // UI Elements - General Inventory
    private Image[] _generalSlotBgs;
    private Text[] _generalSlotTexts;

    // Tooltip
    private GameObject _tooltipPanel;
    private Text _tooltipNameText;
    private Text _tooltipTypeText;
    private Text _tooltipStatsText;
    private Text _tooltipDescText;

    // Character info
    private Text _charNameText;
    private Text _charStatsText;
    private Text _instructionText;

    // Context menu (right-click on inventory slots)
    private GameObject _slotContextMenu;
    private Text _slotContextTitle;
    private Button _slotContextDropButton;
    private int _contextMenuSlotIndex = -1;

    // Standalone-only UI elements (hidden when embedded in CharacterSheetUI)
    private GameObject _titleBar;
    private GameObject _closeHint;

    // Selection state for click-to-equip
    private int _selectedGeneralSlot = -1;
    private EquipSlot _selectedEquipSlot = EquipSlot.None;
    private bool _hasSelection = false;

    // Colors
    private static readonly Color SlotNormal = new Color(0.2f, 0.2f, 0.25f, 0.9f);
    private static readonly Color SlotSelected = new Color(0.3f, 0.5f, 0.3f, 0.95f);
    private static readonly Color SlotEquipped = new Color(0.25f, 0.25f, 0.35f, 0.9f);
    private static readonly Color SlotEmpty = new Color(0.15f, 0.15f, 0.2f, 0.8f);

    /// <summary>
    /// When true, this InventoryUI is embedded inside CharacterSheetUI's right panel.
    /// In embedded mode, the standalone 'I' key toggle is disabled, and the panel
    /// visibility is controlled by CharacterSheetUI.
    /// </summary>
    public bool IsEmbedded = false;

    public bool IsOpen => PanelRoot != null && PanelRoot.activeSelf;

    private Canvas _parentCanvas;
    private Font _uiFont;

    /// <summary>Build the entire inventory UI programmatically.</summary>
    public void BuildUI(Canvas canvas)
    {
        _parentCanvas = canvas;
        _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_uiFont == null) _uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (_uiFont == null) _uiFont = Font.CreateDynamicFontFromOSFont("Arial", 14);

        // Main panel - centered overlay
        PanelRoot = CreatePanel(canvas.transform, "InventoryPanel",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(520, 580),
            new Color(0.08f, 0.08f, 0.12f, 0.95f));

        // Title bar
        _titleBar = CreatePanel(PanelRoot.transform, "TitleBar",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            Vector2.zero, new Vector2(0, 40),
            new Color(0.15f, 0.15f, 0.25f, 1f));

        _charNameText = CreateText(PanelRoot.transform, "CharName",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
            new Vector2(15, -5), new Vector2(-30, 30),
            "Character Inventory", 20, new Color(0.9f, 0.85f, 0.6f), TextAnchor.MiddleLeft);

        // Close hint
        _closeHint = CreateText(PanelRoot.transform, "CloseHint",
            new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1),
            new Vector2(-10, -5), new Vector2(120, 30),
            "[I] Close", 14, new Color(0.6f, 0.6f, 0.6f), TextAnchor.MiddleRight).gameObject;

        // Character stats summary
        _charStatsText = CreateText(PanelRoot.transform, "CharStats",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
            new Vector2(15, -42), new Vector2(-30, 20),
            "", 13, new Color(0.7f, 0.7f, 0.8f), TextAnchor.MiddleLeft);

        // ===== EQUIPMENT SECTION =====
        CreateText(PanelRoot.transform, "EquipLabel",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
            new Vector2(15, -68), new Vector2(-30, 20),
            "EQUIPMENT", 15, new Color(0.8f, 0.7f, 0.4f), TextAnchor.MiddleLeft);

        CreatePanel(PanelRoot.transform, "EquipSep",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
            new Vector2(15, -88), new Vector2(-30, 1),
            new Color(0.8f, 0.7f, 0.4f, 0.4f));

        BuildEquipmentSlots();

        // ===== INVENTORY SECTION =====
        float invLabelY = -248;
        CreateText(PanelRoot.transform, "InvLabel",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
            new Vector2(15, invLabelY), new Vector2(-30, 20),
            "INVENTORY", 15, new Color(0.4f, 0.7f, 0.8f), TextAnchor.MiddleLeft);

        CreatePanel(PanelRoot.transform, "InvSep",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
            new Vector2(15, invLabelY - 20), new Vector2(-30, 1),
            new Color(0.4f, 0.7f, 0.8f, 0.4f));

        // General inventory grid (5 columns x 4 rows = 20 slots)
        _generalSlotBgs = new Image[Inventory.GeneralSlotCount];
        _generalSlotTexts = new Text[Inventory.GeneralSlotCount];

        float gridStartY = invLabelY - 30;
        float cellSize = 48;
        float cellSpacing = 6;
        int cols = 5;
        float gridStartX = (520 - (cellSize * cols + cellSpacing * (cols - 1))) / 2;

        for (int i = 0; i < Inventory.GeneralSlotCount; i++)
        {
            int col = i % cols;
            int row = i / cols;
            float x = gridStartX + col * (cellSize + cellSpacing);
            float y = gridStartY - row * (cellSize + cellSpacing);

            CreateGeneralSlot(PanelRoot.transform, i, new Vector2(x, y), new Vector2(cellSize, cellSize));
        }

        // ===== INSTRUCTION TEXT =====
        _instructionText = CreateText(PanelRoot.transform, "Instructions",
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, 28), new Vector2(-20, 32),
            "Click equipment items to select/equip.\nClick consumables to use. Right-click inventory items to drop.",
            12, new Color(0.6f, 0.6f, 0.5f), TextAnchor.MiddleCenter);

        // ===== TOOLTIP =====
        BuildTooltip();
        BuildContextMenu();

        PanelRoot.SetActive(false);
    }

    private void BuildEquipmentSlots()
    {
        _equipSlotBgs.Clear();
        _equipSlotTexts.Clear();

        float startY = -100f;
        float slotWidth = 66f;
        float slotHeight = 74f;
        float spacingX = 4f;
        float spacingY = 8f;
        int cols = 7;

        float gridWidth = cols * slotWidth + (cols - 1) * spacingX;
        float startX = (520f - gridWidth) / 2f;

        for (int i = 0; i < VisibleEquipSlots.Length; i++)
        {
            int row = i / cols;
            int col = i % cols;

            float x = startX + col * (slotWidth + spacingX);
            float y = startY - row * (slotHeight + spacingY);

            var def = VisibleEquipSlots[i];
            Text slotText;
            Image slotBg = CreateEquipSlot(
                PanelRoot.transform,
                $"Equip_{def.Slot}",
                def.Slot,
                new Vector2(x, y),
                new Vector2(slotWidth, slotHeight),
                def.Label,
                out slotText);

            _equipSlotBgs[def.Slot] = slotBg;
            _equipSlotTexts[def.Slot] = slotText;
        }
    }

    private void BuildTooltip()
    {
        _tooltipPanel = CreatePanel(PanelRoot.transform, "Tooltip",
            new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f),
            new Vector2(10, 0), new Vector2(210, 140),
            new Color(0.05f, 0.05f, 0.1f, 0.95f));

        CreatePanel(_tooltipPanel.transform, "TooltipBorder",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(0, 0),
            new Color(0.5f, 0.5f, 0.3f, 0.3f));

        _tooltipNameText = CreateText(_tooltipPanel.transform, "TipName",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
            new Vector2(8, -5), new Vector2(-16, 24),
            "", 16, new Color(1f, 0.9f, 0.6f), TextAnchor.MiddleLeft);

        _tooltipTypeText = CreateText(_tooltipPanel.transform, "TipType",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
            new Vector2(8, -30), new Vector2(-16, 18),
            "", 12, new Color(0.6f, 0.6f, 0.8f), TextAnchor.MiddleLeft);

        _tooltipStatsText = CreateText(_tooltipPanel.transform, "TipStats",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
            new Vector2(8, -52), new Vector2(-16, 20),
            "", 13, new Color(0.4f, 0.9f, 0.4f), TextAnchor.MiddleLeft);

        _tooltipDescText = CreateText(_tooltipPanel.transform, "TipDesc",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
            new Vector2(8, -76), new Vector2(-16, 60),
            "", 11, new Color(0.7f, 0.7f, 0.7f), TextAnchor.UpperLeft);

        _tooltipPanel.SetActive(false);
    }

    private void BuildContextMenu()
    {
        _slotContextMenu = CreatePanel(PanelRoot.transform, "SlotContextMenu",
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(0, 0), new Vector2(190, 82),
            new Color(0.06f, 0.06f, 0.1f, 0.96f));

        CreatePanel(_slotContextMenu.transform, "ContextBorder",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero,
            new Color(0.55f, 0.55f, 0.35f, 0.28f));

        _slotContextTitle = CreateText(_slotContextMenu.transform, "ContextTitle",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -4), new Vector2(-10, 22),
            "Item", 12, new Color(0.95f, 0.9f, 0.7f), TextAnchor.MiddleCenter);

        GameObject dropBtnGO = CreatePanel(_slotContextMenu.transform, "DropBtn",
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, 6), new Vector2(-12, 30),
            new Color(0.45f, 0.18f, 0.18f, 1f));

        _slotContextDropButton = dropBtnGO.AddComponent<Button>();
        _slotContextDropButton.targetGraphic = dropBtnGO.GetComponent<Image>();

        Text dropText = CreateText(dropBtnGO.transform, "DropText",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero,
            "Drop", 13, Color.white, TextAnchor.MiddleCenter);

        _slotContextDropButton.onClick.AddListener(OnContextDropClicked);

        if (dropText != null)
            dropText.raycastTarget = false;

        HideContextMenu();
    }

    // ===== PUBLIC API =====

    /// <summary>
    /// Hides UI elements that are only relevant when InventoryUI is standalone
    /// (title bar, close hint). Called when embedding into CharacterSheetUI.
    /// </summary>
    public void HideStandaloneElements()
    {
        if (_titleBar != null) _titleBar.SetActive(false);
        if (_closeHint != null) _closeHint.SetActive(false);
    }

    public void Open(CharacterController character)
    {
        if (character == null || character.Stats == null) return;
        CurrentCharacter = character;
        ClearSelection();
        HideContextMenu();
        RefreshUI();
        PanelRoot.SetActive(true);
    }

    public void Close()
    {
        if (PanelRoot != null)
            PanelRoot.SetActive(false);
        ClearSelection();
        HideTooltip();
        HideContextMenu();
        CurrentCharacter = null;
    }

    public void Toggle(CharacterController character)
    {
        if (IsOpen)
            Close();
        else
            Open(character);
    }

    private void Update()
    {
        if (!IsOpen || CurrentCharacter == null) return;
        HandleHover();
        HandleContextMenuInput();
    }

    private void HandleHover()
    {
        Vector2 mousePos;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            PanelRoot.GetComponent<RectTransform>(),
            GetMousePosition(),
            _parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _parentCanvas.worldCamera,
            out mousePos);

        foreach (var kv in _equipSlotBgs)
        {
            if (IsOverRect(kv.Value, mousePos))
            {
                ShowEquipTooltip(kv.Key);
                return;
            }
        }

        for (int i = 0; i < Inventory.GeneralSlotCount; i++)
        {
            if (_generalSlotBgs[i] != null && IsOverRect(_generalSlotBgs[i], mousePos))
            {
                var inv = GetInventory();
                if (inv != null && inv.GeneralSlots[i] != null)
                    ShowTooltip(inv.GeneralSlots[i]);
                else
                    HideTooltip();
                return;
            }
        }

        HideTooltip();
    }

    private void HandleContextMenuInput()
    {
        if (IsRightMouseDown())
        {
            int slotIndex = GetGeneralSlotIndexUnderCursor();
            Inventory inv = GetInventory();
            if (slotIndex >= 0 && inv != null && inv.GeneralSlots[slotIndex] != null)
            {
                ShowContextMenuForGeneralSlot(slotIndex, inv.GeneralSlots[slotIndex]);
                return;
            }

            HideContextMenu();
            return;
        }

        if (IsLeftMouseDown() && _slotContextMenu != null && _slotContextMenu.activeSelf)
        {
            if (!IsMouseOverContextMenu())
                HideContextMenu();
        }
    }

    private int GetGeneralSlotIndexUnderCursor()
    {
        if (PanelRoot == null || _generalSlotBgs == null)
            return -1;

        Vector2 mousePos;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            PanelRoot.GetComponent<RectTransform>(),
            GetMousePosition(),
            _parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _parentCanvas.worldCamera,
            out mousePos);

        for (int i = 0; i < Inventory.GeneralSlotCount; i++)
        {
            if (_generalSlotBgs[i] != null && IsOverRect(_generalSlotBgs[i], mousePos))
                return i;
        }

        return -1;
    }

    private bool IsMouseOverContextMenu()
    {
        if (_slotContextMenu == null)
            return false;

        RectTransform rt = _slotContextMenu.GetComponent<RectTransform>();
        Vector2 localPoint;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rt,
                GetMousePosition(),
                _parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _parentCanvas.worldCamera,
                out localPoint))
        {
            return false;
        }

        return rt.rect.Contains(localPoint);
    }

    private void ShowContextMenuForGeneralSlot(int slotIndex, ItemData item)
    {
        if (_slotContextMenu == null || item == null || PanelRoot == null)
            return;

        _contextMenuSlotIndex = slotIndex;
        if (_slotContextTitle != null)
            _slotContextTitle.text = item.FullNameWithEnhancement;

        RectTransform panelRT = PanelRoot.GetComponent<RectTransform>();
        RectTransform menuRT = _slotContextMenu.GetComponent<RectTransform>();

        Vector2 localPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            panelRT,
            GetMousePosition(),
            _parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _parentCanvas.worldCamera,
            out localPoint);

        float panelHalfW = panelRT.rect.width * 0.5f;
        float panelHalfH = panelRT.rect.height * 0.5f;
        float menuW = menuRT.sizeDelta.x;
        float menuH = menuRT.sizeDelta.y;

        float x = Mathf.Clamp(localPoint.x + panelHalfW + 12f, 8f, panelRT.rect.width - menuW - 8f);
        float y = Mathf.Clamp(localPoint.y + panelHalfH - 12f, menuH + 8f, panelRT.rect.height - 8f);

        menuRT.anchoredPosition = new Vector2(x, -y);
        _slotContextMenu.SetActive(true);
        _slotContextMenu.transform.SetAsLastSibling();
    }

    private void HideContextMenu()
    {
        _contextMenuSlotIndex = -1;
        if (_slotContextMenu != null)
            _slotContextMenu.SetActive(false);
    }

    private void OnContextDropClicked()
    {
        if (_contextMenuSlotIndex < 0 || CurrentCharacter == null)
        {
            HideContextMenu();
            return;
        }

        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            HideContextMenu();
            return;
        }

        if (!gm.TryDropInventoryItemToGround(CurrentCharacter, _contextMenuSlotIndex, out string feedback))
        {
            if (!string.IsNullOrEmpty(feedback))
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{feedback}"));
        }

        HideContextMenu();
        ClearSelection();
        RefreshUI();
    }

    private bool IsRightMouseDown()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(1))
            return true;
#endif
        return false;
    }

    private bool IsLeftMouseDown()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(0))
            return true;
#endif
        return false;
    }
    private bool IsOverRect(Image img, Vector2 localMousePos)
    {
        if (img == null) return false;
        var rt = img.GetComponent<RectTransform>();
        Vector3[] corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        RectTransform panelRT = PanelRoot.GetComponent<RectTransform>();
        for (int i = 0; i < 4; i++)
            corners[i] = panelRT.InverseTransformPoint(corners[i]);

        float minX = corners[0].x, maxX = corners[2].x;
        float minY = corners[0].y, maxY = corners[2].y;
        return localMousePos.x >= minX && localMousePos.x <= maxX &&
               localMousePos.y >= minY && localMousePos.y <= maxY;
    }

    private Vector3 GetMousePosition()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null) return mouse.position.ReadValue();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.mousePosition;
#endif
        return Vector3.zero;
    }

    // ===== CLICK HANDLING =====

    /// <summary>Called when an equipment slot is clicked.</summary>
    public void OnEquipSlotClicked(EquipSlot slot)
    {
        HideContextMenu();
        var inv = GetInventory();
        if (inv == null) return;

        // In combat both go through the catalog's equipment entries at their RAW costs (GameManager.TryInventoryEquip and
        // TryInventoryUnequip; batch 13 step 15, owner question Q5's default, ITM-069): draw, sheathe, ready or loose a
        // shield; armor and the other worn slots are locked (ITM-095). Outside combat they take their time.
        GameManager gm = GameManager.Instance;
        if (_hasSelection && _selectedGeneralSlot >= 0)
        {
            var item = inv.GeneralSlots[_selectedGeneralSlot];
            if (item != null && item.CanEquipIn(slot))
            {
                string feedback = string.Empty;
                bool changed = gm != null
                    ? gm.TryInventoryEquip(CurrentCharacter, _selectedGeneralSlot, slot, out feedback)
                    : inv.EquipFromInventory(_selectedGeneralSlot, slot);
                if (!changed && !string.IsNullOrEmpty(feedback))
                    gm.CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", feedback));
                ClearSelection();
                RefreshUI();
                if (changed)
                    NotifyStatsChanged();
            }
            else
            {
                ClearSelection();
                RefreshUI();
            }
        }
        else
        {
            if (inv.GetEquipped(slot) != null)
            {
                string feedback = string.Empty;
                bool changed = gm != null ? gm.TryInventoryUnequip(CurrentCharacter, slot, out feedback) : inv.Unequip(slot);
                if (!changed && !string.IsNullOrEmpty(feedback))
                    gm.CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", feedback));
                ClearSelection();
                RefreshUI();
                if (changed)
                    NotifyStatsChanged();
            }
        }
    }

    /// <summary>Called when a general inventory slot is clicked.</summary>
    public void OnGeneralSlotClicked(int index)
    {
        HideContextMenu();
        var inv = GetInventory();
        if (inv == null) return;

        if (_hasSelection && _selectedEquipSlot != EquipSlot.None)
        {
            ClearSelection();
            RefreshUI();
            return;
        }

        if (_hasSelection && _selectedGeneralSlot >= 0)
        {
            // Clicking the same selected consumable slot uses the item.
            if (_selectedGeneralSlot == index)
            {
                ItemData selectedItem = inv.GeneralSlots[index];
                if (selectedItem != null && selectedItem.IsConsumable)
                {
                    TryUseConsumable(index, selectedItem);
                    return;
                }

                ClearSelection();
                RefreshUI();
                return;
            }

            var temp = inv.GeneralSlots[_selectedGeneralSlot];
            inv.GeneralSlots[_selectedGeneralSlot] = inv.GeneralSlots[index];
            inv.GeneralSlots[index] = temp;
            ClearSelection();
            RefreshUI();
            return;
        }

        ItemData clickedItem = inv.GeneralSlots[index];
        if (clickedItem == null)
            return;

        // Single-click convenience: consumables can be used directly from inventory.
        if (clickedItem.IsConsumable)
        {
            TryUseConsumable(index, clickedItem);
            return;
        }

        _selectedGeneralSlot = index;
        _hasSelection = true;
        RefreshUI();
    }

    private void TryUseConsumable(int index, ItemData item)
    {
        if (CurrentCharacter == null || item == null)
            return;

        GameManager gm = GameManager.Instance;
        bool used = false;
        string feedback = string.Empty;

        if (gm != null)
        {
            used = gm.TryUseConsumableFromInventory(CurrentCharacter, index, out feedback);
            if (!used && !string.IsNullOrEmpty(feedback))
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{feedback}"));
        }

        if (!used && gm == null)
        {
            feedback = "Cannot use consumables: GameManager is unavailable.";
        }

        if (used)
            NotifyStatsChanged();

        ClearSelection();
        RefreshUI();
    }
    private void ClearSelection()
    {
        _selectedGeneralSlot = -1;
        _selectedEquipSlot = EquipSlot.None;
        _hasSelection = false;
    }

    // ===== REFRESH =====

    public void RefreshUI()
    {
        if (CurrentCharacter == null) return;
        var stats = CurrentCharacter.Stats;
        var inv = GetInventory();
        if (inv == null) return;

        if (_charNameText != null)
            _charNameText.text = $"{stats.CharacterName}'s Inventory ({stats.CharacterClass} Lv {stats.Level})";

        if (_charStatsText != null)
        {
            string baseSummary = $"HP: {stats.CurrentHP}/{stats.MaxHP}  AC: {stats.ArmorClass}  Atk: {CharacterStats.FormatMod(stats.AttackBonus)}  Dmg: {stats.BaseDamageCount}d{stats.BaseDamageDice}";
            string armorSummary = stats.ArmorCheckPenalty > 0 ? $"  ACP: -{stats.ArmorCheckPenalty}" : "";

            int asfChance = (stats.IsAffectedByArcaneSpellFailure)
                ? Mathf.Clamp(stats.ArcaneSpellFailure, 0, 100)
                : 0;
            string asfSummary = asfChance > 0 ? $"  ASF: {asfChance}%" : "";
            string encumbranceSummary = $"\nLoad: {stats.EncumbranceSummary}";

            _charStatsText.text = baseSummary + armorSummary + asfSummary + encumbranceSummary;
        }

        foreach (var def in VisibleEquipSlots)
        {
            if (_equipSlotBgs.TryGetValue(def.Slot, out var bg) && _equipSlotTexts.TryGetValue(def.Slot, out var text))
            {
                RefreshEquipSlot(bg, text, inv.GetEquipped(def.Slot), "Empty");
            }
        }

        // Refresh slotless items display
        RefreshSlotlessDisplay(inv);

        for (int i = 0; i < Inventory.GeneralSlotCount; i++)
            RefreshGeneralSlot(i, inv.GeneralSlots[i]);

        if (_instructionText != null)
        {
            if (_hasSelection && _selectedGeneralSlot >= 0)
            {
                var selItem = inv.GeneralSlots[_selectedGeneralSlot];
                string itemName = selItem != null ? selItem.Name : "item";
                bool selectedIsConsumable = selItem != null && selItem.IsConsumable;
                _instructionText.text = selectedIsConsumable
                    ? $"Selected: {itemName}\nClick again to use, or click another inventory slot to swap."
                    : $"Selected: {itemName}\nClick an equipment slot to equip, or another inventory slot to swap.";
                _instructionText.color = new Color(0.4f, 0.9f, 0.4f);
            }
            else
            {
                _instructionText.text = "Click equipment items to select/equip.\nClick consumables to use. Right-click inventory items to drop.";
                _instructionText.color = new Color(0.6f, 0.6f, 0.5f);
            }
        }
    }

    private void RefreshEquipSlot(Image bg, Text text, ItemData item, string emptyLabel)
    {
        if (bg == null || text == null) return;
        if (item != null)
        {
            string displayName = item.FullNameWithEnhancement;
            text.text = string.IsNullOrEmpty(item.IconChar) ? displayName : $"{item.IconChar}\n{displayName}";
            // D&D 3.5e: Color text by quality tier (masterwork=blue, material=purple, magic=gold)
            Color qualityColor = item.GetQualityColor();
            text.color = qualityColor == Color.white ? item.IconColor : qualityColor;
            bg.color = SlotEquipped;
        }
        else
        {
            text.text = emptyLabel;
            text.color = new Color(0.4f, 0.4f, 0.4f);
            bg.color = SlotEmpty;
        }
    }

    private void RefreshGeneralSlot(int index, ItemData item)
    {
        if (_generalSlotBgs[index] == null) return;

        bool isSelected = (_hasSelection && _selectedGeneralSlot == index);

        if (item != null)
        {
            // Show icon with stack count / charge count for stackable items and wands
            string iconText = item.IconChar ?? "";
            if (item.IsWand)
            {
                if (item.CurrentCharges <= 0)
                    iconText = $"{iconText}\n<size=8>empty</size>";
                else
                    iconText = $"{iconText}\n<size=8>{item.CurrentCharges}/{item.MaxCharges}</size>";
            }
            else if (item.IsStackable && item.StackCount > 1)
                iconText = $"{iconText}\n<size=9>x{item.StackCount}</size>";
            else if (item.IsAmmunition && item.Quantity > 0)
                iconText = $"{iconText}\n<size=9>x{item.Quantity}</size>";

            _generalSlotTexts[index].text = iconText;
            _generalSlotTexts[index].color = item.IconColor;
            _generalSlotBgs[index].color = isSelected ? SlotSelected : SlotNormal;
        }
        else
        {
            _generalSlotTexts[index].text = "";
            _generalSlotBgs[index].color = isSelected ? SlotSelected : SlotEmpty;
        }
    }

    // ===== TOOLTIP =====

    private void ShowTooltip(ItemData item)
    {
        if (item == null || _tooltipPanel == null) return;
        _tooltipPanel.SetActive(true);
        string tooltipName = item.FullNameWithEnhancement;
        if (item.IsWand)
        {
            if (item.CurrentCharges <= 0)
                tooltipName = $"{tooltipName} [DEPLETED]";
            else
                tooltipName = $"{tooltipName} ({item.CurrentCharges}/{item.MaxCharges} charges)";
        }
        else if (item.IsStackable && item.StackCount > 1)
            tooltipName = $"{tooltipName} (x{item.StackCount})";
        _tooltipNameText.text = tooltipName;
        _tooltipNameText.color = item.GetQualityColor(); // Color-coded by quality tier
        _tooltipTypeText.text = item.Type.ToString();
        _tooltipStatsText.text = item.GetStatSummary();
        _tooltipDescText.text = item.Description;
    }

    private void ShowEquipTooltip(EquipSlot slot)
    {
        var inv = GetInventory();
        if (inv == null) return;
        var item = inv.GetEquipped(slot);
        if (item != null)
            ShowTooltip(item);
        else
            HideTooltip();
    }

    private void HideTooltip()
    {
        if (_tooltipPanel != null)
            _tooltipPanel.SetActive(false);
    }

    // ===== HELPERS =====

    private Inventory GetInventory()
    {
        if (CurrentCharacter == null) return null;
        return CurrentCharacter.InventoryComp?.CharacterInventory;
    }

    private void NotifyStatsChanged()
    {
        if (GameManager.Instance != null && GameManager.Instance.CombatUI != null)
        {
            GameManager.Instance.CombatUI.UpdateAllStats(
                GameManager.Instance.PC1, GameManager.Instance.PC2, GameManager.Instance.NPC);
        }
    }

    // ===== UI CREATION HELPERS =====

    private Image CreateEquipSlot(Transform parent, string name, EquipSlot slot, Vector2 pos, Vector2 size, string label, out Text itemText)
    {
        GameObject slotGO = CreatePanel(parent, name,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
            pos, size,
            SlotEmpty);

        CreateText(slotGO.transform, name + "Label",
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -2), new Vector2(0, 16),
            label, 9, new Color(0.7f, 0.7f, 0.5f), TextAnchor.MiddleCenter);

        itemText = CreateText(slotGO.transform, name + "Item",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            new Vector2(0, -6), new Vector2(-4, -18),
            "Empty", 11, new Color(0.4f, 0.4f, 0.4f), TextAnchor.MiddleCenter);

        Button btn = slotGO.AddComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.pressedColor = Color.white;
        colors.selectedColor = Color.white;
        btn.colors = colors;
        btn.targetGraphic = slotGO.GetComponent<Image>();

        EquipSlot capturedSlot = slot;
        btn.onClick.AddListener(() => OnEquipSlotClicked(capturedSlot));

        return slotGO.GetComponent<Image>();
    }

    private void CreateGeneralSlot(Transform parent, int index, Vector2 pos, Vector2 size)
    {
        GameObject slotGO = CreatePanel(parent, "GenSlot_" + index,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
            pos, size,
            SlotEmpty);

        Text itemText = CreateText(slotGO.transform, "GenSlotText_" + index,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero,
            "", 22, Color.white, TextAnchor.MiddleCenter);

        _generalSlotBgs[index] = slotGO.GetComponent<Image>();
        _generalSlotTexts[index] = itemText;

        Button btn = slotGO.AddComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.pressedColor = Color.white;
        colors.selectedColor = Color.white;
        btn.colors = colors;
        btn.targetGraphic = slotGO.GetComponent<Image>();

        int capturedIndex = index;
        btn.onClick.AddListener(() => OnGeneralSlotClicked(capturedIndex));
    }

    private GameObject CreatePanel(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPos, Vector2 sizeDelta, Color bgColor)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        Image img = go.AddComponent<Image>();
        img.color = bgColor;
        return go;
    }

    private Text CreateText(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPos, Vector2 sizeDelta,
        string text, int fontSize, Color color, TextAnchor alignment)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        Text t = go.AddComponent<Text>();
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = alignment;
        t.font = _uiFont;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    // ════════════════════════════════════════════════════════════
    //  Slotless Items Display
    // ════════════════════════════════════════════════════════════

    private Text _slotlessHeaderText;
    private Text _slotlessItemsText;

    /// <summary>Refresh the slotless items display showing all equipped slotless wondrous items.</summary>
    private void RefreshSlotlessDisplay(Inventory inv)
    {
        if (inv == null) return;

        // Build slotless items text
        string slotlessText = "";
        if (inv.SlotlessItems != null && inv.SlotlessItems.Count > 0)
        {
            for (int i = 0; i < inv.SlotlessItems.Count; i++)
            {
                var item = inv.SlotlessItems[i];
                if (item == null) continue;
                string icon = string.IsNullOrEmpty(item.IconChar) ? "✨" : item.IconChar;
                slotlessText += $"  {icon} {item.Name}";
                if (i < inv.SlotlessItems.Count - 1) slotlessText += "\n";
            }
        }
        else
        {
            slotlessText = "  (none)";
        }

        // Update or create the slotless display text
        if (_slotlessItemsText != null)
        {
            _slotlessItemsText.text = slotlessText;
        }
    }
}