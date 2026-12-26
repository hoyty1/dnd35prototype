using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Manages all combat UI elements with D&D 3.5 ability score display.
/// Shows 6 ability scores with modifiers and derived stats for each character.
/// Supports 4 PC panels, multiple NPC panels, initiative order display, and character icons.
/// Includes action economy buttons (Move, 5-Foot Step, Drop Prone, Stand Up, Crawl, Attack, Full Attack, Dual Wield, End Turn).
/// Includes AoO warning confirmation dialog.
/// </summary>
public class CombatUI : MonoBehaviour
{
    [Header("Turn Indicator")]
    public Text TurnIndicatorText;

    [Header("Initiative Display")]
    public Text InitiativeOrderText;
    public GameObject InitiativePanel;

    [Header("PC1 Stats")]
    public Text PC1NameText;
    public Text PC1HPText;
    public Text PC1ACText;
    public Text PC1AtkText;
    public Text PC1SpeedText;
    public Text PC1AbilityText;
    public Image PC1HPBar;
    public GameObject PC1Panel;
    public Image PC1Icon;

    [Header("PC2 Stats")]
    public Text PC2NameText;
    public Text PC2HPText;
    public Text PC2ACText;
    public Text PC2AtkText;
    public Text PC2SpeedText;
    public Text PC2AbilityText;
    public Image PC2HPBar;
    public GameObject PC2Panel;
    public Image PC2Icon;

    [Header("PC3 Stats")]
    public Text PC3NameText;
    public Text PC3HPText;
    public Text PC3ACText;
    public Text PC3AtkText;
    public Text PC3SpeedText;
    public Text PC3AbilityText;
    public Image PC3HPBar;
    public GameObject PC3Panel;
    public Image PC3Icon;

    [Header("PC4 Stats")]
    public Text PC4NameText;
    public Text PC4HPText;
    public Text PC4ACText;
    public Text PC4AtkText;
    public Text PC4SpeedText;
    public Text PC4AbilityText;
    public Image PC4HPBar;
    public GameObject PC4Panel;
    public Image PC4Icon;

    [Header("Buff Display")]
    public Text PC1BuffText;
    public Text PC2BuffText;
    public Text PC3BuffText;
    public Text PC4BuffText;

    [Header("NPC Stats")]
    public Text NPCNameText;
    public Text NPCHPText;
    public Text NPCACText;
    public Text NPCAtkText;
    public Text NPCSpeedText;
    public Text NPCAbilityText;
    public Image NPCHPBar;

    /// <summary>UI data for each NPC stat panel (supports multiple enemies).</summary>
    public List<NPCPanelUI> NPCPanels = new List<NPCPanelUI>();

    [Header("Combat Log")]
    public Text CombatLogText;  // Legacy single-text reference (kept for backward compat)
    public GameObject CombatLogContent;     // Content container for scrollable log messages
    public ScrollRect CombatLogScrollRect;  // ScrollRect for auto-scrolling

    [Header("Action Buttons - Action Economy")]
    public GameObject ActionPanel;
    public Button MoveButton;
    public Button WithdrawButton;       // Withdraw (Full-Round Action, starting space provokes no AoO from visible enemies)
    public Button RunButton;            // Run (Full-Round Action, 4x speed in a straight line, PHB p.144; combat basics step 13, CMB-202)
    public Button MinimumMoveButton;    // Move 5 ft (Full-Round Action) of a creature too slow for a square; shown only to one (PHB p.163; batch 17 step 4b)
    public Button TumbleButton;         // Tumble (a move at half speed, or full speed at -10; PHB p.84; combat basics step 14, CMB-027, D5)
    public Button FiveFootStepButton;   // 5-foot step (Free Action, no AoO)
    public Button DropProneButton;      // Drop prone (Free Action)
    public Button StandUpButton;        // Stand up (Move Action, provokes AoO)
    public Button CrawlButton;          // Crawl 5 ft (Move Action, provokes AoO)
    public Button AttackButton;         // Single attack (Standard Action)
    public Button AttackThrownButton;          // Thrown attack (Standard, or sequence continuation for throwable melee)
    public Button AttackOffHandButton;         // Off-hand attack (once/turn; can be used in iterative sequence)
    public Button AttackOffHandThrownButton;   // Off-hand thrown attack (once/turn; can be used in iterative sequence)
    public Button FullAttackButton;     // Full Attack (Full-Round Action)
    public Button SpecialAttackButton;  // Combat maneuvers (Standard Action)
    public Button TurnUndeadButton;     // Turn Undead (Standard Action, Cleric/Paladin only)
    public Button DomainPowerButton;    // Domain Power activation (Cleric only, various domains)
    public Button SmiteButton;          // Smite: declare a paladin or template smite for the next melee attack (no action)
    public Button LayOnHandsButton;     // Paladin Lay on Hands (Standard Action, PHB p.44)
    public Button WildShapeButton;      // Druid Wild Shape or change back (Standard Action, PHB p.37)
    public Button GrappleActionsButton; // Legacy grapple menu button (deprecated)
    public Button GrappleDamageButton;          // Grapple: deal damage (Standard Action)
    public Button GrappleLightWeaponAttackButton; // Grapple: attack with main-hand light weapon (Standard Action)
    public Button GrappleUnarmedAttackButton;     // Grapple: attack unarmed strike (Standard Action)
    public Button GrapplePinButton;             // Grapple: pin/maintain pin (Standard Action)
    public Button GrappleEscapeArtistButton;    // Grapple: escape via Escape Artist (Standard Action)
    public Button GrappleEscapeCheckButton;     // Grapple: escape via opposed grapple (iterative grapple attack)
    public Button GrappleMoveButton;            // Grapple: move while grappling (Standard Action)
    public Button GrappleUseOpponentWeaponButton; // Grapple: use opponent weapon (Standard Action)
    public Button GrappleDisarmSmallObjectButton; // Grapple: disarm small object (Stub)
    public Button GrappleReleasePinnedButton;   // Grapple: release pinned opponent (Free Action)
    public Button GrappleRetrieveComponentButton; // Grapple: retrieve a spell component (Full-Round Action; PHB p.156, CMB-033)
    public Button AidAnotherButton;     // Aid Another (Standard Action)
    public Button OverrunButton;        // Overrun (Standard Action)
    public Button ChargeButton;         // Charge (Full-Round Action)
    public Button DualWieldButton;      // Dual Wield (Full-Round Action)
    public Button EndTurnButton;
    public Button ReloadButton;            // Reload equipped crossbow (action varies by weapon/feat)
    public Button DropEquippedItemButton;  // Drop currently held equipped item (Free Action)
    public Button PickUpItemButton;        // Pick up item from current or adjacent square (Move Action, provokes AoO)
    public Button DamageModeToggleButton;  // Toggle attack damage mode (Lethal/Nonlethal)
    public Text ActionStatusText;          // Shows current action economy status

    [Header("Monk/Barbarian/Bard Buttons")]
    public Button FlurryOfBlowsButton;     // Flurry of Blows (Full-Round Action, Monk only)
    public Button RageButton;              // Barbarian Rage (Free Action)
    public Text RageStatusText;            // Shows rage/fatigue status
    public Button BardicMusicButton;       // Bardic Music (Standard Action, Bard only)
    public Text BardicMusicStatusText;     // Shows bardic music status (active ability, uses remaining)

    [Header("Spellcasting")]
    public Button CastSpellButton;         // Cast Spell (Standard Action)
    public Button MaintainConcentrationButton; // Maintain the concentration spell (Standard Action, PHB p.176)
    public Button UseImbuedSpellButton;    // Cast Imbued Spell (Standard Action) — Imbue with Spell Ability target
    public Button ControlFlamingSphereButton; // Move Flaming Sphere (Move Action)
    public Button DischargeTouchButton;    // Deliver currently held touch charge (Free Action)
    public Button DismissDisguiseSelfButton; // Dismiss Disguise Self (Standard Action)
    public Button DismissExpeditiousRetreatButton; // Dismiss Expeditious Retreat (Free Action)
    public Button DismissJumpButton; // Dismiss Jump (Standard Action)
    public Button DismissInvisibilityButton; // Dismiss Invisibility (Standard Action)
    public Button DismissSeeInvisibilityButton; // Dismiss See Invisible (Free Action)
    public Button UseItemButton;               // Quick Use Item (Move Action, opens QuickItemUsePanel)
    public Button BreakWallButton;             // Break Wall of Ice (STR check, Standard Action)
    public Text SpellSlotsText;            // Shows remaining spell slots
    [Header("Feat Controls")]
    public GameObject PowerAttackPanel;     // Panel containing Power Attack slider
    public Slider PowerAttackSlider;        // Slider for Power Attack value (0 to BAB)
    public Text PowerAttackLabel;           // Shows "Power Attack: -X attack / +Y damage"
    public GameObject RapidShotPanel;       // Panel containing Rapid Shot toggle
    public Button RapidShotToggle;          // Toggle button for Rapid Shot
    public Text RapidShotLabel;             // Shows "Rapid Shot: ON/OFF"
    public Button AttackDefensivelyButton;    // Single attack (standard) while fighting defensively
    public Button FullAttackDefensivelyButton; // Full attack while fighting defensively
    public Button TotalDefenseButton;          // Total defense (Standard Action, PHB p.142; the catalog's shared action, CMB-179)
    public Button GropeButton;                 // Grope for an unseen foe in two adjacent squares (Standard Action; DMG p.295; CMB-303)
    public Button LookAgainButton;             // Look, listen or smell again (Move Action; PHB p.79, p.83; CMB-183)
    public Button FirstAidButton;              // First aid on an adjacent dying creature (Standard Action, provokes; Heal DC 15, PHB p.75-76; CMB-224)
    public Button ReadyButton;                 // Ready (standard action: a readied action and its trigger; PHB p.160; combat basics step 17)
    public Button DelayButton;                 // Delay (no action: act after a chosen creature in the initiative order; PHB p.160; combat basics step 15)
    public Button StartFullRoundButton;        // Start Full-Round Action (standard: start a heavy crossbow's load, a coup de grace or a 1-round casting, completed next round; PHB p.142; combat basics step 22)
    public Button SpringAttackButton;          // Spring Attack (the attack action with movement before and after; PHB p.100; combat basics step 18)
    public Button ShotOnTheRunButton;          // Shot on the Run (the same with a ranged attack; PHB p.100; combat basics step 18)
    public Button WhirlwindAttackButton;       // Whirlwind Attack (full-round: one melee attack at full BAB on each opponent within reach; PHB p.102; combat basics step 19)
    public Button ManyshotButton;              // Manyshot (standard: two or more arrows on one roll at a foe within 30 ft.; PHB p.97; combat basics step 19)
    public Button StunningFistButton;          // Stunning Fist (free declaration before the next unarmed attack; PHB p.101; combat basics step 19)
    public Button GazeStanceButton;            // Gaze stance (Free: normal, eyes averted, eyes shut; MM p.310; the catalog's gaze-stance entry, batch 16 step 13)
    public Button MonsterAbilityButton;        // Breath weapon, spittle, engulf, ranged specials (the catalog's shared monster entries; batch 13 step 18, D11)


    [Header("Layout Panels")]
    public GameObject PartyPanelGO;          // Left-side party panel container
    public GameObject CombatDataPanelGO;     // Bottom combat data panel container

    [Header("Floating Windows")]
    public RectTransform CombatLogWindowRect;
    public RectTransform ActionWindowRect;
    public ResizableWindow CombatLogResizable;
    public ResizableWindow ActionWindowResizable;
    public Button ResetUILayoutButton;
    /// <summary>The combat HUD's "AI speed" button on the combat log's title bar (grouped AI turns step 6): cycles GameSettings.aiTurnSpeed.</summary>
    public Button AiSpeedButton;
    public Text AiSpeedLabel;
    /// <summary>The combat HUD's "Group AI turns" toggle beside the AI speed button (grouped AI turns step 11, Q1): turns GameSettings.groupAiTurns on or off.</summary>
    public Button GroupAiTurnsButton;
    public Text GroupAiTurnsLabel;
    /// <summary>The combat HUD's information toggle beside the two (batch 17 step 16): open or fair information (PartyView).</summary>
    public Button InformationButton;
    public Text InformationLabel;
    public Vector2 DefaultCombatLogWindowPosition;
    public Vector2 DefaultCombatLogWindowSize;
    public Vector2 DefaultActionWindowPosition;
    public Vector2 DefaultActionWindowSize;

    // Active-PC indicator images on the panels
    public Image PC1ActiveIndicator;
    public Image PC2ActiveIndicator;
    public Image PC3ActiveIndicator;
    public Image PC4ActiveIndicator;

    // Legacy aliases for compatibility
    public Text PCNameText { get => PC1NameText; set => PC1NameText = value; }
    public Text PCHPText { get => PC1HPText; set => PC1HPText = value; }
    public Text PCACText { get => PC1ACText; set => PC1ACText = value; }
    public Image PCHPBar { get => PC1HPBar; set => PC1HPBar = value; }

    /// <summary>
    /// Update stat displays for both PCs and all NPCs.
    /// Supports the new multi-NPC system while maintaining backward compatibility.
    /// </summary>
    public void UpdateAllStats(CharacterController pc1, CharacterController pc2, CharacterController npc)
    {
        EnsureCharacterInfoPanel();
        PresentPanel(_characterInfoPanel?.CaptureAllStats(pc1, pc2, npc));
    }

    /// <summary>
    /// Update stat displays for all 4 PCs and multiple NPCs.
    /// </summary>
    public void UpdateAllStats4PC(List<CharacterController> pcs, List<CharacterController> npcs)
    {
        EnsureCharacterInfoPanel();
        PresentPanel(_characterInfoPanel?.CaptureAllStats4PC(pcs, npcs));
    }

    /// <summary>
    /// Update stat displays for both PCs and multiple NPCs (legacy 2-PC version).
    /// </summary>
    public void UpdateAllStatsMultiNPC(CharacterController pc1, CharacterController pc2, List<CharacterController> npcs)
    {
        EnsureCharacterInfoPanel();
        PresentPanel(_characterInfoPanel?.CaptureAllStatsMultiNPC(pc1, pc2, npcs));
    }

    /// <summary>
    /// The presentation facade of a stat panel update (grouped AI turns step 8, Queued class): the values were captured
    /// at call time; the snapshot is written at once in Passthrough, or recorded as a Panel beat while queueing.
    /// </summary>
    private void PresentPanel(PanelSnapshot snap)
    {
        if (snap == null)
            return;
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.Panel, Ui = this, Panel = snap });
            return;
        }
        CharacterInfoPanel.Apply(snap);
    }

    /// <summary>
    /// Legacy 2-param overload for backward compatibility.
    /// </summary>
    public void UpdateStats(CharacterController pc, CharacterController npc)
    {
        UpdateAllStats(pc, null, npc);
    }

    public void SetTurnIndicator(string message)
    {
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.TurnIndicator, Ui = this, Text = message });
            return;
        }
        ApplyTurnIndicator(message);
    }

    internal void ApplyTurnIndicator(string message)
    {
        if (TurnIndicatorText != null)
            TurnIndicatorText.text = message;
        PresentationTrace.State("indicator", message);
    }

    /// <summary>
    /// Build a standardized short flanking indicator for turn/targeting text.
    /// </summary>
    public string BuildFlankingIndicator(bool isFlanking, CharacterController flankingAlly)
    {
        EnsureTargetSelectionPanel();
        return _targetSelectionPanel != null
            ? _targetSelectionPanel.BuildFlankingIndicator(isFlanking, flankingAlly)
            : string.Empty;
    }

    public void SetCurrentTarget(CharacterController target)
    {
        EnsureTargetSelectionPanel();
        _targetSelectionPanel?.SetTarget(target);
    }

    public CharacterController GetCurrentTarget()
    {
        EnsureTargetSelectionPanel();
        return _targetSelectionPanel != null ? _targetSelectionPanel.GetCurrentTarget() : null;
    }

    public void ClearCurrentTarget()
    {
        EnsureTargetSelectionPanel();
        _targetSelectionPanel?.ClearTarget();
    }

    /// <summary>
    /// Update the initiative order display text.
    /// </summary>
    public void UpdateInitiativeDisplay(string initiativeText)
    {
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.Initiative, Ui = this, Text = initiativeText });
            return;
        }
        ApplyInitiativeDisplay(initiativeText);
    }

    internal void ApplyInitiativeDisplay(string initiativeText)
    {
        EnsureInitiativePanel();
        _initiativePanel?.UpdateInitiativeDisplay(initiativeText);
        PresentationTrace.State("initiative", initiativeText);
    }

    /// <summary>
    /// Adds a message to the persistent scrollable combat log.
    /// Messages accumulate throughout combat and can be scrolled.
    /// </summary>
    public void ShowCombatLog(string message)
    {
        // The scenario hook stays the first statement: it runs at rules time, whatever the presentation does.
        ScenarioHooks.CombatLog?.Invoke(message);
        string drawn = PartyLog.Filter(message); // what the party may read, by what it knows now (batch 17 step 22b)
        if (PartyLog.TookAll(message, drawn))
            return; // no blank row in place of a line that told only hidden numbers
        message = drawn;
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.Log, Ui = this, Text = message });
            return;
        }
        ApplyCombatLog(message);
    }

    internal void ApplyCombatLog(string message)
    {
        EnsureCombatLogPanel();
        _combatLogPanel?.AddMessage(message);
        PresentationTrace.Applied("log", message);
    }

    /// <summary>
    /// Adds a visual turn separator line to the combat log.
    /// </summary>
    public void AddTurnSeparator(int turnNumber)
    {
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.TurnSeparator, Ui = this, Index = turnNumber });
            return;
        }
        ApplyTurnSeparator(turnNumber);
    }

    internal void ApplyTurnSeparator(int turnNumber)
    {
        EnsureCombatLogPanel();
        _combatLogPanel?.AddTurnSeparator(turnNumber);
        if (PresentationTrace.Recording)
            PresentationTrace.Applied("sep", turnNumber.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Clears all messages from the combat log. Call when combat ends.
    /// </summary>
    public void ClearCombatLog()
    {
        EnsureCombatLogPanel();
        _combatLogPanel?.ClearLog();
    }

    public void ClearTurnOrderDisplay()
    {
        UpdateInitiativeDisplay(string.Empty);
    }

    /// <summary>
    /// Resets combat UI widgets/panels to a clean baseline for the next encounter loop combat.
    /// </summary>
    public void ResetAllUI(bool clearCombatLog = true)
    {
        Debug.Log("[CombatUI] ResetAllUI ENTER");

        SetActionButtonsVisible(false);
        EnsureActionButtonPanel();
        _actionButtonPanel?.HideAllActionButtons();

        HideSpecialAttackMenu();
        HideSpecialStyleSelectionMenu();
        HideBullRushExtraPushChoice();
        HideAoOConfirmationPrompt();
        HideDisarmWeaponSelection();
        HideTouchSpellPrompt();
        HideSpellSelection();
        HideSummonContextMenu();
        HideSummonCreatureSelection();
        HidePickUpItemSelection();
        HideDropEquippedItemSelection();
        HideDisguiseSelfRaceSelector();

        ClearCurrentTarget();
        SetActivePC(0);
        SetActiveNPC(-1);
        SetTurnIndicator(string.Empty);
        ClearTurnOrderDisplay();
        ResetDamageModeToggleVisual();
        ClearSpontaneousCastState();

        if (clearCombatLog)
            ClearCombatLog();

        Debug.Log("[CombatUI] ResetAllUI EXIT");
    }

    public void InitializeForCombat()
    {
        Debug.Log("[CombatUI] Initializing for combat");

        ResetAllUI(clearCombatLog: true);

        if (gameObject != null && !gameObject.activeSelf)
            gameObject.SetActive(true);

        if (ActionPanel != null)
            ActionPanel.SetActive(true);

        ShowPositioningInstructions();

        Debug.Log("[CombatUI] Combat UI initialized");
    }

    public void ShowPositioningInstructions()
    {
        SetTurnIndicator("Roll initiative and prepare actions.");
    }

    /// <summary>
    /// The control beat (grouped AI turns S1, Control class): a presentation boundary, then the show (at once in
    /// Passthrough; recorded while queueing).
    /// </summary>
    public void ShowActionButtonsForCharacter(CharacterController character)
    {
        CombatPresentation.Boundary(PresentationBoundary.Control);
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat
            {
                Kind = BeatKind.Control, Ui = this, Creature = character,
                Show = () => ApplyShowActionButtonsForCharacter(character)
            });
            return;
        }
        ApplyShowActionButtonsForCharacter(character);
    }

    private void ApplyShowActionButtonsForCharacter(CharacterController character)
    {
        string name = character != null && character.Stats != null ? character.Stats.CharacterName : "<null>";
        PresentationTrace.Applied("control", name);
        Debug.Log($"[CombatUI] Showing action buttons for {name}");

        SetActionButtonsVisible(true);

        if (character != null)
        {
            UpdateActionButtons(character);
            UpdateFeatControls(character);
        }

        Debug.Log("[CombatUI] Action buttons shown");
    }

    public void AddCombatMessage(string message, MessageType type = MessageType.Normal)
    {
        PresentQueuedClosure("log", () =>
        {
            EnsureCombatLogPanel();
            _combatLogPanel?.AddMessage(message, type);
            PresentationTrace.Applied("log", message);
        });
    }

    public void LogAttack(string attacker, string target, int roll, int mod, int total, int ac, bool hit)
    {
        PresentQueuedClosure("log", () =>
        {
            EnsureCombatLogPanel();
            _combatLogPanel?.LogAttack(attacker, target, roll, mod, total, ac, hit);
            if (PresentationTrace.Recording)
                PresentationTrace.Applied("log", "attack " + attacker + ">" + target + " " + total + " vs " + ac + (hit ? " hit" : " miss"));
        });
    }

    public void LogDamage(string target, int damage, string damageType = "")
    {
        PresentQueuedClosure("log", () =>
        {
            EnsureCombatLogPanel();
            _combatLogPanel?.LogDamage(target, damage, damageType);
            if (PresentationTrace.Recording)
                PresentationTrace.Applied("log", "damage " + target + " " + damage + " " + damageType);
        });
    }

    /// <summary>
    /// A rarely used Queued-class call (no caller today): applied at once in Passthrough, recorded as a QueuedClosure beat
    /// (a closure over the call's own arguments) while queueing. Its apply writes its own trace line, in both paths, so
    /// the beat adds none (unlike a Deferred beat's "defer" line).
    /// </summary>
    private void PresentQueuedClosure(string label, System.Action apply)
    {
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.QueuedClosure, Ui = this, Text = label, Show = apply });
            return;
        }
        apply();
    }

    public string ExportCombatLog()
    {
        EnsureCombatLogPanel();
        return _combatLogPanel != null ? _combatLogPanel.ExportLog() : string.Empty;
    }

    public void SetActionButtonsVisible(bool visible)
    {
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.ActionButtonsVisible, Ui = this, Flag = visible });
            return;
        }
        ApplyActionButtonsVisible(visible);
    }

    internal void ApplyActionButtonsVisible(bool visible)
    {
        PresentationTrace.State("buttons", visible ? "1" : "0");
        if (ActionPanel != null)
            ActionPanel.SetActive(visible);
        if (!visible)
        {
            if (PowerAttackPanel != null) PowerAttackPanel.SetActive(false);
            if (RapidShotPanel != null) RapidShotPanel.SetActive(false);
            if (RageStatusText != null) RageStatusText.gameObject.SetActive(false);
            if (ControlFlamingSphereButton != null) ControlFlamingSphereButton.gameObject.SetActive(false);
            if (MaintainConcentrationButton != null) MaintainConcentrationButton.gameObject.SetActive(false);
            if (DischargeTouchButton != null) DischargeTouchButton.gameObject.SetActive(false);
            if (DismissSeeInvisibilityButton != null) DismissSeeInvisibilityButton.gameObject.SetActive(false);
            if (BreakWallButton != null) BreakWallButton.gameObject.SetActive(false);
            if (UseImbuedSpellButton != null) UseImbuedSpellButton.gameObject.SetActive(false);
            if (UseItemButton != null) UseItemButton.gameObject.SetActive(false);
            HideSpecialAttackMenu();
            HideSpecialStyleSelectionMenu();
            HideBullRushExtraPushChoice();
            HidePickUpItemSelection();
            HideDropEquippedItemSelection();
            HideDisguiseSelfRaceSelector();
            ResetDamageModeToggleVisual();
        }
    }

    public void ShowDisguiseSelfRaceSelector(string casterName, SizeCategory sizeCategory, List<string> raceOptions, System.Action<string> onSelect, System.Action onCancel)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowDisguiseSelfRaceSelector)); // S3 fallback (grouped AI turns step 10)
        EnsureDisguiseSelfRaceSelector();
        _disguiseSelfRaceSelector?.Show(casterName, sizeCategory, raceOptions, onSelect, onCancel);
    }

    public void HideDisguiseSelfRaceSelector()
    {
        _disguiseSelfRaceSelector?.Hide();
    }

    public bool IsDisguiseSelfRaceSelectorOpen()
    {
        return _disguiseSelfRaceSelector != null && _disguiseSelfRaceSelector.IsOpen;
    }

    /// <summary>Shows the AI turn speed in force on the "AI speed" button (GameSettings.CurrentAiTurnSpeed).</summary>
    public void RefreshAiSpeedButton()
    {
        if (AiSpeedLabel != null)
            AiSpeedLabel.text = GameSettings.AiTurnSpeedLabel(GameSettings.CurrentAiTurnSpeed);
    }

    /// <summary>Shows whether Group AI turns is on, on the "Group AI turns" toggle (GameSettings.CurrentGroupAiTurns).</summary>
    public void RefreshGroupAiTurnsButton()
    {
        if (GroupAiTurnsLabel != null)
            GroupAiTurnsLabel.text = GameSettings.GroupAiTurnsLabel(GameSettings.CurrentGroupAiTurns);
    }

    /// <summary>Shows on the information toggle what is in force.</summary>
    public void RefreshInformationButton()
    {
        if (InformationLabel != null)
            InformationLabel.text = PartyView.ButtonLabel;
    }

    public void ResetFloatingWindowLayout()
    {
        DeleteWindowPrefs("ui_window_combat_log");
        DeleteWindowPrefs("ui_window_action_panel");

        if (CombatLogResizable != null)
            CombatLogResizable.ApplyWindowState(DefaultCombatLogWindowPosition, DefaultCombatLogWindowSize, saveToPlayerPrefs: true);
        else if (CombatLogWindowRect != null)
        {
            CombatLogWindowRect.sizeDelta = DefaultCombatLogWindowSize;
            CombatLogWindowRect.anchoredPosition = DefaultCombatLogWindowPosition;
        }

        if (ActionWindowResizable != null)
            ActionWindowResizable.ApplyWindowState(DefaultActionWindowPosition, DefaultActionWindowSize, saveToPlayerPrefs: true);
        else if (ActionWindowRect != null)
        {
            ActionWindowRect.sizeDelta = DefaultActionWindowSize;
            ActionWindowRect.anchoredPosition = DefaultActionWindowPosition;
        }

        PlayerPrefs.Save();
        ShowCombatLog(CombatLogHelper.Info("", "UI layout reset to default window positions and sizes."));
    }

    private static void DeleteWindowPrefs(string persistenceKey)
    {
        if (string.IsNullOrEmpty(persistenceKey))
            return;

        PlayerPrefs.DeleteKey(persistenceKey + "_x");
        PlayerPrefs.DeleteKey(persistenceKey + "_y");
        PlayerPrefs.DeleteKey(persistenceKey + "_w");
        PlayerPrefs.DeleteKey(persistenceKey + "_h");
    }

    private GameObject _touchSpellPromptPanel;
    private GameObject _specialAttackPanel;
    private GameObject _specialStyleSelectionPanel;
    /// <summary>Holder of a selection menu shown while the action panel is hidden (ShowSpecialStyleSelectionMenu, showWhileActionPanelHidden).</summary>
    private GameObject _specialStyleSelectionHost;
    private GameObject _summonSelectionPanel;
    private GameObject _disarmWeaponSelectionPanel;
    private GameObject _pickUpItemSelectionPanel;
    private GameObject _dropEquippedItemSelectionPanel;
    private bool _dischargeTouchHooked;
    private GameObject _summonContextMenuRoot;
    private bool _specialStyleMenuWasActiveLastFrame;

    private GameObject _confirmationPanel;
    private DisguiseSelfRaceSelector _disguiseSelfRaceSelector;
    private ActionButtonPanel _actionButtonPanel;
    private CombatLogPanel _combatLogPanel;
    private CharacterInfoPanel _characterInfoPanel;
    private TargetSelectionPanel _targetSelectionPanel;
    private InitiativePanel _initiativePanel;

    private void LogSpecialStyleMenuLifecycle(string eventName, string details = null)
    {
        string suffix = string.IsNullOrEmpty(details) ? string.Empty : $" | {details}";
        Debug.Log($"[CombatUI][SpecialStyleMenu] {eventName}{suffix}\nStackTrace:\n{System.Environment.StackTrace}");
    }

    private void Update()
    {
        bool isActive = _specialStyleSelectionPanel != null && _specialStyleSelectionPanel.activeSelf;
        if (_specialStyleMenuWasActiveLastFrame && !isActive)
        {
            LogSpecialStyleMenuLifecycle(
                "MENU_DISAPPEARED_BETWEEN_FRAMES",
                $"frame={Time.frameCount}");
        }

        _specialStyleMenuWasActiveLastFrame = isActive;
        HandleBullRushExtraPushKeyboardInput();
    }

    private void HandleBullRushExtraPushKeyboardInput()
    {
        if (_bullRushExtraPushPanel == null || !_bullRushExtraPushPanel.activeSelf)
            return;

        // 0 = push 5 ft and stay, 1-9 = push that many squares and follow; Escape = stay.
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CancelBullRushExtraPushChoice();
            return;
        }

        for (int i = 0; i <= 9; i++)
        {
            KeyCode alphaKey = (KeyCode)((int)KeyCode.Alpha0 + i);
            KeyCode keypadKey = (KeyCode)((int)KeyCode.Keypad0 + i);
            if ((Input.GetKeyDown(alphaKey) || Input.GetKeyDown(keypadKey)) && i <= _bullRushPushMaxFollowSquares)
            {
                OnBullRushExtraPushSelected(i);
                return;
            }
        }
#endif
#if ENABLE_INPUT_SYSTEM
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                CancelBullRushExtraPushChoice();
                return;
            }

            for (int i = 0; i <= 9; i++)
            {
                if (i > _bullRushPushMaxFollowSquares)
                    continue;

                bool pressed = false;
                switch (i)
                {
                    case 0: pressed = keyboard.digit0Key.wasPressedThisFrame || keyboard.numpad0Key.wasPressedThisFrame; break;
                    case 1: pressed = keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame; break;
                    case 2: pressed = keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame; break;
                    case 3: pressed = keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame; break;
                    case 4: pressed = keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame; break;
                    case 5: pressed = keyboard.digit5Key.wasPressedThisFrame || keyboard.numpad5Key.wasPressedThisFrame; break;
                    case 6: pressed = keyboard.digit6Key.wasPressedThisFrame || keyboard.numpad6Key.wasPressedThisFrame; break;
                    case 7: pressed = keyboard.digit7Key.wasPressedThisFrame || keyboard.numpad7Key.wasPressedThisFrame; break;
                    case 8: pressed = keyboard.digit8Key.wasPressedThisFrame || keyboard.numpad8Key.wasPressedThisFrame; break;
                    case 9: pressed = keyboard.digit9Key.wasPressedThisFrame || keyboard.numpad9Key.wasPressedThisFrame; break;
                }

                if (pressed)
                {
                    OnBullRushExtraPushSelected(i);
                    return;
                }
            }
        }
#endif
    }
    private void EnsureDischargeTouchButtonExists()
    {
        if (DischargeTouchButton == null)
        {
            if (ActionPanel == null || CastSpellButton == null) return;

            GameObject cloned = Instantiate(CastSpellButton.gameObject, CastSpellButton.transform.parent);
            cloned.name = "DischargeTouchButton";
            DischargeTouchButton = cloned.GetComponent<Button>();

            if (DischargeTouchButton == null) return;

            Text txt = DischargeTouchButton.GetComponentInChildren<Text>();
            if (txt != null) txt.text = "Discharge Touch";

            var img = DischargeTouchButton.GetComponent<Image>();
            if (img != null)
                img.color = new Color(0.35f, 0.2f, 0.55f, 1f);
        }

        if (!_dischargeTouchHooked && DischargeTouchButton != null)
        {
            DischargeTouchButton.onClick.RemoveAllListeners();
            DischargeTouchButton.onClick.AddListener(() =>
            {
                if (GameManager.Instance != null)
                    GameManager.Instance.OnDischargeHeldTouchButtonPressed();
            });
            _dischargeTouchHooked = true;
        }
    }
    // ========== ACTION ECONOMY UI ==========

    private bool HideStandaloneDisarmButtonsInMainActions()
    {
        if (ActionPanel == null)
            return false;

        bool standaloneDisarmWasVisible = false;
        Button[] allButtons = ActionPanel.GetComponentsInChildren<Button>(true);
        foreach (Button button in allButtons)
        {
            if (button == null)
                continue;

            bool isLikelyDisarmButton = button.name == "Disarm"
                || button.name == "DisarmBtn"
                || button.name == "DisarmButton"
                || button.name.Contains("StandaloneDisarm");
            if (!isLikelyDisarmButton)
                continue;

            bool isSpecialAttackMenuDisarm = _specialAttackPanel != null && button.transform.IsChildOf(_specialAttackPanel.transform);
            if (isSpecialAttackMenuDisarm)
                continue;

            if (button.gameObject.activeSelf || button.interactable)
            {
                standaloneDisarmWasVisible = true;
                Debug.LogWarning($"[CombatUI][Actions] Suppressing standalone Disarm button '{button.name}' from main actions. Disarm must be chosen via Special Attack menu.");
            }

            button.gameObject.SetActive(false);
            button.interactable = false;
        }

        return standaloneDisarmWasVisible;
    }

    private void EnsureCombatLogPanel()
    {
        if (_combatLogPanel == null)
            _combatLogPanel = GetComponent<CombatLogPanel>();

        if (_combatLogPanel == null)
            _combatLogPanel = gameObject.AddComponent<CombatLogPanel>();

        // Refreshes the references on every call; the panel builds its line pool only once (UI-001).
        _combatLogPanel.Initialize(this, CombatLogText, CombatLogContent, CombatLogScrollRect);
    }

    private void EnsureActionButtonPanel()
    {
        if (_actionButtonPanel == null)
            _actionButtonPanel = GetComponent<ActionButtonPanel>();

        if (_actionButtonPanel == null)
            _actionButtonPanel = gameObject.AddComponent<ActionButtonPanel>();

        _actionButtonPanel.Initialize(this);
    }

    private void EnsureDisguiseSelfRaceSelector()
    {
        if (_disguiseSelfRaceSelector == null)
            _disguiseSelfRaceSelector = GetComponent<DisguiseSelfRaceSelector>();

        if (_disguiseSelfRaceSelector == null)
            _disguiseSelfRaceSelector = gameObject.AddComponent<DisguiseSelfRaceSelector>();
    }

    private void EnsureCharacterInfoPanel()
    {
        if (_characterInfoPanel == null)
            _characterInfoPanel = GetComponent<CharacterInfoPanel>();

        if (_characterInfoPanel == null)
            _characterInfoPanel = gameObject.AddComponent<CharacterInfoPanel>();

        _characterInfoPanel.Initialize(this);
    }

    private void EnsureTargetSelectionPanel()
    {
        if (_targetSelectionPanel == null)
            _targetSelectionPanel = GetComponent<TargetSelectionPanel>();

        if (_targetSelectionPanel == null)
            _targetSelectionPanel = gameObject.AddComponent<TargetSelectionPanel>();

        _targetSelectionPanel.Initialize(this);
    }

    private void EnsureInitiativePanel()
    {
        if (_initiativePanel == null)
            _initiativePanel = GetComponent<InitiativePanel>();

        if (_initiativePanel == null)
            _initiativePanel = gameObject.AddComponent<InitiativePanel>();

        _initiativePanel.Initialize(this);
    }

    internal bool HideStandaloneDisarmButtonsInMainActionsForActionPanel()
    {
        return HideStandaloneDisarmButtonsInMainActions();
    }

    internal void EnsureDischargeTouchButtonExistsForActionPanel()
    {
        EnsureDischargeTouchButtonExists();
    }

    /// <summary>
    /// Update the action panel buttons based on the current action economy state.
    /// </summary>
    public void UpdateActionButtons(CharacterController pc)
    {
        EnsureActionButtonPanel();
        _actionButtonPanel.UpdateActionButtons(pc);
    }

    public void RefreshActionButtons()
    {
        EnsureActionButtonPanel();
        _actionButtonPanel.RefreshActionButtons();
    }

    public void OnGrappleActionsClicked()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.ShowGrappleActionMenu();
    }

    public void ResetDamageModeToggleVisual()
    {
        if (DamageModeToggleButton == null)
            return;

        DamageModeToggleButton.gameObject.SetActive(false);
        DamageModeToggleButton.interactable = false;

        Text label = DamageModeToggleButton.GetComponentInChildren<Text>();
        if (label != null)
            label.text = "Damage: Lethal";

        Image buttonImage = DamageModeToggleButton.GetComponent<Image>();
        if (buttonImage != null)
            buttonImage.color = new Color(0.65f, 0.2f, 0.2f, 1f);
    }

    public void UpdateDamageModeToggle(CharacterController pc)
    {
        if (DamageModeToggleButton == null)
            return;

        if (pc == null)
        {
            ResetDamageModeToggleVisual();
            return;
        }

        // A projectile weapon in the main hand deals only lethal damage: no -4 nonlethal option at range (PHB p.146; CMB-275).
        // A throwable melee weapon keeps the toggle (it may still be swung); its throw ignores the choice and logs a note.
        ItemData mainWeapon = pc.GetEquippedMainWeapon();
        bool rangedLethalOnly = mainWeapon != null && mainWeapon.IsWeapon && mainWeapon.WeaponCat == WeaponCategory.Ranged
            && !mainWeapon.DealsNonlethalDamage;
        bool isNonlethal = !rangedLethalOnly && pc.CurrentAttackDamageMode == AttackDamageMode.Nonlethal;
        DamageModeToggleButton.gameObject.SetActive(true);
        DamageModeToggleButton.interactable = !rangedLethalOnly;

        Text label = DamageModeToggleButton.GetComponentInChildren<Text>();
        if (label != null)
            label.text = rangedLethalOnly ? "Damage: Lethal (ranged)" : isNonlethal ? "Damage: Nonlethal" : "Damage: Lethal";

        Image buttonImage = DamageModeToggleButton.GetComponent<Image>();
        if (buttonImage != null)
            buttonImage.color = isNonlethal
                ? new Color(0.25f, 0.45f, 0.75f, 1f)
                : new Color(0.65f, 0.2f, 0.2f, 1f);
    }

    // ========== FEAT UI ==========

    public void UpdateFeatControls(CharacterController pc)
    {
        if (pc == null || pc.Stats == null) return;

        bool hasPowerAttack = pc.Stats.HasFeat("Power Attack");
        if (PowerAttackPanel != null)
        {
            PowerAttackPanel.SetActive(hasPowerAttack);
            if (hasPowerAttack && PowerAttackSlider != null)
            {
                // At most the base attack bonus, so none at +0 (PHB p.98; CHR-127, combat basics step 2).
                int maxPA = AttackCalculator.MaxPowerAttack(pc.Stats);
                PowerAttackSlider.minValue = 0;
                PowerAttackSlider.maxValue = maxPA;
                PowerAttackSlider.wholeNumbers = true;
                PowerAttackSlider.value = pc.PowerAttackValue;
                UpdatePowerAttackLabel(pc);
            }
        }

        bool hasRapidShot = pc.Stats.HasFeat("Rapid Shot");
        if (RapidShotPanel != null)
        {
            RapidShotPanel.SetActive(hasRapidShot);
            if (hasRapidShot) UpdateRapidShotLabel(pc);
        }
    }

    public void UpdatePowerAttackLabel(CharacterController pc)
    {
        if (PowerAttackLabel == null || pc == null) return;
        int val = pc.PowerAttackValue;
        if (val == 0) { PowerAttackLabel.text = "Power Attack: OFF"; return; }
        // The attack path's own rule (AttackCalculator.PowerAttackDamageBonus, PHB p.98; CMB-088): twice the number in two
        // hands (a one-handed weapon too, with the off hand empty: R6), none with a light weapon.
        ItemData weapon = pc.GetEquippedMainWeapon();
        bool twoHanded = pc.WieldsInTwoHands(weapon);
        int dmgBonus = AttackCalculator.PowerAttackDamageBonus(val, weapon, twoHanded);
        bool light = weapon != null && weapon.IsLightWeapon && dmgBonus == 0;
        string thStr = light ? " (light weapon)" : twoHanded ? " (2H)" : "";
        PowerAttackLabel.text = $"Power Attack: -{val} atk / +{dmgBonus} dmg{thStr}";
    }

    public void UpdateRapidShotLabel(CharacterController pc)
    {
        if (RapidShotLabel == null || pc == null) return;
        if (pc.RapidShotEnabled)
        {
            bool weaponIsRanged = pc.IsEquippedWeaponRanged();
            RapidShotLabel.text = weaponIsRanged
                ? "Rapid Shot: ON (Extra atk, -2 all)"
                : "Rapid Shot: ON (Equip ranged weapon!)";
            if (RapidShotToggle != null)
            {
                var colors = RapidShotToggle.colors;
                colors.normalColor = new Color(0.2f, 0.6f, 0.2f, 1f);
                RapidShotToggle.colors = colors;
            }
        }
        else
        {
            RapidShotLabel.text = "Rapid Shot: OFF";
            if (RapidShotToggle != null)
            {
                var colors = RapidShotToggle.colors;
                colors.normalColor = new Color(0.5f, 0.5f, 0.5f, 1f);
                RapidShotToggle.colors = colors;
            }
        }
    }


    public void ShowSpecialAttackMenu(CharacterController pc, System.Action<SpecialAttackType, bool> onSelect, System.Action onCancel)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowSpecialAttackMenu)); // S3 fallback (grouped AI turns step 10)
        HideSpecialStyleSelectionMenu();
        HideBullRushExtraPushChoice();

        if (_specialAttackPanel == null)
            BuildSpecialAttackPanel();

        if (_specialAttackPanel == null) return;

        bool hasStandardAction = pc != null && pc.Actions.HasStandardAction;
        bool hasFullRoundAction = pc != null && pc.Actions.HasFullRoundAction;
        bool hasGrappleAttackAvailable = pc != null && GameManager.Instance != null && GameManager.Instance.CanUseGrappleAttackOption(pc);
        bool hasBullRushAttackAvailable = pc != null && GameManager.Instance != null && GameManager.Instance.CanUseBullRushAttackOption(pc);
        bool hasTripAttackAvailable = pc != null && GameManager.Instance != null && GameManager.Instance.CanUseTripAttackOption(pc);
        bool hasDisarmAttackAvailable = pc != null && GameManager.Instance != null && GameManager.Instance.CanUseDisarmAttackOption(pc);
        bool hasSunderAttackAvailable = pc != null && GameManager.Instance != null && GameManager.Instance.CanUseSunderAttackOption(pc);
        bool canImprovedFeintMove = pc != null
            && pc.Stats != null
            && pc.Stats.HasFeat("Improved Feint")
            && (pc.Actions.HasMoveAction || pc.Actions.CanConvertStandardToMove);

        GameManager gm = GameManager.Instance;
        string actorName = pc != null && pc.Stats != null ? pc.Stats.CharacterName : "<null>";
        Debug.Log($"[CombatUI][SpecialAttackMenu] SHOW actor={actorName} phase={(gm != null ? gm.CurrentPhase.ToString() : "<no-gm>")} subPhase={(gm != null ? gm.CurrentSubPhase.ToString() : "<no-gm>")} std={hasStandardAction} full={hasFullRoundAction} grappleAvailable={hasGrappleAttackAvailable} bullRushAvailable={hasBullRushAttackAvailable} tripAvailable={hasTripAttackAvailable} disarmAvailable={hasDisarmAttackAvailable} sunderAvailable={hasSunderAttackAvailable} improvedFeintMove={canImprovedFeintMove}");

        _specialAttackPanel.SetActive(true);

        var buttons = _specialAttackPanel.GetComponentsInChildren<Button>(true);
        foreach (var btn in buttons)
        {
            if (btn == null) continue;

            if (btn.name == "Disarm (Off-Hand)")
            {
                bool showOffHandDisarm = pc != null
                    && GameManager.Instance != null
                    && GameManager.Instance.ShouldShowOffHandDisarmButton(pc);
                btn.gameObject.SetActive(showOffHandDisarm);
                if (!showOffHandDisarm)
                {
                    Debug.Log($"[CombatUI][SpecialAttackMenu] button={btn.name} active=false (dual wield disarm not enabled)");
                    continue;
                }
            }
            else if (btn.name == "Sunder (Off-Hand)")
            {
                bool showOffHandSunder = pc != null
                    && GameManager.Instance != null
                    && GameManager.Instance.ShouldShowOffHandSunderButton(pc);
                btn.gameObject.SetActive(showOffHandSunder);
                if (!showOffHandSunder)
                {
                    Debug.Log($"[CombatUI][SpecialAttackMenu] button={btn.name} active=false (dual wield sunder not enabled)");
                    continue;
                }
            }
            else
            {
                // Improved Grab creatures may also grapple normally (CMB-014).
                btn.gameObject.SetActive(true);
            }

            bool enabled = IsSpecialAttackButtonEnabled(btn.name, pc, hasStandardAction, hasFullRoundAction, hasGrappleAttackAvailable, hasBullRushAttackAvailable, hasTripAttackAvailable, hasDisarmAttackAvailable, hasSunderAttackAvailable, canImprovedFeintMove);
            btn.interactable = enabled;
            UpdateSpecialAttackButtonLabel(btn, pc, enabled);
            Debug.Log($"[CombatUI][SpecialAttackMenu] button={btn.name} active={btn.gameObject.activeSelf} interactable={btn.interactable}");
        }

        WireSpecialAttackMenu(onSelect, onCancel);
    }

    private bool IsSpecialAttackButtonEnabled(string buttonName, CharacterController pc, bool hasStandardAction, bool hasFullRoundAction, bool hasGrappleAttackAvailable, bool hasBullRushAttackAvailable, bool hasTripAttackAvailable, bool hasDisarmAttackAvailable, bool hasSunderAttackAvailable, bool canImprovedFeintMove)
    {
        if (buttonName == "Cancel")
            return true;

        if (pc != null && pc.HasCondition(CombatConditionType.Turned))
            return false;

        bool enabled;
        // The maneuvers read the one cost table (ManeuverActionCost.For through GameManager.CanAffordManeuverForUi, batch 12
        // step 19, CMB-102), as the menu's selection does.
        SpecialAttackType? maneuver = ManeuverForButton(buttonName, out bool offHand);
        if (maneuver.HasValue)
        {
            enabled = GameManager.Instance != null && GameManager.Instance.CanAffordManeuverForUi(pc, maneuver.Value, offHand);
        }
        else switch (buttonName)
        {
            case "Aid Another":
                enabled = GameManager.Instance != null && GameManager.Instance.CanUseAidAnother(pc, out _);
                break;
            case "Overrun":
                enabled = GameManager.Instance != null && GameManager.Instance.CanUseOverrun(pc, out _);
                break;
            default:
                enabled = hasStandardAction;
                break;
        }

        if (pc != null)
        {
            if (buttonName == "Disarm")
                enabled &= pc.HasMeleeWeaponEquipped();
            else if (buttonName == "Disarm (Off-Hand)")
                enabled &= pc.HasOffHandWeaponEquipped();
            else if (buttonName == "Sunder")
                enabled &= pc.HasMeleeWeaponEquipped();
            else if (buttonName == "Sunder (Off-Hand)")
                enabled &= pc.HasOffHandWeaponEquipped();
            // Bull rush needs no weapon (PHB p.154); trip keeps the melee gate.
            if (buttonName == "Trip")
                enabled &= pc.HasMeleeWeaponEquipped();
        }

        return enabled;
    }

    /// <summary>The maneuver a Special Attack menu button starts (and whether it is the off-hand one), or null for the others.</summary>
    private static SpecialAttackType? ManeuverForButton(string buttonName, out bool offHand)
    {
        offHand = buttonName == "Disarm (Off-Hand)" || buttonName == "Sunder (Off-Hand)";
        switch (buttonName)
        {
            case "Grapple": return SpecialAttackType.Grapple;
            case "Bull Rush (Standard)": return SpecialAttackType.BullRushAttack;
            case "Bull Rush (Charge)": return SpecialAttackType.BullRushCharge;
            case "Disarm":
            case "Disarm (Off-Hand)": return SpecialAttackType.Disarm;
            case "Sunder":
            case "Sunder (Off-Hand)": return SpecialAttackType.Sunder;
            case "Feint": return SpecialAttackType.Feint;
            case "Coup de Grace": return SpecialAttackType.CoupDeGrace;
            case "Trip": return SpecialAttackType.Trip;
            default: return null;
        }
    }

    private void UpdateSpecialAttackButtonLabel(Button button, CharacterController pc, bool isEnabled)
    {
        if (button == null)
            return;

        Text label = button.GetComponentInChildren<Text>(true);
        if (label == null)
            return;

        switch (button.name)
        {
            case "Grapple":
                if (pc != null && isEnabled && GameManager.Instance != null)
                {
                    int remaining = GameManager.Instance.GetRemainingGrappleAttackActions(pc);
                    int currentBab = GameManager.Instance.GetCurrentGrappleAttackBonus(pc);
                    label.text = $"Grapple (BAB {CharacterStats.FormatMod(currentBab)}, {remaining} left)";
                }
                else
                {
                    label.text = "Grapple (No attacks)";
                }
                break;

            // Bull rush is a standard action for every creature (PHB p.154, CMB-102).
            case "Bull Rush (Standard)":
                label.text = isEnabled
                    ? "Bull Rush (standard action)"
                    : "Bull Rush (no standard action)";
                break;

            case "Trip":
                if (pc != null && isEnabled && GameManager.Instance != null)
                {
                    int remaining = GameManager.Instance.GetRemainingTripAttackActions(pc);
                    int currentBab = GameManager.Instance.GetCurrentTripAttackBonus(pc);
                    label.text = $"Trip (BAB {CharacterStats.FormatMod(currentBab)}, {remaining} left)";
                }
                else
                {
                    label.text = "Trip (No attacks)";
                }
                break;

            case "Bull Rush (Charge)":
                label.text = isEnabled
                    ? "Bull Rush (Charge) (+2 bonus)"
                    : "Bull Rush (Charge) (Not available)";
                break;

            case "Disarm":
                if (pc != null && isEnabled && GameManager.Instance != null)
                {
                    int remaining = GameManager.Instance.GetRemainingMainHandDisarmAttackActions(pc);
                    int currentBab = GameManager.Instance.GetCurrentMainHandDisarmAttackBonus(pc);
                    label.text = $"Disarm (BAB {CharacterStats.FormatMod(currentBab)}, {remaining} left)";
                }
                else
                {
                    label.text = "Disarm (No main-hand attacks)";
                }
                break;

            case "Disarm (Off-Hand)":
                if (pc != null && isEnabled && GameManager.Instance != null)
                {
                    int remaining = GameManager.Instance.GetRemainingOffHandDisarmAttackActions(pc);
                    int currentBab = GameManager.Instance.GetCurrentOffHandDisarmAttackBonus(pc);
                    label.text = $"Disarm (Off-Hand) (BAB {CharacterStats.FormatMod(currentBab)}, {remaining} left)";
                }
                else
                {
                    label.text = "Disarm (Off-Hand) (No attacks)";
                }
                break;

            case "Sunder":
                if (pc != null && isEnabled && GameManager.Instance != null)
                {
                    int remaining = GameManager.Instance.GetRemainingMainHandSunderAttackActions(pc);
                    int currentBab = GameManager.Instance.GetCurrentMainHandSunderAttackBonus(pc);
                    label.text = $"Sunder (BAB {CharacterStats.FormatMod(currentBab)}, {remaining} left)";
                }
                else
                {
                    label.text = "Sunder (No main-hand attacks)";
                }
                break;

            case "Sunder (Off-Hand)":
                if (pc != null && isEnabled && GameManager.Instance != null)
                {
                    int remaining = GameManager.Instance.GetRemainingOffHandSunderAttackActions(pc);
                    int currentBab = GameManager.Instance.GetCurrentOffHandSunderAttackBonus(pc);
                    label.text = $"Sunder (Off-Hand) (BAB {CharacterStats.FormatMod(currentBab)}, {remaining} left)";
                }
                else
                {
                    label.text = "Sunder (Off-Hand) (No attacks)";
                }
                break;

            case "Coup de Grace":
                if (pc != null && GameManager.Instance != null)
                {
                    int helplessCount = GameManager.Instance.CoupDeGracePicks(pc).Count;
                    bool canUseCdg = GameManager.Instance.OffersCoupDeGrace(pc);
                    label.text = canUseCdg
                        ? $"Coup de Grace ({helplessCount} target{(helplessCount == 1 ? string.Empty : "s")})"
                        : "Coup de Grace (Needs full-round + helpless adjacent target)";
                }
                else
                {
                    label.text = "Coup de Grace";
                }
                break;

            case "Aid Another":
                string aidReason = "Unavailable";
                bool canAidAnother = pc != null && GameManager.Instance != null && GameManager.Instance.CanUseAidAnother(pc, out aidReason);
                label.text = canAidAnother ? "Aid Another (Standard)" : $"Aid Another ({aidReason})";
                break;

            case "Overrun":
                string overrunReason = "Unavailable";
                bool canOverrun = pc != null && GameManager.Instance != null && GameManager.Instance.CanUseOverrun(pc, out overrunReason);
                label.text = canOverrun ? "Overrun (Move+Standard)" : $"Overrun ({overrunReason})";
                break;
        }
    }

    public void HideSpecialAttackMenu()
    {
        if (_specialAttackPanel != null)
            _specialAttackPanel.SetActive(false);
    }

    public void ShowSpecialStyleSelectionMenu(
        string menuName,
        List<string> optionLabels,
        List<bool> optionEnabledStates,
        System.Action<int> onSelect,
        System.Action onCancel,
        bool showWhileActionPanelHidden = false)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowSpecialStyleSelectionMenu)); // S3 fallback (grouped AI turns step 10)
        string optionSummary = optionLabels == null ? "<null>" : string.Join(", ", optionLabels);
        LogSpecialStyleMenuLifecycle(
            "SHOW_MENU_CALLED",
            $"name={menuName}, options=[{optionSummary}], frame={Time.frameCount}");

        HideSpecialStyleSelectionMenu();

        if (ActionPanel == null)
        {
            onCancel?.Invoke();
            return;
        }

        if (optionLabels == null)
            optionLabels = new List<string>();

        if (optionEnabledStates == null || optionEnabledStates.Count != optionLabels.Count)
        {
            optionEnabledStates = new List<bool>(optionLabels.Count);
            for (int i = 0; i < optionLabels.Count; i++)
                optionEnabledStates.Add(true);
        }

        // A prompt raised in the middle of an action (the Haste chooser of a full attack or a pounce, CMB-124) finds
        // the action buttons hidden. With showWhileActionPanelHidden the menu is hosted in a copy of the action
        // window's rectangle instead, so it is visible without showing (and enabling) the action buttons.
        Transform menuParent = ActionPanel.transform;
        if (showWhileActionPanelHidden && !ActionPanel.activeInHierarchy && ActionPanel.transform.parent != null)
        {
            _specialStyleSelectionHost = new GameObject("SpecialStyleSelectionHost");
            RectTransform hostRt = _specialStyleSelectionHost.AddComponent<RectTransform>();
            _specialStyleSelectionHost.transform.SetParent(ActionPanel.transform.parent, false);
            RectTransform panelRt = ActionPanel.GetComponent<RectTransform>();
            if (panelRt != null)
            {
                hostRt.anchorMin = panelRt.anchorMin;
                hostRt.anchorMax = panelRt.anchorMax;
                hostRt.pivot = panelRt.pivot;
                hostRt.anchoredPosition = panelRt.anchoredPosition;
                hostRt.sizeDelta = panelRt.sizeDelta;
            }
            _specialStyleSelectionHost.transform.SetAsLastSibling();
            menuParent = _specialStyleSelectionHost.transform;
        }

        _specialStyleSelectionPanel = new GameObject(string.IsNullOrEmpty(menuName) ? "SpecialStyleSelectionPanel" : menuName);
        _specialStyleSelectionPanel.transform.SetParent(menuParent, false);

        RectTransform rt = _specialStyleSelectionPanel.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.02f, 0.35f);
        rt.anchorMax = new Vector2(0.52f, 0.98f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image bg = _specialStyleSelectionPanel.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.08f, 0.1f, 0.95f);

        VerticalLayoutGroup layout = _specialStyleSelectionPanel.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 4f;
        layout.padding = new RectOffset(8, 8, 8, 8);
        layout.childControlHeight = true;
        layout.childControlWidth = true;

        _specialStyleSelectionPanel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        for (int i = 0; i < optionLabels.Count; i++)
        {
            int optionIndex = i;
            bool isEnabled = optionEnabledStates[i];
            Button optionButton = CreateSpecialStyleSelectionButton(
                parent: _specialStyleSelectionPanel.transform,
                name: $"Option_{i}",
                label: optionLabels[i],
                backgroundColor: new Color(0.22f, 0.22f, 0.28f, 1f),
                isInteractable: isEnabled);

            if (!isEnabled)
            {
                Text labelText = optionButton != null ? optionButton.GetComponentInChildren<Text>() : null;
                if (labelText != null)
                    labelText.color = new Color(0.74f, 0.74f, 0.74f, 1f);
            }

            if (optionButton != null)
            {
                optionButton.onClick.AddListener(() =>
                {
                    LogSpecialStyleMenuLifecycle("OPTION_CLICKED", $"index={optionIndex}, label={optionLabels[optionIndex]}, frame={Time.frameCount}");
                    HideSpecialStyleSelectionMenu();
                    onSelect?.Invoke(optionIndex);
                });
            }
        }

        Button cancelButton = CreateSpecialStyleSelectionButton(
            parent: _specialStyleSelectionPanel.transform,
            name: "Cancel",
            label: "Cancel",
            backgroundColor: new Color(0.35f, 0.16f, 0.16f, 1f),
            isInteractable: true);

        if (cancelButton != null)
        {
            cancelButton.onClick.AddListener(() =>
            {
                LogSpecialStyleMenuLifecycle("CANCEL_CLICKED", $"frame={Time.frameCount}");
                HideSpecialStyleSelectionMenu();
                onCancel?.Invoke();
            });
        }

        _specialStyleSelectionPanel.SetActive(true);
        _specialStyleMenuWasActiveLastFrame = true;
        LogSpecialStyleMenuLifecycle("MENU_PANEL_ACTIVATED", $"name={_specialStyleSelectionPanel.name}, frame={Time.frameCount}");
    }

    public void HideSpecialStyleSelectionMenu()
    {
        if (_specialStyleSelectionPanel != null)
        {
            LogSpecialStyleMenuLifecycle("HIDE_MENU_CALLED", $"name={_specialStyleSelectionPanel.name}, active={_specialStyleSelectionPanel.activeSelf}, frame={Time.frameCount}");
            Destroy(_specialStyleSelectionPanel);
            _specialStyleSelectionPanel = null;
            if (_specialStyleSelectionHost != null)
            {
                Destroy(_specialStyleSelectionHost);
                _specialStyleSelectionHost = null;
            }
            _specialStyleMenuWasActiveLastFrame = false;
            LogSpecialStyleMenuLifecycle("MENU_PANEL_DEACTIVATED", $"frame={Time.frameCount}");
        }
        else
        {
            LogSpecialStyleMenuLifecycle("HIDE_MENU_CALLED_WITH_NULL_PANEL", $"frame={Time.frameCount}");
        }
    }

    private GameObject _bullRushExtraPushPanel;
    private int _bullRushPushMaxFollowSquares;
    private System.Action<int> _bullRushExtraPushOnSelect;
    private System.Action _bullRushExtraPushOnCancel;

    private void LogBullRushExtraPushLifecycle(string eventName, string details = null)
    {
        string suffix = string.IsNullOrEmpty(details) ? string.Empty : $" | {details}";
        Debug.Log($"[CombatUI][BullRushExtraPush] {eventName}{suffix}");
    }

    /// <summary>
    /// The single bull rush push decision for a controllable attacker (PHB p.154, CMB-098):
    /// "Push 5 ft, stay" (onSelect(0)) or "N x 5 ft and follow" for N = 1..<paramref name="maxFollowSquares"/>
    /// (onSelect(N): the attacker moves with the defender and pushes it N squares). Keys 0-9 pick an
    /// option; Esc and the Cancel button push 5 ft and stay. GameManager.ResolveBullRushPushAndFollow
    /// resolves the choice; non-controllable attackers make it through AIService.ChooseBullRushPush.
    /// </summary>
    public void ShowBullRushExtraPushChoice(
        CharacterController attacker,
        CharacterController target,
        int maxFollowSquares,
        System.Action<int> onSelect,
        System.Action onCancel = null)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowBullRushExtraPushChoice)); // S3 fallback (grouped AI turns step 10)
        string attackerName = attacker != null && attacker.Stats != null ? attacker.Stats.CharacterName : "<null-attacker>";
        string targetName = target != null && target.Stats != null ? target.Stats.CharacterName : "<null-target>";

        int maxFollow = Mathf.Max(1, maxFollowSquares);
        LogBullRushExtraPushLifecycle("SHOW_CALLED", $"attacker={attackerName}, target={targetName}, requestedMaxFollow={maxFollowSquares}, clampedMaxFollow={maxFollow}, frame={Time.frameCount}");

        HideSpecialStyleSelectionMenu();
        HideBullRushExtraPushChoice();

        _bullRushPushMaxFollowSquares = maxFollow;
        _bullRushExtraPushOnSelect = onSelect;
        _bullRushExtraPushOnCancel = onCancel;

        if (ActionPanel == null)
        {
            LogBullRushExtraPushLifecycle("ACTION_PANEL_NULL", $"fallbackSelect=stay, frame={Time.frameCount}");
            System.Action<int> fallback = _bullRushExtraPushOnSelect;
            HideBullRushExtraPushChoice();
            fallback?.Invoke(0);
            return;
        }

        if (!ActionPanel.activeSelf)
        {
            LogBullRushExtraPushLifecycle("ACTION_PANEL_INACTIVE", $"Reactivating ActionPanel before creating prompt, frame={Time.frameCount}");
            ActionPanel.SetActive(true);
        }

        LogBullRushExtraPushLifecycle("PANEL_CREATE_BEGIN", $"parent={ActionPanel.name}, parentActiveSelf={ActionPanel.activeSelf}, parentActiveInHierarchy={ActionPanel.activeInHierarchy}, frame={Time.frameCount}");

        _bullRushExtraPushPanel = new GameObject("BullRushExtraPushChoicePanel");
        _bullRushExtraPushPanel.transform.SetParent(ActionPanel.transform, false);
        _bullRushExtraPushPanel.transform.SetAsLastSibling();

        RectTransform rt = _bullRushExtraPushPanel.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.02f, 0.35f);
        rt.anchorMax = new Vector2(0.58f, 0.98f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image bg = _bullRushExtraPushPanel.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.08f, 0.1f, 0.95f);

        VerticalLayoutGroup rootLayout = _bullRushExtraPushPanel.AddComponent<VerticalLayoutGroup>();
        rootLayout.spacing = 6f;
        rootLayout.padding = new RectOffset(10, 10, 10, 10);
        rootLayout.childControlHeight = true;
        rootLayout.childControlWidth = true;
        rootLayout.childForceExpandHeight = false;
        rootLayout.childForceExpandWidth = true;

        _bullRushExtraPushPanel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        CreateBullRushExtraPushText(
            _bullRushExtraPushPanel.transform,
            "Header",
            $"Bull rush: push {targetName} 5 ft and stay, or move with it?",
            14,
            FontStyle.Bold,
            TextAnchor.MiddleLeft,
            Color.white);

        CreateBullRushExtraPushText(
            _bullRushExtraPushPanel.transform,
            "Info",
            $"Moving with the target pushes it up to {maxFollow * 5} ft; you follow into the squares it leaves. Both of you provoke attacks of opportunity (not from each other).",
            12,
            FontStyle.Normal,
            TextAnchor.MiddleLeft,
            new Color(0.85f, 0.85f, 0.9f, 1f));

        GameObject buttonContainer = new GameObject("ButtonContainer");
        buttonContainer.transform.SetParent(_bullRushExtraPushPanel.transform, false);
        var grid = buttonContainer.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(150f, 34f);
        grid.spacing = new Vector2(6f, 6f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        var buttonContainerLE = buttonContainer.AddComponent<LayoutElement>();
        int rows = (maxFollow + 2) / 2;
        buttonContainerLE.minHeight = rows * 34f + (rows - 1) * 6f;

        int createdOptionButtonCount = 0;
        for (int option = 0; option <= maxFollow; option++)
        {
            int optionCopy = option;
            string keyHint = optionCopy <= 9 ? $"[{optionCopy}] " : string.Empty;
            string label = optionCopy == 0
                ? $"{keyHint}Push 5 ft, stay"
                : $"{keyHint}{optionCopy * 5} ft and follow";

            Button optionButton = CreateSpecialStyleSelectionButton(
                parent: buttonContainer.transform,
                name: optionCopy == 0 ? "Stay" : $"Follow_{optionCopy}",
                label: label,
                backgroundColor: optionCopy == 0 ? new Color(0.3f, 0.3f, 0.34f, 1f) : new Color(0.45f, 0.33f, 0.12f, 1f),
                isInteractable: true);

            if (optionButton != null)
            {
                createdOptionButtonCount++;
                Text labelText = optionButton.GetComponentInChildren<Text>();
                if (labelText != null)
                {
                    labelText.fontSize = 14;
                    labelText.fontStyle = FontStyle.Bold;
                    labelText.color = Color.white;
                }

                optionButton.onClick.AddListener(() => OnBullRushExtraPushSelected(optionCopy));
            }
        }

        Button cancelButton = CreateSpecialStyleSelectionButton(
            parent: _bullRushExtraPushPanel.transform,
            name: "Cancel",
            label: "Cancel (push 5 ft, stay)",
            backgroundColor: new Color(0.35f, 0.16f, 0.16f, 1f),
            isInteractable: true);

        if (cancelButton != null)
            cancelButton.onClick.AddListener(CancelBullRushExtraPushChoice);

        _bullRushExtraPushPanel.SetActive(true);
        LogBullRushExtraPushLifecycle(
            "PANEL_ACTIVATED",
            $"buttons={createdOptionButtonCount}, panelActiveSelf={_bullRushExtraPushPanel.activeSelf}, panelActiveInHierarchy={_bullRushExtraPushPanel.activeInHierarchy}, anchoredMin={rt.anchorMin}, anchoredMax={rt.anchorMax}, frame={Time.frameCount}");
    }

    public void HideBullRushExtraPushChoice()
    {
        if (_bullRushExtraPushPanel != null)
        {
            LogBullRushExtraPushLifecycle("HIDE_PANEL", $"panelName={_bullRushExtraPushPanel.name}, activeSelf={_bullRushExtraPushPanel.activeSelf}, frame={Time.frameCount}");
            Destroy(_bullRushExtraPushPanel);
        }
        else
        {
            LogBullRushExtraPushLifecycle("HIDE_PANEL_NOOP", $"panelAlreadyNull=true, frame={Time.frameCount}");
        }

        _bullRushExtraPushPanel = null;
        _bullRushPushMaxFollowSquares = 0;
        _bullRushExtraPushOnSelect = null;
        _bullRushExtraPushOnCancel = null;
    }

    /// <summary>0 = push 5 ft and stay; N = move with the defender and push N squares.</summary>
    private void OnBullRushExtraPushSelected(int followSquares)
    {
        int choice = Mathf.Clamp(followSquares, 0, _bullRushPushMaxFollowSquares);
        LogBullRushExtraPushLifecycle("OPTION_SELECTED", $"requested={followSquares}, clamped={choice}, maxFollow={_bullRushPushMaxFollowSquares}, frame={Time.frameCount}");
        System.Action<int> callback = _bullRushExtraPushOnSelect;
        HideBullRushExtraPushChoice();
        callback?.Invoke(choice);
    }

    /// <summary>Esc or the Cancel button: push 5 ft and stay.</summary>
    private void CancelBullRushExtraPushChoice()
    {
        LogBullRushExtraPushLifecycle("CANCEL", $"hasCustomCancel={_bullRushExtraPushOnCancel != null}, frame={Time.frameCount}");
        if (_bullRushExtraPushOnCancel != null)
        {
            System.Action cancelCallback = _bullRushExtraPushOnCancel;
            HideBullRushExtraPushChoice();
            cancelCallback.Invoke();
        }
        else
        {
            OnBullRushExtraPushSelected(0);
        }
    }

    private Text CreateBullRushExtraPushText(
        Transform parent,
        string name,
        string text,
        int fontSize,
        FontStyle style,
        TextAnchor alignment,
        Color color)
    {
        GameObject textGo = new GameObject(name);
        textGo.transform.SetParent(parent, false);

        Text txt = textGo.AddComponent<Text>();
        txt.text = text;
        txt.alignment = alignment;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.color = color;
        txt.supportRichText = true;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (txt.font == null) txt.font = Font.CreateDynamicFontFromOSFont("Arial", fontSize);

        LayoutElement le = textGo.AddComponent<LayoutElement>();
        le.minHeight = Mathf.Max(24f, fontSize + 8f);

        return txt;
    }

    public bool IsSpecialStyleSelectionMenuOpen()
    {
        return _specialStyleSelectionPanel != null && _specialStyleSelectionPanel.activeSelf;
    }
    private Button CreateSpecialStyleSelectionButton(Transform parent, string name, string label, Color backgroundColor, bool isInteractable)
    {
        if (parent == null)
            return null;

        Button button = UIFactory.CreateButton(
            parent,
            label,
            null,
            new Vector2(0f, 24f),
            backgroundColor,
            name,
            UIFactory.GetDefaultFont(),
            12,
            Color.white);

        UIFactory.ApplyEnhancedCombatButtonStyle(button, backgroundColor);
        button.interactable = isInteractable;

        LayoutElement le = button.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 24;

        return button;
    }

    private void BuildSpecialAttackPanel()
    {
        if (ActionPanel == null) return;

        _specialAttackPanel = new GameObject("SpecialAttackPanel");
        _specialAttackPanel.transform.SetParent(ActionPanel.transform, false);

        var rt = _specialAttackPanel.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.02f, 0.35f);
        rt.anchorMax = new Vector2(0.52f, 0.98f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var bg = _specialAttackPanel.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.08f, 0.1f, 0.95f);

        var layout = _specialAttackPanel.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 4f;
        layout.padding = new RectOffset(8, 8, 8, 8);
        layout.childControlHeight = true;
        layout.childControlWidth = true;

        _specialAttackPanel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        CreateSpecialButton("Trip", "Trip");
        CreateSpecialButton("Disarm", "Disarm");
        CreateSpecialButton("Disarm (Off-Hand)", "Disarm (Off-Hand)");
        CreateSpecialButton("Grapple", "Grapple");
        CreateSpecialButton("Sunder", "Sunder");
        CreateSpecialButton("Sunder (Off-Hand)", "Sunder (Off-Hand)");
        CreateSpecialButton("Bull Rush (Standard)", "Bull Rush (standard action)");
        CreateSpecialButton("Bull Rush (Charge)", "Bull Rush (Charge)");
        CreateSpecialButton("Overrun", "Overrun");
        CreateSpecialButton("Feint", "Feint");
        CreateSpecialButton("Coup de Grace", "Coup de Grace");
        CreateSpecialButton("Aid Another", "Aid Another");
        CreateSpecialCancelButton();

        _specialAttackPanel.SetActive(false);
    }

#if UNITY_EDITOR
    /// <summary>Editor-only, read-only (scenario harness): whether the touch-spell prompt (Cast Now / Discharge Later) is open.</summary>
    internal bool Harness_IsTouchSpellPromptOpen() => _touchSpellPromptPanel != null;

    /// <summary>
    /// Editor-only, read-only (scenario harness): the open touch-spell prompt's button whose object name or label is
    /// <paramref name="nameOrLabel"/> ("CastNow" or "Cast Now", "DischargeLater", "Cancel"), or null.
    /// </summary>
    internal Button Harness_FindTouchSpellPromptButton(string nameOrLabel)
    {
        if (_touchSpellPromptPanel == null || string.IsNullOrEmpty(nameOrLabel))
            return null;
        foreach (Button b in _touchSpellPromptPanel.GetComponentsInChildren<Button>(true))
        {
            if (b == null)
                continue;
            Text label = b.GetComponentInChildren<Text>(true);
            if (b.name == nameOrLabel || (label != null && label.text == nameOrLabel))
                return b;
        }
        return null;
    }

    /// <summary>Editor-only, read-only (scenario harness): whether the Special Attack menu panel is shown.</summary>
    internal bool Harness_IsSpecialAttackMenuOpen()
        => _specialAttackPanel != null && _specialAttackPanel.activeInHierarchy;

    /// <summary>Editor-only, read-only (scenario harness): the Special Attack menu button named <paramref name="buttonName"/>, or null.</summary>
    internal Button Harness_FindSpecialAttackButton(string buttonName)
    {
        if (_specialAttackPanel == null)
            return null;
        foreach (Button b in _specialAttackPanel.GetComponentsInChildren<Button>(true))
            if (b != null && b.name == buttonName)
                return b;
        return null;
    }

    /// <summary>
    /// Editor-only, read-only (scenario harness): the open selection submenu's name (ShowSpecialStyleSelectionMenu's
    /// menuName), or null when none is open.
    /// </summary>
    internal string Harness_OpenSpecialStyleMenuName()
        => _specialStyleSelectionPanel != null && _specialStyleSelectionPanel.activeInHierarchy ? _specialStyleSelectionPanel.name : null;

    /// <summary>
    /// Editor-only, read-only (scenario harness): the first option button of the open selection submenu whose label
    /// starts with <paramref name="labelPrefix"/> (ordinal, case-insensitive), or null. The Cancel button is never returned.
    /// </summary>
    internal Button Harness_FindSpecialStyleOption(string labelPrefix)
    {
        if (_specialStyleSelectionPanel == null || string.IsNullOrEmpty(labelPrefix))
            return null;
        foreach (Button b in _specialStyleSelectionPanel.GetComponentsInChildren<Button>(true))
        {
            if (b == null || b.name == "Cancel")
                continue;
            Text t = b.GetComponentInChildren<Text>(true);
            if (t != null && t.text != null && t.text.StartsWith(labelPrefix, System.StringComparison.OrdinalIgnoreCase))
                return b;
        }
        return null;
    }

    /// <summary>Editor-only, read-only (scenario harness): the open selection submenu's Cancel button, or null.</summary>
    internal Button Harness_FindSpecialStyleCancel()
    {
        if (_specialStyleSelectionPanel == null)
            return null;
        foreach (Button b in _specialStyleSelectionPanel.GetComponentsInChildren<Button>(true))
            if (b != null && b.name == "Cancel")
                return b;
        return null;
    }

    /// <summary>
    /// Editor-only, read-only (scenario harness): the open selection list's option button (ShowPickUpItemSelection, used
    /// by the Wild Shape form list) whose label starts with <paramref name="labelPrefix"/>, or null.
    /// </summary>
    internal Button Harness_FindSelectionOption(string labelPrefix)
    {
        if (string.IsNullOrEmpty(labelPrefix))
            return null;
        if (_pickUpItemSelectionPanel == null)
            return Harness_FindSummonCreatureOption(labelPrefix);
        foreach (Button b in _pickUpItemSelectionPanel.GetComponentsInChildren<Button>(true))
        {
            if (b == null || !b.name.StartsWith("PickUpOption_", System.StringComparison.Ordinal))
                continue;
            Text label = b.GetComponentInChildren<Text>(true);
            if (label != null && label.text.StartsWith(labelPrefix, System.StringComparison.Ordinal))
                return b;
        }
        return null;
    }

    /// <summary>Editor-only, read-only (scenario harness): the open selection list's first option button, or null.</summary>
    internal Button Harness_FindFirstSelectionOption()
    {
        if (_pickUpItemSelectionPanel == null)
            return Harness_FindSummonCreatureOption(null);
        foreach (Button b in _pickUpItemSelectionPanel.GetComponentsInChildren<Button>(true))
            if (b != null && b.name.StartsWith("PickUpOption_", System.StringComparison.Ordinal))
                return b;
        return null;
    }

    /// <summary>
    /// Editor-only, read-only (scenario harness): the open Summon Monster creature list's option button (ShowSummonCreatureSelection,
    /// at the list level it shows) whose label starts with <paramref name="labelPrefix"/>, or its first option for null; null
    /// when the list is not open. The selection-list finders fall back to it when no ShowPickUpItemSelection list is open.
    /// </summary>
    internal Button Harness_FindSummonCreatureOption(string labelPrefix)
    {
        if (_summonSelectionPanel == null)
            return null;
        foreach (Button b in _summonSelectionPanel.GetComponentsInChildren<Button>(true))
        {
            if (b == null || !b.name.StartsWith("Option_", System.StringComparison.Ordinal))
                continue;
            if (labelPrefix == null)
                return b;
            Text label = b.GetComponentInChildren<Text>(true);
            if (label != null && label.text.StartsWith(labelPrefix, System.StringComparison.Ordinal))
                return b;
        }
        return null;
    }
#endif

    private void WireSpecialAttackMenu(System.Action<SpecialAttackType, bool> onSelect, System.Action onCancel)
    {
        if (_specialAttackPanel == null) return;

        foreach (var btn in _specialAttackPanel.GetComponentsInChildren<Button>(true))
        {
            if (btn == null) continue;

            btn.onClick.RemoveAllListeners();
            switch (btn.name)
            {
                case "Trip": btn.onClick.AddListener(() => { Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Trip"); onSelect?.Invoke(SpecialAttackType.Trip, false); }); break;
                case "Disarm": btn.onClick.AddListener(() => { Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Disarm"); onSelect?.Invoke(SpecialAttackType.Disarm, false); }); break;
                case "Disarm (Off-Hand)": btn.onClick.AddListener(() => { Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Disarm (Off-Hand)"); onSelect?.Invoke(SpecialAttackType.Disarm, true); }); break;
                case "Grapple": btn.onClick.AddListener(() => { Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Grapple"); onSelect?.Invoke(SpecialAttackType.Grapple, false); }); break;
                case "Sunder": btn.onClick.AddListener(() => { Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Sunder"); onSelect?.Invoke(SpecialAttackType.Sunder, false); }); break;
                case "Sunder (Off-Hand)": btn.onClick.AddListener(() => { Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Sunder (Off-Hand)"); onSelect?.Invoke(SpecialAttackType.Sunder, true); }); break;
                case "Bull Rush (Standard)": btn.onClick.AddListener(() => { Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Bull Rush (Standard)"); onSelect?.Invoke(SpecialAttackType.BullRushAttack, false); }); break;
                case "Bull Rush (Charge)": btn.onClick.AddListener(() => { Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Bull Rush (Charge)"); onSelect?.Invoke(SpecialAttackType.BullRushCharge, false); }); break;
                case "Overrun": btn.onClick.AddListener(() => { Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Overrun"); onSelect?.Invoke(SpecialAttackType.Overrun, false); }); break;
                case "Feint": btn.onClick.AddListener(() => { Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Feint"); onSelect?.Invoke(SpecialAttackType.Feint, false); }); break;
                case "Coup de Grace": btn.onClick.AddListener(() => { Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Coup de Grace"); onSelect?.Invoke(SpecialAttackType.CoupDeGrace, false); }); break;
                case "Aid Another": btn.onClick.AddListener(() => { Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Aid Another"); onSelect?.Invoke(SpecialAttackType.AidAnother, false); }); break;
                case "Cancel":
                    btn.onClick.AddListener(() =>
                    {
                        Debug.Log("[CombatUI][SpecialAttackMenu] CLICK Cancel");
                        HideSpecialAttackMenu();
                        onCancel?.Invoke();
                    });
                    break;
            }
        }
    }

    private void CreateSpecialButton(string name, string label)
    {
        Color baseColor = new Color(0.22f, 0.22f, 0.28f, 1f);
        Button button = UIFactory.CreateButton(
            _specialAttackPanel.transform,
            label,
            null,
            new Vector2(0f, 24f),
            baseColor,
            name,
            UIFactory.GetDefaultFont(),
            12,
            Color.white);

        UIFactory.ApplyEnhancedCombatButtonStyle(button, baseColor);

        LayoutElement le = button.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 24;
    }

    private void CreateSpecialCancelButton()
    {
        Color baseColor = new Color(0.35f, 0.16f, 0.16f, 1f);
        Button button = UIFactory.CreateButton(
            _specialAttackPanel.transform,
            "Cancel",
            null,
            new Vector2(0f, 24f),
            baseColor,
            "Cancel",
            UIFactory.GetDefaultFont(),
            12,
            Color.white);

        UIFactory.ApplyEnhancedCombatButtonStyle(button, baseColor);

        LayoutElement le = button.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 24;
    }

    /// <summary>
    /// Highlight which PC is currently active (1-4). Pass 0 to clear all.
    /// </summary>
    public void SetActivePC(int pcNumber)
    {
        SetActivePC(pcNumber, null);
    }

    /// <summary>
    /// Highlight which PC is currently active (1-4; 0 clears all), with the creature it is (the creature overload,
    /// grouped AI turns step 8): a recorded highlight is resolved against the creature, so a later change of the party
    /// list cannot shift it. Passthrough applies the index at once.
    /// </summary>
    public void SetActivePC(int pcNumber, CharacterController creature)
    {
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.ActivePC, Ui = this, Index = pcNumber, Creature = creature });
            return;
        }
        ApplyActivePC(pcNumber, creature);
    }

    internal void ApplyActivePC(int pcNumber, CharacterController creature)
    {
        EnsureCharacterInfoPanel();
        _characterInfoPanel?.SetActivePC(pcNumber);
        if (PresentationTrace.Recording)
            PresentationTrace.State("active-pc", pcNumber + (creature != null && creature.Stats != null ? " " + creature.Stats.CharacterName : ""));
    }

    /// <summary>
    /// Highlight which NPC is currently active (0-based index). Pass -1 to clear all.
    /// </summary>
    public void SetActiveNPC(int npcIndex)
    {
        SetActiveNPC(npcIndex, null);
    }

    /// <summary>
    /// Highlight which NPC is currently active (0-based index; -1 clears all), with the creature it is (the creature
    /// overload, grouped AI turns step 8): a recorded highlight is resolved against the creature, so an NPCs.RemoveAt
    /// before its playback cannot shift it. Passthrough applies the index at once.
    /// </summary>
    public void SetActiveNPC(int npcIndex, CharacterController creature)
    {
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.ActiveNPC, Ui = this, Index = npcIndex, Creature = creature });
            return;
        }
        ApplyActiveNPC(npcIndex, creature);
    }

    internal void ApplyActiveNPC(int npcIndex, CharacterController creature)
    {
        EnsureCharacterInfoPanel();
        _characterInfoPanel?.SetActiveNPC(npcIndex);
        if (PresentationTrace.Recording)
            PresentationTrace.State("active-npc", npcIndex + (creature != null && creature.Stats != null ? " " + creature.Stats.CharacterName : ""));
    }

    /// <summary>
    /// Set a PC panel's icon sprite.
    /// </summary>
    public void SetPCIcon(int pcNumber, Sprite icon)
    {
        EnsureCharacterInfoPanel();
        _characterInfoPanel?.SetPCIcon(pcNumber, icon);
    }

    /// <summary>
    /// Set an NPC panel's icon sprite.
    /// </summary>
    public void SetNPCIcon(int npcIndex, Sprite icon)
    {
        EnsureCharacterInfoPanel();
        _characterInfoPanel?.SetNPCIcon(npcIndex, icon);
    }

    // ========================================================================
    // UNIFIED AOO CONFIRMATION DIALOG
    // ========================================================================

    private GameObject _aooConfirmationPanel;
    private Text _aooConfirmationTitleText;
    private Text _aooConfirmationActionText;
    private Text _aooConfirmationThreatsText;

    private Button _aooProceedButton;
    private Text _aooProceedButtonText;

    private GameObject _aooCastDefensivelyButtonObject;
    private Button _aooCastDefensivelyButton;
    private Text _aooCastDefensivelyButtonText;

    private Button _aooCancelButton;
    private Text _aooCancelButtonText;

    public void ShowAoOConfirmationPrompt(AoOProvokingActionInfo actionInfo)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowAoOConfirmationPrompt)); // S3 fallback (grouped AI turns step 10)
        if (actionInfo == null)
        {
            Debug.LogWarning("[CombatUI] ShowAoOConfirmationPrompt called with null actionInfo");
            return;
        }

        if (_aooConfirmationPanel == null)
            BuildAoOConfirmationPanel();

        if (_aooConfirmationPanel == null)
        {
            actionInfo.OnCancel?.Invoke();
            return;
        }

        _aooConfirmationTitleText.text = "ACTION PROVOKES ATTACK";
        _aooConfirmationActionText.text = $"Action: {actionInfo.ActionName}";

        var threatsText = new StringBuilder();
        int threatCount = actionInfo.ThreateningEnemies != null ? actionInfo.ThreateningEnemies.Count : 0;
        string enemyWord = threatCount == 1 ? "enemy" : "enemies";
        threatsText.AppendLine();
        threatsText.AppendLine($"This will provoke attacks of opportunity from {threatCount} {enemyWord}:");

        if (actionInfo.ThreateningEnemies != null)
        {
            for (int i = 0; i < actionInfo.ThreateningEnemies.Count; i++)
            {
                CharacterController enemy = actionInfo.ThreateningEnemies[i];
                if (enemy == null || enemy.Stats == null) continue;

                Vector2Int actorPos = actionInfo.Actor != null ? actionInfo.Actor.GridPosition : Vector2Int.zero;
                Vector2Int enemyPos = enemy.GridPosition;
                string direction = GetDirectionString(actorPos, enemyPos);
                threatsText.AppendLine($"• {PartyView.NameOf(enemy)} ({direction})");
            }
        }

        _aooConfirmationThreatsText.text = threatsText.ToString();

        bool isSpellcast = actionInfo.ActionType == AoOProvokingAction.CastSpell;
        _aooCastDefensivelyButtonObject.SetActive(isSpellcast);

        if (isSpellcast)
        {
            var defensiveText = new StringBuilder();
            defensiveText.AppendLine("CAST DEFENSIVELY");
            defensiveText.AppendLine();
            defensiveText.AppendLine($"Concentration DC: {actionInfo.CastDefensivelyDC}");
            defensiveText.AppendLine($"Your Bonus: +{actionInfo.ConcentrationBonus}");
            defensiveText.AppendLine($"Success Chance: {Mathf.RoundToInt(actionInfo.SuccessChance)}%");
            defensiveText.AppendLine();
            defensiveText.AppendLine("✓ No AoO if successful");
            defensiveText.AppendLine("⚠ Spell lost if failed");
            _aooCastDefensivelyButtonText.text = defensiveText.ToString();

            _aooCastDefensivelyButton.onClick.RemoveAllListeners();
            _aooCastDefensivelyButton.onClick.AddListener(() =>
            {
                HideAoOConfirmationPrompt();
                actionInfo.OnCastDefensively?.Invoke();
            });

            var proceedText = new StringBuilder();
            proceedText.AppendLine("CAST NORMALLY");
            proceedText.AppendLine();
            proceedText.AppendLine($"Provokes {threatCount} {(threatCount == 1 ? "attack" : "attacks")}");
            proceedText.AppendLine();
            proceedText.AppendLine("⚠ May be interrupted if hit");
            _aooProceedButtonText.text = proceedText.ToString();
        }
        else
        {
            var proceedText = new StringBuilder();
            proceedText.AppendLine("PROCEED");
            proceedText.AppendLine();
            proceedText.AppendLine($"Provokes {threatCount} {(threatCount == 1 ? "attack" : "attacks")}");

            if (actionInfo.ActionType == AoOProvokingAction.StandFromProne)
            {
                proceedText.AppendLine();
                proceedText.AppendLine("Stand up (move action)");
            }
            else if (actionInfo.ActionType == AoOProvokingAction.DrinkPotion)
            {
                proceedText.AppendLine();
                proceedText.AppendLine("Drink or administer a potion, or apply an oil (standard action; full-round to an unconscious creature)");
            }
            else if (actionInfo.ActionType == AoOProvokingAction.RetrieveItem)
            {
                proceedText.AppendLine();
                proceedText.AppendLine("Retrieve a stored item (move action)");
            }
            else if (actionInfo.ActionType == AoOProvokingAction.SheatheWeapon)
            {
                proceedText.AppendLine();
                proceedText.AppendLine("Sheathe a weapon (move action)");
            }
            else if (actionInfo.ActionType == AoOProvokingAction.PickUpItem)
            {
                proceedText.AppendLine();
                proceedText.AppendLine("Pick up an item (move action)");
            }
            else if (actionInfo.ActionType == AoOProvokingAction.UseScroll)
            {
                proceedText.AppendLine();
                proceedText.AppendLine("Read a scroll (the spell's casting time)");
            }
            else if (actionInfo.ActionType == AoOProvokingAction.FirstAid)
            {
                proceedText.AppendLine();
                proceedText.AppendLine("First aid: Heal DC 15 for a dying creature, DC 10 for a bleeding wound (standard action)");
            }
            else if (actionInfo.ActionType == AoOProvokingAction.LoadCrossbow && actionInfo.Actor != null)
            {
                // The load's own action (D4, ReloadRules: free, move or full-round by the weapon and Rapid Reload).
                ReloadRules.Check(actionInfo.Actor, out _, out ReloadActionType reloadAction);
                if (reloadAction != ReloadActionType.None)
                {
                    proceedText.AppendLine();
                    proceedText.AppendLine($"Load crossbow ({CharacterController.GetReloadActionLabel(reloadAction).ToLowerInvariant()} action)");
                }
            }

            _aooProceedButtonText.text = proceedText.ToString();
        }

        _aooProceedButton.onClick.RemoveAllListeners();
        _aooProceedButton.onClick.AddListener(() =>
        {
            HideAoOConfirmationPrompt();
            actionInfo.OnProceed?.Invoke();
        });

        _aooCancelButtonText.text = "CANCEL\n\nReturn to action selection";
        _aooCancelButton.onClick.RemoveAllListeners();
        _aooCancelButton.onClick.AddListener(() =>
        {
            HideAoOConfirmationPrompt();
            actionInfo.OnCancel?.Invoke();
        });

        _aooConfirmationPanel.SetActive(true);
    }

    public void HideAoOConfirmationPrompt()
    {
        if (_aooConfirmationPanel != null)
            _aooConfirmationPanel.SetActive(false);
    }

    private void BuildAoOConfirmationPanel()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();
        if (canvas == null) return;

        _aooConfirmationPanel = new GameObject("AoOConfirmationPanel");
        _aooConfirmationPanel.transform.SetParent(canvas.transform, false);
        RectTransform panelRT = _aooConfirmationPanel.AddComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;

        Image bgImage = _aooConfirmationPanel.AddComponent<Image>();
        bgImage.color = new Color(0f, 0f, 0f, 0.76f);

        GameObject dialogBox = new GameObject("DialogBox");
        dialogBox.transform.SetParent(_aooConfirmationPanel.transform, false);
        RectTransform dialogRT = dialogBox.AddComponent<RectTransform>();
        dialogRT.anchorMin = new Vector2(0.28f, 0.17f);
        dialogRT.anchorMax = new Vector2(0.72f, 0.83f);
        dialogRT.offsetMin = Vector2.zero;
        dialogRT.offsetMax = Vector2.zero;

        Image dialogBg = dialogBox.AddComponent<Image>();
        dialogBg.color = new Color(0.12f, 0.1f, 0.16f, 0.98f);

        Outline dialogOutline = dialogBox.AddComponent<Outline>();
        dialogOutline.effectColor = new Color(0.75f, 0.7f, 0.95f, 1f);
        dialogOutline.effectDistance = new Vector2(2f, 2f);

        _aooConfirmationTitleText = CreatePanelText(dialogBox, "Title", new Vector2(0.05f, 0.9f), new Vector2(0.95f, 0.98f), 16, TextAnchor.MiddleCenter, FontStyle.Bold);
        _aooConfirmationActionText = CreatePanelText(dialogBox, "Action", new Vector2(0.06f, 0.82f), new Vector2(0.94f, 0.89f), 13, TextAnchor.MiddleCenter, FontStyle.Bold);
        _aooConfirmationThreatsText = CreatePanelText(dialogBox, "Threats", new Vector2(0.07f, 0.54f), new Vector2(0.93f, 0.81f), 12, TextAnchor.UpperLeft, FontStyle.Normal);

        _aooCastDefensivelyButtonObject = CreatePromptButtonObject(dialogBox, "CastDefensivelyBtn", new Vector2(0.08f, 0.31f), new Vector2(0.92f, 0.53f), new Color(0.2f, 0.35f, 0.2f, 1f), out _aooCastDefensivelyButton, out _aooCastDefensivelyButtonText);
        _aooProceedButton = CreatePromptButton(dialogBox, "ProceedBtn", new Vector2(0.08f, 0.14f), new Vector2(0.92f, 0.3f), new Color(0.45f, 0.26f, 0.18f, 1f), out _aooProceedButtonText);
        _aooCancelButton = CreatePromptButton(dialogBox, "CancelBtn", new Vector2(0.08f, 0.03f), new Vector2(0.92f, 0.12f), new Color(0.45f, 0.2f, 0.2f, 1f), out _aooCancelButtonText);

        _aooConfirmationPanel.SetActive(false);
    }

    private Text CreatePanelText(GameObject parent, string name, Vector2 anchorMin, Vector2 anchorMax, int fontSize, TextAnchor alignment, FontStyle style)
    {
        Text txt = UIFactory.CreateLabel(
            parent.transform,
            string.Empty,
            fontSize,
            alignment,
            new Color(0.95f, 0.95f, 1f, 1f),
            name,
            UIFactory.GetDefaultFont());

        RectTransform textRT = txt.GetComponent<RectTransform>();
        textRT.anchorMin = anchorMin;
        textRT.anchorMax = anchorMax;
        textRT.offsetMin = Vector2.zero;
        textRT.offsetMax = Vector2.zero;

        txt.fontStyle = style;
        txt.supportRichText = true;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        return txt;
    }

    private GameObject CreatePromptButtonObject(GameObject parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color bgColor, out Button button, out Text text)
    {
        button = UIFactory.CreateButton(
            parent.transform,
            string.Empty,
            null,
            null,
            bgColor,
            name,
            UIFactory.GetDefaultFont(),
            12,
            Color.white);

        UIFactory.ApplyEnhancedCombatButtonStyle(button, bgColor);

        GameObject btnObj = button.gameObject;
        RectTransform btnRT = btnObj.GetComponent<RectTransform>();
        btnRT.anchorMin = anchorMin;
        btnRT.anchorMax = anchorMax;
        btnRT.offsetMin = Vector2.zero;
        btnRT.offsetMax = Vector2.zero;

        text = btnObj.transform.Find("Text")?.GetComponent<Text>();
        if (text == null)
        {
            text = UIFactory.CreateLabel(btnObj.transform, string.Empty, 12, TextAnchor.UpperLeft, Color.white, "Text", UIFactory.GetDefaultFont());
        }

        RectTransform txtRT = text.GetComponent<RectTransform>();
        txtRT.anchorMin = new Vector2(0.04f, 0.08f);
        txtRT.anchorMax = new Vector2(0.96f, 0.92f);
        txtRT.offsetMin = Vector2.zero;
        txtRT.offsetMax = Vector2.zero;

        text.alignment = TextAnchor.UpperLeft;
        text.supportRichText = true;

        return btnObj;
    }

    private Button CreatePromptButton(GameObject parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color bgColor, out Text text)
    {
        CreatePromptButtonObject(parent, name, anchorMin, anchorMax, bgColor, out Button btn, out text);
        text.alignment = TextAnchor.UpperLeft;
        return btn;
    }

    private string GetDirectionString(Vector2Int from, Vector2Int to)
    {
        Vector2Int delta = to - from;

        if (delta.x == 0 && delta.y > 0) return "north";
        if (delta.x == 0 && delta.y < 0) return "south";
        if (delta.x > 0 && delta.y == 0) return "east";
        if (delta.x < 0 && delta.y == 0) return "west";
        if (delta.x > 0 && delta.y > 0) return "northeast";
        if (delta.x > 0 && delta.y < 0) return "southeast";
        if (delta.x < 0 && delta.y > 0) return "northwest";
        if (delta.x < 0 && delta.y < 0) return "southwest";

        return "adjacent";
    }

    // ========================================================================
    // ========================================================================
    // SPELL SELECTION PANEL (with Metamagic Support)
    // ========================================================================

    private GameObject _spellSelectionPanel;
    private System.Action<SpellData> _onSpellSelected;
    private System.Action _onSpellCancelled;
    private SpellcastingComponent _currentSpellComp;
    private CharacterController _currentSpellCaster;

    /// <summary>Current metamagic data being configured for the next spell cast.</summary>
    public MetamagicData PendingMetamagic { get; private set; }

    /// <summary>Callback with metamagic: (spell, metamagic)</summary>
    private System.Action<SpellData, MetamagicData> _onSpellSelectedWithMetamagic;

    /// <summary>
    /// Show the spell selection panel with all castable spells for the current character.
    /// Overload that supports metamagic callback.
    /// </summary>
    public void ShowSpellSelection(SpellcastingComponent spellComp,
        System.Action<SpellData, MetamagicData> onSelect, System.Action onCancel)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowSpellSelection)); // S3 fallback (grouped AI turns step 10)
        ShowSpellSelection(spellComp != null ? spellComp.GetComponent<CharacterController>() : null, spellComp, onSelect, onCancel);
    }

    /// <summary>
    /// The spell menu of <paramref name="caster"/>: its spells (<paramref name="spellComp"/>, null for a creature with no
    /// casting class) and its "Spell-like abilities" block with the uses left (batch 16 step 15: a gnome's SLAs; the same
    /// SpellLikeAbilityRules the AI and the cast core read).
    /// </summary>
    public void ShowSpellSelection(CharacterController caster, SpellcastingComponent spellComp,
        System.Action<SpellData, MetamagicData> onSelect, System.Action onCancel)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowSpellSelection)); // S3 fallback (grouped AI turns step 10)
        _onSpellSelectedWithMetamagic = onSelect;
        _onSpellSelected = null;
        _onSpellCancelled = onCancel;
        _currentSpellComp = spellComp;
        _currentSpellCaster = caster;
        PendingMetamagic = new MetamagicData();
        ClearSpontaneousCastState();

        if (_spellSelectionPanel != null)
            Destroy(_spellSelectionPanel);

        BuildSpellSelectionPanel(spellComp);
        if (_spellSelectionPanel != null)
            _spellSelectionPanel.SetActive(true);
    }

    /// <summary>
    /// Show the spell selection panel (legacy overload without metamagic).
    /// </summary>
    public void ShowSpellSelection(SpellcastingComponent spellComp,
        System.Action<SpellData> onSelect, System.Action onCancel)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowSpellSelection)); // S3 fallback (grouped AI turns step 10)
        _onSpellSelected = onSelect;
        _onSpellSelectedWithMetamagic = null;
        _onSpellCancelled = onCancel;
        _currentSpellComp = spellComp;
        _currentSpellCaster = spellComp != null ? spellComp.GetComponent<CharacterController>() : null;
        PendingMetamagic = new MetamagicData();
        ClearSpontaneousCastState();

        if (_spellSelectionPanel != null)
            Destroy(_spellSelectionPanel);

        BuildSpellSelectionPanel(spellComp);
        _spellSelectionPanel.SetActive(true);
    }

    public void HideSpellSelection()
    {
        if (_spellSelectionPanel != null)
        {
            Destroy(_spellSelectionPanel);
            _spellSelectionPanel = null;
        }
    }

    private void BuildSpellSelectionPanel(SpellcastingComponent spellComp)
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();
        if (canvas == null) return;

        // Overlay panel (full-screen darkened background)
        _spellSelectionPanel = new GameObject("SpellSelectionPanel");
        _spellSelectionPanel.transform.SetParent(canvas.transform, false);
        RectTransform panelRT = _spellSelectionPanel.AddComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;

        Image bgImage = _spellSelectionPanel.AddComponent<Image>();
        bgImage.color = new Color(0f, 0f, 0f, 0.7f);

        CanvasGroup cg = _spellSelectionPanel.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = true;
        cg.interactable = true;

        // Dialog box
        GameObject dialogBox = new GameObject("DialogBox");
        dialogBox.transform.SetParent(_spellSelectionPanel.transform, false);
        RectTransform dialogRT = dialogBox.AddComponent<RectTransform>();
        dialogRT.anchorMin = new Vector2(0.1f, 0.05f);
        dialogRT.anchorMax = new Vector2(0.9f, 0.95f);
        dialogRT.offsetMin = Vector2.zero;
        dialogRT.offsetMax = Vector2.zero;

        Image dialogBg = dialogBox.AddComponent<Image>();
        dialogBg.color = new Color(0.1f, 0.1f, 0.2f, 0.95f);

        Outline dialogOutline = dialogBox.AddComponent<Outline>();
        dialogOutline.effectColor = new Color(0.4f, 0.3f, 0.8f, 1f);
        dialogOutline.effectDistance = new Vector2(2, 2);

        // Title — anchored to top of dialog
        GameObject titleObj = new GameObject("Title");
        titleObj.transform.SetParent(dialogBox.transform, false);
        RectTransform titleRT = titleObj.AddComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0, 1);
        titleRT.anchorMax = new Vector2(1, 1);
        titleRT.pivot = new Vector2(0.5f, 1);
        titleRT.anchoredPosition = new Vector2(0, -4);
        titleRT.sizeDelta = new Vector2(-20, 30);

        Text titleText = titleObj.AddComponent<Text>();
        titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (titleText.font == null) titleText.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        titleText.fontSize = 16;
        titleText.color = new Color(0.8f, 0.7f, 1f);
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.fontStyle = FontStyle.Bold;

        // D&D 3.5e PHB p.88: Only spontaneous casters choose metamagic at cast time.
        // Prepared casters apply metamagic during preparation, not during combat.
        // A creature with only spell-like abilities (a gnome fighter) has no SpellcastingComponent (batch 16 step 15).
        bool isSpontaneousCaster = spellComp != null && spellComp.IsSpontaneousCaster && spellComp.SpontaneousData != null;
        bool hasMetamagic = isSpontaneousCaster && spellComp.HasAnyMetamagicFeat();
        string mmNote = hasMetamagic ? " | ⚡ Metamagic Available" : "";
        int asfChance = (spellComp != null && spellComp.Stats != null && spellComp.Stats.IsAffectedByArcaneSpellFailure)
            ? Mathf.Clamp(spellComp.Stats.ArcaneSpellFailure, 0, 100)
            : 0;
        string asfNote = asfChance > 0 ? $" | ⚠ ASF {asfChance}%" : "";
        string slotSummary = spellComp != null ? spellComp.GetSlotSummary() : "spell-like abilities";
        titleText.text = $"✦ CAST SPELL ✦ — {slotSummary}{mmNote}{asfNote}";

        // Cancel button — anchored to bottom of dialog
        GameObject cancelObj = new GameObject("CancelBtn");
        cancelObj.transform.SetParent(dialogBox.transform, false);
        RectTransform cancelRT = cancelObj.AddComponent<RectTransform>();
        cancelRT.anchorMin = new Vector2(0.3f, 0);
        cancelRT.anchorMax = new Vector2(0.7f, 0);
        cancelRT.pivot = new Vector2(0.5f, 0);
        cancelRT.anchoredPosition = new Vector2(0, 6);
        cancelRT.sizeDelta = new Vector2(0, 36);

        Image cancelImg = cancelObj.AddComponent<Image>();
        cancelImg.color = new Color(0.5f, 0.2f, 0.2f, 1f);

        Button cancelBtn = cancelObj.AddComponent<Button>();
        UIFactory.ApplyEnhancedCombatButtonStyle(cancelBtn, cancelImg.color);

        GameObject cancelTxtObj = new GameObject("Text");
        cancelTxtObj.transform.SetParent(cancelObj.transform, false);
        RectTransform cancelTxtRT = cancelTxtObj.AddComponent<RectTransform>();
        cancelTxtRT.anchorMin = Vector2.zero;
        cancelTxtRT.anchorMax = Vector2.one;
        cancelTxtRT.offsetMin = new Vector2(5, 2);
        cancelTxtRT.offsetMax = new Vector2(-5, -2);

        Text cancelTxt = cancelTxtObj.AddComponent<Text>();
        cancelTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (cancelTxt.font == null) cancelTxt.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        cancelTxt.fontSize = 14;
        cancelTxt.color = Color.white;
        cancelTxt.alignment = TextAnchor.MiddleCenter;
        cancelTxt.text = "✋ CANCEL";
        cancelTxt.fontStyle = FontStyle.Bold;

        cancelBtn.onClick.AddListener(() =>
        {
            HideSpellSelection();
            ClearSpontaneousCastState(); // no entry's class or conversion outlives a cancelled menu (batch 15 step 7)
            _onSpellCancelled?.Invoke();
        });

        // Scroll area — fills space between title and cancel button
        float titleHeight = 34f;
        float cancelHeight = 44f;
        GameObject scrollArea = new GameObject("ScrollArea");
        scrollArea.transform.SetParent(dialogBox.transform, false);
        RectTransform scrollAreaRT = scrollArea.AddComponent<RectTransform>();
        scrollAreaRT.anchorMin = Vector2.zero;
        scrollAreaRT.anchorMax = Vector2.one;
        scrollAreaRT.offsetMin = new Vector2(4, cancelHeight);
        scrollAreaRT.offsetMax = new Vector2(-4, -titleHeight);

        // Viewport with Mask (Color.white + showMaskGraphic=false to avoid invisible content bug)
        GameObject viewport = new GameObject("Viewport");
        viewport.transform.SetParent(scrollArea.transform, false);
        RectTransform vpRT = viewport.AddComponent<RectTransform>();
        vpRT.anchorMin = Vector2.zero;
        vpRT.anchorMax = Vector2.one;
        vpRT.offsetMin = new Vector2(4, 4);
        vpRT.offsetMax = new Vector2(-4, -4);
        viewport.AddComponent<Image>().color = Color.white;
        viewport.AddComponent<Mask>().showMaskGraphic = false;

        // Content container — grows vertically based on spell count
        GameObject content = new GameObject("Content");
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRT = content.AddComponent<RectTransform>();
        contentRT.anchorMin = new Vector2(0, 1);
        contentRT.anchorMax = new Vector2(1, 1);
        contentRT.pivot = new Vector2(0.5f, 1);
        contentRT.anchoredPosition = Vector2.zero;

        // ScrollRect component
        ScrollRect scrollRect = scrollArea.AddComponent<ScrollRect>();
        scrollRect.content = contentRT;
        scrollRect.viewport = vpRT;
        scrollRect.vertical = true;
        scrollRect.horizontal = false;
        scrollRect.scrollSensitivity = 30f;

        // Vertical scrollbar via helper
        ScrollbarHelper.CreateVerticalScrollbar(scrollRect, scrollArea.transform);

        // Build spell list grouped by level.
        // Spontaneous casters (Sorcerer/Bard) use known spells + SpontaneousData slots.
        // Prepared casters (Wizard/Cleric/Druid) use prepared spells + slot system.
        float headerHeight = 24f;
        float buttonHeight = 32f;
        float spacing = 4f;
        float yOffset = 0f; // grows downward from top of content

        // A multiclass caster with a spontaneous class (a Wizard/Sorcerer, a Cleric/Sorcerer, a Bard/Sorcerer) gets one block
        // per source: its prepared slots, then each spontaneous class's known spells, each entry naming the class it is
        // cast as (PHB p.59: the player tracks which class a spell is cast as; batch 15 step 7, SPL-011, SPL-159). Any
        // other caster gets the one list as before.
        bool multiclassMenu = spellComp != null && spellComp.IsSpontaneousCaster && spellComp.SpontaneousData != null
            && (spellComp.HasPreparedSlots || spellComp.SpontaneousClasses.Count > 1);
        if (spellComp == null)
        {
            // No casting class: the spell-like block below is the whole menu.
        }
        else if (!multiclassMenu)
        {
            bool isSpontaneousOnly = spellComp.IsSpontaneousCaster && spellComp.SpontaneousData != null;
            BuildSpellMenuLevels(content, spellComp, isSpontaneousOnly ? spellComp.SpontaneousData : null, null,
                isSpontaneousOnly && hasMetamagic, ref yOffset, headerHeight, buttonHeight, spacing);
        }
        else
        {
            if (spellComp.HasPreparedSlots)
            {
                CreateSpellSectionLabel(content, $"══ Prepared ({string.Join("/", spellComp.GetPreparedCasterClassNames())}) ══", yOffset, headerHeight, new Color(0.85f, 0.8f, 1f));
                yOffset += headerHeight + spacing;
                BuildSpellMenuLevels(content, spellComp, null, null, false, ref yOffset, headerHeight, buttonHeight, spacing,
                    namePreparedClass: true);
            }
            foreach (SpontaneousCastingData data in spellComp.SpontaneousClasses)
            {
                if (data == null || !data.IsInitialized)
                    continue;
                CreateSpellSectionLabel(content, $"══ {data.CasterClassName} (spontaneous) ══", yOffset, headerHeight, new Color(0.85f, 0.8f, 1f));
                yOffset += headerHeight + spacing;
                BuildSpellMenuLevels(content, spellComp, data, data.CasterClassName, spellComp.HasAnyMetamagicFeat(),
                    ref yOffset, headerHeight, buttonHeight, spacing);
            }
        }

        // The spell-like abilities (batch 16 step 15): each with its uses left, cast through the one cast core as a
        // CastSourceKind.SpellLike use (no slot, no component, no metamagic; MM p.315, PHB p.180).
        BuildSpellLikeMenuBlock(content, _currentSpellCaster, ref yOffset, headerHeight, buttonHeight, spacing);

        // Set content height based on total spell list size
        contentRT.sizeDelta = new Vector2(0, yOffset + spacing);

        _spellSelectionPanel.SetActive(false);
    }

    /// <summary>
    /// The spell menu's level sections for one source: a spontaneous class's known spells and spells per day
    /// (<paramref name="spontaneous"/>), else the prepared slots (merged over the prepared classes). Each entry names
    /// <paramref name="entryClass"/> as the class it is cast as (null: the shared rule picks it, CastSource.ForSlot). With
    /// <paramref name="namePreparedClass"/> (a multiclass caster's Prepared block) each prepared row names the class of the
    /// slot holding its spell (SpellcastingComponent.GetPreferredCastingClassForSpell), so a refused prepared slot is
    /// refused, never paid from a spontaneous class's spells per day (batch 15 step 7 review).
    /// </summary>
    private void BuildSpellMenuLevels(GameObject content, SpellcastingComponent spellComp, SpontaneousCastingData spontaneous,
        string entryClass, bool hasMetamagic, ref float yOffset, float headerHeight, float buttonHeight, float spacing,
        bool namePreparedClass = false)
    {
        bool isSpontaneous = spontaneous != null;
        int highestLevel = isSpontaneous
            ? spontaneous.GetHighestKnownSpellLevel()
            : spellComp.GetHighestSlotLevel();
        // Any prepared casting class with slots built: wizard, cleric, druid or adept (batch 15 step 10).
        bool usesSlotSystem = !isSpontaneous && spellComp.HasPreparedSlots;

        // Fallback: if highestLevel is -1, try legacy SlotsMax array for spontaneous
        if (isSpontaneous && highestLevel < 0 && spellComp.SlotsMax != null)
        {
            for (int i = spellComp.SlotsMax.Length - 1; i >= 0; i--)
            {
                if (spellComp.SlotsMax[i] > 0) { highestLevel = i; break; }
            }
        }

        Debug.Log($"[CombatUI] BuildSpellSelectionPanel: isSpontaneous={isSpontaneous}{(entryClass != null ? " (" + entryClass + ")" : "")}, highestLevel={highestLevel}, usesSlotSystem={usesSlotSystem}");

        if (isSpontaneous) SpellDatabase.Init();

        for (int level = 0; level <= highestLevel; level++)
        {
            List<SpellData> spellsAtLevel;
            int slotsRemaining;
            int slotsMax;

            if (isSpontaneous)
            {
                // Spontaneous caster: show all known spells at this level
                var knownIds = spontaneous.GetKnownSpellsAtLevel(level);
                spellsAtLevel = new List<SpellData>();
                foreach (string spellId in knownIds)
                {
                    SpellData spell = SpellDatabase.GetSpell(spellId);
                    if (spell != null) spellsAtLevel.Add(spell);
                }
                slotsMax = spontaneous.SlotsMax[level];
                slotsRemaining = spontaneous.SlotsRemaining[level];
            }
            else
            {
                // Prepared caster: show prepared spells at this level
                spellsAtLevel = spellComp.GetPreparedSpellsByLevel(level);
                slotsRemaining = spellComp.GetSlotsRemaining(level);
                slotsMax = spellComp.GetMaxSlots(level);
            }

            bool hasSlotsAvailable = slotsRemaining > 0;

            if (spellsAtLevel.Count == 0 && !(isSpontaneous && slotsMax > 0)) continue;

            // Build section header with slot counts
            // 0-level spells (cantrips, orisons) are spells per day like any other level (SPL-138).
            string ordinal = level == 0 ? "0" : level == 1 ? "1st" : level == 2 ? "2nd" : level == 3 ? "3rd" : $"{level}th";
            string levelName = level == 0 ? "0-Level (cantrips/orisons)" : $"{ordinal} Level";
            string slotInfo = $"{slotsRemaining}/{slotsMax} slots";

            bool isDepleted = !hasSlotsAvailable;
            string depletedTag = isDepleted ? " [DEPLETED]" : "";
            Color headerColor = !isDepleted ? new Color(0.7f, 0.7f, 0.9f) : new Color(0.6f, 0.3f, 0.3f);

            CreateSpellSectionLabel(content, $"── {levelName} ({slotInfo}){depletedTag} ──", yOffset, headerHeight, headerColor);
            yOffset += headerHeight + spacing;

            if (isDepleted)
            {
                CreateSpellSectionLabel(content, "  (No slots available)", yOffset, headerHeight, new Color(0.5f, 0.3f, 0.3f));
                yOffset += headerHeight + spacing;
            }
            else if (spellsAtLevel.Count == 0)
            {
                CreateSpellSectionLabel(content, "  (No spells known at this level)", yOffset, headerHeight, new Color(0.5f, 0.4f, 0.3f));
                yOffset += headerHeight + spacing;
            }
            else
            {
                foreach (var spell in spellsAtLevel)
                {
                    // Show count of available prepared slots for this spell (prepared casters only)
                    int preparedCount = usesSlotSystem ? spellComp.CountAvailablePreparedSpell(spell) : 0;

                    // Check if this spell can be spontaneously converted (a cleric's non-domain spell into a cure or
                    // inflict spell, a druid's into a summon nature's ally; batch 15 step 7, SPL-108)
                    bool canConvert = !isSpontaneous && spellComp.ConversionClassForSacrifice(spell) != null;

                    string rowClass = entryClass;
                    if (namePreparedClass && !isSpontaneous)
                    {
                        string slotClass = spellComp.GetPreferredCastingClassForSpell(spell);
                        if (!string.IsNullOrWhiteSpace(slotClass))
                            rowClass = slotClass;
                    }

                    if (canConvert)
                    {
                        // Create a row with the spell button and a Convert button side by side
                        CreateSpellButtonWithConvert(content, spell, yOffset, buttonHeight, spellComp, hasMetamagic, usesSlotSystem, preparedCount, rowClass);
                    }
                    else
                    {
                        // Standard spell button (full width)
                        CreateSpellButton(content, spell, yOffset, buttonHeight, spellComp, hasMetamagic, usesSlotSystem, preparedCount, rowClass);
                    }
                    yOffset += buttonHeight + spacing;
                }
            }
        }
    }

    /// <summary>
    /// The menu's "Spell-like abilities" block (batch 16 step 15): one button per ability whose Charisma gate the caster
    /// meets (SpellLikeAbilityRules.Listed), named with "(Sp)" and its uses left; a spent ability is shown disabled. A
    /// press marks the pick as a spell-like use (<see cref="BeginSpellLikeCast"/>; GameManager.BuildSpellMenuCastSource
    /// reads and clears it) and hands the spell to the menu's callback, as a spell button does.
    /// </summary>
    private void BuildSpellLikeMenuBlock(GameObject content, CharacterController caster, ref float yOffset,
        float headerHeight, float buttonHeight, float spacing)
    {
        List<SpellLikeAbility> abilities = SpellLikeAbilityRules.Listed(caster);
        if (abilities.Count == 0)
            return;
        CreateSpellSectionLabel(content, "══ Spell-like abilities ══", yOffset, headerHeight, new Color(0.85f, 0.8f, 1f));
        yOffset += headerHeight + spacing;
        for (int i = 0; i < abilities.Count; i++)
        {
            SpellLikeAbility ability = abilities[i];
            SpellData spell = SpellDatabase.GetSpell(ability.SpellId);
            if (spell == null)
                continue;
            bool usable = SpellLikeAbilityRules.Refusal(caster, ability.SpellId) == null;
            CreateSpellLikeButton(content, caster, spell, ability, usable, yOffset, buttonHeight);
            yOffset += buttonHeight + spacing;
        }
    }

    private void CreateSpellLikeButton(GameObject parent, CharacterController caster, SpellData spell, SpellLikeAbility ability,
        bool usable, float yOffset, float height)
    {
        Color btnColor = usable ? new Color(0.35f, 0.25f, 0.5f, 1f) : new Color(0.25f, 0.2f, 0.25f, 1f);
        GameObject btnObj = new GameObject("SpellLike_" + spell.SpellId);
        btnObj.transform.SetParent(parent.transform, false);
        RectTransform btnRT = btnObj.AddComponent<RectTransform>();
        btnRT.anchorMin = new Vector2(0, 1);
        btnRT.anchorMax = new Vector2(1, 1);
        btnRT.pivot = new Vector2(0.5f, 1);
        btnRT.anchoredPosition = new Vector2(0, -yOffset);
        btnRT.sizeDelta = new Vector2(-16, height);

        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = btnColor;
        Button btn = btnObj.AddComponent<Button>();
        UIFactory.ApplyEnhancedCombatButtonStyle(btn, btnColor);
        btn.interactable = usable;

        // The range at the ability's caster level (the open cast's rule, CasterLevelRules; MM p.315).
        int casterLevel = SpellLikeAbilityRules.CasterLevel(caster != null ? caster.Stats : null, ability);
        int rangeSquares = spell.GetRangeSquaresForCasterLevel(casterLevel);
        string rangeStr = rangeSquares == 0 ? "Touch" : rangeSquares < 0 ? "Self" : $"{rangeSquares} sq";

        GameObject txtObj = new GameObject("Text");
        txtObj.transform.SetParent(btnObj.transform, false);
        RectTransform txtRT = txtObj.AddComponent<RectTransform>();
        txtRT.anchorMin = Vector2.zero;
        txtRT.anchorMax = Vector2.one;
        txtRT.offsetMin = new Vector2(8, 2);
        txtRT.offsetMax = new Vector2(-8, -2);
        Text txt = txtObj.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (txt.font == null) txt.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        txt.fontSize = 14;
        txt.color = usable ? Color.white : new Color(0.6f, 0.6f, 0.6f);
        txt.alignment = TextAnchor.MiddleCenter;
        txt.fontStyle = FontStyle.Bold;
        txt.text = $"{spell.Name} (Sp) — {SpellLikeAbilityRules.DescribeUses(caster, ability)} | CL {casterLevel} ({rangeStr})";

        if (!usable)
            return;
        SpellData capturedSpell = spell;
        string capturedId = ability.SpellId;
        btn.onClick.AddListener(() =>
        {
            BeginSpellLikeCast(capturedId);
            HideSpellSelection();
            if (_onSpellSelectedWithMetamagic != null)
                _onSpellSelectedWithMetamagic.Invoke(capturedSpell, null);
            else
                _onSpellSelected?.Invoke(capturedSpell);
        });
    }

    /// <summary>
    /// Creates a section label inside the scrollable content area at a given pixel offset from top.
    /// </summary>
    private void CreateSpellSectionLabel(GameObject parent, string label, float yOffset,
        float height, Color? color = null)
    {
        GameObject obj = new GameObject("SectionLabel");
        obj.transform.SetParent(parent.transform, false);
        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(0.5f, 1);
        rt.anchoredPosition = new Vector2(0, -yOffset);
        rt.sizeDelta = new Vector2(-16, height);

        Text txt = obj.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (txt.font == null) txt.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        txt.fontSize = 12;
        txt.color = color ?? new Color(0.7f, 0.7f, 0.9f);
        txt.alignment = TextAnchor.MiddleCenter;
        txt.fontStyle = FontStyle.Italic;
        txt.text = label;
    }

    /// <summary>
    /// Creates a spell button inside the scrollable content area at a given pixel offset from top.
    /// Shows prepared count for slot-based casters (e.g., "Magic Missile ×2"), 0-level spells included (SPL-138).
    /// </summary>
    private void CreateSpellButton(GameObject parent, SpellData spell, float yOffset,
        float height, SpellcastingComponent spellComp, bool hasMetamagic,
        bool usesSlotSystem = false, int preparedCount = 0, string entryClass = null)
    {
        // Determine color based on effect type
        Color btnColor;
        switch (spell.EffectType)
        {
            case SpellEffectType.Damage: btnColor = new Color(0.5f, 0.2f, 0.2f, 1f); break;
            case SpellEffectType.Healing: btnColor = new Color(0.2f, 0.5f, 0.2f, 1f); break;
            case SpellEffectType.Buff: btnColor = new Color(0.2f, 0.3f, 0.6f, 1f); break;
            case SpellEffectType.Control: btnColor = new Color(0.6f, 0.2f, 0.5f, 1f); break;   // Magenta
            case SpellEffectType.Summon: btnColor = new Color(0.4f, 0.5f, 0.2f, 1f); break;     // Olive
            case SpellEffectType.Illusion: btnColor = new Color(0.4f, 0.2f, 0.6f, 1f); break;   // Purple
            case SpellEffectType.Wall: btnColor = new Color(0.5f, 0.35f, 0.15f, 1f); break;     // Brown
            case SpellEffectType.Dispel: btnColor = new Color(0.5f, 0.5f, 0.2f, 1f); break;     // Gold
            case SpellEffectType.Escape: btnColor = new Color(0.2f, 0.5f, 0.5f, 1f); break;     // Teal
            default: btnColor = new Color(0.3f, 0.3f, 0.4f, 1f); break;
        }

        // Build label
        // The range at the cast's caster level, the rule the targeting highlight uses (CasterLevelRules, SPL-017).
        CharacterController labelCaster = spellComp != null ? spellComp.GetComponent<CharacterController>() : null;
        int effectiveRangeSquares = CasterLevelRules.RangeSquares(labelCaster, spell);
        string rangeStr = effectiveRangeSquares == 0 ? "Touch" :
                          effectiveRangeSquares < 0 ? "Self" :
                          $"{effectiveRangeSquares} sq";
        string effectStr = "";
        // The dice at this caster's caster level (SpellDiceRules, SPL-005).
        SpellDice spellDice = SpellDiceRules.Effect(spell, SpellDiceRules.CasterLevelFor(spellComp != null ? spellComp.Stats : null, spell));
        if (spell.EffectType == SpellEffectType.Damage)
            effectStr = $" | {spellDice} {spell.DamageType}";
        else if (spell.EffectType == SpellEffectType.Healing)
            effectStr = $" | {spellDice} HP";
        else if (spell.EffectType == SpellEffectType.Buff)
            effectStr = $" | +{spell.BuffACBonus} AC";

        // Show count: ×N for spells with several unspent prepared slots, 0-level included (SPL-138)
        string countStr = "";
        if (usesSlotSystem && preparedCount > 1)
            countStr = $" \u00d7{preparedCount}";
        int asfChance = (spellComp != null && spellComp.Stats != null && spellComp.Stats.IsAffectedByArcaneSpellFailure)
            ? Mathf.Clamp(spellComp.Stats.ArcaneSpellFailure, 0, 100)
            : 0;
        string asfWarn = asfChance > 0 ? $" ⚠ASF {asfChance}%" : "";

        // D&D 3.5e: Show metamagic indicator for prepared casters with baked-in metamagic
        string metamagicTag = "";
        if (spell.MetamagicDataRef != null && spell.MetamagicDataRef.HasAnyMetamagic)
            metamagicTag = $" [{spell.MetamagicDataRef.GetDisplayName()}]";

        string label = $"{spell.Name}{metamagicTag}{countStr}{asfWarn} ({rangeStr}){effectStr}";

        // Create button using pixel-based positioning within scroll content
        // ⚡ prefix for spontaneous casters with metamagic feats available
        string prefix = hasMetamagic ? "⚡ " : (metamagicTag.Length > 0 ? "✦ " : "");

        GameObject btnObj = new GameObject(spell.SpellId);
        btnObj.transform.SetParent(parent.transform, false);
        RectTransform btnRT = btnObj.AddComponent<RectTransform>();
        btnRT.anchorMin = new Vector2(0, 1);
        btnRT.anchorMax = new Vector2(1, 1);
        btnRT.pivot = new Vector2(0.5f, 1);
        btnRT.anchoredPosition = new Vector2(0, -yOffset);
        btnRT.sizeDelta = new Vector2(-16, height);

        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = btnColor;

        Button btn = btnObj.AddComponent<Button>();
        UIFactory.ApplyEnhancedCombatButtonStyle(btn, btnColor);

        GameObject txtObj = new GameObject("Text");
        txtObj.transform.SetParent(btnObj.transform, false);
        RectTransform txtRT = txtObj.AddComponent<RectTransform>();
        txtRT.anchorMin = Vector2.zero;
        txtRT.anchorMax = Vector2.one;
        txtRT.offsetMin = new Vector2(8, 2);
        txtRT.offsetMax = new Vector2(-8, -2);

        Text txt = txtObj.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (txt.font == null) txt.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        txt.fontSize = 14;
        txt.color = Color.white;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.text = $"{prefix}{label}";
        txt.fontStyle = FontStyle.Bold;

        // Wire up click handler
        if (hasMetamagic)
        {
            // Spontaneous caster with metamagic feats — show metamagic panel
            SpellData capturedSpell = spell;
            btn.onClick.AddListener(() =>
            {
                BeginClassCast(entryClass);
                ShowMetamagicPanel(capturedSpell, spellComp);
            });
        }
        else if (spell.MetamagicDataRef != null && spell.MetamagicDataRef.HasAnyMetamagic)
        {
            // Prepared caster with metamagic already baked in — pass MetamagicData directly
            SpellData capturedSpell = spell;
            MetamagicData capturedMeta = spell.MetamagicDataRef;
            btn.onClick.AddListener(() =>
            {
                BeginClassCast(entryClass);
                HideSpellSelection();
                if (_onSpellSelectedWithMetamagic != null)
                    _onSpellSelectedWithMetamagic.Invoke(capturedSpell, capturedMeta);
                else
                    _onSpellSelected?.Invoke(capturedSpell);
            });
        }
        else
        {
            SpellData capturedSpell = spell;
            btn.onClick.AddListener(() =>
            {
                BeginClassCast(entryClass);
                HideSpellSelection();
                if (_onSpellSelectedWithMetamagic != null)
                    _onSpellSelectedWithMetamagic.Invoke(capturedSpell, null);
                else
                    _onSpellSelected?.Invoke(capturedSpell);
            });
        }
    }

    /// <summary>
    /// Creates a spell button with adjacent Convert buttons, one per class that may give the spell up
    /// (<see cref="ConversionClassesForSacrifice"/>): a cleric's prepared spell (except a domain spell) into a cure or
    /// inflict spell of the same level (PHB p.32), a druid's into a summon nature's ally (PHB p.35).
    /// The spell button takes ~72% width; the convert buttons share the other ~28%.
    /// </summary>
    private void CreateSpellButtonWithConvert(GameObject parent, SpellData spell, float yOffset,
        float height, SpellcastingComponent spellComp, bool hasMetamagic,
        bool usesSlotSystem = false, int preparedCount = 0, string entryClass = null)
    {
        // Create a container row for both buttons
        GameObject rowObj = new GameObject($"SpellRow_{spell.SpellId}");
        rowObj.transform.SetParent(parent.transform, false);
        RectTransform rowRT = rowObj.AddComponent<RectTransform>();
        rowRT.anchorMin = new Vector2(0, 1);
        rowRT.anchorMax = new Vector2(1, 1);
        rowRT.pivot = new Vector2(0.5f, 1);
        rowRT.anchoredPosition = new Vector2(0, -yOffset);
        rowRT.sizeDelta = new Vector2(-16, height);

        // === SPELL BUTTON (left side, ~72% width) ===
        Color btnColor;
        switch (spell.EffectType)
        {
            case SpellEffectType.Damage: btnColor = new Color(0.5f, 0.2f, 0.2f, 1f); break;
            case SpellEffectType.Healing: btnColor = new Color(0.2f, 0.5f, 0.2f, 1f); break;
            case SpellEffectType.Buff: btnColor = new Color(0.2f, 0.3f, 0.6f, 1f); break;
            case SpellEffectType.Control: btnColor = new Color(0.6f, 0.2f, 0.5f, 1f); break;
            case SpellEffectType.Summon: btnColor = new Color(0.4f, 0.5f, 0.2f, 1f); break;
            case SpellEffectType.Illusion: btnColor = new Color(0.4f, 0.2f, 0.6f, 1f); break;
            case SpellEffectType.Wall: btnColor = new Color(0.5f, 0.35f, 0.15f, 1f); break;
            case SpellEffectType.Dispel: btnColor = new Color(0.5f, 0.5f, 0.2f, 1f); break;
            case SpellEffectType.Escape: btnColor = new Color(0.2f, 0.5f, 0.5f, 1f); break;
            default: btnColor = new Color(0.3f, 0.3f, 0.4f, 1f); break;
        }

        // The range at the cast's caster level, the rule the targeting highlight uses (CasterLevelRules, SPL-017).
        CharacterController labelCaster = spellComp != null ? spellComp.GetComponent<CharacterController>() : null;
        int effectiveRangeSquares = CasterLevelRules.RangeSquares(labelCaster, spell);
        string rangeStr = effectiveRangeSquares == 0 ? "Touch" :
                          effectiveRangeSquares < 0 ? "Self" :
                          $"{effectiveRangeSquares} sq";
        string effectStr = "";
        // The dice at this caster's caster level (SpellDiceRules, SPL-005).
        SpellDice spellDice = SpellDiceRules.Effect(spell, SpellDiceRules.CasterLevelFor(spellComp != null ? spellComp.Stats : null, spell));
        if (spell.EffectType == SpellEffectType.Damage)
            effectStr = $" | {spellDice} {spell.DamageType}";
        else if (spell.EffectType == SpellEffectType.Healing)
            effectStr = $" | {spellDice} HP";
        else if (spell.EffectType == SpellEffectType.Buff)
            effectStr = $" | +{spell.BuffACBonus} AC";

        string countStr = "";
        if (usesSlotSystem && preparedCount > 1)
            countStr = $" \u00d7{preparedCount}"; // 0-level spells too (SPL-138)
        int asfChance = (spellComp != null && spellComp.Stats != null && spellComp.Stats.IsAffectedByArcaneSpellFailure)
            ? Mathf.Clamp(spellComp.Stats.ArcaneSpellFailure, 0, 100)
            : 0;
        string asfWarn = asfChance > 0 ? $" ⚠ASF {asfChance}%" : "";

        // A prepared metamagic slot's spell shows its metamagic, as CreateSpellButton does.
        bool hasPreparedMetamagic = spell.MetamagicDataRef != null && spell.MetamagicDataRef.HasAnyMetamagic;
        string metamagicTag = hasPreparedMetamagic ? $" [{spell.MetamagicDataRef.GetDisplayName()}]" : "";
        string spellLabel = $"{spell.Name}{metamagicTag}{countStr}{asfWarn} ({rangeStr}){effectStr}";
        string prefix = hasMetamagic ? "⚡ " : (hasPreparedMetamagic ? "✦ " : "");

        GameObject spellBtnObj = new GameObject($"SpellBtn_{spell.SpellId}");
        spellBtnObj.transform.SetParent(rowObj.transform, false);
        RectTransform spellBtnRT = spellBtnObj.AddComponent<RectTransform>();
        spellBtnRT.anchorMin = new Vector2(0, 0);
        spellBtnRT.anchorMax = new Vector2(0.72f, 1);
        spellBtnRT.offsetMin = Vector2.zero;
        spellBtnRT.offsetMax = new Vector2(-1, 0);

        Image spellBtnImg = spellBtnObj.AddComponent<Image>();
        spellBtnImg.color = btnColor;

        Button spellBtn = spellBtnObj.AddComponent<Button>();
        UIFactory.ApplyEnhancedCombatButtonStyle(spellBtn, btnColor);

        GameObject spellTxtObj = new GameObject("Text");
        spellTxtObj.transform.SetParent(spellBtnObj.transform, false);
        RectTransform spellTxtRT = spellTxtObj.AddComponent<RectTransform>();
        spellTxtRT.anchorMin = Vector2.zero;
        spellTxtRT.anchorMax = Vector2.one;
        spellTxtRT.offsetMin = new Vector2(6, 2);
        spellTxtRT.offsetMax = new Vector2(-4, -2);

        Text spellTxt = spellTxtObj.AddComponent<Text>();
        spellTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (spellTxt.font == null) spellTxt.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        spellTxt.fontSize = 13;
        spellTxt.color = Color.white;
        spellTxt.alignment = TextAnchor.MiddleLeft;
        spellTxt.text = $"{prefix}{spellLabel}";
        spellTxt.fontStyle = FontStyle.Bold;

        // Wire spell button click handler (same as normal spell button)
        if (hasMetamagic)
        {
            SpellData capturedSpell = spell;
            spellBtn.onClick.AddListener(() =>
            {
                BeginClassCast(entryClass);
                ShowMetamagicPanel(capturedSpell, spellComp);
            });
        }
        else
        {
            // A prepared metamagic slot's spell is cast with that metamagic, which spends that slot (as CreateSpellButton;
            // CastWizardSpellWithMetamagic, SPL-012); a plain spell with none.
            SpellData capturedSpell = spell;
            MetamagicData capturedMeta = hasPreparedMetamagic ? spell.MetamagicDataRef : null;
            spellBtn.onClick.AddListener(() =>
            {
                BeginClassCast(entryClass);
                HideSpellSelection();
                if (_onSpellSelectedWithMetamagic != null)
                    _onSpellSelectedWithMetamagic.Invoke(capturedSpell, capturedMeta);
                else
                    _onSpellSelected?.Invoke(capturedSpell);
            });
        }

        // === CONVERT BUTTONS (right side, ~28% width) ===
        // One per class whose convertible slot holds the spell (batch 15 step 7 review: a Cleric/Druid whose cleric and
        // druid slots both hold Cure Light Wounds may give up either, as the AI may, AiConversionPlanner): a cleric's into a
        // cure or inflict spell (PHB p.32), a druid's into a summon nature's ally (PHB p.35; SPL-108).
        List<string> conversionClasses = ConversionClassesForSacrifice(spellComp, spell);
        if (conversionClasses.Count == 0)
            conversionClasses.Add("Cleric");
        float convertWidth = 0.28f / conversionClasses.Count;
        for (int c = 0; c < conversionClasses.Count; c++)
            CreateConvertButton(rowObj, spell, spellComp, conversionClasses[c],
                0.72f + convertWidth * c, 0.72f + convertWidth * (c + 1));
    }

    /// <summary>
    /// The classes that may give up their prepared <paramref name="spell"/> for a conversion, the Convert buttons of its row:
    /// the cleric, then the druid (SpellcastingComponent.CanConvertSpellToSpontaneous). Empty when none may.
    /// </summary>
    private static List<string> ConversionClassesForSacrifice(SpellcastingComponent spellComp, SpellData spell)
    {
        var classes = new List<string>();
        if (spellComp == null || spell == null)
            return classes;
        foreach (string cls in new[] { "Cleric", "Druid" })
            if (spellComp.CanConvertSpellToSpontaneous(spell, cls))
                classes.Add(cls);
        return classes;
    }

    /// <summary>
    /// One Convert button of a spell row: gives up the row's prepared <paramref name="spell"/> of
    /// <paramref name="conversionClass"/> for that class's conversion spell (PHB p.32, p.35), between the anchors
    /// <paramref name="xMin"/> and <paramref name="xMax"/> of the row.
    /// </summary>
    private void CreateConvertButton(GameObject rowObj, SpellData spell, SpellcastingComponent spellComp, string conversionClass,
        float xMin, float xMax)
    {
        bool isSummon = string.Equals(conversionClass, "Druid", System.StringComparison.OrdinalIgnoreCase);
        bool isCure = !isSummon && spellComp.Stats.SpontaneousCasting == SpontaneousCastingType.Cure;
        Color convertColor = isSummon
            ? new Color(0.35f, 0.45f, 0.15f, 1f)   // olive for a summon nature's ally
            : isCure
                ? new Color(0.2f, 0.45f, 0.25f, 1f)    // green for cure
                : new Color(0.45f, 0.15f, 0.35f, 1f);   // dark purple for inflict

        // The row's slot level: a prepared metamagic slot's (an Extended Bless in a 2nd-level slot converts to the 2nd-level
        // cure or inflict spell and gives up that slot, PHB p.32, p.88), else the spell's level for the converting class.
        int conversionLevel = SpellcastingComponent.ConversionSlotLevel(spell, conversionClass);
        SpellData spontSpell = spellComp.GetSpontaneousSpell(conversionLevel, conversionClass);
        string convertLabel = isSummon ? "⟳ Convert\nto SNA" : isCure ? "⟳ Convert\nto Cure" : "⟳ Convert\nto Inflict";

        GameObject convertBtnObj = new GameObject($"ConvertBtn_{spell.SpellId}_{conversionClass}");
        convertBtnObj.transform.SetParent(rowObj.transform, false);
        RectTransform convertBtnRT = convertBtnObj.AddComponent<RectTransform>();
        convertBtnRT.anchorMin = new Vector2(xMin, 0);
        convertBtnRT.anchorMax = new Vector2(xMax, 1);
        convertBtnRT.offsetMin = new Vector2(1, 0);
        convertBtnRT.offsetMax = Vector2.zero;

        Image convertBtnImg = convertBtnObj.AddComponent<Image>();
        convertBtnImg.color = convertColor;

        Button convertBtn = convertBtnObj.AddComponent<Button>();
        UIFactory.ApplyEnhancedCombatButtonStyle(convertBtn, convertColor);

        GameObject convertTxtObj = new GameObject("Text");
        convertTxtObj.transform.SetParent(convertBtnObj.transform, false);
        RectTransform convertTxtRT = convertTxtObj.AddComponent<RectTransform>();
        convertTxtRT.anchorMin = Vector2.zero;
        convertTxtRT.anchorMax = Vector2.one;
        convertTxtRT.offsetMin = new Vector2(2, 1);
        convertTxtRT.offsetMax = new Vector2(-2, -1);

        Text convertTxt = convertTxtObj.AddComponent<Text>();
        convertTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (convertTxt.font == null) convertTxt.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        convertTxt.fontSize = 10;
        convertTxt.color = Color.white;
        convertTxt.alignment = TextAnchor.MiddleCenter;
        convertTxt.text = convertLabel;
        convertTxt.fontStyle = FontStyle.BoldAndItalic;

        // Wire convert button click handler — sacrifices this specific spell. A cleric with a metamagic feat chooses the
        // metamagic first (PHB p.88: a metamagic cure or inflict spell, giving up a prepared spell of the adjusted level, as
        // a full-round action; batch 11 step 21, SPL-148): the metamagic panel opens in conversion mode, and the chosen
        // metamagic goes to the cast callback; the cast core gives up a convertible spell of the adjusted level.
        SpellData capturedSpontSpell = spontSpell;
        string capturedSacrificeId = spell.SpellId;
        int capturedLevel = conversionLevel;
        bool convertWithMetamagic = HasConversionMetamagicChoice(spontSpell, spellComp);
        convertBtn.onClick.AddListener(() =>
        {
            // Mark as spontaneous cast with the specific spell being sacrificed
            BeginSpontaneousConversion(capturedLevel, capturedSacrificeId, conversionClass);
            if (convertWithMetamagic)
            {
                ShowMetamagicPanel(capturedSpontSpell, spellComp);
                return;
            }
            HideSpellSelection();
            if (_onSpellSelectedWithMetamagic != null)
                _onSpellSelectedWithMetamagic.Invoke(capturedSpontSpell, null);
            else
                _onSpellSelected?.Invoke(capturedSpontSpell);
        });
    }

    /// <summary>
    /// True when the metamagic panel has something to offer a conversion to <paramref name="spontSpell"/>: a metamagic feat
    /// the cleric has that can modify the spell (MetamagicData.IsApplicable, PHB p.88), other than Quicken Spell, which is
    /// never applied to a spontaneous cast (PHB p.98). Otherwise the Convert button casts at once with no metamagic.
    /// </summary>
    private static bool HasConversionMetamagicChoice(SpellData spontSpell, SpellcastingComponent spellComp)
    {
        if (spontSpell == null || spellComp == null)
            return false;
        foreach (MetamagicFeatId feat in spellComp.GetKnownMetamagicFeats())
        {
            if (feat != MetamagicFeatId.QuickenSpell && MetamagicData.IsApplicable(feat, spontSpell))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Marks the next spell selection as a cleric's spontaneous conversion of the prepared spell
    /// <paramref name="sacrificedSpellId"/> of <paramref name="level"/> (the Convert button; GameManager.BuildSpellMenuCastSource
    /// reads and clears it). The scenario harness calls it as the button does.
    /// </summary>
    public void BeginSpontaneousConversion(int level, string sacrificedSpellId, string className = null)
    {
        _isSpontaneousCast = true;
        _spontaneousCastLevel = level;
        _spontaneousSacrificedSpellId = sacrificedSpellId;
        _spontaneousConversionClass = className;
    }

    /// <summary>
    /// Marks the next spell selection as cast as <paramref name="className"/> (a multiclass caster's menu entry of that
    /// class, PHB p.59: the player tracks which class a spell is cast as; batch 15 step 7, SPL-011, SPL-159):
    /// GameManager.BuildSpellMenuCastSource reads and clears it. The scenario harness calls it as the entry does.
    /// </summary>
    public void BeginClassCast(string className)
    {
        _selectedCastingClass = className;
        _selectedSpellLikeId = null; // a spell entry is never a spell-like use (batch 16 step 15)
    }

    /// <summary>
    /// Marks the next spell selection as a use of the spell-like ability <paramref name="spellId"/> (the menu's
    /// "Spell-like abilities" block; batch 16 step 15): GameManager.BuildSpellMenuCastSource reads and clears it. The
    /// scenario harness calls it as the button does.
    /// </summary>
    public void BeginSpellLikeCast(string spellId)
    {
        ClearSpontaneousCastState();
        _selectedSpellLikeId = spellId;
    }

    /// <summary>The spell-like ability the last spell menu entry named (<see cref="BeginSpellLikeCast"/>), or null.</summary>
    public string SelectedSpellLikeId => _selectedSpellLikeId;
    private string _selectedSpellLikeId;

    /// <summary>The casting class the last spell menu entry named (<see cref="BeginClassCast"/>), or null.</summary>
    public string SelectedCastingClass => _selectedCastingClass;
    private string _selectedCastingClass;

    /// <summary>The class whose conversion the Convert button started (the cleric's or the druid's), or null for the cleric.</summary>
    public string SpontaneousConversionClass => _spontaneousConversionClass;
    private string _spontaneousConversionClass;

    /// <summary>Whether the last spell selection was a spontaneous cast.</summary>
    public bool IsSpontaneousCast => _isSpontaneousCast;
    private bool _isSpontaneousCast;

    /// <summary>The spell level being consumed for spontaneous casting.</summary>
    public int SpontaneousCastLevel => _spontaneousCastLevel;
    private int _spontaneousCastLevel;

    /// <summary>The SpellId of the specific prepared spell being sacrificed for spontaneous conversion.</summary>
    public string SpontaneousSacrificedSpellId => _spontaneousSacrificedSpellId;
    private string _spontaneousSacrificedSpellId;

    /// <summary>Reset spontaneous casting state (called after spell is cast).</summary>
    public void ClearSpontaneousCastState()
    {
        _isSpontaneousCast = false;
        _spontaneousCastLevel = -1;
        _spontaneousSacrificedSpellId = null;
        _spontaneousConversionClass = null;
        _selectedCastingClass = null;
        _selectedSpellLikeId = null;
    }

    // ========================================================================
    // METAMAGIC SELECTION SUB-PANEL
    // ========================================================================

    private GameObject _metamagicPanel;
    private MetamagicData _tempMetamagic;
    private Text _metamagicInfoText;
    private List<Image> _metamagicToggleImages = new List<Image>();
    private List<Text> _metamagicToggleTexts = new List<Text>();
    private List<MetamagicFeatId> _metamagicToggleIds = new List<MetamagicFeatId>();

    /// <summary>
    /// Show the metamagic options sub-panel for a selected spell.
    /// </summary>
    private void ShowMetamagicPanel(SpellData spell, SpellcastingComponent spellComp)
    {
        // Clean up any existing metamagic panel
        if (_metamagicPanel != null)
            Destroy(_metamagicPanel);

        _tempMetamagic = new MetamagicData();
        _metamagicToggleImages.Clear();
        _metamagicToggleTexts.Clear();
        _metamagicToggleIds.Clear();

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();
        if (canvas == null) return;

        // Overlay on top of spell selection
        _metamagicPanel = new GameObject("MetamagicPanel");
        _metamagicPanel.transform.SetParent(canvas.transform, false);
        RectTransform panelRT = _metamagicPanel.AddComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;

        Image bgImage = _metamagicPanel.AddComponent<Image>();
        bgImage.color = new Color(0f, 0f, 0f, 0.8f);

        CanvasGroup cg = _metamagicPanel.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = true;
        cg.interactable = true;

        // Dialog box
        GameObject dialogBox = new GameObject("MetamagicDialog");
        dialogBox.transform.SetParent(_metamagicPanel.transform, false);
        RectTransform dialogRT = dialogBox.AddComponent<RectTransform>();
        dialogRT.anchorMin = new Vector2(0.08f, 0.05f);
        dialogRT.anchorMax = new Vector2(0.92f, 0.95f);
        dialogRT.offsetMin = Vector2.zero;
        dialogRT.offsetMax = Vector2.zero;

        Image dialogBg = dialogBox.AddComponent<Image>();
        dialogBg.color = new Color(0.08f, 0.06f, 0.18f, 0.98f);

        Outline dialogOutline = dialogBox.AddComponent<Outline>();
        dialogOutline.effectColor = new Color(0.6f, 0.4f, 1f, 1f);
        dialogOutline.effectDistance = new Vector2(2, 2);

        // Title
        GameObject titleObj = new GameObject("Title");
        titleObj.transform.SetParent(dialogBox.transform, false);
        RectTransform titleRT = titleObj.AddComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.05f, 0.91f);
        titleRT.anchorMax = new Vector2(0.95f, 0.99f);
        titleRT.offsetMin = Vector2.zero;
        titleRT.offsetMax = Vector2.zero;

        Text titleText = titleObj.AddComponent<Text>();
        titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (titleText.font == null) titleText.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        titleText.fontSize = 15;
        titleText.color = new Color(1f, 0.85f, 0.4f);
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.fontStyle = FontStyle.Bold;
        // The level the panel computes from (R5): a bard's See Invisibility is Lv 3, a conversion's cure its cleric level.
        titleText.text = $"⚡ METAMAGIC — {spell.Name} (Lv {MetamagicPanelBaseLevel(spellComp, spell)}) ⚡";

        // Info text: shows current effective level and slot cost
        GameObject infoObj = new GameObject("InfoText");
        infoObj.transform.SetParent(dialogBox.transform, false);
        RectTransform infoRT = infoObj.AddComponent<RectTransform>();
        infoRT.anchorMin = new Vector2(0.05f, 0.84f);
        infoRT.anchorMax = new Vector2(0.95f, 0.91f);
        infoRT.offsetMin = Vector2.zero;
        infoRT.offsetMax = Vector2.zero;

        _metamagicInfoText = infoObj.AddComponent<Text>();
        _metamagicInfoText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_metamagicInfoText.font == null) _metamagicInfoText.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        _metamagicInfoText.fontSize = 12;
        _metamagicInfoText.color = new Color(0.9f, 0.9f, 0.7f);
        _metamagicInfoText.alignment = TextAnchor.MiddleCenter;

        // Build metamagic toggle buttons
        var knownMM = spellComp.GetKnownMetamagicFeats();
        float yPos = 0.80f;
        float mmStep = 0.065f;

        foreach (var mmId in knownMM)
        {
            // PHB p.98 (Quicken Spell, Special): the feat cannot be applied to a spell cast spontaneously, so the panel
            // does not offer it for a spontaneous caster's spell or a cleric's conversion (the cast core's Legality stage
            // refuses it too; MetamagicSystem.ValidateMetamagicApplication, batch 11 steps 12 and 21).
            if (mmId == MetamagicFeatId.QuickenSpell && MetamagicPanelCastIsSpontaneous(spellComp, spell))
                continue;

            bool applicable = MetamagicData.IsApplicable(mmId, spell);

            // D&D 3.5e: Only one quickened spell per round
            bool quickenBlocked = false;
            if (mmId == MetamagicFeatId.QuickenSpell && !spellComp.CanUseQuickenSpell())
            {
                applicable = false;
                quickenBlocked = true;
            }

            CreateMetamagicToggleButton(dialogBox, mmId, spell, spellComp, yPos, applicable, quickenBlocked);
            yPos -= mmStep;
        }

        // Update info text initially
        UpdateMetamagicInfoText(spell, spellComp);

        // "Cast with no metamagic" button
        float btnY = Mathf.Max(yPos - 0.02f, 0.12f);
        Button castNormalBtn = CreateSpellDialogButton(dialogBox, "CastNormal",
            $"✨ Cast {spell.Name} (No Metamagic)",
            new Vector2(0.05f, btnY - 0.04f), new Vector2(0.95f, btnY + 0.02f),
            new Color(0.2f, 0.4f, 0.3f, 1f));
        SpellData capturedSpell1 = spell;
        castNormalBtn.onClick.AddListener(() =>
        {
            if (_metamagicPanel != null) Destroy(_metamagicPanel);
            HideSpellSelection();
            if (_onSpellSelectedWithMetamagic != null)
                _onSpellSelectedWithMetamagic.Invoke(capturedSpell1, null);
            else
                _onSpellSelected?.Invoke(capturedSpell1);
        });

        // "Cast with metamagic" button
        float castMMY = btnY - 0.08f;
        Button castMMBtn = CreateSpellDialogButton(dialogBox, "CastMM",
            $"⚡ Cast with Metamagic",
            new Vector2(0.05f, castMMY - 0.04f), new Vector2(0.95f, castMMY + 0.02f),
            new Color(0.4f, 0.2f, 0.5f, 1f));
        SpellData capturedSpell2 = spell;
        SpellcastingComponent capturedComp = spellComp;
        castMMBtn.onClick.AddListener(() =>
        {
            if (!_tempMetamagic.HasAnyMetamagic)
            {
                // No metamagic selected, cast normally
                if (_metamagicPanel != null) Destroy(_metamagicPanel);
                HideSpellSelection();
                if (_onSpellSelectedWithMetamagic != null)
                    _onSpellSelectedWithMetamagic.Invoke(capturedSpell2, null);
                else
                    _onSpellSelected?.Invoke(capturedSpell2);
                return;
            }

            // Check if caster has a slot at the effective level (a spell per day for a sorcerer or bard, a convertible
            // prepared spell for a cleric's conversion; batch 11 step 21, SPL-040, SPL-148)
            int effectiveLevel = _tempMetamagic.GetEffectiveSpellLevel(MetamagicPanelBaseLevel(capturedComp, capturedSpell2));
            if (!MetamagicPanelHasSlot(capturedComp, effectiveLevel))
            {
                Debug.Log($"[Metamagic] No slot available at level {effectiveLevel}!");
                // Flash info text red
                if (_metamagicInfoText != null)
                    _metamagicInfoText.color = Color.red;
                return;
            }

            MetamagicData finalMM = _tempMetamagic;
            if (_metamagicPanel != null) Destroy(_metamagicPanel);
            HideSpellSelection();
            if (_onSpellSelectedWithMetamagic != null)
                _onSpellSelectedWithMetamagic.Invoke(capturedSpell2, finalMM);
            else
                _onSpellSelected?.Invoke(capturedSpell2);
        });

        // Back button
        float backY = castMMY - 0.08f;
        Button backBtn = CreateSpellDialogButton(dialogBox, "BackBtn", "← Back to Spells",
            new Vector2(0.25f, backY - 0.04f), new Vector2(0.75f, backY + 0.02f),
            new Color(0.4f, 0.3f, 0.2f, 1f));
        backBtn.onClick.AddListener(() =>
        {
            if (_metamagicPanel != null) Destroy(_metamagicPanel);
            // Backing out of the metamagic choice ends the conversion and the entry's class: the next pick names its own
            // (batch 15 step 7).
            ClearSpontaneousCastState();
        });
    }

    /// <summary>
    /// True when the caster can pay a metamagic cast of <paramref name="effectiveLevel"/> from the panel: a cleric's
    /// conversion needs a convertible prepared spell of that level (PHB p.88), a sorcerer or bard a spell per day of it
    /// (SpellcastingComponent.HasSlotAtLevel reads SpontaneousData for a spontaneous caster; batch 11 step 21, SPL-040).
    /// </summary>
    private bool MetamagicPanelHasSlot(SpellcastingComponent spellComp, int effectiveLevel)
    {
        return _isSpontaneousCast
            ? spellComp.HasConvertibleSlotAtLevel(effectiveLevel, _spontaneousConversionClass)
            : spellComp.HasSlotAtLevel(effectiveLevel, _selectedCastingClass);
    }

    /// <summary>The highest slot level the panel's caster can spend: a spell per day of a spontaneous caster, else a prepared slot.</summary>
    private int MetamagicPanelHighestSlotLevel(SpellcastingComponent spellComp)
    {
        // The menu entry's spontaneous class (batch 15 step 7, SPL-011), else the first one of a spontaneous caster.
        SpontaneousCastingData spontaneous = _isSpontaneousCast ? null
            : spellComp.GetSpontaneousData(_selectedCastingClass) ?? (spellComp.HasPreparedSlots ? null : spellComp.SpontaneousData);
        return spontaneous != null
            ? spontaneous.GetHighestCastableLevel()
            : spellComp.GetHighestSlotLevel();
    }

    /// <summary>
    /// The Heighten Spell stepper (PHB p.95: the caster chooses the higher level; batch 11 step 21, SPL-040): each click
    /// raises the target level by one, from the spell's level + 1 up to the highest level the caster can spend, then
    /// clears the feat. The button shows the chosen level.
    /// </summary>
    private void StepHeighten(SpellData spell, SpellcastingComponent spellComp, int toggleIdx)
    {
        int maxLevel = Mathf.Min(MetamagicSystem.MaxSpellLevel, MetamagicPanelHighestSlotLevel(spellComp));
        if (!_tempMetamagic.Has(MetamagicFeatId.HeightenSpell))
        {
            int baseLevel = MetamagicPanelBaseLevel(spellComp, spell);
            if (baseLevel + 1 > maxLevel)
                return;
            _tempMetamagic.AppliedMetamagic.Add(MetamagicFeatId.HeightenSpell);
            _tempMetamagic.HeightenToLevel = baseLevel + 1;
        }
        else if (_tempMetamagic.HeightenToLevel < maxLevel)
        {
            _tempMetamagic.HeightenToLevel++;
        }
        else
        {
            _tempMetamagic.AppliedMetamagic.Remove(MetamagicFeatId.HeightenSpell);
            _tempMetamagic.HeightenToLevel = -1;
        }

        bool active = _tempMetamagic.Has(MetamagicFeatId.HeightenSpell);
        RefreshMetamagicToggle(toggleIdx, active);
        if (toggleIdx >= 0 && toggleIdx < _metamagicToggleTexts.Count)
        {
            string label = MetamagicData.GetDisplayName(MetamagicFeatId.HeightenSpell);
            _metamagicToggleTexts[toggleIdx].text = active
                ? $"[✓] {label}: to level {_tempMetamagic.HeightenToLevel} (click to raise; past {maxLevel} clears)"
                : $"[ ] {label}: {MetamagicData.GetShortEffect(MetamagicFeatId.HeightenSpell)}";
        }
    }

    private void CreateMetamagicToggleButton(GameObject parent, MetamagicFeatId mmId,
        SpellData spell, SpellcastingComponent spellComp, float yPos, bool applicable,
        bool quickenBlocked = false)
    {
        string displayName = MetamagicData.GetDisplayName(mmId);
        string effect = MetamagicData.GetShortEffect(mmId);
        string label;

        if (quickenBlocked)
        {
            // Show clear message that quickened spell limit is reached
            label = $"[✗] {displayName}: Already cast a quickened spell this round";
        }
        else
        {
            label = $"[ ] {displayName}: {effect}";
        }

        Color btnColor = applicable
            ? new Color(0.25f, 0.2f, 0.4f, 1f)
            : quickenBlocked
                ? new Color(0.3f, 0.15f, 0.15f, 0.6f) // Red-tinted for quicken blocked
                : new Color(0.2f, 0.2f, 0.2f, 0.6f);

        GameObject btnObj = new GameObject($"MM_{mmId}");
        btnObj.transform.SetParent(parent.transform, false);
        RectTransform btnRT = btnObj.AddComponent<RectTransform>();
        btnRT.anchorMin = new Vector2(0.03f, yPos - 0.028f);
        btnRT.anchorMax = new Vector2(0.97f, yPos + 0.028f);
        btnRT.offsetMin = Vector2.zero;
        btnRT.offsetMax = Vector2.zero;

        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = btnColor;

        int toggleIdx = _metamagicToggleImages.Count;
        _metamagicToggleImages.Add(btnImg);
        _metamagicToggleIds.Add(mmId);

        GameObject txtObj = new GameObject("Text");
        txtObj.transform.SetParent(btnObj.transform, false);
        RectTransform txtRT = txtObj.AddComponent<RectTransform>();
        txtRT.anchorMin = Vector2.zero;
        txtRT.anchorMax = Vector2.one;
        txtRT.offsetMin = new Vector2(8, 1);
        txtRT.offsetMax = new Vector2(-8, -1);

        Text txt = txtObj.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (txt.font == null) txt.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        txt.fontSize = 12;
        txt.color = applicable ? Color.white :
                   quickenBlocked ? new Color(0.8f, 0.3f, 0.3f) : // Red text for quicken blocked
                   new Color(0.5f, 0.5f, 0.5f);
        txt.alignment = TextAnchor.MiddleLeft;
        txt.text = label;
        txt.fontStyle = FontStyle.Bold;

        _metamagicToggleTexts.Add(txt);

        if (applicable)
        {
            Button btn = btnObj.AddComponent<Button>();
            UIFactory.ApplyEnhancedCombatButtonStyle(btn, btnColor);

            MetamagicFeatId capturedId = mmId;
            SpellData capturedSpell = spell;
            SpellcastingComponent capturedComp = spellComp;
            int capturedIdx = toggleIdx;
            btn.onClick.AddListener(() =>
            {
                if (capturedId == MetamagicFeatId.HeightenSpell)
                    StepHeighten(capturedSpell, capturedComp, capturedIdx);
                else
                {
                    _tempMetamagic.Toggle(capturedId);
                    RefreshMetamagicToggle(capturedIdx, _tempMetamagic.Has(capturedId));
                }
                UpdateMetamagicInfoText(capturedSpell, capturedComp);
            });
        }
    }

    private void RefreshMetamagicToggle(int idx, bool active)
    {
        if (idx < 0 || idx >= _metamagicToggleImages.Count) return;

        if (active)
        {
            _metamagicToggleImages[idx].color = new Color(0.3f, 0.15f, 0.5f, 1f);
            string currentText = _metamagicToggleTexts[idx].text;
            if (currentText.StartsWith("[ ]"))
                _metamagicToggleTexts[idx].text = "[✓]" + currentText.Substring(3);
            _metamagicToggleTexts[idx].color = new Color(1f, 0.9f, 0.4f);
        }
        else
        {
            _metamagicToggleImages[idx].color = new Color(0.25f, 0.2f, 0.4f, 1f);
            string currentText = _metamagicToggleTexts[idx].text;
            if (currentText.StartsWith("[✓]"))
                _metamagicToggleTexts[idx].text = "[ ]" + currentText.Substring(3);
            _metamagicToggleTexts[idx].color = Color.white;
        }
    }

    /// <summary>
    /// True when the spell the metamagic panel is open for would be cast spontaneously (PHB p.88, p.98): a cleric's
    /// conversion chosen with the Convert button, or a spell the shared slot rule gives a spontaneous slot
    /// (CastSource.SlotKindFor); the same source GameManager.BuildSpellMenuCastSource gives the cast (CastSource.IsSpontaneous).
    /// </summary>
    /// <summary>
    /// The spell's level the metamagic panel adds to (R5; batch 15 step 4, SPL-008): a cleric's conversion its cleric level,
    /// any other cast its level for the caster's casting class (SpellcastingComponent.GetCastingSpellLevel, the level the
    /// cast core's Cost stage spends from).
    /// </summary>
    private int MetamagicPanelBaseLevel(SpellcastingComponent spellComp, SpellData spell)
    {
        if (spell == null)
            return 0;
        if (_isSpontaneousCast)
            return SpellcastingComponent.SpellLevelForClass(spell, string.IsNullOrWhiteSpace(_spontaneousConversionClass) ? "Cleric" : _spontaneousConversionClass);
        return spellComp != null ? spellComp.GetCastingSpellLevel(spell, _selectedCastingClass) : spell.SpellLevel;
    }

    private bool MetamagicPanelCastIsSpontaneous(SpellcastingComponent spellComp, SpellData spell)
    {
        return _isSpontaneousCast || CastSource.SlotKindFor(spellComp, spell, null, _selectedCastingClass) == CastSourceKind.SpontaneousSlot;
    }

    private void UpdateMetamagicInfoText(SpellData spell, SpellcastingComponent spellComp)
    {
        if (_metamagicInfoText == null) return;

        int baseLvl = MetamagicPanelBaseLevel(spellComp, spell);
        int effectiveLvl = _tempMetamagic.GetEffectiveSpellLevel(baseLvl);
        bool hasSlot = MetamagicPanelHasSlot(spellComp, effectiveLvl);
        int maxSlot = MetamagicPanelHighestSlotLevel(spellComp);

        string slotStatus = hasSlot
            ? $"<color=#80ff80>Slot Available (Lv{effectiveLvl})</color>"
            : $"<color=#ff6060>No Lv{effectiveLvl} Slot! (Max: Lv{maxSlot})</color>";

        // D&D 3.5e PHB p.88: a spontaneous cast with metamagic takes a full-round action (decided by the cast's source,
        // MetamagicSystem.GetMetamagicCastingAction; Quicken is never offered for one, PHB p.98)
        bool isSpontaneous = MetamagicPanelCastIsSpontaneous(spellComp, spell);
        string castTimeWarning = "";
        if (isSpontaneous && _tempMetamagic.HasAnyMetamagic)
            castTimeWarning = "\n<color=#ffaa44>⚠ Full-round action (metamagic slows spontaneous casting)</color>";

        if (!_tempMetamagic.HasAnyMetamagic)
        {
            _metamagicInfoText.text = $"Base Spell Level: {baseLvl} | Select metamagic feats to apply";
            _metamagicInfoText.color = new Color(0.9f, 0.9f, 0.7f);
        }
        else
        {
            _metamagicInfoText.text = $"Lv{baseLvl} → Lv{effectiveLvl} slot needed | {slotStatus}{castTimeWarning}";
            _metamagicInfoText.supportRichText = true;
            _metamagicInfoText.color = hasSlot ? new Color(0.9f, 0.9f, 0.7f) : new Color(1f, 0.5f, 0.5f);
        }
    }

    // ========================================================================
    // TOUCH SPELL PROMPT (Cast Now vs Discharge Later)
    // ========================================================================

    public void ShowTouchSpellPrompt(SpellData spell, System.Action onCastNow, System.Action onDischargeLater, System.Action onCancel)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowTouchSpellPrompt)); // S3 fallback (grouped AI turns step 10)
        HideTouchSpellPrompt();

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            onCastNow?.Invoke();
            return;
        }

        _touchSpellPromptPanel = new GameObject("TouchSpellPromptPanel");
        _touchSpellPromptPanel.transform.SetParent(canvas.transform, false);

        RectTransform panelRT = _touchSpellPromptPanel.AddComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;

        Image overlay = _touchSpellPromptPanel.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.72f);

        CanvasGroup cg = _touchSpellPromptPanel.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = true;
        cg.interactable = true;

        GameObject dialog = new GameObject("Dialog");
        dialog.transform.SetParent(_touchSpellPromptPanel.transform, false);
        RectTransform dialogRT = dialog.AddComponent<RectTransform>();
        dialogRT.anchorMin = new Vector2(0.28f, 0.36f);
        dialogRT.anchorMax = new Vector2(0.72f, 0.68f);
        dialogRT.offsetMin = Vector2.zero;
        dialogRT.offsetMax = Vector2.zero;

        Image dialogBg = dialog.AddComponent<Image>();
        dialogBg.color = new Color(0.1f, 0.1f, 0.18f, 0.97f);
        Outline outline = dialog.AddComponent<Outline>();
        outline.effectColor = new Color(0.65f, 0.55f, 0.95f, 1f);
        outline.effectDistance = new Vector2(2f, 2f);

        GameObject titleObj = new GameObject("Title");
        titleObj.transform.SetParent(dialog.transform, false);
        RectTransform titleRT = titleObj.AddComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.05f, 0.8f);
        titleRT.anchorMax = new Vector2(0.95f, 0.96f);
        titleRT.offsetMin = Vector2.zero;
        titleRT.offsetMax = Vector2.zero;

        Text titleText = titleObj.AddComponent<Text>();
        titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (titleText.font == null) titleText.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        titleText.fontSize = 18;
        titleText.fontStyle = FontStyle.Bold;
        titleText.color = new Color(0.9f, 0.85f, 1f);
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.text = "TOUCH SPELL OPTIONS";

        GameObject bodyObj = new GameObject("BodyText");
        bodyObj.transform.SetParent(dialog.transform, false);
        RectTransform bodyRT = bodyObj.AddComponent<RectTransform>();
        bodyRT.anchorMin = new Vector2(0.08f, 0.36f);
        bodyRT.anchorMax = new Vector2(0.92f, 0.78f);
        bodyRT.offsetMin = Vector2.zero;
        bodyRT.offsetMax = Vector2.zero;

        Text bodyText = bodyObj.AddComponent<Text>();
        bodyText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (bodyText.font == null) bodyText.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        bodyText.fontSize = 15;
        bodyText.alignment = TextAnchor.MiddleCenter;
        bodyText.color = Color.white;
        bodyText.text = $"You are casting: {spell.Name}\n\nHow do you want to cast this spell?";

        Button castNowBtn = CreateTouchPromptButton(dialog, "CastNow", "Cast Now", new Vector2(0.08f, 0.08f), new Vector2(0.46f, 0.28f), new Color(0.2f, 0.45f, 0.25f, 1f));
        castNowBtn.onClick.AddListener(() =>
        {
            HideTouchSpellPrompt();
            onCastNow?.Invoke();
        });

        Button dischargeBtn = CreateTouchPromptButton(dialog, "DischargeLater", "Discharge Later", new Vector2(0.54f, 0.08f), new Vector2(0.92f, 0.28f), new Color(0.35f, 0.2f, 0.55f, 1f));
        dischargeBtn.onClick.AddListener(() =>
        {
            HideTouchSpellPrompt();
            onDischargeLater?.Invoke();
        });

        Button cancelBtn = CreateTouchPromptButton(dialog, "Cancel", "Cancel", new Vector2(0.38f, 0.01f), new Vector2(0.62f, 0.08f), new Color(0.45f, 0.2f, 0.2f, 1f));
        cancelBtn.onClick.AddListener(() =>
        {
            HideTouchSpellPrompt();
            onCancel?.Invoke();
        });
    }

    public void HideTouchSpellPrompt()
    {
        if (_touchSpellPromptPanel != null)
        {
            Destroy(_touchSpellPromptPanel);
            _touchSpellPromptPanel = null;
        }
    }
    // ========================================================================
    // SUMMON CREATURE SELECTION PROMPT
    // ========================================================================

    public void ShowSummonCreatureSelection(
        string spellName,
        int spellLevel,
        List<int> availableListLevels,
        int defaultListLevel,
        System.Func<int, List<string>> getCreatureOptionsForLevel,
        System.Func<int, string> getCountRangeTextForLevel,
        string restrictionHint,
        System.Action<int, int> onSelect,
        System.Action onCancel)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowSummonCreatureSelection)); // S3 fallback (grouped AI turns step 10)
        HideSummonCreatureSelection();

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();
        if (canvas == null || availableListLevels == null || availableListLevels.Count == 0)
        {
            onCancel?.Invoke();
            return;
        }

        _summonSelectionPanel = new GameObject("SummonSelectionPanel");
        _summonSelectionPanel.transform.SetParent(canvas.transform, false);

        RectTransform panelRT = _summonSelectionPanel.AddComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;

        Image overlay = _summonSelectionPanel.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.75f);

        CanvasGroup cg = _summonSelectionPanel.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = true;
        cg.interactable = true;

        GameObject dialog = new GameObject("Dialog");
        dialog.transform.SetParent(_summonSelectionPanel.transform, false);
        RectTransform dialogRT = dialog.AddComponent<RectTransform>();
        dialogRT.anchorMin = new Vector2(0.2f, 0.12f);
        dialogRT.anchorMax = new Vector2(0.8f, 0.88f);
        dialogRT.offsetMin = Vector2.zero;
        dialogRT.offsetMax = Vector2.zero;

        Image dialogBg = dialog.AddComponent<Image>();
        dialogBg.color = new Color(0.12f, 0.12f, 0.2f, 0.97f);
        Outline outline = dialog.AddComponent<Outline>();
        outline.effectColor = new Color(0.62f, 0.55f, 1f, 1f);
        outline.effectDistance = new Vector2(2f, 2f);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 14);

        Text titleText = UIFactory.CreateLabel(dialog.transform,
            $"SUMMON MONSTER {SummonMonsterLists.ToRomanLevel(Mathf.Max(1, spellLevel))}",
            20,
            TextAnchor.MiddleCenter,
            new Color(0.92f, 0.88f, 1f),
            "Title",
            font);
        RectTransform titleRT = titleText.GetComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.05f, 0.91f);
        titleRT.anchorMax = new Vector2(0.95f, 0.985f);
        titleRT.offsetMin = Vector2.zero;
        titleRT.offsetMax = Vector2.zero;
        titleText.fontStyle = FontStyle.Bold;

        string headerText = string.IsNullOrWhiteSpace(restrictionHint)
            ? "Choose creature list level and creature type:"
            : $"Choose creature list level and creature type:\n<size=12><color=#9FD0FF>{restrictionHint}</color></size>";
        Text bodyText = UIFactory.CreateLabel(dialog.transform,
            headerText,
            13,
            TextAnchor.MiddleCenter,
            new Color(0.9f, 0.95f, 1f),
            "BodyText",
            font);
        RectTransform bodyRT = bodyText.GetComponent<RectTransform>();
        bodyRT.anchorMin = new Vector2(0.08f, 0.82f);
        bodyRT.anchorMax = new Vector2(0.92f, 0.9f);
        bodyRT.offsetMin = Vector2.zero;
        bodyRT.offsetMax = Vector2.zero;

        Text levelLabel = UIFactory.CreateLabel(dialog.transform,
            "Select Summon Monster Level:",
            14,
            TextAnchor.MiddleLeft,
            new Color(0.86f, 0.9f, 1f),
            "LevelLabel",
            font);
        RectTransform levelLabelRT = levelLabel.GetComponent<RectTransform>();
        levelLabelRT.anchorMin = new Vector2(0.08f, 0.74f);
        levelLabelRT.anchorMax = new Vector2(0.45f, 0.8f);
        levelLabelRT.offsetMin = Vector2.zero;
        levelLabelRT.offsetMax = Vector2.zero;
        levelLabel.fontStyle = FontStyle.Bold;

        Text selectedLevelText = UIFactory.CreateLabel(dialog.transform,
            string.Empty,
            13,
            TextAnchor.MiddleLeft,
            new Color(0.83f, 0.92f, 1f),
            "SelectedLevel",
            font);
        RectTransform selectedLevelRT = selectedLevelText.GetComponent<RectTransform>();
        selectedLevelRT.anchorMin = new Vector2(0.08f, 0.67f);
        selectedLevelRT.anchorMax = new Vector2(0.92f, 0.73f);
        selectedLevelRT.offsetMin = Vector2.zero;
        selectedLevelRT.offsetMax = Vector2.zero;

        Text countInfoText = UIFactory.CreateLabel(dialog.transform,
            string.Empty,
            13,
            TextAnchor.MiddleLeft,
            new Color(0.95f, 0.93f, 0.72f),
            "CountInfo",
            font);
        RectTransform countInfoRT = countInfoText.GetComponent<RectTransform>();
        countInfoRT.anchorMin = new Vector2(0.08f, 0.61f);
        countInfoRT.anchorMax = new Vector2(0.92f, 0.67f);
        countInfoRT.offsetMin = Vector2.zero;
        countInfoRT.offsetMax = Vector2.zero;

        GameObject optionsAnchor = new GameObject("OptionsAnchor");
        optionsAnchor.transform.SetParent(dialog.transform, false);
        RectTransform optionsRT = optionsAnchor.AddComponent<RectTransform>();
        optionsRT.anchorMin = new Vector2(0.08f, 0.14f);
        optionsRT.anchorMax = new Vector2(0.92f, 0.59f);
        optionsRT.offsetMin = Vector2.zero;
        optionsRT.offsetMax = Vector2.zero;

        int selectedListLevel = availableListLevels.Contains(defaultListLevel)
            ? defaultListLevel
            : availableListLevels[availableListLevels.Count - 1];

        List<Dropdown.OptionData> dropdownOptions = new List<Dropdown.OptionData>(availableListLevels.Count);
        for (int i = 0; i < availableListLevels.Count; i++)
            dropdownOptions.Add(new Dropdown.OptionData(SummonMonsterLists.ToRomanLevel(availableListLevels[i])));

        Dropdown levelDropdown = CreateSimpleDropdown(dialog.transform,
            "SummonListLevelDropdown",
            new Vector2(0.48f, 0.742f),
            new Vector2(0.92f, 0.802f),
            dropdownOptions,
            Mathf.Max(0, availableListLevels.IndexOf(selectedListLevel)),
            font);

        void RefreshSelectionPanel()
        {
            selectedLevelText.text = $"Currently selected: Level {SummonMonsterLists.ToRomanLevel(selectedListLevel)}";
            string countRangeText = getCountRangeTextForLevel != null
                ? getCountRangeTextForLevel(selectedListLevel)
                : "1 creature";
            countInfoText.text = $"Creatures summoned: {countRangeText}";

            for (int i = optionsRT.childCount - 1; i >= 0; i--)
                Destroy(optionsRT.GetChild(i).gameObject);

            List<string> creatureOptions = getCreatureOptionsForLevel != null
                ? getCreatureOptionsForLevel(selectedListLevel)
                : null;

            if (creatureOptions == null || creatureOptions.Count == 0)
            {
                Text emptyText = UIFactory.CreateLabel(optionsRT,
                    "No creatures available for this list level.",
                    14,
                    TextAnchor.MiddleCenter,
                    new Color(0.88f, 0.7f, 0.7f),
                    "NoSummonOptions",
                    font);
                RectTransform emptyRT = emptyText.GetComponent<RectTransform>();
                emptyRT.anchorMin = Vector2.zero;
                emptyRT.anchorMax = Vector2.one;
                emptyRT.offsetMin = Vector2.zero;
                emptyRT.offsetMax = Vector2.zero;
                return;
            }

            float top = 1f;
            float step = 1f / Mathf.Max(1, creatureOptions.Count);
            for (int i = 0; i < creatureOptions.Count; i++)
            {
                int capturedIndex = i;
                float yMax = top - (step * i);
                float yMin = yMax - (step * 0.82f);

                Button optionBtn = CreateTouchPromptButton(
                    optionsAnchor,
                    $"Option_{i}",
                    creatureOptions[i],
                    new Vector2(0.02f, yMin),
                    new Vector2(0.98f, yMax),
                    new Color(0.28f, 0.26f, 0.58f, 1f));

                optionBtn.onClick.AddListener(() =>
                {
                    HideSummonCreatureSelection();
                    onSelect?.Invoke(selectedListLevel, capturedIndex);
                });
            }
        }

        if (levelDropdown != null)
        {
            levelDropdown.onValueChanged.RemoveAllListeners();
            levelDropdown.onValueChanged.AddListener(value =>
            {
                if (value >= 0 && value < availableListLevels.Count)
                {
                    selectedListLevel = availableListLevels[value];
                    RefreshSelectionPanel();
                }
            });
        }

        RefreshSelectionPanel();

        Button cancelBtn = CreateTouchPromptButton(dialog, "Cancel", "Cancel",
            new Vector2(0.35f, 0.04f), new Vector2(0.65f, 0.11f),
            new Color(0.45f, 0.2f, 0.2f, 1f));
        cancelBtn.onClick.AddListener(() =>
        {
            HideSummonCreatureSelection();
            onCancel?.Invoke();
        });
    }

    private Dropdown CreateSimpleDropdown(
        Transform parent,
        string name,
        Vector2 anchorMin,
        Vector2 anchorMax,
        List<Dropdown.OptionData> options,
        int defaultIndex,
        Font font)
    {
        GameObject dropdownObj = new GameObject(name);
        dropdownObj.transform.SetParent(parent, false);

        RectTransform ddRT = dropdownObj.AddComponent<RectTransform>();
        ddRT.anchorMin = anchorMin;
        ddRT.anchorMax = anchorMax;
        ddRT.offsetMin = Vector2.zero;
        ddRT.offsetMax = Vector2.zero;

        Image ddBG = dropdownObj.AddComponent<Image>();
        ddBG.color = new Color(0.15f, 0.15f, 0.25f, 1f);

        Dropdown dropdown = dropdownObj.AddComponent<Dropdown>();

        GameObject labelGO = new GameObject("Label");
        labelGO.transform.SetParent(dropdownObj.transform, false);
        RectTransform labelRT = labelGO.AddComponent<RectTransform>();
        labelRT.anchorMin = Vector2.zero;
        labelRT.anchorMax = Vector2.one;
        labelRT.offsetMin = new Vector2(8, 2);
        labelRT.offsetMax = new Vector2(-28, -2);
        Text labelText = labelGO.AddComponent<Text>();
        labelText.font = font;
        labelText.fontSize = 14;
        labelText.color = Color.white;
        labelText.alignment = TextAnchor.MiddleLeft;

        GameObject arrowGO = new GameObject("Arrow");
        arrowGO.transform.SetParent(dropdownObj.transform, false);
        RectTransform arrowRT = arrowGO.AddComponent<RectTransform>();
        arrowRT.anchorMin = new Vector2(1, 0);
        arrowRT.anchorMax = new Vector2(1, 1);
        arrowRT.pivot = new Vector2(1, 0.5f);
        arrowRT.anchoredPosition = new Vector2(-4, 0);
        arrowRT.sizeDelta = new Vector2(20, 0);
        Text arrowText = arrowGO.AddComponent<Text>();
        arrowText.font = font;
        arrowText.fontSize = 14;
        arrowText.color = new Color(0.7f, 0.7f, 0.9f);
        arrowText.text = "▼";
        arrowText.alignment = TextAnchor.MiddleCenter;

        GameObject templateGO = new GameObject("Template");
        templateGO.transform.SetParent(dropdownObj.transform, false);
        RectTransform tempRT = templateGO.AddComponent<RectTransform>();
        tempRT.anchorMin = new Vector2(0, 0);
        tempRT.anchorMax = new Vector2(1, 0);
        tempRT.pivot = new Vector2(0.5f, 1);
        tempRT.anchoredPosition = Vector2.zero;
        tempRT.sizeDelta = new Vector2(0, 200);
        Image tempImg = templateGO.AddComponent<Image>();
        tempImg.color = new Color(0.12f, 0.12f, 0.2f, 0.98f);
        ScrollRect tempScroll = templateGO.AddComponent<ScrollRect>();

        GameObject tempVP = new GameObject("Viewport");
        tempVP.transform.SetParent(templateGO.transform, false);
        RectTransform vpRT = tempVP.AddComponent<RectTransform>();
        vpRT.anchorMin = Vector2.zero;
        vpRT.anchorMax = Vector2.one;
        vpRT.offsetMin = Vector2.zero;
        vpRT.offsetMax = Vector2.zero;
        tempVP.AddComponent<Image>().color = Color.white;
        tempVP.AddComponent<Mask>().showMaskGraphic = false;
        tempScroll.viewport = vpRT;

        GameObject tempContent = new GameObject("Content");
        tempContent.transform.SetParent(tempVP.transform, false);
        RectTransform tcRT = tempContent.AddComponent<RectTransform>();
        tcRT.anchorMin = new Vector2(0, 1);
        tcRT.anchorMax = new Vector2(1, 1);
        tcRT.pivot = new Vector2(0.5f, 1);
        tcRT.anchoredPosition = Vector2.zero;
        tcRT.sizeDelta = new Vector2(0, 28);
        tempScroll.content = tcRT;

        GameObject itemGO = new GameObject("Item");
        itemGO.transform.SetParent(tempContent.transform, false);
        RectTransform itemRT = itemGO.AddComponent<RectTransform>();
        itemRT.anchorMin = new Vector2(0, 0.5f);
        itemRT.anchorMax = new Vector2(1, 0.5f);
        itemRT.sizeDelta = new Vector2(0, 28);
        Toggle itemToggle = itemGO.AddComponent<Toggle>();

        GameObject itemBG = new GameObject("Item Background");
        itemBG.transform.SetParent(itemGO.transform, false);
        RectTransform ibRT = itemBG.AddComponent<RectTransform>();
        ibRT.anchorMin = Vector2.zero;
        ibRT.anchorMax = Vector2.one;
        ibRT.offsetMin = Vector2.zero;
        ibRT.offsetMax = Vector2.zero;
        Image ibImg = itemBG.AddComponent<Image>();
        ibImg.color = new Color(0.15f, 0.15f, 0.25f, 1f);

        GameObject itemCheck = new GameObject("Item Checkmark");
        itemCheck.transform.SetParent(itemBG.transform, false);
        RectTransform icRT = itemCheck.AddComponent<RectTransform>();
        icRT.anchorMin = new Vector2(0, 0);
        icRT.anchorMax = new Vector2(0, 1);
        icRT.pivot = new Vector2(0, 0.5f);
        icRT.anchoredPosition = new Vector2(4, 0);
        icRT.sizeDelta = new Vector2(20, 0);
        Image icImg = itemCheck.AddComponent<Image>();
        icImg.color = new Color(0.3f, 0.8f, 0.3f);

        GameObject itemLabel = new GameObject("Item Label");
        itemLabel.transform.SetParent(itemGO.transform, false);
        RectTransform ilRT = itemLabel.AddComponent<RectTransform>();
        ilRT.anchorMin = Vector2.zero;
        ilRT.anchorMax = Vector2.one;
        ilRT.offsetMin = new Vector2(28, 2);
        ilRT.offsetMax = new Vector2(-4, -2);
        Text ilText = itemLabel.AddComponent<Text>();
        ilText.font = font;
        ilText.fontSize = 14;
        ilText.color = Color.white;
        ilText.alignment = TextAnchor.MiddleLeft;

        itemToggle.targetGraphic = ibImg;
        itemToggle.graphic = icImg;
        itemToggle.isOn = false;

        templateGO.SetActive(false);

        dropdown.targetGraphic = ddBG;
        dropdown.template = tempRT;
        dropdown.captionText = labelText;
        dropdown.itemText = ilText;
        dropdown.options = options ?? new List<Dropdown.OptionData>();
        dropdown.value = Mathf.Clamp(defaultIndex, 0, Mathf.Max(0, dropdown.options.Count - 1));
        dropdown.RefreshShownValue();

        return dropdown;
    }

    // ========================================================================
    // ========================================================================
    // SUMMON CONTEXT MENU
    // ========================================================================

    public void ShowSummonContextMenu(
        CharacterController summon,
        int remainingRounds,
        int totalRounds,
        SummonCommand currentCommand,
        System.Action onAttackNearest,
        System.Action onProtectCaster,
        System.Action onDismiss)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowSummonContextMenu)); // S3 fallback (grouped AI turns step 10)
        HideSummonContextMenu();

        if (summon == null || summon.Stats == null)
            return;

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
            return;

        _summonContextMenuRoot = new GameObject("SummonContextMenuRoot");
        _summonContextMenuRoot.transform.SetParent(canvas.transform, false);

        RectTransform rootRT = _summonContextMenuRoot.AddComponent<RectTransform>();
        rootRT.anchorMin = Vector2.zero;
        rootRT.anchorMax = Vector2.one;
        rootRT.offsetMin = Vector2.zero;
        rootRT.offsetMax = Vector2.zero;

        Image rootBg = _summonContextMenuRoot.AddComponent<Image>();
        rootBg.color = new Color(0f, 0f, 0f, 0.02f);

        Button clickOutsideBtn = _summonContextMenuRoot.AddComponent<Button>();
        clickOutsideBtn.transition = Selectable.Transition.None;
        clickOutsideBtn.onClick.AddListener(HideSummonContextMenu);

        GameObject panel = new GameObject("SummonContextMenuPanel");
        panel.transform.SetParent(_summonContextMenuRoot.transform, false);

        RectTransform panelRT = panel.AddComponent<RectTransform>();
        panelRT.pivot = new Vector2(0f, 1f);
        panelRT.anchorMin = new Vector2(0.5f, 0.5f);
        panelRT.anchorMax = new Vector2(0.5f, 0.5f);

        const float menuWidth = 300f;
        const float menuHeight = 260f;
        const float edgeMargin = 10f;
        panelRT.sizeDelta = new Vector2(menuWidth, menuHeight);

        RectTransform canvasRect = canvas.transform as RectTransform;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Camera worldCamera = uiCamera != null ? uiCamera : Camera.main;

        Vector3 summonWorldPos = summon.transform.position;
        Vector3 summonScreenPos = worldCamera != null
            ? worldCamera.WorldToScreenPoint(summonWorldPos)
            : new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);

        if (summonScreenPos.z < 0f)
        {
            summonScreenPos = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
        }

        Vector2 offset = new Vector2(100f, 50f);

        if (summonScreenPos.x + menuWidth + offset.x > Screen.width - edgeMargin)
            offset.x = -menuWidth - 20f;

        if (summonScreenPos.y + menuHeight + offset.y > Screen.height - edgeMargin)
            offset.y = -menuHeight - 20f;

        if (summonScreenPos.x + offset.x < edgeMargin)
            offset.x = 20f;

        if (summonScreenPos.y + offset.y < edgeMargin)
            offset.y = 20f;

        Vector2 menuScreenPos = new Vector2(summonScreenPos.x + offset.x, summonScreenPos.y + offset.y);
        menuScreenPos.x = Mathf.Clamp(menuScreenPos.x, edgeMargin, Screen.width - menuWidth - edgeMargin);
        menuScreenPos.y = Mathf.Clamp(menuScreenPos.y, edgeMargin, Screen.height - edgeMargin);

        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, menuScreenPos, uiCamera, out Vector2 localPoint);

        float minX = canvasRect.rect.xMin + edgeMargin;
        float maxX = canvasRect.rect.xMax - menuWidth - edgeMargin;
        float minY = canvasRect.rect.yMin + menuHeight + edgeMargin;
        float maxY = canvasRect.rect.yMax - edgeMargin;

        panelRT.anchoredPosition = new Vector2(
            Mathf.Clamp(localPoint.x, minX, maxX),
            Mathf.Clamp(localPoint.y, minY, maxY));

        Image panelBg = panel.AddComponent<Image>();
        panelBg.color = new Color(0.08f, 0.1f, 0.16f, 0.96f);
        Outline outline = panel.AddComponent<Outline>();
        outline.effectColor = new Color(0.38f, 0.72f, 1f, 0.9f);
        outline.effectDistance = new Vector2(1.5f, 1.5f);

        VerticalLayoutGroup vlg = panel.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(10, 10, 10, 10);
        vlg.spacing = 6f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        string roundsWord = remainingRounds == 1 ? "round" : "rounds";
        string cmdDesc = currentCommand != null ? currentCommand.Description : SummonCommand.AttackNearest().Description;

        Text header = CreateMenuText(panel, "Header",
            $"{summon.Stats.CharacterName} [S]\nHP: {summon.Stats.CurrentHP}/{Mathf.Max(1, summon.Stats.TotalMaxHP)}  AC: {summon.Stats.ArmorClass}\nDuration: {remainingRounds}/{Mathf.Max(1, totalRounds)} {roundsWord}\nCurrent: {cmdDesc}",
            12,
            FontStyle.Bold,
            new Color(0.92f, 0.97f, 1f, 1f),
            TextAnchor.MiddleLeft);
        var headerLE = header.gameObject.AddComponent<LayoutElement>();
        headerLE.preferredHeight = 78f;

        Text cmdLabel = CreateMenuText(panel, "CommandLabel", "COMMANDS", 11, FontStyle.Bold,
            new Color(0.7f, 0.88f, 1f, 1f), TextAnchor.MiddleLeft);
        var cmdLE = cmdLabel.gameObject.AddComponent<LayoutElement>();
        cmdLE.preferredHeight = 16f;

        string attackLabel = currentCommand != null && currentCommand.Type == SummonCommandType.AttackNearest
            ? "Attack Nearest Enemy ✓"
            : "Attack Nearest Enemy";
        Button attackBtn = CreateContextMenuButton(panel, attackLabel, new Color(0.18f, 0.33f, 0.5f, 1f));
        attackBtn.onClick.AddListener(() =>
        {
            HideSummonContextMenu();
            onAttackNearest?.Invoke();
        });

        string protectLabel = currentCommand != null && currentCommand.Type == SummonCommandType.ProtectCaster
            ? "Protect Me ✓"
            : "Protect Me";
        Button protectBtn = CreateContextMenuButton(panel, protectLabel, new Color(0.18f, 0.4f, 0.32f, 1f));
        protectBtn.onClick.AddListener(() =>
        {
            HideSummonContextMenu();
            onProtectCaster?.Invoke();
        });

        Button dismissBtn = CreateContextMenuButton(panel, "Dismiss Summon", new Color(0.45f, 0.2f, 0.2f, 1f));
        dismissBtn.onClick.AddListener(() =>
        {
            HideSummonContextMenu();
            onDismiss?.Invoke();
        });

        Button cancelBtn = CreateContextMenuButton(panel, "Cancel", new Color(0.22f, 0.22f, 0.28f, 1f));
        cancelBtn.onClick.AddListener(HideSummonContextMenu);
    }

    public void HideSummonContextMenu()
    {
        if (_summonContextMenuRoot != null)
        {
            Destroy(_summonContextMenuRoot);
            _summonContextMenuRoot = null;
        }
    }

    private Text CreateMenuText(GameObject parent, string name, string textValue, int fontSize, FontStyle fontStyle, Color color, TextAnchor align)
    {
        Text txt = UIFactory.CreateLabel(parent.transform, textValue, fontSize, align, color, name, UIFactory.GetDefaultFont());
        txt.fontStyle = fontStyle;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        return txt;
    }

    private Button CreateContextMenuButton(GameObject parent, string label, Color bgColor)
    {
        Button btn = UIFactory.CreateButton(
            parent.transform,
            label,
            null,
            new Vector2(0f, 30f),
            bgColor,
            $"CtxBtn_{label}",
            UIFactory.GetDefaultFont(),
            13,
            new Color(0.94f, 0.97f, 1f, 1f));

        UIFactory.ApplyEnhancedCombatButtonStyle(btn, bgColor);

        LayoutElement le = btn.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 30f;

        Text txt = btn.transform.Find("Text")?.GetComponent<Text>();
        if (txt != null)
        {
            txt.alignment = TextAnchor.MiddleLeft;
            RectTransform txtRT = txt.GetComponent<RectTransform>();
            txtRT.offsetMin = new Vector2(8f, 0f);
            txtRT.offsetMax = new Vector2(-8f, 0f);
        }

        return btn;
    }

    /// <summary>
    /// Backward-compatible helper that now routes through the unified AoO prompt.
    /// callback(true) = cast defensively, callback(false) = cast normally.
    /// </summary>
    public void ShowCastDefensivelyPrompt(
        CharacterController caster,
        SpellData spell,
        List<CharacterController> threateningEnemies,
        System.Action<bool> callback)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowCastDefensivelyPrompt)); // S3 fallback (grouped AI turns step 10)
        int defensiveDC = 15 + (spell != null ? spell.SpellLevel : 0);
        int concentrationBonus = (caster != null && caster.Stats != null)
            ? caster.Stats.GetSpellcastingConcentrationBonus(includeCombatCasting: true)
            : 0;
        int requiredRoll = defensiveDC - concentrationBonus;
        float successChance = Mathf.Clamp((21 - requiredRoll) / 20f * 100f, 5f, 95f);

        var info = new AoOProvokingActionInfo
        {
            ActionType = AoOProvokingAction.CastSpell,
            ActionName = spell != null ? $"CAST {spell.Name.ToUpper()}" : "CAST SPELL",
            ActionDescription = spell != null ? $"Casting {spell.Name}" : "Casting spell",
            Actor = caster,
            ThreateningEnemies = threateningEnemies ?? new List<CharacterController>(),
            Spell = spell,
            CastDefensivelyDC = defensiveDC,
            ConcentrationBonus = concentrationBonus,
            SuccessChance = successChance,
            OnCastDefensively = () => callback?.Invoke(true),
            OnProceed = () => callback?.Invoke(false),
            OnCancel = () => callback?.Invoke(false)
        };

        ShowAoOConfirmationPrompt(info);
    }
    /// <summary>
    /// A confirmation dialog (an Interactive-class call, grouped AI turns S3, step 10; design choice C3): a presentation
    /// boundary, then the show. The caller's flags are set before the call, as before (the counter-trip, overrun-response
    /// and escape-opposition prompts: the rules poll them, so they wait for the answer whenever the dialog opens). Asked for
    /// while a group holds or the playback is behind (a defender prompt to a player-run creature inside a group), it closes
    /// the group (TurnControl.PromptOpened) and is an interactive barrier: it opens when the playback has played every
    /// earlier beat. Otherwise it shows at once. <see cref="HideConfirmationDialog"/> drops a dialog still queued.
    /// </summary>
    public void ShowConfirmationDialog(string title, string message,
        string confirmLabel, string cancelLabel,
        System.Action onConfirm, System.Action onCancel)
    {
        CombatPresentation.Boundary(PresentationBoundary.Interactive);
        if (CombatPresentation.Holding)
            TurnControl.PromptOpened();
        if (CombatPresentation.Queueing)
        {
            PresentationBeat beat = null;
            beat = new PresentationBeat
            {
                Kind = BeatKind.Interactive, Ui = this, Text = title,
                Show = () =>
                {
                    _queuedConfirmations.Remove(beat);
                    ApplyShowConfirmationDialog(title, message, confirmLabel, cancelLabel, onConfirm, onCancel);
                }
            };
            _queuedConfirmations.Add(beat);
            CombatPresentation.Enqueue(beat);
            return;
        }
        ApplyShowConfirmationDialog(title, message, confirmLabel, cancelLabel, onConfirm, onCancel);
    }

    // The confirmation dialogs the playback has not opened yet (S3), in queue order, so a hide can drop them.
    private readonly List<PresentationBeat> _queuedConfirmations = new List<PresentationBeat>();

    private void ApplyShowConfirmationDialog(string title, string message,
        string confirmLabel, string cancelLabel,
        System.Action onConfirm, System.Action onCancel)
    {
        if (PresentationTrace.Recording)
            PresentationTrace.Applied("interactive", "confirm: " + title);
        if (_confirmationPanel != null)
            Destroy(_confirmationPanel);

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            onCancel?.Invoke();
            return;
        }

        _confirmationPanel = new GameObject("ConfirmationPanel");
        _confirmationPanel.transform.SetParent(canvas.transform, false);
        RectTransform panelRT = _confirmationPanel.AddComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;

        Image overlay = _confirmationPanel.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.72f);

        GameObject dialog = new GameObject("Dialog");
        dialog.transform.SetParent(_confirmationPanel.transform, false);
        RectTransform dialogRT = dialog.AddComponent<RectTransform>();
        dialogRT.anchorMin = new Vector2(0.33f, 0.37f);
        dialogRT.anchorMax = new Vector2(0.67f, 0.63f);
        dialogRT.offsetMin = Vector2.zero;
        dialogRT.offsetMax = Vector2.zero;

        Image dialogBg = dialog.AddComponent<Image>();
        dialogBg.color = new Color(0.15f, 0.14f, 0.2f, 0.96f);
        Outline dialogOutline = dialog.AddComponent<Outline>();
        dialogOutline.effectColor = new Color(0.7f, 0.7f, 0.95f, 1f);
        dialogOutline.effectDistance = new Vector2(2f, 2f);

        GameObject titleObj = new GameObject("Title");
        titleObj.transform.SetParent(dialog.transform, false);
        RectTransform titleRT = titleObj.AddComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.06f, 0.72f);
        titleRT.anchorMax = new Vector2(0.94f, 0.95f);
        titleRT.offsetMin = Vector2.zero;
        titleRT.offsetMax = Vector2.zero;

        Text titleText = titleObj.AddComponent<Text>();
        titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (titleText.font == null) titleText.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        titleText.fontSize = 16;
        titleText.fontStyle = FontStyle.Bold;
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.color = new Color(0.94f, 0.92f, 1f, 1f);
        titleText.text = title;

        GameObject bodyObj = new GameObject("Body");
        bodyObj.transform.SetParent(dialog.transform, false);
        RectTransform bodyRT = bodyObj.AddComponent<RectTransform>();
        bodyRT.anchorMin = new Vector2(0.08f, 0.4f);
        bodyRT.anchorMax = new Vector2(0.92f, 0.72f);
        bodyRT.offsetMin = Vector2.zero;
        bodyRT.offsetMax = Vector2.zero;

        Text bodyText = bodyObj.AddComponent<Text>();
        bodyText.font = titleText.font;
        bodyText.fontSize = 13;
        bodyText.alignment = TextAnchor.MiddleCenter;
        bodyText.color = new Color(0.9f, 0.95f, 1f, 1f);
        bodyText.text = message;

        Button confirmBtn = CreateTouchPromptButton(dialog, "Confirm", string.IsNullOrEmpty(confirmLabel) ? "Confirm" : confirmLabel,
            new Vector2(0.1f, 0.1f), new Vector2(0.45f, 0.28f), new Color(0.2f, 0.45f, 0.25f, 1f));
        confirmBtn.onClick.AddListener(() =>
        {
            if (_confirmationPanel != null) Destroy(_confirmationPanel);
            _confirmationPanel = null;
            onConfirm?.Invoke();
        });

        Button cancelBtn = CreateTouchPromptButton(dialog, "Cancel", string.IsNullOrEmpty(cancelLabel) ? "Cancel" : cancelLabel,
            new Vector2(0.55f, 0.1f), new Vector2(0.9f, 0.28f), new Color(0.45f, 0.2f, 0.2f, 1f));
        cancelBtn.onClick.AddListener(() =>
        {
            if (_confirmationPanel != null) Destroy(_confirmationPanel);
            _confirmationPanel = null;
            onCancel?.Invoke();
        });
    }

    /// <summary>
    /// Closes the open confirmation dialog without running either callback (the caller answers it itself); a dialog still
    /// queued for the playback (S3) is dropped (every one still queued), so it never opens after its prompt was closed.
    /// </summary>
    public void HideConfirmationDialog()
    {
        // A dropped beat keeps its place in the queue with no Show (CombatPresentation.HasPendingInteractive skips it).
        foreach (PresentationBeat queued in _queuedConfirmations)
            queued.Show = null;
        _queuedConfirmations.Clear();
        if (_confirmationPanel != null)
            Destroy(_confirmationPanel);
        _confirmationPanel = null;
    }

    private GameObject _defeatPanel;

    /// <summary>True while the defeat screen is open.</summary>
    public bool IsDefeatPanelOpen => _defeatPanel != null;

    /// <summary>
    /// The defeat screen (CORE-001), built like <see cref="ShowConfirmationDialog"/>: a full-screen overlay with a
    /// title, a message and two buttons, New Party (<paramref name="onNewParty"/>) and Quit (<paramref name="onQuit"/>).
    /// Each button closes the panel before running its callback.
    /// </summary>
    public void ShowDefeatPanel(string title, string message, System.Action onNewParty, System.Action onQuit)
    {
        CombatPresentation.Boundary(PresentationBoundary.Interactive);
        if (CombatPresentation.Queueing)
        {
            CombatPresentation.Enqueue(new PresentationBeat
            {
                Kind = BeatKind.Interactive, Ui = this, Text = title,
                Show = () => ApplyShowDefeatPanel(title, message, onNewParty, onQuit)
            });
            return;
        }
        ApplyShowDefeatPanel(title, message, onNewParty, onQuit);
    }

    private void ApplyShowDefeatPanel(string title, string message, System.Action onNewParty, System.Action onQuit)
    {
        if (PresentationTrace.Recording)
            PresentationTrace.Applied("interactive", "defeat: " + title);
        HideDefeatPanel();

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogWarning("[CombatUI] No canvas for the defeat panel.");
            return;
        }

        _defeatPanel = new GameObject("DefeatPanel");
        _defeatPanel.transform.SetParent(canvas.transform, false);
        _defeatPanel.transform.SetAsLastSibling();
        RectTransform panelRT = _defeatPanel.AddComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;

        Image overlay = _defeatPanel.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.8f);

        GameObject dialog = new GameObject("Dialog");
        dialog.transform.SetParent(_defeatPanel.transform, false);
        RectTransform dialogRT = dialog.AddComponent<RectTransform>();
        dialogRT.anchorMin = new Vector2(0.32f, 0.35f);
        dialogRT.anchorMax = new Vector2(0.68f, 0.65f);
        dialogRT.offsetMin = Vector2.zero;
        dialogRT.offsetMax = Vector2.zero;

        Image dialogBg = dialog.AddComponent<Image>();
        dialogBg.color = new Color(0.18f, 0.1f, 0.12f, 0.97f);
        Outline dialogOutline = dialog.AddComponent<Outline>();
        dialogOutline.effectColor = new Color(0.85f, 0.35f, 0.35f, 1f);
        dialogOutline.effectDistance = new Vector2(2f, 2f);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 14);

        GameObject titleObj = new GameObject("Title");
        titleObj.transform.SetParent(dialog.transform, false);
        RectTransform titleRT = titleObj.AddComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.06f, 0.7f);
        titleRT.anchorMax = new Vector2(0.94f, 0.95f);
        titleRT.offsetMin = Vector2.zero;
        titleRT.offsetMax = Vector2.zero;
        Text titleText = titleObj.AddComponent<Text>();
        titleText.font = font;
        titleText.fontSize = 26;
        titleText.fontStyle = FontStyle.Bold;
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.color = new Color(1f, 0.55f, 0.5f, 1f);
        titleText.text = title;

        GameObject bodyObj = new GameObject("Body");
        bodyObj.transform.SetParent(dialog.transform, false);
        RectTransform bodyRT = bodyObj.AddComponent<RectTransform>();
        bodyRT.anchorMin = new Vector2(0.08f, 0.38f);
        bodyRT.anchorMax = new Vector2(0.92f, 0.7f);
        bodyRT.offsetMin = Vector2.zero;
        bodyRT.offsetMax = Vector2.zero;
        Text bodyText = bodyObj.AddComponent<Text>();
        bodyText.font = font;
        bodyText.fontSize = 14;
        bodyText.alignment = TextAnchor.MiddleCenter;
        bodyText.color = new Color(0.95f, 0.9f, 0.9f, 1f);
        bodyText.text = message;

        Button newPartyBtn = CreateTouchPromptButton(dialog, "NewParty", "New Party",
            new Vector2(0.1f, 0.1f), new Vector2(0.45f, 0.3f), new Color(0.2f, 0.45f, 0.25f, 1f));
        newPartyBtn.onClick.AddListener(() =>
        {
            HideDefeatPanel();
            onNewParty?.Invoke();
        });

        Button quitBtn = CreateTouchPromptButton(dialog, "Quit", "Quit",
            new Vector2(0.55f, 0.1f), new Vector2(0.9f, 0.3f), new Color(0.45f, 0.2f, 0.2f, 1f));
        quitBtn.onClick.AddListener(() =>
        {
            HideDefeatPanel();
            onQuit?.Invoke();
        });
    }

    /// <summary>Closes the defeat screen without running either callback.</summary>
    public void HideDefeatPanel()
    {
        if (_defeatPanel != null)
            Destroy(_defeatPanel);
        _defeatPanel = null;
    }

    public void HideSummonCreatureSelection()
    {
        if (_summonSelectionPanel != null)
        {
            Destroy(_summonSelectionPanel);
            _summonSelectionPanel = null;
        }
    }

    private Sprite _defaultWhiteSprite;

    private Sprite GetOrCreateDefaultSprite()
    {
        if (_defaultWhiteSprite != null)
            return _defaultWhiteSprite;

        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            name = "AidUI_DefaultWhiteTexture"
        };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();

        _defaultWhiteSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, 1f, 1f),
            new Vector2(0.5f, 0.5f),
            100f);
        _defaultWhiteSprite.name = "AidUI_DefaultWhiteSprite";

        Debug.Log("[AidUI] Created default white sprite programmatically");

        return _defaultWhiteSprite;
    }

    private Sprite GetDefaultUISprite()
    {
        return GetOrCreateDefaultSprite();
    }

    private void EnsureVisibleImage(Image image, Color fallbackColor, string contextLabel)
    {
        if (image == null)
        {
            Debug.LogWarning($"[AidUI] Missing Image component for {contextLabel}");
            return;
        }

        image.sprite = GetDefaultUISprite();
        image.type = Image.Type.Simple;
        image.color = fallbackColor;
        image.raycastTarget = true;

        Debug.Log($"[AidUI] {contextLabel} image -> sprite={(image.sprite != null)}, color={image.color}, raycastTarget={image.raycastTarget}");
    }

    private void LogAidSelectionButtonDiagnostics(GameObject buttonObject, string characterLabel)
    {
        if (buttonObject == null)
        {
            Debug.LogError($"[AidUI] Button object is null for '{characterLabel}'");
            return;
        }

        RectTransform rectTransform = buttonObject.GetComponent<RectTransform>();
        Image image = buttonObject.GetComponent<Image>();
        Text text = buttonObject.GetComponentInChildren<Text>();

        Debug.Log(
            $"[AidUI] Button diagnostics for '{characterLabel}' | " +
            $"activeInHierarchy={buttonObject.activeInHierarchy} | " +
            $"size={(rectTransform != null ? rectTransform.rect.size.ToString() : "<none>")} | " +
            $"anchoredPos={(rectTransform != null ? rectTransform.anchoredPosition.ToString() : "<none>")} | " +
            $"hasImage={(image != null)} | imageColor={(image != null ? image.color.ToString() : "<none>")} | hasSprite={(image != null && image.sprite != null)} | " +
            $"hasText={(text != null)} | text='{(text != null ? text.text : "<none>")}' | textColor={(text != null ? text.color.ToString() : "<none>")} | fontSize={(text != null ? text.fontSize : 0)}");
    }

    private void LogFullUIHierarchy(GameObject root, string context)
    {
        if (root == null)
        {
            Debug.LogWarning($"[AidUI][Hierarchy] {context} root is null");
            return;
        }

        Debug.Log($"[AidUI][Hierarchy] {context} - Full UI tree:");
        LogUIHierarchyRecursive(root.transform, 0);
    }

    private void LogUIHierarchyRecursive(Transform transformNode, int depth)
    {
        if (transformNode == null)
            return;

        string indent = new string(' ', depth * 2);

        RectTransform rectTransform = transformNode.GetComponent<RectTransform>();
        CanvasGroup canvasGroup = transformNode.GetComponent<CanvasGroup>();
        Image image = transformNode.GetComponent<Image>();
        Canvas canvas = transformNode.GetComponent<Canvas>();

        string info = $"{indent}├─ {transformNode.name}";
        info += $" | active={transformNode.gameObject.activeInHierarchy}";

        if (rectTransform != null)
        {
            info += $" | size={rectTransform.rect.width:F1}x{rectTransform.rect.height:F1}";
            info += $" | pos={rectTransform.anchoredPosition}";
        }

        if (canvasGroup != null)
        {
            info += $" | CGalpha={canvasGroup.alpha:F2}";
            info += $" | CGinteractable={canvasGroup.interactable}";
            info += $" | CGblockRay={canvasGroup.blocksRaycasts}";
        }

        if (image != null)
        {
            info += $" | Image(sprite={image.sprite != null}, color={image.color}, enabled={image.enabled})";
        }

        if (canvas != null)
        {
            info += $" | Canvas(renderMode={canvas.renderMode}, sortOrder={canvas.sortingOrder})";
        }

        Debug.Log($"[AidUI][Hierarchy] {info}");

        for (int i = 0; i < transformNode.childCount; i++)
        {
            LogUIHierarchyRecursive(transformNode.GetChild(i), depth + 1);
        }
    }

    private void ForceUIVisibility(GameObject root)
    {
        if (root == null)
        {
            Debug.LogWarning("[AidUI] ForceUIVisibility called with null root");
            return;
        }

        Debug.Log($"[AidUI] ForceUIVisibility on {root.name}");

        CanvasGroup[] canvasGroups = root.GetComponentsInChildren<CanvasGroup>(true);
        foreach (CanvasGroup group in canvasGroups)
        {
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            Debug.Log($"[AidUI] Forced CanvasGroup on {group.gameObject.name} to alpha=1");
        }

        Image[] images = root.GetComponentsInChildren<Image>(true);
        foreach (Image img in images)
        {
            img.enabled = true;
            if (img.color.a < 1f)
            {
                Color c = img.color;
                c.a = 1f;
                img.color = c;
                Debug.Log($"[AidUI] Forced Image on {img.gameObject.name} to alpha=1");
            }
        }

        Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
        foreach (Transform t in transforms)
        {
            if (!t.gameObject.activeSelf)
            {
                t.gameObject.SetActive(true);
                Debug.Log($"[AidUI] Forced {t.gameObject.name} to active");
            }
        }
    }

    private void VerifyCanvasSettings()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();

        if (canvas == null)
        {
            Debug.LogError("[AidUI] Canvas not found!");
            return;
        }

        Debug.Log("[AidUI] Canvas settings:");
        Debug.Log($"[AidUI]   renderMode: {canvas.renderMode}");
        Debug.Log($"[AidUI]   sortingOrder: {canvas.sortingOrder}");
        Debug.Log($"[AidUI]   worldCamera: {canvas.worldCamera}");
        Debug.Log($"[AidUI]   pixelPerfect: {canvas.pixelPerfect}");

        CanvasScaler canvasScaler = canvas.GetComponent<CanvasScaler>();
        if (canvasScaler != null)
        {
            Debug.Log($"[AidUI]   scaleMode: {canvasScaler.uiScaleMode}");
            Debug.Log($"[AidUI]   referenceResolution: {canvasScaler.referenceResolution}");
            Debug.Log($"[AidUI]   scaleFactor: {canvasScaler.scaleFactor}");
        }

        GraphicRaycaster graphicRaycaster = canvas.GetComponent<GraphicRaycaster>();
        if (graphicRaycaster != null)
            Debug.Log($"[AidUI]   raycaster enabled: {graphicRaycaster.enabled}");
    }

    public void ShowPickUpItemSelection(
        string actorName,
        List<string> itemOptions,
        System.Action<int> onSelect,
        System.Action onCancel,
        string titleOverride = null,
        string bodyOverride = null,
        Color? optionButtonColorOverride = null)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowPickUpItemSelection)); // S3 fallback (grouped AI turns step 10)
        Debug.Log("[AidUI] ========== ShowPickUpItemSelection START ==========");
        Debug.Log($"[AidUI] ShowPickUpItemSelection called | actor='{actorName}' | options={(itemOptions != null ? itemOptions.Count : 0)} | title='{titleOverride}'");
        VerifyCanvasSettings();

        HidePickUpItemSelection();

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[AidUI] No Canvas found for selection UI.");
            onCancel?.Invoke();
            return;
        }

        Debug.Log($"[AidUI] Canvas located | name='{canvas.name}' | renderMode={canvas.renderMode} | sortingOrder={canvas.sortingOrder}");

        if (itemOptions == null)
            itemOptions = new List<string>();

        _pickUpItemSelectionPanel = new GameObject("PickUpItemSelectionPanel");
        _pickUpItemSelectionPanel.transform.SetParent(canvas.transform, false);
        _pickUpItemSelectionPanel.transform.SetAsLastSibling();

        RectTransform panelRT = _pickUpItemSelectionPanel.AddComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;

        Image overlay = _pickUpItemSelectionPanel.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.75f);
        EnsureVisibleImage(overlay, new Color(0f, 0f, 0f, 0.75f), "SelectionOverlay");

        CanvasGroup cg = _pickUpItemSelectionPanel.AddComponent<CanvasGroup>();
        cg.alpha = 1f;
        cg.blocksRaycasts = true;
        cg.interactable = true;

        GameObject dialog = new GameObject("Dialog");
        LogFullUIHierarchy(_pickUpItemSelectionPanel, "After overlay creation");
        dialog.transform.SetParent(_pickUpItemSelectionPanel.transform, false);

        RectTransform dialogRT = dialog.AddComponent<RectTransform>();
        dialogRT.anchorMin = new Vector2(0.18f, 0.16f);
        dialogRT.anchorMax = new Vector2(0.82f, 0.84f);
        dialogRT.offsetMin = Vector2.zero;
        dialogRT.offsetMax = Vector2.zero;

        Image dialogBg = dialog.AddComponent<Image>();
        dialogBg.color = new Color(0.1f, 0.14f, 0.2f, 0.98f);
        EnsureVisibleImage(dialogBg, new Color(0.1f, 0.14f, 0.2f, 0.98f), "SelectionDialog");
        Outline outline = dialog.AddComponent<Outline>();
        outline.effectColor = new Color(0.4f, 0.8f, 0.95f, 1f);
        outline.effectDistance = new Vector2(2f, 2f);

        GameObject titleObj = new GameObject("Title");
        titleObj.transform.SetParent(dialog.transform, false);
        RectTransform titleRT = titleObj.AddComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.05f, 0.9f);
        titleRT.anchorMax = new Vector2(0.95f, 0.98f);
        titleRT.offsetMin = Vector2.zero;
        titleRT.offsetMax = Vector2.zero;

        Text titleText = titleObj.AddComponent<Text>();
        titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (titleText.font == null) titleText.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        titleText.fontSize = 18;
        titleText.fontStyle = FontStyle.Bold;
        titleText.color = new Color(0.88f, 0.97f, 1f, 1f);
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.text = string.IsNullOrEmpty(titleOverride) ? "PICK UP WHICH ITEM?" : titleOverride;

        GameObject bodyObj = new GameObject("BodyText");
        bodyObj.transform.SetParent(dialog.transform, false);
        RectTransform bodyRT = bodyObj.AddComponent<RectTransform>();
        bodyRT.anchorMin = new Vector2(0.08f, 0.81f);
        bodyRT.anchorMax = new Vector2(0.92f, 0.89f);
        bodyRT.offsetMin = Vector2.zero;
        bodyRT.offsetMax = Vector2.zero;

        Text bodyText = bodyObj.AddComponent<Text>();
        bodyText.font = titleText.font;
        bodyText.fontSize = 13;
        bodyText.alignment = TextAnchor.MiddleCenter;
        bodyText.color = new Color(0.9f, 0.95f, 1f, 1f);
        bodyText.text = string.IsNullOrEmpty(bodyOverride)
            ? $"{actorName}, choose one item within reach (this uses a move action and can provoke AoO):"
            : bodyOverride;

        GameObject listRoot = new GameObject("ItemList");
        listRoot.transform.SetParent(dialog.transform, false);
        RectTransform listRT = listRoot.AddComponent<RectTransform>();
        listRT.anchorMin = new Vector2(0.08f, 0.2f);
        listRT.anchorMax = new Vector2(0.92f, 0.78f);
        listRT.offsetMin = Vector2.zero;
        listRT.offsetMax = Vector2.zero;

        Image listBg = listRoot.AddComponent<Image>();
        listBg.color = new Color(0.06f, 0.08f, 0.12f, 0.95f);
        EnsureVisibleImage(listBg, new Color(0.06f, 0.08f, 0.12f, 0.95f), "SelectionListBackground");

        ScrollRect scrollRect = listRoot.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;

        GameObject viewport = new GameObject("Viewport");
        viewport.transform.SetParent(listRoot.transform, false);
        RectTransform viewportRT = viewport.AddComponent<RectTransform>();
        viewportRT.anchorMin = Vector2.zero;
        viewportRT.anchorMax = Vector2.one;
        viewportRT.offsetMin = new Vector2(4f, 4f);
        viewportRT.offsetMax = new Vector2(-4f, -4f);

        Image viewportImage = viewport.AddComponent<Image>();
        // IMPORTANT: fully transparent viewport masks can clip all children on some Unity versions.
        // Use opaque white mask graphic with showMaskGraphic=false so content remains visible.
        EnsureVisibleImage(viewportImage, Color.white, "SelectionViewportMask");
        Mask viewportMask = viewport.AddComponent<Mask>();
        viewportMask.showMaskGraphic = false;

        GameObject content = new GameObject("Content");
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRT = content.AddComponent<RectTransform>();
        contentRT.anchorMin = new Vector2(0f, 1f);
        contentRT.anchorMax = new Vector2(1f, 1f);
        contentRT.pivot = new Vector2(0.5f, 1f);
        contentRT.offsetMin = Vector2.zero;
        contentRT.offsetMax = Vector2.zero;

        VerticalLayoutGroup contentLayout = content.AddComponent<VerticalLayoutGroup>();
        contentLayout.spacing = 8f;
        contentLayout.padding = new RectOffset(4, 4, 4, 4);
        contentLayout.childAlignment = TextAnchor.UpperCenter;
        contentLayout.childForceExpandHeight = false;
        contentLayout.childForceExpandWidth = true;

        ContentSizeFitter contentFitter = content.AddComponent<ContentSizeFitter>();
        contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        contentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        scrollRect.viewport = viewportRT;
        scrollRect.content = contentRT;

        for (int i = 0; i < itemOptions.Count; i++)
        {
            int optionIndex = i;
            string optionLabel = itemOptions[i];

            GameObject btnObj = new GameObject($"PickUpOption_{i}");
            btnObj.transform.SetParent(content.transform, false);
            LayoutElement layoutElement = btnObj.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = 92f;

            Image btnImg = btnObj.AddComponent<Image>();
            Color buttonColor = optionButtonColorOverride ?? new Color(0.2f, 0.36f, 0.5f, 1f);
            btnImg.color = buttonColor;
            EnsureVisibleImage(btnImg, buttonColor, $"OptionButton[{optionIndex}] '{optionLabel}'");

            Button optionBtn = btnObj.AddComponent<Button>();
            optionBtn.targetGraphic = btnImg;
            UIFactory.ApplyEnhancedCombatButtonStyle(optionBtn, buttonColor);

            GameObject txtObj = new GameObject("Text");
            txtObj.transform.SetParent(btnObj.transform, false);
            RectTransform txtRT = txtObj.AddComponent<RectTransform>();
            txtRT.anchorMin = Vector2.zero;
            txtRT.anchorMax = Vector2.one;
            txtRT.offsetMin = new Vector2(8f, 6f);
            txtRT.offsetMax = new Vector2(-8f, -6f);

            Text txt = txtObj.AddComponent<Text>();
            txt.font = titleText.font;
            if (txt.font == null) txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (txt.font == null) txt.font = Font.CreateDynamicFontFromOSFont("Arial", 12);
            txt.fontSize = 12;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.color = new Color(1f, 1f, 1f, 1f);
            txt.text = optionLabel;

            LogAidSelectionButtonDiagnostics(btnObj, optionLabel);

            optionBtn.onClick.AddListener(() =>
            {
                HidePickUpItemSelection();
                onSelect?.Invoke(optionIndex);
            });
        }

        Debug.Log($"[AidUI] Created {itemOptions.Count} option buttons for selection UI.");

        Button cancelBtn = CreateTouchPromptButton(dialog, "Cancel", "Cancel",
            new Vector2(0.34f, 0.06f), new Vector2(0.66f, 0.15f),
            new Color(0.45f, 0.2f, 0.2f, 1f));
        if (cancelBtn != null)
        {
            LogAidSelectionButtonDiagnostics(cancelBtn.gameObject, "Cancel");
            cancelBtn.onClick.AddListener(() =>
            {
                HidePickUpItemSelection();
                onCancel?.Invoke();
            });
        }
        else
        {
            Debug.LogError("[AidUI] Failed to create Cancel button for selection UI.");
        }

        // Force a layout rebuild so VerticalLayoutGroup positions option buttons immediately.
        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRT);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)dialog.transform);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)_pickUpItemSelectionPanel.transform);
        Canvas.ForceUpdateCanvases();

        // Keep panel in front and force visibility for debugging and resilience.
        _pickUpItemSelectionPanel.transform.SetAsLastSibling();
        Debug.Log("[AidUI] About to show UI, forcing visibility:");
        ForceUIVisibility(_pickUpItemSelectionPanel);

        Debug.Log("[AidUI] UI shown, final hierarchy:");
        LogFullUIHierarchy(_pickUpItemSelectionPanel, "Final state");
        Debug.Log("[AidUI] ========== ShowPickUpItemSelection END ==========");
    }

    public void HidePickUpItemSelection()
    {
        if (_pickUpItemSelectionPanel != null)
        {
            Destroy(_pickUpItemSelectionPanel);
            _pickUpItemSelectionPanel = null;
        }
    }

    /// <summary>
    /// Generic character-selection dialog built on top of the existing selectable-list modal.
    /// Useful for actions like Aid Another ally/enemy selection.
    /// </summary>
    public void ShowCharacterSelectionUI(
        string title,
        string body,
        List<CharacterController> characters,
        System.Action<CharacterController> onSelect,
        System.Action onCancel,
        Color? optionButtonColorOverride = null)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowCharacterSelectionUI)); // S3 fallback (grouped AI turns step 10)
        Debug.Log($"[AidUI] ShowCharacterSelectionUI called | title='{title}' | characterCount={(characters != null ? characters.Count : 0)}");

        if (characters == null)
            characters = new List<CharacterController>();

        var labels = new List<string>(characters.Count);
        for (int i = 0; i < characters.Count; i++)
        {
            CharacterController c = characters[i];
            string label = c != null && c.Stats != null ? PartyView.NameOf(c) : "Unknown";
            labels.Add(label);
            Debug.Log($"[AidUI] Character option [{i}] -> '{label}'");
        }

        ShowPickUpItemSelection(
            actorName: "Selection",
            itemOptions: labels,
            onSelect: selectedIndex =>
            {
                Debug.Log($"[AidUI] Character selection clicked index={selectedIndex}");
                if (selectedIndex < 0 || selectedIndex >= characters.Count)
                {
                    Debug.LogWarning($"[AidUI] Invalid character selection index={selectedIndex}; cancelling.");
                    onCancel?.Invoke();
                    return;
                }

                CharacterController selectedCharacter = characters[selectedIndex];
                string selectedName = selectedCharacter != null && selectedCharacter.Stats != null
                    ? selectedCharacter.Stats.CharacterName
                    : "Unknown";
                Debug.Log($"[AidUI] Character selected -> '{selectedName}'");
                onSelect?.Invoke(selectedCharacter);
            },
            onCancel: () =>
            {
                Debug.Log("[AidUI] Character selection cancelled.");
                onCancel?.Invoke();
            },
            titleOverride: string.IsNullOrEmpty(title) ? "Select Character" : title,
            bodyOverride: string.IsNullOrEmpty(body) ? "Choose a character:" : body,
            optionButtonColorOverride: optionButtonColorOverride ?? new Color(0.26f, 0.34f, 0.55f, 1f));
    }

    public void ShowDropEquippedItemSelection(string actorName, List<string> itemOptions, System.Action<int> onSelect, System.Action onCancel)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowDropEquippedItemSelection)); // S3 fallback (grouped AI turns step 10)
        HideDropEquippedItemSelection();

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            onCancel?.Invoke();
            return;
        }

        if (itemOptions == null)
            itemOptions = new List<string>();

        _dropEquippedItemSelectionPanel = new GameObject("DropEquippedItemSelectionPanel");
        _dropEquippedItemSelectionPanel.transform.SetParent(canvas.transform, false);

        RectTransform panelRT = _dropEquippedItemSelectionPanel.AddComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;

        Image overlay = _dropEquippedItemSelectionPanel.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.75f);

        CanvasGroup cg = _dropEquippedItemSelectionPanel.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = true;
        cg.interactable = true;

        GameObject dialog = new GameObject("Dialog");
        dialog.transform.SetParent(_dropEquippedItemSelectionPanel.transform, false);

        RectTransform dialogRT = dialog.AddComponent<RectTransform>();
        dialogRT.anchorMin = new Vector2(0.24f, 0.2f);
        dialogRT.anchorMax = new Vector2(0.76f, 0.8f);
        dialogRT.offsetMin = Vector2.zero;
        dialogRT.offsetMax = Vector2.zero;

        Image dialogBg = dialog.AddComponent<Image>();
        dialogBg.color = new Color(0.12f, 0.12f, 0.2f, 0.97f);
        Outline outline = dialog.AddComponent<Outline>();
        outline.effectColor = new Color(0.62f, 0.55f, 1f, 1f);
        outline.effectDistance = new Vector2(2f, 2f);

        GameObject titleObj = new GameObject("Title");
        titleObj.transform.SetParent(dialog.transform, false);
        RectTransform titleRT = titleObj.AddComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.05f, 0.86f);
        titleRT.anchorMax = new Vector2(0.95f, 0.98f);
        titleRT.offsetMin = Vector2.zero;
        titleRT.offsetMax = Vector2.zero;

        Text titleText = titleObj.AddComponent<Text>();
        titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (titleText.font == null) titleText.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        titleText.fontSize = 18;
        titleText.fontStyle = FontStyle.Bold;
        titleText.color = new Color(0.92f, 0.88f, 1f);
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.text = "DROP WHICH HELD ITEM?";

        GameObject bodyObj = new GameObject("BodyText");
        bodyObj.transform.SetParent(dialog.transform, false);
        RectTransform bodyRT = bodyObj.AddComponent<RectTransform>();
        bodyRT.anchorMin = new Vector2(0.08f, 0.75f);
        bodyRT.anchorMax = new Vector2(0.92f, 0.86f);
        bodyRT.offsetMin = Vector2.zero;
        bodyRT.offsetMax = Vector2.zero;

        Text bodyText = bodyObj.AddComponent<Text>();
        bodyText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (bodyText.font == null) bodyText.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        bodyText.fontSize = 14;
        bodyText.alignment = TextAnchor.MiddleCenter;
        bodyText.color = new Color(0.9f, 0.95f, 1f);
        bodyText.text = $"{actorName}, choose which held item to drop (free action, no AoO):";

        float optionsTop = 0.7f;
        float optionsBottom = 0.2f;
        int optionCount = Mathf.Max(1, itemOptions.Count);
        float totalHeight = optionsTop - optionsBottom;
        float step = totalHeight / optionCount;

        for (int i = 0; i < itemOptions.Count; i++)
        {
            int optionIndex = i;
            float yMax = optionsTop - (step * i);
            float yMin = yMax - (step * 0.8f);

            Button optionBtn = CreateTouchPromptButton(dialog,
                $"DropEquippedOption_{i}",
                itemOptions[i],
                new Vector2(0.08f, yMin),
                new Vector2(0.92f, yMax),
                new Color(0.3f, 0.26f, 0.58f, 1f));

            optionBtn.onClick.AddListener(() =>
            {
                HideDropEquippedItemSelection();
                onSelect?.Invoke(optionIndex);
            });
        }

        Button cancelBtn = CreateTouchPromptButton(dialog, "Cancel", "Cancel",
            new Vector2(0.36f, 0.06f), new Vector2(0.64f, 0.16f),
            new Color(0.45f, 0.2f, 0.2f, 1f));
        cancelBtn.onClick.AddListener(() =>
        {
            HideDropEquippedItemSelection();
            onCancel?.Invoke();
        });
    }

    public void HideDropEquippedItemSelection()
    {
        if (_dropEquippedItemSelectionPanel != null)
        {
            Destroy(_dropEquippedItemSelectionPanel);
            _dropEquippedItemSelectionPanel = null;
        }
    }

    public void ShowDisarmWeaponSelection(string targetName, List<string> itemOptions, System.Action<int> onSelect, System.Action onCancel)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowDisarmWeaponSelection)); // S3 fallback (grouped AI turns step 10)
        ShowItemSelectionDialog(
            panelName: "DisarmWeaponSelectionPanel",
            title: "DISARM TARGET HELD ITEM",
            bodyTextTemplate: "Choose which held item to disarm from {0}:",
            targetName: targetName,
            itemOptions: itemOptions,
            onSelect: onSelect,
            onCancel: onCancel);
    }

    public void ShowSunderItemSelection(string targetName, List<string> itemOptions, System.Action<int> onSelect, System.Action onCancel)
    {
        CombatPresentation.CatchUpBeforePrompt(nameof(ShowSunderItemSelection)); // S3 fallback (grouped AI turns step 10)
        ShowItemSelectionDialog(
            panelName: "SunderItemSelectionPanel",
            title: "SUNDER TARGET ITEM",
            bodyTextTemplate: "Choose which equipped item to sunder on {0}:",
            targetName: targetName,
            itemOptions: itemOptions,
            onSelect: onSelect,
            onCancel: onCancel);
    }

    private void ShowItemSelectionDialog(string panelName, string title, string bodyTextTemplate, string targetName, List<string> itemOptions, System.Action<int> onSelect, System.Action onCancel)
    {
        HideDisarmWeaponSelection();

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            onCancel?.Invoke();
            return;
        }

        if (itemOptions == null)
            itemOptions = new List<string>();

        _disarmWeaponSelectionPanel = new GameObject(string.IsNullOrEmpty(panelName) ? "ItemSelectionPanel" : panelName);
        _disarmWeaponSelectionPanel.transform.SetParent(canvas.transform, false);

        RectTransform panelRT = _disarmWeaponSelectionPanel.AddComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;

        Image overlay = _disarmWeaponSelectionPanel.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.75f);

        CanvasGroup cg = _disarmWeaponSelectionPanel.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = true;
        cg.interactable = true;

        GameObject dialog = new GameObject("Dialog");
        dialog.transform.SetParent(_disarmWeaponSelectionPanel.transform, false);

        RectTransform dialogRT = dialog.AddComponent<RectTransform>();
        dialogRT.anchorMin = new Vector2(0.26f, 0.24f);
        dialogRT.anchorMax = new Vector2(0.74f, 0.76f);
        dialogRT.offsetMin = Vector2.zero;
        dialogRT.offsetMax = Vector2.zero;

        Image dialogBg = dialog.AddComponent<Image>();
        dialogBg.color = new Color(0.12f, 0.12f, 0.2f, 0.97f);
        Outline outline = dialog.AddComponent<Outline>();
        outline.effectColor = new Color(0.62f, 0.55f, 1f, 1f);
        outline.effectDistance = new Vector2(2f, 2f);

        GameObject titleObj = new GameObject("Title");
        titleObj.transform.SetParent(dialog.transform, false);
        RectTransform titleRT = titleObj.AddComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.05f, 0.86f);
        titleRT.anchorMax = new Vector2(0.95f, 0.98f);
        titleRT.offsetMin = Vector2.zero;
        titleRT.offsetMax = Vector2.zero;

        Text titleText = titleObj.AddComponent<Text>();
        titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (titleText.font == null) titleText.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        titleText.fontSize = 18;
        titleText.fontStyle = FontStyle.Bold;
        titleText.color = new Color(0.92f, 0.88f, 1f);
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.text = title;

        GameObject bodyObj = new GameObject("BodyText");
        bodyObj.transform.SetParent(dialog.transform, false);
        RectTransform bodyRT = bodyObj.AddComponent<RectTransform>();
        bodyRT.anchorMin = new Vector2(0.08f, 0.75f);
        bodyRT.anchorMax = new Vector2(0.92f, 0.86f);
        bodyRT.offsetMin = Vector2.zero;
        bodyRT.offsetMax = Vector2.zero;

        Text bodyText = bodyObj.AddComponent<Text>();
        bodyText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (bodyText.font == null) bodyText.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
        bodyText.fontSize = 14;
        bodyText.alignment = TextAnchor.MiddleCenter;
        bodyText.color = new Color(0.9f, 0.95f, 1f);
        bodyText.text = string.Format(bodyTextTemplate, targetName);

        float optionsTop = 0.7f;
        float optionsBottom = 0.2f;
        int optionCount = Mathf.Max(1, itemOptions.Count);
        float totalHeight = optionsTop - optionsBottom;
        float step = totalHeight / optionCount;

        for (int i = 0; i < itemOptions.Count; i++)
        {
            int optionIndex = i;
            float yMax = optionsTop - (step * i);
            float yMin = yMax - (step * 0.8f);

            Button optionBtn = CreateTouchPromptButton(dialog,
                $"ItemOption_{i}",
                itemOptions[i],
                new Vector2(0.08f, yMin),
                new Vector2(0.92f, yMax),
                new Color(0.3f, 0.26f, 0.58f, 1f));

            optionBtn.onClick.AddListener(() =>
            {
                HideDisarmWeaponSelection();
                onSelect?.Invoke(optionIndex);
            });
        }

        Button cancelBtn = CreateTouchPromptButton(dialog, "Cancel", "Cancel",
            new Vector2(0.36f, 0.06f), new Vector2(0.64f, 0.16f),
            new Color(0.45f, 0.2f, 0.2f, 1f));
        cancelBtn.onClick.AddListener(() =>
        {
            HideDisarmWeaponSelection();
            onCancel?.Invoke();
        });
    }

    public void HideDisarmWeaponSelection()
    {
        if (_disarmWeaponSelectionPanel != null)
        {
            Destroy(_disarmWeaponSelectionPanel);
            _disarmWeaponSelectionPanel = null;
        }
    }


    private Button CreateTouchPromptButton(GameObject parent, string name, string label, Vector2 anchorMin, Vector2 anchorMax, Color bgColor)
    {
        Button btn = UIFactory.CreateButton(
            parent.transform,
            label,
            null,
            null,
            bgColor,
            name,
            UIFactory.GetDefaultFont(),
            13,
            Color.white);

        RectTransform btnRT = btn.GetComponent<RectTransform>();
        btnRT.anchorMin = anchorMin;
        btnRT.anchorMax = anchorMax;
        btnRT.offsetMin = Vector2.zero;
        btnRT.offsetMax = Vector2.zero;

        Image btnImg = btn.GetComponent<Image>();
        EnsureVisibleImage(btnImg, bgColor, $"PromptButton '{name}'");

        btn.targetGraphic = btnImg;
        UIFactory.ApplyEnhancedCombatButtonStyle(btn, bgColor);

        Text txt = btn.transform.Find("Text")?.GetComponent<Text>();
        if (txt != null)
        {
            RectTransform txtRT = txt.GetComponent<RectTransform>();
            txtRT.offsetMin = new Vector2(4, 2);
            txtRT.offsetMax = new Vector2(-4, -2);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.fontStyle = FontStyle.Bold;
        }

        return btn;
    }

    private Button CreateSpellDialogButton(GameObject parent, string name, string label,
        Vector2 anchorMin, Vector2 anchorMax, Color bgColor)
    {
        Button btn = UIFactory.CreateButton(
            parent.transform,
            label,
            null,
            null,
            bgColor,
            name,
            UIFactory.GetDefaultFont(),
            14,
            Color.white);

        RectTransform btnRT = btn.GetComponent<RectTransform>();
        btnRT.anchorMin = anchorMin;
        btnRT.anchorMax = anchorMax;
        btnRT.offsetMin = Vector2.zero;
        btnRT.offsetMax = Vector2.zero;

        UIFactory.ApplyEnhancedCombatButtonStyle(btn, bgColor);

        Text txt = btn.transform.Find("Text")?.GetComponent<Text>();
        if (txt != null)
        {
            RectTransform txtRT = txt.GetComponent<RectTransform>();
            txtRT.offsetMin = new Vector2(5, 2);
            txtRT.offsetMax = new Vector2(-5, -2);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.fontStyle = FontStyle.Bold;
        }

        return btn;
    }


}



/// <summary>
/// UI element references for a single NPC stats panel.
/// Created dynamically by SceneBootstrap for each enemy in the encounter.
/// </summary>
[System.Serializable]
public class NPCPanelUI
{
    public GameObject Panel;
    public Text NameText;
    public Text HPText;
    public Text ACText;
    public Text AtkText;
    public Text SpeedText;
    public Text AbilityText;
    public Image HPBar;
    public Image IconImage;
    public Image ActiveIndicator;
}