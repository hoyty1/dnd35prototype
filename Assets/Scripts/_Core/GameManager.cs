using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DND35.AI.Knowledge;
using DND35.AI.Profiles;
using DND35.Magic;
using UnityEngine;
using UnityEngine.UI;
using DND35e.Identifiers;

/// <summary>
/// Central game manager handling turn flow with D&D 3.5 action economy.
/// Supports four PC characters and multiple NPC enemies with varied AI behaviors.
/// Turn order is determined by D&D 3.5 Initiative rolls at combat start.
///
/// Action Economy per turn:
/// - 1 Move Action + 1 Standard Action (in any order)
/// - OR 1 Full-Round Action (uses both - e.g., Full Attack, Dual Wield)
/// - Standard can be converted to a second Move Action
/// - Plus 1 Swift Action per turn (simplified for now)
/// - Plus unlimited Free Actions
/// </summary>
public partial class GameManager : MonoBehaviour
{
    /// <summary>Enable/disable Debug.Log output of all attack rolls to the Unity Console.</summary>
    public static bool LogAttacksToConsole = true;
    public static GameManager Instance { get; private set; }

    /// <summary>Combat state machine for tracking combat flow phases.</summary>
    public CombatStateMachine CombatState { get; private set; } = new CombatStateMachine();

    /// <summary>Command processor for executing game commands through a unified pipeline.</summary>
    private CommandProcessor _commandProcessor;

    [Header("Grid")]
    public SquareGrid Grid;

    [Header("Characters")]
    public CharacterController PC1;
    public CharacterController PC2;
    public CharacterController PC3;
    public CharacterController PC4;
    public CharacterController NPC;  // Legacy field — first NPC for backward compat

    /// <summary>All player characters in the party (supports 4 PCs).</summary>
    public List<CharacterController> PCs = new List<CharacterController>();

    /// <summary>All NPC enemies in the encounter (supports multiple enemies).</summary>
    public List<CharacterController> NPCs = new List<CharacterController>();

    /// <summary>AI behavior assigned to each NPC (indexed same as NPCs list).</summary>
    private List<NPCAIBehavior> _npcAIBehaviors = new List<NPCAIBehavior>();

    // Legacy alias
    public CharacterController PC { get => PC1; set => PC1 = value; }

    [Header("UI")]
    public CombatUI CombatUI;
    public InventoryUI InventoryUI;
    public CharacterSheetUI CharacterSheetUI;
    public CharacterCreationUI CharacterCreationUI;
    public SkillsUIPanel SkillsUI;
    public SpellPreparationUI SpellPreparationUI;
    public PreCombatHubUI PreCombatHubUI;
    public StoreUI StoreUI;

    [Header("Combat Systems")]
    public TurnUndeadSystem turnUndeadSystem;
    public GrappleSystem grappleSystem;
    public OverrunSystem overrunSystem;
    public SupportActions supportActions;
    public StandardManeuvers standardManeuvers;

    /// <summary>Whether the game is waiting for character creation to complete.</summary>
    public bool WaitingForCharacterCreation { get; private set; }

    /// <summary>Encounter preset selection overlay shown before combat starts.</summary>
    public EncounterSelectionUI EncounterSelectionUI;

    /// <summary>Pre-combat inventory UI shown after encounter selection and before initiative.</summary>
    public PreCombatInventoryUI PreCombatInventoryUI;

    /// <summary>Quick item use panel for combat — search/filter/sort consumable items.</summary>
    public QuickItemUsePanel QuickItemUsePanel;

    /// <summary>Staff spell selection panel — lets wielder choose which spell to cast from a staff.</summary>
    public StaffSpellSelectionPanel StaffSpellSelectionPanel;

    public WishUI WishUI;

    /// <summary>Shared party stash (session-only for now).</summary>
    public PartyStash PartyStash = new PartyStash();

    /// <summary>Whether combat setup is waiting on encounter selection.</summary>
    public bool WaitingForEncounterSelection { get; private set; }

    /// <summary>Whether the pre-combat inventory phase is currently active.</summary>
    public bool WaitingForPreCombatInventory { get; private set; }

    private const string GrappleTestPresetId = "grapple_test";
    private const string GreaseTestPresetId = "grease_test";
    private const string FeintSneakTestPresetId = "feint_sneak_test";
    private const string TurnUndeadTestPresetId = "turn_undead_test";
    private const string ArmorTargetingTestPresetId = "armor_targeting_test";
    private const string TigerHuntTestPresetId = "tiger_hunt_test";
    private const string OgreBattleTestPresetId = "ogre_battle_test";
    private const string ShieldBashTestPresetId = "shield_bash_test";
    private const string CelestialTemplateTestPresetId = "celestial_template_test";
    private const string FiendishTemplateTestPresetId = "fiendish_template_test";
    private const string SummonMonsterTestPresetId = "summon_monster_test";
    private const string NPCMagicMissileTestPresetId = "npc_magic_missile_test";
    private const string ProtectionFromEvilTestPresetId = "protection_from_evil_test";
    private const string WindDispersionTestPresetId = "wind_dispersion_test";
    private const string ObscuringMistRangedOnlyTestPresetId = "obscuring_mist_ranged_only";
    private const string DisruptUndeadTestPresetId = "disrupt_undead_test";
    private const string TrueStrikeTestPresetId = "true_strike_test";
    private const string WizardSpellTestPresetId = "wizard_spell_test";
    private const string ClericSpellTestPresetId = "cleric_spell_test";
    private const string CharmPersonTestPresetId = "charm_person_test";
    private const string SleepSpellTestPresetId = "sleep_spell_test";
    private const string MirrorImageTestPresetId = "mirror_image_test";
    private string _selectedEncounterPresetId = "goblin_raiders";
    private bool _isGrappleTestEncounter;
    private bool _isGreaseTestEncounter;
    private bool _isFeintSneakTestEncounter;
    private bool _isTurnUndeadTestEncounter;
    private bool _isArmorTargetingTestEncounter;
    private bool _isTigerHuntTestEncounter;
    private bool _isOgreBattleTestEncounter;
    private bool _isShieldBashTestEncounter;
    private bool _isCelestialTemplateTestEncounter;
    private bool _isFiendishTemplateTestEncounter;
    private bool _isSummonMonsterTestEncounter;
    private bool _isNpcMagicMissileTestEncounter;
    private bool _isProtectionFromEvilTestEncounter;
    private bool _isWindDispersionTestEncounter;
    private bool _isObscuringMistRangedOnlyTestEncounter;
    private bool _isDisruptUndeadTestEncounter;
    private bool _isTrueStrikeTestEncounter;
    private bool _isWizardSpellTestEncounter;
    private bool _isClericSpellTestEncounter;
    private bool _isCharmPersonTestEncounter;
    private bool _isSleepSpellTestEncounter;
    private bool _isMirrorImageTestEncounter;
    private bool _isCustomEncounter;
    private Vector2Int[] _customEncounterSpawnPositions;
    private readonly List<string> _activeEncounterEnemyIds = new List<string>();
    private bool _partyStashSeeded;

    // Party resources — delegated to EconomyService (legacy accessors kept for backward compatibility).
    private int partyGold = 1000;
    public event Action<int> OnGoldChanged;

    /// <summary>Public accessor to the EconomyService for systems that need direct access.</summary>
    public EconomyService Economy => _economyService;

    public int PartyGold
    {
        get => _economyService != null ? _economyService.PartyGold : partyGold;
        set
        {
            if (_economyService != null)
                _economyService.PartyGold = value;
            else
            {
                int clamped = Mathf.Max(0, value);
                if (partyGold == clamped)
                    return;
                partyGold = clamped;
                Debug.Log($"[Gold] Party gold is now {partyGold} gp");
                OnGoldChanged?.Invoke(partyGold);
            }
        }
    }

    public bool SpendGold(int amount)
    {
        if (_economyService != null)
            return _economyService.SpendGold(amount);

        // Fallback (before service init)
        if (amount <= 0) return true;
        if (partyGold >= amount) { PartyGold -= amount; return true; }
        return false;
    }

    public void AddGold(int amount)
    {
        if (_economyService != null)
            _economyService.AddGold(amount);
        else if (amount > 0)
            PartyGold += amount;
    }

    // Endless combat-loop session stats (persist while the session is running).
    public int CompletedCombatCount { get; private set; }
    public int TotalLootItemsCollected { get; private set; }
    public int TotalEncounterXPDefeated { get; private set; }

    // Defeated enemy tracking for end-of-combat XP award display.
    private readonly List<CharacterController> _defeatedEnemiesThisCombat = new List<CharacterController>();
    /// <summary>The enemies that were petrified at their death cleanup or at the victory snapshot: their gear is no loot (PHB p.232).</summary>
    private readonly HashSet<CharacterController> _defeatedEnemiesTurnedToStone = new HashSet<CharacterController>();

    // D&D timing: 1 in-game day = 14,400 rounds.
    private const int RoundsPerDay = 14400;

    // Game state
    public enum TurnPhase { PCTurn, NPCTurn, CombatOver }

    // Sub-states for player turns
    public enum PlayerSubPhase
    {
        ChoosingAction,
        Moving,
        TakingFiveFootStep,
        Crawling,
        SelectingAttackTarget,
        SelectingSpecialTarget,
        SelectingChargeTarget,
        ConfirmingChargePath,
        SelectingAoETarget,
        ConfirmingSelfAoE,
        ConfirmingTurnUndead,
        SelectingFlamingSphereTarget,
        Animating
    }

    private TurnPhase _currentPhase;
    public TurnPhase CurrentPhase
    {
        get => _currentPhase;
        private set
        {
            if (_currentPhase == value)
                return;

            TurnPhase previous = _currentPhase;
            _currentPhase = value;
            ScenarioHooks.PhaseChanged?.Invoke(previous, value);
        }
    }
    public PlayerSubPhase CurrentSubPhase { get; private set; }

    // ========== INITIATIVE / TURN SERVICE ==========
    [SerializeField] private TurnService _turnService;
    [SerializeField] private MovementService _movementService;
    [SerializeField] private InputService _inputService;
    [SerializeField] private ConditionService _conditionService;
    [SerializeField] private AIService _aiService;
    [SerializeField] private CombatFlowService _combatFlowService;
    [SerializeField] private EconomyService _economyService;
    [SerializeField] private SummoningService _summoningService;
    [SerializeField] private EncounterService _encounterService;

    /// <summary>Centralized summoning service. Manages summoned creature lifecycle.</summary>
    public SummoningService Summoning => _summoningService;
    /// <summary>Centralized encounter service. Manages combat encounter lifecycle.</summary>
    public EncounterService Encounters => _encounterService;

    private ConfusedBehaviorController _confusedBehaviorController;
    private CharmedBehaviorController _charmedBehaviorController;
    private FascinatedBehaviorController _fascinatedBehaviorController;
    private FrightenedBehaviorController _frightenedBehaviorController;

    /// <summary>Current combatant in initiative order (PC or NPC).</summary>
    public CharacterController CurrentCharacter => _turnService != null ? _turnService.CurrentCharacter : null;

    /// <summary>
    /// Whether the turn running now is <paramref name="character"/>'s, also after it left play during that turn (a summon
    /// slain on its own move leaves the initiative order at once, CRE-312, and <see cref="CurrentCharacter"/> is null
    /// until the turn advances): <see cref="TurnService.IsCurrentTurnOf"/>. A forced turn's tail checks it before it ends
    /// the turn, so the answer never depends on whether Unity has destroyed the creature yet.
    /// </summary>
    public bool IsCurrentTurnOf(CharacterController character)
        => _turnService != null && _turnService.IsCurrentTurnOf(character);

    /// <summary>
    /// Whether the running turn is a player-run creature's turn that the creature left during (a Ui summon slain by an AoO
    /// on its own move or cast, or by a reaction to its own attack, CRE-312): <see cref="CurrentCharacter"/> and so
    /// <see cref="ActivePC"/> are null, but the turn has not advanced. Every PC tail that would show the action panel or end
    /// the turn ends it through <see cref="EndActivePCTurn"/> instead (<see cref="ShowActionChoices"/>,
    /// <see cref="EndCurrentTurn"/>, <see cref="AfterAttackDelay"/>), by reference, never by Unity's destroyed-object null.
    /// </summary>
    private bool IsVacatedPlayerTurn
        => CurrentPhase == TurnPhase.PCTurn && _turnService != null && !ReferenceEquals(_turnService.VacatedTurnOwner, null);

    /// <summary>Current combat round number (starts at 1 once combat begins).</summary>
    public int CurrentRound => _turnService != null ? _turnService.CurrentRound : 0;

    // ========================================================================
    //  PLANAR SYSTEM — Tracks which plane of existence the party is on.
    //  Used by: Sword of the Planes, Plane Shift, creature origin tracking.
    // ========================================================================

    private PlaneType _currentPlane = PlaneType.Material;

    /// <summary>The current plane of existence the party is on.</summary>
    public PlaneType CurrentPlane => _currentPlane;

    /// <summary>
    /// Set the current plane of existence. Called by Plane Shift or scenario setup.
    /// </summary>
    public void SetCurrentPlane(PlaneType plane)
    {
        PlaneType previous = _currentPlane;
        _currentPlane = plane;
        Debug.Log($"[PlaneSystem] Plane changed: {PlaneHelper.GetDisplayName(previous)} → {PlaneHelper.GetDisplayName(plane)}");
        CombatUI?.ShowCombatLog(CombatLogHelper.Color($"🌌 The party is now on the {PlaneHelper.GetDisplayName(plane)}.", "9370DB"));
    }

    /// <summary>Returns the PC whose turn it currently is (null during NPC turns).</summary>
    public CharacterController ActivePC
    {
        get
        {
            CharacterController current = CurrentCharacter;
            if (CurrentPhase == TurnPhase.PCTurn && current != null && IsPC(current))
                return current;
            return null;
        }
    }

    public bool IsPlayerTurn => ActivePC != null;

    // Current attack mode being selected for
    public enum PendingAttackMode { Single, FullAttack, DualWield, CastSpell, LayOnHands, Grope }

    public enum AttackType
    {
        Melee,
        Thrown,
        Ranged
    }

    private PendingAttackMode _pendingAttackMode;
    private AttackType _currentAttackType = AttackType.Melee;
    private bool _pendingDefensiveAttackSelection; // Set when targeting for a defensive attack action
    // The per-cast state (_pendingSpell, _pendingMetamagic, _pendingSpellFromHeldCharge, the caster's choices, the summon
    // picks) is the current cast's request: read-only views in Spell/Resolution/GameManager.CastContext.cs (batch 11 steps 4, 29).
    private int _pendingNaturalAttackSequenceIndex = -1; // Sequence index for selected natural-weapon single attack
    private bool _pendingNaturalAttackIsHasteExtra; // The selected natural attack is Haste's extra attack (CMB-106)

    // Scroll and wand casting state (the item, its pack slot, whether the current cast uses one) is the cast's CastSource
    // since batch 11 step 4: read-only views in Spell/Resolution/GameManager.CastContext.cs.

    // Mid-sequence full-attack retargeting state (ranged + melee)
    private bool _isAwaitingRangedRetargetSelection;
    private bool _rangedRetargetSelectionCancelled;
    private CharacterController _selectedRangedRetarget;

    // Mid-sequence full-attack 5-foot-step state
    private bool _isAwaitingFullAttackFiveFootStepSelection;
    private bool _fullAttackFiveFootStepSelectionCancelled;
    private bool _fullAttackFiveFootStepWasTaken;
    private bool _fullAttackFiveFootStepRequireReachableTarget;
    private bool _fullAttackFiveFootStepRangedMode;

    // Pending special attack state
    private SpecialAttackType _pendingSpecialAttackType;
    private bool _isSelectingSpecialAttack;
    private bool _pendingDisarmUseOffHandSelection;
    private bool _pendingSunderUseOffHandSelection;

    // Withdraw selection state.
    private bool _isSelectingWithdraw;

    // Run selection state (combat basics step 13, CMB-202): the move mode picks a run's straight-line destination.
    /// <summary>The full-round move the PC is choosing a square for: a run, or the 5-foot move of a creature too slow for one (null: neither).</summary>
    private MoveKind? _selectingFullRoundMove;

    // Turn Undead targeted-confirmation state

    // PC Attack-button UI state: true while the Attack button flow is active for _attackingCharacter.
    // This is UI state, not rules state: the attack-sequence rules (steps used, budget, standard vs
    // full attack) live on each creature's CharacterController.ProgressiveAttackPool (CMB-102).
    private bool _isInAttackSequence;
    private CharacterController _attackingCharacter;
    private ItemData _equippedWeapon;
    private int _currentAttackBAB;

    // Flexible off-hand attack flow state (the PC UI's; each click is one off-hand step of RunAttackSequence, and the AI makes its off-hand steps through its own request, batch 12 step 18).
    // Dedicated off-hand flags, intentionally independent from main-hand sequence tracking.
    private bool _offHandAttackAvailableThisTurn;
    private bool _offHandAttackUsedThisTurn;
    private bool _isSelectingOffHandTarget;
    private bool _isSelectingOffHandThrownTarget;
    private int _currentOffHandBAB;
    private ItemData _currentOffHandWeapon;

    // Turn-scoped dual-wield choice state (first main-hand attack prompt; the PC UI's, the AI chooses in AttackIntent.ForAI)
    private bool _dualWieldingChoiceMade;
    private bool _isDualWielding;
    private int _mainHandPenalty;
    private int _offHandPenalty;
    private AttackType _pendingAttackType = AttackType.Melee;

    // PC UI state: which natural-attack buttons were used this turn.
    private readonly HashSet<int> _usedNaturalAttackSequenceIndices = new HashSet<int>();

    // Iterative disarm flow state
    private bool _isDisarmSequenceActive;
    private CharacterController _disarmInitiator;
    private CharacterController _disarmTarget;
    private EquipSlot? _disarmTargetSlot;
    private int _disarmAttemptNumber;

    // Iterative sunder flow state
    private bool _isSunderSequenceActive;
    private CharacterController _sunderInitiator;
    private CharacterController _sunderTarget;
    private EquipSlot? _sunderTargetSlot;
    private int _sunderAttemptNumber;

    // Destination-based overrun selection/execution state.

    // Player grapple movement selection state (after winning Move While Grappling opposed check).

    // ========== AOE TARGETING STATE ==========
    private bool _isAoETargeting;                          // Currently in AoE targeting mode
    private HashSet<Vector2Int> _currentAoECells;          // Cells currently highlighted for AoE preview
    private Vector2Int _lastAoEHoverPos = new Vector2Int(-1, -1); // Last hovered grid pos for AoE preview
    private Vector2Int _lastLineHoverKey = new Vector2Int(int.MinValue, int.MinValue); // Line endpoint hover key
    private Vector2Int _lastConeHoverKey = new Vector2Int(int.MinValue, int.MinValue); // Cone mouse tilt hover key

    // ========== SELF-CENTERED AOE CONFIRMATION STATE ==========
    private bool _isConfirmingSelfAoE;                     // Waiting for user to confirm self-centered AoE
    private HashSet<Vector2Int> _pendingSelfAoECells;      // AoE cells for preview
    private List<CharacterController> _pendingSelfAoETargets; // Targets that will be affected
    private GridIntersection _pendingSelfAoEOrigin;         // The self-centred area's point of origin (batch 11 step 24)

    private List<SquareCell> _highlightedCells = new List<SquareCell>();
    private string _lastCombatLog = "";
    private Camera _mainCam;

    private void HighlightCharacterFootprint(CharacterController character, HighlightType type, bool addToSelectableCells = false)
    {
        if (character == null || Grid == null)
            return;

        List<Vector2Int> occupiedSquares = character.GetOccupiedSquares();
        if (occupiedSquares == null || occupiedSquares.Count == 0)
            occupiedSquares = new List<Vector2Int> { character.GridPosition };

        for (int i = 0; i < occupiedSquares.Count; i++)
        {
            SquareCell cell = Grid.GetCell(occupiedSquares[i]);
            if (cell == null)
                continue;

            cell.SetHighlight(type);

            if (addToSelectableCells && !_highlightedCells.Contains(cell))
                _highlightedCells.Add(cell);
        }
    }

    // ========== PATH PREVIEW ==========
    private PathPreview _pathPreview;

    // ========== HOVER MARKER ==========
    private HoverMarker _hoverMarker;
    private Vector2Int _lastHoverMarkerCoord = new Vector2Int(-999, -999);

    // ========== CHARACTER HOVER TOOLTIP ==========
    private CharacterController _lastHoveredCharacter;

    // ========== SUMMONING STATE ==========
    private readonly HashSet<CharacterController> _summonedAllies = new HashSet<CharacterController>();
    private readonly HashSet<CharacterController> _summonedEnemies = new HashSet<CharacterController>();
    private readonly List<ActiveSummonInstance> _activeSummons = new List<ActiveSummonInstance>();

    // ── Emanation tracking (Magic Circles, future: Prayer, Auras, etc.) ──
    /// <summary>All active emanation effects (Magic Circles, future: Prayer, Auras, etc.).</summary>
    // Emanation state is now managed by EffectService._activeEmanations

    private class ActiveSummonInstance
    {
        public CharacterController Controller;
        public CharacterController Caster;
        public int RemainingRounds;
        public int TotalDurationRounds;
        public string SourceSpellId;
        public bool IsAlliedToPCs;
        public SummonCommand CurrentCommand;
        public bool IsConcentrationSummon;
        public bool HasEnteredPostConcentrationDuration;
    }

    /// <summary>
    /// Tracks whether we've already logged the "no actions but holding charge" reminder this turn.
    /// Prevents duplicate log spam while still informing the player.
    /// </summary>
    private bool _loggedHeldChargeNoActionsReminder;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        InitializeDiseaseAndPoisonDatabases();

        _turnService ??= gameObject.GetComponent<TurnService>() ?? gameObject.AddComponent<TurnService>();
        _turnService.OnTurnStarted += OnTurnStarted;
        _turnService.OnNewRound += OnNewRound;
        _turnService.OnInitiativeCountReached += OnInitiativeCountReached;
        _turnService.OnInitiativeCountRemoved += OnInitiativeCountRemoved;
        _turnService.OnCombatEnded += OnCombatEnded;
        _turnService.OnDelayedTurnResumed += OnDelayedTurnResumed; // combat basics step 15 (GameManager.TurnStart.cs)
        _turnService.OnDelayLost += OnDelayLost;
        _turnService.OnSuspendedTurnClosing += OnSuspendedTurnClosing;

        _movementService ??= gameObject.GetComponent<MovementService>() ?? gameObject.AddComponent<MovementService>();
        _movementService.Initialize(Grid, GetAllCharacters);

        _inputService ??= gameObject.GetComponent<InputService>() ?? gameObject.AddComponent<InputService>();
        _inputService.Initialize(
            mainCamera: _mainCam,
            canProcessInput: CanProcessWorldInput,
            shouldAllowGridClickThroughUi: ShouldAllowGridClickThroughUIBlock,
            secondaryClickHandler: HandleInputSecondaryClick,
            cancelActionHandler: HandleInputCancelRequested);
        _inputService.RegisterClickHandler(InputService.InputMode.Normal, HandleInputModeLeftClick);
        _inputService.RegisterClickHandler(InputService.InputMode.SelectingTarget, HandleInputModeLeftClick);
        _inputService.RegisterClickHandler(InputService.InputMode.SelectingMovement, HandleInputModeLeftClick);
        _inputService.RegisterClickHandler(InputService.InputMode.SelectingArea, HandleInputModeLeftClick);
        _inputService.RegisterClickHandler(InputService.InputMode.PlacingSummon, HandleInputModeLeftClick);
        _inputService.OnInventoryToggleRequested += HandleInventoryInput;
        _inputService.OnSkillsToggleRequested += HandleSkillsInput;
        _inputService.OnCharacterSheetToggleRequested += HandleCharacterSheetInput;

        _conditionService ??= gameObject.GetComponent<ConditionService>() ?? gameObject.AddComponent<ConditionService>();
        _conditionService.Initialize(GetAllCharacters);
        // ConditionService has no TurnService subscription of its own: GameManager drives it, once per turn and per
        // initiative count (OnTurnStarted, OnInitiativeCountReached) and at the round boundary (OnNewRound) (CMB-006).
        _conditionService.OnConditionExpired += HandleConditionExpired;

        _aiService ??= gameObject.GetComponent<AIService>() ?? gameObject.AddComponent<AIService>();
        _aiService.Initialize(this);

        _combatFlowService ??= gameObject.GetComponent<CombatFlowService>() ?? gameObject.AddComponent<CombatFlowService>();
        _combatFlowService.Initialize(this);

        _economyService ??= gameObject.GetComponent<EconomyService>() ?? gameObject.AddComponent<EconomyService>();
        _economyService.Initialize(this, () => CombatUI, partyGold);
        // Sync: EconomyService now owns the gold state; wire the event back to GameManager's legacy event.
        _economyService.OnGoldChanged += gold => OnGoldChanged?.Invoke(gold);
        // Transfer stash ownership to EconomyService.
        if (PartyStash != null)
            _economyService.PartyStash = PartyStash;
        else
            PartyStash = _economyService.PartyStash;

        // ── New extracted services ──
        _summoningService ??= gameObject.GetComponent<SummoningService>() ?? gameObject.AddComponent<SummoningService>();
        _summoningService.Initialize(this, () => CombatUI);

        _encounterService ??= gameObject.GetComponent<EncounterService>() ?? gameObject.AddComponent<EncounterService>();
        _encounterService.Initialize(this, () => CombatUI);

        _dispelMagicService ??= gameObject.GetComponent<DispelMagicService>() ?? gameObject.AddComponent<DispelMagicService>();
        _dispelMagicService.Initialize(
            () => CombatUI,
            () => GetAllCharacters(),
            () => UpdateAllStatsUI(),
            (target) => ClearResilientSphereState(target),
            (target) => HandleSummonDeathCleanup(target));

        _confusedBehaviorController ??= new ConfusedBehaviorController();
        _charmedBehaviorController ??= new CharmedBehaviorController();
        _fascinatedBehaviorController ??= new FascinatedBehaviorController();
        _frightenedBehaviorController ??= new FrightenedBehaviorController();

        turnUndeadSystem ??= gameObject.GetComponent<TurnUndeadSystem>() ?? gameObject.AddComponent<TurnUndeadSystem>();
        grappleSystem ??= gameObject.GetComponent<GrappleSystem>() ?? gameObject.AddComponent<GrappleSystem>();
        overrunSystem ??= gameObject.GetComponent<OverrunSystem>() ?? gameObject.AddComponent<OverrunSystem>();
        supportActions ??= gameObject.GetComponent<SupportActions>() ?? gameObject.AddComponent<SupportActions>();
        standardManeuvers ??= gameObject.GetComponent<StandardManeuvers>() ?? gameObject.AddComponent<StandardManeuvers>();

        turnUndeadSystem.Initialize(this);
        grappleSystem.Initialize(this);
        overrunSystem.Initialize(this);
        supportActions.Initialize(this);
        standardManeuvers.Initialize(this);

        // Command processor for unified action execution pipeline
        _commandProcessor = gameObject.GetComponent<CommandProcessor>() ?? gameObject.AddComponent<CommandProcessor>();
    }

    private void OnDestroy()
    {
        if (_turnService != null)
        {
            _turnService.OnTurnStarted -= OnTurnStarted;
            _turnService.OnNewRound -= OnNewRound;
            _turnService.OnInitiativeCountReached -= OnInitiativeCountReached;
            _turnService.OnInitiativeCountRemoved -= OnInitiativeCountRemoved;
            _turnService.OnCombatEnded -= OnCombatEnded;
        }

        if (_inputService != null)
        {
            _inputService.OnInventoryToggleRequested -= HandleInventoryInput;
            _inputService.OnSkillsToggleRequested -= HandleSkillsInput;
            _inputService.OnCharacterSheetToggleRequested -= HandleCharacterSheetInput;
        }

        if (_conditionService != null)
        {
            _conditionService.OnConditionExpired -= HandleConditionExpired;
        }

        _aiService?.Cleanup();
        _combatFlowService?.Cleanup();

        turnUndeadSystem?.Cleanup();
        grappleSystem?.Cleanup();
        overrunSystem?.Cleanup();
        supportActions?.Cleanup();
        standardManeuvers?.Cleanup();
    }

    private void Start()
    {
        _movementService ??= gameObject.GetComponent<MovementService>() ?? gameObject.AddComponent<MovementService>();
        _movementService.SetGrid(Grid);
        _movementService.Initialize(Grid, GetAllCharacters);

        Grid.GenerateGrid();
        CenterCamera();
        _mainCam = Camera.main;
        _inputService ??= gameObject.GetComponent<InputService>() ?? gameObject.AddComponent<InputService>();
        _inputService.SetCamera(_mainCam);

        // Initialize path preview for movement hover
        var previewGO = new GameObject("PathPreview");
        _pathPreview = previewGO.AddComponent<PathPreview>();

        // Initialize hover marker (X indicator on hovered square)
        var markerGO = new GameObject("HoverMarker");
        _hoverMarker = markerGO.AddComponent<HoverMarker>();

        // Initialize icon system
        IconManager.Init();
        CharacterHoverTooltipUI.EnsureInstance();

        // Initialize planar travel system (Phase 4)
        if (PlanarTravelSystem.Instance == null)
        {
            var planarGO = new GameObject("PlanarTravelSystem");
            planarGO.AddComponent<PlanarTravelSystem>();
        }
        else
        {
            PlanarTravelSystem.InitializePlaneDatabase();
        }

        // Initialize creature trap system (Phase 6-8)
        if (CreatureTrapSystem.Instance == null)
        {
            var trapGO = new GameObject("CreatureTrapSystem");
            trapGO.AddComponent<CreatureTrapSystem>();
        }

        // Check if character creation UI exists
        if (CharacterCreationUI != null)
        {
            WaitingForCharacterCreation = true;
            CharacterCreationUI.OnCreationComplete = OnCharacterCreationComplete;
            CharacterCreationUI.OnCreationComplete4 = OnCharacterCreationComplete4;
            Debug.Log("[GameManager] Waiting for character creation...");
        }
        else
        {
            // No creation UI - use default characters
            SetupCharacters();
            PromptEncounterSelection();
            Debug.Log("[GameManager] Initialization complete (default characters, waiting for encounter selection).");
        }
    }

    // ========== HELPER: Team/side queries ==========
    private bool IsPC(CharacterController c)
    {
        if (c == null) return false;
        return c.IsControllable;
    }

        /// <summary>Delegates to <see cref="TeamUtility.IsEnemy"/>.</summary>
    private bool IsEnemyTeam(CharacterController source, CharacterController target)
        => TeamUtility.IsEnemy(source, target);

    /// <summary>Delegates to <see cref="TeamUtility.IsAlly"/>.</summary>
    private bool IsAllyTeam(CharacterController source, CharacterController target)
        => TeamUtility.IsAlly(source, target);

    private bool IsAdjacent(CharacterController a, CharacterController b)
    {
        if (a == null || b == null || a.Stats == null || b.Stats == null || a.Stats.IsDead || b.Stats.IsDead)
            return false;

        int distance = a.GetMinimumDistanceToTarget(b, chebyshev: true);
        return distance == 1;
    }



    /// <summary>Get the 1-based PC index (1-4) for a given character, or 0 if not a PC.</summary>
    private int GetPCIndex(CharacterController c)
    {
        int idx = PCs.IndexOf(c);
        return idx >= 0 ? idx + 1 : 0;
    }

    /// <summary>
    /// Called when all characters have been created through the character creation UI.
    /// Supports both legacy 2-param callback and new 4-param array callback.
    /// </summary>
    private void OnCharacterCreationComplete(CharacterCreationData pc1Data, CharacterCreationData pc2Data)
    {
        // Legacy 2-PC callback — wrap into array with 2 entries
        WaitingForCharacterCreation = false;
        Debug.Log($"[GameManager] Character creation complete (2 PCs): {pc1Data.CharacterName}, {pc2Data.CharacterName}");
        SetupCreatedCharacters(new CharacterCreationData[] { pc1Data, pc2Data });
        ProcessCreationLevelUpsThenPromptEncounterSelection();
    }

    /// <summary>
    /// Called when all 4 characters have been created through the character creation UI.
    /// </summary>
    public void OnCharacterCreationComplete4(CharacterCreationData[] pcDataArray)
    {
        int partyCount = pcDataArray != null ? pcDataArray.Length : 0;
        Debug.Log($"[PlayNow] GameManager received creation complete callback. partyCount={partyCount}");

        if (pcDataArray == null || pcDataArray.Length == 0)
        {
            Debug.LogError("[PlayNow] Character creation completed with no character data. Cannot continue to encounter selection.");
            return;
        }

        WaitingForCharacterCreation = false;
        Debug.Log($"[GameManager] Character creation complete ({pcDataArray.Length} PCs)");
        SetupCreatedCharacters(pcDataArray);
        ProcessCreationLevelUpsThenPromptEncounterSelection();
    }


    private void ProcessCreationLevelUpsThenPromptEncounterSelection()
    {
        UpdateAllStatsUI();

        List<CharacterController> charactersNeedingLevelUp = new List<CharacterController>();
        if (PCs != null)
        {
            for (int i = 0; i < PCs.Count; i++)
            {
                CharacterController pc = PCs[i];
                if (pc == null || pc.Stats == null)
                    continue;

                if (pc.Stats.PendingLevelUps > 0)
                    charactersNeedingLevelUp.Add(pc);
            }
        }

        if (charactersNeedingLevelUp.Count == 0)
        {
            PromptEncounterSelection();
            return;
        }

        Debug.Log($"[GameManager] Processing creation level-up sequence for {charactersNeedingLevelUp.Count} character(s).");
        UiPostFightDecider.ShowLevelUps(charactersNeedingLevelUp, () =>
        {
            UpdateAllStatsUI();
            PromptEncounterSelection();
        });
    }

    internal void PromptEncounterSelection()
    {
        Debug.Log("[PlayNow] PromptEncounterSelection invoked.");
        NPCDatabase.Init();
        EnsurePartyStashInitialized();

        if (EncounterSelectionUI == null)
            EncounterSelectionUI = FindObjectOfType<EncounterSelectionUI>();
        if (EncounterSelectionUI == null)
            EncounterSelectionUI = gameObject.AddComponent<EncounterSelectionUI>();

        if (EncounterSelectionUI == null)
        {
            Debug.LogError("[PlayNow] EncounterSelectionUI could not be resolved. Encounter selection cannot be shown.");
            return;
        }

        PreCombatHubUI?.Close();
        StoreUI?.Close();
        SpellPreparationUI?.Close();
        PreCombatInventoryUI?.Close(suppressCallback: true);
        LootCollectionUI?.Close(invokeClosedCallback: false);
        Debug.Log($"[CombatReset] PromptEncounterSelection pre-open cleanup | preCombatUiAssigned={PreCombatInventoryUI != null} | preCombatUiOpen={(PreCombatInventoryUI != null && PreCombatInventoryUI.IsOpen)} | lootUiAssigned={LootCollectionUI != null} | lootUiOpen={(LootCollectionUI != null && LootCollectionUI.IsOpen)} | waitingLoot={WaitingForLootCollection}");
        WaitingForPreCombatInventory = false;
        ResetPostCombatLootCollectionState("PromptEncounterSelection");
        WaitingForEncounterSelection = true;

        var presets = NPCDatabase.ListEncounterPresets();
        int presetCount = presets != null ? presets.Count : 0;
        Debug.Log($"[PlayNow] Opening encounter selection UI. presets={presetCount}, partyCount={(PCs != null ? PCs.Count : 0)}");

        // Show all available encounters so the player can scroll and select any scenario.
        EncounterSelectionUI.Open(presets,
            onSelect: presetId =>
            {
                WaitingForEncounterSelection = false;
                _selectedEncounterPresetId = string.IsNullOrEmpty(presetId) ? "goblin_raiders" : presetId;
                Debug.Log($"[PlayNow] Encounter preset selected: {_selectedEncounterPresetId}");
                ApplyEncounterPreset(_selectedEncounterPresetId);
                OpenPreCombatHubPhase();
            },
            onStartRandomEncounter: (enemyIds, generated) =>
            {
                WaitingForEncounterSelection = false;
                int enemyCount = enemyIds != null ? enemyIds.Count : 0;
                Debug.Log($"[PlayNow] Random encounter selected. enemies={enemyCount}, generated={(generated != null)}");
                ApplyRandomEncounter(enemyIds, generated);
                OpenPreCombatHubPhase();
            },
            onCancel: () =>
            {
                WaitingForEncounterSelection = false;
                _selectedEncounterPresetId = "goblin_raiders";
                Debug.Log("[PlayNow] Encounter selection canceled. Falling back to goblin_raiders preset.");
                ApplyEncounterPreset(_selectedEncounterPresetId);
                OpenPreCombatHubPhase();
            },
            partyAverageLevel: GetCurrentPartyAverageLevel(),
            partyLevels: GetCurrentPartyLevels(),
            partySize: PCs != null ? PCs.Count : 4);
    }

    private void EnsurePartyStashInitialized()
    {
        if (_economyService != null)
        {
            _economyService.EnsurePartyStashInitialized();
            PartyStash = _economyService.PartyStash;
        }
        else
        {
            PartyStash ??= new PartyStash();
            if (!_partyStashSeeded)
            {
                PartyStash.SeedDefaultItemsIfEmpty();
                _partyStashSeeded = true;
            }
        }

        if (CurrentPhase != TurnPhase.PCTurn && CurrentPhase != TurnPhase.NPCTurn)
            PartyStash.Unlock();
    }

    public void RestorePartyAfterCombat()
    {
        EnsurePartyStashInitialized();

        if (AreaEffectManager.HasInstance)
            AreaEffectManager.Instance.ClearAllEffects();
        if (WindEffectManager.HasInstance)
            WindEffectManager.Instance.ClearAllWindEffects();
        ClearAllHolyAreas(); // Consecrate and Desecrate (batch 11 step 23, SPL-042)
        ClearAllFlamingSpheres(); // no sphere outlives its encounter (batch 15 step 14)
        ClearAreaDifficultTerrain(); // the cleared areas' difficult squares (batch 11 step 25)

        // Despawn any lingering summoned creatures from the finished combat.
        for (int i = _activeSummons.Count - 1; i >= 0; i--)
        {
            ActiveSummonInstance activeSummon = _activeSummons[i];
            if (activeSummon?.Controller == null)
                continue;

            // Its grapple and feint links end now, before the rest below reads the party, not at the end-of-frame
            // OnDestroy (CRE-311).
            activeSummon.Controller.ReleaseLinksOnLeavingPlay("summon dismissed after combat");
            Grid?.ClearCreatureOccupancy(activeSummon.Controller);
            Destroy(activeSummon.Controller.gameObject);
        }
        _activeSummons.Clear();
        _summonedAllies.Clear();
        _summonedEnemies.Clear();
        DestroyUnusedSummonAIProfiles(); // the despawned summons' AI profiles (AI-017)
        ClearAllMirrorImageEffects("combat reset");
        MeleeReactionService.ClearAll();
        CurseTracker.ClearAll();

        if (PCs == null || PCs.Count == 0)
            return;

        Vector2Int[] defaultRestPositions =
        {
            new Vector2Int(3, 6),
            new Vector2Int(3, 9),
            new Vector2Int(3, 12),
            new Vector2Int(3, 15)
        };

        if (Grid != null)
        {
            for (int i = 0; i < PCs.Count; i++)
            {
                CharacterController pc = PCs[i];
                if (pc != null)
                    Grid.ClearCreatureOccupancy(pc);
            }
        }

        for (int i = 0; i < PCs.Count; i++)
        {
            CharacterController pc = PCs[i];
            if (pc == null || pc.Stats == null || pc.gameObject == null || !pc.gameObject.activeInHierarchy)
                continue;

            CharacterStats stats = pc.Stats;

            // No started full-round action outlives its fight (combat basics step 22 review): cleared without loss, before
            // the slots are restored and StartNewTurn below, whose turn-start rule would otherwise spend a restored slot.
            pc.StartedFullRound = null;

            if (stats.IsRaging)
                stats.DeactivateRage();

            // The rest outlasts a wild shape (1 hour per druid level): the druid is in her own form, her gear back on,
            // before the effects, size and gear below are reset; the day's uses return (PHB p.37; CHR-020).
            WildShapeRules.RefreshForRest(pc);

            StatusEffectManager statusMgr = pc.StatusEffectManager;
            statusMgr?.RemoveAllEffects();
            // Death Knell, Silence and Align Weapon flags with no tracked effect left (SPL-003).
            EffectService.ClearAllClericSpell2Flags(stats);

            SpellcastingComponent spellComp = pc.Spellcasting;
            if (spellComp != null)
            {
                spellComp.ClearHeldTouchCharge("full rest");
                spellComp.RestoreAllSlots();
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
            stats.ResetCurrentSizeToBase();
            pc.UpdateVisualSize(false);

            stats.ActiveResistEnergyEffects?.Clear();
            stats.ActiveProtectionFromEnergyEffects?.Clear();
            stats.ActiveProtectionFromArrowsEffect = null;
            stats.ActiveStoneskinEffect = null;
            stats.ActiveDimensionalAnchorEffect = null;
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

            if (pc.ActivePoisons != null)
                pc.ActivePoisons.Clear();

            Inventory inventory = pc.InventoryComp?.CharacterInventory;
            if (inventory != null)
            {
                ClearTemporaryItemSpellEffects(inventory.RightHandSlot);
                ClearTemporaryItemSpellEffects(inventory.LeftHandSlot);
                ClearTemporaryItemSpellEffects(inventory.HandsSlot);
                ClearTemporaryItemSpellEffects(inventory.HeadSlot);
                ClearTemporaryItemSpellEffects(inventory.FaceEyesSlot);
                ClearTemporaryItemSpellEffects(inventory.NeckSlot);
                ClearTemporaryItemSpellEffects(inventory.TorsoSlot);
                ClearTemporaryItemSpellEffects(inventory.ArmorRobeSlot);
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

            stats.ClearNonlethalDamage();
            stats.TempHP = 0;
            stats.BonusMaxHP = 0;
            stats.CurrentHP = stats.TotalMaxHP;
            pc.SyncHPStateFromCurrentHP(emitLog: false);

            if (Grid != null && i < defaultRestPositions.Length)
            {
                SquareCell restCell = Grid.GetCell(defaultRestPositions[i]);
                if (restCell != null)
                    pc.MoveToCell(restCell, markAsMoved: false);
            }

            pc.StartNewTurn();
        }

        // ── Sprint 2: Ring daily/weekly/charge reset ──
        RingActivationManager.OnRest(PCs);

        // ── Wondrous item daily use reset ──
        WondrousItemActivation.OnRest(PCs);

        CombatUI?.SetTurnIndicator("Party Rested and Restored!");
        CombatUI?.ShowCombatLog(CombatLogHelper.Success("✅", "Party Rested and Restored!"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Success("💖", "HP and abilities fully recovered."));
        CombatUI?.ShowCombatLog(CombatLogHelper.Buff("⚔", "Ready for next encounter."));

        UpdateAllStatsUI();
    }

    private void ClearBattlefieldForEncounterLoopReset(string context)
    {
        string safeContext = string.IsNullOrWhiteSpace(context) ? "unspecified" : context;
        Debug.Log($"[BattlefieldReset] Clearing battlefield | context={safeContext} | phase={CurrentPhase}");

        if (_pathPreview != null)
            _pathPreview.HidePath();
        if (_hoverMarker != null)
            _hoverMarker.Hide();

        ClearAoEPreviewHighlights();
        _isAoETargeting = false;
        _uiAreaAimHeightFeet = null; // the PC aim's height (batch 16 step 5 review)
        _uiMoveElevationFeet = null; // the PC move's height (batch 16 step 7, DC9)
        _uiTumbleMode = TumbleMode.None; // the Tumble toggle goes with the move mode (combat basics step 14, D5)
        _currentAoECells = null;
        _lastAoEHoverPos = new Vector2Int(-1, -1);
        _lastLineHoverKey = new Vector2Int(int.MinValue, int.MinValue);
        _lastConeHoverKey = new Vector2Int(int.MinValue, int.MinValue);

        if (Grid != null)
            Grid.ClearAllHighlights();
        _highlightedCells.Clear();

        ClearAllActiveGreaseEffects();

        if (AreaEffectManager.HasInstance)
            AreaEffectManager.Instance.ClearAllEffects();
        if (WindEffectManager.HasInstance)
            WindEffectManager.Instance.ClearAllWindEffects();
        ClearAllHolyAreas(); // Consecrate and Desecrate (batch 11 step 23, SPL-042)
        ClearAllFlamingSpheres(); // no sphere outlives its encounter (batch 15 step 14)

        Debug.Log($"[BattlefieldReset] Battlefield cleared | context={safeContext}");
    }

    private void ResetCombatStateForNextEncounter(string context)
    {
        string safeContext = string.IsNullOrWhiteSpace(context) ? "unspecified" : context;
        int turnOrderCount = _turnService != null && _turnService.InitiativeOrder != null ? _turnService.InitiativeOrder.Count : 0;
        int activeNpcs = 0;
        if (NPCs != null)
        {
            for (int i = 0; i < NPCs.Count; i++)
            {
                CharacterController npc = NPCs[i];
                if (npc != null && npc.gameObject != null && npc.gameObject.activeSelf)
                    activeNpcs++;
            }
        }

        string currentCharacterName = CurrentCharacter != null && CurrentCharacter.Stats != null
            ? CurrentCharacter.Stats.CharacterName
            : "None";

        Debug.Log($"[CombatReset] ENTER | context={safeContext} | phase={CurrentPhase} | subPhase={CurrentSubPhase} | turnOrder={turnOrderCount} | currentCharacter={currentCharacterName} | activeNPCs={activeNpcs}");

        // The presentation (grouped AI turns step 9, S6): an open group closes and the queue empties, so everything the
        // reset does below applies at once.
        CombatPresentation.Clear();

        // No ward save outlives its encounter (WardSaveLedger, D6), nor a pending reaction (the acid spray, D1).
        WardSaveLedger.Clear();
        ClearAttackedReactions();
        // Nor the record of control a ward suppressed (R15): it names creatures of the fight that ended.
        _controlSuppressedByWard.Clear();
        // Nor an AI height plan (batch 16 step 8 review): the pooled controllers are reused (CRE-046).
        _aiService?.ClearHeightPlans();
        // Nor the battle-start awareness (combat basics step 22b): it names creatures of the fight that ended.
        BattleStartAwareness = null;
        // Nor its light (batch 17 step 5): the next fight starts bright, with no light source.
        LightField.Clear();
        PartyView.Clear(); // nor the bodies the party saw (batch 17 step 16)
        PartyLog.Clear(); // nor whose numbers its log lines printed (batch 17 step 22b)

        // Nor an item retrieved into a hand (D7, batch 13 step 14): the next fight starts with it stowed.
        // Nor an AI damage memory (batch 14 step 2): it names creatures of the fight that ended.
        // Nor a gaze stance (batch 16 step 13): the next fight starts looking normally, shut eyes opened.
        // Nor a running record (combat basics step 13): rounds restart at 1, and the next fight starts rested.
        foreach (CharacterController c in GetAllCharacters())
        {
            c?.ClearRetrievedItem();
            c?.ClearComponentInHand(); // combat basics step 21: nor a spell component taken in hand in a grapple (CMB-295)
            c?.DamageMemory.Clear();
            c?.Memory.Clear(); // batch 17 step 14: nor what it learned of the others (DC12)
            GazeRules.ClearStance(c, this);
            c?.RunTracker.Clear();
            if (c != null) c.ActiveTumble = null; // combat basics step 14: no tumble outlives its move
            if (c != null) { c.ReadiedAction = null; c.ReadiedActionLapsedRound = CharacterController.NoReadiedActionLapse; c.ClearReadiedCounterspell(); c.ChargeInProgress = false; c.StartedFullRound = null; } // step 16: nor a readied action, counterspell or charge its fight
            if (c?.Stats != null) { c.Stats.StunningFistDeclared = false; c.Stats.StunningFistAttemptedThisRound = false; } // step 19 review: no Stunning Fist declaration outlives its fight
        }

        StopAllCoroutines();
        _turnService?.StopAllCoroutines();

        EndAttackSequence();
        EndThrownAttackSequence();
        ResetOffHandTurnState();
        ClearDisarmSequenceState();
        ClearSunderSequenceState();

        _waitingForAoOConfirmation = false;
        _pendingAoOAction = null;
        _spellcastProvocationCancelled = false;
        ClearSpellcastResourceSnapshot();
        ClearCounterTripPrompt(hideDialog: true);
        ClearGrappleEscapeOppositionPrompt();
        ClearReadiedPrompt();
        ClearOverrunResponsePrompt();

        _isSelectingWithdraw = false;
        _selectingFullRoundMove = null;
        _mamStage = MoveAttackMoveStage.None; // combat basics step 18
        _isSelectingBreakWallTarget = false;
        _isSelectingSpecialAttack = false;
        _pendingDisarmUseOffHandSelection = false;
        _pendingSunderUseOffHandSelection = false;

        // Every open cast ends with its own state (spell, metamagic, choices, scroll, wand and F12 source; batch 11 step 4).
        EndAllCasts("combat reset (" + safeContext + ")");
        _pendingNaturalAttackSequenceIndex = -1;
        _pendingNaturalAttackIsHasteExtra = false;

        _isConfirmingSelfAoE = false;
        _pendingSelfAoECells = null;
        _pendingSelfAoETargets = null;

        _chargeTarget = null;
        _pendingChargePath.Clear();
        _pendingChargeBullRush = false;

        _isAwaitingRangedRetargetSelection = false;
        _rangedRetargetSelectionCancelled = false;
        _selectedRangedRetarget = null;
        _retargetStepTargets = null;
        _isAwaitingFullAttackFiveFootStepSelection = false;
        _fullAttackFiveFootStepSelectionCancelled = false;
        _fullAttackFiveFootStepWasTaken = false;
        _fullAttackFiveFootStepRequireReachableTarget = false;
        _fullAttackFiveFootStepRangedMode = false;

        _isSelectingTurnUndead = false;
        _turnUndeadPendingInvoker = null;
        _turnUndeadPendingGreater = false;

        ClearOverrunDestinationSelectionState();
        ClearOverrunChoiceState();
        ClearFreeAdjacentGrappleMoveSelectionState();
        ClearGrappleMoveSelectionState();

        ClearBattlefieldForEncounterLoopReset(safeContext);
        DestroyUnusedSummonAIProfiles(); // the last fight's summons' AI profiles (AI-017)

        // The energy damage a continuing party member took belongs to the last fight (the AI's energy choice reads it,
        // CharacterStats.LastEnergyDamageTaken; batch 11 step 22).
        // So does a total defense taken in its last round (PHB p.142: until the creature's next turn; CMB-179).
        if (PCs != null)
            for (int i = 0; i < PCs.Count; i++)
                if (PCs[i] != null && PCs[i].Stats != null)
                {
                    PCs[i].Stats.LastEnergyDamageTaken = null;
                    PCs[i].EndTotalDefense();
                    // So does its height (batch 16 step 3, DR7): a continuing party member starts the next encounter on
                    // the ground, as a new creature in a reused slot does (ResetForNewCreature, CRE-046).
                    PCs[i].SetElevation(0, "encounter reset");
                    PCs[i].AerialFlight.Clear(); // batch 16 step 7: nor has it landed, flown or dived
                    // So do its remembered squares, pinpoints and auto-miss counts (AI-021): the tracker held creatures of
                    // the last fight, and a reused enemy slot is a different creature.
                    PCs[i].GetComponent<LastKnownPositionTracker>()?.ClearAllPositions();
                    PCs[i].Hiding = null; // nor does it still hide from them (batch 17 step 10)
                    PCs[i].Memory.Clear(); // a party member out of the fight's lists too (batch 17 step 14)
                }

        if (Grid != null)
        {
            if (PCs != null)
            {
                for (int i = 0; i < PCs.Count; i++)
                {
                    CharacterController pc = PCs[i];
                    if (pc == null)
                        continue;

                    Grid.ClearCreatureOccupancy(pc);
                    if (pc.gameObject != null && pc.gameObject.activeInHierarchy)
                        Grid.SetCreatureOccupancy(pc, pc.GridPosition, pc.GetVisualSquaresOccupied());
                }
            }

            if (NPCs != null)
            {
                for (int i = 0; i < NPCs.Count; i++)
                {
                    CharacterController npc = NPCs[i];
                    if (npc == null)
                        continue;

                    Grid.ClearCreatureOccupancy(npc);
                    npc.GridPosition = new Vector2Int(-1000, -1000);
                    if (npc.transform != null)
                        npc.transform.position = new Vector3(-1000f, -1000f, 0f);
                    if (npc.gameObject != null)
                        npc.gameObject.SetActive(false);
                }
            }
        }

        _previewThreatenedSquares?.Clear();
        InvalidatePreviewThreats();

        _turnService?.ForceResetWithoutCallbacks($"ResetCombatStateForNextEncounter:{safeContext}");

        WaitingForPreCombatInventory = false;
        WaitingForLootCollection = false;
        WaitingForEncounterSelection = false;
        _postCombatLootCollectionTriggered = false;
        CurrentPhase = TurnPhase.CombatOver;
        TurnControl.CombatEnded(); // presentation only (grouped AI turns): the pacing kind
        CurrentSubPhase = PlayerSubPhase.ChoosingAction;

        CombatUI?.ResetAllUI(clearCombatLog: true);
        CloseDefeatScreen();
        ClearCombatSidesSeen();

        int turnOrderAfter = _turnService != null && _turnService.InitiativeOrder != null ? _turnService.InitiativeOrder.Count : 0;
        Debug.Log($"[CombatReset] EXIT | context={safeContext} | phase={CurrentPhase} | subPhase={CurrentSubPhase} | turnOrder={turnOrderAfter}");
    }

    private static void ClearTemporaryItemSpellEffects(ItemData item)
    {
        if (item == null || item.ActiveSpellEffects == null || item.ActiveSpellEffects.Count == 0)
            return;

        item.ActiveSpellEffects.Clear();
    }

    public void RegisterCombatLoopCompletion(int lootedCount)
    {
        CompletedCombatCount++;
        TotalLootItemsCollected += Mathf.Max(0, lootedCount);

        int encounterXp = 0;
        foreach (CharacterController enemy in GetDefeatedEnemiesForXP())
        {
            if (enemy == null || enemy.Stats == null || enemy.Stats.CompanionOfNpc) // a companion is in its NPC's CR (batch 15 step 8, DC8)
                continue;

            encounterXp += ChallengeRatingUtils.GetXpForCr(ExperienceCalculator.GetChallengeRating(enemy));
        }

        TotalEncounterXPDefeated += Mathf.Max(0, encounterXp);
    }

    /// <summary>The last stage after a won fight (RunPostFight): resets the combat state and shows the session's numbers. The decider says what comes next.</summary>
    private void EndPostFight()
    {
        EnsurePartyStashInitialized();
        PartyStash?.Unlock();

        Debug.Log($"[CombatReset] EndPostFight PRE reset | waitingLoot={WaitingForLootCollection} | lootTriggered={_postCombatLootCollectionTriggered} | lootUiAssigned={LootCollectionUI != null} | lootUiOpen={(LootCollectionUI != null && LootCollectionUI.IsOpen)}");
        ResetCombatStateForNextEncounter("EndPostFight");
        Debug.Log($"[CombatReset] EndPostFight POST reset | waitingLoot={WaitingForLootCollection} | lootTriggered={_postCombatLootCollectionTriggered} | phase={CurrentPhase} | subPhase={CurrentSubPhase}");

        WaitingForLootCollection = false;
        WaitingForPreCombatInventory = false;
        WaitingForEncounterSelection = false;
        CurrentPhase = TurnPhase.CombatOver;

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"📊 Combat Loop Stats — Fights: {CompletedCombatCount} | Loot Items: {TotalLootItemsCollected} | XP Defeated: {TotalEncounterXPDefeated}"));
    }

    public void ExitCombatLoopToMenu()
    {
        WaitingForLootCollection = false;
        WaitingForPreCombatInventory = false;
        WaitingForEncounterSelection = false;

        EnsurePartyStashInitialized();
        PartyStash?.Unlock();
        CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("🛑", "Combat loop exited."));

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private List<CharacterController> GetActivePartyMembersForPreCombat()
    {
        List<CharacterController> partyMembers = new List<CharacterController>();
        if (PCs == null)
            return partyMembers;

        for (int i = 0; i < PCs.Count; i++)
        {
            CharacterController pc = PCs[i];
            if (pc != null && pc.gameObject != null && pc.gameObject.activeInHierarchy && pc.Stats != null && !pc.Stats.IsDead)
                partyMembers.Add(pc);
        }

        return partyMembers;
    }

    private bool IsPreparedCaster(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return false;

        CharacterStats stats = character.Stats;
        // The prepared classes are CasterClassRegistry's Prepared kind (wizard, cleric, druid, adept; batch 15 step 10).
        bool isPreparedCasterClass =
            SpellcastingComponent.HasPreparedCastingClass(stats) ||
            stats.HasClass("Bard") ||
            stats.HasClass("Paladin") ||
            stats.HasClass("Ranger");

        if (!isPreparedCasterClass)
            return false;

        SpellcastingComponent spellComp = character.Spellcasting;
        return spellComp != null && spellComp.SpellSlots != null && spellComp.SpellSlots.Count > 0;
    }

    private bool HasAnyPreparedSpell(CharacterController character)
    {
        if (character == null)
            return false;

        SpellcastingComponent spellComp = character.Spellcasting;
        if (spellComp == null || spellComp.SpellSlots == null)
            return false;

        return spellComp.GetPreparedCasterClassNames().Any(className => spellComp.HasPreparedSpellForClass(className));
    }

    private List<CharacterController> GetUnpreparedPreparedCasters(List<CharacterController> partyMembers)
    {
        List<CharacterController> unprepared = new List<CharacterController>();
        if (partyMembers == null)
            return unprepared;

        for (int i = 0; i < partyMembers.Count; i++)
        {
            CharacterController member = partyMembers[i];
            if (!IsPreparedCaster(member))
                continue;

            SpellcastingComponent spellComp = member.Spellcasting;
            if (spellComp == null)
                continue;

            if (spellComp.GetUnpreparedCasterClassNames().Count > 0)
                unprepared.Add(member);
        }

        return unprepared;
    }

    private List<string> BuildSpellPreparationStatusLines(List<CharacterController> partyMembers)
    {
        List<string> lines = new List<string>();
        if (partyMembers == null)
            return lines;

        for (int i = 0; i < partyMembers.Count; i++)
        {
            CharacterController member = partyMembers[i];
            if (!IsPreparedCaster(member))
                continue;

            SpellcastingComponent spellComp = member.Spellcasting;
            if (spellComp == null)
                continue;

            string name = member != null && member.Stats != null ? member.Stats.CharacterName : "Unknown";
            List<string> missingClasses = spellComp.GetUnpreparedCasterClassNames();
            if (missingClasses.Count == 0)
            {
                lines.Add($"✓ {name}: Prepared");
            }
            else
            {
                lines.Add($"⚠️ {name}: Missing {string.Join(", ", missingClasses)} prep");
            }
        }

        return lines;
    }

    private StoreInventory EnsureStoreInventoryInitialized()
    {
        if (_economyService != null)
            return _economyService.EnsureStoreInventoryInitialized();

        StoreInventory storeInventory = StoreInventory.Instance;
        if (storeInventory == null)
            storeInventory = gameObject.GetComponent<StoreInventory>() ?? gameObject.AddComponent<StoreInventory>();

        return storeInventory;
    }

    private void OpenPreCombatHubPhase()
    {
        EnsurePartyStashInitialized();
        EnsureStoreInventoryInitialized();

        if (PreCombatHubUI == null)
            PreCombatHubUI = FindObjectOfType<PreCombatHubUI>();
        if (PreCombatHubUI == null)
            PreCombatHubUI = gameObject.AddComponent<PreCombatHubUI>();

        List<CharacterController> partyMembers = GetActivePartyMembersForPreCombat();
        PartyStash.Unlock();
        WaitingForPreCombatInventory = true;

        Debug.Log($"[PreCombatHub] Opening pre-combat hub for encounter '{_selectedEncounterPresetId}'. partyMembers={partyMembers.Count}");
        Debug.Log($"[Store] Store opened with {StoreInventory.Instance.GetItemsByCategory("All").Count} items");
        Debug.Log($"[Store] Party has {PartyGold} gp");

        PreCombatHubUI.Open(
            onOpenStore: () => OpenStoreFromPreCombat(partyMembers),
            onOpenInventory: () => OpenInventoryFromPreCombat(partyMembers),
            onOpenSpellPreparation: () => OpenSpellPreparationFromPreCombat(partyMembers),
            onStartEncounter: () => StartEncounterFromPreCombat("Hub.StartEncounter"),
            onBackToEncounterSelection: () =>
            {
                WaitingForPreCombatInventory = false;
                PartyStash.Unlock();
                PreCombatHubUI?.Close();
                PromptEncounterSelection();
            },
            spellcasterStatusLines: BuildSpellPreparationStatusLines(partyMembers),
            onOpenCraftingWorkshop: () => OpenCraftingWorkshopFromPreCombat(partyMembers));
    }

    private CraftingWorkshopUI _craftingWorkshopUI;

    private void OpenCraftingWorkshopFromPreCombat(List<CharacterController> partyMembers)
    {
        // Find the first party member with any item creation feat
        CharacterController crafter = null;
        foreach (var member in partyMembers)
        {
            if (member != null && member.Stats != null && CraftingValidator.HasAnyCraftingFeat(member.Stats))
            {
                crafter = member;
                break;
            }
        }

        if (crafter == null)
        {
            Debug.Log("[CraftingWorkshop] No party members have item creation feats.");
            // TODO: Show a message to the player
            return;
        }

        if (_craftingWorkshopUI == null)
            _craftingWorkshopUI = FindObjectOfType<CraftingWorkshopUI>();
        if (_craftingWorkshopUI == null)
            _craftingWorkshopUI = gameObject.AddComponent<CraftingWorkshopUI>();

        PreCombatHubUI?.HideMenu();

        var spellComp = crafter.Spellcasting;
        var invComp = crafter.InventoryComp;
        var inventory = invComp != null ? invComp.CharacterInventory : null;

        _craftingWorkshopUI.Open(
            crafter.Stats,
            spellComp,
            inventory,
            onClose: () => ReturnToPreCombatHubFromSubWindow("CraftingWorkshop.Back"),
            partyMembers: partyMembers);

        Debug.Log($"[CraftingWorkshop] Opened for {crafter.Stats.CharacterName}");
    }

    private void OpenInventoryFromPreCombat(List<CharacterController> partyMembers)
    {
        EnsurePartyStashInitialized();

        if (PreCombatInventoryUI == null)
            PreCombatInventoryUI = FindObjectOfType<PreCombatInventoryUI>();
        if (PreCombatInventoryUI == null)
            PreCombatInventoryUI = gameObject.AddComponent<PreCombatInventoryUI>();

        PreCombatHubUI?.HideMenu();
        PartyStash.Unlock();

        PreCombatInventoryUI.Open(
            PartyStash,
            partyMembers,
            onBeginCombat: () => StartEncounterFromPreCombat("Stash.BeginCombat"),
            onBack: () => ReturnToPreCombatHubFromSubWindow("Stash.Back"));
    }

    private void OpenStoreFromPreCombat(List<CharacterController> partyMembers)
    {
        EnsurePartyStashInitialized();
        EnsureStoreInventoryInitialized();

        StoreUI storeUI = StoreUI;
        if (storeUI == null)
            storeUI = FindObjectOfType<StoreUI>();
        if (storeUI == null)
            storeUI = gameObject.AddComponent<StoreUI>();

        StoreUI = storeUI;
        PreCombatHubUI?.HideMenu();

        storeUI.ShowStore(
            PartyStash,
            partyMembers,
            onBackToMenu: () => ReturnToPreCombatHubFromSubWindow("Store.Back"),
            onStartEncounter: () => StartEncounterFromPreCombat("Store.StartEncounter"));
    }

    private void OpenSpellPreparationFromPreCombat(List<CharacterController> partyMembers)
    {
        PreCombatHubUI?.HideMenu();

        ShowSpellPreparation(
            partyMembers,
            onComplete: () =>
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("🔮", "Spell preparation complete. Returning to pre-combat menu."));
                ReturnToPreCombatHubFromSubWindow("SpellPrep.Done");
            },
            onBackToMenu: () => ReturnToPreCombatHubFromSubWindow("SpellPrep.Back"),
            onStartEncounter: () => StartEncounterFromPreCombat("SpellPrep.StartEncounter"));
    }

    private void ReturnToPreCombatHubFromSubWindow(string source)
    {
        Debug.Log($"[PreCombatHub] Returning from sub-window: {source}");
        EnsurePartyStashInitialized();
        PartyStash.Unlock();
        WaitingForPreCombatInventory = true;

        List<CharacterController> partyMembers = GetActivePartyMembersForPreCombat();
        PreCombatHubUI?.UpdateSpellPreparationStatus(BuildSpellPreparationStatusLines(partyMembers));
        PreCombatHubUI?.ShowMenu();
    }

    private void StartEncounterFromPreCombat(string source)
    {
        Debug.Log($"[PreCombatHub] Start encounter requested from {source}");

        List<CharacterController> partyMembers = GetActivePartyMembersForPreCombat();
        List<CharacterController> unpreparedCasters = GetUnpreparedPreparedCasters(partyMembers);

        if (unpreparedCasters.Count > 0)
        {
            List<string> warnings = new List<string>();
            for (int i = 0; i < unpreparedCasters.Count; i++)
            {
                CharacterController caster = unpreparedCasters[i];
                string name = caster != null && caster.Stats != null ? caster.Stats.CharacterName : "Unknown";
                SpellcastingComponent spellComp = caster != null ? caster.Spellcasting : null;
                List<string> missingClasses = spellComp != null ? spellComp.GetUnpreparedCasterClassNames() : new List<string>();

                if (missingClasses.Count == 0)
                    warnings.Add($"{name}: spells not prepared");
                else
                    warnings.Add($"{name}: {string.Join(", ", missingClasses)} spells not prepared");
            }

            string message = "Warning:\n" + string.Join("\n", warnings) + "\n\nUnprepared classes cannot cast spells in combat. Prepare spells now?";

            if (CombatUI != null)
            {
                CombatUI.ShowConfirmationDialog(
                    title: "Unprepared Spellcasters",
                    message: message,
                    confirmLabel: "Prepare Spells",
                    cancelLabel: "Fight Anyway",
                    onConfirm: () =>
                    {
                        if (StoreUI != null && StoreUI.IsOpen)
                            StoreUI.Close();
                        if (PreCombatInventoryUI != null && PreCombatInventoryUI.IsOpen)
                            PreCombatInventoryUI.Close(suppressCallback: true);

                        OpenSpellPreparationFromPreCombat(unpreparedCasters);
                    },
                    onCancel: () => ForceStartEncounterFromPreCombat(source + ".FightAnyway"));
                return;
            }

            Debug.LogWarning("[PreCombatHub] CombatUI unavailable for unprepared warning. Proceeding to combat.");
        }

        ForceStartEncounterFromPreCombat(source);
    }

    private void ForceStartEncounterFromPreCombat(string source)
    {
        Debug.Log($"[PreCombatHub] Forcing encounter start from {source}");
        WaitingForPreCombatInventory = false;

        PreCombatHubUI?.Close();
        if (StoreUI != null && StoreUI.IsOpen)
            StoreUI.Close();
        if (PreCombatInventoryUI != null && PreCombatInventoryUI.IsOpen)
            PreCombatInventoryUI.Close(suppressCallback: true);
        if (SpellPreparationUI != null && SpellPreparationUI.IsOpen)
            SpellPreparationUI.Close();

        PartyStash.Lock();
        StartCombat();
    }

    private void ShowSpellPreparation(
        List<CharacterController> party,
        System.Action onComplete,
        System.Action onBackToMenu = null,
        System.Action onStartEncounter = null)
    {
        SpellPreparationUI spellPrepUI = SpellPreparationUI;
        if (spellPrepUI == null)
            spellPrepUI = FindObjectOfType<SpellPreparationUI>();

        if (spellPrepUI == null)
        {
            Debug.Log("[SpellPrep] SpellPreparationUI not found in scene. Creating runtime instance.");
            GameObject uiObj = new GameObject("SpellPreparationUI");
            spellPrepUI = uiObj.AddComponent<SpellPreparationUI>();

            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas != null)
            {
                uiObj.transform.SetParent(canvas.transform, false);
                spellPrepUI.BuildUI(canvas);
            }
            else
            {
                Debug.LogWarning("[SpellPrep] No Canvas found for spell prep UI. Skipping preparation step.");
                onComplete?.Invoke();
                return;
            }
        }

        SpellPreparationUI = spellPrepUI;
        spellPrepUI.Show(party, onComplete, onBackToMenu, onStartEncounter);
    }

    private int GetCurrentPartyAverageLevel()
    {
        if (PCs == null || PCs.Count == 0)
            return 3;

        int total = 0;
        int count = 0;
        for (int i = 0; i < PCs.Count; i++)
        {
            CharacterController pc = PCs[i];
            if (pc == null || pc.Stats == null)
                continue;

            total += Mathf.Max(1, pc.Stats.Level);
            count++;
        }

        if (count == 0)
            return 3;

        return Mathf.Max(1, Mathf.RoundToInt((float)total / count));
    }

    private List<int> GetCurrentPartyLevels()
    {
        List<int> levels = new List<int>();
        if (PCs == null)
            return levels;

        for (int i = 0; i < PCs.Count; i++)
        {
            CharacterController pc = PCs[i];
            if (pc == null || pc.Stats == null)
                continue;

            levels.Add(Mathf.Max(1, pc.Stats.Level));
        }

        return levels;
    }

    private void ApplyRandomEncounter(List<string> enemyIds, GeneratedRandomEncounter generated)
    {
        _selectedEncounterPresetId = "random_encounter";
        _activeEncounterEnemyIds.Clear();

        if (enemyIds != null)
        {
            for (int i = 0; i < enemyIds.Count; i++)
            {
                string id = enemyIds[i];
                if (!string.IsNullOrWhiteSpace(id))
                    _activeEncounterEnemyIds.Add(id);
            }
        }

        if (_activeEncounterEnemyIds.Count == 0)
        {
            _activeEncounterEnemyIds.Add("goblin_warchief");
            _activeEncounterEnemyIds.Add("hobgoblin_sergeant");
            _activeEncounterEnemyIds.Add("skeleton_archer");
        }

        _isGrappleTestEncounter = false;
        _isGreaseTestEncounter = false;
        _isFeintSneakTestEncounter = false;
        _isTurnUndeadTestEncounter = false;
        _isArmorTargetingTestEncounter = false;
        _isTigerHuntTestEncounter = false;
        _isOgreBattleTestEncounter = false;
        _isShieldBashTestEncounter = false;
        _isCelestialTemplateTestEncounter = false;
        _isFiendishTemplateTestEncounter = false;
        _isSummonMonsterTestEncounter = false;
        _isNpcMagicMissileTestEncounter = false;
        _isProtectionFromEvilTestEncounter = false;
        _isWindDispersionTestEncounter = false;
        _isObscuringMistRangedOnlyTestEncounter = false;
        _isDisruptUndeadTestEncounter = false;
        _isTrueStrikeTestEncounter = false;
        _isWizardSpellTestEncounter = false;
        _isClericSpellTestEncounter = false;
        _isCharmPersonTestEncounter = false;
        _isSleepSpellTestEncounter = false;
        _isMirrorImageTestEncounter = false;

        // Detect custom encounters via the IsCustomEncounter marker from the builder UI
        _isCustomEncounter = (generated != null && generated.IsCustomEncounter);
        if (_isCustomEncounter && _activeEncounterEnemyIds.Count > 0)
        {
            List<Vector2Int> pcPositions = new List<Vector2Int>();
            if (PCs != null)
            {
                foreach (var pc in PCs)
                {
                    if (pc != null) pcPositions.Add(pc.GridPosition);
                }
            }
            _customEncounterSpawnPositions = CustomEncounterBuilderUI.CalculateSpawnPositions(
                _activeEncounterEnemyIds.Count, pcPositions);
            Debug.Log($"[CustomEncounter] Computed {_customEncounterSpawnPositions.Length} non-overlapping spawn positions for {_activeEncounterEnemyIds.Count} creatures.");
        }
        else
        {
            _customEncounterSpawnPositions = null;
        }

        RestoreStandardPartyLayout();
        SetupEnemyEncounter(_activeEncounterEnemyIds);
        SetupNPCIcons();
        UpdateAllStatsUI();

        if (generated != null)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🎲", $"Random encounter loaded: {generated.BuildHeaderLine()} • XP {generated.TotalXP}"));
        else if (_isCustomEncounter)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("⚔️", $"Custom encounter loaded with {_activeEncounterEnemyIds.Count} creatures."));
        else
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🎲", "Random encounter loaded."));
    }

    private void ApplyEncounterPreset(string presetId)
    {
        EncounterPreset preset = NPCDatabase.GetEncounterPreset(presetId);
        _activeEncounterEnemyIds.Clear();
        _isGrappleTestEncounter = string.Equals(presetId, GrappleTestPresetId, StringComparison.Ordinal);
        _isGreaseTestEncounter = string.Equals(presetId, GreaseTestPresetId, StringComparison.Ordinal);
        _isFeintSneakTestEncounter = string.Equals(presetId, FeintSneakTestPresetId, StringComparison.Ordinal);
        _isTurnUndeadTestEncounter = string.Equals(presetId, TurnUndeadTestPresetId, StringComparison.Ordinal);
        _isArmorTargetingTestEncounter = string.Equals(presetId, ArmorTargetingTestPresetId, StringComparison.Ordinal);
        _isTigerHuntTestEncounter = string.Equals(presetId, TigerHuntTestPresetId, StringComparison.Ordinal);
        _isOgreBattleTestEncounter = string.Equals(presetId, OgreBattleTestPresetId, StringComparison.Ordinal);
        _isShieldBashTestEncounter = string.Equals(presetId, ShieldBashTestPresetId, StringComparison.Ordinal);
        _isCelestialTemplateTestEncounter = string.Equals(presetId, CelestialTemplateTestPresetId, StringComparison.Ordinal);
        _isFiendishTemplateTestEncounter = string.Equals(presetId, FiendishTemplateTestPresetId, StringComparison.Ordinal);
        _isSummonMonsterTestEncounter = string.Equals(presetId, SummonMonsterTestPresetId, StringComparison.Ordinal);
        _isNpcMagicMissileTestEncounter = string.Equals(presetId, NPCMagicMissileTestPresetId, StringComparison.Ordinal);
        _isProtectionFromEvilTestEncounter = string.Equals(presetId, ProtectionFromEvilTestPresetId, StringComparison.Ordinal);
        _isWindDispersionTestEncounter = string.Equals(presetId, WindDispersionTestPresetId, StringComparison.Ordinal);
        _isObscuringMistRangedOnlyTestEncounter = string.Equals(presetId, ObscuringMistRangedOnlyTestPresetId, StringComparison.Ordinal);
        _isDisruptUndeadTestEncounter = string.Equals(presetId, DisruptUndeadTestPresetId, StringComparison.Ordinal);
        _isTrueStrikeTestEncounter = string.Equals(presetId, TrueStrikeTestPresetId, StringComparison.Ordinal);
        _isWizardSpellTestEncounter = string.Equals(presetId, WizardSpellTestPresetId, StringComparison.Ordinal);
        _isClericSpellTestEncounter = string.Equals(presetId, ClericSpellTestPresetId, StringComparison.Ordinal);
        _isCharmPersonTestEncounter = string.Equals(presetId, CharmPersonTestPresetId, StringComparison.Ordinal);
        _isSleepSpellTestEncounter = string.Equals(presetId, SleepSpellTestPresetId, StringComparison.Ordinal);
        _isMirrorImageTestEncounter = string.Equals(presetId, MirrorImageTestPresetId, StringComparison.Ordinal);

        if (preset != null && preset.NPCIds != null && preset.NPCIds.Count > 0)
        {
            _activeEncounterEnemyIds.AddRange(preset.NPCIds);
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🧭", $"Encounter selected: {preset.DisplayName}"));
        }
        else
        {
            _activeEncounterEnemyIds.Add("goblin_warchief");
            _activeEncounterEnemyIds.Add("hobgoblin_sergeant");
            _activeEncounterEnemyIds.Add("skeleton_archer");
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🧭", "Encounter fallback selected: Goblin Raiders"));
        }

        if (_isGrappleTestEncounter)
            ConfigureGrappleTestParty();
        else if (_isGreaseTestEncounter)
            ConfigureGreaseTestParty();
        else if (_isFeintSneakTestEncounter)
            ConfigureFeintSneakTestParty();
        else if (_isTurnUndeadTestEncounter)
            ConfigureTurnUndeadTestParty();
        else if (_isArmorTargetingTestEncounter)
            ConfigureArmorTargetingTestParty();
        else if (_isTigerHuntTestEncounter)
            ConfigureTigerHuntTestParty();
        else if (_isOgreBattleTestEncounter)
            ConfigureOgreBattleTestParty();
        else if (_isShieldBashTestEncounter)
            ConfigureShieldBashTestParty();
        else if (_isCelestialTemplateTestEncounter)
            ConfigureCelestialTemplateTestParty();
        else if (_isFiendishTemplateTestEncounter)
            ConfigureFiendishTemplateTestParty();
        else if (_isSummonMonsterTestEncounter)
            ConfigureSummonMonsterTestParty();
        else if (_isNpcMagicMissileTestEncounter)
            ConfigureNpcMagicMissileTestParty();
        else if (_isProtectionFromEvilTestEncounter)
            ConfigureProtectionFromEvilTestParty();
        else if (_isWindDispersionTestEncounter)
            ConfigureWindDispersionTestParty();
        else if (_isObscuringMistRangedOnlyTestEncounter)
            ConfigureObscuringMistRangedOnlyTestParty();
        else if (_isDisruptUndeadTestEncounter)
            ConfigureDisruptUndeadTestParty();
        else if (_isTrueStrikeTestEncounter)
            ConfigureTrueStrikeTestParty();
        else if (_isWizardSpellTestEncounter)
            ConfigureWizardSpellTestParty();
        else if (_isClericSpellTestEncounter)
            ConfigureClericSpellTestParty();
        else if (_isCharmPersonTestEncounter)
            ConfigureCharmPersonTestParty();
        else if (_isSleepSpellTestEncounter)
            ConfigureSleepSpellTestParty();
        else if (_isMirrorImageTestEncounter)
            ConfigureMirrorImageTestParty();
        else
            RestoreStandardPartyLayout();

        SetupEnemyEncounter(_activeEncounterEnemyIds);
        SetupNPCIcons();
        UpdateAllStatsUI();
    }
    /// <summary>
    /// Set up characters from character creation data (supports 2-4 PCs).
    /// </summary>
    private void SetupCreatedCharacters(CharacterCreationData[] pcDataArray)
    {
        RaceDatabase.Init();
        ItemDatabase.Init();
        FeatDefinitions.Init();

        Sprite pcAliveFallback = LoadSprite("Sprites/pc_alive");
        Sprite pcDead = LoadSprite("Sprites/pc_dead");

        // PC starting positions
        Vector2Int[] pcPositions = new Vector2Int[]
        {
            new Vector2Int(3, 6),
            new Vector2Int(3, 9),
            new Vector2Int(3, 12),
            new Vector2Int(3, 15)
        };

        // Tint colors for PCs (fallback only if no class token)
        Color[] pcColors = new Color[]
        {
            Color.white,
            new Color(0.6f, 0.7f, 1f, 1f),
            new Color(0.7f, 1f, 0.7f, 1f),
            new Color(1f, 0.8f, 0.6f, 1f)
        };

        CharacterController[] pcSlots = new CharacterController[] { PC1, PC2, PC3, PC4 };

        for (int i = 0; i < pcDataArray.Length && i < pcSlots.Length; i++)
        {
            if (pcSlots[i] == null) continue;
            CharacterCreationData data = pcDataArray[i];

            bool hasCustomRolledStats = data != null
                && data.RolledStats != null
                && Array.Exists(data.RolledStats, rolled => rolled > 0);

            int baseCreationLevel = Mathf.Max(1, data.CharacterLevel);
            int targetLevel = Mathf.Max(baseCreationLevel, data.TargetLevel);

            if (hasCustomRolledStats)
            {
                // Custom creation should always build at level 1 first, then use pending level-ups.
                baseCreationLevel = 1;
                targetLevel = Mathf.Max(baseCreationLevel, data.TargetLevel);
                data.CharacterLevel = baseCreationLevel;
                data.TargetLevel = targetLevel;
            }

            data.ComputeFinalStats();

            Debug.Log($"[GameManager][CreationFlow] {data.CharacterName}: customRolled={hasCustomRolledStats}, baseLevel={baseCreationLevel}, targetLevel={targetLevel}, pendingToQueue={Mathf.Max(0, targetLevel - baseCreationLevel)}");

            int armorBonus, shieldBonus, damageDice;
            GetClassDefaults(data.ClassName, out armorBonus, out shieldBonus, out damageDice);

            CharacterStats stats = new CharacterStats(
                name: data.CharacterName,
                level: baseCreationLevel,
                characterClass: data.ClassName,
                str: data.STR, dex: data.DEX, con: data.CON,
                wis: data.WIS, intelligence: data.INT, cha: data.CHA,
                bab: data.BAB,
                armorBonus: armorBonus,
                shieldBonus: shieldBonus,
                damageDice: damageDice,
                damageCount: 1,
                bonusDamage: 0,
                baseSpeed: data.BaseSpeed,
                atkRange: 1,
                baseHitDieHP: data.BaseHitDieHP,
                raceName: data.RaceName
            );

            // The dice after 1st level were averaged (ClassProgression.CreationHitPoints); later Average level-ups
            // continue that pool (owner interpretation 2026-10-11, CRE-041).
            stats.AveragedHalfPointHitDice = ClassProgression.CreationHalfPointDice(data.HitDie, baseCreationLevel);

            // Set alignment from character creation data
            stats.CharacterAlignment = data.ChosenAlignment;

            // Set deity and domains from character creation data.
            // D&D 3.5e: all characters can only worship a deity within one step of their alignment.
            DeityDatabase.Init();
            string chosenDeityId = data.ChosenDeityId ?? "";
            if (!string.IsNullOrEmpty(chosenDeityId))
            {
                DeityData chosenDeity = DeityDatabase.GetDeity(chosenDeityId);
                bool deityCompatible = chosenDeity != null && chosenDeity.IsAlignmentCompatible(stats.CharacterAlignment);
                if (!deityCompatible)
                {
                    Debug.LogWarning($"[GameManager][CreationFlow] Removing incompatible deity '{chosenDeityId}' for {data.CharacterName} ({stats.CharacterAlignment}).");
                    chosenDeityId = "";
                }
            }

            stats.DeityId = chosenDeityId;
            stats.ChosenDomains = !string.IsNullOrEmpty(chosenDeityId) && data.ChosenDomains != null
                ? new System.Collections.Generic.List<string>(data.ChosenDomains)
                : new System.Collections.Generic.List<string>();

            // Set spontaneous casting type for clerics
            stats.SpontaneousCasting = data.SpontaneousCasting;

            // Wizard specialization/familiar choices (wizard level 1 feature) from creation.
            if (data.WizardSpecialization != null)
            {
                stats.WizardSpecialization = data.WizardSpecialization;
                stats.WizardSpecialization.Normalize();
            }
            else
            {
                stats.WizardSpecialization = WizardSpecialization.CreateGeneralist();
            }

            stats.ApplyWizardFamiliar(data.WizardFamiliar ?? WizardFamiliar.CreateNone());

            // Ranger favored enemies and combat style from creation (PHB p.47-48; CHR-020). A choice not made yet stays
            // pending for the level-up flow.
            RangerRules.ApplyCreationChoices(stats, data.RangerFavoredEnemies, data.RangerCombatStyleChoice);

            // Use class-specific token sprite for grid display; fallback to generic
            Sprite pcAlive = IconLoader.GetToken(data.ClassName) ?? pcAliveFallback;
            Vector2Int startPos = (i < pcPositions.Length) ? pcPositions[i] : new Vector2Int(3, 6 + i * 3);
            // A slot that held another character (a new party, the scenario harness) starts clean (CRE-046).
            ResetPCSlotForNewCharacter(pcSlots[i]);
            pcSlots[i].Init(stats, startPos, pcAlive, pcDead);

            // Only apply tint if using the generic fallback sprite (class tokens are already colored)
            if (pcAlive == pcAliveFallback && i > 0)
            {
                SpriteRenderer sr = pcSlots[i].GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = pcColors[i];
            }

            // Inventory (a reused slot keeps its InventoryComponent; Init gives it a new Inventory)
            var inv = pcSlots[i].gameObject.GetComponent<InventoryComponent>() ?? pcSlots[i].gameObject.AddComponent<InventoryComponent>();
            inv.Init(stats);
            SetupStartingEquipment(inv, data.ClassName);

            // Skills
            stats.InitializeSkills(data.ClassName, baseCreationLevel);
            if (data.SkillRanks != null)
            {
                foreach (var kvp in data.SkillRanks)
                {
                    for (int r = 0; r < kvp.Value; r++)
                        stats.AddSkillRank(kvp.Key);
                }
            }

            // Preserve any unspent skill points from character creation into the class pool
            // so they carry over and are available during the first level-up.
            // Use the explicit UnspentSkillPoints from creation data if available, otherwise
            // fall back to the remaining AvailableSkillPoints after rank allocation.
            int unspentFromCreation = data.UnspentSkillPoints > 0 ? data.UnspentSkillPoints : Mathf.Max(0, stats.AvailableSkillPoints);
            if (unspentFromCreation > 0)
            {
                stats.EnsureClassSkillPointPoolsInitialized();
                int existingPool = stats.GetClassSkillPointPool(data.ClassName);
                stats.SetClassSkillPointPool(data.ClassName, existingPool + unspentFromCreation);
                Debug.Log($"[GameManager] {data.CharacterName}: saved {unspentFromCreation} unspent skill points to {data.ClassName} pool (total pool: {existingPool + unspentFromCreation}).");
            }

            // Feats
            if (data.SelectedFeats != null && data.SelectedFeats.Count > 0)
            {
                stats.AddFeats(data.SelectedFeats);
                Debug.Log($"[GameManager] {data.CharacterName} general feats: {string.Join(", ", data.SelectedFeats)}");
            }
            if (data.BonusFeats != null && data.BonusFeats.Count > 0)
            {
                stats.AddFeats(data.BonusFeats);
                Debug.Log($"[GameManager] {data.CharacterName} bonus feats: {string.Join(", ", data.BonusFeats)}");
            }
            // Apply weapon focus weapons from creation data (list-based)
            if (data.WeaponFocusWeapons != null && data.WeaponFocusWeapons.Count > 0)
            {
                foreach (string w in data.WeaponFocusWeapons)
                {
                    if (!string.IsNullOrWhiteSpace(w) && !stats.WeaponFocusWeapons.Contains(w))
                        stats.WeaponFocusWeapons.Add(w);
                }
            }
            else if (!string.IsNullOrEmpty(data.WeaponFocusChoice))
            {
                // Legacy single-weapon path (quickstart presets)
                stats.WeaponFocusChoice = data.WeaponFocusChoice;
            }
            if (!string.IsNullOrEmpty(data.SkillFocusChoice))
                stats.SkillFocusChoice = data.SkillFocusChoice;

            // War domain: Weapon Focus and proficiency with the deity's favored weapon (PHB p.189)
            if (stats.ChosenDomains != null && stats.ChosenDomains.Contains("War"))
            {
                GrantWarDomainFeats(stats);
            }

            FeatManager.ApplyPassiveFeats(stats);

            if (targetLevel > baseCreationLevel)
            {
                stats.PendingLevelUps = Mathf.Max(0, stats.PendingLevelUps + (targetLevel - baseCreationLevel));
                Debug.Log($"[GameManager] {data.CharacterName}: queued {stats.PendingLevelUps} pending level-up(s) for creation progression ({baseCreationLevel} -> {targetLevel}).");
            }

            Debug.Log($"[GameManager] {data.CharacterName} ({data.RaceName} {data.ClassName}): " +
                      $"STR {stats.STR} DEX {stats.DEX} CON {stats.CON} " +
                      $"HP {stats.MaxHP} AC {stats.ArmorClass} Atk {CharacterStats.FormatMod(stats.AttackBonus)} " +
                      $"Feats: {stats.Feats.Count}");

            // Initialize spellcasting if applicable
            if (stats.IsSpellcaster)
            {
                SpellDatabase.Init();
                var spellComp = pcSlots[i].gameObject.AddComponent<SpellcastingComponent>();
                // Pass selected spell IDs from character creation (Wizard spellbook choices)
                if (data.SelectedSpellIds != null && data.SelectedSpellIds.Count > 0)
                    spellComp.SelectedSpellIds = new System.Collections.Generic.List<string>(data.SelectedSpellIds);
                // Pass prepared spell slot IDs from character creation.
                // Important: an explicitly empty list means "start with no prepared spells".
                if (data.PreparedSpellSlotIds != null)
                    spellComp.PreparedSpellSlotIds = new System.Collections.Generic.List<string>(data.PreparedSpellSlotIds);
                // The creation picks are read by id and the slots they leave stay open (batch 15 step 6, SPL-015; PHB
                // p.177-178); with no list at all Init fills every slot by preference.
                spellComp.PreparationFillRule = FillRule.LeaveOpen;
                spellComp.Init(stats);
                Debug.Log($"[GameManager] {data.CharacterName}: Spellcasting initialized - {spellComp.GetSlotSummary()}");
            }

            // Initialize StatusEffectManager for duration tracking
            var statusMgr = pcSlots[i].StatusEffectManager;
            if (statusMgr == null)
                statusMgr = pcSlots[i].gameObject.AddComponent<StatusEffectManager>();
            statusMgr.Init(stats);

            // Initialize ConcentrationManager for spell concentration tracking
            var concMgr = pcSlots[i].Concentration;
            if (concMgr == null)
                concMgr = pcSlots[i].gameObject.AddComponent<ConcentrationManager>();
            concMgr.Init(stats, pcSlots[i]);

            // Set PC icon
            Sprite classIcon = IconManager.GetClassIcon(data.ClassName);
            if (classIcon != null && CombatUI != null)
                CombatUI.SetPCIcon(i + 1, classIcon);
        }

        // ===== NPCs (Multiple Enemies) =====
        // Enemy encounter setup is deferred until the player selects a preset.
    }

    /// <summary>
    /// Get default armor bonus, shield bonus, and damage dice for a class.
    /// Delegates to ClassRegistry for class-specific values.
    /// </summary>
    private void GetClassDefaults(string className, out int armorBonus, out int shieldBonus, out int damageDice)
    {
        ClassRegistry.Init();
        ICharacterClass classDef = ClassRegistry.GetClass(className);
        if (classDef != null)
        {
            armorBonus = classDef.DefaultArmorBonus;
            shieldBonus = classDef.DefaultShieldBonus;
            damageDice = classDef.DefaultDamageDice;
        }
        else
        {
            armorBonus = 0; shieldBonus = 0; damageDice = 6;
        }
    }

    /// <summary>
    /// War domain granted power (PHB p.189, p.97): Weapon Focus with the deity's favored weapon, and Martial Weapon
    /// Proficiency with it when it is a martial weapon the character is not yet proficient with. Both are the real feats,
    /// so they cover every magic, masterwork or special-material copy of the weapon.
    /// </summary>
    private static void GrantWarDomainFeats(CharacterStats stats)
    {
        if (stats == null) return;

        DeityDatabase.Init();
        DeityData deity = DeityDatabase.GetDeity(stats.DeityId);
        if (deity == null || string.IsNullOrWhiteSpace(deity.FavoredWeapon))
        {
            Debug.LogWarning($"[GameManager] War domain: no deity or favored weapon for {stats.CharacterName}");
            return;
        }

        string favoredWeapon = deity.FavoredWeapon;

        // Grant Weapon Focus with the deity's favored weapon (a feat instance naming it; combat basics step 4, CHR-008)
        if (!FeatManager.HasWeaponFeatFor(stats, "Weapon Focus", favoredWeapon))
            stats.AddFeat("Weapon Focus", favoredWeapon);
        Debug.Log($"[GameManager] War domain: {stats.CharacterName} Weapon Focus added {favoredWeapon} ({deity.Name}'s favored weapon)");

        ItemData weapon = CharacterStats.FindWeaponByNameOrId(favoredWeapon);
        if (weapon != null && weapon.Proficiency == WeaponProficiency.Martial && !stats.IsProficientWithWeapon(weapon))
        {
            stats.AddFeat(FeatDefinitions.MartialWeaponProficiency, favoredWeapon);
            Debug.Log($"[GameManager] War domain: granted Martial Weapon Proficiency ({favoredWeapon}) to {stats.CharacterName}");
        }
    }

    /// <summary>
    /// Set up starting equipment based on class (PHB starting packages).
    /// Delegates to the class definition from ClassRegistry.
    /// </summary>
    private void SetupStartingEquipment(InventoryComponent inv, string className)
    {
        ItemDatabase.Init();
        ClassRegistry.Init();
        ICharacterClass classDef = ClassRegistry.GetClass(className);
        if (classDef != null)
        {
            classDef.SetupStartingEquipment(inv);
        }
        else
        {
            Debug.LogWarning($"[GameManager] No class definition found for '{className}', skipping equipment setup.");
        }
        // The component kit every caster carries, as an NPC gets it at spawn (batch 11 step 17, decision D3): the pouch
        // the class package may already have given, and the holy or unholy symbol, or holly and mistletoe.
        SpellComponentKit.Give(inv.CharacterInventory.OwnerStats, inv.CharacterInventory);
        inv.CharacterInventory.RecalculateStats();
    }

    /// <summary>
    /// Handle player and UI input every frame via InputService.
    /// </summary>
    private void Update()
    {
        // Poison secondaries are counted in rounds at initiative counts (PoisonTiming, CMB-007), not here.

        // Scenario harness runs drive the game through code; ignore mouse and keyboard world input.
        if (ScenarioHooks.SuppressPlayerInput)
        {
            HideCharacterHoverTooltip();
            return;
        }

        // Skip all game input during character creation / encounter selection / pre-combat inventory.
        if (WaitingForCharacterCreation || WaitingForEncounterSelection || WaitingForPreCombatInventory || WaitingForLootCollection || WaitingForDefeatChoice)
        {
            HideCharacterHoverTooltip();
            return;
        }

        _inputService?.SetInputMode(ResolveInputMode());
        _inputService?.ProcessInput();

        if (!CanProcessWorldInput())
        {
            HideCharacterHoverTooltip();
            return;
        }

        UpdateCharacterHoverTooltip();

        // PageUp, PageDown in move mode: the height the PC's move ends at (batch 16 step 7, DC9).
        HandleUiMoveHeightKeys();
        HandleUiTumbleKey(); // the Tumble toggle (combat basics step 14, D5)

        // Update path preview during movement phase (runs every frame, not just on click)
        UpdatePathPreview();

        // Update hover X marker during movement phase
        UpdateHoverMarker();

        // Update AoE preview during AoE targeting phase (runs every frame)
        if (CurrentSubPhase == PlayerSubPhase.SelectingAoETarget)
            UpdateAoEPreview();
        else if (CurrentSubPhase == PlayerSubPhase.ConfirmingSelfAoE)
            UpdateSelfAoEPreview();

        if (CurrentSubPhase == PlayerSubPhase.SelectingChargeTarget || CurrentSubPhase == PlayerSubPhase.ConfirmingChargePath)
            UpdateChargeHoverPreview();
    }

    private void InitializeDiseaseAndPoisonDatabases()
    {
        DiseaseDatabase.Initialize();
        PoisonDatabase.Initialize();
    }

    /// <summary>Delegates to <see cref="EffectService.ProcessDailyEffects"/>.</summary>
    public void ProcessDailyEffects()
    {
        EffectService.ProcessDailyEffects(GetAllCharacters());
        UpdateAllStatsUI();
    }

    private InputService.InputMode ResolveInputMode()
    {
        if (InventoryUI != null && InventoryUI.IsOpen && !InventoryUI.IsEmbedded)
            return InputService.InputMode.MenuOpen;

        if (SkillsUI != null && SkillsUI.IsOpen)
            return InputService.InputMode.MenuOpen;

        if (CharacterSheetUI != null && CharacterSheetUI.IsOpen)
            return InputService.InputMode.MenuOpen;

        switch (CurrentSubPhase)
        {
            case PlayerSubPhase.Moving:
            case PlayerSubPhase.TakingFiveFootStep:
            case PlayerSubPhase.Crawling:
                return InputService.InputMode.SelectingMovement;

            case PlayerSubPhase.SelectingAttackTarget:
            case PlayerSubPhase.SelectingSpecialTarget:
            case PlayerSubPhase.SelectingChargeTarget:
            case PlayerSubPhase.ConfirmingChargePath:
            case PlayerSubPhase.ConfirmingTurnUndead:
            case PlayerSubPhase.SelectingFlamingSphereTarget:
                return InputService.InputMode.SelectingTarget;

            case PlayerSubPhase.SelectingAoETarget:
            case PlayerSubPhase.ConfirmingSelfAoE:
                return InputService.InputMode.SelectingArea;

            case PlayerSubPhase.ChoosingAction:
                return InputService.InputMode.Normal;

            default:
                return InputService.InputMode.Normal;
        }
    }

    private bool CanProcessWorldInput()
    {
        // A group's playback (grouped AI turns step 9, S1): the world waits until what the rules did is on screen.
        if (CombatPresentation.BlocksInput)
            return false;

        if (!IsPlayerTurn)
            return false;

        if (CurrentSubPhase == PlayerSubPhase.Animating)
            return false;

        if (_waitingForAoOConfirmation)
            return false;

        if (InventoryUI != null && InventoryUI.IsOpen && !InventoryUI.IsEmbedded)
            return false;

        if (SkillsUI != null && SkillsUI.IsOpen)
            return false;

        if (CharacterSheetUI != null && CharacterSheetUI.IsOpen)
            return false;

        if (CombatUI != null && CombatUI.IsDisguiseSelfRaceSelectorOpen())
            return false;

        return true;
    }

    private bool HandleInputCancelRequested(InputService.InputClickContext context)
    {
        if (CurrentSubPhase == PlayerSubPhase.Moving)
        {
            CancelMovementSelection();
            return true;
        }

        if (CurrentSubPhase == PlayerSubPhase.TakingFiveFootStep)
        {
            CancelFiveFootStepSelection();
            return true;
        }

        if (CurrentSubPhase == PlayerSubPhase.Crawling)
        {
            CancelCrawlSelection();
            return true;
        }

        if (CurrentSubPhase == PlayerSubPhase.ConfirmingSelfAoE)
        {
            OnSelfAoECancelled();
            return true;
        }

        if (CurrentSubPhase == PlayerSubPhase.SelectingAoETarget && _isAoETargeting)
        {
            CancelAoETargeting();
            return true;
        }

        if (CurrentSubPhase == PlayerSubPhase.ConfirmingTurnUndead)
        {
            CancelTurnUndeadTargeting();
            return true;
        }

        if (CurrentSubPhase == PlayerSubPhase.SelectingSpecialTarget)
        {
            CancelSpecialAttackTargeting();
            return true;
        }

        if (CurrentSubPhase == PlayerSubPhase.SelectingChargeTarget || CurrentSubPhase == PlayerSubPhase.ConfirmingChargePath)
        {
            CancelChargeTargeting();
            return true;
        }

        if (CurrentSubPhase == PlayerSubPhase.SelectingFlamingSphereTarget)
        {
            CancelFlamingSphereControlSelection(showCancelLog: true);
            return true;
        }

        if (CurrentSubPhase == PlayerSubPhase.SelectingAttackTarget)
        {
            if (_pendingAttackMode == PendingAttackMode.CastSpell)
                CancelSpellTargeting();
            else
                CancelPendingAttackTargeting();

            return true;
        }

        return false;
    }

    private bool HandleInputSecondaryClick(InputService.InputClickContext context)
    {
        if (CurrentSubPhase != PlayerSubPhase.ChoosingAction)
            return false;

        return TryHandleSummonRightClick(context.ScreenPosition);
    }

    private bool HandleInputModeLeftClick(InputService.InputClickContext context)
    {
        if (CurrentSubPhase == PlayerSubPhase.ConfirmingSelfAoE)
        {
            OnSelfAoEConfirmed();
            return true;
        }

        if (context.IsPointerOverUI && ShouldAllowGridClickThroughUIBlock())
        {
            Debug.Log("[Grid] Pointer reports UI overlap, but allowing click-through for off-hand target selection.");
        }

        SquareCell cell = context.GetSquareCell();
        if (cell != null)
        {
            Debug.Log($"[Grid] Raycast hit cell at ({cell.X}, {cell.Y}) Phase={CurrentPhase} Sub={CurrentSubPhase}");
            OnCellClicked(cell);
        }
        else
        {
            Debug.Log("[Grid] Click detected but no cell hit by raycast");
        }

        return true;
    }

    private bool ShouldAllowGridClickThroughUIBlock()
    {
        if (CurrentSubPhase == PlayerSubPhase.ConfirmingSelfAoE)
            return true;

        return CurrentSubPhase == PlayerSubPhase.SelectingAttackTarget
            && _isSelectingOffHandTarget;
    }

    private bool TryHandleSummonRightClick(Vector3 mouseScreenPos)
    {
        if (_mainCam == null)
            return false;

        if (_inputService != null && _inputService.IsPointerOverUI())
            return false;

        Vector2 worldPoint = _mainCam.ScreenToWorldPoint(mouseScreenPos);
        RaycastHit2D hit = Physics2D.Raycast(worldPoint, Vector2.zero);
        if (hit.collider == null)
            return false;

        SquareCell cell = hit.collider.GetComponent<SquareCell>();
        if (cell == null || !cell.IsOccupied || cell.Occupant == null)
            return false;

        CharacterController summon = cell.Occupant;
        if (!IsSummonedCreature(summon))
            return false;

        // Only allow player-owned summon commands during player turns.
        if (summon.Team != CharacterTeam.Player)
            return false;

        ActiveSummonInstance active = GetActiveSummon(summon);
        if (active == null)
            return false;

        if (string.Equals(active.SourceSpellId, SpellNames.SUMMON_SWARM, StringComparison.Ordinal))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Summon Swarm is uncontrolled. You cannot issue commands to it."));
            return true;
        }

        if (!summon.IsControllable)
        {
            // An AI-run summon takes no commands, but its caster can still dismiss it on the caster's own turn (PHB p.176,
            // SPL-336): RequestDismissSummon checks the shared rule and asks for confirmation.
            if (ActivePC != null && ReferenceEquals(active.Caster, ActivePC))
            {
                RequestDismissSummon(summon);
                return true;
            }
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "This summoned ally is AI-controlled. Direct command menus are unavailable."));
            return true;
        }

        CombatUI?.ShowSummonContextMenu(
            summon,
            active.RemainingRounds,
            active.TotalDurationRounds,
            active.CurrentCommand,
            () => SetSummonCommand(summon, SummonCommand.AttackNearest()),
            () => SetSummonCommand(summon, SummonCommand.ProtectCaster()),
            () => RequestDismissSummon(summon));

        return true;
    }

    private void HandleInventoryInput()
    {
        if (InventoryUI == null || InventoryUI.IsEmbedded)
            return;

        if (InventoryUI.IsOpen)
        {
            InventoryUI.Close();
            if (IsPlayerTurn && ActivePC != null && CurrentSubPhase == PlayerSubPhase.ChoosingAction)
                ShowActionChoices();
        }
        else if (IsPlayerTurn && ActivePC != null)
        {
            InventoryUI.Toggle(ActivePC);
        }
    }

    private void HandleSkillsInput()
    {
        if (SkillsUI == null)
            return;

        if (SkillsUI.IsOpen)
        {
            Debug.Log("[UI] K pressed - closing Skills panel");
            SkillsUI.Close();
        }
        else if (IsPlayerTurn && ActivePC != null)
        {
            Debug.Log("[UI] K pressed - opening Skills panel");
            SkillsUI.OpenForDisplay(ActivePC.Stats);
        }
    }

    private void HandleCharacterSheetInput()
    {
        if (CharacterSheetUI == null)
            return;

        if (CharacterSheetUI.IsOpen)
        {
            Debug.Log("[UI] C pressed - closing Character Sheet");
            CharacterSheetUI.Close();
            if (IsPlayerTurn && ActivePC != null && CurrentSubPhase == PlayerSubPhase.ChoosingAction)
                ShowActionChoices();
        }
        else if (IsPlayerTurn && ActivePC != null)
        {
            Debug.Log("[UI] C pressed - opening Character Sheet");
            CharacterSheetUI.Toggle(ActivePC);
        }
    }

    private void CloseInventoryIfOpen()
    {
        if (InventoryUI != null && InventoryUI.IsOpen && !InventoryUI.IsEmbedded)
            InventoryUI.Close();
        if (CharacterSheetUI != null && CharacterSheetUI.IsOpen)
            CharacterSheetUI.Close();
    }

    /// <summary>
    /// A group of AI turns opens (TurnControl.AiTurnStarting; grouped AI turns step 9, design choice C6): the character
    /// sheet, skills and inventory windows close, so none shows run-ahead state; their I, K and C toggles stay refused
    /// while the playback blocks input. UI only.
    /// </summary>
    internal void ClosePlayerWindowsForGroup()
    {
        CloseInventoryIfOpen();
        if (SkillsUI != null && SkillsUI.IsOpen)
            SkillsUI.Close();
    }


    private void SetupCharacters()
    {
        RaceDatabase.Init();
        FeatDefinitions.Init();

        Sprite pcAliveFallback = LoadSprite("Sprites/pc_alive");
        Sprite pcDead = LoadSprite("Sprites/pc_dead");

        // ==========================================
        // PC1: "Aldric" - Dwarf Fighter (Level 3)
        // ==========================================
        CharacterStats pc1Stats = new CharacterStats(
            name: "Aldric",
            level: 3,
            characterClass: "Fighter",
            str: 16, dex: 12, con: 14, wis: 10, intelligence: 10, cha: 13,
            bab: 3,
            armorBonus: 4,
            shieldBonus: 2,
            damageDice: 8,
            damageCount: 1,
            bonusDamage: 0,
            baseSpeed: 4,
            atkRange: 1,
            baseHitDieHP: ClassProgression.CreationHitPoints(10, 0, 3), // CON-free: d10 maximum, then the pooled average (CRE-041)
            raceName: "Dwarf"
        );

        pc1Stats.CharacterAlignment = Alignment.LawfulGood;
        // Later Average level-ups continue the averaged pool of the dice after 1st level (CRE-041).
        pc1Stats.AveragedHalfPointHitDice = ClassProgression.CreationHalfPointDice(10, 3);

        Debug.Log($"[GameManager] Aldric (Dwarf Fighter): STR {pc1Stats.STR} DEX {pc1Stats.DEX} CON {pc1Stats.CON} " +
                  $"WIS {pc1Stats.WIS} INT {pc1Stats.INT} CHA {pc1Stats.CHA} | " +
                  $"HP {pc1Stats.MaxHP} | Speed {pc1Stats.MoveRange} squares ({pc1Stats.SpeedInFeet} ft)");

        Vector2Int pc1Start = new Vector2Int(3, 6);
        Sprite pc1Alive = IconLoader.GetToken("Fighter") ?? pcAliveFallback;
        PC1.Init(pc1Stats, pc1Start, pc1Alive, pcDead);

        var pc1Inv = PC1.gameObject.AddComponent<InventoryComponent>();
        pc1Inv.Init(pc1Stats);
        pc1Inv.SetupAldric();

        pc1Stats.InitializeSkills("Fighter", 3);
        for (int i = 0; i < 4; i++) pc1Stats.AddSkillRank("Climb");
        for (int i = 0; i < 4; i++) pc1Stats.AddSkillRank("Intimidate");
        for (int i = 0; i < 3; i++) pc1Stats.AddSkillRank("Jump");
        for (int i = 0; i < 3; i++) pc1Stats.AddSkillRank("Swim");

        // ==========================================
        // PC2: "Lyra" - Elf Rogue (Level 3)
        // ==========================================
        CharacterStats pc2Stats = new CharacterStats(
            name: "Lyra",
            level: 3,
            characterClass: "Rogue",
            str: 12, dex: 17, con: 12, wis: 13, intelligence: 14, cha: 10,
            bab: 2,
            armorBonus: 2,
            shieldBonus: 0,
            damageDice: 6,
            damageCount: 1,
            bonusDamage: 0,
            baseSpeed: 5,
            atkRange: 1,
            baseHitDieHP: ClassProgression.CreationHitPoints(6, 0, 3),
            raceName: "Elf"
        );

        pc2Stats.CharacterAlignment = Alignment.ChaoticGood;
        pc2Stats.AveragedHalfPointHitDice = ClassProgression.CreationHalfPointDice(6, 3);

        Debug.Log($"[GameManager] Lyra (Elf Rogue): STR {pc2Stats.STR} DEX {pc2Stats.DEX} CON {pc2Stats.CON} " +
                  $"WIS {pc2Stats.WIS} INT {pc2Stats.INT} CHA {pc2Stats.CHA} | " +
                  $"HP {pc2Stats.MaxHP} | Speed {pc2Stats.MoveRange} squares ({pc2Stats.SpeedInFeet} ft)");

        Vector2Int pc2Start = new Vector2Int(3, 9);
        Sprite pc2Alive = IconLoader.GetToken("Rogue") ?? pcAliveFallback;
        PC2.Init(pc2Stats, pc2Start, pc2Alive, pcDead);

        var pc2Inv = PC2.gameObject.AddComponent<InventoryComponent>();
        pc2Inv.Init(pc2Stats);
        pc2Inv.SetupLyra();

        pc2Stats.InitializeSkills("Rogue", 3);
        for (int i = 0; i < 6; i++) pc2Stats.AddSkillRank("Hide");
        for (int i = 0; i < 6; i++) pc2Stats.AddSkillRank("Move Silently");
        for (int i = 0; i < 6; i++) pc2Stats.AddSkillRank("Spot");
        for (int i = 0; i < 6; i++) pc2Stats.AddSkillRank("Listen");
        for (int i = 0; i < 5; i++) pc2Stats.AddSkillRank("Disable Device");
        for (int i = 0; i < 5; i++) pc2Stats.AddSkillRank("Open Lock");
        for (int i = 0; i < 5; i++) pc2Stats.AddSkillRank("Search");
        for (int i = 0; i < 4; i++) pc2Stats.AddSkillRank("Tumble");
        for (int i = 0; i < 4; i++) pc2Stats.AddSkillRank("Bluff");
        for (int i = 0; i < 4; i++) pc2Stats.AddSkillRank("Diplomacy");
        for (int i = 0; i < 4; i++) pc2Stats.AddSkillRank("Climb");
        for (int i = 0; i < 3; i++) pc2Stats.AddSkillRank("Balance");
        for (int i = 0; i < 2; i++) pc2Stats.AddSkillRank("Sleight of Hand");

        // Only tint if using generic fallback sprite
        if (pc2Alive == pcAliveFallback)
        {
            SpriteRenderer pc2SR = PC2.GetComponent<SpriteRenderer>();
            if (pc2SR != null)
                pc2SR.color = new Color(0.6f, 0.7f, 1f, 1f);
        }

        // ==========================================
        // PC3: "Kael" - Human Monk (Level 3)
        // ==========================================
        CharacterStats pc3Stats = new CharacterStats(
            name: "Kael",
            level: 3,
            characterClass: "Monk",
            str: 14, dex: 16, con: 12, wis: 15, intelligence: 10, cha: 8,
            bab: 2,
            armorBonus: 0,  // Monk: unarmored (WIS to AC)
            shieldBonus: 0,
            damageDice: 6,  // Monk unarmed 1d6 at level 3
            damageCount: 1,
            bonusDamage: 0,
            baseSpeed: 6,   // Monk: 30 ft base + fast movement = 40 ft (8 sq) at level 3
            atkRange: 1,
            baseHitDieHP: ClassProgression.CreationHitPoints(8, 0, 3),
            raceName: "Human"
        );

        pc3Stats.CharacterAlignment = Alignment.LawfulNeutral;
        pc3Stats.AveragedHalfPointHitDice = ClassProgression.CreationHalfPointDice(8, 3);

        Debug.Log($"[GameManager] Kael (Human Monk): STR {pc3Stats.STR} DEX {pc3Stats.DEX} CON {pc3Stats.CON} " +
                  $"WIS {pc3Stats.WIS} INT {pc3Stats.INT} CHA {pc3Stats.CHA} | " +
                  $"HP {pc3Stats.MaxHP} | Speed {pc3Stats.MoveRange} squares ({pc3Stats.SpeedInFeet} ft)");

        Vector2Int pc3Start = new Vector2Int(3, 12);
        if (PC3 != null)
        {
            Sprite pc3Alive = IconLoader.GetToken("Monk") ?? pcAliveFallback;
            PC3.Init(pc3Stats, pc3Start, pc3Alive, pcDead);

            var pc3Inv = PC3.gameObject.AddComponent<InventoryComponent>();
            pc3Inv.Init(pc3Stats);
            SetupStartingEquipment(pc3Inv, "Monk");

            pc3Stats.InitializeSkills("Monk", 3);
            for (int i = 0; i < 6; i++) pc3Stats.AddSkillRank("Tumble");
            for (int i = 0; i < 6; i++) pc3Stats.AddSkillRank("Balance");
            for (int i = 0; i < 6; i++) pc3Stats.AddSkillRank("Listen");
            for (int i = 0; i < 6; i++) pc3Stats.AddSkillRank("Spot");

            // Only tint if using generic fallback sprite
            if (pc3Alive == pcAliveFallback)
            {
                SpriteRenderer pc3SR = PC3.GetComponent<SpriteRenderer>();
                if (pc3SR != null)
                    pc3SR.color = new Color(0.7f, 1f, 0.7f, 1f);
            }
        }

        // ==========================================
        // PC4: "Grunk" - Half-Orc Barbarian (Level 3)
        // ==========================================
        CharacterStats pc4Stats = new CharacterStats(
            name: "Grunk",
            level: 3,
            characterClass: "Barbarian",
            str: 18, dex: 13, con: 16, wis: 10, intelligence: 8, cha: 6,
            bab: 3,
            armorBonus: 3,  // Hide armor
            shieldBonus: 0,
            damageDice: 12, // Greataxe 1d12
            damageCount: 1,
            bonusDamage: 0,
            baseSpeed: 8,   // Barbarian fast movement: 40 ft (8 squares)
            atkRange: 1,
            baseHitDieHP: ClassProgression.CreationHitPoints(12, 0, 3),
            raceName: "Half-Orc"
        );

        pc4Stats.CharacterAlignment = Alignment.ChaoticNeutral;
        pc4Stats.AveragedHalfPointHitDice = ClassProgression.CreationHalfPointDice(12, 3);

        Debug.Log($"[GameManager] Grunk (Half-Orc Barbarian): STR {pc4Stats.STR} DEX {pc4Stats.DEX} CON {pc4Stats.CON} " +
                  $"WIS {pc4Stats.WIS} INT {pc4Stats.INT} CHA {pc4Stats.CHA} | " +
                  $"HP {pc4Stats.MaxHP} | Speed {pc4Stats.MoveRange} squares ({pc4Stats.SpeedInFeet} ft)");

        Vector2Int pc4Start = new Vector2Int(3, 15);
        if (PC4 != null)
        {
            Sprite pc4Alive = IconLoader.GetToken("Barbarian") ?? pcAliveFallback;
            PC4.Init(pc4Stats, pc4Start, pc4Alive, pcDead);

            var pc4Inv = PC4.gameObject.AddComponent<InventoryComponent>();
            pc4Inv.Init(pc4Stats);
            SetupStartingEquipment(pc4Inv, "Barbarian");

            pc4Stats.InitializeSkills("Barbarian", 3);
            for (int i = 0; i < 6; i++) pc4Stats.AddSkillRank("Climb");
            for (int i = 0; i < 6; i++) pc4Stats.AddSkillRank("Intimidate");
            for (int i = 0; i < 6; i++) pc4Stats.AddSkillRank("Jump");
            for (int i = 0; i < 6; i++) pc4Stats.AddSkillRank("Swim");

            // Only tint if using generic fallback sprite
            if (pc4Alive == pcAliveFallback)
            {
                SpriteRenderer pc4SR = PC4.GetComponent<SpriteRenderer>();
                if (pc4SR != null)
                    pc4SR.color = new Color(1f, 0.8f, 0.6f, 1f);
            }
        }

        // ==========================================
        // NPCs: Multiple enemies from NPCDatabase
        // ==========================================
        // Enemy encounter setup is deferred until the player selects a preset.

        // Set PC icons
        SetupPCIcons();

        UpdateAllStatsUI();
    }

    /// <summary>Set class icons for all PCs based on their character class.</summary>
    private void SetupPCIcons()
    {
        if (CombatUI == null) return;
        for (int i = 0; i < PCs.Count; i++)
        {
            if (PCs[i] != null && PCs[i].Stats != null)
            {
                Sprite icon = IconManager.GetClassIcon(PCs[i].Stats.CharacterClass);
                if (icon != null)
                    CombatUI.SetPCIcon(i + 1, icon);
            }
        }
    }

    /// <summary>Set enemy icons for all active NPC slots based on encounter definitions.</summary>
    private void SetupNPCIcons()
    {
        if (CombatUI == null) return;

        for (int i = 0; i < NPCs.Count; i++)
        {
            if (i < _activeEncounterEnemyIds.Count)
            {
                Sprite icon = IconManager.GetEnemyIcon(_activeEncounterEnemyIds[i]);
                if (icon != null)
                    CombatUI.SetNPCIcon(i, icon);
            }
            else
            {
                CombatUI.SetNPCIcon(i, null);
            }
        }
    }

    // ========== ENEMY ENCOUNTER SETUP ==========

    private NPCDefinition BuildEncounterDefinitionForSpawn(string enemyId, NPCDefinition sourceDef, int spawnIndex)
    {
        if (sourceDef == null)
            return null;

        // Apply scenario-local template directives at spawn-time to avoid creating dedicated
        // celestial NPC records (wolf/dire bear stay generic base entries in NPCDatabase).
        NPCDefinition scenarioDef = sourceDef;
        if (_isCelestialTemplateTestEncounter
            && (spawnIndex == 0 || spawnIndex == 1)
            && (string.Equals(enemyId, "wolf_pack_hunter", StringComparison.Ordinal)
                || string.Equals(enemyId, "dire_bear", StringComparison.Ordinal)))
        {
            scenarioDef = sourceDef.Clone();
            if (scenarioDef.AppliedTemplateIds == null)
                scenarioDef.AppliedTemplateIds = new List<string>();

            bool alreadyTagged = false;
            for (int i = 0; i < scenarioDef.AppliedTemplateIds.Count; i++)
            {
                if (string.Equals(scenarioDef.AppliedTemplateIds[i], "celestial", StringComparison.OrdinalIgnoreCase))
                {
                    alreadyTagged = true;
                    break;
                }
            }

            if (!alreadyTagged)
                scenarioDef.AppliedTemplateIds.Add("celestial");
        }

        return CreatureTemplateRegistry.ApplyTemplatesClone(scenarioDef);
    }

    private static readonly Vector2Int[] GreaseTestSpawnPositions = {
        new Vector2Int(12, 5),
        new Vector2Int(13, 6),
        new Vector2Int(12, 6),
        new Vector2Int(13, 5),
    };

    private static readonly Vector2Int[] TurnUndeadTestSpawnPositions = {
        // Front line (6 skeletons) - ~15 ft from cleric start (9,9)
        new Vector2Int(12, 6),
        new Vector2Int(12, 7),
        new Vector2Int(12, 8),
        new Vector2Int(12, 9),
        new Vector2Int(12, 10),
        new Vector2Int(12, 11),

        // Mid line (3 wights) - ~30 ft from cleric start (9,9)
        new Vector2Int(15, 7),
        new Vector2Int(15, 9),
        new Vector2Int(15, 11),

        // Back line (6 skeletons) - ~40 ft from cleric start (9,9)
        new Vector2Int(17, 6),
        new Vector2Int(17, 7),
        new Vector2Int(17, 8),
        new Vector2Int(17, 9),
        new Vector2Int(17, 10),
        new Vector2Int(17, 11),
    };

    private static readonly Vector2Int[] ArmorTargetingTestSpawnPositions = {
        new Vector2Int(7, 15),
        new Vector2Int(9, 15),
    };

    private static readonly Vector2Int[] TigerHuntTestSpawnPositions = {
        new Vector2Int(14, 10),
    };

    private static readonly Vector2Int[] OgreBattleTestSpawnPositions = {
        new Vector2Int(8, 10),  // Player ally dire tiger
        new Vector2Int(14, 8),  // Ogre #1
        new Vector2Int(14, 12), // Ogre #2
    };

    private static readonly Vector2Int[] ShieldBashTestSpawnPositions = {
        new Vector2Int(7, 9),   // Orc adjacent to Shielder
        new Vector2Int(11, 9),  // Orc adjacent to Basher
    };

    private static readonly Vector2Int[] CelestialTemplateTestSpawnPositions = {
        new Vector2Int(2, 7),   // Celestial wolf ally
        new Vector2Int(4, 7),   // Celestial dire bear ally
        new Vector2Int(10, 7),  // Skeleton warrior
        new Vector2Int(11, 6),  // Skeleton archer
        new Vector2Int(11, 8),  // Zombie
    };

    private static readonly Vector2Int[] FiendishTemplateTestSpawnPositions = {
        new Vector2Int(2, 7),   // Fiendish wolf ally
        new Vector2Int(4, 7),   // Fiendish dire bear ally
        new Vector2Int(10, 7),  // Human paladin (good)
        new Vector2Int(11, 7),  // Human cleric (good)
    };

    private static readonly Vector2Int[] SummonMonsterTestSpawnPositions = {
        new Vector2Int(13, 7),
        new Vector2Int(15, 9),
        new Vector2Int(13, 12),
    };

    private static readonly Vector2Int[] ProtectionFromEvilTestSpawnPositions = {
        new Vector2Int(12, 9),  // Evil enchanter with line of sight to protected wizard.
        new Vector2Int(10, 9),  // Fiendish wolf starts close enough to test summoned contact barrier.
        new Vector2Int(12, 11), // Evil goblin melee pressure from a flank lane.
        new Vector2Int(8, 5),   // Neutral bandit control (no AC bonus expected).
        new Vector2Int(13, 7),  // Neutral mage control (no save bonus expected).
        new Vector2Int(13, 3),  // Evil acolyte control (+2 save bonus expected).
    };

    private static readonly Vector2Int[] WindDispersionTestSpawnPositions = {
        new Vector2Int(15, 3),  // Small target in lane (knockback + prone case)
        new Vector2Int(15, 5),  // Medium target (prone case)
        new Vector2Int(15, 7),  // Medium high-Fort target (save resistance case)
        new Vector2Int(15, 9),  // Large target (checked case)
        new Vector2Int(12, 11), // Archer off line for concealment-only interaction
    };

    private static readonly Vector2Int[] ObscuringMistRangedOnlySpawnPositions = {
        new Vector2Int(8, 14),  // North longbow
        new Vector2Int(13, 12), // Northeast longbow
        new Vector2Int(15, 8),  // East composite longbow
        new Vector2Int(12, 4),  // Southeast shortbow
        new Vector2Int(8, 2),   // South heavy crossbow
        new Vector2Int(2, 8),   // West shortbow
    };

    private static readonly Vector2Int[] WizardSpellTestSpawnPositions = {
        new Vector2Int(12, 9),
    };

    private static readonly Vector2Int[] ClericSpellTestSpawnPositions = {
        new Vector2Int(12, 9),
    };

    private static readonly Vector2Int[] MirrorImageTestSpawnPositions = {
        new Vector2Int(9, 13),
        new Vector2Int(14, 8),
        new Vector2Int(9, 3),
        new Vector2Int(4, 8),
    };

    /// <summary>Helper to update all stat UI panels using 4-PC multi-NPC system.</summary>
    private void UpdateAllStatsUI()
    {
        RefreshFlankedConditions();

        CharacterController observer = ActivePC != null ? ActivePC : CurrentCharacter;
        List<CharacterController> allCharacters = GetAllCharacters();
        for (int i = 0; i < allCharacters.Count; i++)
        {
            CharacterController character = allCharacters[i];
            if (character == null)
                continue;

            character.RefreshInvisibilityVisualForObserver(observer);
        }

        if (CombatUI != null)
            CombatUI.UpdateAllStats4PC(PCs, NPCs);
        if (PartyView.InForce)
            UpdateInitiativeUI(); // whom the strip names changes with what the party sees (batch 17 step 16)

        CharacterSheetUI?.RefreshIfOpen();
    }

    /// <summary>The information toggle (DebugCommands.ToggleInformation, batch 17 step 16): the setting changes and the screen follows at once.</summary>
    public void TogglePartyInformation()
    {
        PartyView.ToggleInformation(GetAllCharacters());
        InvalidatePreviewThreats();
        if (CombatUI == null)
            return;
        CombatUI.RefreshInformationButton();
        CombatUI.UpdateAllStats4PC(PCs, NPCs);
        UpdateInitiativeUI();
        // An AI-run turn writes these two once, when it begins (SingleNPCTurnFromInitiative, AIService.ExecuteNPCTurn).
        CharacterController acting = CurrentCharacter;
        if (CurrentPhase != TurnPhase.NPCTurn || acting == null || acting.Stats == null)
            return;
        bool drawn = PartyView.Of(acting).Draws;
        CombatUI.SetActiveNPC(drawn ? NPCs.IndexOf(acting) : -1, drawn ? acting : null);
        CombatUI.SetTurnIndicator(PartyView.TurnText(acting, GetSummonDisplayName(acting)) ?? string.Empty);
    }

    /// <summary>
    /// Keep Flanked condition badges in sync with current battlefield positions.
    /// </summary>
    private void RefreshFlankedConditions()
    {
        _conditionService?.RefreshFlankedConditions(GetAllCharacters());
    }

    private void HandleConditionExpired(CharacterController character, ConditionService.ActiveCondition condition)
    {
        if (character == null || character.Stats == null || condition == null)
            return;

        CombatConditionType normalizedType = ConditionRules.Normalize(condition.Type);
        if (normalizedType == CombatConditionType.Turned)
            _activeTurnUndeadTrackers.Remove(character);

        if (normalizedType == CombatConditionType.Asleep)
        {
            RemoveCondition(character, CombatConditionType.Unconscious);
            character.SyncHPStateFromCurrentHP(emitLog: false);

            string wakeMsg = $"⏱ {PartyLog.Who(character)} wakes as sleep duration expires.";
            Debug.Log($"[Condition] {PartyLog.Plain(wakeMsg)}");
            CombatUI?.ShowCombatLog(CombatLogHelper.StatusEnd(wakeMsg));
            return;
        }

        if (TryHandleColorSprayConditionExpiry(character, condition))
            return;

        if (TryHandleAnimateRopeConditionExpiry(character, condition))
            return;

        if (TryHandleWebConditionExpiry(character, condition))
            return;

        bool fromColorSpray = string.Equals(condition.SourceId, SpellNames.COLOR_SPRAY, StringComparison.Ordinal)
            || string.Equals(condition.SourceName, "Color Spray", StringComparison.Ordinal);
        if (fromColorSpray && (normalizedType == CombatConditionType.Unconscious || normalizedType == CombatConditionType.Blinded))
            return;

        if (normalizedType == CombatConditionType.Frightened)
        {
            string fearEnd = $"⏱ {PartyLog.Who(character)} is no longer frightened.";
            Debug.Log($"[Condition] {PartyLog.Plain(fearEnd)}");
            CombatUI?.ShowCombatLog(CombatLogHelper.StatusEnd(fearEnd));
            return;
        }

        string conditionLabel = normalizedType == CombatConditionType.FlatFooted ? "flat-footed" : condition.Type.ToString();
        string msg = $"⏱ {PartyLog.Who(character)} is no longer {conditionLabel}.";
        Debug.Log($"[Condition] {PartyLog.Plain(msg)}");
        CombatUI?.ShowCombatLog(CombatLogHelper.StatusEnd(msg));
    }

    /// <summary>
    /// Ends the Charm Person (or other charm) on <paramref name="target"/> when <paramref name="attacker"/> is its charmer or
    /// one of the charmer's apparent allies (PHB p.209: any threatening act by the charmer or its apparent allies; D15).
    /// </summary>
    public void BreakCharmOnHostileAction(CharacterController attacker, CharacterController target)
    {
        if (attacker == null || target == null || target.Stats == null)
            return;

        if (!HasCondition(target, CombatConditionType.Charmed))
            return;

        List<ConditionService.ActiveCondition> active = GetActiveConditions(target);
        if (active == null || active.Count == 0)
            return;

        for (int i = 0; i < active.Count; i++)
        {
            ConditionService.ActiveCondition condition = active[i];
            if (condition == null || ConditionRules.Normalize(condition.Type) != CombatConditionType.Charmed)
                continue;

            CharacterController source = condition.Source;
            CharmedConditionData charmData = condition.Data as CharmedConditionData;
            if (source == null && charmData != null)
                source = charmData.Caster;

            bool casterMatch = source == attacker
                || (!string.IsNullOrWhiteSpace(condition.SourceName)
                    && attacker.Stats != null
                    && string.Equals(condition.SourceName, attacker.Stats.CharacterName, StringComparison.Ordinal));

            // Any threatening act by the charmer or the charmer's apparent allies breaks the charm (PHB p.209; decision D15
            // of batch 12): the attacker's side is the charmer's, the same test as Command Undead (PHB p.211).
            bool charmerAlly = !casterMatch && source != null && source != target && !TeamUtility.IsEnemy(attacker, source);

            if (!casterMatch && !charmerAlly)
                continue;

            if (RemoveCondition(target, CombatConditionType.Charmed))
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"💔 {PartyLog.Who(target)} is no longer charmed after being attacked by {PartyLog.Who(attacker)}."));
            }

            return;
        }
    }

    /// <summary>
    /// Breaks Command Undead control when the caster (or their allies) threatens the commanded undead.
    /// PHB p.211: Any act by the caster or the caster's apparent allies that threatens the
    /// commanded undead breaks the spell immediately.
    /// </summary>
    public void BreakCommandUndeadOnHostileAction(CharacterController attacker, CharacterController target)
    {
        if (attacker == null || target == null || target.Stats == null)
            return;

        if (!target.IsCommandedUndead)
            return;

        CharacterController controller = target.CommandUndeadController;
        if (controller == null)
            return;

        // Check if attacker is the caster or an ally of the caster
        bool isCasterOrAlly = (attacker == controller) || !TeamUtility.IsEnemy(attacker, controller);

        if (isCasterOrAlly)
        {
            string attackerName = attacker.Stats != null ? attacker.Stats.CharacterName : "Unknown";
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("💔", $"{PartyLog.Who(target)} is no longer commanded! " +
                $"Threatening act by {PartyLog.Who(attacker, attackerName)} broke the Command Undead spell."));
            target.BreakCommandUndeadControl($"Threatening act by {attackerName}");
        }
    }

    private bool IsHostileSpellCast(CharacterController caster, SpellData spell, CharacterController primaryTarget, List<CharacterController> areaTargets, out CharacterController hostileTarget)
    {
        hostileTarget = null;

        if (caster == null || spell == null)
            return false;

        if (primaryTarget != null && primaryTarget.Stats != null && TeamUtility.IsEnemy(caster, primaryTarget))
        {
            hostileTarget = primaryTarget;
            return true;
        }

        if (areaTargets == null || areaTargets.Count == 0)
            return false;

        for (int i = 0; i < areaTargets.Count; i++)
        {
            CharacterController candidate = areaTargets[i];
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                continue;

            if (!TeamUtility.IsEnemy(caster, candidate))
                continue;

            hostileTarget = candidate;
            return true;
        }

        return false;
    }

    private void BreakInvisibilityOnHostileSpellCast(CharacterController caster, SpellData spell, CharacterController primaryTarget = null, List<CharacterController> areaTargets = null, bool atSquare = false)
    {
        if (caster == null || spell == null)
            return;

        // Aimed at a square to strike an unseen foe, it is an attack whoever is met there, a friend included (PHB p.245).
        if (!IsHostileSpellCast(caster, spell, primaryTarget, areaTargets, out CharacterController hostileTarget) && !atSquare)
            return;
        NoticeRules.Attacked(caster); // an attack is heard, with words or without (batch 17 step 6)

        if (!caster.HasActiveInvisibilityEffect)
            return;

        caster.BreakInvisibility("hostile spell", atSquare ? null : hostileTarget); // the line names nobody the caster does not see (batch 17 step 9)
        CastStageTrace.Mark(caster, spell, CastStageTrace.InvisibilityBreak, "broken");
    }

    /// <summary>The disturbance reason of a combat maneuver against a fascinated creature: an obvious threat (PHB p.29; CHR-026).</summary>
    public const string FascinationThreatManeuver = "maneuver";

    /// <summary>Per attacker: the (round, creature whose turn it was, target) of its last combat-noise notice.</summary>
    private readonly Dictionary<CharacterController, (int round, CharacterController turn, CharacterController target)> _lastWeaponAttackNoise
        = new Dictionary<CharacterController, (int round, CharacterController turn, CharacterController target)>();

    /// <summary>
    /// The hostile-action notices of one weapon attack against <paramref name="target"/>, sent by every swing
    /// (CharacterController.PerformSingleAttackWithCrit: single attacks, AoOs, full attacks, two-weapon fighting, flurries,
    /// natural, rake and grapple attacks), for PCs and NPCs alike: the attacker's charm or command undead on the target
    /// ends, a fascination by the attacker's side breaks (an obvious threat; a bard's fascinate, PHB p.29), the hostile
    /// action is recorded (fascinate's nearby combat), and the combat noise disturbs fascinated creatures within 20 ft of
    /// the target. The noise is sent once per attacker, target and turn, so a full attack is one noise as a single attack
    /// is (CHR-026).
    /// </summary>
    public void NotifyWeaponAttackAgainst(CharacterController attacker, CharacterController target, ItemData weapon = null)
    {
        if (attacker == null || attacker.Stats == null || target == null || target.Stats == null)
            return;
        NoticeRules.Attacked(attacker);
        BreakCharmOnHostileAction(attacker, target);
        BreakCommandUndeadOnHostileAction(attacker, target);
        BreakFascinationOnHostileAction(attacker, target, "attack");

        var noiseKey = (CurrentRound, CurrentCharacter, target);
        if (_lastWeaponAttackNoise.TryGetValue(attacker, out var lastKey) && lastKey == noiseKey)
            return;
        _lastWeaponAttackNoise[attacker] = noiseKey;
        BreakFascinationFromLoudNoise(attacker, target.GridPosition, radiusSquares: 4);
    }

    /// <summary>
    /// The turned-undead fear break of one weapon attack, sent by every swing before its roll
    /// (CharacterController.PerformSingleAttackWithCrit: single attacks, AoOs, full attacks, two-weapon fighting, flurries,
    /// natural, rake and grapple attacks), PC or NPC: the turner's attack on an undead it turned ends the turning unless it is
    /// a ranged attack from at least 10 feet away (PHB p.159; CMB-090). Before the roll, so the breaking attack gets no
    /// cowering +2, as the approach that RAW names as the break comes before a melee swing and as a maneuver's break does
    /// (NotifyManeuverAgainst; delegated RAW reading 2026-10-28, docs/systems/RULES_COVERAGE.md 4.1).
    /// </summary>
    public void BreakTurningBeforeSwing(CharacterController attacker, CharacterController target, ItemData weapon)
    {
        if (attacker == null || attacker.Stats == null || target == null || target.Stats == null)
            return;
        ProcessTurnUndeadMeleeFearBreak(attacker, target, BreaksTurning(attacker, target, weapon));
    }

    /// <summary>
    /// Whether a swing of <paramref name="weapon"/> (null: unarmed or natural) at <paramref name="target"/> breaks a turning
    /// (PHB p.159): a melee attack always does (a weapon that can also be thrown is melee only with the target in its melee
    /// reach), and a ranged attack does from closer than 10 feet (one square).
    /// </summary>
    private static bool BreaksTurning(CharacterController attacker, CharacterController target, ItemData weapon)
    {
        if (weapon == null)
            return true;
        bool melee = weapon.WeaponCat != WeaponCategory.Ranged
            && (!weapon.IsThrown || weapon.RangeIncrement <= 0
                || attacker.CanMeleeAttackDistance(attacker.GetMinimumDistanceToTarget(target), weapon));
        return melee || attacker.GetMinimumDistanceToTarget(target, chebyshev: true) < 2;
    }

    /// <summary>
    /// The hostile-action notices of a combat maneuver against <paramref name="target"/> (batch 12 step 14, CMB-090), sent
    /// by CharacterController.ExecuteSpecialAttack for the PC wrapper and the NPC executor alike: a maneuver is a
    /// threatening act, so it ends a charm by the attacker's side (PHB p.209; D15) and a command undead (PHB p.211), breaks
    /// a fascination (an obvious threat, PHB p.29), and, for the maneuvers that are melee attacks, ends the turning of an
    /// undead the attacker turned (PHB p.159). Waking an ally and turning undead are not maneuvers against the target.
    /// </summary>
    public void NotifyManeuverAgainst(CharacterController attacker, CharacterController target, SpecialAttackType type)
    {
        if (attacker == null || attacker.Stats == null || target == null || target.Stats == null)
            return;
        if (type == SpecialAttackType.WakeSleepingAlly || type == SpecialAttackType.TurnUndead)
            return;

        LightBearers.TurnsTo(attacker, target);
        NoticeRules.FoughtOrSpoke(attacker);
        BreakCharmOnHostileAction(attacker, target);
        BreakCommandUndeadOnHostileAction(attacker, target);
        BreakFascinationOnHostileAction(attacker, target, FascinationThreatManeuver);
        // Attempting a maneuver against a creature (a grapple included) attacks or disturbs it (the acid spray, D1).
        NotifyAttackedOrDisturbed(target, attacker);

        ProcessTurnUndeadMeleeFearBreak(attacker, target, IsMeleeManeuver(type));
    }

    /// <summary>Whether a maneuver is a melee attack that lays hands or a weapon on its target.</summary>
    internal static bool IsMeleeManeuver(SpecialAttackType type)
        => type == SpecialAttackType.Trip
            || type == SpecialAttackType.Disarm
            || type == SpecialAttackType.Grapple
            || type == SpecialAttackType.Sunder
            || type == SpecialAttackType.BullRushAttack
            || type == SpecialAttackType.BullRushCharge
            || type == SpecialAttackType.Overrun
            || type == SpecialAttackType.CoupDeGrace;

    public void BreakFascinationOnHostileAction(CharacterController attacker, CharacterController target, string disturbanceReason = "hostile action")
    {
        if (attacker == null || attacker.Stats == null || target == null || target.Stats == null)
            return;

        // A hostile action against a creature is a danger that keeps it from being fascinated for a while (the bard's
        // Fascinate, "nearby combat", BardicMusicRules.NearbyCombatReason; delegated RAW reading 2026-10-14).
        if (TeamUtility.IsEnemy(attacker, target))
            RecordHostileActionAgainst(target);

        if (!HasCondition(target, CombatConditionType.Fascinated))
            return;

        List<ConditionService.ActiveCondition> active = GetActiveConditions(target);
        if (active == null || active.Count == 0)
            return;

        for (int i = 0; i < active.Count; i++)
        {
            ConditionService.ActiveCondition condition = active[i];
            if (condition == null || ConditionRules.Normalize(condition.Type) != CombatConditionType.Fascinated)
                continue;

            CharacterController source = ResolveFascinationSource(condition);
            if (source == null || source.Stats == null)
                continue;

            bool hostileBySourceSide = attacker == source || TeamUtility.IsAlly(attacker, source);
            if (!hostileBySourceSide)
                continue;

            TryDisturbFascinatedTarget(target, condition, disturbanceReason, attacker);
            return;
        }
    }

    private CharacterController ResolveFascinationSource(ConditionService.ActiveCondition condition)
    {
        if (condition == null)
            return null;

        if (condition.Source != null)
            return condition.Source;

        if (condition.Data is FascinatedConditionData fascinatedData && fascinatedData.Caster != null)
            return fascinatedData.Caster;

        if (string.IsNullOrWhiteSpace(condition.SourceName))
            return null;

        List<CharacterController> all = GetAllCharacters();
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController candidate = all[i];
            if (candidate == null || candidate.Stats == null)
                continue;

            if (string.Equals(candidate.Stats.CharacterName, condition.SourceName, StringComparison.Ordinal))
                return candidate;
        }

        return null;
    }

    private void TryDisturbFascinatedTarget(
        CharacterController target,
        ConditionService.ActiveCondition fascinatedCondition,
        string reason,
        CharacterController disturber)
    {
        if (target == null || target.Stats == null || fascinatedCondition == null)
            return;

        CharacterController source = ResolveFascinationSource(fascinatedCondition);
        FascinatedConditionData data = fascinatedCondition.Data as FascinatedConditionData;

        string reasonText = string.IsNullOrWhiteSpace(reason) ? "disturbance" : reason;

        // A bard's fascination (PHB p.29; DMG p.301 fascinated): an obvious threat (an attack, a hostile spell or maneuver
        // against the creature) breaks it at once; a potential threat (the combat noise of an attack nearby) makes the bard
        // roll a new Perform check, the DC of the creature's new save (delegated RAW reading 2026-10-14, CHR-026). A foe
        // approaching the creature is not detected yet (no movement hook; CHR-020).
        bool bardic = fascinatedCondition.SourceId == BardicMusicRules.FascinateSourceId;
        bool obviousThreat = reasonText == "attack" || reasonText == "spell attack" || reasonText == "hostile action"
            || reasonText == FascinationThreatManeuver;
        if (bardic && obviousThreat)
        {
            if (RemoveCondition(target, CombatConditionType.Fascinated))
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("🔔", $"{PartyLog.Who(target)} is shaken out of the fascination by an obvious threat ({reasonText})."));
            return;
        }

        int disturbanceDc = 10;
        if (data != null)
            disturbanceDc = Mathf.Max(1, data.DisturbanceSaveDC);
        if (bardic && source != null)
        {
            int newCheck = BardicMusicRules.NewFascinateCheckForThreat(source);
            if (newCheck > 0)
            {
                disturbanceDc = newCheck;
                if (data != null)
                    data.DisturbanceSaveDC = newCheck;
            }
        }

        // A save against the fascinating effect (usually an enchantment such as Hypnotism): the shared modifier with
        // that spell's context, so the elf's +2 and Still Mind apply (SaveRules, CHR-018). A bard's fascinate is a
        // spell-like enchantment, saved against with the same context as its first save (BardicMusicRules).
        SaveContext fascinationContext = bardic
            ? BardicMusicRules.FascinateSaveContext()
            : data != null && !string.IsNullOrEmpty(data.SourceSpellId)
                ? SaveContext.ForSpellId(data.SourceSpellId, source != null ? source.Stats : null)
                : SaveContext.None;
        // The one save roll (SaveRollRules, D13).
        SaveRoll disturbanceSave = SaveRollRules.Roll(target.Stats, SavingThrowType.Will, disturbanceDc, fascinationContext, "Disturbance Will save");
        int saveTotal = disturbanceSave.Total;
        bool saveSucceeded = disturbanceSave.Succeeded;

        if (saveSucceeded)
        {
            if (RemoveCondition(target, CombatConditionType.Fascinated))
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("🔔", $"{PartyLog.Who(target)} is disturbed by {reasonText} and breaks free of fascination (Will {saveTotal} vs DC {disturbanceDc})."));
            }
            return;
        }

        string sourceName = source != null && source.Stats != null ? source.Stats.CharacterName : fascinatedCondition.SourceName;
        string disturberName = disturber != null && disturber.Stats != null ? disturber.Stats.CharacterName : "disturbance";
        if (!string.IsNullOrWhiteSpace(sourceName))
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("👁", $"{PartyLog.Who(target)} remains fascinated by {PartyLog.Who(source, sourceName)} despite {PartyLog.Who(disturber, disturberName)}'s {reasonText} (Will {saveTotal} vs DC {disturbanceDc})."));
    }

    public void BreakFascinationFromLoudNoise(CharacterController noiseSource, Vector2Int noiseOrigin, int radiusSquares = 6)
    {
        if (noiseSource == null || noiseSource.Stats == null)
            return;

        List<CharacterController> all = GetAllCharacters();
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController candidate = all[i];
            if (candidate == null || candidate == noiseSource || candidate.Stats == null || candidate.Stats.IsDead)
                continue;

            int dist = SquareGridUtils.GetDistance(noiseOrigin, candidate.GridPosition);
            if (dist > Mathf.Max(1, radiusSquares))
                continue;

            List<ConditionService.ActiveCondition> active = GetActiveConditions(candidate);
            if (active == null || active.Count == 0)
                continue;

            for (int condIndex = 0; condIndex < active.Count; condIndex++)
            {
                ConditionService.ActiveCondition condition = active[condIndex];
                if (condition == null || ConditionRules.Normalize(condition.Type) != CombatConditionType.Fascinated)
                    continue;

                CharacterController fascinationSource = ResolveFascinationSource(condition);
                if (fascinationSource == null || fascinationSource.Stats == null)
                    continue;

                bool fromSourceSide = noiseSource == fascinationSource || TeamUtility.IsAlly(noiseSource, fascinationSource);
                if (!fromSourceSide)
                    continue;

                TryDisturbFascinatedTarget(candidate, condition, "loud noise", noiseSource);
                break;
            }
        }
    }

    private bool IsActiveCombatant(CharacterController c)
    {
        // A despawned summon stays in the scene until the end of the frame it left play in (CRE-312).
        return c != null && c.gameObject != null && c.gameObject.activeInHierarchy && c.Stats != null && !c.IsRemovedFromPlay;
    }

    /// <summary>Get first alive hostile NPC (for backward compat in single-target scenarios).</summary>
    private CharacterController GetFirstAliveNPC()
    {
        foreach (var npc in NPCs)
        {
            if (!IsActiveCombatant(npc) || npc.Stats.IsDead) continue;
            if (npc.Team != CharacterTeam.Enemy) continue;
            return npc;
        }
        return null;
    }

    private Sprite LoadSprite(string path)
    {
        Sprite s = Resources.Load<Sprite>(path);
        if (s == null)
        {
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex != null)
            {
                s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 64f);
            }
        }
        return s;
    }

    private void CenterCamera()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 center = Grid.GetGridCenter();
            cam.transform.position = new Vector3(center.x, center.y, -10f);
            cam.orthographicSize = 10f;
        }
    }

    // ========== INITIATIVE & COMBAT START ==========

    /// <summary>
    /// Roll initiative for all combatants and start the first turn.
    /// D&D 3.5: 1d20 + initiative modifier (DEX mod + Improved Initiative feat bonus).
    /// </summary>
    public void StartCombat()
    {
        // A new fight: no hostile action has happened yet (bardic Fascinate's nearby combat, BardicMusicRules).
        _lastHostileActionRound.Clear();
        _lastWeaponAttackNoise.Clear();
        _meleeAttackedSinceTurnStart.Clear(); // no melee attack yet (PHB p.140; combat basics step 10)
        int turnOrderCountBefore = _turnService != null && _turnService.InitiativeOrder != null ? _turnService.InitiativeOrder.Count : 0;
        string currentCharacterName = CurrentCharacter != null && CurrentCharacter.Stats != null
            ? CurrentCharacter.Stats.CharacterName
            : "None";
        int activeNpcCountBefore = 0;
        if (NPCs != null)
        {
            for (int i = 0; i < NPCs.Count; i++)
            {
                CharacterController npc = NPCs[i];
                if (npc != null && npc.gameObject != null && npc.gameObject.activeSelf)
                    activeNpcCountBefore++;
            }
        }

        Debug.Log($"[CombatStart] Pre-start state | phase={CurrentPhase} | subPhase={CurrentSubPhase} | turnOrder={turnOrderCountBefore} | selectedCharacter={currentCharacterName} | activeNPCs={activeNpcCountBefore}");

        bool hasLingeringTurnState = _turnService != null && _turnService.HasInitiativeEntries();
        bool hasLingeringCombatSelections = _isInAttackSequence
            || _isSelectingSpecialAttack
            || _isSelectingWithdraw
            || _selectingFullRoundMove.HasValue
            || IsSelectingMoveAttackMove
            || _isAoETargeting
            || (_highlightedCells != null && _highlightedCells.Count > 0)
            || _waitingForAoOConfirmation;

        if (hasLingeringTurnState || hasLingeringCombatSelections)
        {
            Debug.LogWarning($"[CombatStart] Detected lingering combat state before StartCombat (turnState={hasLingeringTurnState}, selections={hasLingeringCombatSelections}). Forcing reset.");
            ResetCombatStateForNextEncounter("StartCombat.DefensivePreInit");
        }

        Debug.Log("[CombatStart] Starting combat");

        WaitingForPreCombatInventory = false;
        ResetPostCombatLootCollectionState("StartCombat");
        ClearDefeatedEnemies();
        Debug.Log("[XP] Cleared defeated enemy tracker for new combat.");
        _fightersThisCombat.Clear();
        _fightersThisCombat.AddRange(GetPartyForXP()); // who shares this fight's XP (PostFightContext.Fighters)

        PreCombatHubUI?.Close();
        if (StoreUI != null && StoreUI.IsOpen)
            StoreUI.Close();
        if (SpellPreparationUI != null && SpellPreparationUI.IsOpen)
            SpellPreparationUI.Close();

        if (PreCombatInventoryUI != null && PreCombatInventoryUI.IsOpen)
        {
            Debug.Log("[CombatStart] Closing pre-combat UI");
            PreCombatInventoryUI.Close(suppressCallback: true);
        }

        LootCollectionUI?.Close(invokeClosedCallback: false);
        Debug.Log($"[CombatStart] Post-loot reset checkpoint | waitingLoot={WaitingForLootCollection} | lootTriggered={_postCombatLootCollectionTriggered} | preCombatUiOpen={(PreCombatInventoryUI != null && PreCombatInventoryUI.IsOpen)} | lootUiAssigned={LootCollectionUI != null} | lootUiOpen={(LootCollectionUI != null && LootCollectionUI.IsOpen)}");
        PartyStash?.Lock();

        if (CombatUI == null)
        {
            Debug.LogError("[CombatStart] CombatUI is null. Cannot start combat.");
            return;
        }

        if (!CombatUI.gameObject.activeSelf)
        {
            Debug.LogWarning("[CombatStart] CombatUI inactive, activating");
            CombatUI.gameObject.SetActive(true);
        }

        TurnPhase previousPhase = CurrentPhase;
        CurrentPhase = TurnPhase.PCTurn;
        CurrentSubPhase = PlayerSubPhase.ChoosingAction;
        Debug.Log($"[CombatPhase] Transitioning: {previousPhase} → {CurrentPhase} (combat bootstrap)");

        CombatUI.InitializeForCombat();
        RecordCombatSidesAtStart();

        ClearAllActiveGreaseEffects();

        var activePCs = new List<CharacterController>();
        foreach (var pc in PCs)
        {
            if (IsActiveCombatant(pc) && !pc.Stats.IsDead)
                activePCs.Add(pc);
        }

        var activeNPCs = new List<CharacterController>();
        foreach (var npc in NPCs)
        {
            if (IsActiveCombatant(npc) && !npc.Stats.IsDead)
                activeNPCs.Add(npc);
        }

        Debug.Log($"[Initiative] Beginning initiative phase | activePCs={activePCs.Count} | activeNPCs={activeNPCs.Count}");

        // Everyone is flat-footed until its first turn (PHB p.137; CMB-028), PCs and NPCs alike; set before the first turn
        // starts, which TurnService.StartCombat does at once.
        var combatants = new List<CharacterController>(activePCs);
        combatants.AddRange(activeNPCs);
        LightBearers.StartOfBattle(combatants); // before anything asks who sees whom (batch 17 step 5b)
        // Awareness at the battle start (combat basics step 22b, CMB-028): decided once, after placement and before
        // initiative, and stored for the surprise round (step 22c); it changes no turn by itself.
        DecideBattleStartAwareness(combatants);
        // Who hides from whom (batch 17 step 10), then everybody's first look, which leaves out what it did not notice (step 6).
        HidingRules.StartOfBattle(BattleStartAwareness, combatants, this);
        SightRecorder.StartOfBattle(combatants);
        _conditionService?.ApplyCombatStartFlatFooted(combatants);
        // A new encounter: each barbarian may rage once in it (PHB p.25; D10).
        foreach (CharacterController c in combatants)
            if (c != null && c.Stats != null && !c.Stats.IsRaging)
                c.Stats.RagedThisEncounter = false;
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "Every combatant is flat-footed until its first turn (no Dexterity bonus to AC, no attacks of opportunity)."));

        List<CharacterController> forcedFirst = GetForcedFirstInitiativeActors();
        // The surprise round (combat basics step 22c, CMB-028, R7): TurnService runs one as round 0 when some but not all
        // of the combatants heard their opponents (BattleStartAwareness); a creature the decision did not cover counts as
        // aware. An unconscious creature (EncounterAwareness.IsUnconscious: unaware without a check, step 22b) cannot act
        // at the start, so it neither starts nor blocks a surprise round (delegated RAW reading, 2026-12-20).
        EncounterAwarenessResult awareness = BattleStartAwareness;
        System.Func<CharacterController, bool> isAware = awareness != null
            ? (System.Func<CharacterController, bool>)(c => awareness.IsAware(c) || awareness.EntryOf(c) == null)
            : null;
        _turnService?.StartCombat(activePCs, activeNPCs, IsPC, forcedFirst, isAware, EncounterAwareness.IsUnconscious);

        string orderStr = _turnService != null ? _turnService.GetInitiativeOrderString() : "No combatants";
        Debug.Log($"[Initiative] Combat begins! Initiative order:\n{orderStr}");

        // Publish combat started event
        GameEventSystem.Instance.Publish(new CombatStartedEvent
        {
            TotalCombatants = activePCs.Count + activeNPCs.Count,
            Round = _turnService != null && _turnService.StartedWithSurpriseRound ? 0 : 1 // round 0: the surprise round (step 22c)
        });

        UpdateInitiativeUI();
    }

    /// <summary>
    /// The awareness decided at the start of the current battle (combat basics step 22b, CMB-028; R8, R9, D6-D8): who
    /// heard its opponents before contact. Set by <see cref="StartCombat"/> after placement and before initiative, read by
    /// the surprise round (step 22c); null before the first battle and after the encounter reset. It changes no turn yet.
    /// </summary>
    public EncounterAwarenessResult BattleStartAwareness { get; private set; }

    /// <summary>
    /// The surprise round is running (combat basics step 22c, CMB-028; PHB p.137-138, R7): round 0, in which only the
    /// creatures aware at the battle start act, each with a single move or standard action (TurnService.IsSurpriseRound).
    /// </summary>
    public bool IsSurpriseRound => _turnService != null && _turnService.IsSurpriseRound;

    /// <summary>
    /// <paramref name="creature"/> was unaware at the battle start and the surprise round is running: it has no turn in it,
    /// rolls initiative when it ends and stays flat-footed until its turn in round 1 (TurnService.IsSurprised; PHB p.133,
    /// p.137, R7).
    /// </summary>
    public bool IsSurprised(CharacterController creature) => _turnService != null && _turnService.IsSurprised(creature);

    /// <summary>
    /// Whether <paramref name="creature"/>'s running turn is a surprise-round turn: it acts with a single move or standard
    /// action plus free actions (PHB p.137-138, R7; CharacterController.RefreshActionLimits sets
    /// ActionEconomy.SingleActionOnly from it at the turn start, as for the staggered).
    /// </summary>
    public bool IsSurpriseRoundTurnOf(CharacterController creature) => IsSurpriseRound && IsCurrentTurnOf(creature);

    /// <summary>
    /// The combat log's opening of the surprise round (combat basics step 22c; the PC UI's banner beside the initiative
    /// strip's "SURPRISE ROUND" and the turn indicator): who acts and who is surprised.
    /// </summary>
    private void AnnounceSurpriseRound()
    {
        if (_turnService == null || !_turnService.IsSurpriseRound)
            return;
        var acting = new List<CharacterController>();
        var surprised = new List<CharacterController>();
        foreach (TurnService.InitiativeEntry e in _turnService.InitiativeOrder)
            if (e?.Character?.Stats != null)
                acting.Add(e.Character);
        foreach (CharacterController c in _turnService.Surprised)
            if (c != null && c.Stats != null)
                surprised.Add(c);
        CombatUI?.ShowCombatLog(CombatLogHelper.Special("⚡", SurpriseRoundLine(acting, surprised)));
    }

    /// <summary>
    /// The line of <see cref="AnnounceSurpriseRound"/>. Under fair information a creature that the party does not know of is not on either
    /// list, as on the initiative strip, and the words that would tell one creature from several are always left out, since they count
    /// everybody (batch 17 step 22d).
    /// </summary>
    internal static string SurpriseRoundLine(List<CharacterController> acting, List<CharacterController> surprised)
    {
        bool one = surprised.Count == 1;
        return "Surprise round: "
            + PartyLog.AboutList(acting, $"{PartyLog.List(acting)}{PartyLog.Secret(acting.Count == 1 ? " acts, each" : " act, each")} with one move or standard action (PHB p.137-138)")
            + PartyLog.AboutList(acting, PartyLog.AboutList(surprised, "; "))
            + PartyLog.AboutList(surprised, $"{PartyLog.List(surprised)}{PartyLog.Secret(one ? " is" : " are")} surprised, flat-footed until{PartyLog.Secret(one ? " its turn in" : " their turns in")} round 1, "
                + $"{PartyLog.Secret(one ? "and rolls " : "and roll ")}initiative after this round")
            + ".";
    }

    /// <summary>
    /// Decides <see cref="BattleStartAwareness"/> for <paramref name="combatants"/>, PCs and NPCs alike: the scenario
    /// harness's list when it gives one (ScenarioHooks.AwarenessOverride: no dice, no log line), else the rule
    /// (<see cref="EncounterAwareness.Decide"/>), whose line for each creature goes to the combat log. An exception in the
    /// rule is logged and everyone counts as aware (the behaviour before step 22b), so the battle still starts.
    /// </summary>
    private void DecideBattleStartAwareness(List<CharacterController> combatants)
    {
        IEnumerable<CharacterController> scripted = ScenarioHooks.AwarenessOverride?.Invoke(combatants);
        if (scripted != null)
        {
            BattleStartAwareness = EncounterAwareness.FromList(combatants, scripted);
            return;
        }

        try
        {
            BattleStartAwareness = EncounterAwareness.Decide(combatants);
        }
        catch (System.Exception ex)
        {
            // A fault in the rule must not stop the battle from starting: everyone counts as aware, as before step 22b.
            Debug.LogError($"[Awareness] EncounterAwareness.Decide failed; every combatant counts as aware: {ex}");
            BattleStartAwareness = EncounterAwareness.FromList(combatants, combatants);
            return;
        }
        foreach (string line in BattleStartAwareness.LogLines)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", line));
            Debug.Log(PartyLog.Plain(line)); // with every number, whatever the party may read
        }
        Debug.Log($"[Awareness] {BattleStartAwareness.AwareCount} of {BattleStartAwareness.Entries.Count} combatants aware at the battle start");
    }

    private List<CharacterController> GetForcedFirstInitiativeActors()
    {
        if (ScenarioHooks.ForcedFirstInitiative != null && ScenarioHooks.ForcedFirstInitiative.Count > 0)
            return new List<CharacterController>(ScenarioHooks.ForcedFirstInitiative);

        if ((_isWizardSpellTestEncounter || _isClericSpellTestEncounter || _isMirrorImageTestEncounter) && IsActiveCombatant(PC1) && PC1 != null)
        {
            return new List<CharacterController> { PC1 };
        }

        return null;
    }

    /// <summary>Update the initiative panel in the UI.</summary>
    private void UpdateInitiativeUI()
    {
        if (CombatUI == null)
            return;

        PartyView.LookForBodies(GetAllCharacters());
        string display = _turnService != null ? _turnService.GetInitiativeDisplayString() : string.Empty;
        CombatUI.UpdateInitiativeDisplay(display);
    }

    private void OnTurnStarted(CharacterController character)
    {
        string characterName = character != null && character.Stats != null ? character.Stats.CharacterName : "<null>";
        Debug.Log($"[CombatPhase] OnTurnStarted | phase={CurrentPhase} | subPhase={CurrentSubPhase} | character={characterName}");

        if (character == null)
        {
            Debug.LogWarning("[CombatPhase] OnTurnStarted received null character.");
            return;
        }

        if (CurrentPhase == TurnPhase.CombatOver)
        {
            Debug.LogWarning($"[CombatPhase] Ignoring turn start for {characterName} because phase is CombatOver.");
            TurnDurations.ClearCurrentAnchor(); // effects created after the fight have no initiative count (CMB-006)
            return;
        }

        // Start-of-turn condition processing, once per turn for PCs and NPCs alike and before the turn-skip check, so a
        // creature that cannot act still loses its start-of-turn conditions such as ChargePenalty (CMB-006, CMB-075).
        // The combat-start flat-footed state ends here too, at a surprise-round turn as at any other (PHB p.133).
        _conditionService?.OnTurnStart(character);
        // A creature that did not run since its last turn started has stopped running (combat basics step 13, PHB p.144).
        RunRules.OnTurnStart(character);

        // Publish turn started event
        GameEventSystem.Instance.Publish(new TurnStartedEvent
        {
            Character = character,
            IsPC = IsPC(character),
            RoundNumber = CurrentRoundNumber,
            DelayedTurn = _turnService != null && _turnService.CurrentTurnIsDelayed // a delayed turn in the next round (step 15)
        });

        // Tick domain power durations at start of turn
        TickDomainPowerDurations(character);

        // Every creature's turn-start effects, cooldowns and per-turn resets, before either turn routine's skip gate, and
        // the one turn-start combat-end check (GameManager.TurnStart.cs; decision D3, CMB-075, CORE-003).
        if (BeginCombatantTurn(character))
            return;

        if (IsPC(character))
        {
            Debug.Log($"[CombatPhase] Entering player turn for {characterName}");
            StartPCTurn(character);
        }
        else
        {
            Debug.Log($"[CombatPhase] Entering NPC turn for {characterName}");
            TurnControl.AiTurnStarting(character); // presentation only (grouped AI turns): the pacing kind
            StartCoroutine(SingleNPCTurnFromInitiative(character));
        }
    }

    private void OnNewRound(int round)
    {
        Debug.Log($"[GameManager] ═══ ROUND {round} BEGINS ═══");

        // Publish new round event
        GameEventSystem.Instance.Publish(new NewRoundEvent { RoundNumber = round });

        CombatUI.AddTurnSeparator(round);
        // Round 0 is the surprise round (combat basics step 22c): its opening line.
        if (round == 0)
            AnnounceSurpriseRound();
        ResetQuickenedSpellTrackingForAllCharacters();
        ResetAttackDamageModesForAllCharacters();

        // Spell effects and conditions tick at their duration anchor's initiative count (OnInitiativeCountReached);
        // only those with no anchor in the initiative order tick here, at the round boundary (PHB p.138, CMB-006).
        TickAllSpellDurations(TicksAtRoundBoundary, roundBoundary: true);
        TickControlLinkDurations(TicksAtRoundBoundary); // control links with no anchor in the order (SPL-140)
        _conditionService?.OnRoundBoundary(TicksAtRoundBoundary);
        if (PoisonTiming.TickAtRoundBoundary(GetAllCharacters(), TicksAtRoundBoundary) > 0) // unanchored poison secondaries (CMB-007)
            UpdateAllStatsUI();

        // Tick summon durations (Summon Monster: 1 round/level)
        TickSummonDurations();

        // Tick all emanation durations (Magic Circles, etc.)
        TickEmanations();

        // Tick persistent Grease zones/objects.
        TickActiveGreaseEffects();

        // Keep Turn Undead tracker table aligned with condition expiration.
        PruneTurnUndeadTrackers();
        LogOngoingTurnUndeadStatusAtRoundStart();

        if (round > 0 && round % RoundsPerDay == 0)
            ProcessDailyEffects();
    }

    /// <summary>
    /// An initiative count was reached (TurnService), before its creature's turn starts, also for a dead creature
    /// whose turn is skipped: spell effects and conditions anchored to that creature lose a round, so an effect of N
    /// rounds ends just before the initiative count it began on, N rounds later (PHB p.138, CMB-006, CMB-034).
    /// </summary>
    private void OnInitiativeCountReached(CharacterController count)
    {
        if (CurrentPhase == TurnPhase.CombatOver)
        {
            TurnDurations.ClearCurrentAnchor(); // effects created after the fight have no initiative count
            return;
        }
        if (count == null)
            return;

        // Its count starts its new turn: a fall to dying on its last turn no longer delays its stabilization roll, and one
        // from a tick below or its turn-start damage does (PHB p.145; combat basics step 12, CMB-291).
        count.ClearFellDyingOnOwnTurn();

        System.Func<CharacterController, bool> atThisCount = anchor => TurnDurations.TicksAtCount(anchor, count);
        TickAllSpellDurations(atThisCount, roundBoundary: false);
        TickControlLinkDurations(atThisCount); // Dominate Person, Command Undead... (SPL-140)
        _conditionService?.OnInitiativeCountReached(count);
        PruneTurnUndeadTrackers();
        // A round of the bard's performance passes at his count, PC or NPC, dead or alive (BardicMusicRules, CHR-069).
        TickBardicMusicAtCount(count);
        // A round of rage passes at the barbarian's count, PC or NPC, acting or not (PHB p.25, decision D3, CHR-069).
        TickRageAtCount(count);
        // A caster's new turn owes a new concentration on its maintained spell (ConcentrationRules, SPL-153).
        TickSpellConcentrationAtCount(count);
        // A poison's secondary save comes 10 rounds after exposure, at the exposure turn's count (DMG p.296, CMB-007).
        if (PoisonTiming.TickAtCount(GetAllCharacters(), count) > 0)
            UpdateAllStatsUI();
    }

    /// <summary>
    /// <paramref name="removed"/> left the initiative order (a summon that ended or was slain): the durations it
    /// anchored pass to <paramref name="heir"/>'s count (null: the round boundary), so they keep one tick per round
    /// instead of ticking twice or skipping a round (PHB p.138, CMB-006).
    /// </summary>
    private void OnInitiativeCountRemoved(CharacterController removed, CharacterController heir)
    {
        List<CharacterController> all = GetAllCharacters();
        int moved = TurnDurations.Reanchor(all, removed, heir);
        moved += PoisonTiming.Reanchor(all, removed, heir); // pending poison secondaries follow the same heir (CMB-007)
        if (moved > 0)
            Debug.Log($"[Duration] {moved} duration(s) anchored to {removed?.Stats?.CharacterName ?? "<removed>"} now tick at {(heir != null && heir.Stats != null ? heir.Stats.CharacterName + "'s count" : "the round boundary")}.");
    }

    /// <summary>True when a duration with this anchor ticks at the round boundary: none, or not in the initiative order (CMB-006).</summary>
    private bool TicksAtRoundBoundary(CharacterController anchor)
        => TurnDurations.TicksAtRoundBoundary(anchor, _turnService != null ? (System.Func<CharacterController, bool>)(c => _turnService.GetInitiative(c) != null) : null);

    private void OnCombatEnded()
    {
        CombatEndRules.SideCounts sides = GetCombatEndSides();
        int aliveEnemiesBefore = sides.EnemiesIn;
        bool allNpcsDead = sides.EnemiesOut;
        bool allPcsDead = sides.PlayersOut;
        bool isVictory = allNpcsDead && !allPcsDead;
        // Both sides out when the initiative order runs dry before EvaluateCombatEnd decided: the same tie rule, the
        // dying PCs roll first and the party wins if any PC survives (owner interpretation 2026-10-11, CORE-038).
        if (allNpcsDead && allPcsDead && CurrentPhase != TurnPhase.CombatOver)
            isVictory = ResolvePartyDyingAfterBothSidesOut("OnCombatEnded");

        Debug.Log($"[LootFlow] OnCombatEnded triggered | frame={Time.frameCount} | activeNPCs={(NPCs != null ? NPCs.Count : 0)} | activePCs={(PCs != null ? PCs.Count : 0)} | aliveEnemiesBefore={aliveEnemiesBefore} | allNpcsDead={allNpcsDead} | allPcsDead={allPcsDead} | victory={isVictory}");

        // Clear aura save immunities (e.g., Gibbering 24-hour immunity) and frightful-presence immunities (D12) for the
        // new encounter
        AIService.ClearAuraSaveImmunities();
        FrightfulPresenceLedger.Clear();

        // Publish combat ended event
        GameEventSystem.Instance.Publish(new CombatEndedEvent
        {
            PlayerVictory = isVictory,
            Context = "OnCombatEnded"
        });

        CurrentPhase = TurnPhase.CombatOver;
        TurnControl.CombatEnded(); // presentation only (grouped AI turns): the pacing kind
        // A combat-end poison secondary can still drop the last PC: the victory then becomes a defeat (CMB-007).
        bool poisonDefeat = ResolvePendingPoisonSecondariesAtCombatEnd("OnCombatEnded") > 0
            && isVictory && GetCombatEndSides().PlayersOut;
        if (poisonDefeat)
            isVictory = false;
        // Before the cleanup below ends every condition: a sleeping, petrified or charmed enemy is overcome only while its
        // condition shows it.
        if (isVictory)
            CaptureDefeatedEnemiesSnapshotForXP("OnCombatEnded.Victory", countPartyControlled: true);
        // Every bard's song and its effects end with the fight, on both sides (BardicMusicRules, CHR-026, CHR-069).
        EndAllBardicMusicForCombatEnd();
        EffectService.ClearAll();
        ClearAllActiveGreaseEffects();
        ClearAllMirrorImageEffects("combat ended");
        MeleeReactionService.ClearAll();
        CurseTracker.ClearAll();
        _conditionService?.CleanupOnCombatEnd(GetAllCharacters());

        CombatUI.SetTurnIndicator(isVictory ? "VICTORY! All enemies defeated!" : "Combat has ended.");
        CombatUI.SetActionButtonsVisible(false);
        UpdateInitiativeUI();

        if (isVictory)
        {
            Debug.Log("[CombatEnd] OnCombatEnded detected victory; invoking loot collection.");
            BeginPostCombatLootCollection();
            Debug.Log($"[LootFlow] OnCombatEnded post-invoke state | waitingLoot={WaitingForLootCollection} | lootUiAssigned={LootCollectionUI != null}");
        }
        else if (poisonDefeat)
        {
            TurnVictoryIntoDefeatIfPartyOut("OnCombatEnded");
        }
        else
        {
            Debug.Log("[CombatEnd] OnCombatEnded without victory; skipping loot collection.");
        }
    }

    /// <summary>
    /// <paramref name="character"/>'s dying roll (CharacterController.ProcessEndOfTurnHPState: none on the turn it fell,
    /// PHB p.145, CMB-291), then the death cleanup. <paramref name="rollOut"/>: the both-sides-out roll-out (CORE-038).
    /// </summary>
    private void ProcessEndOfTurnHPState(CharacterController character, bool rollOut = false)
    {
        if (character == null || character.Stats == null)
            return;

        character.ProcessEndOfTurnHPState(rollOut);

        if (character.CurrentHPState == HPState.Dead)
        {
            NoteEnemyTurnedToStone(character);
            _conditionService?.CleanupOnDeath(character);
            HandleSummonDeathCleanup(character);
        }

        UpdateAllStatsUI();
    }

    /// <summary>
    /// The turn-skip gate of both turn routines: the turn is skipped only when the creature can take no action at all
    /// (<see cref="ConditionRules.DeniesAllActions(CharacterController)"/>, decision D4, CMB-075). A nauseated, pinned,
    /// panicked or turned creature gets its turn: a single move action, the grapple escape options, or the flight
    /// (<see cref="TryRunCompulsionTurn"/>).
    /// </summary>
    private bool ShouldSkipTurnDueToHPState(CharacterController character)
        => ConditionRules.DeniesAllActions(character);

    private string GetUnableToActReason(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return "cannot act";

        if (!character.CanTakeTurnActions())
        {
            if (character.CurrentHPState == HPState.Dead)
                return "is dead";

            return "is unconscious";
        }

        List<StatusEffect> active = character.GetActiveConditions();
        for (int i = 0; i < active.Count; i++)
        {
            CombatConditionType normalized = ConditionRules.Normalize(active[i].Type);
            if (normalized == CombatConditionType.HideousLaughter)
                return "is laughing uncontrollably";

            ConditionDefinition def = ConditionRules.GetDefinition(active[i].Type);
            if (def.PreventsStandardActions && def.PreventsFullRoundActions)
                return $"is {def.DisplayName.ToLowerInvariant()}";
        }

        return "cannot act";
    }
    /// <summary>Move to the next initiative slot and start that turn.</summary>
    private void NextInitiativeTurn()
    {
        CharacterController endingCharacter = CurrentCharacter;

        // A creature that has just delayed took no action and its turn is not over: its end-of-turn effects (a flier's stall
        // check, concentration, the conditions that end at the turn's end) come at the end of its delayed turn, or, when it
        // takes no delayed turn in this round, just before its next turn starts (TurnService.OnSuspendedTurnClosing; combat
        // basics step 15 and its review, R3, PHB p.160).
        bool suspendedByDelay = endingCharacter != null && _turnService != null && _turnService.IsDelaying(endingCharacter);
        if (!suspendedByDelay)
            RunEndOfTurnEffects(endingCharacter, CurrentRound, closingSuspendedTurn: false);

        // Every turn boundary checks the combat end (CORE-011): whatever dropped a creature during this turn, on
        // any path, the combat ends here at the latest. Checked before TurnEndedEvent so its subscribers see the end.
        bool combatOver = EvaluateCombatEnd("NextInitiativeTurn");

        if (endingCharacter != null)
            GameEventSystem.Instance.Publish(new TurnEndedEvent { Character = endingCharacter, Delayed = suspendedByDelay });

        // Threat map may have changed (NPC moved, character died, etc.)
        InvalidatePreviewThreats();

        // No next turn once the combat is over: an NPC turn would set the phase again.
        if (combatOver)
        {
            UpdateInitiativeUI();
            return;
        }

        _turnService?.EndTurn();
        UpdateInitiativeUI();
    }

    /// <summary>
    /// The end-of-turn effects of <paramref name="endingCharacter"/>'s turn of round <paramref name="turnRound"/>, PC or
    /// NPC: the turn end (<see cref="NextInitiativeTurn"/>) and the close of a turn suspended by a delay that was not taken
    /// in its round (<paramref name="closingSuspendedTurn"/>, <see cref="OnSuspendedTurnClosing"/>; combat basics step 15
    /// review, R3). A closing skips the dying roll: a creature that delayed was not dying then, and one that fell dying
    /// while it waited rolls at the end of its next turn, as without the delay (PHB p.145, CMB-291).
    /// </summary>
    private void RunEndOfTurnEffects(CharacterController endingCharacter, int turnRound, bool closingSuspendedTurn)
    {
        NoticeRules.AtTurnEnd(endingCharacter);
        List<CharacterController> everybody = GetAllCharacters();
        HidingRules.AtTurnEnd(endingCharacter, everybody, this);
        SightRecorder.EverybodyLooks(everybody);
        // It tells its allies the squares they lack (DR12), before a condition that kept it from speaking this turn can end.
        CallRules.AtTurnEnd(endingCharacter, everybody, this);
        // Spell-specific end-of-turn expiration (D&D 3.5e timing):
        // True Strike lasts until end of caster's next turn if unused.
        var trueStrike = endingCharacter != null ? endingCharacter.GetComponent<TrueStrikeEffect>() : null;
        trueStrike?.CheckExpirationAtTurnEnd(endingCharacter, turnRound);

        endingCharacter?.ProcessPinnedDurationAtTurnEnd();
        // A smite declared this turn and not used by an attack lapses (SmiteRules; delegated RAW reading 2026-10-14).
        if (endingCharacter != null && SmiteRules.LapseAtTurnEnd(endingCharacter.Stats))
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("✦", $"{PartyLog.Who(endingCharacter)}'s declared smite lapses unused (no use spent)."));
        // A Stunning Fist declared this turn and not used by an unarmed attack lapses (StunningFistRules; delegated RAW
        // reading 2026-12-20, combat basics step 19).
        if (endingCharacter != null && StunningFistRules.LapseAtTurnEnd(endingCharacter.Stats))
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("👊", $"{PartyLog.Who(endingCharacter)}'s declared Stunning Fist lapses unused (no attempt spent)."));
        WarnFlamingSphereNotMovedAtTurnEnd(endingCharacter);
        // Fascinate and Inspire Competence end when the bard spent no standard action on them this turn (PHB p.29).
        CheckBardicConcentrationAtTurnEnd(endingCharacter);
        // A maintained spell ends (or runs its tail) when its caster spent no standard action on it this turn (PHB p.176,
        // ConcentrationRules, decision D2, SPL-153), PC or NPC.
        CheckSpellConcentrationAtTurnEnd(endingCharacter);
        _conditionService?.OnTurnEnd(endingCharacter);
        if (!closingSuspendedTurn)
            ProcessEndOfTurnHPState(endingCharacter);
        // A disabled creature's strenuous act costs 1 hp once the act is complete (PHB p.145), after the dying check
        // so a creature that drops to -1 here starts its dying rolls next turn; the combat-end check below sees it.
        // An act that decided the fight was settled by EvaluateCombatEnd already.
        SettleStrenuousDamage(endingCharacter);
        // A full-round action started last turn and not completed on this one is lost (PHB p.142, p.174; combat basics step
        // 22, StartedFullRoundRules): a started casting with its spell.
        StartedFullRoundRules.AtTurnEnd(endingCharacter);
        // An average or worse flier that could not keep its minimum forward speed this turn (stunned, dazed or grappling)
        // stalls (DMG p.20, DR13; batch 16 step 6, FallingRules). Nothing for a creature on the ground.
        FallingRules.AtTurnEnd(endingCharacter);
    }

    // ========== TURN MANAGEMENT WITH ACTION ECONOMY ==========

    /// <summary>
    /// Begin a PC's turn with full action economy. <paramref name="resumesDelayedTurn"/>: the delayed turn of a creature
    /// that delayed this round (combat basics step 15): its turn-start rules work ran at its own count, so only the
    /// per-action part of the acting-turn checks runs again (<see cref="ResumeActingTurn"/>: perception and compulsions).
    /// </summary>
    public void StartPCTurn(CharacterController pc, bool resumesDelayedTurn = false)
    {
        if (CurrentPhase == TurnPhase.CombatOver) return;

        // ConditionService.OnTurnStart and the turn-start effects, resets and combat-end check (BeginCombatantTurn,
        // GameManager.TurnStart.cs) already ran in OnTurnStarted (CMB-006, D3).
        CloseInventoryIfOpen(); // UI: only the PC path has an inventory window open

        // If this PC is unconscious/dead, skip their actions.
        if (ShouldSkipTurnDueToHPState(pc))
        {
            if (pc != null && pc.Stats != null)
            {
                string reason = GetUnableToActReason(pc);
                CombatUI?.ShowCombatLog(CombatLogHelper.Failure("", $"⏭ {PartyLog.Who(pc)} {reason} and cannot act this turn."));
            }

            MaintainConcentrationOnSkippedTurn(pc); // a pinned or paralyzed caster still concentrates (ConcentrationRules)
            NextInitiativeTurn();
            return;
        }

        // Reset off-hand attack state for this turn.
        _offHandAttackUsedThisTurn = false;
        _offHandAttackAvailableThisTurn = pc.HasOffHandWeaponEquipped();
        _isSelectingOffHandTarget = false;
        _isSelectingOffHandThrownTarget = false;
        _currentOffHandBAB = 0;
        _currentOffHandWeapon = null;

        Debug.Log("=== TURN START ===");
        Debug.Log($"[Turn] Character: {pc.Stats.CharacterName}");
        Debug.Log($"[OffHand] _offHandAttackAvailableThisTurn: {_offHandAttackAvailableThisTurn}");
        Debug.Log($"[OffHand] _offHandAttackUsedThisTurn: {_offHandAttackUsedThisTurn}");

        // Reset dual-wielding prompt state for this turn.
        _dualWieldingChoiceMade = false;
        _isDualWielding = false;
        _mainHandPenalty = 0;
        _offHandPenalty = 0;
        _pendingAttackType = AttackType.Melee;
        _pendingDisarmUseOffHandSelection = false;
        _pendingSunderUseOffHandSelection = false;
        _usedNaturalAttackSequenceIndices.Clear();

        Debug.Log($"[Turn][OffHand] Flags reset for {pc.Stats.CharacterName}: available={_offHandAttackAvailableThisTurn}, used={_offHandAttackUsedThisTurn}");
        Debug.Log($"[Turn][DualWield] Turn start reset: choiceMade={_dualWieldingChoiceMade}, isDualWielding={_isDualWielding}, mainPenalty={_mainHandPenalty}, offPenalty={_offHandPenalty}");

        // Log turn start in combat log
        CombatUI.ShowCombatLog(CombatLogHelper.Special("⚔", resumesDelayedTurn
            ? $"{PartyLog.Who(pc)}'s delayed turn begins"
            : $"{PartyLog.Who(pc)}'s turn begins"));

        if (pc.IsGrappling())
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("🪢", "You are grappling — only grapple actions are available (spellcasting allowed with concentration and component restrictions)."));

        // UI flow reset. StartNewTurn already ran in BeginCombatantTurn; this touches only the UI attack-flow fields, and its
        // combat-end safety check finds the sides BeginCombatantTurn's check just found.
        EndAttackSequence();
        EndThrownAttackSequence();

        _loggedHeldChargeNoActionsReminder = false;

        CurrentPhase = TurnPhase.PCTurn;
        CurrentSubPhase = PlayerSubPhase.ChoosingAction;

        int pcIdx = GetPCIndex(pc);
        if (pcIdx > 0)
        {
            // The creature overloads (grouped AI turns step 8): a recorded highlight resolves against the creature.
            CombatUI.SetActivePC(pcIdx, pc);
            CombatUI.SetActiveNPC(-1, null); // Clear NPC highlights when a core party member is active
        }
        else
        {
            // Player-controlled non-party combatants (hirelings, dominated foes, etc.)
            // still use player input but are represented in NPC panels.
            CombatUI.SetActivePC(0, null);
            CombatUI.SetActiveNPC(NPCs.IndexOf(pc), pc);
        }

        // Update initiative UI to highlight current character
        UpdateInitiativeUI();

        // The perception check (PerceptionRules.ProcessTurnStart), the Turn Undead proximity check and the compulsion
        // pass (GameManager.TurnStart.cs): a confused, suggested, frightened, panicked or turned PC gets a forced turn (batch 12 step 7, owner decision 2026-10-23, Q1).
        // A resumed delayed turn ran the once-a-round parts at the creature's own count this round; the perception and the
        // compulsion pass run again, for what changed while it waited (combat basics step 15 and its review, R3).
        if (resumesDelayedTurn ? ResumeActingTurn(pc) : BeginActingTurn(pc))
            return;

        Debug.Log($"[Turn] Beginning turn for {pc.Stats.CharacterName}");
        Debug.Log("[Turn] Showing action buttons");
        ShowActionChoices();
        Debug.Log("[Turn] Player turn ready");
    }

    private IEnumerator ExecuteConfusedForcedPCTurn(CharacterController pc, ConfusedBehaviorController.ConfusedTurnDecision decision)
    {
        if (_confusedBehaviorController == null)
            yield break;

        yield return StartCoroutine(_confusedBehaviorController.ExecuteDecision(this, pc, decision));

        if (CurrentPhase == TurnPhase.PCTurn && IsCurrentTurnOf(pc))
            EndCurrentTurn();
    }

    // Legacy helper
    public void StartPlayerTurn()
    {
        // Start combat from beginning if no initiative order
        if (_turnService == null || !_turnService.HasInitiativeEntries())
            StartCombat();
        else
            _turnService.StartTurnAtCurrentIndex();
    }

    private void LogMenuFlow(string marker, CharacterController actor = null, string details = null)
    {
        string actorName = actor != null && actor.Stats != null ? actor.Stats.CharacterName : "<null>";
        bool menuOpen = CombatUI != null && CombatUI.IsSpecialStyleSelectionMenuOpen();
        string suffix = string.IsNullOrEmpty(details) ? string.Empty : $" | {details}";
        Debug.Log($"[GameManager][MenuFlow] {marker} | actor={actorName} | phase={CurrentPhase} | subPhase={CurrentSubPhase} | menuOpen={menuOpen} | frame={Time.frameCount}{suffix}\nStackTrace:\n{System.Environment.StackTrace}");
    }

    /// <summary>
    /// Show the action choice UI for the current PC.
    /// </summary>
    private void ShowActionChoices()
    {
        CharacterController pc = ActivePC;
        if (pc == null)
        {
            // A player-run creature that left play during its own turn has no choices left: end the turn here, so no PC
            // tail of the many that return to the action panel leaves it open (CRE-312).
            if (IsVacatedPlayerTurn)
                EndActivePCTurn();
            return;
        }

        // Every PC action comes back here once it has resolved, so this is where a PC-path kill, spell, maneuver,
        // AoO or tick that dropped the last creature of either side ends the combat (CORE-011).
        if (EvaluateCombatEnd("ShowActionChoices"))
            return;

        bool hasThrowableWeapon = pc.HasThrowableWeaponEquipped();
        bool hasOffHandWeapon = pc.HasOffHandWeaponEquipped();
        bool hasThrowableOffHandWeapon = pc.HasThrowableOffHandWeaponEquipped();

        // Keep simple off-hand gate synced with equipment presence.
        if (!hasOffHandWeapon)
            _offHandAttackAvailableThisTurn = false;

        bool hasMoreAttacks = _isInAttackSequence && _attackingCharacter == pc && HasMoreAttacksAvailable();
        bool offHandAvailable = IsOffHandAttackAvailable();

        Debug.Log("=== SHOW ACTION CHOICES ===");
        Debug.Log($"[OffHand] _offHandAttackAvailableThisTurn: {_offHandAttackAvailableThisTurn}");
        Debug.Log($"[OffHand] _offHandAttackUsedThisTurn: {_offHandAttackUsedThisTurn}");
        Debug.Log($"[OffHand] IsOffHandAttackAvailable(): {offHandAvailable}");
        Debug.Log($"[OffHand] HasOffHandWeaponEquipped(): {hasOffHandWeapon}");
        Debug.Log($"[OffHand] HasThrowableOffHandWeaponEquipped(): {hasThrowableOffHandWeapon}");
        Debug.Log($"[Actions] Showing choices for {pc.Stats.CharacterName}: hasThrowableWeapon={hasThrowableWeapon}, hasOffHandWeapon={hasOffHandWeapon}, hasThrowableOffHandWeapon={hasThrowableOffHandWeapon}, offHandAvailable={offHandAvailable}, offHandGate={_offHandAttackAvailableThisTurn}, inSequence={_isInAttackSequence}, hasMoreAttacks={hasMoreAttacks}, offHandUsed={_offHandAttackUsedThisTurn}, dwChoiceMade={_dualWieldingChoiceMade}, isDualWielding={_isDualWielding}, selectingOffHandThrown={_isSelectingOffHandThrownTarget}");

        LogMenuFlow("ShowActionChoices:ENTER", pc, $"isGrappling={pc.IsGrappling()}, isPinned={pc.IsPinned()}");

        // SAFETY CHECK: A delayed coroutine from a previous action can fire while a submenu is open.
        // In that case we must not refresh action choices or hide transient panels.
        bool isSubmenuOpen = CombatUI != null && CombatUI.IsSpecialStyleSelectionMenuOpen();
        if (isSubmenuOpen)
        {
            LogMenuFlow("ShowActionChoices:ABORT_SUBMENU_OPEN", pc, "Submenu is open; skipping action choice refresh");
            Debug.Log("[GameManager][MenuFlow] ABORT: Submenu is open, skipping ShowActionChoices");
            return;
        }

        CurrentSubPhase = PlayerSubPhase.ChoosingAction;
        _currentAttackType = GetDefaultAttackType(pc);
        ClearPendingNaturalAttackSelection();
        EndGrappleContextMenuDisplayLock();
        CombatUI.HideSummonContextMenu();
        CombatUI.HideDisguiseSelfRaceSelector();

        _waitingForAoOConfirmation = false;
        _pendingAoOAction = null;
        _isSelectingWithdraw = false;
        _selectingFullRoundMove = null;
        _mamStage = MoveAttackMoveStage.None; // combat basics step 18
        _isSelectingBreakWallTarget = false;
        _isSelectingTurnUndead = false;
        _turnUndeadPendingInvoker = null;
        _turnUndeadPendingGreater = false;
        _spellcastProvocationCancelled = false;
        ClearSpellcastResourceSnapshot();
        ClearDisarmSequenceState();
        LogMenuFlow("ShowActionChoices:HIDE_TRANSIENT_PANELS", pc);
        ClearOverrunDestinationSelectionState();
        ClearOverrunChoiceState();
        CombatUI.HideAoOConfirmationPrompt();
        CombatUI.HideDisarmWeaponSelection();
        CombatUI.HideSpecialStyleSelectionMenu();
        CombatUI.HidePickUpItemSelection();
        CombatUI.HideDropEquippedItemSelection();
        // Hide movement path preview and hover marker when leaving movement phase
        if (_pathPreview != null) _pathPreview.HidePath();
        if (_hoverMarker != null) _hoverMarker.Hide();

        // Reset transient charge state whenever we return to action menu
        _chargeTarget = null;
        _pendingChargePath.Clear();
        _pendingChargeBullRush = false;

        Grid.ClearAllHighlights();
        _highlightedCells.Clear();

        HighlightCharacterFootprint(pc, HighlightType.Selected);

        TurnControl.PlayerControlReturned(pc); // presentation only (grouped AI turns): the pacing kind
        CombatUI.ShowActionButtonsForCharacter(pc);
        CombatUI.HideSpecialAttackMenu();

        string pcName = pc.Stats.CharacterName;
        string actionInfo = pc.Actions.GetStatusString();

        string weaponStateInfo = string.Empty;
        ItemData currentWeapon = pc.GetEquippedMainWeapon();
        if (currentWeapon != null)
        {
            weaponStateInfo = $"\nAttack Source: {currentWeapon.Name}";
            if (currentWeapon.RequiresReload)
                weaponStateInfo += $"\n{pc.GetWeaponLoadStateLabel(currentWeapon)}";
        }
        else
        {
            var unarmed = pc.GetUnarmedDamage();
            weaponStateInfo = $"\nAttack Source: Unarmed strike ({unarmed.damageCount}d{unarmed.damageDice})";
        }

        string dwInfo = "";
        if (pc.CanDualWield())
            dwInfo = "\n" + pc.GetDualWieldDescription();

        string featInfo = "";
        if (pc.Stats.Feats.Count > 0)
            featInfo = $"\nFeats: {string.Join(", ", pc.Stats.Feats)}";

        // Show spell info for spellcasters
        string spellInfo = "";
        if (pc.Stats.IsSpellcaster)
        {
            var spellComp = pc.Spellcasting;
            if (spellComp != null)
                spellInfo = $"\n✦ Spells: {spellComp.GetSlotSummary()}";
        }

        // The surprise round's banner (combat basics step 22c, PHB p.137-138): a single move or standard action.
        string surpriseInfo = IsSurpriseRound ? "SURPRISE ROUND (one move or standard action) - " : "";
        CombatUI.SetTurnIndicator($"{surpriseInfo}{pcName}'s Turn - Choose an action  [I] Inventory  [K] Skills\n{actionInfo}{weaponStateInfo}{dwInfo}{featInfo}{spellInfo}");

        if (!pc.Actions.HasAnyActionLeft)
        {
            if (_isInAttackSequence && _attackingCharacter == pc)
            {
                // Only a step the PC can still pay for (a lone attack after a move leaves none, PHB p.143).
                if (IsIterativeAttackSequenceActiveFor(pc))
                {
                    AttackType uiAttackType = AttackIntent.ForUi(this, pc).UiAttackType;
                    int attacksRemaining = pc.GetRemainingMainHandAttackSteps(
                        UsesInnateNaturalAttackSequence(pc, uiAttackType, pc.GetEquippedMainWeapon()) ? AttackStepKind.NaturalSequence : AttackStepKind.MainHand);
                    // With the natural attacks beside the weapon (MM p.311; CMB-077).
                    if (uiAttackType == AttackType.Melee && pc.CanStillReachFullAttack())
                        attacksRemaining += pc.GetRemainingNaturalAttacksBesideWeapon();
                    // From the creature's own sequence, so a maneuver step taken mid-sequence is counted.
                    int nextStepBab = GetAttackSequenceBaseAttackBonus(pc, uiAttackType, pc.ProgressiveAttackPool.MainHandStepsUsed);
                    if (_isDualWielding && (uiAttackType == AttackType.Melee || uiAttackType == AttackType.Thrown))
                        nextStepBab += _mainHandPenalty;
                    // A natural attack beside the weapon next (MM p.311-312; combat basics step 6): its own BAB.
                    int naturalBesideBab = 0;
                    bool naturalBesideNext = uiAttackType == AttackType.Melee && pc.TryGetNextNaturalAttackBesideWeaponBab(_isDualWielding, out naturalBesideBab);
                    if (naturalBesideNext)
                        nextStepBab = naturalBesideBab;
                    CombatUI.SetTurnIndicator($"{pcName}'s Turn - Iterative attacks remaining: {attacksRemaining} (next {(naturalBesideNext ? "natural attack " : string.Empty)}BAB {CharacterStats.FormatMod(nextStepBab)}). Use Attack (Melee - Full Round) or Attack (Thrown - Full Round), or End Turn.");
                }
                else
                {
                    CombatUI.SetTurnIndicator($"{pcName}'s Turn - Iterative attack sequence complete. You may still use free actions/special toggles or End Turn.");
                }
            }
            else if (CanUseGrappleAttackOption(pc))
            {
                int attacksRemaining = GetRemainingGrappleAttackActions(pc);
                int nextBab = GetCurrentGrappleAttackBonus(pc);
                CombatUI.SetTurnIndicator($"{pcName}'s Turn - Grapple attacks remaining: {attacksRemaining} (next BAB {CharacterStats.FormatMod(nextBab)}). Use Special Attack → Grapple, or End Turn.");
            }
            else if (CanUseTripAttackOption(pc))
            {
                int attacksRemaining = GetRemainingTripAttackActions(pc);
                int nextBab = GetCurrentTripAttackBonus(pc);
                CombatUI.SetTurnIndicator($"{pcName}'s Turn - Trip attempts remaining: {attacksRemaining} (next BAB {CharacterStats.FormatMod(nextBab)}). Use Special Attack → Trip, or End Turn.");
            }
            else if (CanUseDisarmAttackOption(pc))
            {
                int attacksRemaining = GetRemainingDisarmAttackActions(pc);
                int nextBab = GetCurrentDisarmAttackBonus(pc);
                CombatUI.SetTurnIndicator($"{pcName}'s Turn - Disarm-capable attacks remaining: {attacksRemaining} (next BAB {CharacterStats.FormatMod(nextBab)}). Use Special Attack → Disarm, or End Turn.");
            }
            else if (CanUseSunderAttackOption(pc))
            {
                int attacksRemaining = GetRemainingSunderAttackActions(pc);
                int nextBab = GetCurrentSunderAttackBonus(pc);
                CombatUI.SetTurnIndicator($"{pcName}'s Turn - Sunder-capable attacks remaining: {attacksRemaining} (next BAB {CharacterStats.FormatMod(nextBab)}). Use Special Attack → Sunder, or End Turn.");
            }
            else if (IsHoldingTouchCharge(pc))
            {
                string heldSpellName = GetHeldTouchSpellName(pc);
                CombatUI.SetTurnIndicator($"{pcName}'s Turn - No main actions left. You may still discharge {heldSpellName} (free action) or End Turn.");

                if (!_loggedHeldChargeNoActionsReminder)
                {
                    CombatUI.ShowCombatLog(CombatLogHelper.SpellEffect("", $"✋ {PartyLog.Who(pc, pcName)} has no main actions left but is still holding {heldSpellName}. Discharging is a free action."));
                    _loggedHeldChargeNoActionsReminder = true;
                }
            }
            else
            {
                CombatUI.SetTurnIndicator($"{pcName}'s Turn - No actions remaining. Click End Turn when ready.");
                Debug.Log($"[TurnFlow] {pcName} has no main actions left; waiting for manual End Turn.");
            }
        }
        LogMenuFlow("ShowActionChoices:EXIT", pc, $"hasAnyActionLeft={pc.Actions.HasAnyActionLeft}");
    }

    private bool IsCombatEncounterRunning()
    {
        return _turnService != null && _turnService.HasInitiativeEntries() && CurrentPhase != TurnPhase.CombatOver;
    }

    /// <summary>
    /// The Use Item panel's and the character sheet's call (and the harness's Ui UseItem step). Outside combat the item is
    /// used at once, with no action. In combat this is the PC's entry to the catalog's use-item action (batch 13 step 14):
    /// the PC UI's own gates (the active character, choosing an action, no prompt open), then <see cref="RunPlayerAction"/>
    /// with the use-item entry, whose executor (UseItemActionExecutor, core ActionCore_UseItem) is the one the AI and the
    /// harness run too; the runner continues the PC UI after it. True when the use started (its outcome is the runner's).
    /// </summary>
    public bool TryUseConsumableFromInventory(CharacterController actor, int inventoryIndex, out string feedback)
    {
        feedback = string.Empty;
        _lastConsumableCast = null; // this use's scroll or wand cast, if it opens one (ConsumableCastAwaitingSpend)

        if (actor == null || actor.Stats == null)
        {
            feedback = "No active character.";
            return false;
        }

        var invComp = actor.InventoryComp;
        var inv = invComp != null ? invComp.CharacterInventory : null;
        if (inv == null)
        {
            feedback = $"{actor.Stats.CharacterName} has no inventory.";
            return false;
        }

        if (inventoryIndex < 0 || inventoryIndex >= inv.GeneralSlots.Length)
        {
            feedback = "Invalid inventory slot.";
            return false;
        }

        ItemData item = inv.GeneralSlots[inventoryIndex];
        if (item == null)
        {
            feedback = "Inventory slot is empty.";
            return false;
        }

        if (!item.IsConsumable)
        {
            feedback = $"{item.Name} is not a consumable item.";
            return false;
        }

        if (IsCombatEncounterRunning())
        {
            if (!IsPlayerTurn || ActivePC != actor)
            {
                feedback = "Only the active character can use consumables during combat.";
                return false;
            }

            if (CurrentSubPhase != PlayerSubPhase.ChoosingAction)
            {
                feedback = "Cannot use items right now.";
                return false;
            }

            if (_waitingForAoOConfirmation)
            {
                feedback = "Resolve the current attack-of-opportunity prompt first.";
                return false;
            }

            string actionReason = GetUseItemDisabledReason(actor);
            if (actionReason != null)
            {
                feedback = actionReason;
                return false;
            }

            ActionContext useCtx = ActionContext.For(ActionIds.UseItem, actor, ActorSource.Ui);
            useCtx.Item = item;
            useCtx.InventoryIndex = inventoryIndex;
            RunPlayerAction(useCtx);
            feedback = $"Using {item.Name}...";
            return true;
        }

        if (!ApplyConsumableEffectAndConsume(actor, inventoryIndex, out string outOfCombatResult))
        {
            feedback = outOfCombatResult;
            return false;
        }

        feedback = outOfCombatResult;
        UpdateAllStatsUI();
        return true;
    }

    /// <summary>
    /// The PC inventory's combat gates (batch 13 step 15, Q5 default), as for a consumable: the active character on its
    /// turn, choosing an action, no attack-of-opportunity prompt open. False with <paramref name="feedback"/> otherwise.
    /// </summary>
    private bool CanChangeEquipmentFromInventoryNow(CharacterController actor, out string feedback)
    {
        feedback = string.Empty;
        if (!IsPlayerTurn || ActivePC != actor)
        {
            feedback = "Only the active character can change equipment during combat.";
            return false;
        }
        if (CurrentSubPhase != PlayerSubPhase.ChoosingAction)
        {
            feedback = "Cannot change equipment right now.";
            return false;
        }
        if (_waitingForAoOConfirmation)
        {
            feedback = "Resolve the current attack-of-opportunity prompt first.";
            return false;
        }
        return true;
    }

    /// <summary>
    /// The character sheet's inventory puts the pack item at <paramref name="generalIndex"/> in <paramref name="slot"/>
    /// (InventoryUI.OnEquipSlotClicked). Outside combat it is equipped at once (Inventory.EquipFromInventory). In combat
    /// (batch 13 step 15, owner question Q5's default) it is a catalog action at its RAW cost through
    /// <see cref="RunPlayerAction"/>, the same entry every creature uses (ITM-069): a weapon is drawn (DrawWeapon: a move
    /// action, free with Quick Draw or with a regular move at base attack bonus +1), a shield readied (ReadyShield); armor
    /// and the other worn slots are locked (ITM-095). True when the change was made or the action started.
    /// </summary>
    public bool TryInventoryEquip(CharacterController actor, int generalIndex, EquipSlot slot, out string feedback)
    {
        feedback = string.Empty;
        Inventory inv = EquipmentActionRules.InventoryOf(actor);
        if (actor == null || actor.Stats == null || inv == null || generalIndex < 0 || generalIndex >= inv.GeneralSlots.Length)
        {
            feedback = "Invalid inventory slot.";
            return false;
        }
        ItemData item = inv.GeneralSlots[generalIndex];
        if (item == null || !item.CanEquipIn(slot))
        {
            feedback = item == null ? "Inventory slot is empty." : $"{item.Name} cannot go in {slot}.";
            return false;
        }
        if (!IsCombatEncounterRunning())
            return inv.EquipFromInventory(generalIndex, slot);

        if (!CanChangeEquipmentFromInventoryNow(actor, out feedback))
            return false;
        if (!EquipmentActionRules.IsHandSlot(slot))
        {
            feedback = $"{item.Name}: {EquipmentActionRules.WornSlotLockedReason(slot, item)}.";
            return false;
        }

        ActionContext ctx;
        if (item.IsShield)
        {
            ctx = ActionContext.For(ActionIds.ReadyShield, actor, ActorSource.Ui);
        }
        else if (item.IsWeapon)
        {
            ctx = ActionContext.For(ActionIds.DrawWeapon, actor, ActorSource.Ui);
            ctx.Variant = ItemData.ResolveHandAlias(slot) == EquipSlot.LeftHand ? EquipmentActionRules.VariantLeftHand : EquipmentActionRules.VariantRightHand;
        }
        else
        {
            feedback = $"{item.Name}: only a weapon is drawn or a shield readied in combat (PHB p.142).";
            return false;
        }
        ctx.Item = item;
        ctx.InventoryIndex = generalIndex;
        // Refused here, with nothing spent, so the sheet shows why (a full hand: no silent move to the other hand).
        Legality legal = item.IsShield ? CheckReadyShield(actor, generalIndex, item, null) : CheckDrawWeapon(actor, generalIndex, item, ctx.Variant);
        if (!legal.Ok)
        {
            feedback = $"{item.Name}: {legal.Reason}.";
            return false;
        }
        RunPlayerAction(ctx);
        return true;
    }

    /// <summary>
    /// The character sheet's inventory takes the item in <paramref name="slot"/> off (InventoryUI.OnEquipSlotClicked).
    /// Outside combat it goes to the pack at once. In combat (batch 13 step 15, Q5 default) a held weapon is sheathed
    /// (SheatheWeapon: a move action that provokes) and a readied shield loosed (ReadyShield "loose": a move action, the
    /// shield dropped, PHB p.143), through <see cref="RunPlayerAction"/>; armor and the other worn slots are locked
    /// (ITM-095). True when the change was made or the action started.
    /// </summary>
    public bool TryInventoryUnequip(CharacterController actor, EquipSlot slot, out string feedback)
    {
        feedback = string.Empty;
        Inventory inv = EquipmentActionRules.InventoryOf(actor);
        ItemData item = inv != null ? inv.GetEquipped(slot) : null;
        if (actor == null || actor.Stats == null || item == null)
        {
            feedback = "Nothing is equipped there.";
            return false;
        }
        if (!IsCombatEncounterRunning())
            return inv.Unequip(slot);

        if (!CanChangeEquipmentFromInventoryNow(actor, out feedback))
            return false;
        if (!EquipmentActionRules.IsHandSlot(slot))
        {
            feedback = $"{item.Name}: {EquipmentActionRules.WornSlotLockedReason(slot, item)}.";
            return false;
        }

        ActionContext ctx;
        if (EquipmentActionRules.IsReadiedShield(item))
        {
            ctx = ActionContext.For(ActionIds.ReadyShield, actor, ActorSource.Ui);
            ctx.Variant = EquipmentActionRules.VariantLoose;
        }
        else
        {
            ctx = ActionContext.For(ActionIds.SheatheWeapon, actor, ActorSource.Ui);
        }
        ctx.Item = item;
        Legality legal = EquipmentActionRules.IsReadiedShield(item) ? CheckReadyShield(actor, -1, item, ctx.Variant) : CheckSheatheWeapon(actor, item);
        if (!legal.Ok)
        {
            feedback = $"{item.Name}: {legal.Reason}.";
            return false;
        }
        RunPlayerAction(ctx);
        return true;
    }

    /// <summary>
    /// Why <paramref name="actor"/> cannot handle items at all now, or null: pinned (PHB p.156), in a wild shape whose
    /// gear is melded into the form (PHB p.197; CHR-020), or incorporeal (batch 15 step 15: an incorporeal creature cannot
    /// manipulate objects, DMG p.295, and cannot drink a potion or apply an oil, DMG p.229; its own gear is not exempt,
    /// delegated RAW reading 2026-11-30, RULES_COVERAGE 4.1). The PC's Use Item button and the use-item and retrieve-item
    /// entries (GetUseItemDisabledReason, CanUseItemManipulationAction), the draw, sheathe, ready-shield and pick-up entries,
    /// AiWeaponFallback and the AI's consumable chooser read it; dropping an item does not (GetDropEquippedItemDisabledReason).
    /// No action is tested here (<see cref="CanUseItemManipulationAction"/>).
    /// </summary>
    internal static string ItemManipulationConditionRefusal(CharacterController actor)
    {
        if (actor == null)
            return "No active character.";
        if (actor.HasCondition(CombatConditionType.Pinned))
            return "Pinned creatures cannot manipulate items; only grapple escape actions are allowed.";
        if (!WildShapeRules.CanManipulateItems(actor.Stats))
            return "In animal form (Wild Shape): the gear is melded into the form.";
        if (actor.IsIncorporeal)
            return "Incorporeal creatures cannot manipulate objects or drink potions (DMG p.229, p.295).";
        return null;
    }

    /// <summary>
    /// True when <paramref name="actor"/> can take a move-action item manipulation now (retrieving a stored item or
    /// picking one up, PHB p.141-142, Table 8-2; batch 13 step 14, ITM-005): no condition bars it
    /// (<see cref="ItemManipulationConditionRefusal"/>) and a move action is left, or a standard action to trade for one
    /// or to use an item in hand (ItemUseRules).
    /// </summary>
    private bool CanUseItemManipulationAction(CharacterController actor, out string reason)
    {
        reason = ItemManipulationConditionRefusal(actor);
        if (reason != null)
            return false;
        reason = string.Empty;
        if (actor.Actions.HasMoveAction || actor.Actions.CanConvertStandardToMove || actor.Actions.HasStandardAction)
            return true;

        reason = "No move or standard action left (retrieving a stored item is a move action, PHB p.141).";
        return false;
    }

    /// <summary>
    /// Why <paramref name="character"/> cannot drop a held item now, or empty: the drop entry's gate (its CanStart, batch 13
    /// step 15, D8) and the PC Drop button's. Dropping a held item is a free action (PHB p.141, Table 8-2).
    /// </summary>
    public string GetDropEquippedItemDisabledReason(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return "No active character";

        Inventory inv = character.InventoryComp?.CharacterInventory;
        if (inv == null)
            return "No inventory";

        if (character.HasCondition(CombatConditionType.Pinned))
            return "Pinned: only grapple escape actions allowed";

        // A readied shield is loosed, not dropped (PHB p.143); a retrieved item in hand can be dropped (D7, D8).
        bool droppable = (inv.RightHandSlot != null && !EquipmentActionRules.IsReadiedShield(inv.RightHandSlot))
            || (inv.LeftHandSlot != null && !EquipmentActionRules.IsReadiedShield(inv.LeftHandSlot))
            || (character.RetrievedItem != null && character.IsHoldingRetrievedItem(character.RetrievedItem));
        if (!droppable)
            return "No held item";

        return string.Empty;
    }

    // ==================== QUICK ITEM USE ====================

    /// <summary>
    /// Called when the "Use Item" button is pressed in combat.
    /// Opens the QuickItemUsePanel showing the active character's consumable items.
    /// </summary>
    public void OnUseItemButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "using items"))
            return;

        if (!CanUseItemManipulationAction(pc, out string reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot use items: {reason}"));
            return;
        }

        if (QuickItemUsePanel == null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Quick Item Use panel is not available."));
            return;
        }

        // Set up callbacks
        QuickItemUsePanel.OnItemSelected = (inventoryIndex) =>
        {
            // The use-item action (TryUseConsumableFromInventory -> RunPlayerAction): the runner continues the PC UI after
            // it (the action panel, or the targeting of a scroll's or wand's spell). Only a use that never started returns
            // to the action panel here.
            if (TryUseConsumableFromInventory(pc, inventoryIndex, out string feedback))
            {
                CombatUI?.ShowCombatLog(feedback);
            }
            else
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{feedback}"));
                ShowActionChoices();
            }
        };
        QuickItemUsePanel.OnCancelled = () =>
        {
            ShowActionChoices();
        };

        QuickItemUsePanel.Open(pc);
    }

    public void OnDropEquippedItemButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "dropping equipped items"))
            return;

        string disabledReason = GetDropEquippedItemDisabledReason(pc);
        if (!string.IsNullOrEmpty(disabledReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot drop an equipped item: {disabledReason}."));
            return;
        }

        if (!TryGetHeldItemDropOptions(pc, out List<DropEquippedHeldItemOption> options))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no held item to drop."));
            ShowActionChoices();
            return;
        }

        if (options.Count == 1 || CombatUI == null)
        {
            StartDropAction(pc, options[0].HeldItem);
            return;
        }

        List<string> optionLabels = new List<string>(options.Count);
        for (int i = 0; i < options.Count; i++)
        {
            optionLabels.Add(options[i].GetSelectionLabel());
        }

        CombatUI.ShowDropEquippedItemSelection(
            pc.Stats.CharacterName,
            optionLabels,
            onSelect: selectedIndex =>
            {
                if (selectedIndex < 0 || selectedIndex >= options.Count)
                {
                    ShowActionChoices();
                    return;
                }

                List<DropEquippedHeldItemOption> latestOptions = new List<DropEquippedHeldItemOption>();
                TryGetHeldItemDropOptions(pc, out latestOptions);

                ItemData selectedItem = options[selectedIndex].HeldItem;
                bool stillHeld = latestOptions.Exists(o => ReferenceEquals(o.HeldItem, selectedItem));
                if (!stillHeld)
                {
                    CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "That held item is no longer equipped."));
                    ShowActionChoices();
                    return;
                }

                StartDropAction(pc, selectedItem);
            },
            onCancel: ShowActionChoices);
    }

    /// <summary>The PC's drop: the catalog's drop entry through RunPlayerAction (a free action, D8); the runner shows the action panel after it.</summary>
    private void StartDropAction(CharacterController actor, ItemData item)
    {
        ActionContext ctx = ActionContext.For(ActionIds.DropItem, actor, ActorSource.Ui);
        ctx.Item = item;
        RunPlayerAction(ctx);
    }

    /// <summary>
    /// Drop an item from inventory (the inventory context menu). Outside combat it is dropped at once. In combat (batch 13
    /// step 15, Q5 default) only an item in hand can be dropped, a free action (PHB p.141): the item the creature retrieved
    /// goes through the drop entry; a stored item must be retrieved first (a move action that provokes, PHB p.141).
    /// </summary>
    public bool TryDropInventoryItemToGround(CharacterController actor, int inventoryIndex, out string feedback)
    {
        feedback = string.Empty;
        if (actor == null || actor.Stats == null)
        {
            feedback = "No active character.";
            return false;
        }

        Inventory inv = actor.InventoryComp?.CharacterInventory;
        if (inv == null)
        {
            feedback = $"{actor.Stats.CharacterName} has no inventory.";
            return false;
        }

        if (inventoryIndex < 0 || inventoryIndex >= inv.GeneralSlots.Length)
        {
            feedback = "Invalid inventory slot.";
            return false;
        }

        ItemData item = inv.GeneralSlots[inventoryIndex];
        if (item == null)
        {
            feedback = "Inventory slot is empty.";
            return false;
        }

        if (IsCombatEncounterRunning())
        {
            if (!CanChangeEquipmentFromInventoryNow(actor, out feedback))
                return false;
            if (!actor.IsHoldingRetrievedItem(item))
            {
                feedback = $"{item.Name} is stored: only a held item can be dropped in combat (retrieving it first is a move action, PHB p.141).";
                return false;
            }
            StartDropAction(actor, item);
            feedback = string.Empty;
            return true;
        }

        SquareCell cell = GetCharacterCurrentCell(actor);
        if (cell == null)
        {
            feedback = "Current ground square is unavailable.";
            return false;
        }

        inv.RemoveItemAt(inventoryIndex);
        cell.AddGroundItem(item);
        feedback = $"{PartyLog.Who(actor)} drops {item.Name} on the ground{PartyLog.Place(actor, $" at ({cell.Coords.x},{cell.Coords.y})")}.";
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("⬇", $"{feedback}"));
        UpdateAllStatsUI();
        InvalidatePreviewThreats();
        return true;
    }

    /// <summary>
    /// Pick up an item from the actor's current square or any adjacent square.
    /// In combat: move action (or standard->move conversion), and this provokes AoO.
    /// </summary>
    public string GetPickUpItemDisabledReason(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return "No active character";

        Inventory inv = character.InventoryComp?.CharacterInventory;
        if (inv == null)
            return "No inventory";

        if (character.HasCondition(CombatConditionType.Pinned))
            return "Pinned: only grapple escape actions allowed";

        if (!TryGetAvailablePickUpItems(character, out _))
            return "No item on or adjacent";

        if (!(character.Actions.HasMoveAction || character.Actions.CanConvertStandardToMove || character.Actions.HasStandardAction))
            return "No move or standard action available";

        return string.Empty;
    }

    public bool HasGroundItemInPickupRange(CharacterController character)
    {
        return TryGetAvailablePickUpItems(character, out _);
    }

    public void OnPickUpItemButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "picking up items"))
            return;

        string disabledReason = GetPickUpItemDisabledReason(pc);
        if (!string.IsNullOrEmpty(disabledReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot pick up item: {disabledReason}."));
            return;
        }

        if (!TryGetAvailablePickUpItems(pc, out List<PickUpGroundItemOption> options))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "No item to pick up in current or adjacent squares."));
            return;
        }

        if (options.Count == 1 || CombatUI == null)
        {
            StartPickUpAction(pc, options[0].Cell, options[0].Item);
            return;
        }

        List<string> optionLabels = new List<string>(options.Count);
        for (int i = 0; i < options.Count; i++)
        {
            optionLabels.Add(options[i].GetSelectionLabel());
        }

        CombatUI.ShowPickUpItemSelection(
            pc.Stats.CharacterName,
            optionLabels,
            onSelect: selectedIndex =>
            {
                if (selectedIndex < 0 || selectedIndex >= options.Count)
                {
                    ShowActionChoices();
                    return;
                }

                PickUpGroundItemOption selectedOption = options[selectedIndex];
                if (selectedOption.Cell == null || selectedOption.Item == null)
                {
                    CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "That item is no longer available."));
                    ShowActionChoices();
                    return;
                }

                StartPickUpAction(pc, selectedOption.Cell, selectedOption.Item);
            },
            onCancel: ShowActionChoices);
    }

    /// <summary>
    /// The PC's pick-up: the catalog's pick-up entry through RunPlayerAction (a move action that provokes, D8; its
    /// attack-of-opportunity prompt is the UI decider's); the runner shows the action panel after it.
    /// </summary>
    private void StartPickUpAction(CharacterController actor, SquareCell cell, ItemData item)
    {
        ActionContext ctx = ActionContext.For(ActionIds.PickUpItem, actor, ActorSource.Ui);
        ctx.Item = item;
        if (cell != null)
            ctx.Cell = cell.Coords;
        RunPlayerAction(ctx);
    }

    private bool TryGetHeldItemDropOptions(CharacterController actor, out List<DropEquippedHeldItemOption> options)
    {
        options = new List<DropEquippedHeldItemOption>();
        if (actor == null)
            return false;

        Inventory inv = actor.InventoryComp?.CharacterInventory;
        if (inv == null)
            return false;

        // A readied shield is loosed, not dropped (PHB p.143); the item the creature retrieved is held too (D7).
        if (inv.RightHandSlot != null && !EquipmentActionRules.IsReadiedShield(inv.RightHandSlot))
            options.Add(new DropEquippedHeldItemOption(EquipSlot.RightHand, inv.RightHandSlot));

        if (inv.LeftHandSlot != null && !EquipmentActionRules.IsReadiedShield(inv.LeftHandSlot))
            options.Add(new DropEquippedHeldItemOption(EquipSlot.LeftHand, inv.LeftHandSlot));

        if (actor.RetrievedItem != null && actor.IsHoldingRetrievedItem(actor.RetrievedItem))
            options.Add(new DropEquippedHeldItemOption(EquipSlot.None, actor.RetrievedItem));

        return options.Count > 0;
    }

    private bool TryDropEquippedHeldItemToGround(CharacterController actor, EquipSlot preferredSlot, out ItemData droppedItem, out EquipSlot droppedSlot, out string feedback)
    {
        droppedItem = null;
        droppedSlot = EquipSlot.None;
        feedback = string.Empty;

        if (actor == null || actor.Stats == null)
        {
            feedback = "No active character.";
            return false;
        }

        Inventory inv = actor.InventoryComp?.CharacterInventory;
        if (inv == null)
        {
            feedback = $"{actor.Stats.CharacterName} has no inventory.";
            return false;
        }

        if (preferredSlot == EquipSlot.RightHand)
        {
            if (inv.RightHandSlot == null)
            {
                feedback = "RightHand has no held item to drop.";
                return false;
            }

            droppedItem = inv.RightHandSlot;
            inv.RightHandSlot = null;
            droppedSlot = EquipSlot.RightHand;
        }
        else if (preferredSlot == EquipSlot.LeftHand)
        {
            if (inv.LeftHandSlot == null)
            {
                feedback = "LeftHand has no held item to drop.";
                return false;
            }

            droppedItem = inv.LeftHandSlot;
            inv.LeftHandSlot = null;
            droppedSlot = EquipSlot.LeftHand;
        }
        else
        {
            feedback = "Invalid held slot selection.";
            return false;
        }

        SquareCell cell = GetCharacterCurrentCell(actor);
        if (cell == null)
        {
            if (droppedSlot == EquipSlot.RightHand) inv.RightHandSlot = droppedItem;
            else if (droppedSlot == EquipSlot.LeftHand) inv.LeftHandSlot = droppedItem;
            droppedItem = null;
            droppedSlot = EquipSlot.None;
            feedback = "Current ground square is unavailable.";
            return false;
        }

        cell.AddGroundItem(droppedItem);
        inv.RecalculateStats();
        return true;
    }

    /// <summary>
    /// After a throw (<see cref="AttackIntent.IsThrowOf"/>: every weapon with IsThrown and a range increment, javelins and
    /// darts included; PHB p.113) the weapon lands in the target's square. With Quick Draw the thrower draws the next
    /// throwable weapon into the same hand as a free action (PHB p.98; an off-hand throw, the intent's OffHand step, into
    /// the left hand); without it the hand stays empty, so a full attack throws once per weapon in hand (batch 13 step 15,
    /// D8, CHR-021) and the next is drawn through the draw entry.
    /// True when the weapon was dropped. Run by the post-attack hook (OnAttackResolved) for PCs and NPCs alike; the PC
    /// attack paths read their UI fields back from the inventory afterwards.
    /// </summary>
    private bool ResolveThrownWeaponAfterAttack(CharacterController thrower, CharacterController target, ItemData thrownWeapon, AttackIntent intent, AttackAim aim = null)
    {
        if (intent == null || !intent.IsThrowOf(thrownWeapon))
            return false;

        if (thrower == null || thrower.Stats == null)
            return false;

        bool offHand = intent.Hand == AttackStepKind.OffHand;
        // Thrown at a square, it lands there, so that where it lies tells nothing of the foe (batch 17 step 8).
        Vector2Int landingPosition = aim != null ? aim.Square : target != null ? target.GridPosition : thrower.GridPosition;
        if (!TryDropThrownWeaponToGround(thrower, thrownWeapon, landingPosition, offHand ? EquipSlot.LeftHand : EquipSlot.RightHand, out string dropFeedback))
        {
            Debug.LogWarning($"[Attack][Thrown] {dropFeedback}");
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{dropFeedback}"));
            return false;
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"→ {thrownWeapon.Name} lands on ground at ({landingPosition.x},{landingPosition.y})."));

        // Each next thrown weapon is a draw (batch 13 step 15, D8; CHR-021): only Quick Draw draws it as a free action and
        // throws at the full rate of attacks (PHB p.98). Without it the hand stays empty; drawing the next is a move action,
        // or free with a regular move at base attack bonus +1 (PHB p.142), through the draw entry.
        if (!EquipmentActionRules.HasQuickDraw(thrower))
        {
            bool stillHolding = offHand ? thrower.HasThrowableOffHandWeaponEquipped() : thrower.HasThrowableWeaponEquipped();
            if (!stillHolding)
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{PartyLog.Who(thrower)} has no weapon in hand to throw; drawing another takes an action without Quick Draw."));
            return true;
        }

        ItemData nextWeapon;
        string equipFeedback;
        bool drew = offHand
            ? TryEquipNextThrowableOffHandWeapon(thrower, out nextWeapon, out equipFeedback)
            : TryEquipNextThrowableWeapon(thrower, thrownWeapon, out nextWeapon, out equipFeedback);
        Debug.Log($"[Attack][Thrown] {equipFeedback}");
        if (drew)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↻", offHand
                ? $"{PartyLog.Who(thrower)} draws {nextWeapon.Name} into the off hand (free action, Quick Draw)."
                : $"{PartyLog.Who(thrower)} draws {nextWeapon.Name} (free action, Quick Draw)."));
            return true;
        }

        bool stillArmed = offHand ? thrower.HasThrowableOffHandWeaponEquipped() : thrower.HasThrowableWeaponEquipped();
        if (!stillArmed)
        {
            Debug.Log($"[Attack][Thrown] {thrower.Stats.CharacterName} has no throwable {(offHand ? "off-hand " : "")}weapon equipped after the throw.");
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(thrower)} has no more throwable {(offHand ? "off-hand " : "")}weapons equipped."));
        }
        return true;
    }

    private bool TryDropThrownWeaponToGround(CharacterController thrower, ItemData thrownWeapon, Vector2Int targetPosition, EquipSlot preferredSlot, out string feedback)
    {
        feedback = string.Empty;

        if (thrower == null || thrower.Stats == null)
        {
            feedback = "Thrown weapon drop failed: no active thrower.";
            return false;
        }

        if (thrownWeapon == null)
        {
            feedback = $"{thrower.Stats.CharacterName} has no thrown weapon to drop.";
            return false;
        }

        Inventory inv = thrower.InventoryComp?.CharacterInventory;
        if (inv == null)
        {
            feedback = $"Thrown weapon drop failed: {thrower.Stats.CharacterName} has no inventory.";
            return false;
        }

        bool removed = false;
        string removedFrom = string.Empty;
        EquipSlot removedEquipSlot = EquipSlot.None;
        int removedInventorySlot = -1;

        bool preferLeft = preferredSlot == EquipSlot.LeftHand;
        bool preferRight = preferredSlot == EquipSlot.RightHand;

        if (preferLeft && inv.LeftHandSlot == thrownWeapon)
        {
            inv.LeftHandSlot = null;
            removed = true;
            removedFrom = EquipSlot.LeftHand.ToString();
            removedEquipSlot = EquipSlot.LeftHand;
        }
        else if (preferRight && inv.RightHandSlot == thrownWeapon)
        {
            inv.RightHandSlot = null;
            removed = true;
            removedFrom = EquipSlot.RightHand.ToString();
            removedEquipSlot = EquipSlot.RightHand;
        }
        else if (inv.RightHandSlot == thrownWeapon)
        {
            inv.RightHandSlot = null;
            removed = true;
            removedFrom = EquipSlot.RightHand.ToString();
            removedEquipSlot = EquipSlot.RightHand;
        }
        else if (inv.LeftHandSlot == thrownWeapon)
        {
            inv.LeftHandSlot = null;
            removed = true;
            removedFrom = EquipSlot.LeftHand.ToString();
            removedEquipSlot = EquipSlot.LeftHand;
        }
        else if (inv.HandsSlot == thrownWeapon)
        {
            inv.HandsSlot = null;
            removed = true;
            removedFrom = EquipSlot.Hands.ToString();
            removedEquipSlot = EquipSlot.Hands;
        }
        else
        {
            for (int i = 0; i < inv.GeneralSlots.Length; i++)
            {
                if (inv.GeneralSlots[i] != thrownWeapon)
                    continue;

                inv.GeneralSlots[i] = null;
                removed = true;
                removedFrom = $"Inventory slot {i}";
                removedInventorySlot = i;
                break;
            }
        }

        if (!removed)
        {
            feedback = $"Thrown weapon drop failed: {thrownWeapon.Name} is no longer in {thrower.Stats.CharacterName}'s inventory.";
            return false;
        }

        SquareGrid grid = Grid != null ? Grid : SquareGrid.Instance;
        SquareCell targetCell = grid != null ? grid.GetCell(targetPosition) : null;
        if (targetCell == null)
        {
            targetCell = GetCharacterCurrentCell(thrower);
            if (targetCell != null)
                targetPosition = targetCell.Coords;
        }

        if (targetCell == null)
        {
            if (removedEquipSlot == EquipSlot.RightHand)
                inv.RightHandSlot = thrownWeapon;
            else if (removedEquipSlot == EquipSlot.LeftHand)
                inv.LeftHandSlot = thrownWeapon;
            else if (removedEquipSlot == EquipSlot.Hands)
                inv.HandsSlot = thrownWeapon;
            else if (removedInventorySlot >= 0 && removedInventorySlot < inv.GeneralSlots.Length)
                inv.GeneralSlots[removedInventorySlot] = thrownWeapon;

            inv.RecalculateStats();
            feedback = $"Thrown weapon drop failed: no valid ground square for {thrownWeapon.Name}.";
            return false;
        }

        targetCell.AddGroundItem(thrownWeapon);
        inv.RecalculateStats();
        InvalidatePreviewThreats();

        feedback = $"[Attack][Thrown] {PartyLog.Who(thrower)} throws {thrownWeapon.Name}; removed from {removedFrom} and dropped{PartyLog.Place(thrower, $" at ({targetPosition.x},{targetPosition.y})")}.";
        Debug.Log(PartyLog.Plain(feedback));
        return true;
    }

    /// <summary>
    /// Draws the next throwable weapon from <paramref name="character"/>'s pack into a free hand after a throw: one like
    /// <paramref name="thrownWeapon"/> (the same item id) first, else another of its category (a melee throwable after a
    /// melee throwable, a javelin or dart after a ranged one).
    /// </summary>
    private bool TryEquipNextThrowableWeapon(CharacterController character, ItemData thrownWeapon, out ItemData equippedWeapon, out string feedback)
    {
        equippedWeapon = null;
        feedback = string.Empty;

        if (character == null || character.Stats == null)
        {
            feedback = "No active character for throwable auto-equip.";
            return false;
        }

        Inventory inv = character.InventoryComp?.CharacterInventory;
        if (inv == null)
        {
            feedback = $"{character.Stats.CharacterName} has no inventory for throwable auto-equip.";
            return false;
        }

        bool rightAvailable = inv.RightHandSlot == null;
        bool leftAvailable = inv.LeftHandSlot == null;
        if (!rightAvailable && !leftAvailable)
        {
            feedback = $"{character.Stats.CharacterName} has no free hand for auto-equip after throw.";
            return false;
        }

        int pick = -1;
        for (int pass = 0; pass < 2 && pick < 0; pass++)
        {
            for (int i = 0; i < inv.GeneralSlots.Length; i++)
            {
                ItemData candidate = inv.GeneralSlots[i];
                if (!IsThrowableWeapon(candidate))
                    continue;
                bool alike = thrownWeapon == null
                    || (pass == 0 ? candidate.Id == thrownWeapon.Id : candidate.WeaponCat == thrownWeapon.WeaponCat);
                if (!alike)
                    continue;
                if ((rightAvailable && candidate.CanEquipIn(EquipSlot.RightHand)) || (leftAvailable && candidate.CanEquipIn(EquipSlot.LeftHand)))
                {
                    pick = i;
                    break;
                }
            }
        }

        if (pick >= 0)
        {
            int i = pick;
            ItemData candidate = inv.GeneralSlots[i];

            EquipSlot slotToUse = EquipSlot.None;
            if (rightAvailable && candidate.CanEquipIn(EquipSlot.RightHand))
                slotToUse = EquipSlot.RightHand;
            else if (leftAvailable && candidate.CanEquipIn(EquipSlot.LeftHand))
                slotToUse = EquipSlot.LeftHand;

            inv.GeneralSlots[i] = null;
            if (slotToUse == EquipSlot.RightHand)
            {
                inv.RightHandSlot = candidate;
                rightAvailable = false;
            }
            else
            {
                inv.LeftHandSlot = candidate;
                leftAvailable = false;
            }

            inv.RecalculateStats();
            equippedWeapon = candidate;
            feedback = $"[Attack][Thrown] Auto-equipped {candidate.Name} into {slotToUse}.";
            return true;
        }

        feedback = $"[Attack][Thrown] No more throwable weapons available for {character.Stats.CharacterName}.";
        return false;
    }

    private bool TryEquipNextThrowableOffHandWeapon(CharacterController character, out ItemData equippedWeapon, out string feedback)
    {
        equippedWeapon = null;
        feedback = string.Empty;

        if (character == null || character.Stats == null)
        {
            feedback = "No active character for off-hand throwable auto-equip.";
            return false;
        }

        Inventory inv = character.InventoryComp?.CharacterInventory;
        if (inv == null)
        {
            feedback = $"{character.Stats.CharacterName} has no inventory for off-hand throwable auto-equip.";
            return false;
        }

        if (inv.LeftHandSlot != null)
        {
            feedback = $"{character.Stats.CharacterName} has no free off-hand slot for auto-equip after throw.";
            return false;
        }

        for (int i = 0; i < inv.GeneralSlots.Length; i++)
        {
            ItemData candidate = inv.GeneralSlots[i];
            if (!IsThrowableWeapon(candidate, meleeOnly: true) || !candidate.CanEquipIn(EquipSlot.LeftHand))
                continue;

            inv.GeneralSlots[i] = null;
            inv.LeftHandSlot = candidate;
            inv.RecalculateStats();
            equippedWeapon = candidate;
            feedback = $"[Attack][OffHand][Thrown] Auto-equipped {candidate.Name} into {EquipSlot.LeftHand}.";
            return true;
        }

        feedback = $"[Attack][OffHand][Thrown] No more throwable melee weapons available for off-hand on {character.Stats.CharacterName}.";
        return false;
    }

    /// <summary>
    /// A weapon that can be thrown: IsThrown with a range increment (PHB p.113: the thrown weapons, javelins and darts as
    /// well as the melee weapons with a range increment). <paramref name="meleeOnly"/> keeps only the melee weapons that
    /// can be thrown (the off-hand throw's UI flow, which handles only those).
    /// </summary>
    internal static bool IsThrowableWeapon(ItemData item, bool meleeOnly = false)
    {
        return item != null
            && item.IsWeapon
            && item.IsThrown
            && item.RangeIncrement > 0
            && (!meleeOnly || item.WeaponCat == WeaponCategory.Melee);
    }

    private bool TryPickUpGroundItem(CharacterController actor, SquareCell cell, ItemData item, out string feedback)
    {
        feedback = string.Empty;
        if (actor == null || actor.Stats == null)
        {
            feedback = "No active character.";
            return false;
        }

        if (cell == null)
        {
            feedback = "No ground square available.";
            return false;
        }

        if (item == null)
        {
            feedback = "No item selected.";
            return false;
        }

        Inventory inv = actor.InventoryComp?.CharacterInventory;
        if (inv == null)
        {
            feedback = $"{actor.Stats.CharacterName} has no inventory.";
            return false;
        }

        if (!TryResolveGreasedItemPickup(actor, item, out string greasePickupFailure))
        {
            feedback = greasePickupFailure;
            return false;
        }

        if (!cell.RemoveGroundItem(item))
        {
            feedback = $"{item.Name} is no longer on the ground.";
            return false;
        }

        if (!inv.AddItem(item))
        {
            cell.AddGroundItem(item);
            feedback = $"{PartyLog.Who(actor)}'s inventory is full.";
            return false;
        }

        feedback = $"📦 {PartyLog.Who(actor)} picks up {item.Name}{PartyLog.Place(actor, $" from ({cell.Coords.x},{cell.Coords.y})")}.";
        return true;
    }

    private bool TryGetAvailablePickUpItems(CharacterController character, out List<PickUpGroundItemOption> options)
    {
        options = new List<PickUpGroundItemOption>();
        if (character == null)
            return false;

        SquareGrid grid = Grid != null ? Grid : SquareGrid.Instance;
        if (grid == null)
            return false;

        Vector2Int origin = character.GridPosition;

        AddGroundItemsFromCell(grid.GetCell(origin), options);

        for (int y = -1; y <= 1; y++)
        {
            for (int x = -1; x <= 1; x++)
            {
                if (x == 0 && y == 0)
                    continue;

                SquareCell adjacentCell = grid.GetCell(new Vector2Int(origin.x + x, origin.y + y));
                AddGroundItemsFromCell(adjacentCell, options);
            }
        }

        return options.Count > 0;
    }

    private void AddGroundItemsFromCell(SquareCell cell, List<PickUpGroundItemOption> options)
    {
        if (cell == null || options == null || cell.GroundItems == null || cell.GroundItems.Count == 0)
            return;

        for (int i = 0; i < cell.GroundItems.Count; i++)
        {
            ItemData item = cell.GroundItems[i];
            if (item == null)
                continue;

            options.Add(new PickUpGroundItemOption(cell, item));
        }
    }

    private sealed class DropEquippedHeldItemOption
    {
        public readonly EquipSlot HandSlot;
        public readonly ItemData HeldItem;

        public DropEquippedHeldItemOption(EquipSlot handSlot, ItemData heldItem)
        {
            HandSlot = handSlot;
            HeldItem = heldItem;
        }

        public string GetSelectionLabel()
        {
            string itemName = HeldItem != null && !string.IsNullOrEmpty(HeldItem.Name) ? HeldItem.Name : "Unknown Item";
            return HandSlot == EquipSlot.None ? $"{itemName} (in hand)" : $"{itemName} ({HandSlot})";
        }
    }

    private sealed class PickUpGroundItemOption
    {
        public readonly SquareCell Cell;
        public readonly ItemData Item;

        public PickUpGroundItemOption(SquareCell cell, ItemData item)
        {
            Cell = cell;
            Item = item;
        }

        public string GetSelectionLabel()
        {
            string itemName = Item != null && !string.IsNullOrEmpty(Item.Name) ? Item.Name : "Unknown Item";
            string itemDescription = Item != null && !string.IsNullOrEmpty(Item.Description) ? Item.Description : "No description.";

            Vector2Int coords = Cell != null ? Cell.Coords : Vector2Int.zero;
            string locationText = Cell != null
                ? $"Square ({coords.x},{coords.y})"
                : "Square (unknown)";

            return $"{itemName}\n{itemDescription}\n{locationText}";
        }
    }

    private SquareCell GetCharacterCurrentCell(CharacterController character)
    {
        if (character == null)
            return null;

        SquareGrid grid = Grid != null ? Grid : SquareGrid.Instance;
        return grid != null ? grid.GetCell(character.GridPosition) : null;
    }

    /// <summary>
    /// Applies the pack item at <paramref name="inventoryIndex"/> and uses it up (a potion's or scroll's one use, a wand's
    /// charge), or hands a scroll's or wand's spell to the cast pipeline. <paramref name="recipient"/>, when given, is the
    /// creature a potion is administered to (DMG p.229; batch 13 step 14): the potion's effect is its, not the actor's.
    /// </summary>
    private bool ApplyConsumableEffectAndConsume(CharacterController actor, int inventoryIndex, out string resultMessage,
        CharacterController recipient = null)
    {
        _lastConsumableCast = null; // set again when this use hands a scroll or wand to the cast pipeline
        resultMessage = string.Empty;

        if (actor == null || actor.Stats == null)
        {
            resultMessage = "No active character.";
            return false;
        }

        var inv = actor.InventoryComp?.CharacterInventory;
        if (inv == null)
        {
            resultMessage = $"{actor.Stats.CharacterName} has no inventory.";
            return false;
        }

        if (inventoryIndex < 0 || inventoryIndex >= inv.GeneralSlots.Length)
        {
            resultMessage = "Invalid inventory slot.";
            return false;
        }

        ItemData currentItem = inv.GeneralSlots[inventoryIndex];
        if (currentItem == null)
        {
            resultMessage = "That item is no longer in the selected slot.";
            return false;
        }

        // The potion's drinker: the actor, or the creature it is administered to (DMG p.229).
        CharacterController drinker = recipient != null && recipient.Stats != null ? recipient : actor;
        string usesText = drinker == actor
            ? $"{PartyLog.Who(actor)} uses {currentItem.Name}"
            : $"{PartyLog.Who(actor)} administers {currentItem.Name} to {PartyLog.Who(drinker)}";
        int oldHP = drinker.Stats.CurrentHP;
        int oldNonlethal = drinker.Stats.NonlethalDamage;
        int healedAmount = 0;
        int nonlethalHealedAmount = 0;
        string spellSummary = string.Empty;
        string positiveEnergyNote = null;

        // ── Wand (HealHP path): the use checks before the effect (DMG p.245; batch 15 step 13) ──
        // A wand that fails its activation (no class list and a failed Use Magic Device check, or an unusable wand) has no
        // effect: neither the healing nor a cure's positive energy on an undead user lands.
        WandValidator.WandValidationResult healWandValidation = null;
        if (currentItem.IsWand && currentItem.ConsumableEffect != ConsumableEffectType.SpellEffect)
        {
            healWandValidation = WandValidator.Validate(actor, currentItem);
            if (!healWandValidation.CanUse)
            {
                resultMessage = $"🪄 {PartyLog.Who(actor)} cannot use {currentItem.Name}: {healWandValidation.FailureReason}";
                return false;
            }

            if (healWandValidation.NeedsUMDCheck)
            {
                bool umdPassed = WandValidator.PerformUMDCheck(actor, currentItem, out string umdSummary);
                CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("🪄", $"{PartyLog.Who(actor)} attempts UMD on {currentItem.Name}: {umdSummary}"));
                if (!umdPassed)
                {
                    resultMessage = $"🪄 {umdSummary}";
                    return false;
                }
            }
            NoticeRules.FoughtOrSpoke(actor); // the wand's word is heard (DMG p.213, p.295)
        }

        switch (currentItem.ConsumableEffect)
        {
            case ConsumableEffectType.HealHP:
            {
                int healingRoll = RollHealingFromConsumable(currentItem);
                // A cure item's positive energy heals a living drinker, harms an undead one and does nothing to a construct
                // (PHB p.215; R11, batch 15 step 13). Only an item of a positive-energy spell, or a healing item with no
                // spell (the Potion of Greater Healing); a HealHP wand of a Healing spell that is not positive energy
                // (WandFactory marks every Healing spell HealHP, ITM-445) heals as before.
                if (IsPositiveEnergyHealingItem(currentItem))
                {
                    int itemSpellLevel = currentItem.IsWand ? currentItem.WandSpellLevel : currentItem.PotionSpellLevel;
                    healedAmount = ApplyPositiveEnergyToDrinker(drinker, healingRoll, itemSpellLevel, currentItem.Name, out nonlethalHealedAmount, out positiveEnergyNote);
                }
                else
                {
                    healedAmount = drinker.Stats.HealDamage(healingRoll, out nonlethalHealedAmount);
                }
                break;
            }
            case ConsumableEffectType.SpellEffect:
            {
                // ── Scroll validation (D&D 3.5e DMG) ──
                if (currentItem.IsScroll)
                {
                    if (!TryUseScroll(actor, currentItem, inventoryIndex, out resultMessage))
                        return false;
                    // TryUseScroll handles item removal and message on success
                    return true;
                }

                // ── Wand validation (D&D 3.5e DMG) ──
                if (currentItem.IsWand)
                {
                    if (!TryUseWand(actor, currentItem, inventoryIndex, out resultMessage))
                        return false;
                    // TryUseWand handles charge consumption and message on success
                    return true;
                }

                // ── Staff validation (D&D 3.5e DMG p.243) ──
                if (currentItem.IsStaff)
                {
                    if (!TryUseStaff(actor, currentItem, out resultMessage))
                        return false;
                    // TryUseStaff opens spell selection panel; casting handled via callback
                    return true;
                }

                // ── Ring activation (D&D 3.5e DMG pp. 229–233 — Sprint 2) ──
                if (currentItem.IsRing && currentItem.HasActiveRingAbility)
                {
                    if (!RingActivationManager.TryActivateRing(actor, currentItem, out resultMessage))
                        return false;
                    // Ring activation handled by RingActivationManager
                    return true;
                }

                // ── Wondrous item activation (D&D 3.5e DMG pp. 248–271) ──
                if (currentItem.IsWondrous && currentItem.HasActiveWondrousAbility)
                {
                    if (!WondrousItemActivation.TryActivate(actor, currentItem, out resultMessage))
                        return false;
                    CombatUI?.ShowCombatLog(resultMessage);
                    return true;
                }

                // ── Potion: no class/ability restrictions (D&D 3.5e DMG) ──
                // Potions can be used by anyone — skip scroll-style validation
                // Just apply the spell effect directly

                if (!TryApplySpellConsumableEffect(actor, currentItem, out spellSummary, drinker))
                {
                    resultMessage = spellSummary;
                    return false;
                }
                break;
            }
            case ConsumableEffectType.None:
            default:
            {
                // Legacy fallback for older consumables defined with flat HealAmount only: a healing item, positive
                // energy as the HealHP ones (R11, batch 15 step 13, SPL-128).
                if (currentItem.HealAmount > 0)
                {
                    int itemSpellLevel = currentItem.IsWand ? currentItem.WandSpellLevel : currentItem.PotionSpellLevel;
                    if (IsPositiveEnergyHealingItem(currentItem))
                        healedAmount = ApplyPositiveEnergyToDrinker(drinker, currentItem.HealAmount, itemSpellLevel, currentItem.Name, out nonlethalHealedAmount, out positiveEnergyNote);
                    else
                        healedAmount = drinker.Stats.HealDamage(currentItem.HealAmount, out nonlethalHealedAmount);
                }
                else
                {
                    resultMessage = $"{currentItem.Name} has no implemented consumable effect yet.";
                    return false;
                }
                break;
            }
        }

        // ── Wand (HealHP path): consume charge instead of removing item (checked before the effect, above) ──
        if (currentItem.IsWand)
        {
            var wandValidation = healWandValidation ?? WandValidator.Validate(actor, currentItem);

            // Log Magic domain usage for healing wands
            if (wandValidation.UsedMagicDomain)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("🪄", $"{PartyLog.Who(actor)} uses Magic domain power to activate arcane wand as a wizard of level {wandValidation.EffectiveWizardLevel}."));
            }

            if (currentItem.Wand != null) currentItem.Wand.ConsumeCharge();
            currentItem.CurrentCharges--;
            string chargeInfo = $" ({currentItem.CurrentCharges}/{currentItem.MaxCharges} charges)";
            string depletedNote = currentItem.CurrentCharges <= 0 ? " ⚠ WAND DEPLETED — now a useless stick!" : "";

            int newCurrentHP = drinker.Stats.CurrentHP;
            int newNonlethal = drinker.Stats.NonlethalDamage;
            int nonlethalHealed = Mathf.Max(nonlethalHealedAmount, Mathf.Max(0, oldNonlethal - newNonlethal));
            if (positiveEnergyNote != null)
            {
                resultMessage = $"🪄 {usesText}: {positiveEnergyNote}{PartyLog.Hp(drinker, $" ({oldHP} → {newCurrentHP})")}.{chargeInfo}{depletedNote}";
                if (IsCombatEncounterRunning()) // out of combat there is no fight to end
                    EvaluateCombatEnd("UseItem.PositiveEnergyOnUndead");
                return true;
            }
            resultMessage = $"🪄 {PartyLog.Who(actor)} uses {currentItem.Name}, healing{PartyLog.Hp(drinker, $" {healedAmount}")} HP{PartyLog.Hp(drinker, $" ({oldHP} → {newCurrentHP}) and removing {nonlethalHealed} nonlethal ({oldNonlethal} → {newNonlethal})")}.{chargeInfo}{depletedNote}";
            return true;
        }

        // Handle stacking: decrement stack count instead of removing if stackable with count > 1
        ConsumeOneFromStack(inv, inventoryIndex, currentItem);

        string stackInfo = "";
        if (currentItem.IsStackable && currentItem.StackCount > 0)
            stackInfo = $" ({currentItem.StackCount} remaining)";

        if (currentItem.ConsumableEffect == ConsumableEffectType.SpellEffect)
        {
            string potionLabel = currentItem.IsPotion ? "🧪" : "🧪";
            resultMessage = $"{potionLabel} {usesText}. {spellSummary} Item consumed.{stackInfo}";
            return true;
        }

        int newCurrentHP2 = drinker.Stats.CurrentHP;
        int newNonlethal2 = drinker.Stats.NonlethalDamage;
        int nonlethalHealed2 = Mathf.Max(nonlethalHealedAmount, Mathf.Max(0, oldNonlethal - newNonlethal2));
        if (positiveEnergyNote != null)
        {
            resultMessage = $"🧪 {usesText}: {positiveEnergyNote}{PartyLog.Hp(drinker, $" ({oldHP} → {newCurrentHP2})")}. Item consumed.{stackInfo}";
            if (IsCombatEncounterRunning()) // out of combat there is no fight to end
                EvaluateCombatEnd("UseItem.PositiveEnergyOnUndead");
            return true;
        }
        resultMessage = $"🧪 {usesText}, healing{PartyLog.Hp(drinker, $" {healedAmount}")} HP{PartyLog.Hp(drinker, $" ({oldHP} → {newCurrentHP2}) and removing {nonlethalHealed2} nonlethal ({oldNonlethal} → {newNonlethal2})")}. Item consumed.{stackInfo}";
        return true;
    }

    /// <summary>
    /// Consumes one item from a stack. If the stack has more than 1, decrements StackCount.
    /// If only 1 remains (or item is not stackable), removes the item from the slot entirely.
    /// </summary>
    private void ConsumeOneFromStack(Inventory inv, int inventoryIndex, ItemData item)
    {
        if (item == null || inv == null) return;

        if (item.IsStackable && item.StackCount > 1)
        {
            item.StackCount--;
            // Item remains in the slot with reduced count
        }
        else
        {
            inv.RemoveItemAt(inventoryIndex);
        }
    }

    /// <summary>
    /// Applies a potion's (or a self-target scroll's or wand's) spell to <paramref name="actor"/>, or to
    /// <paramref name="recipient"/> when a potion is administered (DMG p.229): the drinker is the effect's target.
    /// </summary>
    private bool TryApplySpellConsumableEffect(CharacterController actor, ItemData item, out string summary,
        CharacterController recipient = null)
    {
        if (recipient != null && recipient.Stats != null)
            actor = recipient;
        summary = string.Empty;
        if (actor == null || actor.Stats == null)
        {
            summary = "No active character.";
            return false;
        }

        if (item == null || string.IsNullOrWhiteSpace(item.ConsumableSpellName))
        {
            summary = "Consumable has no linked spell definition.";
            return false;
        }

        SpellDatabase.Init();

        // Use unified ScrollData/WandData when available, fall back to legacy lookup
        SpellData baseSpell = null;
        if (item.IsScroll && item.Scroll != null)
            baseSpell = item.Scroll.GetSpell();
        else if (item.IsWand && item.Wand != null)
            baseSpell = item.Wand.GetSpell();

        if (baseSpell == null)
            baseSpell = SpellDatabase.GetSpell(item.ConsumableSpellName)
                        ?? SpellDatabase.GetSpellByName(item.ConsumableSpellName);

        if (baseSpell == null)
        {
            string spellRef = item.Scroll?.SpellId ?? item.Wand?.SpellId ?? item.ConsumableSpellName;
            summary = $"Spell not found for consumable: {spellRef}.";
            return false;
        }

        int casterLevel = GetConsumableCasterLevel(item);
        SpellData consumableSpell = BuildConsumableSpellVariant(baseSpell, item, casterLevel);

        // Use stored DC from scroll (unified ScrollData or legacy metamagic fields); a scroll without one uses the
        // magic-item DC (DMG p.214; SpellSaveDCRules.ForMagicItem, ITM-008), never the reader's own DC.
        int scrollDC = item.Scroll?.SaveDC ?? (item.HasScrollMetamagic ? item.ScrollSavedDC : 0);
        if (item.IsScroll && scrollDC <= 0)
            scrollDC = SpellSaveDCRules.ForMagicItem(item.ScrollSpellLevel > 0 ? item.ScrollSpellLevel : baseSpell.SpellLevel);
        if (item.IsScroll && scrollDC > 0)
        {
            consumableSpell.SaveDC = scrollDC;
            Debug.Log($"[Scroll] Using stored DC {scrollDC} for {consumableSpell.Name}");
        }

        // Use stored DC from wand (unified WandData or calculated from spell level)
        if (item.IsWand)
        {
            int wandDC = item.Wand?.SaveDC ?? WandFactory.CalculateWandSaveDC(item.WandSpellLevel);
            if (wandDC > 0)
            {
                consumableSpell.SaveDC = wandDC;
                Debug.Log($"[Wand] Using stored DC {wandDC} for {consumableSpell.Name}");
            }
        }

        if (consumableSpell.EffectType == SpellEffectType.Healing)
        {
            int oldHP = actor.Stats.CurrentHP;
            int oldNonlethal = actor.Stats.NonlethalDamage;
            int healingRoll = RollHealingFromSpell(consumableSpell);
            // A cure's positive energy harms an undead drinker (PHB p.215; R11, batch 15 step 13); any other Healing spell's
            // item heals as before.
            if (consumableSpell.Energy == SpellEnergy.Positive && SpellDiceRules.PositiveEnergyOutcome(actor.Stats) != SpellEnergyOutcome.Normal)
            {
                ApplyPositiveEnergyToDrinker(actor, healingRoll, consumableSpell.SpellLevel, item.Name, out _, out string note);
                summary = $"{note}{PartyLog.Hp(actor, $" ({oldHP} → {actor.Stats.CurrentHP})")} at caster level {casterLevel}.";
                if (IsCombatEncounterRunning()) // out of combat there is no fight to end
                    EvaluateCombatEnd("UseItem.PositiveEnergyOnUndead");
                return true;
            }
            int nonlethalHealed;
            int hpHealed = actor.Stats.HealDamage(healingRoll, out nonlethalHealed);
            int newHP = actor.Stats.CurrentHP;
            summary = $"{consumableSpell.Name} heals{PartyLog.Hp(actor, $" {hpHealed}")} HP{PartyLog.Hp(actor, $" ({oldHP} → {newHP}) and removes {nonlethalHealed} nonlethal ({oldNonlethal} → {actor.Stats.NonlethalDamage})")} at caster level {casterLevel}.";
            return true;
        }

        // Special handling: Mirror Image needs its image count (MirrorImageRules), not just a generic buff
        if (string.Equals(consumableSpell.SpellId, SpellNames.MIRROR_IMAGE, System.StringComparison.Ordinal))
        {
            var mirrorResult = new SpellResult
            {
                Success = true,
                Spell = consumableSpell,
                CasterName = actor.Stats?.CharacterName ?? "Unknown",
                TargetName = actor.Stats?.CharacterName ?? "Unknown"
            };
            // The scroll's or wand's own caster level sets the image count and the duration (DMG p.238, p.245).
            bool handled = ApplyMirrorImageSpell(actor, actor, consumableSpell, mirrorResult, casterLevel);
            if (handled)
            {
                summary = $"Mirror Image applied via {item?.Name ?? "consumable"}.";
                return true;
            }
        }

        if (consumableSpell.EffectType == SpellEffectType.Buff || consumableSpell.EffectType == SpellEffectType.Debuff ||
            consumableSpell.EffectType == SpellEffectType.Illusion || consumableSpell.EffectType == SpellEffectType.Control)
        {
            var statusMgr = actor.StatusEffectManager;
            if (statusMgr == null)
            {
                statusMgr = actor.gameObject.AddComponent<StatusEffectManager>();
                statusMgr.Init(actor.Stats);
            }

            var effect = statusMgr.AddEffect(consumableSpell, item.Name, casterLevel);
            if (effect == null)
            {
                summary = $"{consumableSpell.Name} could not be applied (stacking or stronger existing effect).";
                return false;
            }

            summary = $"{consumableSpell.Name} applied [{effect.GetDurationDisplayString()}].";
            return true;
        }

        summary = $"{consumableSpell.Name} is not supported for consumable use yet.";
        return false;
    }

    // ==================== CASTING CHECKS FOR ITEM USES OUTSIDE THE CAST CORE ====================

    /// <summary>
    /// The Silence refusal of a scroll or wand use (PHB p.279; CastComponentRules.SilenceBlocks, as the cast core's
    /// Legality stage applies it), made before the item's own activation checks (Use Magic Device, the scroll's caster
    /// level check and its mishap), so a silenced user spends and risks nothing on a use that cannot be attempted
    /// (batch 11 step 13, SPL-092). Null when the use may go on; else the refusal message, also logged.
    /// </summary>
    private string ItemUseSilenceRefusal(CharacterController actor, ItemData item, SpellData spell, CastSourceKind kind, bool log = true)
    {
        if (actor == null || actor.Stats == null || item == null || spell == null || !actor.Stats.SilenceActive)
            return null;

        MetamagicData metamagic;
        if (kind == CastSourceKind.Scroll)
            BuildScrollPipelineSpell(item, spell, out metamagic, out _);
        else
            BuildWandPipelineSpell(item, spell, out metamagic, out _);

        if (!CastComponentRules.SilenceBlocks(actor, spell, metamagic, new CastSource { Kind = kind, Item = item }))
            return null;

        string message = kind == CastSourceKind.Wand
            ? $"{actor.Stats.CharacterName} cannot use {item.Name} inside a Silence: its command word cannot be spoken (DMG p.213, PHB p.279)."
            : $"{actor.Stats.CharacterName} cannot read {item.Name} inside a Silence: {spell.Name} has a verbal component (PHB p.279; DMG p.238).";
        if (log)
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("🔇", PartyLog.Naming(actor, message)));
        return message;
    }

    /// <summary>
    /// The cast core's Distraction and Failure checks for a scroll or wand use that resolves outside the core
    /// (TryApplySpellConsumableEffect: a spell with no target to pick, or any use outside an encounter), the same rules in
    /// the same order (batch 11 step 13): the entangled and grappled or pinned Concentration checks for a scroll (DMG
    /// p.238; not a wand, CastComponentRules.CastingDistractionApplies), arcane spell failure
    /// (CastComponentRules.ArcaneFailureApplies), the blinking user's 20% (BlinkCastRules.TryCasterFailure)
    /// and the deafened 20% (CastComponentRules.TryDeafenedFailure). True when the spell goes on; false when it is lost,
    /// with <paramref name="lostReason"/> saying why, and the caller spends the scroll or the charge. Silence is refused
    /// earlier (<see cref="ItemUseSilenceRefusal"/>).
    /// </summary>
    private bool ResolveDirectItemCastChecks(CharacterController actor, ItemData item, SpellData baseSpell, CastSourceKind kind, int inventoryIndex,
        out string lostReason)
    {
        lostReason = null;
        if (actor == null || actor.Stats == null || item == null || baseSpell == null)
            return true;

        MetamagicData metamagic;
        SpellData spell = kind == CastSourceKind.Scroll
            ? BuildScrollPipelineSpell(item, baseSpell, out metamagic, out _)
            : BuildWandPipelineSpell(item, baseSpell, out metamagic, out _);
        var source = new CastSource { Kind = kind, Item = item, ItemIndex = inventoryIndex };
        string name = actor.Stats.CharacterName;
        if (CastComponentRules.IsSpoken(spell, metamagic, source))
            NoticeRules.FoughtOrSpoke(actor); // heard, as in the cast core

        // Reading a scroll is casting its spell (DMG p.213), so it first ends the reader's concentration, with no roll,
        // before any check can lose the spell (decision D1, PHB p.176), as the cast core's ConcentrationOnCast step does;
        // a wand use does not (delegated RAW reading 2026-10-14, ConcentrationRules.CastEndsConcentration).
        if (kind == CastSourceKind.Scroll)
        {
            HandleConcentrationOnCasting(actor, spell, source);
            // ... and dissipates a touch charge the reader holds (PHB p.141, p.176), as the cast core's step does.
            DissipateHeldChargeForCasting(actor, spell, source);
        }

        if (CastComponentRules.CastingDistractionApplies(source))
        {
            if (!RollEntangledCastingConcentration(actor, spell, metamagic, out int entangledDc))
            {
                lostReason = $"{name} fails the DC {entangledDc} Concentration check while entangled (PHB p.308).";
                return false;
            }
            if (!RollGrappledOrPinnedCastingConcentration(actor, spell, out int grappleDc, out string conditionLabel))
            {
                lostReason = $"{name} fails the DC {grappleDc} Concentration check while {conditionLabel} (PHB p.156).";
                return false;
            }
        }

        if (TryRollArcaneSpellFailure(actor, spell, metamagic, source, out int asfRoll, out int asfChance))
        {
            LogArcaneSpellFailure(actor, spell, asfRoll, asfChance);
            lostReason = $"arcane spell failure (rolled {asfRoll} ≤ {asfChance}%, DMG p.238).";
            return false;
        }

        if (BlinkCastRules.TryCasterFailure(actor, spell.Name, out int blinkRoll))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"{PartyLog.Who(actor, name)}'s {spell.Name} fizzles! (Blink spell failure: rolled {blinkRoll} ≤ 20%)"));
            lostReason = $"Blink spell failure (rolled {blinkRoll} ≤ 20%, PHB p.206).";
            return false;
        }
        if (blinkRoll > 0)
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"Blink spell check: {PartyLog.Who(actor, name)} rolled {blinkRoll} > 20% (spell proceeds)."));

        if (CastComponentRules.TryDeafenedFailure(actor, spell, metamagic, source, out int deafRoll, out int deafChance))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("🔇", $"{PartyLog.Who(actor, name)}'s {spell.Name} fails: deafened, the verbal component goes wrong (rolled {deafRoll} ≤ {deafChance}%, PHB p.307). The spell is lost."));
            lostReason = $"deafened (rolled {deafRoll} ≤ {deafChance}%, PHB p.307).";
            return false;
        }
        if (deafRoll > 0)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("🔇", $"Deafened spell check: {PartyLog.Who(actor, name)} rolled {deafRoll} > {deafChance}% (spell proceeds)."));

        return true;
    }

    // ==================== SCROLL USAGE (D&D 3.5e DMG) ====================

    /// <summary>The spell a scroll holds: its ScrollData's, else the legacy consumable spell name.</summary>
    internal static SpellData ResolveScrollSpell(ItemData scrollItem)
    {
        if (scrollItem == null)
            return null;
        SpellDatabase.Init();
        return scrollItem.Scroll?.GetSpell()
               ?? SpellDatabase.GetSpell(scrollItem.ConsumableSpellName)
               ?? SpellDatabase.GetSpellByName(scrollItem.ConsumableSpellName);
    }

    /// <summary>The spell a wand holds: its WandData's, else the legacy wand spell id or consumable spell name.</summary>
    internal static SpellData ResolveWandSpell(ItemData wandItem)
    {
        if (wandItem == null)
            return null;
        SpellDatabase.Init();
        return wandItem.Wand?.GetSpell()
               ?? SpellDatabase.GetSpell(wandItem.WandSpellId)
               ?? SpellDatabase.GetSpell(wandItem.ConsumableSpellName)
               ?? SpellDatabase.GetSpellByName(wandItem.ConsumableSpellName);
    }

    /// <summary>
    /// Attempts to use a spell scroll, applying full D&D 3.5e validation:
    /// 1. Check if spell is on character's class list (or UMD)
    /// 2. Check requisite ability score
    /// 3. Perform caster level check if character CL < scroll CL
    /// 4. Handle scroll mishap on failed CL check + failed Wis check
    /// 5. Apply spell effect on success
    /// 6. Consume scroll
    /// </summary>
    private bool TryUseScroll(CharacterController actor, ItemData scrollItem, int inventoryIndex, out string resultMessage)
    {
        resultMessage = string.Empty;
        if (actor == null || actor.Stats == null || scrollItem == null || !scrollItem.IsScroll)
        {
            resultMessage = "Invalid scroll or character.";
            return false;
        }

        string charName = actor.Stats.CharacterName;
        var inv = actor.InventoryComp?.CharacterInventory;

        // Silence first (PHB p.279; SPL-092): no Use Magic Device, caster level check or mishap for a use that cannot be
        // attempted.
        string silenced = ItemUseSilenceRefusal(actor, scrollItem, ResolveScrollSpell(scrollItem), CastSourceKind.Scroll);
        if (silenced != null)
        {
            resultMessage = $"📜 {silenced}";
            return false;
        }

        // Step 1: Validate eligibility
        var validation = ScrollValidator.Validate(actor, scrollItem);

        if (!validation.CanUse)
        {
            resultMessage = $"📜 {charName} cannot use {scrollItem.Name}: {validation.FailureReason}";
            return false;
        }

        // Step 2: Handle UMD path
        if (validation.UsedUMD)
        {
            bool umdPassed = ScrollValidator.PerformUMDCheck(actor, scrollItem, out string umdSummary);
            _itemActivationRolled = true; // the check is part of the activation (PHB p.86): its action is spent
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("📜", $"{PartyLog.Who(actor, charName)} attempts Use Magic Device on {scrollItem.Name}: {umdSummary}"));

            if (!umdPassed)
            {
                resultMessage = $"📜 {umdSummary}";
                return false; // UMD failed — scroll is preserved, no effect
            }
            // UMD passed — proceed to apply effect (no CL check needed for UMD)
        }
        else
        {
            // Log Magic domain usage
            if (validation.UsedMagicDomain)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("📜", $"{PartyLog.Who(actor, charName)} uses Magic domain power to activate arcane scroll as a wizard of level {validation.CharacterCasterLevel}."));
            }

            // Step 3: Caster level check if needed
            if (validation.NeedsCasterLevelCheck)
            {
                var clCheck = ScrollValidator.PerformCasterLevelCheck(actor, scrollItem, validation.CharacterCasterLevel);
                _itemActivationRolled = true; // the reading was attempted (DMG p.238): its action is spent
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("📜", $"{PartyLog.Who(actor, charName)} attempts caster level check: {clCheck.Summary}"));

                if (!clCheck.Success)
                {
                    if (clCheck.Mishap)
                    {
                        // Scroll mishap: a surge of magical energy (DMG p.238); untyped magic damage through the
                        // mitigation pipeline, then concentration and death (SPL-004).
                        DamageResolutionResult mishapDealt = DealDamage(actor, clCheck.MishapDamage, DamagePackets.Spell(scrollItem.Name + " mishap", DamageType.Untyped));
                        if (inv != null) ConsumeOneFromStack(inv, inventoryIndex, scrollItem);
                        UpdateAllStatsUI();
                        resultMessage = $"📜 SCROLL MISHAP! {charName} takes {mishapDealt.FinalDamage} damage from uncontrolled magical energy{DescribeMitigation(mishapDealt)}! Scroll destroyed.";
                        return true; // Return true so the calling code doesn't show a second error
                    }
                    else
                    {
                        // CL check failed but no mishap — scroll preserved
                        resultMessage = $"📜 {charName} fails to activate {scrollItem.Name}. {clCheck.Summary}";
                        return false;
                    }
                }
                // CL check passed — proceed to apply effect
            }
        }

        // Step 4: Determine if the spell needs targeting (damage, AoE, etc.) or is self-target
        SpellData scrollSpell = ResolveScrollSpell(scrollItem);
        bool needsTargeting = ItemSpellNeedsTargeting(scrollSpell);

        if (needsTargeting && IsCombatEncounterRunning() && _itemCastForAI)
            return RunItemCastForAI(actor, scrollItem, inventoryIndex, scrollSpell, CastSourceKind.Scroll, out resultMessage);

        if (needsTargeting && IsCombatEncounterRunning())
        {
            // Reading a scroll is casting its spell (DMG p.213), so it ends the reader's concentration (decision D1): the
            // player is told before the targeting; the cast core ends it once the cast goes ahead. (The direct path below
            // ends it at once, ResolveDirectItemCastChecks, and logs that.)
            if (actor.IsControllable)
            {
                string concentrationWarning = ConcentrationRules.CastWarning(actor, scrollSpell, new CastSource { Kind = CastSourceKind.Scroll });
                if (concentrationWarning != null)
                    CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", concentrationWarning));
                string heldChargeWarning = ConcentrationRules.HeldChargeCastWarning(actor, scrollSpell, new CastSource { Kind = CastSourceKind.Scroll });
                if (heldChargeWarning != null)
                    CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", heldChargeWarning));
            }

            // Route through the full spell targeting pipeline
            if (!InitiateScrollCastThroughPipeline(actor, scrollItem, inventoryIndex, scrollSpell))
            {
                resultMessage = $"📜 {charName} reads {scrollItem.Name} but cannot initiate the spell.";
                return false;
            }

            // The spell will be resolved asynchronously through the targeting pipeline.
            // Scroll consumption happens in PerformSpellCast/CleanupScrollCast.
            string castClInfo;
            if (validation.UsedUMD)
                castClInfo = "via UMD";
            else if (validation.UsedMagicDomain)
                castClInfo = $"via Magic domain (CL {validation.CharacterCasterLevel})";
            else
                castClInfo = $"as {validation.MatchedClassName} (CL {scrollItem.ConsumableMinimumCasterLevel})";

            resultMessage = $"📜 {charName} reads {scrollItem.Name} {castClInfo} — select a target.";
            return true;
        }

        // Self-target spells: apply immediately, after the casting checks the cast core makes (batch 11 step 13): a
        // spell lost to them spends the scroll (DMG p.238).
        if (!ResolveDirectItemCastChecks(actor, scrollItem, scrollSpell, CastSourceKind.Scroll, inventoryIndex, out string lostReason))
        {
            if (inv != null) ConsumeOneFromStack(inv, inventoryIndex, scrollItem);
            UpdateAllStatsUI();
            resultMessage = $"📜 {charName} reads {scrollItem.Name}, but the spell is lost: {lostReason} Scroll consumed.";
            return true; // the scroll is spent, as after a mishap
        }

        string spellSummary;
        if (!TryApplySpellConsumableEffect(actor, scrollItem, out spellSummary))
        {
            resultMessage = $"📜 {charName} reads {scrollItem.Name} but the spell fails: {spellSummary}";
            return false;
        }

        // Step 5: Consume the scroll (decrement stack or remove)
        if (inv != null) ConsumeOneFromStack(inv, inventoryIndex, scrollItem);

        string scrollStackInfo = "";
        if (scrollItem.IsStackable && scrollItem.StackCount > 0)
            scrollStackInfo = $" ({scrollItem.StackCount} remaining)";

        string clInfo;
        if (validation.UsedUMD)
            clInfo = "via UMD";
        else if (validation.UsedMagicDomain)
            clInfo = $"via Magic domain (effective Wizard CL {validation.CharacterCasterLevel})";
        else
            clInfo = $"as {validation.MatchedClassName} (CL {scrollItem.ConsumableMinimumCasterLevel})";

        resultMessage = $"📜 {charName} reads {scrollItem.Name} {clInfo}. {spellSummary} Scroll consumed.{scrollStackInfo}";
        return true;
    }

    // ==================== SCROLL TARGETING PIPELINE ====================

    /// <summary>
    /// Routes a scroll's spell through the full spell targeting pipeline.
    /// Sets up pending spell state and kicks off BeginPendingSpellTargeting,
    /// similar to OnSpellSelectedWithMetamagic / TestCastSpellFromPanel.
    /// The scroll is consumed after the spell resolves (in PerformSpellCast).
    /// </summary>
    private bool InitiateScrollCastThroughPipeline(CharacterController actor, ItemData scrollItem, int inventoryIndex, SpellData baseSpell)
    {
        if (actor == null || scrollItem == null || baseSpell == null) return false;

        string charName = actor.Stats != null ? actor.Stats.CharacterName : "Unknown";

        SpellData spellClone = BuildScrollPipelineSpell(scrollItem, baseSpell, out MetamagicData scrollMetamagic, out int scrollCasterLevel);

        // The scroll's own cast (batch 11 step 4): its clone of the spell, and a Scroll source carrying the scroll, its pack
        // slot, caster level and DC, spent after the spell resolves (ConsumeScrollAfterCast). Opening it ends any Ui cast
        // the UI left open, as the old reset list here overwrote its fields.
        _lastConsumableCast = BeginCast(SpellCastRequest.ForUiPrebuilt(actor, spellClone, scrollMetamagic ?? new MetamagicData(), new CastSource
        {
            Kind = CastSourceKind.Scroll,
            Item = scrollItem,
            ItemIndex = inventoryIndex,
            ItemCasterLevel = scrollCasterLevel,
            SaveDCOverride = spellClone.SaveDC > 0 ? spellClone.SaveDC : (int?)null
        }));

        string metamagicInfo = scrollItem.HasScrollMetamagic ? $" (metamagic: {scrollItem.ScrollMetamagicFeats.Count} feat(s))" : "";
        Debug.Log($"[ScrollCast] {charName} initiating scroll cast: {spellClone.Name}{metamagicInfo} CL {scrollCasterLevel}");
        CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("📜", $"{PartyLog.Who(actor, charName)} reads {scrollItem.Name} — select a target for {spellClone.Name}."));

        // Kick off the targeting pipeline
        BeginPendingSpellTargeting(actor);
        return true;
    }

    /// <summary>
    /// The spell a scroll casts through the targeting pipeline: a clone with the dice at the scroll's caster level
    /// (DMG p.237; SpellDiceRules.BakeForCasterLevel, SPL-005), the scroll's metamagic and its save DC. The cast's other
    /// caster-level reads take the scroll's caster level from its source (CasterLevelRules, batch 11 step 14), except the
    /// services that still read CharacterStats.GetCasterLevel without the cast (SPL-016).
    /// </summary>
    internal static SpellData BuildScrollPipelineSpell(ItemData scrollItem, SpellData baseSpell, out MetamagicData scrollMetamagic, out int scrollCasterLevel)
    {
        scrollMetamagic = null;
        scrollCasterLevel = GetConsumableCasterLevel(scrollItem);
        if (scrollItem == null || baseSpell == null)
            return baseSpell != null ? baseSpell.Clone() : null;

        // Clone the spell so modifications don't affect the database, then fix its dice at the scroll's caster level
        SpellData spellClone = baseSpell.Clone();
        SpellDiceRules.BakeForCasterLevel(spellClone, scrollCasterLevel);

        // Use unified ScrollData when available, fall back to legacy fields
        ScrollData sd = scrollItem.Scroll;

        // Build metamagic data from scroll's stored metamagic feats
        var mmFeats = sd?.MetamagicFeats ?? (scrollItem.HasScrollMetamagic ? scrollItem.ScrollMetamagicFeats : null);
        int effLevel = sd?.EffectiveSpellLevel ?? scrollItem.ScrollEffectiveSpellLevel;
        if (mmFeats != null && mmFeats.Count > 0)
        {
            scrollMetamagic = new MetamagicData();
            foreach (var feat in mmFeats)
            {
                scrollMetamagic.Toggle(feat);
                // Use the stored HeightenToLevel (not full effective level, which includes other metamagic)
                if (feat == MetamagicFeatId.HeightenSpell)
                {
                    int htl = sd?.HeightenToLevel ?? -1;
                    if (htl > spellClone.SpellLevel)
                        scrollMetamagic.HeightenToLevel = htl;
                    else if (effLevel > spellClone.SpellLevel)
                        scrollMetamagic.HeightenToLevel = effLevel; // Legacy fallback
                }
            }
            // Apply pre-cast metamagic modifications (Extend, Enlarge, Widen, etc.)
            SpellCaster.ApplyMetamagicToSpellData(spellClone, scrollMetamagic);
        }

        // Override the spell's save DC with the scroll's stored DC; without one, the magic-item DC of the scroll's
        // spell level (DMG p.214; SpellSaveDCRules.ForMagicItem, ITM-008), never the reader's own DC.
        // D&D 3.5e: Only Heighten metamagic increases DC; other metamagic does NOT.
        int scrollSaveDC = sd?.SaveDC ?? scrollItem.ScrollSavedDC;
        if (scrollSaveDC > 0)
            spellClone.SaveDC = scrollSaveDC;
        else
        {
            int dcLevel = scrollItem.ScrollSpellLevel > 0 ? scrollItem.ScrollSpellLevel : spellClone.SpellLevel;
            if (scrollMetamagic != null && scrollMetamagic.HeightenToLevel > dcLevel)
                dcLevel = scrollMetamagic.HeightenToLevel;
            spellClone.SaveDC = SpellSaveDCRules.ForMagicItem(dcLevel);
        }

        return spellClone;
    }

    /// <summary>
    /// Consumes the scroll after a successful spell cast through the targeting pipeline: the cast's scroll (its source),
    /// spent by its caster (the request's Caster, ConsumePendingSpellSlot). Does nothing unless the cast's source is an
    /// unspent scroll.
    /// </summary>
    private void ConsumeScrollAfterCast(CastContext cast)
    {
        CastSource source = cast != null ? cast.Request.Source : null;
        if (source == null || source.Kind != CastSourceKind.Scroll || source.Item == null) return;
        CharacterController caster = cast.Request.Caster;
        ItemData scroll = source.Item;

        // The cast core's Cost stage paid the reading (its casting time, DMG p.213; batch 13 step 14, D7). The scroll in
        // hand is used up (a cancel at the AoO prompt puts it back in hand, CastResourceSnapshot.RetrievedItem).
        if (caster != null && ReferenceEquals(caster.RetrievedItem, scroll))
            caster.ClearRetrievedItem();

        var inv = caster?.InventoryComp?.CharacterInventory;
        if (inv != null && source.ItemIndex >= 0)
        {
            string scrollName = scroll.Name;
            ConsumeOneFromStack(inv, source.ItemIndex, scroll);

            string stackInfo = "";
            if (scroll.IsStackable && scroll.StackCount > 0)
                stackInfo = $" ({scroll.StackCount} remaining)";

            string dcInfo = scroll.ScrollSavedDC > 0 ? $" (DC {scroll.ScrollSavedDC})" : "";
            CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("📜", $"{scrollName} consumed.{dcInfo}{stackInfo}"));
            Debug.Log($"[ScrollCast] Scroll consumed: {scrollName}");
        }

        MarkCastItemSpent(source);
    }

    /// <summary>
    /// Marks the cast's scroll or wand as spent: its source keeps the Scroll or Wand kind for the rest of the cast, with no
    /// item and no pack slot (CastResourceSnapshot puts them back on a cancel). A cancel or reset needs no cleanup: the
    /// item state is the cast's own and ends with it (batch 11 step 4; a wand's used to stay set after a cancel, SPL-116).
    /// </summary>
    private static void MarkCastItemSpent(CastSource source)
    {
        source.Item = null;
        source.ItemIndex = -1;
    }

    // ==================== WAND TARGETING PIPELINE ====================

    /// <summary>
    /// Routes a wand's spell through the full spell targeting pipeline.
    /// Mirrors InitiateScrollCastThroughPipeline but consumes a charge instead of removing the item.
    /// </summary>
    private bool InitiateWandCastThroughPipeline(CharacterController actor, ItemData wandItem, int inventoryIndex, SpellData baseSpell)
    {
        if (actor == null || wandItem == null || baseSpell == null) return false;

        string charName = actor.Stats != null ? actor.Stats.CharacterName : "Unknown";

        SpellData spellClone = BuildWandPipelineSpell(wandItem, baseSpell, out MetamagicData wandMetamagic, out int wandCasterLevel);
        WandData wd = wandItem.Wand;

        // The wand's own cast (batch 11 step 4): its clone of the spell, and a Wand source carrying the wand, its pack slot,
        // caster level and DC; a charge is spent after the spell resolves (ConsumeWandChargeAfterCast). Opening it ends any
        // Ui cast the UI left open, as the old reset list here overwrote its fields.
        _lastConsumableCast = BeginCast(SpellCastRequest.ForUiPrebuilt(actor, spellClone, wandMetamagic ?? new MetamagicData(), new CastSource
        {
            Kind = CastSourceKind.Wand,
            Item = wandItem,
            ItemIndex = inventoryIndex,
            ItemCasterLevel = wandCasterLevel,
            SaveDCOverride = spellClone.SaveDC > 0 ? spellClone.SaveDC : (int?)null
        }));

        string metamagicInfo = (wd != null && wd.HasMetamagic) ? $" (metamagic: {wd.MetamagicFeats.Count} feat(s))" : "";
        Debug.Log($"[WandCast] {charName} initiating wand cast: {spellClone.Name}{metamagicInfo} CL {wandCasterLevel}");
        CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("🪄", $"{PartyLog.Who(actor, charName)} activates {wandItem.Name} — select a target for {spellClone.Name}."));

        // Kick off the targeting pipeline
        BeginPendingSpellTargeting(actor);
        return true;
    }

    /// <summary>
    /// The spell a wand casts through the targeting pipeline: a clone with the dice at the wand's caster level
    /// (DMG p.213; SpellDiceRules.BakeForCasterLevel, SPL-005), the wand's metamagic and its save DC. The cast's other
    /// caster-level reads take the wand's caster level from its source (CasterLevelRules, batch 11 step 14), except the
    /// services that still read CharacterStats.GetCasterLevel without the cast (SPL-016).
    /// </summary>
    internal static SpellData BuildWandPipelineSpell(ItemData wandItem, SpellData baseSpell, out MetamagicData wandMetamagic, out int wandCasterLevel)
    {
        wandMetamagic = null;
        wandCasterLevel = GetConsumableCasterLevel(wandItem);
        if (wandItem == null || baseSpell == null)
            return baseSpell != null ? baseSpell.Clone() : null;

        // Clone the spell so modifications don't affect the database, then fix its dice at the wand's caster level
        SpellData spellClone = baseSpell.Clone();
        SpellDiceRules.BakeForCasterLevel(spellClone, wandCasterLevel);

        // Use unified WandData when available
        WandData wd = wandItem.Wand;

        // Build metamagic data from wand's stored metamagic feats
        var mmFeats = wd?.MetamagicFeats;
        if (mmFeats != null && mmFeats.Count > 0)
        {
            wandMetamagic = new MetamagicData();
            foreach (var feat in mmFeats)
            {
                wandMetamagic.Toggle(feat);
                if (feat == MetamagicFeatId.HeightenSpell)
                {
                    int htl = wd?.HeightenToLevel ?? -1;
                    if (htl > spellClone.SpellLevel)
                        wandMetamagic.HeightenToLevel = htl;
                }
            }
            SpellCaster.ApplyMetamagicToSpellData(spellClone, wandMetamagic);
        }

        // Override the spell's save DC with the wand's stored DC
        int wandSaveDC = wd?.SaveDC ?? WandFactory.CalculateWandSaveDC(wandItem.WandSpellLevel);
        if (wandSaveDC > 0)
            spellClone.SaveDC = wandSaveDC;

        return spellClone;
    }

    /// <summary>
    /// Consumes a wand charge after a successful spell cast through the targeting pipeline: the cast's wand (its source),
    /// used by its caster (the request's Caster). Called from ConsumePendingSpellSlot when the cast's source is a wand.
    /// </summary>
    private void ConsumeWandChargeAfterCast(CastContext cast)
    {
        CastSource source = cast != null ? cast.Request.Source : null;
        if (source == null || source.Kind != CastSourceKind.Wand || source.Item == null) return;
        ItemData wand = source.Item;

        // The cast core's Cost stage paid the activation (a standard action, or the casting time, DMG p.213; batch 13 step
        // 14, D7); the wand stays in hand.

        string wandName = wand.Name;

        // Consume 1 charge from WandData and legacy field
        if (wand.Wand != null) wand.Wand.ConsumeCharge();
        wand.CurrentCharges--;

        string chargeInfo = $"{wand.CurrentCharges}/{wand.MaxCharges} charges";
        string depletedNote = wand.CurrentCharges <= 0 ? " ⚠ DEPLETED!" : "";

        int wandDC = wand.Wand?.SaveDC ?? WandFactory.CalculateWandSaveDC(wand.WandSpellLevel);
        string dcInfo = wandDC > 0 ? $" (DC {wandDC})" : "";

        CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("🪄", $"{wandName} charge consumed.{dcInfo} {chargeInfo}{depletedNote}"));
        Debug.Log($"[WandCast] Wand charge consumed: {wandName} ({chargeInfo})");

        MarkCastItemSpent(source);
    }

    // ==================== WAND USAGE (D&D 3.5e DMG) ====================

    /// <summary>
    /// Attempts to use a wand, applying D&D 3.5e validation:
    /// 1. Check if spell is on character's class list (or UMD DC 20)
    /// 2. No ability score check needed (simpler than scrolls)
    /// 3. No caster level check needed (wands always fire at wand's CL)
    /// 4. Apply spell effect on success
    /// 5. Consume 1 charge (wand stays in inventory; depleted at 0 charges)
    /// </summary>
    private bool TryUseWand(CharacterController actor, ItemData wandItem, int inventoryIndex, out string resultMessage)
    {
        resultMessage = string.Empty;
        if (actor == null || actor.Stats == null || wandItem == null || !wandItem.IsWand)
        {
            resultMessage = "Invalid wand or character.";
            return false;
        }

        string charName = actor.Stats.CharacterName;

        // Silence first (PHB p.279, DMG p.213; SPL-092): no Use Magic Device check for a use that cannot be attempted.
        string silenced = ItemUseSilenceRefusal(actor, wandItem, ResolveWandSpell(wandItem), CastSourceKind.Wand);
        if (silenced != null)
        {
            resultMessage = $"🪄 {silenced}";
            return false;
        }

        // Step 1: Validate eligibility (class list or UMD)
        var validation = WandValidator.Validate(actor, wandItem);

        if (!validation.CanUse)
        {
            resultMessage = $"🪄 {charName} cannot use {wandItem.Name}: {validation.FailureReason}";
            return false;
        }

        // Step 2: Handle UMD path if needed
        if (validation.NeedsUMDCheck)
        {
            bool umdPassed = WandValidator.PerformUMDCheck(actor, wandItem, out string umdSummary);
            _itemActivationRolled = true; // the check is part of the activation (PHB p.86): its action is spent
            CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("🪄", $"{PartyLog.Who(actor, charName)} attempts Use Magic Device on {wandItem.Name}: {umdSummary}"));

            if (!umdPassed)
            {
                resultMessage = $"🪄 {umdSummary}";
                return false; // UMD failed — wand charge is NOT consumed on failure
            }
            validation.UsedUMD = true;
        }

        // Log Magic domain usage
        if (validation.UsedMagicDomain)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("🪄", $"{PartyLog.Who(actor, charName)} uses Magic domain power to activate arcane wand as a wizard of level {validation.EffectiveWizardLevel}."));
        }

        // Step 3: Determine if the spell needs targeting (damage, AoE, etc.) or is self-target
        SpellData wandSpell = ResolveWandSpell(wandItem);

        Debug.Log($"[TryUseWand] Spell lookup for '{wandItem.Name}': WandData.SpellId='{wandItem.Wand?.SpellId}', " +
                  $"WandSpellId='{wandItem.WandSpellId}', ConsumableSpellName='{wandItem.ConsumableSpellName}', " +
                  $"Found={wandSpell != null} ({wandSpell?.Name ?? "null"})");

        bool needsTargeting = ItemSpellNeedsTargeting(wandSpell);

        if (needsTargeting && IsCombatEncounterRunning() && _itemCastForAI)
            return RunItemCastForAI(actor, wandItem, inventoryIndex, wandSpell, CastSourceKind.Wand, out resultMessage);

        // A wand use does not end the user's concentration (SPL-114), but it takes the standard action that maintaining
        // the spell needs, so the spell ends at the end of the turn (decision D2): the player is told first.
        if (actor.IsControllable && IsCombatEncounterRunning())
        {
            string wandWarning = ConcentrationRules.WandUseWarning(actor, wandItem.Name);
            if (wandWarning != null)
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", wandWarning));
        }

        if (needsTargeting && IsCombatEncounterRunning())
        {
            // Route through the full spell targeting pipeline
            if (!InitiateWandCastThroughPipeline(actor, wandItem, inventoryIndex, wandSpell))
            {
                resultMessage = $"🪄 {charName} activates {wandItem.Name} but cannot initiate the spell.";
                return false;
            }

            // The spell will be resolved asynchronously through the targeting pipeline.
            // Charge consumption happens in ConsumeWandChargeAfterCast (called from PerformSpellCast).
            string castClInfo;
            if (validation.UsedUMD)
                castClInfo = "via UMD";
            else if (validation.UsedMagicDomain)
                castClInfo = $"via Magic domain (CL {validation.EffectiveWizardLevel})";
            else
                castClInfo = $"as {validation.MatchedClassName} (CL {wandItem.WandCasterLevel})";

            resultMessage = $"🪄 {charName} activates {wandItem.Name} {castClInfo} — select a target.";
            return true;
        }

        // Self-target spells: apply immediately, after the checks the cast core makes for a wand use (batch 11 step 13:
        // the blinking user's 20%); a spell lost to them spends the charge.
        if (!ResolveDirectItemCastChecks(actor, wandItem, wandSpell, CastSourceKind.Wand, inventoryIndex, out string lostReason))
        {
            if (wandItem.Wand != null) wandItem.Wand.ConsumeCharge();
            wandItem.CurrentCharges--;
            UpdateAllStatsUI();
            resultMessage = $"🪄 {charName} activates {wandItem.Name}, but the spell is lost: {lostReason} ({wandItem.CurrentCharges}/{wandItem.MaxCharges} charges)";
            return true; // the charge is spent
        }

        string spellSummary;
        if (!TryApplySpellConsumableEffect(actor, wandItem, out spellSummary))
        {
            resultMessage = $"🪄 {charName} activates {wandItem.Name} but the spell fails: {spellSummary}";
            return false;
        }

        // Step 4: Consume 1 charge (wand stays in inventory)
        if (wandItem.Wand != null) wandItem.Wand.ConsumeCharge();
        wandItem.CurrentCharges--;
        string chargeInfo = $" ({wandItem.CurrentCharges}/{wandItem.MaxCharges} charges)";
        string depletedNote = "";
        if (wandItem.CurrentCharges <= 0)
        {
            depletedNote = " ⚠ WAND DEPLETED — now a useless nonmagical stick!";
        }

        string activationInfo;
        if (validation.UsedUMD)
            activationInfo = "via UMD";
        else if (validation.UsedMagicDomain)
            activationInfo = $"via Magic domain (effective Wizard CL {validation.EffectiveWizardLevel})";
        else
            activationInfo = $"as {validation.MatchedClassName} (CL {wandItem.WandCasterLevel})";

        resultMessage = $"🪄 {charName} activates {wandItem.Name} {activationInfo}. {spellSummary}{chargeInfo}{depletedNote}";
        return true;
    }

    // ==================== STAFF USAGE (D&D 3.5e DMG p.243) ====================

    /// <summary>
    /// Attempts to use a staff, applying D&D 3.5e validation:
    /// 1. Check if character has a qualifying class (or UMD DC 20)
    /// 2. Open spell selection panel for player to choose which spell
    /// 3. Casting is handled by CastStaffSpell callback
    ///
    /// Staves CANNOT be recharged under core DMG 3.5e rules.
    /// Once expended, they become non-magical and worthless.
    /// </summary>
    private bool TryUseStaff(CharacterController actor, ItemData staffItem, out string resultMessage)
    {
        resultMessage = string.Empty;
        if (actor == null || actor.Stats == null || staffItem == null || !staffItem.IsStaff)
        {
            resultMessage = "Invalid staff or character.";
            return false;
        }

        string charName = actor.Stats.CharacterName;

        // A staff is a spell trigger item (DMG p.213): its word cannot be spoken inside a Silence (PHB p.279; delegated RAW
        // reading 2026-10-14, as for a wand, CastComponentRules.SilenceBlocksSpellTrigger). Refused before Use Magic Device.
        if (CastComponentRules.SilenceBlocksSpellTrigger(actor))
        {
            resultMessage = $"⚡ {charName} cannot use {staffItem.Name} inside a Silence: its command word cannot be spoken (DMG p.213, PHB p.279).";
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("🔇", resultMessage));
            return false;
        }

        // Step 1: Validate eligibility (class list or UMD)
        var validation = StaffValidator.Validate(actor, staffItem);

        if (!validation.CanUse)
        {
            resultMessage = $"⚡ {charName} cannot use {staffItem.Name}: {validation.FailureReason}";
            return false;
        }

        // Step 2: Handle UMD path if needed
        if (validation.NeedsUMDCheck)
        {
            bool umdPassed = StaffValidator.PerformUMDCheck(actor, staffItem, out string umdSummary);
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"{PartyLog.Who(actor, charName)} attempts Use Magic Device on {staffItem.Name}: {umdSummary}"));

            if (!umdPassed)
            {
                resultMessage = $"⚡ {umdSummary}";
                return false; // UMD failed — no charge consumed on failure
            }
            validation.UsedUMD = true;
        }

        // Log Magic domain usage
        if (validation.UsedMagicDomain)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"{PartyLog.Who(actor, charName)} uses Magic domain power to activate staff as a wizard of level {validation.EffectiveWizardLevel}."));
        }

        // Step 3: Open spell selection panel
        if (StaffSpellSelectionPanel == null)
        {
            resultMessage = $"⚡ Staff spell selection panel is not available.";
            return false;
        }

        // Set up callbacks
        StaffSpellSelectionPanel.OnSpellSelected = (spellEntry, staff) =>
        {
            CastStaffSpell(actor, staff, spellEntry, validation);
        };
        StaffSpellSelectionPanel.OnCancelled = () =>
        {
            ShowActionChoices();
        };

        StaffSpellSelectionPanel.Open(actor, staffItem);

        string activationInfo;
        if (validation.UsedUMD)
            activationInfo = "via UMD";
        else if (validation.UsedMagicDomain)
            activationInfo = $"via Magic domain (effective Wizard CL {validation.EffectiveWizardLevel})";
        else
            activationInfo = $"as {validation.MatchedClassName}";

        resultMessage = $"⚡ {charName} activates {staffItem.Name} {activationInfo} — selecting spell...";
        return true;
    }

    /// <summary>
    /// Cast a selected spell from a staff. Called by StaffSpellSelectionPanel callback.
    /// Consumes charges. If staff reaches 0, converts to mundane quarterstaff.
    /// </summary>
    public void CastStaffSpell(CharacterController actor, ItemData staffItem, StaffSpellEntry spellEntry,
        StaffValidator.StaffValidationResult validation = null)
    {
        if (actor == null || staffItem == null || spellEntry == null) return;

        string charName = actor.Stats?.CharacterName ?? "Unknown";
        var staffDef = staffItem.GetStaffDefinition();
        string staffName = staffDef?.Name ?? staffItem.Name;

        // Double-check charges
        if (staffItem.StaffCharges < spellEntry.ChargeCost)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"Insufficient charges on {staffName}!"));
            ShowActionChoices();
            return;
        }

        // Consume charges
        staffItem.StaffCharges -= spellEntry.ChargeCost;
        NoticeRules.FoughtOrSpoke(actor); // a spell trigger's word is heard (DMG p.213, p.295)

        string chargeInfo = $" ({staffItem.StaffCharges}/{staffDef?.MaxCharges ?? 50} charges)";
        CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"{PartyLog.Who(actor, charName)} uses {staffName}: {spellEntry.SpellName}{chargeInfo}"));

        // Cast the spell
        if (spellEntry.IsStub)
        {
            // Stub spell — just log the description
            CombatUI?.ShowCombatLog(CombatLogHelper.StubRaw($"⚡ {spellEntry.SpellName} effect (stub): {spellEntry.StubDescription ?? "Not yet implemented"}"));
        }
        else
        {
            // Get actual spell from database and apply
            SpellDatabase.Init();
            SpellData spell = null;

            // Try by spell ID first, then by name
            if (!string.IsNullOrWhiteSpace(spellEntry.SpellId))
                spell = SpellDatabase.GetSpell(spellEntry.SpellId);
            if (spell == null && !string.IsNullOrWhiteSpace(spellEntry.SpellName))
                spell = SpellDatabase.GetSpellByName(spellEntry.SpellName);

            if (spell != null)
            {
                // Clone the spell and fix its dice at the staff's caster level, or the wielder's own caster level
                // when that is higher (DMG p.244; SpellDiceRules, SPL-005).
                SpellData staffSpell = spell.Clone();
                int staffCL = Mathf.Max(1, Mathf.Max(staffDef?.CasterLevel ?? staffItem.StaffCasterLevel,
                    actor.Stats != null ? actor.Stats.GetCasterLevel() : 0));
                SpellDiceRules.BakeForCasterLevel(staffSpell, staffCL);

                // Apply the spell effect using the existing consumable system
                // Build a temporary item-like context for the spell
                if (staffSpell.EffectType == SpellEffectType.Healing && staffSpell.Energy == SpellEnergy.Positive
                    && SpellDiceRules.PositiveEnergyOutcome(actor.Stats) != SpellEnergyOutcome.Normal)
                {
                    // A staff's cure on an undead wielder harms it, Will half (PHB p.215; R11, batch 15 step 13, SPL-128),
                    // and does nothing to a construct; the save DC uses the wielder's ability score and feats (DMG p.243).
                    int healRoll = RollHealingFromSpell(staffSpell);
                    int oldHP = actor.Stats.CurrentHP;
                    ApplyPositiveEnergyToDrinker(actor, healRoll, staffSpell.SpellLevel, staffName, out _, out string note,
                        saveDcOverride: SpellSaveDCRules.Compute(actor, staffSpell));
                    CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"{spellEntry.SpellName}: {note}{PartyLog.Hp(actor, $" ({oldHP} → {actor.Stats.CurrentHP})")} at CL {staffCL}."));
                    if (IsCombatEncounterRunning()) // out of combat there is no fight to end
                        EvaluateCombatEnd("UseItem.PositiveEnergyOnUndead");
                }
                else if (staffSpell.EffectType == SpellEffectType.Healing)
                {
                    int healRoll = RollHealingFromSpell(staffSpell);
                    int nonlethalHealed;
                    int oldHP = actor.Stats.CurrentHP;
                    int hpHealed = actor.Stats.HealDamage(healRoll, out nonlethalHealed);
                    int newHP = actor.Stats.CurrentHP;
                    CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"{spellEntry.SpellName} heals{PartyLog.Hp(actor, $" {hpHealed}")} HP{PartyLog.Hp(actor, $" ({oldHP} → {newHP})")} at CL {staffCL}."));
                }
                else if (staffSpell.EffectType == SpellEffectType.Buff || staffSpell.EffectType == SpellEffectType.Debuff ||
                         staffSpell.EffectType == SpellEffectType.Illusion || staffSpell.EffectType == SpellEffectType.Control)
                {
                    var statusMgr = actor.StatusEffectManager;
                    if (statusMgr == null)
                    {
                        statusMgr = actor.gameObject.AddComponent<StatusEffectManager>();
                        statusMgr.Init(actor.Stats);
                    }
                    var effect = statusMgr.AddEffect(staffSpell, staffName, staffCL);
                    if (effect != null)
                        CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"{spellEntry.SpellName} applied [{effect.GetDurationDisplayString()}] at CL {staffCL}."));
                    else
                        CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"{spellEntry.SpellName} could not be applied (stacking or stronger existing effect)."));
                }
                else if (staffSpell.EffectType == SpellEffectType.Damage || staffSpell.EffectType == SpellEffectType.Wall)
                {
                    // For damage/wall spells, log that they'd be cast
                    // Full targeting integration is aspirational — for now, log the intent
                    CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"{spellEntry.SpellName} cast at CL {staffCL}. (Full targeting integration pending)"));
                }
                else
                {
                    CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"{spellEntry.SpellName} cast at CL {staffCL}."));
                }
            }
            else
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.StubRaw($"⚡ Spell '{spellEntry.SpellName}' not found in SpellDatabase — effect not applied."));
            }
        }

        // Low charge warning
        if (staffItem.StaffCharges > 0 && staffItem.StaffCharges <= 5)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"WARNING: {staffName} running low on charges! ({staffItem.StaffCharges} remaining)"));
        }

        // Check if expended
        if (staffItem.StaffCharges <= 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("⚡", $"{staffName} expends its final charge and becomes inert!"));
            CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("⚡", "The staff is now a non-magical quarterstaff and worthless."));
            ConvertStaffToMundane(staffItem);
        }

        ShowActionChoices();
    }

    /// <summary>
    /// Convert an expended staff to a mundane quarterstaff.
    /// D&D 3.5e: Expended staves become non-magical and worthless.
    /// </summary>
    private void ConvertStaffToMundane(ItemData staffItem)
    {
        if (staffItem == null) return;

        staffItem.IsStaff = false;
        staffItem.StaffId = null;
        staffItem.StaffCharges = 0;
        staffItem.StaffCasterLevel = 0;
        staffItem.Name = "Expended Staff (Mundane Quarterstaff)";
        staffItem.Description = "This staff has expended all its magical charges and is now just a mundane quarterstaff. " +
                                "It retains no magical properties and is worthless as a magic item. (Core DMG 3.5e rules)";
        staffItem.BasePriceGp = 0;
    }

    /// <summary>
    /// Open the staff spell selection UI for a character.
    /// Called from OnUseItemButtonPressed when a staff is selected.
    /// </summary>
    public void UseStaff(ItemData staff, CharacterController wielder)
    {
        if (!staff.IsStaff)
        {
            Debug.LogError("[GameManager] UseStaff called on non-staff item!");
            return;
        }

        if (staff.IsStaffExpended())
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"{staff.Name} has no charges remaining — it is now non-magical!"));
            return;
        }

        string resultMessage;
        TryUseStaff(wielder, staff, out resultMessage);
        if (!string.IsNullOrEmpty(resultMessage))
        {
            CombatUI?.ShowCombatLog(resultMessage);
        }
    }

    /// <summary>
    /// The caster level a scroll, wand or potion was made at, which sets its dice (DMG p.213 wands, p.229 potions,
    /// p.237 scrolls; SPL-005): the unified ScrollData or WandData value, else the legacy wand field, else the minimum
    /// for the spell; at least 1.
    /// </summary>
    internal static int GetConsumableCasterLevel(ItemData item)
    {
        if (item == null)
            return 1;
        if (item.Scroll != null)
            return Mathf.Max(1, item.Scroll.CasterLevel);
        if (item.Wand != null)
            return Mathf.Max(1, item.Wand.CasterLevel);
        if (item.IsWand && item.WandCasterLevel > 0)
            return item.WandCasterLevel;
        return Mathf.Max(1, item.ConsumableMinimumCasterLevel);
    }

    /// <summary>A consumable's spell: a clone with the dice at the item's caster level and the scroll's stored metamagic (PC self-use and charmed creatures).</summary>
    internal static SpellData BuildConsumableSpellVariant(SpellData baseSpell, ItemData item, int casterLevel)
    {
        SpellData spell = baseSpell != null ? baseSpell.Clone() : null;
        if (spell == null || item == null)
            return spell;

        // The item's dice at its own caster level, written into the clone's base fields so the metamagic below and
        // RollHealingFromSpell read them (SpellDiceRules, SPL-005).
        SpellDiceRules.BakeForCasterLevel(spell, casterLevel);

        // Apply stored metamagic effects from scroll (unified ScrollData or legacy fields)
        ScrollData sd = item.Scroll;
        var mmFeats = sd?.MetamagicFeats ?? (item.HasScrollMetamagic ? item.ScrollMetamagicFeats : null);
        int mmEffLevel = sd?.EffectiveSpellLevel ?? item.ScrollEffectiveSpellLevel;

        if (mmFeats != null && mmFeats.Count > 0)
        {
            var metamagic = new MetamagicData();
            foreach (var feat in mmFeats)
            {
                metamagic.Toggle(feat);
                // For Heighten, use stored HeightenToLevel (not full effective level)
                if (feat == MetamagicFeatId.HeightenSpell)
                {
                    int htl = sd?.HeightenToLevel ?? -1;
                    if (htl > spell.SpellLevel)
                        metamagic.HeightenToLevel = htl;
                    else if (mmEffLevel > spell.SpellLevel)
                        metamagic.HeightenToLevel = mmEffLevel; // Legacy fallback
                }
            }
            // Apply pre-cast modifications (Extend, Enlarge, Widen, Silent, Still, Quicken) and stamp the metamagic on the
            // clone: Empower and Maximize apply where the dice are rolled (RollHealingFromSpell, SpellCaster.Cast through
            // SpellDiceRules; batch 11 step 19, SPL-038, SPL-097), no longer as flat bonuses baked into the clone.
            SpellCaster.ApplyMetamagicToSpellData(spell, metamagic);

            Debug.Log($"[Scroll Metamagic] Applied {mmFeats.Count} metamagic feat(s) to {spell.Name}");
        }

        // Apply stored metamagic effects from wand (WandData)
        WandData wd = item.Wand;
        var wandMmFeats = wd?.MetamagicFeats;
        if (wandMmFeats != null && wandMmFeats.Count > 0)
        {
            var metamagic = new MetamagicData();
            foreach (var feat in wandMmFeats)
            {
                metamagic.Toggle(feat);
                if (feat == MetamagicFeatId.HeightenSpell)
                {
                    int htl = wd.HeightenToLevel;
                    if (htl > spell.SpellLevel)
                        metamagic.HeightenToLevel = htl;
                }
            }
            SpellCaster.ApplyMetamagicToSpellData(spell, metamagic); // Empower and Maximize where the dice are rolled (batch 11 step 19)

            Debug.Log($"[Wand Metamagic] Applied {wandMmFeats.Count} metamagic feat(s) to {spell.Name}");
        }

        int modifier = item.ConsumableModifier;
        if (modifier == 0)
            return spell;

        if (spell.EffectType == SpellEffectType.Healing)
        {
            spell.BonusHealing = modifier;
            return spell;
        }

        if (spell.BuffDeflectionBonus != 0)
            spell.BuffDeflectionBonus = modifier;
        else if (spell.BuffShieldBonus != 0)
            spell.BuffShieldBonus = modifier;
        else if (spell.BuffACBonus != 0)
            spell.BuffACBonus = modifier;
        else if (spell.BuffAttackBonus != 0)
            spell.BuffAttackBonus = modifier;
        else if (spell.BuffDamageBonus != 0)
            spell.BuffDamageBonus = modifier;
        else if (spell.BuffSaveBonus != 0)
            spell.BuffSaveBonus = modifier;
        else if (spell.BuffStatBonus != 0)
            spell.BuffStatBonus = Mathf.Abs(modifier) * (spell.BuffStatBonus >= 0 ? 1 : -1);

        return spell;
    }

    /// <summary>
    /// A cure item's positive energy on the creature that drinks or uses it (R11, batch 15 step 13; DMG p.229: a potion's
    /// drinker is the effect's target): <paramref name="roll"/> heals a living drinker (returned, with the nonlethal damage
    /// removed) and does nothing to a construct; an undead drinker takes it as positive-energy damage, half on a Will save
    /// against the item's DC (PHB p.215; SpellSaveDCRules.ForMagicItem at <paramref name="spellLevel"/>, DMG p.214), dealt
    /// through DealDamage. No spell resistance check: the drinker is also the effect's caster (DMG p.229; delegated RAW
    /// reading 2026-11-30, RULES_COVERAGE 4.1). <paramref name="note"/> describes a harm or a non-effect, else is null. The
    /// caller runs the combat-end check. The same rule for every drinker, PC or NPC.
    /// </summary>
    private int ApplyPositiveEnergyToDrinker(CharacterController drinker, int roll, int spellLevel, string sourceName,
        out int nonlethalHealed, out string note, int saveDcOverride = 0)
    {
        nonlethalHealed = 0;
        note = null;
        if (drinker == null || drinker.Stats == null)
            return 0;
        string name = drinker.Stats.CharacterName;
        switch (SpellDiceRules.PositiveEnergyOutcome(drinker.Stats))
        {
            case SpellEnergyOutcome.NoEffect:
                note = $"positive energy has no effect on {name}, a construct (PHB p.215)";
                return 0;
            case SpellEnergyOutcome.HarmsUndead:
            {
                int dc = saveDcOverride > 0 ? saveDcOverride : SpellSaveDCRules.ForMagicItem(spellLevel);
                SaveRoll save = SaveRollRules.Roll(drinker.Stats, "Will", dc, SaveContext.Effect(sourceName), "Positive energy save");
                int damage = save.Succeeded ? SpellSaveResolver.HalveDamage(roll) : Mathf.Max(0, roll);
                DamageResolutionResult dealt = DealDamage(drinker, damage, DamagePackets.Spell(sourceName, DamageType.Positive, savedForHalf: save.Succeeded));
                note = $"positive energy harms {name}, an undead: {dealt.FinalDamage} damage (rolled {roll}; Will {save.Total} vs DC {dc}, {(save.Succeeded ? "half" : "failed")}; PHB p.215)";
                return 0;
            }
            default:
                return drinker.Stats.HealDamage(Mathf.Max(0, roll), out nonlethalHealed);
        }
    }

    /// <summary>
    /// Whether a HealHP or flat-healing <paramref name="item"/> heals with positive energy (R11, batch 15 step 13): its
    /// spell (a wand's, else the consumable spell) is a positive-energy one (the cures), or it has no spell at all (the
    /// Potion of Greater Healing, a cure-like healing potion). A HealHP item of a Healing spell that is not positive
    /// energy (WandFactory marks every Healing spell HealHP, ITM-445) is not.
    /// </summary>
    private static bool IsPositiveEnergyHealingItem(ItemData item)
    {
        if (item == null)
            return false;
        SpellData spell = null;
        if (item.IsWand)
            spell = item.Wand != null ? item.Wand.GetSpell() : null;
        if (spell == null && item.IsWand && !string.IsNullOrWhiteSpace(item.WandSpellId))
            spell = SpellDatabase.GetSpell(item.WandSpellId);
        if (spell == null && !string.IsNullOrWhiteSpace(item.ConsumableSpellName))
            spell = SpellDatabase.GetSpell(item.ConsumableSpellName) ?? SpellDatabase.GetSpellByName(item.ConsumableSpellName);
        return spell == null || spell.Energy == SpellEnergy.Positive;
    }

    private static int RollHealingFromSpell(SpellData spell)
    {
        if (spell == null) return 0;

        // The item's dice with the metamagic stamped on its spell (a scroll's or wand's Empower and Maximize; SpellDiceRules,
        // batch 11 step 19, SPL-038, SPL-097); a plain item draws the same dice as before.
        if (spell.HealCount > 0 && spell.HealDice > 0)
            return SpellDiceRules.RollFor(spell, SpellDice.Of(spell.HealCount, spell.HealDice, spell.BonusHealing), SpellDiceRules.HealingDieContext);

        return Mathf.Max(0, spell.BonusHealing);
    }

    private static int RollHealingFromConsumable(ItemData item)
    {
        if (item == null) return 0;

        if (item.HealDiceCount > 0 && item.HealDiceSides > 0)
        {
            int total = 0;
            for (int i = 0; i < item.HealDiceCount; i++)
                total += DiceService.RollDie(item.HealDiceSides, "Item healing die");
            total += item.HealBonus;
            return Mathf.Max(0, total);
        }

        if (item.HealAmount > 0)
            return item.HealAmount;

        return 0;
    }

    // ========== ACTION BUTTON HANDLERS ==========


    public void OnMoveButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "movement"))
            return;

        if (pc.IsGrappling())
        {
            CombatUI.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} is grappled and cannot take normal movement. Use a grapple action (Move while grappling) after winning the opposed check."));
            return;
        }

        // The shared movement legality (batch 12 step 22): prone, a 5-foot step taken, no speed or no move action.
        Legality legal = MovementService.CanStartMovement(pc, MoveKind.Move);
        if (!legal.Ok)
        {
            CombatUI.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot move: {legal.Reason}."));
            return;
        }

        EndAttackSequence();
        _isSelectingWithdraw = false;
        _selectingFullRoundMove = null;
        _mamStage = MoveAttackMoveStage.None; // combat basics step 18
        _uiMoveElevationFeet = null; // a move starts level (batch 16 step 7, DC9)
        _uiTumbleMode = TumbleMode.None; // the Tumble toggle goes with the move mode (combat basics step 14, D5)
        CurrentSubPhase = PlayerSubPhase.Moving;
        ShowMovementRange(pc);
        CombatUI.SetActionButtonsVisible(false);
        CombatUI.SetTurnIndicator(MoveIndicatorText(pc));
    }

    /// <summary>
    /// The withdraw's movement budget: double speed, or speed for a Restricted Withdraw by a creature limited to a single
    /// action (PHB p.143-144; MovementService.WithdrawBudgetSquares, GRID-022). PCs, the AI and the compulsion controllers.
    /// </summary>
    public int GetWithdrawMoveRangeSquares(CharacterController character)
        => MovementService.WithdrawBudgetSquares(character);

    /// <summary>
    /// Spend the action a withdraw takes: the full-round action, or for a Restricted Withdraw the creature's single
    /// standard action (PHB p.144), which is strenuous for a disabled creature (PHB p.145, CommitStandardAction).
    /// False, and nothing spent, when the shared legality refuses it.
    /// </summary>
    private bool TrySpendWithdrawAction(CharacterController mover, out string reason)
    {
        MoveKind kind = MovementService.WithdrawKindFor(mover);
        Legality legal = MovementService.CanStartMovement(mover, kind);
        reason = legal.Reason;
        if (!legal.Ok)
            return false;

        if (kind == MoveKind.RestrictedWithdraw)
            return mover.CommitStandardAction();

        mover.Actions.UseFullRoundAction();
        return true;
    }

    public string GetWithdrawDisabledReason(CharacterController character)
    {
        if (_combatFlowService != null)
        {
            if (_combatFlowService.CanPerformWithdraw(character, out string reason))
                return string.Empty;

            return reason;
        }

        return "Combat flow unavailable";
    }

    public void OnWithdrawButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null)
            return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "withdrawing"))
            return;

        string reason = GetWithdrawDisabledReason(pc);
        if (!string.IsNullOrEmpty(reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot withdraw: {reason}."));
            return;
        }

        EndAttackSequence();
        _isSelectingWithdraw = true;
        _selectingFullRoundMove = null;
        _mamStage = MoveAttackMoveStage.None; // combat basics step 18
        _uiMoveElevationFeet = null; // a withdraw starts level (batch 16 step 7, DC9)
        _uiTumbleMode = TumbleMode.None; // the Tumble toggle goes with the move mode (combat basics step 14, D5)
        CurrentSubPhase = PlayerSubPhase.Moving;
        ShowMovementRange(pc, maxRangeOverride: GetWithdrawMoveRangeSquares(pc));
        CombatUI.SetActionButtonsVisible(false);
        CombatUI.SetTurnIndicator(MoveIndicatorText(pc));
        bool restricted = MovementService.WithdrawKindFor(pc) == MoveKind.RestrictedWithdraw;
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{PartyLog.Who(pc)} begins {(restricted ? "a Restricted Withdraw (standard action" : "Withdraw (full-round")}, up to {GetWithdrawMoveRangeSquares(pc) * 5} ft). Leaving your starting space (every square you start in) provokes no attack of opportunity from enemies you can see (PHB p.143-144, DMG p.29)."));
    }

    /// <summary>
    /// Why <paramref name="character"/> cannot run now (empty: it can): the shared movement legality of a run
    /// (MovementService.CanStartMovement with MoveKind.Run: a full-round action, not entangled, fatigued, exhausted,
    /// blinded, resting after its limit, limited to one action, prone, grappling or after a 5-foot step, not by a fly
    /// spell's flight; PHB p.144; combat basics step 13, CMB-202). The action panel and <see cref="OnRunButtonPressed"/> read it.
    /// </summary>
    public string GetRunDisabledReason(CharacterController character) => FullRoundMoveDisabledReason(character, MoveKind.Run);

    /// <summary><see cref="GetRunDisabledReason"/> for the 5-foot full-round move of a creature too slow for a square (PHB p.163).</summary>
    public string GetMinimumMoveDisabledReason(CharacterController character) => FullRoundMoveDisabledReason(character, MoveKind.MinimumMove);

    private static string FullRoundMoveDisabledReason(CharacterController character, MoveKind kind)
    {
        if (character == null || character.Stats == null)
            return "No active character";
        Legality legal = MovementService.CanStartMovement(character, kind);
        return legal.Ok ? string.Empty : (legal.Reason ?? "Cannot move");
    }

    /// <summary>
    /// The way of a full-round move of <paramref name="kind"/> to <paramref name="destination"/> with the attacks of opportunity
    /// it provokes: a run's straight line within its budget (<see cref="FindRunPath"/>), or the one square of a creature too
    /// slow for it (<see cref="MinimumMoveRules.FindPath"/>). No path: refused, with why. The PC's click, its highlight and
    /// preview and the executor all ask it.
    /// </summary>
    internal AoOPathResult FindFullRoundPath(CharacterController mover, MoveKind kind, Vector2Int destination, out string refusal)
    {
        if (kind == MoveKind.MinimumMove)
            return MinimumMoveRules.FindPath(mover, destination, out refusal);
        int budget = GetRunMoveRangeSquares(mover);
        refusal = "no movement left this action";
        return budget > 0 ? FindRunPath(mover, destination, budget, out refusal) : null;
    }

    /// <summary>
    /// The PC's Run button (combat basics step 13, CMB-202): the move mode with the run's destinations highlighted (the
    /// squares whose straight line from the PC is open, free of difficult terrain and within the run budget,
    /// MovementService.FindRunPath); the click runs the catalog's run entry (MoveRequest.ForUiRun). The same rule as the
    /// AI's run (GameManager.ExecuteRunMovementForAI) and the harness's Step.Run.
    /// </summary>
    public void OnRunButtonPressed() => BeginFullRoundMoveSelection(MoveKind.Run);

    /// <summary>
    /// The PC's button for the 5-foot full-round move of a creature too slow for a square (batch 17 step 4b, PHB p.163): the
    /// run's move mode with the squares it may enter (<see cref="MinimumMoveRules"/>); the click runs the catalog's entry.
    /// </summary>
    public void OnMinimumMoveButtonPressed() => BeginFullRoundMoveSelection(MoveKind.MinimumMove);

    private void BeginFullRoundMoveSelection(MoveKind kind)
    {
        CharacterController pc = ActivePC;
        if (pc == null)
            return;

        bool run = kind == MoveKind.Run;
        if (RedirectPinnedCharacterToGrappleMenu(pc, run ? "running" : "movement"))
            return;

        string reason = FullRoundMoveDisabledReason(pc, kind);
        if (!string.IsNullOrEmpty(reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot {(run ? "run" : "move 5 ft. as a full-round action")}: {reason}."));
            return;
        }

        EndAttackSequence();
        _isSelectingWithdraw = false;
        _selectingFullRoundMove = kind;
        _uiMoveElevationFeet = null; // a run is level (R11)
        _uiTumbleMode = TumbleMode.None; // the Tumble toggle goes with the move mode (combat basics step 14, D5)
        CurrentSubPhase = PlayerSubPhase.Moving;
        ShowRunRange(pc);
        CombatUI.SetActionButtonsVisible(false);
        CombatUI.SetTurnIndicator($"{pc.Stats.CharacterName} - {RunIndicator(pc)}");
        if (!run)
            return;
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("🏃", $"{PartyLog.Who(pc)} prepares to run (full-round, {RunRules.Multiplier(pc)}x speed, up to {GetRunMoveRangeSquares(pc) * 5} ft. in a straight line; {(RunRules.KeepsDexterityWhileRunning(pc) ? "the Run feat keeps its Dexterity bonus to AC" : "it loses its Dexterity bonus to AC until its next turn")}; PHB p.144)."));
    }

    /// <summary>The turn-indicator text of the run (combat basics step 13) or of the 5-foot full-round move.</summary>
    private string RunIndicator(CharacterController pc)
        => _selectingFullRoundMove == MoveKind.MinimumMove
            ? "Move 5 ft. (full-round action): select a square next to you (right-click/ESC or own tile to cancel)"
            : $"Run: select a destination in a straight line (up to {RunRules.BudgetSquares(pc) * 5} ft., right-click/ESC or own tile to cancel)";

    /// <summary>
    /// The run's highlight (combat basics step 13): every square within the run budget whose straight line from the PC
    /// MovementService.FindRunPath accepts (R5, R11); for the 5-foot full-round move, the squares it may enter.
    /// </summary>
    private void ShowRunRange(CharacterController pc)
    {
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        if (_movementService == null || pc == null)
            return;
        MoveKind kind = _selectingFullRoundMove ?? MoveKind.Run;
        int budget = kind == MoveKind.Run ? GetRunMoveRangeSquares(pc) : 2; // the neighbours on a diagonal lie 2 away at most
        if (budget > 0)
        {
            List<SquareCell> cells = Grid.GetCellsInRange(pc.GridPosition, budget);
            for (int i = 0; i < cells.Count; i++)
            {
                SquareCell cell = cells[i];
                if (cell == null || cell.Coords == pc.GridPosition)
                    continue;
                AoOPathResult line = FindFullRoundPath(pc, kind, cell.Coords, out _);
                if (line == null || line.Path == null || line.Path.Count == 0)
                    continue;
                cell.SetHighlight(HighlightType.Move);
                _highlightedCells.Add(cell);
            }
        }
        HighlightCharacterFootprint(pc, HighlightType.Selected);
    }

    /// <summary>The withdraw's turn-indicator text: double move, or speed for a Restricted Withdraw (PHB p.144).</summary>
    private static string WithdrawIndicator(CharacterController pc)
    {
        bool restricted = MovementService.WithdrawKindFor(pc) == MoveKind.RestrictedWithdraw;
        return "Withdraw: select destination (" + (restricted ? "Restricted Withdraw, up to your speed" : "double move")
            + ", leaving your starting space provokes no AoO from enemies you can see)";
    }

    public bool CanTakeFiveFootStep(CharacterController character)
    {
        return string.IsNullOrEmpty(GetFiveFootStepDisabledReason(character));
    }

    public string GetFiveFootStepDisabledReason(CharacterController character)
    {
        string reason = string.Empty;

        if (_movementService != null && _movementService.CanTake5FootStep(character, out reason))
            return string.Empty;

        if (_movementService != null)
            return reason;

        return "Movement service unavailable";
    }

    public void OnFiveFootStepButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "a 5-foot step"))
            return;

        string reason = GetFiveFootStepDisabledReason(pc);
        if (!string.IsNullOrEmpty(reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot take a 5-foot step: {reason}."));
            return;
        }

        CurrentSubPhase = PlayerSubPhase.TakingFiveFootStep;
        ShowFiveFootStepOptions(pc);
        CombatUI.SetActionButtonsVisible(false);
        CombatUI.SetTurnIndicator($"{pc.Stats.CharacterName} - Select 5-foot step destination (right-click/ESC to cancel)");
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{PartyLog.Who(pc)} prepares a 5-foot step."));
    }

    private void ShowFiveFootStepOptions(CharacterController pc)
    {
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();

        foreach (Vector2Int neighbor in SquareGridUtils.GetNeighbors(pc.GridPosition))
        {
            if (!IsValidFiveFootStepDestination(pc, neighbor))
                continue;

            SquareCell cell = Grid.GetCell(neighbor);
            if (cell == null) continue;

            cell.SetHighlight(HighlightType.FiveFootStep);
            _highlightedCells.Add(cell);
        }

        HighlightCharacterFootprint(pc, HighlightType.Selected);
    }

    private bool IsValidFiveFootStepDestination(CharacterController pc, Vector2Int destination)
    {
        if (_movementService != null)
            return _movementService.CanTake5FootStep(pc, destination);

        return false;
    }

    private void HandleFiveFootStepClick(CharacterController pc, SquareCell cell)
    {
        if (cell == null) return;

        if (cell.Coords == pc.GridPosition)
        {
            CancelFiveFootStepSelection();
            return;
        }

        if (!_highlightedCells.Contains(cell))
            return;

        bool success = ExecuteFiveFootStep(pc, cell, returnToActionChoices: !_isAwaitingFullAttackFiveFootStepSelection);

        if (_isAwaitingFullAttackFiveFootStepSelection)
        {
            if (success)
                _fullAttackFiveFootStepWasTaken = true;

            // A readied action that left the PC unable to act (combat basics step 16) ends the full attack (its routine then
            // ends the turn, DelayedEndActivePCTurn).
            _fullAttackFiveFootStepSelectionCancelled = !success || ReadyRules.TriggerActorStopped(pc);
            _isAwaitingFullAttackFiveFootStepSelection = false;
            CurrentSubPhase = PlayerSubPhase.Animating;
        }
    }

    private bool ExecuteFiveFootStep(CharacterController pc, SquareCell destination, bool returnToActionChoices = true)
    {
        if (pc == null || destination == null)
            return false;

        if (!IsValidFiveFootStepDestination(pc, destination.Coords))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Invalid 5-foot step destination."));
            return false;
        }

        // A chosen flight's step ends farther from every source, and cuts no fuller flight short (D15, batch 13 step 20).
        string flightRefusal = FlightRules.DestinationRefusal(pc, destination.Coords, shortMove: true);
        if (flightRefusal != null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", flightRefusal + "."));
            // The step is refused as a whole (nothing spent): the PC chooses again from its restricted menu.
            if (returnToActionChoices && pc.IsControllable && IsPlayerTurn)
                ShowActionChoices();
            return false;
        }

        Vector2Int oldPos = pc.GridPosition;

        // A readied action watching this creature move (T4; combat basics step 16, PHB p.160) fires before the step: one that
        // drops the creature, leaves it unable to act or stops it (knocked prone: the attack-of-opportunity test) or ends
        // the fight leaves the step untaken; a PC that can take no action more ends its turn (StopPcAfterReadiedInStep).
        ThreatSystem.MoverAoOSnapshot readyBefore = ThreatSystem.CaptureMoverState(pc);
        if (FireReadiedOnMovement(pc, entered: false).Fired > 0)
        {
            UpdateAllStatsUI();
            if (ApplyReadiedMovementStop(pc, readyBefore, new MovementAoOStepOutcome()))
            {
                StopPcAfterReadiedInStep(pc, returnToActionChoices);
                return false;
            }
        }

        // 5-foot step does NOT consume move/standard/full-round actions and does NOT provoke AoO.
        bool fiveFootStepSucceeded = _movementService != null
            ? _movementService.Execute5FootStep(pc, destination)
            : pc.FiveFootStep(destination);

        if (!fiveFootStepSucceeded)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} failed to take a 5-foot step."));
            return false;
        }

        Debug.Log($"[Movement] 5 foot step taken - blocking overrun for {pc.Stats.CharacterName}");
        Debug.Log($"[Movement] HasTakenFiveFootStep={pc.HasTakenFiveFootStep}");

        RefreshFlankedConditions();
        UpdateAllStatsUI();
        InvalidatePreviewThreats();

        CombatUI?.ShowCombatLog(CombatLogHelper.Damage("", $"{PartyLog.Who(pc)} takes a 5-foot step{PartyLog.Place(pc, $" ({oldPos.x},{oldPos.y} → {destination.Coords.x},{destination.Coords.y})")}."));
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "(No attacks of opportunity provoked)"));

        // The square stepped into (T1, T4; combat basics step 16): the readied actions watching it fire there; a PC that
        // can take no action more ends its turn.
        if (FireReadiedOnMovement(pc, entered: true).Fired > 0)
        {
            UpdateAllStatsUI();
            if (StopPcAfterReadiedInStep(pc, returnToActionChoices, showChoicesIfStillActing: false))
                return true;
        }

        if (returnToActionChoices && CurrentPhase != TurnPhase.CombatOver)
            ShowActionChoices();

        return true;
    }

    /// <summary>
    /// A 5-foot step after a readied action fired at it (combat basics step 16, ExecuteFiveFootStep; CORE-012): true when it
    /// takes the follow-up over. A fight that ended needs nothing more. A creature that can take no action more
    /// (ReadyRules.TriggerActorStopped) ends its turn when it is the PC acting through the UI (an AI or Scripted actor's
    /// turn routine reads its state itself). Otherwise, with <paramref name="showChoicesIfStillActing"/> (the step was
    /// stopped before it was taken), the PC chooses again from the action menu.
    /// </summary>
    private bool StopPcAfterReadiedInStep(CharacterController pc, bool returnToActionChoices, bool showChoicesIfStillActing = true)
    {
        if (CurrentPhase == TurnPhase.CombatOver)
            return true;
        bool uiTurn = returnToActionChoices && pc != null && pc.IsControllable && IsPlayerTurn && IsCurrentTurnOf(pc);
        if (ReadyRules.TriggerActorStopped(pc))
        {
            if (uiTurn)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("⛔", $"{PartyLog.Who(pc)} can take no more actions this turn."));
                EndActivePCTurn();
            }
            return true;
        }
        if (!showChoicesIfStillActing)
            return false;
        if (uiTurn)
        {
            Grid.ClearAllHighlights();
            _highlightedCells.Clear();
            ShowActionChoices();
        }
        return true;
    }

    private void CancelFiveFootStepSelection()
    {
        CharacterController pc = ActivePC;

        Grid.ClearAllHighlights();
        _highlightedCells.Clear();

        if (_isAwaitingFullAttackFiveFootStepSelection)
        {
            _fullAttackFiveFootStepSelectionCancelled = true;
            _fullAttackFiveFootStepWasTaken = false;
            _isAwaitingFullAttackFiveFootStepSelection = false;
            CurrentSubPhase = PlayerSubPhase.Animating;

            if (pc != null)
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{PartyLog.Who(pc)} skips 5-foot step."));
            return;
        }

        if (pc != null)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{PartyLog.Who(pc)} cancels 5-foot step."));

        ShowActionChoices();
    }

    public string GetDropProneDisabledReason(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return "No active character";

        if (character.HasCondition(CombatConditionType.Prone))
            return "Already prone";

        if (character.HasCondition(CombatConditionType.Pinned))
            return "Cannot drop prone while pinned";

        if (character.HasCondition(CombatConditionType.Grappled))
            return "Cannot drop prone while grappled";

        // Prone is lying on the ground (PHB p.311): a creature above it has no ground to drop to (batch 16 step 6 review;
        // a prone flier aloft would fall, DR13).
        if (character.ElevationFeet > 0)
            return "Cannot drop prone while above the ground";

        return string.Empty;
    }

    public string GetStandUpDisabledReason(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return "No active character";

        if (!character.HasCondition(CombatConditionType.Prone))
            return "Not prone";

        if (character.HasCondition(CombatConditionType.Pinned))
            return "Cannot stand up while pinned";

        if (character.HasCondition(CombatConditionType.Grappled))
            return "Cannot stand up while grappled";

        if (character.HasCondition(CombatConditionType.HideousLaughter))
            return "Cannot stand while laughing uncontrollably";

        // A 5-foot step bars only movement over a distance in the same round (PHB p.144); standing up is a move action
        // that moves no distance (PHB p.143, Table 8-2 p.141), so it stays legal after one (combat basics step 12, CMB-223).

        if (!character.Actions.HasMoveAction && !character.Actions.CanConvertStandardToMove)
            return "No move action available";

        return string.Empty;
    }

    public string GetCrawlDisabledReason(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return "No active character";

        if (!character.HasCondition(CombatConditionType.Prone))
            return "Must be prone";

        if (character.HasCondition(CombatConditionType.Pinned))
            return "Cannot crawl while pinned";

        if (character.HasCondition(CombatConditionType.Grappled))
            return "Cannot crawl while grappled";

        if (character.HasTakenFiveFootStep)
            return "Cannot crawl after taking a 5-foot step";

        if (!character.Actions.HasMoveAction && !character.Actions.CanConvertStandardToMove)
            return "No move action available";

        bool hasDestination = false;
        foreach (var neighbor in SquareGridUtils.GetNeighbors(character.GridPosition))
        {
            if (IsValidCrawlDestination(character, neighbor))
            {
                hasDestination = true;
                break;
            }
        }

        if (!hasDestination)
            return "No valid adjacent square";

        return string.Empty;
    }

    /// <summary>
    /// The PC's Drop Prone button: the catalog's drop-prone entry through RunPlayerAction (batch 13 step 12, D5; the
    /// shared executor, DropProneActionExecutor, refuses and logs as the button did, and the runner shows the panel).
    /// </summary>
    public void OnDropProneButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "dropping prone"))
            return;

        RunPlayerAction(ActionContext.For(ActionIds.DropProne, pc, ActorSource.Ui));
    }

    public void OnStandUpButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "standing up"))
            return;

        string reason = GetStandUpDisabledReason(pc);
        if (!string.IsNullOrEmpty(reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot stand up: {reason}."));
            return;
        }

        List<CharacterController> threateners = ThreatSystem.GetStandUpAoOProvokers(pc, GetAllCharacters());

        if (threateners.Count == 0)
        {
            StartCoroutine(ResolveStandUp(pc, threateners));
            return;
        }

        ShowAoOActionConfirmation(new AoOProvokingActionInfo
        {
            ActionType = AoOProvokingAction.StandFromProne,
            ActionName = "STAND UP",
            ActionDescription = "Stand from prone",
            Actor = pc,
            ThreateningEnemies = threateners,
            OnProceed = () => StartCoroutine(ResolveStandUp(pc, threateners)),
            OnCancel = ShowActionChoices
        });
    }

    public void OnCrawlButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "crawling"))
            return;

        string reason = GetCrawlDisabledReason(pc);
        if (!string.IsNullOrEmpty(reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot crawl: {reason}."));
            return;
        }

        CurrentSubPhase = PlayerSubPhase.Crawling;
        ShowCrawlOptions(pc);
        CombatUI.SetActionButtonsVisible(false);
        CombatUI.SetTurnIndicator($"{pc.Stats.CharacterName} - Select crawl destination (right-click/ESC to cancel)");
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{PartyLog.Who(pc)} prepares to crawl (5 ft, provokes AoO)."));
    }

    private IEnumerator ResolveStandUp(CharacterController pc, List<CharacterController> threateners = null)
    {
        if (pc == null || pc.Stats == null)
            yield break;

        CurrentSubPhase = PlayerSubPhase.Animating;

        var outcome = new StandUpOutcome();
        yield return StartCoroutine(ResolveStandUpFromProne(pc, threateners, 0.8f, outcome));

        if (outcome.Incapacitated)
        {
            EndActivePCTurn();
            yield break;
        }

        ShowActionChoices();
    }

    /// <summary>What happened when a creature tried to stand up from prone.</summary>
    private sealed class StandUpOutcome
    {
        public bool StoodUp;
        public bool Incapacitated;
    }

    /// <summary>
    /// Stands a prone creature up, for PCs and NPCs alike (PHB p.143 and Table 8-2, CMB-074).
    /// It spends the move action (or the standard action converted to a move), then every
    /// threatening enemy that can still make an AoO gets one
    /// (<see cref="ThreatSystem.GetStandUpAoOProvokers"/>). The creature stands unless an AoO
    /// incapacitates it or holds it down (newly grappled, pinned, paralyzed or otherwise
    /// unable to move). Standing up is not movement, so Mobility (PHB p.98) gives no AC bonus here.
    /// The caller has already checked <see cref="GetStandUpDisabledReason"/>.
    /// </summary>
    private IEnumerator ResolveStandUpFromProne(
        CharacterController actor,
        List<CharacterController> threateners,
        float secondsAfterEachAoO,
        StandUpOutcome outcome)
    {
        outcome.StoodUp = false;
        outcome.Incapacitated = false;
        if (actor == null || actor.Stats == null)
        {
            outcome.Incapacitated = true;
            yield break;
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{PartyLog.Who(actor)} attempts to stand up..."));
        ConsumeMoveAction(actor);

        // Dead, unconscious or dying stops the attempt. A creature left at exactly 0 HP is
        // disabled, not helpless, so it still completes the move action it has already spent.
        bool IsDroppedWhileStanding() => actor.IsDead || actor.Stats.IsDead || actor.IsUnconscious || actor.Stats.CurrentHP < 0;

        // An AoO that paralyzes, pins or grapples the creature (or otherwise stops it moving)
        // interrupts the stand-up like it interrupts movement (PHB p.137): it stays prone.
        bool wasMovementBlocked = actor.Stats.MovementBlockedByCondition;
        bool wasHeld = actor.HasCondition(CombatConditionType.Grappled) || actor.HasCondition(CombatConditionType.Pinned);
        bool IsHeldDownByAoO() =>
            (!wasMovementBlocked && actor.Stats.MovementBlockedByCondition)
            || (!wasHeld && (actor.HasCondition(CombatConditionType.Grappled) || actor.HasCondition(CombatConditionType.Pinned)));

        if (threateners == null)
            threateners = ThreatSystem.GetStandUpAoOProvokers(actor, GetAllCharacters());

        if (threateners.Count > 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "Standing up provokes attacks of opportunity!"));

            foreach (var enemy in threateners)
            {
                if (IsDroppedWhileStanding()) break;
                if (enemy == null || enemy.Stats == null || enemy.Stats.IsDead || !ThreatSystem.CanMakeAoOAgainst(enemy, actor)) continue;

                CombatResult aooResult = ThreatSystem.ExecuteAoO(enemy, actor, trigger: "standup");
                if (aooResult == null)
                    continue;

                CombatUI?.ShowCombatLog(CombatLogHelper.Buff("⚔", $"AoO (standing up): {aooResult.GetDetailedSummary()}"));
                UpdateAllStatsUI();


                yield return CombatPacing.Wait(secondsAfterEachAoO);
            }
        }
        else
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "(No enemies threaten - no attacks of opportunity)"));
        }

        if (IsDroppedWhileStanding())
        {
            outcome.Incapacitated = true;
            CombatUI?.ShowCombatLog(CombatLogHelper.Death("", $"{PartyLog.Who(actor)} was struck down while trying to stand up!"));
            UpdateAllStatsUI();
            yield break;
        }

        if (IsHeldDownByAoO())
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(actor)} is held down by the attack and stays prone."));
            RefreshFlankedConditions();
            UpdateAllStatsUI();
            InvalidatePreviewThreats();
            yield break;
        }

        if (actor.RemoveCondition(CombatConditionType.Prone))
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{PartyLog.Who(actor)} stands up."));
        outcome.StoodUp = !actor.HasCondition(CombatConditionType.Prone);

        RefreshFlankedConditions();
        UpdateAllStatsUI();
        InvalidatePreviewThreats();
    }

    /// <summary>
    /// AI stand-up step (CMB-074): a prone NPC that is allowed to stand up does so through the
    /// same resolution as the PC Stand Up button. Leaves the NPC prone when standing is not
    /// allowed (pinned, grappled, laughing, no move action left); it then cannot move, because
    /// <see cref="GetCurrentMoveRangeSquares"/> is zero while prone. Callers re-check the NPC's
    /// HP afterwards, because an AoO can drop it.
    /// </summary>
    public IEnumerator TryStandUpFromProneForAI(CharacterController npc)
    {
        if (npc == null || npc.Stats == null || !npc.HasCondition(CombatConditionType.Prone))
            yield break;

        // Through the catalog's stand-up entry (batch 13 step 6): ActionCore_StandUp applies the same gate (the AI's
        // "stays prone" line, nothing spent) and runs ResolveStandUpFromProne with the AI's 0.5 s AoO wait.
        yield return StartCoroutine(RunAIActionInline(ActionContext.For(ActionIds.StandUp, npc, ActorSource.AI), new ActionOutcome()));
    }

    /// <summary>The AI's line when it may not stand up (TryStandUpFromProneForAI and the catalog's stand-up entry).</summary>
    private void LogStaysProne(CharacterController npc, string reason)
        => CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(npc)} stays prone ({reason})."));

    private void ShowCrawlOptions(CharacterController pc)
    {
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();

        foreach (Vector2Int neighbor in SquareGridUtils.GetNeighbors(pc.GridPosition))
        {
            if (!IsValidCrawlDestination(pc, neighbor))
                continue;

            SquareCell cell = Grid.GetCell(neighbor);
            if (cell == null) continue;

            cell.SetHighlight(HighlightType.Move);
            _highlightedCells.Add(cell);
        }

        HighlightCharacterFootprint(pc, HighlightType.Selected);
    }

    private bool IsValidCrawlDestination(CharacterController pc, Vector2Int destination)
    {
        if (pc == null)
            return false;

        if (_movementService == null)
            return false;

        // Crawl is an adjacent 5-ft movement while prone; destination occupancy/terrain constraints mirror step movement,
        // but crawl itself has separate condition rules validated by GetCrawlDisabledReason.
        return _movementService.IsValidAdjacentStepDestination(pc, destination, disallowDifficultTerrain: true);
    }

    /// <summary>
    /// The PC's crawl square: the catalog's crawl entry through RunPlayerAction (batch 13 step 12, D5): the shared
    /// executor (CrawlActionExecutor, GameManager.ActionCore_Crawl) pays the move action, takes the movement attacks of
    /// opportunity and crawls; the runner shows the panel, or ends the turn of a PC an attack dropped.
    /// </summary>
    private void HandleCrawlClick(CharacterController pc, SquareCell cell)
    {
        if (pc == null || cell == null) return;

        if (cell.Coords == pc.GridPosition)
        {
            CancelCrawlSelection();
            return;
        }

        if (!_highlightedCells.Contains(cell))
            return;

        ActionContext crawl = ActionContext.For(ActionIds.Crawl, pc, ActorSource.Ui);
        crawl.Cell = cell.Coords;
        RunPlayerAction(crawl);
    }

    private void CancelCrawlSelection()
    {
        CharacterController pc = ActivePC;

        Grid.ClearAllHighlights();
        _highlightedCells.Clear();

        if (pc != null)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{PartyLog.Who(pc)} cancels crawl."));

        ShowActionChoices();
    }

    private static void ConsumeMoveAction(CharacterController character)
    {
        if (character == null) return;

        if (character.Actions.HasMoveAction)
            character.Actions.UseMoveAction();
        else if (character.Actions.CanConvertStandardToMove)
            character.Actions.ConvertStandardToMove();
    }

    /// <summary>
    /// Whether <paramref name="character"/> may reload its main weapon now, and the load's action type: the shared reload
    /// rule (ReloadRules.Check, batch 13 step 12, D4) that the reload executor, the PC panel and the AI attack guard read.
    /// </summary>
    public bool CanReloadEquippedWeapon(CharacterController character, out string reason, out ReloadActionType reloadAction)
        => ReloadRules.Check(character, out reason, out reloadAction);

    /// <summary>
    /// The AI's reload of an unloaded crossbow (AiOutOfReach: an unloaded crossbow the attack guard refuses, a heavy one
    /// whose full-round reload leaves no shot this turn included): the catalog's reload entry through RunAIAction (batch 13
    /// step 12, D4: the load's action by the weapon and Rapid Reload, the attacks of opportunity it provokes). Nothing is
    /// run, and <paramref name="outcome"/> stays not performed, when the main weapon needs no reload.
    /// </summary>
    internal IEnumerator TryReloadEquippedWeaponForAI(CharacterController npc, ActionOutcome outcome)
    {
        ItemData weapon = npc != null ? npc.GetEquippedMainWeapon() : null;
        if (weapon == null || !weapon.RequiresReload || weapon.IsLoaded)
            yield break;
        yield return RunAIAction(ActionContext.For(ActionIds.Reload, npc, ActorSource.AI), outcome ?? new ActionOutcome());
    }

    /// <summary>
    /// The PC's Reload button: the catalog's reload entry through RunPlayerAction (batch 13 step 12, D4): the shared
    /// executor (ReloadActionExecutor) asks the attack-of-opportunity prompt when foes threaten, pays the load and takes
    /// the attacks; the runner shows its refusal or the panel.
    /// </summary>
    public void OnReloadButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "reloading"))
            return;

        RunPlayerAction(ActionContext.For(ActionIds.Reload, pc, ActorSource.Ui));
    }


    public void OnAttackButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null)
            return;

        Debug.Log("[Attack][Melee] Melee attack button pressed");
        Debug.Log($"[Attack][Sequence] isInSequence: {_isInAttackSequence}");
        Debug.Log($"[Attack][Sequence] attacksUsed: {pc.ProgressiveAttackPool.MainHandStepsUsed}");
        Debug.Log($"[Attack][DualWield] choiceMade: {_dualWieldingChoiceMade}");
        Debug.Log($"[Attack][DualWield] isDualWielding: {_isDualWielding}");

        if (RedirectPinnedCharacterToGrappleMenu(pc, "attacks"))
            return;

        if (IsActionBlockedByFlight(pc, ActionIds.Attack, "attacks"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (!CanAttack(pc))
        {
            Debug.Log($"[Attack][Melee] Attack denied actor={pc.Stats.CharacterName} hasStandard={pc.Actions.HasStandardAction} inSequence={_isInAttackSequence}");
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (!pc.CanAttackWithEquippedWeapon(out string cannotAttackReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot attack: {cannotAttackReason}"));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        bool isFirstMainHandAttack = !_isInAttackSequence && pc.ProgressiveAttackPool.MainHandStepsUsed == 0;
        if (isFirstMainHandAttack && !_dualWieldingChoiceMade && NeedsDualWieldingPrompt(pc))
        {
            Debug.Log("[Attack][DualWield] Showing dual wielding prompt before first main-hand attack.");
            _pendingAttackType = AttackType.Melee;
            ShowDualWieldingPrompt(pc);
            return;
        }

        ClearPendingNaturalAttackSelection();
        _pendingDefensiveAttackSelection = false;
        EndUnusedFightingDefensively(pc);

        if (!_isInAttackSequence)
        {
            Debug.Log("[Attack][Sequence] Starting new sequence with melee");
            StartAttackSequence(pc, AttackType.Melee);
        }
        else
        {
            Debug.Log("[Attack][Sequence] Continuing sequence with melee");
            ContinueAttackSequence(pc, AttackType.Melee);
        }
    }

    private void SetPendingNaturalAttackSelection(int naturalAttackSequenceIndex, bool isHasteExtraAttack = false)
    {
        _pendingNaturalAttackSequenceIndex = Mathf.Max(0, naturalAttackSequenceIndex);
        _pendingNaturalAttackIsHasteExtra = isHasteExtraAttack;
    }

    private void ClearPendingNaturalAttackSelection()
    {
        _pendingNaturalAttackSequenceIndex = -1;
        _pendingNaturalAttackIsHasteExtra = false;
    }

    private bool HasPendingNaturalAttackSelection()
    {
        return _pendingNaturalAttackSequenceIndex >= 0;
    }

    public void OnNaturalAttackButtonPressed(int naturalAttackSequenceIndex, string naturalAttackLabel)
    {
        CharacterController pc = ActivePC;
        if (pc == null)
            return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "attacks"))
            return;

        if (IsActionBlockedByFlight(pc, ActionIds.Attack, "attacks"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (pc.Stats == null || !pc.Stats.HasNaturalAttacks || pc.GetEquippedMainWeapon() != null)
        {
            string pcName = pc.Stats != null ? pc.Stats.CharacterName : "Character";
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc, pcName)} cannot use a natural-weapon attack option right now."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        // A natural attack uses one step of the creature's natural-attack ladder, which maneuvers
        // that replace an attack share (PHB p.141 Table 8-2 note 7, p.143).
        if (!pc.CanCommitAttack(AttackStepKind.NaturalSequence, out string naturalPayReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot make a natural attack: {naturalPayReason}."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (!HasRemainingNaturalAttacks(pc))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no natural attacks remaining this turn."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        string resolvedLabel = string.IsNullOrWhiteSpace(naturalAttackLabel) ? "Natural attack" : naturalAttackLabel;

        // A natural attack already used this turn is offered again for Haste's extra attack, at that
        // attack's normal bonus (PHB p.239; owner decision 2026-10-07, CMB-106).
        bool isHasteExtraAttack = IsHasteExtraNaturalAttackOption(pc, naturalAttackSequenceIndex);
        int resolvedSequenceIndex = isHasteExtraAttack
            ? naturalAttackSequenceIndex
            : ResolveNextAvailableNaturalAttackSequenceIndex(pc, naturalAttackSequenceIndex, resolvedLabel);
        if (resolvedSequenceIndex < 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no {resolvedLabel} attack remaining this turn."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        _pendingDefensiveAttackSelection = false;
        EndUnusedFightingDefensively(pc);
        EndAttackSequence();
        if (isHasteExtraAttack)
            resolvedLabel += " (Haste)";
        SetPendingNaturalAttackSelection(resolvedSequenceIndex, isHasteExtraAttack);

        _pendingAttackMode = PendingAttackMode.Single;
        _currentAttackType = AttackType.Melee;
        CurrentSubPhase = PlayerSubPhase.SelectingAttackTarget;
        ShowAttackTargets(pc);
        CombatUI?.SetTurnIndicator($"ATTACK ({resolvedLabel}): Click an enemy to attack!{_unseenAttackText}");
    }

    /// <summary>
    /// Chooser for natural-attack options that do not fit on the two attack buttons (ActionButtonPanel):
    /// every option is pressed as its own natural-attack button would be (OnNaturalAttackButtonPressed),
    /// so a used attack offered again is Haste's extra attack with that weapon (PHB p.239; owner
    /// decision 2026-10-07, CMB-106). Cancel returns to the action menu.
    /// </summary>
    public void ShowNaturalAttackOptionMenu(List<int> sequenceIndices, List<string> attackNames, List<string> optionLabels)
    {
        CharacterController pc = ActivePC;
        if (pc == null || CombatUI == null || sequenceIndices == null || attackNames == null || optionLabels == null
            || sequenceIndices.Count == 0 || sequenceIndices.Count != attackNames.Count || sequenceIndices.Count != optionLabels.Count)
            return;

        CurrentSubPhase = PlayerSubPhase.Animating;
        CombatUI.ShowSpecialStyleSelectionMenu(
            menuName: "NaturalAttackMenu",
            optionLabels: optionLabels,
            optionEnabledStates: null,
            onSelect: selectedIndex =>
            {
                if (selectedIndex < 0 || selectedIndex >= sequenceIndices.Count)
                {
                    ShowActionChoices();
                    return;
                }

                CurrentSubPhase = PlayerSubPhase.ChoosingAction;
                OnNaturalAttackButtonPressed(sequenceIndices[selectedIndex], attackNames[selectedIndex]);
            },
            onCancel: ShowActionChoices);
    }

    /// <summary>Menu name of the Haste natural-attack chooser (<see cref="PromptHasteNaturalAttackChoice"/>).</summary>
    public const string HasteNaturalAttackMenuName = "HasteNaturalAttackMenu";

    /// <summary>
    /// The natural attacks a creature may make Haste's extra natural attack with: one per natural-attack name (the
    /// first sequence index of that name), in sequence order, as the natural-attack buttons offer them (CMB-106).
    /// </summary>
    public List<int> GetHasteNaturalAttackChoiceIndices(CharacterController actor)
    {
        var indices = new List<int>();
        if (actor == null || actor.Stats == null)
            return indices;

        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count = actor.Stats.GetTotalNaturalAttackCount();
        for (int i = 0; i < count; i++)
        {
            NaturalAttackDefinition natural = actor.Stats.GetNaturalAttackAtSequenceIndex(i);
            if (natural == null)
                continue;
            string name = string.IsNullOrWhiteSpace(natural.Name) ? "Natural attack" : natural.Name.Trim();
            if (seenNames.Add(name))
                indices.Add(i);
        }

        return indices;
    }

    /// <summary>
    /// PC choice of the natural attack that makes Haste's extra natural attack on the Full Attack button and on a
    /// pounce (PHB p.239; owner decision 2026-10-07, CMB-106: the attacker chooses; CMB-124). Opens the same chooser
    /// the natural-attack buttons use (CombatUI.ShowSpecialStyleSelectionMenu, labels from
    /// ActionButtonPanel.BuildNaturalAttackChooserLabel), kept visible while the action buttons are hidden for the
    /// attack, and waits for the pick. <paramref name="labelBonusOffset"/> is added to each label's bonus for a
    /// situational modifier the attack will roll with but the stats do not hold yet (the pounce's charge +2, PHB p.154).
    /// Cancel, a menu closed without an answer, or a creature with a single natural-attack type resolve to
    /// <see cref="CharacterController.GetDefaultHasteNaturalAttackIndex"/> (highest bonus, then average damage) or the
    /// only option. A creature not under player control gets the AI's own choice
    /// (<see cref="ChooseHasteNaturalAttackIndexForAI"/>, riders included), as on the NPC paths.
    /// The turn indicator is restored once the choice is made. <paramref name="onResolved"/> gets a natural-sequence index.
    /// </summary>
    internal IEnumerator PromptHasteNaturalAttackChoice(CharacterController attacker, CharacterController target,
        Action<int> onResolved, int labelBonusOffset = 0)
    {
        if (attacker == null || attacker.Stats == null || !attacker.CanUseHasteExtraNaturalAttack())
        {
            onResolved?.Invoke(attacker != null ? attacker.GetDefaultHasteNaturalAttackIndex() : -1);
            yield break;
        }

        if (!attacker.IsControllable)
        {
            onResolved?.Invoke(ChooseHasteNaturalAttackIndexForAI(attacker, target));
            yield break;
        }

        int fallback = attacker.GetDefaultHasteNaturalAttackIndex();
        List<int> indices = GetHasteNaturalAttackChoiceIndices(attacker);
        if (CombatUI == null || indices.Count < 2)
        {
            onResolved?.Invoke(indices.Count == 1 ? indices[0] : fallback);
            yield break;
        }

        var labels = new List<string>(indices.Count);
        for (int i = 0; i < indices.Count; i++)
        {
            NaturalAttackDefinition natural = attacker.Stats.GetNaturalAttackAtSequenceIndex(indices[i]);
            labels.Add(ActionButtonPanel.BuildNaturalAttackChooserLabel(natural.Name, natural.IsPrimary,
                attacker.Stats.GetNaturalAttackBonus(natural) + labelBonusOffset, isHasteExtra: true));
        }

        bool resolved = false;
        bool cancelled = false;
        int chosen = fallback;

        CurrentSubPhase = PlayerSubPhase.Animating;
        CombatUI.ShowSpecialStyleSelectionMenu(
            menuName: HasteNaturalAttackMenuName,
            optionLabels: labels,
            optionEnabledStates: null,
            onSelect: selectedIndex =>
            {
                if (selectedIndex >= 0 && selectedIndex < indices.Count)
                    chosen = indices[selectedIndex];
                else
                    cancelled = true;
                resolved = true;
            },
            onCancel: () =>
            {
                cancelled = true;
                resolved = true;
            },
            showWhileActionPanelHidden: true);

        string previousIndicator = null;
        bool indicatorChanged = false;
        if (!resolved)
        {
            CombatUI.ShowCombatLog(CombatLogHelper.Info("⚡", $"{PartyLog.Who(attacker)}: choose the natural attack for Haste's extra attack (Cancel: the default)."));
            previousIndicator = CombatUI.TurnIndicatorText != null ? CombatUI.TurnIndicatorText.text : null;
            CombatUI.SetTurnIndicator("HASTE: Choose the natural attack for the extra attack | Cancel: default");
            indicatorChanged = true;
        }

        // A menu closed by something else (ShowActionChoices hides it) counts as Cancel.
        while (!resolved && CombatUI != null && CombatUI.IsSpecialStyleSelectionMenuOpen())
            yield return null;

        // The prompt no longer waits for input: put back the line it replaced.
        if (indicatorChanged && previousIndicator != null)
            CombatUI?.SetTurnIndicator(previousIndicator);

        if (!resolved || cancelled)
        {
            chosen = fallback;
            NaturalAttackDefinition fallbackAttack = fallback >= 0 ? attacker.Stats.GetNaturalAttackAtSequenceIndex(fallback) : null;
            if (fallbackAttack != null)
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{PartyLog.Who(attacker)} makes Haste's extra attack with the default natural attack ({fallbackAttack.Name})."));
        }

        onResolved?.Invoke(chosen);
    }

    public void OnThrownAttackButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null)
            return;

        Debug.Log("[Attack][Thrown] Thrown attack button pressed");
        Debug.Log($"[Attack][Sequence] isInSequence: {_isInAttackSequence}");
        Debug.Log($"[Attack][Sequence] attacksUsed: {pc.ProgressiveAttackPool.MainHandStepsUsed}");
        Debug.Log($"[Attack][DualWield] choiceMade: {_dualWieldingChoiceMade}");
        Debug.Log($"[Attack][DualWield] isDualWielding: {_isDualWielding}");

        if (RedirectPinnedCharacterToGrappleMenu(pc, "thrown attacks"))
            return;

        if (IsActionBlockedByFlight(pc, ActionIds.Attack, "thrown attacks"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (!CanThrowWeapon(pc))
        {
            Debug.Log($"[Attack][Thrown] Attack denied actor={pc.Stats.CharacterName} hasStandard={pc.Actions.HasStandardAction} hasMove={pc.Actions.HasMoveAction} inSequence={_isInAttackSequence}");
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        bool isFirstMainHandAttack = !_isInAttackSequence && pc.ProgressiveAttackPool.MainHandStepsUsed == 0;
        if (isFirstMainHandAttack && !_dualWieldingChoiceMade && NeedsDualWieldingPrompt(pc))
        {
            Debug.Log("[Attack][DualWield] Showing dual wielding prompt for thrown attack");
            _pendingAttackType = AttackType.Thrown;
            ShowDualWieldingPrompt(pc);
            return;
        }

        ClearPendingNaturalAttackSelection();
        _pendingDefensiveAttackSelection = false;
        EndUnusedFightingDefensively(pc);

        if (!_isInAttackSequence)
        {
            Debug.Log("[Attack][Sequence] Starting new sequence with thrown");
            StartAttackSequence(pc, AttackType.Thrown);
        }
        else
        {
            Debug.Log("[Attack][Sequence] Continuing sequence with thrown");
            ContinueAttackSequence(pc, AttackType.Thrown);
        }
    }

    private bool NeedsDualWieldingPrompt(CharacterController attacker)
    {
        if (attacker == null)
            return false;

        ItemData mainHandWeapon = attacker.GetEquippedMainWeapon();
        ItemData offHandWeapon = attacker.GetOffHandAttackWeapon();

        // A flurry of blows has no off-hand attacks (PHB p.40; CharacterController.CanCommitAttack refuses them).
        if (attacker.IsUsingFlurryOfBlows)
            return false;

        bool isTwoHanding = attacker.IsTwoHanding();
        bool hasMainHandWeapon = mainHandWeapon != null;
        bool hasOffHandWeapon = offHandWeapon != null;
        bool needsPrompt = !isTwoHanding && hasMainHandWeapon && hasOffHandWeapon;

        Debug.Log($"[Attack][DualWield] hasMainHandWeapon: {hasMainHandWeapon} ({mainHandWeapon?.Name ?? "none"})");
        Debug.Log($"[Attack][DualWield] hasOffHandWeapon: {hasOffHandWeapon} ({offHandWeapon?.Name ?? "none"})");
        Debug.Log($"[Attack][DualWield] isTwoHanding: {isTwoHanding}");
        Debug.Log($"[Attack][DualWield] needsPrompt: {needsPrompt}");

        return needsPrompt;
    }

    private void ShowDualWieldingPrompt(CharacterController attacker)
    {
        if (attacker == null)
            return;

        string message = "You have weapons in both hands.\nDo you want to dual wield?\n\n"
            + "Yes: Apply dual-wield penalties, off-hand attack available\n"
            + "No: No penalties, off-hand attack unavailable this round";

        CombatUI?.ShowConfirmationDialog(
            title: "Dual wield?",
            message: message,
            confirmLabel: "Yes",
            cancelLabel: "No",
            onConfirm: () => OnDualWieldingChoiceSelected(attacker, true),
            onCancel: () => OnDualWieldingChoiceSelected(attacker, false));
    }

    private void ApplyDualWieldingChoiceState(CharacterController attacker, bool dualWield, string contextTag)
    {
        if (attacker == null)
            return;

        Debug.Log($"=== DUAL WIELD PROMPT [{contextTag}] ===");
        Debug.Log($"[{contextTag}][DualWield] Choice selected: {(dualWield ? "Yes" : "No")}");

        _dualWieldingChoiceMade = true;

        if (dualWield)
        {
            _isDualWielding = true;
            CalculateDualWieldingPenalties(attacker);

            _offHandAttackAvailableThisTurn = attacker.HasOffHandWeaponEquipped();
            _offHandAttackUsedThisTurn = false;

            Debug.Log($"[{contextTag}][DualWield] Dual wielding enabled");
            Debug.Log($"[{contextTag}][DualWield] Off-hand attack available this turn: {_offHandAttackAvailableThisTurn}");
            Debug.Log($"[{contextTag}][DualWield] Main hand penalty: {_mainHandPenalty}");
            Debug.Log($"[{contextTag}][DualWield] Off-hand penalty: {_offHandPenalty}");

            CombatUI?.ShowCombatLog(CombatLogHelper.Buff("⚔", $"{PartyLog.Who(attacker)} dual wields (Main hand penalty: {_mainHandPenalty}, Off-hand penalty: {_offHandPenalty})."));
        }
        else
        {
            _isDualWielding = false;
            _mainHandPenalty = 0;
            _offHandPenalty = 0;

            _offHandAttackAvailableThisTurn = false;
            _offHandAttackUsedThisTurn = false;

            Debug.Log($"[{contextTag}][DualWield] Dual wielding disabled");
            Debug.Log($"[{contextTag}][DualWield] Off-hand attack available this turn: false");

            CombatUI?.ShowCombatLog(CombatLogHelper.Buff("⚔", $"{PartyLog.Who(attacker)} fights with main hand only (no dual-wield penalties). Off-hand attack disabled for this round."));
        }

        Debug.Log($"[{contextTag}][DualWield] Choice: {(dualWield ? "Yes" : "No")}");
        Debug.Log($"[{contextTag}][OffHand] _offHandAttackAvailableThisTurn: {_offHandAttackAvailableThisTurn}");
        Debug.Log($"[{contextTag}][OffHand] _offHandAttackUsedThisTurn: {_offHandAttackUsedThisTurn}");
    }

    private void OnDualWieldingChoiceSelected(CharacterController attacker, bool dualWield)
    {
        if (attacker == null)
            return;

        ApplyDualWieldingChoiceState(attacker, dualWield, "Attack");

        _pendingDefensiveAttackSelection = false;
        attacker.SetFightingDefensively(false);
        Debug.Log($"[Attack][DualWield] Continuing with pending attack type: {_pendingAttackType}");
        StartAttackSequence(attacker, _pendingAttackType);
    }


    private void CalculateDualWieldingPenalties(CharacterController attacker)
    {
        Debug.Log("[DualWield] Calculating penalties");

        if (attacker == null)
        {
            _mainHandPenalty = 0;
            _offHandPenalty = 0;
            Debug.Log("[DualWield] No attacker. Penalties reset to 0/0.");
            return;
        }

        ItemData mainWeapon = attacker.GetDualWieldMainWeapon();
        ItemData offWeapon = attacker.GetDualWieldOffHandWeapon();
        bool hasTWF = attacker.Stats != null && attacker.Stats.HasFeat("Two-Weapon Fighting");
        bool lightOffHand = attacker.IsOffHandWeaponLight();

        (int mainPenalty, int offPenalty) = attacker.Stats != null
            ? FeatManager.GetTWFPenalties(attacker.Stats, lightOffHand)
            : (lightOffHand ? (-4, -8) : (-6, -10));
        _mainHandPenalty = mainPenalty;
        _offHandPenalty = offPenalty;

        string mainType = (mainWeapon != null && (mainWeapon.IsLightWeapon || mainWeapon.WeaponSize == WeaponSizeCategory.Light)) ? SpellNames.LIGHT : "normal";
        string offType = lightOffHand ? SpellNames.LIGHT : "normal";

        Debug.Log($"[DualWield] Main hand weapon: {mainWeapon?.Name ?? "None"} ({mainType})");
        Debug.Log($"[DualWield] Off-hand weapon: {offWeapon?.Name ?? "None"} ({offType})");
        Debug.Log($"[DualWield] TWF feat: {hasTWF}");
        Debug.Log($"[DualWield] Light off-hand: {lightOffHand}");
        Debug.Log($"[DualWield] Penalties: Main {_mainHandPenalty}, Off-hand {_offHandPenalty}");
    }

    public void OnOffHandAttackButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null)
            return;

        Debug.Log("[Attack][OffHand] Off-hand attack button pressed");
        Debug.Log($"[Attack][OffHand] used={_offHandAttackUsedThisTurn} inSequence={_isInAttackSequence} attacksUsed={pc.ProgressiveAttackPool.MainHandStepsUsed}");

        if (RedirectPinnedCharacterToGrappleMenu(pc, "off-hand attacks"))
            return;

        if (IsActionBlockedByFlight(pc, ActionIds.Attack, "off-hand attacks"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (!CanUseOffHandAttackOption(pc))
        {
            Debug.Log($"[Attack][OffHand] Attack denied actor={pc.Stats.CharacterName} hasStandard={pc.Actions.HasStandardAction} hasMove={pc.Actions.HasMoveAction} inSequence={_isInAttackSequence} offHandUsed={_offHandAttackUsedThisTurn}");
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        ItemData offHandWeapon = pc.GetOffHandAttackWeapon();
        if (offHandWeapon == null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no valid off-hand weapon."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (!pc.CanAttackWithWeapon(offHandWeapon, out string cannotAttackReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot off-hand attack: {cannotAttackReason}"));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        ClearPendingNaturalAttackSelection();
        _pendingDefensiveAttackSelection = false;
        EndUnusedFightingDefensively(pc);

        // If off-hand is the first attack this turn, auto-enable dual wielding.
        if (!_dualWieldingChoiceMade)
        {
            Debug.Log("[Attack][OffHand] First attack is off-hand, automatically enabling dual wielding.");
            _dualWieldingChoiceMade = true;
            _isDualWielding = true;
            CalculateDualWieldingPenalties(pc);
            _offHandAttackAvailableThisTurn = true;
            _offHandAttackUsedThisTurn = false;
            Debug.Log("[OffHand] Off-hand attack available this turn: true");
            CombatUI?.ShowCombatLog(CombatLogHelper.Buff("⚔", $"{PartyLog.Who(pc)} dual wields (Main hand penalty: {_mainHandPenalty}, Off-hand penalty: {_offHandPenalty})."));
        }

        // NOTE: Do not consume standard action yet. We consume only after a valid target is selected
        // so cancelling target selection does not spend the off-hand attack.
        if (_isInAttackSequence)
            Debug.Log("[Attack][OffHand] Executing during iterative sequence; no additional action cost.");

        int baseBab = pc.Stats != null ? pc.Stats.BaseAttackBonus : 0;
        int offHandPenalty = _isDualWielding ? _offHandPenalty : 0;
        _currentOffHandBAB = baseBab + offHandPenalty;
        _currentOffHandWeapon = offHandWeapon;

        Debug.Log($"[Attack][OffHand] weapon={offHandWeapon.Name} baseBAB={baseBab} penalty={offHandPenalty} attackBAB={_currentOffHandBAB}");

        BeginOffHandTargetSelection(pc, AttackType.Melee);
    }

    public void OnOffHandThrownAttackButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null)
            return;

        Debug.Log("[Attack][OffHand][Thrown] Off-hand thrown attack button pressed");
        Debug.Log($"[Attack][OffHand][Thrown] offHandUsed={_offHandAttackUsedThisTurn} inSequence={_isInAttackSequence} mainHandAttacksUsed={pc.ProgressiveAttackPool.MainHandStepsUsed}");

        if (RedirectPinnedCharacterToGrappleMenu(pc, "off-hand thrown attacks"))
            return;

        if (IsActionBlockedByFlight(pc, ActionIds.Attack, "off-hand thrown attacks"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (!CanUseOffHandThrownAttackOption(pc))
        {
            Debug.Log($"[Attack][OffHand][Thrown] Attack denied actor={pc.Stats.CharacterName} hasStandard={pc.Actions.HasStandardAction} hasMove={pc.Actions.HasMoveAction} inSequence={_isInAttackSequence} offHandUsed={_offHandAttackUsedThisTurn}");
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        ItemData offHandWeapon = pc.GetOffHandAttackWeapon();
        if (offHandWeapon == null || !offHandWeapon.IsThrown || offHandWeapon.RangeIncrement <= 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no throwable off-hand weapon."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (!pc.CanAttackWithWeapon(offHandWeapon, out string cannotAttackReason, rangedAttack: true))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot off-hand throw: {cannotAttackReason}"));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        ClearPendingNaturalAttackSelection();
        _pendingDefensiveAttackSelection = false;
        EndUnusedFightingDefensively(pc);

        if (!_dualWieldingChoiceMade)
        {
            Debug.Log("[Attack][OffHand][Thrown] First attack is off-hand thrown, automatically enabling dual wielding.");
            _dualWieldingChoiceMade = true;
            _isDualWielding = true;
            CalculateDualWieldingPenalties(pc);
            _offHandAttackAvailableThisTurn = true;
            _offHandAttackUsedThisTurn = false;
            Debug.Log("[OffHand][Thrown] Off-hand attack available this turn: true");
            CombatUI?.ShowCombatLog(CombatLogHelper.Buff("⚔", $"{PartyLog.Who(pc)} dual wields (Main hand penalty: {_mainHandPenalty}, Off-hand penalty: {_offHandPenalty})."));
        }

        // NOTE: Do not consume standard action yet. We consume only after a valid target is selected
        // so cancelling target selection does not spend the off-hand thrown attack.
        if (_isInAttackSequence)
            Debug.Log("[Attack][OffHand][Thrown] Executing during iterative sequence; no additional action cost.");

        int baseBab = pc.Stats != null ? pc.Stats.BaseAttackBonus : 0;
        int offHandPenalty = _isDualWielding ? _offHandPenalty : 0;
        _currentOffHandBAB = baseBab + offHandPenalty;
        _currentOffHandWeapon = offHandWeapon;

        Debug.Log($"[Attack][OffHand][Thrown] weapon={offHandWeapon.Name} baseBAB={baseBab} penalty={offHandPenalty} attackBAB={_currentOffHandBAB}");

        BeginOffHandTargetSelection(pc, AttackType.Thrown);
    }

    private void BeginOffHandTargetSelection(CharacterController attacker, AttackType attackType)
    {
        if (attacker == null)
            return;

        _isSelectingOffHandTarget = true;
        _isSelectingOffHandThrownTarget = attackType == AttackType.Thrown;
        _pendingAttackMode = PendingAttackMode.Single;
        _currentAttackType = attackType;
        CurrentSubPhase = PlayerSubPhase.SelectingAttackTarget;

        Debug.Log($"[Attack][OffHand] Begin target selection attacker={attacker.Stats.CharacterName} attackType={attackType} selectingThrown={_isSelectingOffHandThrownTarget} weapon={_currentOffHandWeapon?.Name ?? "none"}");
        ShowOffHandAttackTargets(attacker, _currentOffHandWeapon, _isSelectingOffHandThrownTarget);
    }

    /// <summary>
    /// Whether <paramref name="candidate"/> is a target of the PC's off-hand attack with <paramref name="offHandWeapon"/>: a
    /// living enemy in the weapon's melee reach, or in its thrown range when <paramref name="useThrownRange"/>. The highlight
    /// and the click share it (DC8: of creatures stacked in one square, the click picks the highest it can target; batch 16
    /// step 7 review).
    /// </summary>
    private static bool IsOffHandTargetInRange(CharacterController attacker, CharacterController candidate, ItemData offHandWeapon, bool useThrownRange)
    {
        if (attacker == null || candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
            return false;
        if (!TeamUtility.IsEnemy(attacker, candidate))
            return false;
        if (useThrownRange)
        {
            if (offHandWeapon == null || !offHandWeapon.IsThrown || offHandWeapon.RangeIncrement <= 0)
                return false;
            int sqDist = attacker.GetMinimumDistanceToTarget(candidate, chebyshev: false);
            RangeInfo rangeInfo = RangeCalculator.GetRangeInfo(sqDist, offHandWeapon.RangeIncrement, true);
            return rangeInfo != null && rangeInfo.IsInRange;
        }
        int distance = attacker.GetMinimumDistanceToTarget(candidate, chebyshev: true);
        return attacker.CanMeleeAttackDistance(distance, offHandWeapon);
    }

    private void ShowOffHandAttackTargets(CharacterController attacker, ItemData offHandWeapon, bool useThrownRange)
    {
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        CombatUI.SetActionButtonsVisible(false);

        bool anyFlanking = false;
        List<CharacterController> allCombatants = GetAllCharacters();

        bool hasValidThrownWeapon = useThrownRange
            && offHandWeapon != null
            && offHandWeapon.IsThrown
            && offHandWeapon.RangeIncrement > 0;

        int zoneSquares = Mathf.Max(1, attacker.GetMeleeMaxAttackDistance(offHandWeapon));
        if (hasValidThrownWeapon)
        {
            int maxRangeSquares = RangeCalculator.GetMaxRangeSquares(offHandWeapon.RangeIncrement, true);
            ShowRangeZoneHighlights(attacker, offHandWeapon.RangeIncrement, maxRangeSquares, true);
            zoneSquares = maxRangeSquares;
        }
        else
            ShowMeleeRangeZoneHighlights(attacker, attacker.GetMeleeMinAttackDistance(offHandWeapon), zoneSquares);

        foreach (CharacterController candidate in allCombatants)
        {
            if (candidate == attacker || !IsOffHandTargetInRange(attacker, candidate, offHandWeapon, useThrownRange) || !SightRules.Sees(attacker, candidate))
                continue;

            SquareCell targetCell = Grid.GetCell(candidate.GridPosition);
            if (targetCell == null)
                continue;

            bool flanking = !useThrownRange && CombatUtils.IsAttackerFlanking(attacker, candidate, allCombatants, out _);
            HighlightType highlightType = useThrownRange
                ? HighlightType.Attack
                : (flanking ? HighlightType.Flanking : HighlightType.AttackRange);
            targetCell.SetHighlight(highlightType);
            _highlightedCells.Add(targetCell);
            anyFlanking |= flanking;
        }

        Debug.Log($"[Attack][OffHand] Target scan complete attacker={attacker.Stats.CharacterName} mode={(useThrownRange ? "Thrown" : "Melee")} highlightedTargets={_highlightedCells.Count} weapon={offHandWeapon?.Name ?? "none"}");

        // What the attacker does not see, and what the dark hides (batch 17 step 8b). The choice stays open with nobody in sight: any
        // square in reach may be attacked.
        AttackIntent intent = AttackIntent.ForMode(useThrownRange ? AttackMode.Thrown : AttackMode.Melee, offHandWeapon);
        string unseenText = ShowUnseenAttackSquares(attacker,
            GetCellsInChebyshevRange(attacker.GridPosition, zoneSquares + Mathf.Max(0, attacker.GetVisualSquaresOccupied() - 1)), intent);
        string prompt = _highlightedCells.Count > 0 || unseenText.Length > 0 ? "Click an enemy to attack!" : "No enemy in sight: click a square to attack it";
        string weaponName = offHandWeapon != null ? offHandWeapon.Name : "Off-hand";
        if (useThrownRange)
        {
            string rangeText = hasValidThrownWeapon
                ? $" ({offHandWeapon.RangeIncrement} ft increment, max {RangeCalculator.GetMaxRangeFeet(offHandWeapon.RangeIncrement, true)} ft)" : string.Empty;
            CombatUI.SetTurnIndicator($"OFF-HAND THROWN ATTACK ({weaponName}){rangeText}: {prompt}{unseenText}");
        }
        else
        {
            string flankText = anyFlanking ? " (FLANKING available! +2 to hit)" : string.Empty;
            CombatUI.SetTurnIndicator($"OFF-HAND ATTACK ({weaponName}): {prompt}{unseenText}{flankText}");
        }
    }

    public bool IsIterativeAttackSequenceActiveFor(CharacterController actor)
    {
        if (actor == null
            || !_isInAttackSequence
            || _attackingCharacter != actor
            || !HasMoreAttacksAvailable())
            return false;

        return actor.CanPayForNextAttack(out _);
    }

    public bool IsIterativeAttackInFullRoundStage(CharacterController actor)
    {
        return IsIterativeAttackSequenceActiveFor(actor) && actor.ProgressiveAttackPool.IsFullAttack;
    }

    public string GetIterativeAttackButtonLabel(CharacterController actor, bool usingUnarmedStrike, string attackSourceLabel)
    {
        AttackPool pool = actor != null ? actor.ProgressiveAttackPool : null;
        if (IsIterativeAttackInFullRoundStage(actor) || (pool != null && pool.IsFullAttack))
            return "Attack (Full Round)";

        // An earlier attack or maneuver this turn spent the standard action: the next attack turns
        // the turn into a full attack and spends the move action (PHB p.143).
        if (pool != null && pool.NextAttackNeedsMoveAction)
            return "Attack (Full Attack: uses move)";

        return usingUnarmedStrike ? $"Attack (Standard, {attackSourceLabel})" : "Attack (Standard)";
    }

    public bool IsIterativeThrownAttackSequenceActiveFor(CharacterController actor)
    {
        return actor != null
            && _isInAttackSequence
            && _attackingCharacter == actor
            && HasMoreAttacksAvailable()
            && HasThrowableMeleeWeaponEquipped(actor);
    }

    public bool IsIterativeThrownAttackInFullRoundStage(CharacterController actor)
    {
        return IsIterativeThrownAttackSequenceActiveFor(actor) && actor.ProgressiveAttackPool.IsFullAttack;
    }

    private int GetTotalNaturalAttackCount(CharacterController attacker)
    {
        if (attacker == null || attacker.Stats == null)
            return 0;

        List<NaturalAttackDefinition> naturalAttacks = attacker.Stats.GetValidNaturalAttacks();
        int total = 0;
        for (int i = 0; i < naturalAttacks.Count; i++)
            total += Mathf.Max(1, naturalAttacks[i].Count);

        return total;
    }

    private bool HasRemainingNaturalAttacks(CharacterController attacker)
        => GetRemainingNaturalAttackCount(attacker) > 0;

    /// <summary>
    /// Natural attacks a PC has not used this turn, plus Haste's extra natural attack while it is
    /// unused (CMB-106). The attack sequence (CanCommitAttack) still decides whether one can be paid.
    /// </summary>
    private int GetRemainingNaturalAttackCount(CharacterController attacker)
    {
        int totalNaturalAttacks = GetTotalNaturalAttackCount(attacker);
        if (totalNaturalAttacks <= 0)
            return 0;

        int remaining = 0;
        for (int i = 0; i < totalNaturalAttacks; i++)
        {
            if (!IsNaturalAttackIndexUsedThisTurn(attacker, i))
                remaining++;
        }
        if (attacker.CanUseHasteExtraNaturalAttack())
            remaining++;
        return remaining;
    }

    /// <summary>
    /// True when the active PC's natural attack at <paramref name="sequenceIndex"/> was used this turn
    /// and Haste's extra natural attack is still unused, so that natural-attack button offers the
    /// Haste attack with it (PHB p.239; owner decision 2026-10-07, CMB-106).
    /// </summary>
    public bool IsHasteExtraNaturalAttackOption(CharacterController actor, int sequenceIndex)
    {
        return IsNaturalAttackSequenceIndexUsed(actor, sequenceIndex)
            && actor.CanUseHasteExtraNaturalAttack()
            && sequenceIndex < GetTotalNaturalAttackCount(actor);
    }

    private static bool AreSameNaturalAttackName(string a, string b)
    {
        string lhs = string.IsNullOrWhiteSpace(a) ? string.Empty : a.Trim();
        string rhs = string.IsNullOrWhiteSpace(b) ? string.Empty : b.Trim();
        return string.Equals(lhs, rhs, StringComparison.OrdinalIgnoreCase);
    }

    private int ResolveNextAvailableNaturalAttackSequenceIndex(CharacterController attacker, int preferredSequenceIndex, string preferredLabel)
    {
        if (attacker == null || attacker.Stats == null)
            return -1;

        List<NaturalAttackDefinition> naturalAttacks = attacker.Stats.GetValidNaturalAttacks();
        if (naturalAttacks.Count <= 0)
            return -1;

        int globalIndex = 0;
        int firstUnused = -1;
        int preferredByLabel = -1;

        for (int i = 0; i < naturalAttacks.Count; i++)
        {
            NaturalAttackDefinition natural = naturalAttacks[i];
            int count = Mathf.Max(1, natural.Count);
            string naturalName = string.IsNullOrWhiteSpace(natural.Name) ? "Natural attack" : natural.Name;

            for (int repeat = 0; repeat < count; repeat++)
            {
                int index = globalIndex++;
                if (IsNaturalAttackIndexUsedThisTurn(attacker, index))
                    continue;

                if (firstUnused < 0)
                    firstUnused = index;

                if (preferredByLabel < 0 && AreSameNaturalAttackName(naturalName, preferredLabel))
                    preferredByLabel = index;

                if (index == preferredSequenceIndex)
                    return index;
            }
        }

        if (preferredByLabel >= 0)
            return preferredByLabel;

        return firstUnused;
    }

    private bool CanAttack(CharacterController actor)
    {
        if (actor == null)
            return false;

        if (!actor.CanAttack())
            return false;

        if (_isInAttackSequence && _attackingCharacter == actor && !HasMoreAttacksAvailable())
            return false;

        // The per-creature attack sequence decides: the first attack needs the standard action, a later
        // one the move action (full attack), and the attack budget must not be spent (PHB p.143). A
        // creature fighting with innate natural attacks steps through its natural attacks.
        AttackStepKind stepKind = UsesInnateNaturalAttackSequence(actor, AttackType.Melee, actor.GetEquippedMainWeapon())
            ? AttackStepKind.NaturalSequence
            : AttackStepKind.MainHand;
        // After the weapon's attacks, a natural attack the weapon leaves free (MM p.311; CMB-077).
        return actor.CanCommitAttack(stepKind, out _)
            || (stepKind == AttackStepKind.MainHand && actor.CanCommitAttack(AttackStepKind.NaturalBesideWeapon, out _));
    }

    public bool CanUsePrimaryAttackOption(CharacterController actor)
    {
        return CanAttack(actor);
    }

    private bool CanThrowWeapon(CharacterController actor)
    {
        if (actor == null)
            return false;

        if (!actor.CanAttack())
            return false;

        ItemData weapon = actor.GetEquippedWeapon();
        if (weapon == null || !weapon.IsThrown || weapon.RangeIncrement <= 0)
            return false;

        // A throw is a ranged attack: barred to a prone attacker (PHB p.151; R1, CMB-196), as the throw itself refuses it.
        if (actor.ProneBarsRangedAttack(weapon, rangedAttack: true))
            return false;

        if (_isInAttackSequence && _attackingCharacter == actor && !HasMoreAttacksAvailable())
            return false;

        return actor.CanCommitAttack(AttackStepKind.MainHand, out _);
    }

    public bool CanUseThrownAttackOption(CharacterController actor)
    {
        if (actor == null)
            return false;

        return CanThrowWeapon(actor);
    }

    /// <summary>
    /// The PC handlers' read of the legal set's compulsion filter (ActorActionSet.CompulsionFilter; batch 13 step 20, D15,
    /// C8): on a turn a fear or a turning compels flight, an action outside the flight (an attack, a charge, a smite, a
    /// cast other than an Escape spell) is refused with its reason, nothing spent. A cornered frightened PC's filter lets
    /// it fight (PHB p.309). The cast button passes when the PC can cast an Escape spell (FlightRules.HasEscapeSpell); the
    /// spell chosen is checked again (<see cref="FlightCastRefusal"/>, and the cast core's own FlightRules.CastRefusal for
    /// every cast path). Replaces the turned-only gate of batch 12.
    /// </summary>
    private bool IsActionBlockedByFlight(CharacterController actor, string actionId, string attemptedAction)
    {
        if (actor == null || actor.Stats == null)
            return false;
        Legality filter = ActorActionSet.CompulsionFilter(ActionCatalog.Get(actionId), actor);
        if (filter.Ok)
            return false;
        if (actionId == ActionIds.CastSpell && FlightRules.HasEscapeSpell(this, actor))
            return false;

        string actionLabel = string.IsNullOrWhiteSpace(attemptedAction) ? "that action" : attemptedAction;
        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(actor)} cannot perform {actionLabel}: {filter.Reason}."));
        return true;
    }

    /// <summary>
    /// A spell chosen on a chosen flight: only an Escape spell (D15, PHB p.309: spells may be used to flee;
    /// FlightRules.CastRefusal, which the cast core's Legality stage applies to every cast path too). Checked at the spell
    /// menu so the refusal comes before any targeting. The refusal text, or null when the cast may go on.
    /// </summary>
    private string FlightCastRefusal(CharacterController actor, SpellData spell)
        => FlightRules.CastRefusal(actor, spell);

    public bool HasThrowableMeleeWeaponEquipped(CharacterController actor)
    {
        return actor != null && actor.HasThrowableWeaponEquipped();
    }

    public bool IsNaturalAttackSequenceIndexUsed(CharacterController actor, int sequenceIndex)
    {
        return actor != null
            && actor == ActivePC
            && sequenceIndex >= 0
            && IsNaturalAttackIndexUsedThisTurn(actor, sequenceIndex);
    }

    /// <summary>
    /// A natural attack made or given up this turn: the PC UI's set, or the creature's own attack sequence
    /// (AttackPool.IsNaturalAttackUsed), which also records a step the executor lost to a failed ward save (D6, batch 12
    /// step 17) or used outside the buttons.
    /// </summary>
    internal bool IsNaturalAttackIndexUsedThisTurn(CharacterController actor, int sequenceIndex)
    {
        // The UI set is the active PC's own (its natural-attack buttons); since the maneuver steps of every creature read
        // this (batch 12 step 19), another creature reads only its attack pool.
        return (actor != null && actor == ActivePC && _usedNaturalAttackSequenceIndices.Contains(sequenceIndex))
            || (actor != null && actor.ProgressiveAttackPool.IsNaturalAttackUsed(sequenceIndex));
    }

    public bool CanUseNaturalAttackOption(CharacterController actor)
    {
        if (actor == null || actor != ActivePC || actor.Stats == null || !actor.Stats.HasNaturalAttacks || actor.GetEquippedMainWeapon() != null)
            return false;

        if (!HasRemainingNaturalAttacks(actor))
            return false;

        return actor.CanCommitAttack(AttackStepKind.NaturalSequence, out _);
    }

    private bool IsOffHandAttackAvailable()
    {
        bool available = _offHandAttackAvailableThisTurn && !_offHandAttackUsedThisTurn;

        Debug.Log("[OffHand] Checking availability");
        Debug.Log($"[OffHand] _offHandAttackAvailableThisTurn: {_offHandAttackAvailableThisTurn}");
        Debug.Log($"[OffHand] _offHandAttackUsedThisTurn: {_offHandAttackUsedThisTurn}");
        Debug.Log($"[OffHand] Available: {available}");

        return available;
    }

    public bool CanUseOffHandAttackOption(CharacterController actor)
    {
        if (actor == null || actor.Actions == null)
        {
            Debug.Log("[OffHand][CanUse] Denied: actor/actions null.");
            return false;
        }

        if (actor != ActivePC)
        {
            Debug.Log($"[OffHand][CanUse] Denied: actor {actor.Stats?.CharacterName ?? "<null>"} is not ActivePC {(ActivePC != null && ActivePC.Stats != null ? ActivePC.Stats.CharacterName : "<none>")}.");
            return false;
        }

        if (actor.HasCondition(CombatConditionType.Pinned))
        {
            Debug.Log($"[OffHand][CanUse] Denied: {actor.Stats?.CharacterName ?? "<null>"} is pinned.");
            return false;
        }

        if (actor.IsTwoHanding())
        {
            Debug.Log($"[OffHand][CanUse] Denied: {actor.Stats?.CharacterName ?? "<null>"} is using a two-handed weapon.");
            return false;
        }

        if (!actor.HasOffHandWeaponEquipped())
        {
            Debug.Log($"[OffHand][CanUse] Denied: {actor.Stats?.CharacterName ?? "<null>"} has no off-hand weapon equipped.");
            return false;
        }

        bool availableByFlag = IsOffHandAttackAvailable();
        if (!availableByFlag)
        {
            Debug.Log($"[OffHand][CanUse] Denied by flags: availableThisTurn={_offHandAttackAvailableThisTurn}, usedThisTurn={_offHandAttackUsedThisTurn}");
            return false;
        }

        if (_isInAttackSequence && _attackingCharacter != actor)
        {
            Debug.Log($"[OffHand][CanUse] Denied: another creature's attack sequence is active, not {actor.Stats?.CharacterName ?? "<null>"}'s.");
            return false;
        }

        bool canPay = actor.CanPayForNextAttack(out string payReason);
        Debug.Log($"[OffHand][CanUse] Attack-sequence payment check for {actor.Stats?.CharacterName ?? "<null>"}: allowed={canPay} {payReason}");
        return canPay;
    }

    public bool CanUseOffHandThrownAttackOption(CharacterController actor)
    {
        if (actor == null)
            return false;

        if (!CanUseOffHandAttackOption(actor))
            return false;

        ItemData offHandWeapon = actor.GetOffHandAttackWeapon();
        return offHandWeapon != null
            && offHandWeapon.IsThrown
            && offHandWeapon.RangeIncrement > 0
            && !actor.ProneBarsRangedAttack(offHandWeapon, rangedAttack: true); // PHB p.151; R1, CMB-196
    }

    public bool IsOffHandAttackUsedThisTurn(CharacterController actor)
    {
        return actor != null && actor == ActivePC && _offHandAttackUsedThisTurn;
    }

    public bool IsOffHandAttackAvailableThisTurn(CharacterController actor)
    {
        return actor != null
            && actor == ActivePC
            && actor.HasOffHandWeaponEquipped()
            && IsOffHandAttackAvailable();
    }

    private AttackType GetDefaultAttackType(CharacterController actor)
    {
        if (actor == null)
            return AttackType.Melee;

        ItemData weapon = actor.GetEquippedMainWeapon();
        if (weapon != null && weapon.WeaponCat == WeaponCategory.Ranged)
            return AttackType.Ranged;

        return AttackType.Melee;
    }

    /// <summary>A melee attack with no weapon by a creature that fights with its natural attacks (CharacterController.UsesInnateNaturalAttackSequence).</summary>
    private static bool UsesInnateNaturalAttackSequence(CharacterController attacker, AttackType attackType, ItemData equippedWeapon)
    {
        return attacker != null
            && attackType == AttackType.Melee
            && equippedWeapon == null
            && attacker.UsesInnateNaturalAttackSequence();
    }

    private static bool TryGetNaturalAttackAtSequenceIndex(CharacterController attacker, int attackIndex, out NaturalAttackDefinition attack)
    {
        attack = attacker != null && attacker.Stats != null
            ? attacker.Stats.GetNaturalAttackAtSequenceIndex(attackIndex)
            : null;
        return attack != null;
    }

    private int GetAttackSequenceBaseAttackBonus(CharacterController attacker, AttackType attackType, int attackIndex)
    {
        if (UsesInnateNaturalAttackSequence(attacker, attackType, attacker != null ? attacker.GetEquippedMainWeapon() : null)
            && TryGetNaturalAttackAtSequenceIndex(attacker, attacker.ResolveNaturalAttackIndexForStep(attackIndex), out NaturalAttackDefinition naturalAttack))
        {
            return attacker.Stats.GetNaturalAttackBonus(naturalAttack);
        }

        return attacker != null ? attacker.GetIterativeAttackBAB(attackIndex) : 0;
    }

    private void StartAttackSequence(CharacterController attacker)
    {
        StartAttackSequence(attacker, GetDefaultAttackType(attacker));
    }

    private void StartAttackSequence(CharacterController attacker, AttackType attackType)
    {
        if (!BeginAttackSequenceState(attacker, attackType))
        {
            if (attacker != null)
                CombatUI?.UpdateActionButtons(attacker);
            return;
        }

        // Pays the standard action for the first attack of the turn, or the move action when an
        // earlier attack (main-hand, off-hand or maneuver) was made this turn (PHB p.143).
        if (!attacker.TryPayForNextAttack(out string payReason, out bool enteredFullAttack))
        {
            Debug.LogWarning($"[Attack][Sequence] {attacker.Stats.CharacterName} cannot start an attack: {payReason}; aborting sequence.");
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(attacker)} cannot attack: {payReason}."));
            EndAttackSequence();
            CombatUI?.UpdateActionButtons(attacker);
            return;
        }

        if (enteredFullAttack)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↻", $"{PartyLog.Who(attacker)} commits to a full attack and spends their move action."));

        PerformAttackByType(attacker, attackType);
    }

    /// <summary>
    /// The PC attack sequence's UI state begun at a target click (batch 13 step 17, CMB-200): the Fighting Defensively (Std)
    /// and natural-attack buttons pick their target before anything is paid, so their click begins the sequence here
    /// (<see cref="BeginAttackSequenceState"/>) and CombatFlowService.PerformIterativeSequenceAttack runs the step, the
    /// executor paying it at its stage 6 after its legality checks, as for an AI attack. These buttons are the attack action
    /// (a standard action), so their click never declares Rapid Shot: the toggle is read by the Attack button's first click
    /// and the Full Attack buttons only (PHB p.99: Rapid Shot needs a full attack; D9). False (the sequence ended, the
    /// refusal logged) when a shot cannot be made.
    /// </summary>
    internal bool BeginAttackSequenceAtClick(CharacterController attacker)
    {
        AttackType attackType = _currentAttackType;
        if (!BeginAttackSequenceState(attacker, attackType, declareRapidShot: false))
            return false;
        int baseBab = GetAttackSequenceBaseAttackBonus(attacker, attackType, attacker.ProgressiveAttackPool.MainHandStepsUsed);
        _currentAttackBAB = baseBab + (_isDualWielding && (attackType == AttackType.Melee || attackType == AttackType.Thrown) ? _mainHandPenalty : 0);
        return true;
    }

    /// <summary>
    /// The UI state of a PC attack sequence (the attacker, its weapon, the attack budget) before its first step is paid:
    /// a ranged attack first runs the executor's weapon checks and, when <paramref name="declareRapidShot"/> (the Attack
    /// button's first click, not a Fighting Defensively (Std) click), declares Rapid Shot (see below). False when the shot
    /// cannot be made (the sequence is ended and nothing is spent).
    /// </summary>
    private bool BeginAttackSequenceState(CharacterController attacker, AttackType attackType, bool declareRapidShot = true)
    {
        if (attacker == null)
            return false;

        _attackingCharacter = attacker;
        _equippedWeapon = attacker.GetEquippedMainWeapon();
        _isInAttackSequence = true;

        bool usingInnateNaturalAttacks = UsesInnateNaturalAttackSequence(attacker, attackType, _equippedWeapon);
        AttackPool pool = attacker.ProgressiveAttackPool;

        // Rapid Shot is declared before the first attack of the turn and commits the turn to the full attack (PHB p.99, D9).
        // This flow pays the first step before the target click, so the toggle is read here, before the budget is fixed and
        // the step paid (the executor's own check, RunAttackSequence stage 4, then finds it declared).
        // A ranged attack first runs the executor's weapon checks (a loaded crossbow, ammunition), so a shot that cannot be
        // made spends no action and declares nothing (RunAttackSequence stage 4, CanShootWithWeapon).
        AttackIntent startIntent = AttackIntent.ForMode(AttackIntent.ToMode(attackType), _equippedWeapon);
        bool startRanged = IsAttackModeRanged(attacker, _equippedWeapon, startIntent);
        if (startRanged && !CanShootWithWeapon(attacker, _equippedWeapon, out _))
        {
            EndAttackSequence();
            return false;
        }
        if (declareRapidShot)
            TryDeclareRapidShotForAttack(attacker, _equippedWeapon, startRanged);

        pool.EnsureMainHandBudget(attacker.GetMainHandAttackBudget(usingInnateNaturalAttacks ? AttackStepKind.NaturalSequence : AttackStepKind.MainHand));

        Debug.Log($"[Attack][Sequence] {attacker.Stats.CharacterName} starting attack sequence");
        Debug.Log($"[Attack][Sequence] Attacks: {pool.MainHandStepsUsed}/{pool.MainHandBudget} used, mode={pool.Mode}");
        Debug.Log($"[Attack][Sequence] First attack type: {attackType}");
        Debug.Log($"[Attack][Sequence] Off-hand already used this turn: {_offHandAttackUsedThisTurn}");
        return true;
    }

    private void ContinueAttackSequence(CharacterController attacker)
    {
        ContinueAttackSequence(attacker, AttackIntent.ForUi(this, attacker).UiAttackType);
    }

    private void ContinueAttackSequence(CharacterController attacker, AttackType attackType)
    {
        if (attacker == null)
            return;

        if (!_isInAttackSequence || _attackingCharacter != attacker)
        {
            Debug.LogWarning($"[Attack][Sequence] Continue requested with stale sequence for {attacker.Stats.CharacterName}; restarting.");
            StartAttackSequence(attacker, attackType);
            return;
        }

        Debug.Log($"[Attack][Sequence] {attacker.Stats.CharacterName} continuing attack sequence");
        Debug.Log($"[Attack][Sequence] Attack type: {attackType}");

        if (!attacker.TryPayForNextAttack(out string payReason, out bool enteredFullAttack))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(attacker)} cannot continue attacking: {payReason}."));
            EndAttackSequence();
            ShowActionChoices();
            return;
        }

        if (enteredFullAttack)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↻", $"{PartyLog.Who(attacker)} commits to a full attack and spends their move action."));

        PerformAttackByType(attacker, attackType);
    }

    private void PerformAttackByType(CharacterController attacker, AttackType attackType)
    {
        if (attacker == null)
            return;

        if (!HasMoreAttacksAvailable())
        {
            Debug.Log("[Attack][Sequence] No attacks available while preparing; ending sequence.");
            EndAttackSequence();
            ShowActionChoices();
            return;
        }

        _equippedWeapon = attacker.GetEquippedMainWeapon();

        if (attackType == AttackType.Thrown)
        {
            if (_equippedWeapon == null || !_equippedWeapon.IsThrown || _equippedWeapon.RangeIncrement <= 0)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(attacker)} has no throwable weapon equipped!"));
                EndAttackSequence();
                ShowActionChoices();
                return;
            }

            if (!attacker.CanAttackWithWeapon(_equippedWeapon, out string cannotAttackReason, rangedAttack: true))
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(attacker)} cannot throw: {cannotAttackReason}"));
                EndAttackSequence();
                ShowActionChoices();
                return;
            }
        }

        AttackPool pool = attacker.ProgressiveAttackPool;
        int attackNumber = pool.MainHandStepsUsed + 1;
        int baseBab = GetAttackSequenceBaseAttackBonus(attacker, attackType, pool.MainHandStepsUsed);
        int attackBab = baseBab;

        // Apply dual-wield penalty to main-hand iterative attacks.
        if (_isDualWielding && (attackType == AttackType.Melee || attackType == AttackType.Thrown))
        {
            attackBab += _mainHandPenalty;
            Debug.Log($"[Attack][DualWield] Applying main-hand penalty: {_mainHandPenalty}");
        }

        _currentAttackBAB = attackBab;
        _currentAttackType = attackType;

        Debug.Log($"[Attack][Sequence] Performing attack #{attackNumber}/{pool.MainHandBudget}");
        Debug.Log($"[Attack][Sequence] Attack type: {attackType}, Base BAB: {baseBab}, Final BAB: {attackBab}");

        _pendingAttackMode = PendingAttackMode.Single;
        CurrentSubPhase = PlayerSubPhase.SelectingAttackTarget;
        ShowAttackTargets(attacker);
    }

    private bool HasMoreAttacksAvailable()
    {
        if (!_isInAttackSequence || _attackingCharacter == null)
            return false;

        AttackPool pool = _attackingCharacter.ProgressiveAttackPool;
        bool hasMore = pool.MainHandStepsUsed < pool.MainHandBudget
            // A natural attack beside the weapon after the weapon's attacks of a melee sequence (MM p.311; CMB-077).
            || (_currentAttackType == AttackType.Melee && pool.MainHandStepsUsed > 0
                && _attackingCharacter.GetRemainingNaturalAttacksBesideWeapon() > 0);
        Debug.Log($"[Attack][Sequence] Attacks used: {pool.MainHandStepsUsed}/{pool.MainHandBudget}, hasMore: {hasMore}");
        return hasMore;
    }

    private bool HasMoreThrowsAvailable()
    {
        return HasMoreAttacksAvailable();
    }


    private void EndAttackSequence()
    {
        Debug.Log("[Attack][Sequence] Ending attack sequence");
        Debug.Log($"[Attack][Sequence] Final state before teardown: attacksUsed={(_attackingCharacter != null ? _attackingCharacter.ProgressiveAttackPool.MainHandStepsUsed : 0)}/{(_attackingCharacter != null ? _attackingCharacter.ProgressiveAttackPool.MainHandBudget : 0)}, offHandUsed={_offHandAttackUsedThisTurn}, offHandAvailable={_offHandAttackAvailableThisTurn}, phase={CurrentPhase}");

        // Safety net: an attack flow that ended may have dropped the last creature of either side (CORE-011).
        if (CurrentPhase == TurnPhase.PCTurn || CurrentPhase == TurnPhase.NPCTurn)
            EvaluateCombatEnd("EndAttackSequence.ForceCheck");

        // Only the UI flow ends here. The creature's attack sequence (ProgressiveAttackPool) lives
        // until StartNewTurn, so a sequence restarted later this turn continues at the next lower
        // BAB and must be paid as a full attack (PHB p.143).
        _isInAttackSequence = false;
        _attackingCharacter = null;
        _equippedWeapon = null;
        _currentAttackBAB = 0;

        // Keep per-turn off-hand usage flag, but clear transient targeting state.
        _isSelectingOffHandTarget = false;
        _isSelectingOffHandThrownTarget = false;
        _currentOffHandBAB = 0;
        _currentOffHandWeapon = null;
    }

    private void EndThrownAttackSequence()
    {
        EndAttackSequence();
    }

    private void ResetOffHandTurnState()
    {
        _offHandAttackUsedThisTurn = false;
        _offHandAttackAvailableThisTurn = false;
        _isSelectingOffHandTarget = false;
        _isSelectingOffHandThrownTarget = false;
        _currentOffHandBAB = 0;
        _currentOffHandWeapon = null;

        _dualWieldingChoiceMade = false;
        _isDualWielding = false;
        _mainHandPenalty = 0;
        _offHandPenalty = 0;
        _pendingAttackType = AttackType.Melee;
        _pendingDisarmUseOffHandSelection = false;
        _pendingSunderUseOffHandSelection = false;
        _usedNaturalAttackSequenceIndices.Clear();
    }


    private bool CanOpenSpecialAttackMenu(CharacterController actor)
    {
        if (actor == null)
            return false;

        if (actor.HasCondition(CombatConditionType.Turned))
            return false;

        bool hasGrappleAttackAvailable = CanUseGrappleAttackOption(actor);
        bool hasBullRushAttackAvailable = CanUseBullRushAttackOption(actor);
        bool hasTripAttackAvailable = CanUseTripAttackOption(actor);
        bool hasDisarmAttackAvailable = CanUseDisarmAttackOption(actor);
        bool hasSunderAttackAvailable = CanUseSunderAttackOption(actor);
        bool hasCoupDeGraceAvailable = OffersCoupDeGrace(actor);
        return actor.Actions.HasStandardAction
            || actor.Actions.HasFullRoundAction
            || CanUseImprovedFeintAsMove(actor)
            || hasGrappleAttackAvailable
            || hasBullRushAttackAvailable
            || hasTripAttackAvailable
            || hasDisarmAttackAvailable
            || hasSunderAttackAvailable
            || hasCoupDeGraceAvailable;
    }



    public void OnSpecialAttackButtonPressed()
    {
        CharacterController pc = ActivePC;
        bool canOpen = pc != null && CanOpenSpecialAttackMenu(pc);
        Debug.Log($"[GameManager][SpecialAttack] ButtonPressed actor={(pc != null && pc.Stats != null ? pc.Stats.CharacterName : "<null>")} canOpen={canOpen} phase={CurrentPhase} subPhase={CurrentSubPhase} std={(pc != null ? pc.Actions.HasStandardAction : false)} full={(pc != null ? pc.Actions.HasFullRoundAction : false)} grappleAvailable={(pc != null ? CanUseGrappleAttackOption(pc) : false)} bullRushAvailable={(pc != null ? CanUseBullRushAttackOption(pc) : false)} tripAvailable={(pc != null ? CanUseTripAttackOption(pc) : false)} disarmAvailable={(pc != null ? CanUseDisarmAttackOption(pc) : false)} sunderAvailable={(pc != null ? CanUseSunderAttackOption(pc) : false)} coupDeGraceAvailable={(pc != null ? CanUseCoupDeGraceAttackOption(pc) : false)}");
        if (!canOpen) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "special attacks"))
            return;

        _isSelectingSpecialAttack = true;
        CombatUI.ShowSpecialAttackMenu(pc, OnSpecialAttackSelected, ShowActionChoices);
    }


    private void OnSpecialAttackSelected(SpecialAttackType type, bool useOffHandDisarm)
    {
        CharacterController pc = ActivePC;
        if (pc == null) { ShowActionChoices(); return; }

        if (pc.HasCondition(CombatConditionType.Turned) && type != SpecialAttackType.TurnUndead)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} is Turned and cannot perform offensive special attacks."));
            ShowActionChoices();
            return;
        }

        if (type == SpecialAttackType.AidAnother)
        {
            if (!CanUseAidAnother(pc, out string aidAnotherReason))
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot Aid Another: {aidAnotherReason}."));
                ShowActionChoices();
                return;
            }

            Debug.Log($"[GameManager][SpecialAttack] Redirecting {pc.Stats.CharacterName} to Aid Another flow from special attack menu.");
            CombatUI.HideSpecialAttackMenu();
            OnAidAnotherButtonPressed();
            return;
        }

        if (type == SpecialAttackType.Overrun)
        {
            Debug.Log($"[Overrun][UI] Special Attack menu selected Overrun for {pc.Stats.CharacterName}. Using destination selection flow.");

            if (!CanUseOverrun(pc, out string overrunReason))
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot use Overrun: {overrunReason}."));
                ShowActionChoices();
                return;
            }

            // A destination selection, not a target one (the move through the defender's space, OverrunSystem).
            _isSelectingSpecialAttack = false;
            CombatUI?.HideSpecialAttackMenu();
            StartOverrunDestinationSelection(pc);
            return;
        }

        if (type == SpecialAttackType.TurnUndead)
        {
            CombatUI.HideSpecialAttackMenu();
            EnterTurnUndeadTargeting(pc);
            return;
        }

        bool hasGrappleAttackAvailable = CanUseGrappleAttackOption(pc);
        bool hasBullRushAttackAvailable = CanUseBullRushAttackOption(pc);
        bool hasTripAttackAvailable = CanUseTripAttackOption(pc);
        bool hasMainHandDisarmAttackAvailable = CanUseMainHandDisarmAttackOption(pc);
        bool hasOffHandDisarmAttackAvailable = CanUseOffHandDisarmAttackOption(pc);
        bool hasDisarmAttackAvailable = useOffHandDisarm ? hasOffHandDisarmAttackAvailable : hasMainHandDisarmAttackAvailable;
        bool hasMainHandSunderAttackAvailable = CanUseMainHandSunderAttackOption(pc);
        bool hasOffHandSunderAttackAvailable = CanUseOffHandSunderAttackOption(pc);
        bool hasSunderAttackAvailable = useOffHandDisarm ? hasOffHandSunderAttackAvailable : hasMainHandSunderAttackAvailable;
        bool hasCoupDeGraceAttackAvailable = OffersCoupDeGrace(pc);

        if (type == SpecialAttackType.Disarm && !useOffHandDisarm && !_dualWieldingChoiceMade && NeedsDualWieldingPrompt(pc))
        {
            Debug.Log($"[Disarm][DualWield] Showing dual wield prompt before main-hand disarm for {pc.Stats.CharacterName}.");
            CombatUI.HideSpecialAttackMenu();
            ShowDualWieldingPromptForDisarm(pc);
            return;
        }

        if (type == SpecialAttackType.Sunder && !useOffHandDisarm && !_dualWieldingChoiceMade && NeedsDualWieldingPrompt(pc))
        {
            Debug.Log($"[Sunder][DualWield] Showing dual wield prompt before main-hand sunder for {pc.Stats.CharacterName}.");
            CombatUI.HideSpecialAttackMenu();
            ShowDualWieldingPromptForSunder(pc);
            return;
        }

        // The cost table (ManeuverActionCost.For, batch 12 step 19): an attack step left for trip, disarm, sunder and grapple,
        // else the action the row names.
        bool hasAction = CanAffordManeuverForUi(pc, type, useOffHandDisarm);

        Debug.Log($"[GameManager][SpecialAttack] Selected type={type} actor={pc.Stats.CharacterName} allowed={hasAction} phase={CurrentPhase} subPhase={CurrentSubPhase} std={pc.Actions.HasStandardAction} full={pc.Actions.HasFullRoundAction} grappleAvailable={hasGrappleAttackAvailable} bullRushAvailable={hasBullRushAttackAvailable} tripAvailable={hasTripAttackAvailable} mainDisarmAvailable={hasMainHandDisarmAttackAvailable} offHandDisarmAvailable={hasOffHandDisarmAttackAvailable} mainSunderAvailable={hasMainHandSunderAttackAvailable} offHandSunderAvailable={hasOffHandSunderAttackAvailable} coupDeGraceAvailable={hasCoupDeGraceAttackAvailable} requestedOffHand={useOffHandDisarm}");

        if (!hasAction)
        {
            string reason = DescribeUnaffordableManeuver(type, useOffHandDisarm);
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot use {type}: {reason}."));
            ShowActionChoices();
            return;
        }

        CombatUI.HideSpecialAttackMenu();

        if (type == SpecialAttackType.BullRushCharge)
        {
            EnterBullRushChargeMode(pc);
            return;
        }

        if (type == SpecialAttackType.Grapple
            && pc.TryGetGrappleState(out _, out _, out _, out _))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} is already grappling. Use the grapple action buttons in the action panel."));
            ShowActionChoices();
            return;
        }

        _pendingSpecialAttackType = type;
        _pendingDisarmUseOffHandSelection = type == SpecialAttackType.Disarm && useOffHandDisarm;
        _pendingSunderUseOffHandSelection = type == SpecialAttackType.Sunder && useOffHandDisarm;
        _isSelectingSpecialAttack = true;
        CurrentSubPhase = PlayerSubPhase.SelectingSpecialTarget;
        ShowSpecialAttackTargets(pc, type);
    }


    public void OnFullAttackButtonPressed()
    {
        CharacterController pc = ActivePC;
        // Slow, disabled, staggered and nauseated creatures have no full-round action (ActionEconomy, CMB-095).
        if (pc == null || !pc.Actions.HasFullRoundAction) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "full attacks"))
            return;

        if (IsActionBlockedByFlight(pc, ActionIds.FullAttack, "full attacks"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (!pc.CanAttackWithEquippedWeapon(out string cannotAttackReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot full attack: {cannotAttackReason}"));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        ClearPendingNaturalAttackSelection();
        _pendingDefensiveAttackSelection = false;
        EndUnusedFightingDefensively(pc);
        EndAttackSequence();
        _currentAttackType = GetDefaultAttackType(pc);

        _pendingAttackMode = PendingAttackMode.FullAttack;
        CurrentSubPhase = PlayerSubPhase.SelectingAttackTarget;
        ShowAttackTargets(pc);
    }

    /// <summary>
    /// An attack button other than the defensive ones drops a fighting-defensively declaration no attack has used yet. A
    /// round already fought defensively stays defensive: the -4 applies to every attack of that round and the +2 dodge AC
    /// lasts until the creature's next turn (PHB p.140, p.143), so a PC that attacked defensively and goes on into a full
    /// attack (batch 13 step 17, CMB-200) makes its remaining attacks defensively. A step lost to a failed Sanctuary or Hide
    /// from Undead save was still attempted (PHB p.274), so it counts (the pool's committed steps, not only a rolled swing).
    /// Also called when a defensive click is refused before any step (the declaration is dropped, no +2 AC without an attack).
    /// </summary>
    internal static void EndUnusedFightingDefensively(CharacterController pc)
    {
        if (pc == null || (pc.IsFightingDefensively && (pc.HasAttackedThisTurn || pc.ProgressiveAttackPool.AttacksCommitted > 0)))
            return;
        pc.SetFightingDefensively(false);
    }

    /// <summary>
    /// Fighting Defensively (Std) (PHB p.140): the declaration (-4 on the round's attacks, +2 dodge AC), then the target.
    /// The click is one step of the PC's attack sequence (batch 13 step 17, CMB-200: CombatFlowService
    /// .PerformIterativeSequenceAttack begins it at the click), so after it the PC may go on into a full attack with the
    /// Attack button, still fighting defensively (PHB p.143). Any creature that attacks may fight defensively: no base
    /// attack bonus is needed (PHB p.140, p.143; CMB-203).
    /// </summary>
    public void OnAttackDefensivelyButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null || !pc.Actions.HasStandardAction) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "fighting defensively"))
            return;

        if (IsActionBlockedByFlight(pc, ActionIds.Attack, "fighting defensively"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (!pc.CanAttackWithEquippedWeapon(out string cannotAttackReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot attack: {cannotAttackReason}"));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        ClearPendingNaturalAttackSelection();
        _pendingDefensiveAttackSelection = true;
        pc.SetFightingDefensively(true);
        EndAttackSequence();
        _currentAttackType = GetDefaultAttackType(pc);

        _pendingAttackMode = PendingAttackMode.Single;
        CurrentSubPhase = PlayerSubPhase.SelectingAttackTarget;
        ShowAttackTargets(pc);
        CombatUI?.SetTurnIndicator("FIGHTING DEFENSIVELY (STD): Select target" + _unseenAttackText);
        CombatUI?.ShowCombatLog(CombatLogHelper.Defensive("🛡", $"{PartyLog.Who(pc)} declares Fighting Defensively (Std): -4 attack, +2 AC."));
        UpdateAllStatsUI();
    }

    public void OnFullAttackDefensivelyButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null || !pc.Actions.HasFullRoundAction) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "full attacks"))
            return;

        if (IsActionBlockedByFlight(pc, ActionIds.FullAttack, "full attacks"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (!pc.CanAttackWithEquippedWeapon(out string cannotAttackReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot full attack: {cannotAttackReason}"));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        ClearPendingNaturalAttackSelection();
        _pendingDefensiveAttackSelection = true;
        pc.SetFightingDefensively(true);
        EndAttackSequence();
        _currentAttackType = GetDefaultAttackType(pc);

        _pendingAttackMode = PendingAttackMode.FullAttack;
        CurrentSubPhase = PlayerSubPhase.SelectingAttackTarget;
        ShowAttackTargets(pc);
        CombatUI?.SetTurnIndicator("FULL ATTACK (DEF): Select target" + _unseenAttackText);
        CombatUI?.ShowCombatLog(CombatLogHelper.Defensive("🛡", $"{PartyLog.Who(pc)} declares Full Attack (Def): -4 attack, +2 AC."));
        UpdateAllStatsUI();
    }

    /// <summary>
    /// The Total Defense button (PHB p.142; CMB-179, batch 13 step 4): the catalog's shared total defense action through
    /// <see cref="RunPlayerAction"/>, which refuses with the executor's reason or shows the action panel again after it.
    /// </summary>
    public void OnTotalDefenseButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
            return;
        RunPlayerAction(ActionContext.For(ActionIds.TotalDefense, pc, ActorSource.Ui));
    }

    /// <summary>
    /// The First Aid button (PHB p.75-76, Table 8-2; combat basics step 12, CMB-224): the catalog's shared first-aid action
    /// through <see cref="RunPlayerAction"/> on the one patient (<see cref="GetFirstAidPatients"/>: dying or bleeding), or on
    /// the one the player picks when there are several. A refusal shows its reason and the action panel.
    /// </summary>
    public void OnFirstAidButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
            return;
        List<CharacterController> patients = PartyView.Picks(pc, GetFirstAidPatients(pc));
        if (patients.Count <= 1)
        {
            RunPlayerAction(ActionContext.For(ActionIds.FirstAid, pc, ActorSource.Ui, patients.Count == 1 ? patients[0] : null));
            return;
        }
        CombatUI?.ShowCharacterSelectionUI(
            title: "First Aid - Select Patient",
            body: $"{pc.Stats.CharacterName}, choose a dying creature to stabilize (Heal DC {FirstAidDc}) or a bleeding one to tend (Heal DC {BleedingRules.HealCheckDc}):",
            characters: patients,
            onSelect: patient => RunPlayerAction(ActionContext.For(ActionIds.FirstAid, pc, ActorSource.Ui, patient)),
            onCancel: () => ShowActionChoices(),
            optionButtonColorOverride: new Color(0.2f, 0.5f, 0.35f, 1f));
    }

    public void OnDualWieldButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || !pc.Actions.HasFullRoundAction) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "dual-wield attacks"))
            return;

        if (IsActionBlockedByFlight(pc, ActionIds.FullAttack, "dual-wield attacks"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (pc.HasCondition(CombatConditionType.Grappled))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot dual-wield while grappled (D&D 3.5: no two-weapon attacks in a grapple)."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (!pc.CanDualWield()) return;

        ItemData main = pc.GetDualWieldMainWeapon();
        ItemData off = pc.GetDualWieldOffHandWeapon();
        bool canMain = pc.CanAttackWithWeapon(main, out string mainReason);
        bool canOff = pc.CanAttackWithWeapon(off, out string offReason);
        if (!canMain && !canOff)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot dual-wield attack: {mainReason}"));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        EndAttackSequence();
        _pendingAttackMode = PendingAttackMode.DualWield;
        CurrentSubPhase = PlayerSubPhase.SelectingAttackTarget;

        var (mainPen, offPen, lightOff) = pc.GetDualWieldPenalties();
        string penaltyInfo = lightOff ? $"(light off-hand: {mainPen}/{offPen})" : $"(penalties: {mainPen}/{offPen})";
        string offHandInfo = pc.IsDualWieldOffHandSpikedGauntlet()
            ? " [Off-hand: Spiked Gauntlet]"
            : pc.IsDualWieldOffHandShieldBash()
                ? (FeatManager.HasImprovedShieldBash(pc.Stats)
                    ? " [Off-hand: Shield Bash, Improved Shield Bash keeps shield AC]"
                    : " [Off-hand: Shield Bash, shield AC lost until next turn]")
                : string.Empty;

        ShowAttackTargets(pc);
        CombatUI.SetTurnIndicator($"DUAL WIELD: Select target {penaltyInfo}{offHandInfo}{_unseenAttackText}");
    }

    public void OnEndTurnButtonPressed()
    {
        // A group's playback blocks End Turn too (grouped AI turns step 9, S1); IsPlayerTurn is unchanged.
        if (CombatPresentation.BlocksInput) return;
        if (!IsPlayerTurn) return;

        CharacterController pc = ActivePC;

        // A chosen flight ends only when no flight option is left (D15, batch 13 step 20: "as best it can", PHB p.309, p.159).
        string flightRefusal = FlightRules.EndTurnRefusal(this, pc);
        if (flightRefusal != null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("😱", flightRefusal + "."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        if (IsHoldingTouchCharge(pc))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} ends turn while holding {GetHeldTouchSpellName(pc)}. The charge persists."));
        }

        EndAttackSequence();
        EndThrownAttackSequence();
        ResetOffHandTurnState();
        EndCurrentTurn();
    }

    public void EndCurrentTurn()
    {
        if (CurrentPhase == TurnPhase.CombatOver)
        {
            Debug.Log("[CombatEnd] EndCurrentTurn early return because phase is already CombatOver.");
            return;
        }

        Debug.Log($"[TurnFlow] EndCurrentTurn | isPlayerTurn={IsPlayerTurn} | phase={CurrentPhase} | subPhase={CurrentSubPhase}");
        // A player-run creature's turn that it left during (CRE-312) is still a PC turn: its cleanup runs too.
        if (IsPlayerTurn || IsVacatedPlayerTurn)
            EndActivePCTurn();
        else
            NextInitiativeTurn();
    }

    public void OnPowerAttackSliderChanged(float value)
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;
        pc.SetPowerAttack((int)value);
        CombatUI.UpdatePowerAttackLabel(pc);
    }

    public void OnRapidShotTogglePressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;
        bool oldValue = pc.RapidShotEnabled;
        pc.SetRapidShot(!pc.RapidShotEnabled);
        Debug.Log($"[RapidShot] Rapid Shot toggle clicked, new value: {pc.RapidShotEnabled} (was {oldValue}) for {pc.Stats.CharacterName}");
        CombatUI.UpdateRapidShotLabel(pc);
        CombatUI.UpdateActionButtons(pc);
    }


    public void OnDamageModeTogglePressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null)
            return;

        pc.ToggleAttackDamageMode();
        CombatUI?.UpdateDamageModeToggle(pc);
        CombatUI?.UpdateActionButtons(pc);

        string modeLabel = pc.CurrentAttackDamageMode == AttackDamageMode.Nonlethal ? "Nonlethal" : "Lethal";
        CombatUI?.ShowCombatLog(CombatLogHelper.Buff("🗡", $"{PartyLog.Who(pc)} switches damage mode to {modeLabel}."));
    }
    public void OnFlurryOfBlowsButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null || !pc.Stats.IsMonk || !pc.Actions.HasFullRoundAction) return;

        if (RedirectPinnedCharacterToGrappleMenu(pc, "flurry of blows"))
            return;

        if (IsActionBlockedByFlight(pc, ActionIds.FlurryOfBlows, "flurry of blows"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        // The shared flurry rules (armor, shield, load, weapon, full-round action; PHB p.40; CHR-003), as for the AI.
        if (!pc.CanUseFlurryOfBlows(out string flurryReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot strike with a flurry of blows: {flurryReason}."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        // Declaring the flurry spends the full-round action and makes this turn's attack sequence the flurry
        // (CharacterController.TryBeginFlurryOfBlows, the core the AI calls). Its attacks are then the PC's ordinary
        // progressive attack sequence, one step per target click, so the Attack button continues it and the Special
        // Attack menu can replace any flurry step with a trip, disarm, sunder or grapple at that step's bonus
        // (TryCommitManeuverSubstituteStep), exactly as the NPC sequence does (PHB p.40-41, p.143; CHR-003).
        EndAttackSequence();
        if (!pc.TryBeginFlurryOfBlows(out string declareReason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot strike with a flurry of blows: {declareReason}."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        int[] bonuses = pc.GetFlurryOfBlowsAttackBonusPreview();
        string bonusStr = string.Join("/", System.Array.ConvertAll(bonuses, b => CharacterStats.FormatMod(b)));
        Debug.Log($"[Monk] {pc.Stats.CharacterName}: Flurry of Blows declared - {bonuses.Length} attacks at {bonusStr}");
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("🥋",
            $"{PartyLog.Who(pc)} strikes with a flurry of blows ({bonusStr}; {CharacterStats.FormatMod(pc.Stats.FlurryOfBlowsAttackPenalty)} on every attack until her next turn)."));

        ClearPendingNaturalAttackSelection();
        _pendingDefensiveAttackSelection = false;
        EndUnusedFightingDefensively(pc);
        StartAttackSequence(pc, AttackType.Melee);
    }

    /// <summary>
    /// The PC's Rage button: the catalog's rage entry through RunPlayerAction (batch 13 step 16, D10), the executor the AI
    /// runs at its turn start too (RageActionExecutor: no action, only on the barbarian's own turn, PHB p.25).
    /// </summary>
    public void OnRageButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null || !pc.Stats.IsBarbarian) return;

        RunPlayerAction(ActionContext.For(ActionIds.Rage, pc, ActorSource.Ui));
    }

    /// <summary>
    /// The catalog's monster-ability entries <paramref name="actor"/> has (breath weapon, spittle, engulf, ranged special;
    /// ActionCatalog.AvailableTo, batch 13 step 18, D11), whether or not it can take them now.
    /// </summary>
    public static List<ActionDefinition> MonsterAbilityEntries(CharacterController actor)
    {
        var result = new List<ActionDefinition>();
        if (actor == null || actor.Stats == null)
            return result;
        foreach (ActionDefinition d in ActionCatalog.AvailableTo(actor))
            if (d.Category == ActionCategory.MonsterAbility && d.Executor != null)
                result.Add(d);
        return result;
    }

    /// <summary>
    /// The PC's Monster Abilities button (batch 13 step 18, D11; CRE-039, AI-040): a controllable creature with a breath
    /// weapon, spittle, engulf or a ranged special (a summoned hell hound's breath; a bombardier beetle's acid spray is a
    /// once-per-round reaction, batch 12 D1, and is not offered here) takes it through
    /// the same catalog executor the AI runs. The list offers the abilities that can start now (the executor's CanStart),
    /// then the creatures the chosen one can be aimed at (its CanExecute: a breath's cone or line that reaches it, the
    /// spittle's opponent within 30 ft, an adjacent creature to engulf), then RunPlayerAction (its UiAfter follows).
    /// </summary>
    public void OnMonsterAbilityButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
            return;

        var usable = new List<ActionDefinition>();
        var modes = new List<int>();
        var labels = new List<string>();
        string refusals = null;
        foreach (ActionDefinition d in MonsterAbilityEntries(pc))
        {
            Legality start = d.Executor.CanStart(pc);
            if (!start.Ok)
            {
                // A sonic attack by its own name ("Moan", batch 16 step 18).
                AuraAbilityDefinition sonic = d.Id == ActionIds.SonicAttack ? AuraTriggerRules.ActionAuraOf(pc) : null;
                refusals = (refusals == null ? "" : refusals + "; ") + (sonic != null ? sonic.Name : d.Name) + ": " + start.Reason;
                continue;
            }
            // One entry for every breath mode (batch 16 step 10, AI-008): "Breath Weapon (Std)" for a creature with one
            // breath, "Breath Weapon: sleep gas (Std)" and the like when it has more; the same executor runs each. One
            // for every effect of a sonic attack (batch 16 step 18): "Moan: fear (Std)", "Scare (Std)", "Bay (Std)".
            int modeCount = MonsterAbilityModeCount(pc, d);
            for (int m = 0; m < modeCount; m++)
            {
                if (d.Id == ActionIds.BreathWeapon && !BreathWeaponActionExecutor.ModeRefusal(pc, m).Ok)
                    continue;
                usable.Add(d);
                modes.Add(m);
                labels.Add(MonsterAbilityLabel(pc, d, m, modeCount));
            }
        }
        if (usable.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no monster ability to use now ({refusals ?? "none"})."));
            ShowActionChoices();
            return;
        }

        CombatUI?.ShowPickUpItemSelection(
            actorName: pc.Stats.CharacterName,
            itemOptions: labels,
            onSelect: index =>
            {
                if (index < 0 || index >= usable.Count)
                {
                    ShowActionChoices();
                    return;
                }
                ChooseMonsterAbilityTarget(pc, usable[index], modes[index]);
            },
            onCancel: ShowActionChoices,
            titleOverride: "Monster Abilities",
            bodyOverride: "Choose an ability:");
    }

    /// <summary>
    /// The PC's Gaze Stance button (batch 16 step 13, MM p.310, DR5, DC4; CRE-076): a list of the other two stances
    /// (normal, eyes averted, eyes shut; a looser one waits for the next turn, DR38, and may be taken back) and, for a gazer,
    /// turning its gaze off or on (DMG p.294; CRE-470), then the catalog's gaze-stance entry through RunPlayerAction, the executor the AI's
    /// turn-start choice runs (GazeStanceActionExecutor). The stance persists until changed; the save at the creature's
    /// next turn start reads it. The scenario harness picks an option by its label's first word ("Normal", "Avert", "Shut",
    /// "Turn").
    /// </summary>
    public void OnGazeStanceButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
            return;
        ActionDefinition def = ActionCatalog.Get(ActionIds.GazeStance);
        Legality start = def != null && def.Executor != null ? def.Executor.CanStart(pc) : Legality.Refused(LegalityBar.Other, "no executor");
        if (!start.Ok)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} cannot change its gaze stance now ({start.Reason})."));
            ShowActionChoices();
            return;
        }

        var variants = new List<string>();
        var labels = new List<string>();
        const string nextTurn = " (from the start of your next turn)";
        if (GazeRules.IsStanceChange(pc, GazeStance.Normal))
        {
            variants.Add(GazeRules.NormalVariant);
            labels.Add((pc.GazeStance == GazeStance.Shut ? "Normal: open the eyes and look" : "Normal: look at the gazers")
                + (pc.GazeStance != GazeStance.Normal ? nextTurn : ""));
        }
        if (GazeRules.IsStanceChange(pc, GazeStance.Averted))
        {
            variants.Add(GazeRules.AvertedVariant);
            labels.Add("Avert the eyes: 50% each round to need no save; 20% miss chance at a gazer"
                + (pc.GazeStance == GazeStance.Shut ? nextTurn : ""));
        }
        if (GazeRules.IsStanceChange(pc, GazeStance.Shut))
        {
            variants.Add(GazeRules.ShutVariant);
            labels.Add("Shut the eyes: no save, but blinded until they open");
        }
        AuraAbilityDefinition ownGaze = GazeRules.GazeOf(pc);
        if (ownGaze != null)
        {
            variants.Add(pc.GazeTurnedOff ? GazeRules.GazeOnVariant : GazeRules.GazeOffVariant);
            labels.Add(pc.GazeTurnedOff ? $"Turn the {ownGaze.Name} on" : $"Turn the {ownGaze.Name} off: nobody saves against it");
        }

        CombatUI?.ShowPickUpItemSelection(
            actorName: pc.Stats.CharacterName,
            itemOptions: labels,
            onSelect: index =>
            {
                if (index < 0 || index >= variants.Count)
                {
                    ShowActionChoices();
                    return;
                }
                ActionContext ctx = ActionContext.For(ActionIds.GazeStance, pc, ActorSource.Ui);
                ctx.Variant = variants[index];
                RunPlayerAction(ctx);
            },
            onCancel: ShowActionChoices,
            titleOverride: "Gaze Stance",
            bodyOverride: "Now: " + GazeRules.StanceLabel(pc.GazeStance) + ". Choose a stance (it lasts until changed):");
    }

    /// <summary>
    /// The Monster Abilities list's label of <paramref name="def"/> (for a breath, mode <paramref name="mode"/> of
    /// <paramref name="modeCount"/>): "Breath Weapon (Std)", or "Breath Weapon: sleep gas (Std)" when the creature has more
    /// than one breath mode (batch 16 step 10). The scenario harness picks an entry by this label's prefix.
    /// </summary>
    internal static string MonsterAbilityLabel(CharacterController pc, ActionDefinition def, int mode, int modeCount)
    {
        return MonsterAbilityName(pc, def, mode, modeCount) + " (" + MonsterAbilityCostLabel(def.Cost) + ")";
    }

    /// <summary>
    /// The Monster Abilities list's name of <paramref name="def"/>'s mode <paramref name="mode"/> (no cost): "Breath
    /// Weapon", "Breath Weapon: sleep gas" when the creature has more than one breath mode; for a sonic attack (batch 16
    /// step 18) the ability's own name and effect, "Scare", "Bay", "Moan: fear".
    /// </summary>
    internal static string MonsterAbilityName(CharacterController pc, ActionDefinition def, int mode, int modeCount)
    {
        if (pc != null && def.Id == ActionIds.SonicAttack)
        {
            AuraAbilityDefinition m = SonicAttackMode(pc, mode);
            if (m == null)
                return def.Name;
            return string.IsNullOrEmpty(m.ModeLabel) ? m.Name : m.Name + ": " + m.ModeLabel;
        }
        if (def.Id != ActionIds.BreathWeapon || modeCount <= 1 || pc == null)
            return def.Name;
        BreathWeaponDefinition bw = pc.GetBreathMode(mode);
        return def.Name + ": " + (bw != null ? bw.Label() : "mode " + mode);
    }

    /// <summary>The entries of <paramref name="def"/> the Monster Abilities list offers <paramref name="pc"/>: one per breath mode, one per sonic-attack effect, else one.</summary>
    internal static int MonsterAbilityModeCount(CharacterController pc, ActionDefinition def)
    {
        if (pc == null || def == null)
            return 1;
        if (def.Id == ActionIds.BreathWeapon)
            return Mathf.Max(1, pc.BreathModeCount);
        if (def.Id == ActionIds.SonicAttack)
            return Mathf.Max(1, AuraTriggerRules.ModesOf(AuraTriggerRules.ActionAuraOf(pc)).Count);
        return 1;
    }

    /// <summary>Effect <paramref name="mode"/> of <paramref name="pc"/>'s sonic attack (batch 16 step 18), or null.</summary>
    private static AuraAbilityDefinition SonicAttackMode(CharacterController pc, int mode)
    {
        List<AuraAbilityDefinition> modes = AuraTriggerRules.ModesOf(AuraTriggerRules.ActionAuraOf(pc));
        return mode >= 0 && mode < modes.Count ? modes[mode] : null;
    }

    private static string MonsterAbilityCostLabel(ActionCostType cost)
    {
        switch (cost)
        {
            case ActionCostType.Free: return "Free";
            case ActionCostType.Standard: return "Std";
            case ActionCostType.Move: return "Move";
            case ActionCostType.FullRound: return "Full";
            default: return cost.ToString();
        }
    }

    /// <summary>
    /// The creatures <paramref name="def"/> (a breath: its mode <paramref name="breathMode"/>) can be aimed at by
    /// <paramref name="pc"/> now (its executor's CanExecute), then the chosen one's RunPlayerAction.
    /// </summary>
    private void ChooseMonsterAbilityTarget(CharacterController pc, ActionDefinition def, int breathMode = 0)
    {
        // A sonic attack (batch 16 step 18): the mode index names the effect (ActionContext.Variant); a spread from the
        // creature needs no target and runs at once.
        string variant = null;
        if (def.Id == ActionIds.SonicAttack)
        {
            AuraAbilityDefinition mode = SonicAttackMode(pc, breathMode);
            variant = mode != null ? mode.ModeLabel : null;
            if (!AuraTriggerRules.NeedsTarget(mode))
            {
                ActionContext spread = ActionContext.For(def.Id, pc, ActorSource.Ui);
                spread.Variant = variant;
                RunPlayerAction(spread);
                return;
            }
        }
        var targets = new List<CharacterController>();
        var allies = new List<CharacterController>();
        foreach (CharacterController c in GetAllCharacters())
        {
            if (c == null || c == pc || c.Stats == null || c.Stats.IsDead || !PartyView.CanPick(pc, c))
                continue;
            ActionContext probe = ActionContext.For(def.Id, pc, ActorSource.Ui, c);
            probe.BreathMode = breathMode;
            probe.Variant = variant;
            if (!def.Executor.CanExecute(probe).Ok)
                continue;
            // Foes first, then the rest (an aim through an ally is the player's call).
            if (TeamUtility.IsEnemy(pc, c))
                targets.Add(c);
            else
                allies.Add(c);
        }
        targets.AddRange(allies);
        // The list entry's name: the breath mode or the moan's effect being aimed, "Moan: stupor" (batch 16 step 18).
        string abilityName = MonsterAbilityName(pc, def, breathMode, MonsterAbilityModeCount(pc, def));
        if (targets.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no creature in range for {abilityName}."));
            ShowActionChoices();
            return;
        }

        CombatUI?.ShowCharacterSelectionUI(
            title: abilityName,
            body: def.Id == ActionIds.BreathWeapon
                ? (pc.GetBreathMode(breathMode) != null && pc.GetBreathMode(breathMode).Shape == BreathWeaponShape.Stream
                    ? "Aim the stream at:" : "Aim the breath at (the cone or line that takes the most foes):")
                : "Choose a target:",
            characters: targets,
            onSelect: target =>
            {
                ActionContext ctx = ActionContext.For(def.Id, pc, ActorSource.Ui, target);
                ctx.BreathMode = breathMode;
                if (def.Id == ActionIds.BreathWeapon)
                    ctx.Aim = AimBreathWeapon(pc, target, breathMode);
                else if (def.Id == ActionIds.SonicAttack)
                    ctx.Aim = AuraTriggerRules.ConeAim(pc, SonicAttackMode(pc, breathMode), target, this);
                ctx.Variant = variant;
                RunPlayerAction(ctx);
            },
            onCancel: ShowActionChoices);
    }

    /// <summary>
    /// The AI's rage at the start of its turn (design choice C6, AI-079): when its profile chooses to rage
    /// (AIProfile.ShouldRage, by default a foe within reach or charge range), through the catalog's rage entry, the
    /// executor the PC's Rage button runs. Rage takes no time, so the turn goes on. True when it raged.
    /// </summary>
    public bool TryNPCRageForAI(CharacterController npc)
    {
        if (npc == null || npc.Stats == null || !npc.Stats.IsBarbarian)
            return false;
        bool wants;
        using (AiDecision.Open(AiTimeBucket.Action, npc))
        {
            List<CharacterController> all = KnowledgeService.KnownTo(npc);
            wants = npc.aiProfile != null ? npc.aiProfile.ShouldRage(npc, all) : DND35.AI.AIProfile.DefaultShouldRage(npc, all);
        }
        if (!wants)
            return false;
        return RunAIActionNow(ActionContext.For(ActionIds.Rage, npc, ActorSource.AI)).Performed;
    }

    // ========== BARDIC MUSIC ==========
    // The Bardic Music button, its executors and the AI wrappers are in Combat/Special/BardicMusicSystem.cs; the rules in
    // Character/Classes/Bard/BardicMusicRules.cs (CHR-020, CHR-026).

    // ========== SPELLCASTING ==========

    /// <summary>Called when Cast Spell button is pressed (Standard Action, spellcasters only).</summary>
    public void OnCastSpellButtonPressed()
    {
        CharacterController pc = ActivePC;
        // A creature with a spell-like ability it may use opens the menu too, with or without a casting class (a gnome
        // fighter's ghost sound; batch 16 step 15, SpellLikeAbilityRules, the rule the AI and the cast core read).
        bool hasSpellLike = pc != null && SpellLikeAbilityRules.HasUsable(pc);
        if (pc == null || (!pc.Stats.IsSpellcaster && !hasSpellLike) || !pc.Actions.HasStandardAction) return;

        if (IsActionBlockedByFlight(pc, ActionIds.CastSpell, "spellcasting"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        var spellComp = pc.Spellcasting;
        if (spellComp == null && !hasSpellLike) return;

        // Casting can only begin if there is a castable prepared spell or a spell-like ability with a use left.
        // Held charges are delivered via the dedicated Discharge button.
        // The components are tested when a spell is picked (OnSpellSelectedWithMetamagic), which logs the refusal.
        if ((spellComp == null || !spellComp.HasAnySpellWithSlotLeft()) && !hasSpellLike)
        {
            Debug.Log($"[GameManager] {pc.Stats.CharacterName}: No prepared spells with available slots to cast.");
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("❌", $"{PartyLog.Who(pc)} has no spell left to cast."));
            return;
        }

        if (pc.IsGrappling())
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("🪢", "Grappled casting: you must satisfy component restrictions and pass a concentration check (DC 20 + spell level)."));
        // Show spell selection panel with metamagic support (only prepared spells shown)
        CombatUI.SetActionButtonsVisible(false);
        CombatUI.ShowSpellSelection(pc, spellComp, OnSpellSelectedWithMetamagic, OnSpellSelectionCancelled);
    }

    /// <summary>
    /// Called by the Discharge button to deliver an already-held touch spell.
    /// </summary>
    public void OnDischargeHeldTouchButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null) return;

        var spellComp = pc.Spellcasting;
        if (spellComp == null || !spellComp.HasHeldTouchCharge || spellComp.HeldTouchSpell == null)
            return;

        // The delivery's cost (batch 12 step 18, SPL-156; HeldChargeDeliveryRules): the casting round's own touch, else an
        // attack for a foe or a standard action for a friend. With none of them left there is nothing to deliver now.
        if (!HeldChargeDeliveryRules.CanDeliverNow(pc))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no attack or standard action left to deliver the held {spellComp.HeldTouchSpell.Name} (PHB p.141)."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }

        BeginCast(BuildHeldChargeDeliveryRequest(pc, spellComp));

        _pendingAttackMode = PendingAttackMode.CastSpell;
        CurrentSubPhase = PlayerSubPhase.SelectingAttackTarget;
        ShowSpellTargets(pc, _pendingSpell);
    }

    /// <summary>
    /// The request of a held charge's delivery, its own Ui cast (batch 11 step 4): a clone of the held spell as it was cast
    /// (its metamagic's pre-cast changes already made), with a held-charge-delivery source. It starts from a copy of the
    /// choices made at the hold (the energy type; batch 11 step 15, SPL-146): they belong to the spell as cast (PHB p.141),
    /// so the delivery does not ask them again; a choice that picks the target (the weapon Magic Weapon touches) is still
    /// asked once the target is known (delegated RAW reading 2026-10-14). Null with no charge held.
    /// </summary>
    internal static SpellCastRequest BuildHeldChargeDeliveryRequest(CharacterController caster, SpellcastingComponent spellComp)
    {
        if (caster == null || spellComp == null || spellComp.HeldTouchSpell == null)
            return null;
        SpellCastRequest delivery = SpellCastRequest.ForUiPrebuilt(caster, SpellCastRequest.CloneForCast(spellComp.HeldTouchSpell), spellComp.HeldTouchMetamagic,
            new CastSource { Kind = CastSourceKind.HeldChargeDelivery, SpellLikeCasterLevel = spellComp.HeldTouchSpellLikeCasterLevel });
        if (spellComp.HeldTouchChoices != null)
            delivery.Choices = spellComp.HeldTouchChoices.Clone();
        return delivery;
    }

    public bool HasActiveDisguiseSelf(CharacterController character)
    {
        if (character == null)
            return false;

        StatusEffectManager statusMgr = character.StatusEffectManager;
        return statusMgr != null && statusMgr.HasEffect(SpellNames.DISGUISE_SELF);
    }

    public bool HasActiveExpeditiousRetreat(CharacterController character)
    {
        if (character == null)
            return false;

        StatusEffectManager statusMgr = character.StatusEffectManager;
        return statusMgr != null && statusMgr.HasEffect(SpellNames.EXPEDITIOUS_RETREAT);
    }

    public bool HasActiveJump(CharacterController character)
    {
        if (character == null)
            return false;

        StatusEffectManager statusMgr = character.StatusEffectManager;
        return statusMgr != null && statusMgr.HasEffect(SpellNames.JUMP);
    }

    public bool HasActiveInvisibility(CharacterController character)
    {
        if (character == null)
            return false;

        // Check the runtime invisibility effect first (supports all sources)
        if (character.HasActiveInvisibilityEffect)
            return true;

        // Fallback: check StatusEffectManager for spell-based invisibility
        StatusEffectManager statusMgr = character.StatusEffectManager;
        return statusMgr != null && (statusMgr.HasEffect(SpellNames.INVISIBILITY)
            || statusMgr.HasEffect(SpellNames.GREATER_INVISIBILITY));
    }

    public bool HasActiveSeeInvisibility(CharacterController character)
    {
        if (character == null)
            return false;

        StatusEffectManager statusMgr = character.StatusEffectManager;
        return statusMgr != null && statusMgr.HasEffect(SpellNames.SEE_INVISIBLE);
    }

    public void OnDismissExpeditiousRetreatButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null)
            return;

        StatusEffectManager statusMgr = pc.StatusEffectManager;
        if (statusMgr == null || !statusMgr.HasEffect(SpellNames.EXPEDITIOUS_RETREAT))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no active Expeditious Retreat to dismiss."));
            return;
        }

        statusMgr.RemoveEffectsBySpellId(SpellNames.EXPEDITIOUS_RETREAT);
        ExpeditiousRetreatEffectData removed = pc.RemoveExpeditiousRetreatEffect();
        int removedBonus = removed != null ? Mathf.Max(0, removed.SpeedBonusFeet) : 30;
        CombatUI?.ShowCombatLog(CombatLogHelper.Defensive("💨", $"{PartyLog.Who(pc)} dismisses Expeditious Retreat (speed -{removedBonus} ft)."));
        UpdateAllStatsUI();
        ShowActionChoices();
    }

    public void OnDismissJumpButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || !pc.Actions.HasStandardAction)
            return;

        StatusEffectManager statusMgr = pc.StatusEffectManager;
        if (statusMgr == null || !statusMgr.HasEffect(SpellNames.JUMP))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no active Jump spell to dismiss."));
            return;
        }

        pc.CommitStandardAction();
        statusMgr.RemoveEffectsBySpellId(SpellNames.JUMP);

        CombatUI?.ShowCombatLog(CombatLogHelper.Defensive("🦘", $"{PartyLog.Who(pc)} dismisses Jump."));
        UpdateAllStatsUI();
        ShowActionChoices();
    }

    public void OnDismissInvisibilityButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || !pc.Actions.HasStandardAction)
            return;

        if (!pc.HasActiveInvisibilityEffect)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no active invisibility effect to dismiss."));
            return;
        }

        // The latest source alone (SPL-418): another one stays, and the button with it.
        InvisibilityEffectData dismissed = pc.ActiveInvisibilityEffect;
        if (!dismissed.IsDismissible)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)}'s invisibility cannot be dismissed."));
            return;
        }

        string sourceName = dismissed.SourceName ?? "Invisibility";
        pc.CommitStandardAction();
        pc.EndInvisibilitySource(dismissed);

        CombatUI?.ShowCombatLog(CombatLogHelper.Defensive("👁", $"{PartyLog.Who(pc)} dismisses {sourceName}."));
        UpdateAllStatsUI();
        ShowActionChoices();
    }

    public void OnDismissSeeInvisibilityButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null)
            return;

        StatusEffectManager statusMgr = pc.StatusEffectManager;
        if (statusMgr == null || !statusMgr.HasEffect(SpellNames.SEE_INVISIBLE))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no active See Invisible spell to dismiss."));
            return;
        }

        statusMgr.RemoveEffectsBySpellId(SpellNames.SEE_INVISIBLE);
        pc.ClearSeeInvisibilityEffect();

        CombatUI?.ShowCombatLog(CombatLogHelper.Defensive("👁", $"{PartyLog.Who(pc)} dismisses See Invisible."));
        UpdateAllStatsUI();
        ShowActionChoices();
    }

    public void OnDismissDisguiseSelfButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || !pc.Actions.HasStandardAction)
            return;

        StatusEffectManager statusMgr = pc.StatusEffectManager;
        if (statusMgr == null || !statusMgr.HasEffect(SpellNames.DISGUISE_SELF))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(pc)} has no active Disguise Self to dismiss."));
            return;
        }

        pc.CommitStandardAction();
        statusMgr.RemoveEffectsBySpellId(SpellNames.DISGUISE_SELF);

        CombatUI?.ShowCombatLog(CombatLogHelper.Defensive("🎭", $"{PartyLog.Who(pc)} dismisses Disguise Self and appears as {pc.DisplayedRace}."));
        UpdateAllStatsUI();
        ShowActionChoices();
    }

    /// <summary>Called when a spell is chosen from the spell selection panel (with optional metamagic).</summary>
    private void OnSpellSelectedWithMetamagic(SpellData spell, MetamagicData metamagic)
    {
        CharacterController pc = ActivePC;
        if (pc == null) { CombatUI?.ClearSpontaneousCastState(); ShowActionChoices(); return; }

        // A flight turn casts only an Escape spell (D15, batch 13 step 20).
        string flightRefusal = FlightCastRefusal(pc, spell);
        if (flightRefusal != null)
        {
            CombatUI?.ClearSpontaneousCastState(); // the entry's class and conversion end with the refused pick (batch 15 step 7)
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", flightRefusal + "."));
            ShowActionChoices();
            return;
        }

        // The cast's own request and context (batch 11 step 4): a clone of the menu's spell with the metamagic's
        // pre-cast changes, the slot or cleric conversion it spends and fresh choices. Opening it ends any Ui cast the UI
        // left open, as the old reset list here overwrote its fields.
        CastSource menuSource = BuildSpellMenuCastSource(pc, spell, metamagic);

        // A spell-like ability with no use left (or one it may not use) is refused before any targeting, as a spent slot is
        // never offered; the cast core's Legality stage tests the same rule (SpellLikeAbilityRules.Refusal, batch 16 step 15).
        if (menuSource.IsSpellLike)
        {
            string spellLikeRefusal = SpellLikeAbilityRules.Refusal(pc, menuSource.SpellLikeId);
            if (spellLikeRefusal != null)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Failure("❌", SpellLikeAbilityRules.DescribeRefusal(spellLikeRefusal, pc.Stats?.CharacterName, spell != null ? spell.Name : menuSource.SpellLikeId)));
                ShowActionChoices();
                return;
            }
        }

        // The metamagic's and the casting action's rules before any targeting or placement (the cast core's Legality stage
        // tests them again; CastActionRules.Refusal, batch 11 steps 12 and 21): no Quicken on a spontaneous cast, only a
        // metamagic feat the PC has, a Heighten that raises the level, at most 9th level (MetamagicSystem); one quickened spell
        // per round, a 1-round casting time or spontaneous metamagic needs the full-round action.
        string actionRefusal = CastActionRules.Refusal(pc, spell, metamagic, menuSource);
        if (actionRefusal != null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", CastActionRules.DescribeRefusal(actionRefusal, pc.Stats?.CharacterName, spell != null ? spell.Name : "the spell", metamagic)));
            ShowActionChoices();
            return;
        }

        // Silence before any targeting or placement, and before a held touch charge is dropped for the new spell (the
        // cast core's Legality stage tests it again; CastComponentRules.SilenceBlocks, PHB p.279, batch 11 step 13): a
        // cast that cannot be attempted changes nothing.
        if (CastComponentRules.SilenceBlocks(pc, spell, metamagic, menuSource))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("🔇", CastComponentRules.DescribeSilenceRefusal(pc.Stats?.CharacterName, spell.Name, false)));
            ShowActionChoices();
            return;
        }

        // The components before any targeting, as Silence (the cast core's Legality stage tests them again;
        // SpellComponentRules, batch 11 step 17): a spell the PC lacks the pouch, divine focus or priced component for
        // changes nothing.
        string componentRefusal = SpellComponentRules.Refusal(pc, spell, menuSource, out string missingComponent);
        if (componentRefusal != null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("❌", SpellComponentRules.DescribeRefusal(pc.Stats?.CharacterName, spell.Name, componentRefusal, missingComponent)));
            ShowActionChoices();
            return;
        }

        // The warning before the cast ends the spell the PC concentrates on (decision D1, PHB p.176): it ends once the
        // cast goes ahead (the cast core's ConcentrationOnCast step), not when the targeting is cancelled.
        string concentrationWarning = ConcentrationRules.CastWarning(pc, spell, menuSource);
        if (concentrationWarning != null)
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", concentrationWarning));
        // A held touch charge dissipates once the cast goes ahead (PHB p.141, p.176; the cast core's ConcentrationOnCast
        // step, DissipateHeldChargeForCasting, for every caster; batch 11 step 27), not when the spell is picked: a
        // warning here, as for the concentration (D1).
        string heldChargeWarning = ConcentrationRules.HeldChargeCastWarning(pc, spell, menuSource);
        if (heldChargeWarning != null)
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", heldChargeWarning));

        // A spell-like use casts the ability's own clone (its spell-like save DC preset, no metamagic; batch 16 step 15).
        if (menuSource.IsSpellLike)
            BeginCast(SpellCastRequest.ForUiSpellLike(pc, menuSource.SpellLikeId));
        else
            BeginCast(SpellCastRequest.ForUi(pc, spell, metamagic, menuSource));
        if (metamagic != null && metamagic.HasAnyMetamagic)
            Debug.Log($"[GameManager] Metamagic applied: {metamagic.GetSummary(spell.SpellLevel)}");

        // (A metamagic clone of the spell, with its range and action changes, is part of the request build above.)

        if (TryShowGreaseCastModePrompt(pc))
            return;

        if (TryHandleAnimateRopeComponentSelection(pc))
            return;

        // A melee touch spell: the cast's decider chooses to cast now, hold the charge or back out (the UI's touch
        // prompt, UiCastDecider.ChooseTouchDelivery; batch 11 step 10). It answers inside the selection's own cast.
        // A "self only" spell-like ability is cast on its user at once (SpellLikeAbilityRules.TargetRefusal, SPL-364): no
        // charge to hold for another creature.
        CastContext touchCast = CurrentCast;
        if (ShouldShowTouchSpellPrompt(_pendingSpell) && touchCast != null
            && !SpellLikeAbilityRules.IsSelfOnlyUse(pc, touchCast.Request.Source))
        {
            touchCast.Request.Decider.ChooseTouchDelivery(this, touchCast, delivery => OnTouchDeliveryChosen(pc, delivery));
            return;
        }

        BeginPendingSpellTargeting(pc);
    }

    /// <summary>
    /// The answer to the touch prompt: Cast Now goes on to the spell's targeting, Discharge Later holds the charge
    /// through the cast core (BeginHoldTouchCharge, SpellCastRequest.ForUiHoldCharge), Cancel ends the cast.
    /// </summary>
    private void OnTouchDeliveryChosen(CharacterController pc, CastTouchDelivery delivery)
    {
        switch (delivery)
        {
            case CastTouchDelivery.CastNow:
                BeginPendingSpellTargeting(pc);
                break;
            case CastTouchDelivery.HoldCharge:
                BeginHoldTouchCharge(pc);
                break;
            default:
                EndPendingCast();
                ShowActionChoices();
                break;
        }
    }

    /// <summary>
    /// The source of a spell-menu cast: a cleric's spontaneous conversion when the menu's Convert button was used (its
    /// level and sacrificed spell are copied from CombatUI once, here, and the menu's state is cleared, so it cannot
    /// reach a later scroll, wand or spell cast; the converting class is the button's, a cleric's or a druid's, batch 15
    /// step 7), else the slot kind and the casting class the shared rule gives the spell (<see cref="CastSource.ForSlot"/>,
    /// also read by the metamagic panel and the NPC path): the class of the menu entry the PC picked when it names one (a
    /// multiclass caster's wizard or sorcerer entry, PHB p.59; SPL-011, SPL-159), cleared here too.
    /// </summary>
    private CastSource BuildSpellMenuCastSource(CharacterController caster, SpellData spell, MetamagicData metamagic)
    {
        var source = new CastSource();
        string menuClass = CombatUI != null ? CombatUI.SelectedCastingClass : null;
        string spellLikeId = CombatUI != null ? CombatUI.SelectedSpellLikeId : null;
        if (!string.IsNullOrEmpty(spellLikeId))
        {
            // The menu's "Spell-like abilities" block (batch 16 step 15): a use of the ability, never a slot.
            source = SpellLikeAbilityRules.SourceFor(caster, spellLikeId);
            CombatUI.ClearSpontaneousCastState();
        }
        else if (CombatUI != null && CombatUI.IsSpontaneousCast)
        {
            source.Kind = CastSourceKind.SpontaneousConversion;
            source.ConversionLevel = CombatUI.SpontaneousCastLevel;
            source.SacrificedSpellId = CombatUI.SpontaneousSacrificedSpellId;
            source.CastingClass = CombatUI.SpontaneousConversionClass;
            CombatUI.ClearSpontaneousCastState();
        }
        else
        {
            source = CastSource.ForSlot(caster != null ? caster.Spellcasting : null, spell, metamagic, menuClass);
            CombatUI?.ClearSpontaneousCastState();
        }
        return source;
    }

    private static bool IsAnimateRopeSpell(SpellData spell)
    {
        return spell != null && string.Equals(spell.SpellId, SpellNames.ANIMATE_ROPE, StringComparison.Ordinal);
    }

    private bool TryHandleAnimateRopeComponentSelection(CharacterController caster)
    {
        if (!IsAnimateRopeSpell(_pendingSpell))
            return false;

        if (caster == null || caster.Stats == null)
            return false;

        if (!TryGetAnimateRopeInventoryOptions(caster, out List<ItemData> ropeOptions))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "You need rope to cast this spell."));
            EndPendingCast();
            ShowActionChoices();
            return true;
        }

        if (ropeOptions.Count == 1)
        {
            UiCastChoicesForAnswer.AnimateRopeItem = ropeOptions[0];
            return false;
        }

        List<string> labels = new List<string>(ropeOptions.Count);
        for (int i = 0; i < ropeOptions.Count; i++)
        {
            ItemData rope = ropeOptions[i];
            int breakDc = GetRopeBreakDC(rope);
            labels.Add($"{rope.Name} (Break DC {breakDc})");
        }

        if (CombatUI != null)
        {
            CombatUI.ShowPickUpItemSelection(
                actorName: caster.Stats.CharacterName,
                itemOptions: labels,
                onSelect: selectedIndex =>
                {
                    if (selectedIndex < 0 || selectedIndex >= ropeOptions.Count)
                    {
                        EndPendingCast();
                        ShowActionChoices();
                        return;
                    }

                    UiCastChoicesForAnswer.AnimateRopeItem = ropeOptions[selectedIndex];
                    BeginPendingSpellTargeting(caster);
                },
                onCancel: () =>
                {
                    EndPendingCast();
                    ShowActionChoices();
                },
                titleOverride: "Animate Rope - Select Rope",
                bodyOverride: "Choose which rope to animate.",
                optionButtonColorOverride: new Color(0.24f, 0.34f, 0.56f, 1f));
        }

        return true;
    }

    private bool TryGetAnimateRopeInventoryOptions(CharacterController caster, out List<ItemData> ropeItems)
    {
        ropeItems = new List<ItemData>();
        if (caster == null)
            return false;

        InventoryComponent inventoryComponent = caster.InventoryComp;
        Inventory inventory = inventoryComponent != null ? inventoryComponent.CharacterInventory : null;
        if (inventory == null || inventory.GeneralSlots == null)
            return false;

        for (int i = 0; i < inventory.GeneralSlots.Length; i++)
        {
            ItemData item = inventory.GeneralSlots[i];
            if (!IsRopeItem(item))
                continue;

            ropeItems.Add(item);
        }

        return ropeItems.Count > 0;
    }

    private static bool IsRopeItem(ItemData item)
    {
        if (item == null)
            return false;

        if (item is RopeItemData)
            return true;

        string id = item.Id ?? string.Empty;
        return string.Equals(id, ItemIDs.ROPE, StringComparison.OrdinalIgnoreCase)
               || string.Equals(id, ItemIDs.ROPE_HEMP, StringComparison.OrdinalIgnoreCase)
               || string.Equals(id, ItemIDs.ROPE_SILK, StringComparison.OrdinalIgnoreCase);
    }

    private static int GetRopeBreakDC(ItemData item)
    {
        if (item is RopeItemData rope && rope.BreakDC > 0)
            return rope.BreakDC;

        string id = item != null ? (item.Id ?? string.Empty) : string.Empty;
        if (string.Equals(id, ItemIDs.ROPE_SILK, StringComparison.OrdinalIgnoreCase))
            return 23;

        return 24;
    }

    private ItemData ConsumePendingAnimateRopeItem(CharacterController caster)
    {
        if (caster == null)
            return null;

        InventoryComponent inventoryComponent = caster.InventoryComp;
        Inventory inventory = inventoryComponent != null ? inventoryComponent.CharacterInventory : null;
        if (inventory == null)
            return null;

        ItemData selected = _pendingAnimateRopeItem;
        if (selected == null)
        {
            if (!TryGetAnimateRopeInventoryOptions(caster, out List<ItemData> options) || options.Count == 0)
                return null;
            selected = options[0];
        }

        if (!inventory.RemoveItem(selected))
            return null;

        return selected;
    }

    private static bool IsMagicWeaponSpell(SpellData spell)
    {
        return spell != null && string.Equals(spell.SpellId, SpellNames.MAGIC_WEAPON, StringComparison.Ordinal);
    }

    /// <summary>
    /// The Magic Weapon picker of the UI decider (GameManager.CastDeciders.cs, UiFillCastChoices): Filled when the cast
    /// needs no pick or has one (a single weapon is picked at once), Suspended while the dialog is open (it re-enters
    /// PerformSpellCast or ends the cast), Refused when the target has no weapon (the cast core ends the cast).
    /// </summary>
    private CastChoiceFill TryHandleMagicWeaponWeaponSelection(CharacterController caster, CharacterController target)
    {
        if (!IsMagicWeaponSpell(_pendingSpell))
            return CastChoiceFill.Filled;

        if (target == null || target.Stats == null)
            return CastChoiceFill.Filled;

        if (_pendingMagicWeaponItem != null)
            return CastChoiceFill.Filled;

        if (!TryGetMagicWeaponInventoryOptions(target, out List<ItemData> weaponOptions, out List<string> weaponLabels))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(target)} has no weapon in inventory to enchant with Magic Weapon."));
            return CastChoiceFill.Refused;
        }

        if (weaponOptions.Count == 1)
        {
            UiCastChoicesForAnswer.MagicWeaponItem = weaponOptions[0];
            return CastChoiceFill.Filled;
        }

        CombatUI?.ShowPickUpItemSelection(
            actorName: caster != null && caster.Stats != null ? caster.Stats.CharacterName : "Caster",
            itemOptions: weaponLabels,
            onSelect: selectedIndex =>
            {
                if (selectedIndex < 0 || selectedIndex >= weaponOptions.Count)
                {
                    EndPendingCast();
                    ShowActionChoices();
                    return;
                }

                UiCastChoicesForAnswer.MagicWeaponItem = weaponOptions[selectedIndex];
                PerformSpellCast(caster, target);
            },
            onCancel: () =>
            {
                EndPendingCast();
                ShowActionChoices();
            },
            titleOverride: "Magic Weapon - Select Weapon",
            bodyOverride: $"Choose which weapon from {target.Stats.CharacterName}'s inventory to enchant.",
            optionButtonColorOverride: new Color(0.24f, 0.34f, 0.56f, 1f));

        return CastChoiceFill.Suspended;
    }

    private static bool TryGetMagicWeaponInventoryOptions(CharacterController target, out List<ItemData> weapons, out List<string> labels)
    {
        weapons = new List<ItemData>();
        labels = new List<string>();

        if (target == null)
            return false;

        InventoryComponent inventoryComponent = target.InventoryComp;
        Inventory inventory = inventoryComponent != null ? inventoryComponent.CharacterInventory : null;
        if (inventory == null)
            return false;

        // Equipped locations.
        TryAddMagicWeaponOption(inventory.RightHandSlot, "Right Hand", weapons, labels);
        TryAddMagicWeaponOption(inventory.LeftHandSlot, "Left Hand", weapons, labels);
        TryAddMagicWeaponOption(inventory.HandsSlot, "Hands", weapons, labels);

        // Full backpack/general inventory.
        if (inventory.GeneralSlots != null)
        {
            for (int i = 0; i < inventory.GeneralSlots.Length; i++)
            {
                ItemData item = inventory.GeneralSlots[i];
                if (item == null)
                    continue;

                TryAddMagicWeaponOption(item, $"Backpack Slot {i + 1}", weapons, labels);
            }
        }

        return weapons.Count > 0;
    }

    private static void TryAddMagicWeaponOption(ItemData item, string locationLabel, List<ItemData> weapons, List<string> labels)
    {
        if (item == null || !item.IsWeapon || weapons == null || labels == null)
            return;

        for (int i = 0; i < weapons.Count; i++)
        {
            if (ReferenceEquals(weapons[i], item))
                return;
        }

        int currentEnhancement = item.GetHighestWeaponEnhancementBonus();
        string enhancementText = currentEnhancement > 0 ? $"+{currentEnhancement}" : "+0";
        weapons.Add(item);
        labels.Add($"{item.Name} ({locationLabel}, current enhancement {enhancementText})");
    }

    private bool TryApplyMagicWeaponToPendingItem(CharacterController caster, CharacterController target, SpellData spell)
    {
        if (!IsMagicWeaponSpell(spell))
            return false;

        ItemData weapon = _pendingMagicWeaponItem;

        if (weapon == null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Magic Weapon failed: no weapon selected."));
            return true;
        }

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int rounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        string casterName = caster != null && caster.Stats != null ? caster.Stats.CharacterName : spell.Name;

        var effect = new ItemSpellEffect(spell.SpellId, spell.Name, casterName, casterLevel, rounds)
        {
            BonusType = BonusType.Enhancement,
            EnhancementBonusAttack = 1,
            EnhancementBonusDamage = 1,
            CountsAsMagicForBypass = true
        };

        weapon.AddOrReplaceItemSpellEffect(effect);

        int effectiveAttackBonus = weapon.GetEnhancementAttackBonus();
        int effectiveDamageBonus = weapon.GetEnhancementDamageBonus();
        bool magicBypass = weapon.IsMagicForBypass;
        string recipientName = target != null && target.Stats != null ? target.Stats.CharacterName : "target";

        CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("✨", $"{spell.Name} enchants {PartyLog.Who(target, recipientName)}'s {weapon.Name}: +1 enhancement for {effect.GetDurationDisplayString()}."));
        CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("🗡", $"{weapon.Name} effective enhancement now +{Mathf.Max(effectiveAttackBonus, effectiveDamageBonus)} (attack +{effectiveAttackBonus}, damage +{effectiveDamageBonus}); counts as magic: {(magicBypass ? "yes" : "no")}."));
        return true;
    }

    private bool TryResolveAnimateRopeSpellEffect(CharacterController caster, CharacterController target, SpellData spell, SpellResult result)
    {
        if (!IsAnimateRopeSpell(spell) || caster == null || target == null || result == null)
            return false;

        CastStageTrace.Mark(caster, spell, CastStageTrace.Handler, nameof(TryResolveAnimateRopeSpellEffect));

        // A cast that failed before the throw (a deafened caster's verbal failure) animates no rope: the rope stays with
        // the caster and nothing is entangled. A missed throw (below) still lands the rope by the target, as the model
        // did before (PHB p.199 says only that the rope must be thrown near the target with a ranged touch attack).
        // Registered with gate None for that miss, so the handler tests the failure itself (batch 11 step 11, SPL-142).
        bool missedThrow = result.RequiredAttackRoll && !result.AttackHit;
        if (!result.Success && !missedThrow)
            return true;

        ItemData ropeItem = ConsumePendingAnimateRopeItem(caster);
        if (ropeItem == null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(caster)} has no rope available to animate."));
            return true;
        }

        int breakDc = GetRopeBreakDC(ropeItem);

        if (result.RequiredAttackRoll && !result.AttackHit)
        {
            DropAnimateRopeItemAt(target.GridPosition, ropeItem);
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("🪢", $"Animate Rope misses. {ropeItem.Name} lands on the ground."));
            return true;
        }

        if (result.RequiredSave && result.SaveSucceeded)
        {
            DropAnimateRopeItemAt(target.GridPosition, ropeItem);
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("🪢", $"{PartyLog.Who(target)} dodges the rope with a successful Reflex save. {ropeItem.Name} falls to the ground."));
            return true;
        }

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);

        var conditionData = new AnimateRopeEntangledConditionData
        {
            Caster = caster,
            Target = target,
            RopeItem = ropeItem,
            RopeBreakDC = breakDc,
            LastKnownTargetPosition = target.GridPosition,
            RopeDestroyed = false,
            RopeDroppedToGround = false,
            SourceSpellId = spell.SpellId,
            SourceSpellName = spell.Name
        };

        if (_conditionService != null)
        {
            _conditionService.ApplyCondition(
                target,
                CombatConditionType.Entangled,
                durationRounds,
                source: caster,
                data: conditionData,
                sourceNameOverride: spell.Name,
                sourceCategory: "Spell",
                sourceId: spell.SpellId);
        }
        else
        {
            target.ApplyCondition(CombatConditionType.Entangled, durationRounds, spell.Name);
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("🪢", $"{PartyLog.Who(target)} is entangled by {ropeItem.Name}! Movement is reduced to half speed, -2 attack, -4 DEX. Escape with STR vs DC {breakDc} or Escape Artist DC 20."));
        return true;
    }

    private bool TryGetAnimateRopeEntangledCondition(CharacterController actor, out ConditionService.ActiveCondition condition, out AnimateRopeEntangledConditionData data)
    {
        condition = null;
        data = null;

        if (actor == null)
            return false;

        List<ConditionService.ActiveCondition> active = GetActiveConditions(actor);
        for (int i = 0; i < active.Count; i++)
        {
            ConditionService.ActiveCondition candidate = active[i];
            if (candidate == null)
                continue;
            if (ConditionRules.Normalize(candidate.Type) != CombatConditionType.Entangled)
                continue;

            AnimateRopeEntangledConditionData ropeData = candidate.Data as AnimateRopeEntangledConditionData;
            bool sourceMatches = string.Equals(candidate.SourceId, SpellNames.ANIMATE_ROPE, StringComparison.Ordinal)
                || (ropeData != null && string.Equals(ropeData.SourceSpellId, SpellNames.ANIMATE_ROPE, StringComparison.Ordinal));
            if (!sourceMatches)
                continue;

            condition = candidate;
            data = ropeData;
            return true;
        }

        return false;
    }

    private bool TryGetWebEntangledCondition(CharacterController actor, out ConditionService.ActiveCondition condition, out WebEntangledConditionData data)
    {
        condition = null;
        data = null;

        if (actor == null)
            return false;

        List<ConditionService.ActiveCondition> active = GetActiveConditions(actor);
        for (int i = 0; i < active.Count; i++)
        {
            ConditionService.ActiveCondition candidate = active[i];
            if (candidate == null)
                continue;
            if (ConditionRules.Normalize(candidate.Type) != CombatConditionType.Entangled)
                continue;

            WebEntangledConditionData webData = candidate.Data as WebEntangledConditionData;
            bool sourceMatches = string.Equals(candidate.SourceId, SpellNames.WEB, StringComparison.Ordinal)
                || (webData != null && string.Equals(webData.SourceSpellId, SpellNames.WEB, StringComparison.Ordinal));
            if (!sourceMatches)
                continue;

            condition = candidate;
            data = webData;
            return true;
        }

        return false;
    }

    public bool IsEntangledByWeb(CharacterController actor)
    {
        return TryGetWebEntangledCondition(actor, out _, out _);
    }

    /// <summary>Delegates to <see cref="EffectService.ApplyWebEntangledCondition"/>.</summary>
    public void ApplyWebEntangledCondition(CharacterController caster, CharacterController target, int durationRounds)
        => EffectService.ApplyWebEntangledCondition(caster, target, durationRounds, _conditionService);

    /// <summary>Delegates to <see cref="EffectService.RemoveWebEntangledConditionsFromArea"/>.</summary>
    public void RemoveWebEntangledConditionsFromArea(WebAreaEffect sourceArea)
        => EffectService.RemoveWebEntangledConditionsFromArea(
            sourceArea,
            GetAllCharacters(),
            ch => TryGetWebEntangledCondition(ch, out _, out _),
            msg => CombatUI?.ShowCombatLog(msg));

    private void DropAnimateRopeItemAt(Vector2Int position, ItemData ropeItem)
    {
        if (ropeItem == null || Grid == null)
            return;

        SquareCell cell = Grid.GetCell(position);
        if (cell == null)
            return;

        cell.AddGroundItem(ropeItem);
    }

    public bool CanUseAnimateRopeEscapeAction(CharacterController actor, out string reason)
    {
        reason = string.Empty;
        if (actor == null || actor.Stats == null)
        {
            reason = "No active actor.";
            return false;
        }

        bool hasAnimateRope = TryGetAnimateRopeEntangledCondition(actor, out _, out _);
        bool hasWeb = TryGetWebEntangledCondition(actor, out _, out _);
        if (!hasAnimateRope && !hasWeb)
        {
            reason = string.Empty;
            return false;
        }

        if (actor.Actions == null || !actor.Actions.HasStandardAction)
        {
            reason = "Standard action already used.";
            return false;
        }

        return true;
    }

    public string GetEntangleEscapeActionLabel(CharacterController actor)
    {
        if (TryGetWebEntangledCondition(actor, out _, out _))
            return "Web: Escape";
        if (TryGetAnimateRopeEntangledCondition(actor, out _, out _))
            return "Animate Rope: Escape";
        return "Entangle: Escape";
    }

    private bool TryHandleAnimateRopeEscapeAction(CharacterController actor, bool consumeStandardAction)
    {
        if (actor == null || actor.Stats == null)
            return false;

        bool fromAnimateRope = TryGetAnimateRopeEntangledCondition(actor, out _, out AnimateRopeEntangledConditionData ropeData);
        bool fromWeb = TryGetWebEntangledCondition(actor, out _, out WebEntangledConditionData webData);
        if (!fromAnimateRope && !fromWeb)
            return false;

        if (consumeStandardAction && (actor.Actions == null || !actor.Actions.HasStandardAction || !actor.CommitStandardAction()))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{PartyLog.Who(actor)} has no standard action available to attempt escape."));
            return true;
        }

        int strBonus = actor.Stats != null ? actor.Stats.STRMod : 0;
        int escapeArtistBonus = actor.Stats != null ? actor.Stats.GetSkillBonus("Escape Artist") : 0;
        int breakDc = fromAnimateRope
            ? (ropeData != null && ropeData.RopeBreakDC > 0 ? ropeData.RopeBreakDC : 24)
            : Mathf.Max(1, webData != null && webData.EscapeDC > 0 ? webData.EscapeDC : WebAreaEffect.EscapeDc);

        bool useStrength = (strBonus - breakDc) >= (escapeArtistBonus - 20);
        int dc = useStrength ? breakDc : 20;
        int bonus = useStrength ? strBonus : escapeArtistBonus;
        string checkLabel = useStrength ? "Strength" : "Escape Artist";
        string sourceLabel = fromAnimateRope ? "Animate Rope" : "Web";

        int roll = DiceService.D20("Escape check");
        int total = roll + bonus;
        bool success = total >= dc;

        string icon = fromAnimateRope ? "🪢" : "🕸";
        CombatUI?.ShowCombatLog(CombatLogHelper.Warning("", $"{icon} {PartyLog.Who(actor)} attempts to escape {sourceLabel} ({checkLabel}): {PartyLog.Bonus(actor, $"d20 {roll} + {bonus} = ")}{total} vs DC {dc}."));

        if (success)
        {
            actor.RemoveCondition(CombatConditionType.Entangled);
            if (fromAnimateRope && ropeData != null)
            {
                DropAnimateRopeItemAt(actor.GridPosition, ropeData.RopeItem);
                ropeData.RopeDroppedToGround = true;
                ropeData.LastKnownTargetPosition = actor.GridPosition;
            }

            CombatUI?.ShowCombatLog(CombatLogHelper.Success("✅", $"{PartyLog.Who(actor)} escapes {sourceLabel}."));
        }
        else
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Failure("❌", $"{PartyLog.Who(actor)} fails to escape {sourceLabel}."));
        }

        UpdateAllStatsUI();
        return true;
    }

    public bool TryExecuteAnimateRopeEscapeForNpc(CharacterController npc)
    {
        if (npc == null || npc.Stats == null)
            return false;

        return TryHandleAnimateRopeEscapeAction(npc, consumeStandardAction: true);
    }

    private bool TryHandleAnimateRopeConditionExpiry(CharacterController character, ConditionService.ActiveCondition condition)
    {
        if (character == null || condition == null)
            return false;

        if (ConditionRules.Normalize(condition.Type) != CombatConditionType.Entangled)
            return false;

        AnimateRopeEntangledConditionData data = condition.Data as AnimateRopeEntangledConditionData;
        bool isAnimateRope = string.Equals(condition.SourceId, SpellNames.ANIMATE_ROPE, StringComparison.Ordinal)
            || (data != null && string.Equals(data.SourceSpellId, SpellNames.ANIMATE_ROPE, StringComparison.Ordinal));
        if (!isAnimateRope)
            return false;

        Vector2Int dropPos = character.GridPosition;
        if (data != null)
        {
            if (data.RopeDroppedToGround)
                return true;

            data.LastKnownTargetPosition = character.GridPosition;
            dropPos = data.LastKnownTargetPosition;
            DropAnimateRopeItemAt(dropPos, data.RopeItem);
            data.RopeDroppedToGround = true;
        }

        CombatUI?.ShowCombatLog(CombatLogHelper.Expired("⏱", $"Animate Rope ends on {PartyLog.Who(character)}. The rope falls to the ground."));
        return true;
    }

    private bool TryHandleWebConditionExpiry(CharacterController character, ConditionService.ActiveCondition condition)
    {
        if (character == null || condition == null)
            return false;

        if (ConditionRules.Normalize(condition.Type) != CombatConditionType.Entangled)
            return false;

        WebEntangledConditionData data = condition.Data as WebEntangledConditionData;
        bool isWeb = string.Equals(condition.SourceId, SpellNames.WEB, StringComparison.Ordinal)
            || (data != null && string.Equals(data.SourceSpellId, SpellNames.WEB, StringComparison.Ordinal));
        if (!isWeb)
            return false;

        CombatUI?.ShowCombatLog(CombatLogHelper.Expired("⏱", $"{PartyLog.Who(character)} is no longer entangled by web."));
        return true;
    }

    public void NotifyFireDamageAtPosition(Vector2Int position, string sourceName)
    {
        if (string.Equals(sourceName, "Web Flames", StringComparison.OrdinalIgnoreCase))
            return;

        List<WebAreaEffect> webEffects = AreaEffectManager.Instance.GetEffectsOfType<WebAreaEffect>();
        for (int i = 0; i < webEffects.Count; i++)
        {
            WebAreaEffect web = webEffects[i];
            if (web == null || web.IsBurning || !web.IsCellInArea(position))
                continue;

            web.Ignite(string.IsNullOrWhiteSpace(sourceName) ? "fire" : sourceName);
        }
    }

    private bool IsSummonMonsterSpell(SpellData spell)
    {
        if (spell == null || string.IsNullOrWhiteSpace(spell.SpellId))
            return false;

        return SummonMonsterLists.GetSummonMonsterSpellLevel(spell.SpellId) > 0;
    }

    private bool IsSummonSwarmSpell(SpellData spell)
    {
        return spell != null
               && string.Equals(spell.SpellId, SpellNames.SUMMON_SWARM, StringComparison.Ordinal);
    }

    private List<SummonMonsterOption> GetSummonOptionsForSpell(SpellData spell, CharacterController caster, int listLevel)
    {
        if (spell == null || caster == null || caster.Stats == null || listLevel <= 0)
            return new List<SummonMonsterOption>();

        bool isSNA = SummonMonsterLists.IsSummonNaturesAllySpell(spell.SpellId);
        return SummonMonsterLists.GetFilteredOptionsForListLevel(listLevel, caster.Stats, isSNA);
    }

    private string BuildSummonCountRangeText(SpellData spell, int selectedListLevel)
    {
        int spellLevel = spell != null ? SummonMonsterLists.GetSummonMonsterSpellLevel(spell.SpellId) : 0;
        SummonCreatureCountInfo info = SummonMonsterLists.GetCreatureCountInfo(spellLevel, selectedListLevel);
        return info != null ? info.RangeText : "1 creature";
    }

    public bool TryGetSummonCommand(CharacterController character, out SummonCommand command)
    {
        command = null;
        var summon = GetActiveSummon(character);
        if (summon == null)
            return false;

        command = summon.CurrentCommand ?? SummonCommand.AttackNearest();
        return true;
    }

    public CharacterController GetSummonCasterForAI(CharacterController summon)
    {
        ActiveSummonInstance data = GetActiveSummon(summon);
        return data != null ? data.Caster : null;
    }

    /// <summary>
    /// Whether <paramref name="summon"/> is a summon that stays where it was summoned and pursues no one: an Insect Plague
    /// locust swarm (PHB p.244; InsectPlagueRules.IsStationarySwarmSpell; batch 15 step 18, SPL-136). A rule for every
    /// controller: the shared movement legality (MovementService.CanStartMovement) refuses its voluntary movement, and its
    /// turn (AIService.ExecuteNPCTurnBody, before any target search) only deals its swarm damage.
    /// </summary>
    public bool IsStationarySummon(CharacterController summon)
    {
        if (summon == null || summon.Stats == null || !summon.Stats.IsSwarm)
            return false;
        ActiveSummonInstance data = GetActiveSummon(summon);
        return data != null && InsectPlagueRules.IsStationarySwarmSpell(data.SourceSpellId);
    }

    public void SetSummonCommand(CharacterController summon, SummonCommand command)
    {
        if (summon == null || command == null)
            return;

        var active = GetActiveSummon(summon);
        if (active == null)
            return;

        if (string.Equals(active.SourceSpellId, SpellNames.SUMMON_SWARM, StringComparison.Ordinal))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Summon Swarm cannot be controlled."));
            return;
        }

        if (!summon.IsControllable)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "This summoned ally is AI-controlled and cannot receive direct commands."));
            return;
        }

        active.CurrentCommand = command;

        string summonName = GetSummonDisplayName(summon);
        CombatUI?.ShowCombatLog(CombatLogHelper.SummonRaw($"{summonName}: {command.Description}."));
    }

    private ActiveSummonInstance GetActiveSummon(CharacterController character)
    {
        if (character == null) return null;
        for (int i = 0; i < _activeSummons.Count; i++)
        {
            var summon = _activeSummons[i];
            if (summon != null && summon.Controller == character)
                return summon;
        }
        return null;
    }

    private void RegisterScenarioSummonedCreature(CharacterController summon, CharacterController caster, int durationRounds, string sourceSpellId)
    {
        if (summon == null)
            return;

        ActiveSummonInstance existing = GetActiveSummon(summon);
        if (existing != null)
            _activeSummons.Remove(existing);

        CharacterController resolvedCaster = caster ?? summon;
        int clampedDuration = Mathf.Max(1, durationRounds);

        var scenarioSummon = new ActiveSummonInstance
        {
            Controller = summon,
            Caster = resolvedCaster,
            RemainingRounds = clampedDuration,
            TotalDurationRounds = clampedDuration,
            SourceSpellId = string.IsNullOrWhiteSpace(sourceSpellId) ? "scenario_setup" : sourceSpellId,
            IsAlliedToPCs = summon.Team == CharacterTeam.Player,
            CurrentCommand = SummonCommand.AttackNearest()
        };

        _activeSummons.Add(scenarioSummon);
        summon.MarkAsSummoned();

        if (summon.Team == CharacterTeam.Player)
            _summonedAllies.Add(summon);
        else
            _summonedEnemies.Add(summon);
    }

    public bool IsSummonedCreature(CharacterController character)
    {
        return GetActiveSummon(character) != null;
    }

    public bool TryGetSummonRemainingRounds(CharacterController character, out int remaining, out int total)
    {
        remaining = 0;
        total = 1;
        var summon = GetActiveSummon(character);
        if (summon == null) return false;

        remaining = Mathf.Max(0, summon.RemainingRounds);
        total = Mathf.Max(1, summon.TotalDurationRounds);
        return true;
    }

    public string GetSummonDisplayName(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return "";

        if (!TryGetSummonRemainingRounds(character, out int remaining, out _))
            return character.Stats.CharacterName;

        string roundsWord = remaining == 1 ? "round" : "rounds";
        return $"{character.Stats.CharacterName} [S] ({remaining} {roundsWord})";
    }

    /// <summary>
    /// The PC side of dismissing a summon (SPL-336): the summon's context menu, or a right-click on an AI-run summon during
    /// its caster's turn. The active PC must pass the shared rule (<see cref="CheckDismissSummon"/>); after a confirmation
    /// the dismissal runs as the catalog action <see cref="ActionIds.DismissSummon"/> (RunPlayerAction), the same executor
    /// an NPC caster would use.
    /// </summary>
    public void RequestDismissSummon(CharacterController summon)
    {
        CharacterController pc = ActivePC;
        if (!IsPlayerTurn || pc == null || summon == null || CombatUI == null)
            return;

        ActionContext check = ActionContext.For(ActionIds.DismissSummon, pc, ActorSource.Ui, summon);
        Legality legal = check.Definition != null && check.Definition.Executor != null
            ? check.Definition.Executor.CanExecute(check)
            : Legality.Refused(LegalityBar.Other, "no dismiss action");
        if (!legal.Ok)
        {
            ShowActionRefusal(pc, check, legal);
            return;
        }

        string summonName = summon.Stats != null ? summon.Stats.CharacterName : "this summon";
        CombatUI.ShowConfirmationDialog(
            title: "Dismiss Summon",
            message: $"Dismiss {summonName}? (standard action)",
            confirmLabel: "Yes",
            cancelLabel: "No",
            onConfirm: () => RunPlayerAction(ActionContext.For(ActionIds.DismissSummon, pc, ActorSource.Ui, summon)),
            onCancel: null);
    }

    /// <summary>
    /// The summon spells whose Duration line ends in (D): Summon Monster I-IV and Summon Nature's Ally I-IV, 1 round/level
    /// (D) (PHB p.285-289). Summon Swarm is not (concentration + 2 rounds, PHB p.289), and a summon made by an item has no
    /// spell to dismiss.
    /// </summary>
    private static bool IsDismissibleSummonSpell(string spellId)
    {
        switch (spellId)
        {
            case SpellNames.SUMMON_MONSTER_1:
            case SpellNames.SUMMON_MONSTER_2:
            case SpellNames.SUMMON_MONSTER_3:
            case SpellNames.SUMMON_MONSTER_4:
            case SpellNames.SUMMON_NATURES_ALLY_1:
            case SpellNames.SUMMON_NATURES_ALLY_2:
            case SpellNames.SUMMON_NATURES_ALLY_3:
            case SpellNames.SUMMON_NATURES_ALLY_4:
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Whether <paramref name="caster"/> may dismiss <paramref name="summon"/> now (PHB p.176, (D) Dismissible; SPL-336),
    /// one rule for every creature (the PC UI and the AI reach it through the catalog's DismissSummonActionExecutor):
    /// - only the summon's own caster, from a (D) summon spell (<see cref="IsDismissibleSummonSpell"/>);
    /// - a standard action that does not provoke (PHB p.176, Table 8-2), so on the caster's turn with one left;
    /// - the caster within the spell's range of the summon (Close for every summon spell: CasterLevelRules.RangeSquares at
    ///   the caster's caster level, to the summon's nearest square, CasterLevelRules.DistanceToTarget);
    /// - the words of dismissal spoken: a spell with a verbal component cannot be dismissed inside a Silence (PHB p.176,
    ///   p.279; only the Silence centred on the caster is known, CharacterStats.SilenceActive, SPL-166);
    /// - not by a creature that can take no actions (ConditionRules.DeniesAllActions), and not while grappling (PHB
    ///   p.156: only the grapple actions, the reading total defense applies).
    /// A null <paramref name="summon"/> asks whether the caster can dismiss any of its summons. Pure: no log, no state change.
    /// </summary>
    internal Legality CheckDismissSummon(CharacterController caster, CharacterController summon)
    {
        Legality alive = ExecutorUtil.Alive(caster);
        if (!alive.Ok)
            return alive;
        if (summon == null)
        {
            Legality first = Legality.Refused(LegalityBar.Resource, "no summon of this creature can be dismissed");
            for (int i = 0; i < _activeSummons.Count; i++)
            {
                ActiveSummonInstance s = _activeSummons[i];
                if (s == null || s.Controller == null || !ReferenceEquals(s.Caster, caster))
                    continue;
                Legality one = CheckDismissSummon(caster, s.Controller);
                if (one.Ok)
                    return one;
                first = one;
            }
            return first;
        }

        ActiveSummonInstance active = GetActiveSummon(summon);
        if (active == null || summon.IsRemovedFromPlay)
            return Legality.Refused(LegalityBar.Target, "it is not an active summon");
        if (!ReferenceEquals(active.Caster, caster))
        {
            string casterName = active.Caster != null && active.Caster.Stats != null ? active.Caster.Stats.CharacterName : "its caster";
            return Legality.Refused(LegalityBar.Target, $"only {casterName}, its caster, can dismiss it (PHB p.176)");
        }
        if (!IsDismissibleSummonSpell(active.SourceSpellId))
            return Legality.Refused(LegalityBar.Target, "the spell that summoned it is not dismissible (PHB p.176)");
        if (ConditionRules.DeniesAllActions(caster))
            return Legality.Refused(LegalityBar.Condition, "a creature that can take no actions cannot dismiss a spell (PHB p.307-311)");
        if (caster.IsGrappling())
            return Legality.Refused(LegalityBar.Condition, "a grappling creature can take only the grapple actions (PHB p.156)");

        SpellData spell = SpellDatabase.GetSpell(active.SourceSpellId);
        if (spell == null)
            return Legality.Refused(LegalityBar.Other, "the summon's spell is unknown");
        if (spell.HasVerbalComponent && caster.Stats.SilenceActive)
            return Legality.Refused(LegalityBar.Condition, "the words of dismissal cannot be spoken inside a Silence (PHB p.176, p.279)");
        int range = CasterLevelRules.RangeSquares(caster, spell);
        int distance = CasterLevelRules.DistanceToTarget(caster, summon);
        if (range > 0 && distance > range)
            return Legality.Refused(LegalityBar.Range, $"the summon is {distance * 5} ft. away, beyond the spell's {range * 5} ft. range (PHB p.176)");
        if (!ActionCosts.CanAfford(caster, ActionCostType.Standard))
            return Legality.Refused(LegalityBar.Action, "dismissing a spell is a standard action (PHB p.176)");
        return Legality.Allowed();
    }

    /// <summary>
    /// Dismisses <paramref name="summon"/> for <paramref name="caster"/> (SPL-336): <see cref="CheckDismissSummon"/>, the
    /// standard action paid (ActionCosts.TryPay; no AoO), the dismissal line, then the summon leaves play at once through
    /// DespawnSummonWithEffect (CRE-312). False, with nothing changed, when the rule refuses.
    /// </summary>
    internal bool TryDismissSummon(CharacterController caster, CharacterController summon, out Legality refusal)
    {
        refusal = CheckDismissSummon(caster, summon);
        if (refusal.Ok && summon == null)
            refusal = Legality.Refused(LegalityBar.Target, "no summon chosen");
        if (!refusal.Ok)
            return false;
        if (!ActionCosts.TryPay(caster, ActionCostType.Standard))
        {
            refusal = Legality.Refused(LegalityBar.Action, "dismissing a spell is a standard action (PHB p.176)");
            return false;
        }

        ActiveSummonInstance active = GetActiveSummon(summon);
        CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("✋", $"{PartyLog.Who(caster)} dismisses {PartyLog.Who(summon)} (standard action, PHB p.176)."));
        _activeSummons.Remove(active);
        StartCoroutine(DespawnSummonWithEffect(active, "dismissed"));
        UpdateAllStatsUI();
        return true;
    }

    // ═══════════════════════════════════════════════════════════════════
    //  EMANATION / MAGIC CIRCLE — delegated to EffectService
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>Delegates to <see cref="EffectService.RegisterEmanation"/>.</summary>
    public void RegisterEmanation(EmanationEffectData emanation)
        => EffectService.RegisterEmanation(emanation);

    /// <summary>Delegates to <see cref="EffectService.UnregisterEmanation"/>.</summary>
    public void UnregisterEmanation(CharacterController centerCreature)
        => EffectService.UnregisterEmanation(centerCreature);

    /// <summary>Delegates to <see cref="EffectService.TickEmanations"/>.</summary>
    public void TickEmanations()
        => EffectService.TickEmanations();

    /// <summary>Delegates to <see cref="EffectService.GetActiveEmanations"/>.</summary>
    public List<EmanationEffectData> GetActiveEmanations()
        => EffectService.GetActiveEmanations();

    /// <summary>Delegates to <see cref="EffectService.GetActiveEmanationsOfType{T}"/>.</summary>
    public List<T> GetActiveEmanationsOfType<T>() where T : EmanationEffectData
        => EffectService.GetActiveEmanationsOfType<T>();

    /// <summary>Delegates to <see cref="EffectService.RegisterMagicCircle"/>.</summary>
    public void RegisterMagicCircle(MagicCircleEffectData data)
        => EffectService.RegisterMagicCircle(data);

    /// <summary>Delegates to <see cref="EffectService.RemoveMagicCircle"/>.</summary>
    public void RemoveMagicCircle(CharacterController centerCreature)
        => EffectService.RemoveMagicCircle(centerCreature);

    /// <summary>Delegates to <see cref="EffectService.GetMagicCircleBenefitsAgainst"/>.</summary>
    public AlignmentProtectionBenefits GetMagicCircleBenefitsAgainst(CharacterController creature, Alignment sourceAlignment)
        => EffectService.GetMagicCircleBenefitsAgainst(creature, sourceAlignment);

    /// <summary>Delegates to <see cref="EffectService.IsProtectedByMagicCircle"/>.</summary>
    public bool IsProtectedByMagicCircle(CharacterController creature, AlignmentProtectionType wardedAlignment)
        => EffectService.IsProtectedByMagicCircle(creature, wardedAlignment);

    /// <summary>Delegates to <see cref="EffectService.IsInAnyMagicCircle"/>.</summary>
    public bool IsInAnyMagicCircle(CharacterController creature)
        => EffectService.IsInAnyMagicCircle(creature);

    /// <summary>Delegates to <see cref="EffectService.GetActiveMagicCircles"/>.</summary>
    public List<MagicCircleEffectData> GetActiveMagicCircles()
        => EffectService.GetActiveMagicCircles();

    /// <summary>Delegates to <see cref="EffectService.GetMagicCircleOnCreature"/>.</summary>
    public MagicCircleEffectData GetMagicCircleOnCreature(CharacterController creature)
        => EffectService.GetMagicCircleOnCreature(creature);

    private void ShowSummonCreatureSelectionMenu(CharacterController caster, SpellData spell)
    {
        if (caster == null || spell == null)
        {
            ShowActionChoices();
            return;
        }

        int spellLevel = SummonMonsterLists.GetSummonMonsterSpellLevel(spell.SpellId);
        if (spellLevel <= 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("", $"{spell.Name} is not recognized as a Summon Monster spell."));
            ShowActionChoices();
            return;
        }

        List<int> availableListLevels = SummonMonsterLists.GetAvailableListLevelsForSpell(spell.SpellId);
        if (availableListLevels == null || availableListLevels.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("", $"No summon list levels available for {spell.Name}."));
            EndPendingCast();
            ShowActionChoices();
            return;
        }

        Dictionary<int, List<SummonMonsterOption>> optionsByLevel = new Dictionary<int, List<SummonMonsterOption>>();
        for (int i = 0; i < availableListLevels.Count; i++)
        {
            int listLevel = availableListLevels[i];
            optionsByLevel[listLevel] = GetSummonOptionsForSpell(spell, caster, listLevel);
        }

        bool hasAnySummonOption = optionsByLevel.Values.Any(v => v != null && v.Count > 0);
        if (!hasAnySummonOption)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("", $"No valid summon options for {spell.Name} ({caster.Stats.CharacterAlignment})."));
            EndPendingCast();
            ShowActionChoices();
            return;
        }

        int defaultListLevel = Mathf.Clamp(spellLevel, 1, availableListLevels[availableListLevels.Count - 1]);

        CombatUI?.ShowSummonCreatureSelection(
            spellName: spell.Name,
            spellLevel: spellLevel,
            availableListLevels: availableListLevels,
            defaultListLevel: defaultListLevel,
            getCreatureOptionsForLevel: selectedLevel =>
            {
                if (!optionsByLevel.TryGetValue(selectedLevel, out List<SummonMonsterOption> levelOptions) || levelOptions == null)
                    return new List<string>();

                return levelOptions.ConvertAll(o => o.BuildUiLabel());
            },
            getCountRangeTextForLevel: selectedLevel => BuildSummonCountRangeText(spell, selectedLevel),
            restrictionHint: SummonMonsterLists.GetSummonRestrictionHint(caster.Stats),
            onSelect: (selectedLevel, selectedIndex) =>
            {
                if (!optionsByLevel.TryGetValue(selectedLevel, out List<SummonMonsterOption> levelOptions)
                    || levelOptions == null
                    || selectedIndex < 0
                    || selectedIndex >= levelOptions.Count)
                {
                    ShowActionChoices();
                    return;
                }

                UiCastChoicesForAnswer.SummonListLevel = selectedLevel;
                UiCastChoicesForAnswer.SummonSelection = levelOptions[selectedIndex];
                UiCastChoicesForAnswer.SummonCountInfo = SummonMonsterLists.GetCreatureCountInfo(spellLevel, selectedLevel);
                _pendingAttackMode = PendingAttackMode.CastSpell;
                CurrentSubPhase = PlayerSubPhase.SelectingAttackTarget;
                ShowSummonPlacementTargets(caster, spell);
            },
            onCancel: () =>
            {
                EndPendingCast();
                ShowActionChoices();
            });
    }

    private int CalculateSummonSwarmRangeFeet(int casterLevel)
    {
        return 25 + (5 * Mathf.Max(0, casterLevel / 2));
    }

    private List<string> BuildSummonSwarmChoiceNpcIds()
    {
        string[] preferred = { "bat_swarm", "rat_swarm", "spider_swarm" };
        var validIds = new List<string>();

        for (int i = 0; i < preferred.Length; i++)
        {
            if (NPCDatabase.Get(preferred[i]) != null)
                validIds.Add(preferred[i]);
        }

        return validIds;
    }

    private List<string> BuildSummonSwarmChoiceLabels()
    {
        List<string> npcIds = BuildSummonSwarmChoiceNpcIds();
        var labels = new List<string>();

        for (int i = 0; i < npcIds.Count; i++)
        {
            NPCDefinition def = NPCDatabase.Get(npcIds[i]);
            if (def == null)
                continue;

            string special = "Swarm";
            if (def.SwarmTraits != null)
            {
                if (def.SwarmTraits.HasWounding)
                    special = "Wounding";
                else if (def.SwarmTraits.HasDisease)
                    special = "Disease";
                else if (def.SwarmTraits.HasPoison)
                    special = "Poison";
            }

            int approxAc = 10 + def.NaturalArmorBonus + CharacterStats.GetModifier(def.DEX) + def.SizeCategory.GetAttackAndAcModifier();
            labels.Add($"{def.Name}\n  {def.HitDice} HD, {Mathf.Max(1, def.BaseHitDieHP)} HP, AC {approxAc}\n  Damage: {SwarmRules.DamageDiceText(def.HitDice)}\n  Special: {special}");
        }

        return labels;
    }

    private void ShowSummonSwarmSelectionMenu(CharacterController caster, SpellData spell)
    {
        if (caster == null || spell == null || CombatUI == null)
        {
            ShowActionChoices();
            return;
        }

        List<string> ids = BuildSummonSwarmChoiceNpcIds();
        List<string> labels = BuildSummonSwarmChoiceLabels();
        if (ids.Count == 0 || labels.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", "No swarm creatures are available in the NPC database."));
            ShowActionChoices();
            return;
        }

        CombatUI.ShowPickUpItemSelection(
            actorName: caster.Stats != null ? caster.Stats.CharacterName : "Caster",
            itemOptions: labels,
            onSelect: idx =>
            {
                if (idx < 0 || idx >= ids.Count)
                {
                    ShowActionChoices();
                    return;
                }

                UiCastChoicesForAnswer.SummonSwarmNpcId = ids[idx];
                _pendingAttackMode = PendingAttackMode.CastSpell;
                CurrentSubPhase = PlayerSubPhase.SelectingAttackTarget;
                ShowSummonSwarmPlacementTargets(caster, spell);
            },
            onCancel: () =>
            {
                EndPendingCast();
                ShowActionChoices();
            },
            titleOverride: "SUMMON SWARM - Select Swarm Type",
            bodyOverride: "⚠ WARNING: Swarm is UNCONTROLLED!\nWill attack nearest creature (friend or foe).\nRequires concentration; after concentration ends, it lasts 2 more rounds.");
    }

    private void ShowSummonSwarmPlacementTargets(CharacterController caster, SpellData spell)
    {
        if (caster == null || spell == null || string.IsNullOrWhiteSpace(_pendingSummonSwarmNpcId))
        {
            ShowActionChoices();
            return;
        }

        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        CombatUI.SetActionButtonsVisible(false);

        int rangeSquares = Mathf.Max(1, CasterLevelRules.RangeSquares(caster, spell));
        List<SquareCell> cells = Grid.GetCellsInRange(caster.GridPosition, rangeSquares);

        foreach (SquareCell cell in cells)
        {
            if (cell == null)
                continue;

            int dist = SquareGridUtils.GetDistance(caster.GridPosition, cell.Coords);
            if (dist > rangeSquares)
                continue;
            // Range and line of effect (SummonPlacementRefusal with no room test: a swarm may share a space).
            if (SummonPlacementRefusal(caster, cell.Coords, rangeSquares, 0) != null)
                continue;

            cell.SetHighlight(HighlightType.SpellTarget);
            _highlightedCells.Add(cell);
        }

        HighlightCharacterFootprint(caster, HighlightType.Selected);

        int feet = CalculateSummonSwarmRangeFeet(CasterLevelRules.ForCaster(caster, spell));
        CombatUI.SetTurnIndicator($"✦ {spell.Name}: place swarm ({_pendingSummonSwarmNpcId}) | Range: {feet} ft | Occupied squares allowed | Right-click to cancel");
    }

    private void ShowSummonPlacementTargets(CharacterController caster, SpellData spell)
    {
        if (caster == null || spell == null || _pendingSummonSelection == null)
        {
            ShowActionChoices();
            return;
        }

        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        CombatUI.SetActionButtonsVisible(false);

        int range = CasterLevelRules.RangeSquares(caster, spell);
        if (range <= 0) range = 1;
        List<SquareCell> cells = Grid.GetCellsInRange(caster.GridPosition, range);
        // The squares the cast core's summon test accepts for the chosen creature (range, room for its space, line of
        // effect; SummonPlacementRefusal, batch 11 step 27), the same test the AI's square meets.
        NPCDefinition selectionDef = NPCDatabase.Get(_pendingSummonSelection.NpcDefinitionId);
        int selectionSize = selectionDef != null ? selectionDef.SizeCategory.GetSpaceWidthSquares() : 1;

        foreach (var cell in cells)
        {
            int dist = SquareGridUtils.GetDistance(caster.GridPosition, cell.Coords);
            if (dist > range) continue;

            cell.SetHighlight(HighlightType.SpellRange);

            if (SummonPlacementRefusal(caster, cell.Coords, range, selectionSize) == null)
            {
                cell.SetHighlight(HighlightType.SpellTarget);
                _highlightedCells.Add(cell);
            }
        }

        HighlightCharacterFootprint(caster, HighlightType.Selected);

        string listLevelLabel = _pendingSummonListLevel > 0
            ? SummonMonsterLists.ToRomanLevel(_pendingSummonListLevel)
            : "?";
        string countPreview = _pendingSummonCountInfo != null
            ? _pendingSummonCountInfo.RangeText
            : BuildSummonCountRangeText(spell, Mathf.Max(1, _pendingSummonListLevel));

        CombatUI.SetTurnIndicator($"✦ {spell.Name} (List {listLevelLabel}): Place {_pendingSummonSelection.BuildUiLabel()} | {countPreview} | Range: {range * 5} ft | Right-click to cancel");
    }


    // AoO confirmation state (shared by movement, spellcasting, standing from prone, etc.)
    private bool _waitingForAoOConfirmation;
    private AoOProvokingActionInfo _pendingAoOAction;

    // Spellcast cancellation recovery (AoO prompt cancel should not spend actions/slots).
    private bool _spellcastProvocationCancelled;
    // The snapshot of the open PC cast (CastResourceSnapshot, Spell/Casting/Core; moves onto CastContext with the cast core).
    private CastResourceSnapshot _pendingSpellcastSnapshot;

    private void ShowMovementRange(CharacterController pc, int maxRangeOverride = -1)
    {
        InvalidatePreviewThreats(); // whom it sees may have changed since the last move, without a move (batch 17 step 22)
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();

        if (_movementService == null || pc == null)
            return;

        // A tumble at half speed halves one move's range (combat basics step 14, D5; PHB p.84).
        int resolvedMaxRange = maxRangeOverride >= 0 ? maxRangeOverride : TumbleRules.BudgetSquares(GetCurrentMoveRangeSquares(pc), _uiTumbleMode);
        // With a height chosen (DC9, batch 16 step 7) the squares a flight at that height reaches, the own square too.
        List<SquareCell> moveCells = _movementService.CalculateMovementRange(pc, resolvedMaxRange,
            UiMoveChangesHeight(pc) ? _uiMoveElevationFeet : null);
        for (int i = 0; i < moveCells.Count; i++)
        {
            SquareCell cell = moveCells[i];
            if (cell == null)
                continue;

            cell.SetHighlight(HighlightType.Move);
            _highlightedCells.Add(cell);
        }

        HighlightCharacterFootprint(pc, HighlightType.Selected);
    }


    private List<Vector2Int> GetAdjacentSquares(Vector2Int origin)
    {
        if (_movementService != null)
            return _movementService.GetAdjacentSquares(origin);

        Vector2Int[] neighbors = SquareGridUtils.GetNeighbors(origin);
        return new List<Vector2Int>(neighbors);
    }

    // Public delegation helpers for movement-aware systems.
    public bool ValidateGridPosition(Vector2Int position) => _movementService != null && _movementService.ValidateGridPosition(position);
    public bool IsSquareOccupied(Vector2Int position, CharacterController ignore = null) => _movementService != null && _movementService.IsSquareOccupied(position, ignore);
    public CharacterController GetCharacterAtPosition(Vector2Int position, CharacterController ignore = null) => _movementService != null ? _movementService.GetCharacterAtPosition(position, ignore) : null;
    public bool IsPositionBlocked(Vector2Int position, int moverSizeSquares = 1, CharacterController mover = null) => _movementService == null || _movementService.IsPositionBlocked(position, moverSizeSquares, mover);
    public int CalculateDistance(Vector2Int from, Vector2Int to, bool chebyshev = false) => _movementService != null ? _movementService.CalculateDistance(from, to, chebyshev) : (chebyshev ? SquareGridUtils.GetChebyshevDistance(from, to) : SquareGridUtils.GetDistance(from, to));
    public List<Vector2Int> GetSquaresInRange(Vector2Int origin, int range, bool includeOrigin = false) => _movementService != null ? _movementService.GetSquaresInRange(origin, range, includeOrigin) : new List<Vector2Int>();
    public int GetMovementCost(Vector2Int start, List<Vector2Int> path) => _movementService != null ? _movementService.GetMovementCost(start, path) : SquareGridUtils.CalculatePathCost(start, path ?? new List<Vector2Int>());
    public AoOPathResult FindPath(CharacterController mover, Vector2Int destination, bool avoidThreats = true, int? maxRangeOverride = null, bool allowThroughAllies = true, bool allowThroughEnemies = false, bool suppressFirstSquareAoO = false)
        => _movementService != null
            ? _movementService.FindPath(mover, destination, avoidThreats, maxRangeOverride, allowThroughAllies, allowThroughEnemies, suppressFirstSquareAoO)
            : new AoOPathResult();
    /// <summary>The search behind <see cref="FindPath(CharacterController, Vector2Int, bool, int?, bool, bool, bool)"/>, for a decision that weighs many squares (<see cref="MovementService.OpenMoveSearch"/>).</summary>
    public MoveSearch OpenMoveSearch(CharacterController mover, bool avoidThreats = true, int? maxRangeOverride = null, bool allowThroughAllies = true, bool allowThroughEnemies = false, bool suppressFirstSquareAoO = false, List<CharacterController> attackers = null)
        => _movementService != null
            ? _movementService.OpenMoveSearch(mover, avoidThreats, maxRangeOverride, allowThroughAllies, allowThroughEnemies, suppressFirstSquareAoO, attackers)
            : MoveSearch.None;
    public AoOPathResult FindPath(CharacterController mover, Vector2Int destination, HashSet<Vector2Int> threatenedSquares, int maxRangeOverride, bool allowThroughAllies = true, bool allowThroughEnemies = false, bool suppressFirstSquareAoO = false)
        => _movementService != null
            ? _movementService.FindPath(mover, destination, threatenedSquares, maxRangeOverride, allowThroughAllies, allowThroughEnemies, suppressFirstSquareAoO: suppressFirstSquareAoO)
            : new AoOPathResult();
    /// <summary>The run's straight line to <paramref name="destination"/> within <paramref name="maxRange"/> squares
    /// (<see cref="MovementService.FindRunPath"/>; combat basics step 13, R5). Null path: refused, with <paramref name="refusal"/>.</summary>
    public AoOPathResult FindRunPath(CharacterController mover, Vector2Int destination, int maxRange, out string refusal, List<CharacterController> attackers = null)
    {
        refusal = "no movement service";
        return _movementService != null ? _movementService.FindRunPath(mover, destination, maxRange, out refusal, attackers) : new AoOPathResult();
    }
    /// <summary>The run's budget in squares (<see cref="RunRules.BudgetSquares"/>: one move's budget times the run multiplier).</summary>
    public int GetRunMoveRangeSquares(CharacterController character) => RunRules.BudgetSquares(character);
    public List<AoOThreatInfo> CheckForAoO(CharacterController mover, List<Vector2Int> path, bool suppressFirstSquareAoO = false)
        => _movementService != null ? _movementService.CheckForAoO(mover, path, suppressFirstSquareAoO) : new List<AoOThreatInfo>();
    public CombatResult TriggerAoO(CharacterController threatener, CharacterController target)
        => _movementService != null ? _movementService.TriggerAoO(threatener, target) : ThreatSystem.ExecuteAoO(threatener, target, isFromMovement: true);
    public bool CanTake5FootStep(CharacterController character, Vector2Int destination)
        => _movementService != null && _movementService.CanTake5FootStep(character, destination);

    // Public delegation helpers for condition-aware systems.
    public void ApplyCondition(
        CharacterController target,
        CombatConditionType type,
        int rounds,
        CharacterController source = null,
        object data = null,
        bool expiresAtEndOfTurn = false,
        bool expiresAtStartOfTurn = false,
        string sourceNameOverride = null,
        string sourceCategory = "Unknown",
        string sourceId = null)
        => _conditionService?.ApplyCondition(target, type, rounds, source, data, expiresAtEndOfTurn, expiresAtStartOfTurn, sourceNameOverride, sourceCategory, sourceId);
    public bool RemoveCondition(CharacterController target, CombatConditionType type)
        => _conditionService != null && _conditionService.RemoveCondition(target, type);
    public int RemoveAllConditions(CharacterController target)
        => _conditionService != null ? _conditionService.RemoveAllConditions(target) : 0;
    public bool HasCondition(CharacterController target, CombatConditionType type)
        => _conditionService != null && _conditionService.HasCondition(target, type);
    public int GetConditionDuration(CharacterController target, CombatConditionType type)
        => _conditionService != null ? _conditionService.GetConditionDuration(target, type) : 0;
    public List<ConditionService.ActiveCondition> GetActiveConditions(CharacterController target)
        => _conditionService != null ? _conditionService.GetActiveConditions(target) : new List<ConditionService.ActiveCondition>();
    /// <summary>The tracked condition as it stands (<see cref="ConditionService.Peek"/>), or null: a read that writes nothing.</summary>
    internal ConditionService.ActiveCondition PeekCondition(CharacterController target, CombatConditionType type)
        => _conditionService != null ? _conditionService.Peek(target, type) : null;

    public int GetCurrentMoveRangeSquares(CharacterController target)
    {
        if (target == null || target.Stats == null)
            return 0;

        // A grappling creature (grappler, grappled or pinned) takes no ordinary movement (move,
        // run, charge, withdraw, forced flight): it moves only with the grapple's own move action
        // (PHB p.156-157), which reads GetMoveRangeSquaresIgnoringGrapple. Grapplers usually share
        // a square, and path-finding accepts a shared start square (CMB-122), so this budget is
        // what keeps them in the grapple. Shared by the PC UI, the AI and the compulsion controllers.
        if (target.IsGrappling())
            return 0;

        return GetMoveRangeSquaresIgnoringGrapple(target);
    }

    /// <summary>
    /// Movement budget before the grapple rule: web, prone and speed only. Used by the grapple's
    /// own "move at half speed" action (PHB p.157); everything else reads
    /// <see cref="GetCurrentMoveRangeSquares"/>.
    /// </summary>
    public int GetMoveRangeSquaresIgnoringGrapple(CharacterController target)
    {
        if (target == null || target.Stats == null)
            return 0;

        if (IsEntangledByWeb(target))
            return 0;

        // A prone creature takes no ordinary movement (move, run, charge, withdraw, forced flight):
        // it stands up first or crawls 5 ft as its own move action (PHB p.142-143, CMB-074).
        // Its speed is unchanged; only this movement budget is zero.
        if (target.Stats.IsProne)
            return 0;

        return Mathf.Max(0, target.Stats.MoveRange);
    }

    public bool TryGetConfusedTurnDecisionForAI(CharacterController actor, out ConfusedBehaviorController.ConfusedTurnDecision decision)
    {
        _confusedBehaviorController ??= new ConfusedBehaviorController();
        return _confusedBehaviorController.TryRollDecision(this, actor, out decision);
    }

    public IEnumerator ExecuteConfusedTurnDecisionForAI(CharacterController actor, ConfusedBehaviorController.ConfusedTurnDecision decision)
    {
        _confusedBehaviorController ??= new ConfusedBehaviorController();
        yield return StartCoroutine(_confusedBehaviorController.ExecuteDecision(this, actor, decision));
    }

    public bool TryGetCharmedTurnDecisionForAI(CharacterController actor, out CharmedBehaviorController.CharmedTurnDecision decision)
    {
        _charmedBehaviorController ??= new CharmedBehaviorController();
        return _charmedBehaviorController.TryBuildDecision(this, actor, out decision);
    }

    public IEnumerator ExecuteCharmedTurnDecisionForAI(CharacterController actor, CharmedBehaviorController.CharmedTurnDecision decision)
    {
        _charmedBehaviorController ??= new CharmedBehaviorController();
        yield return StartCoroutine(_charmedBehaviorController.ExecuteDecision(this, actor, decision));
    }

    public bool TryGetFascinatedTurnDecisionForAI(CharacterController actor, out FascinatedBehaviorController.FascinatedTurnDecision decision)
    {
        _fascinatedBehaviorController ??= new FascinatedBehaviorController();
        return _fascinatedBehaviorController.TryBuildDecision(this, actor, out decision);
    }

    public bool TryGetFrightenedTurnDecisionForAI(CharacterController actor, out FrightenedBehaviorController.FrightenedTurnDecision decision)
    {
        _frightenedBehaviorController ??= new FrightenedBehaviorController();
        return _frightenedBehaviorController.TryBuildDecision(this, actor, out decision);
    }

    public IEnumerator ExecuteFrightenedTurnDecisionForAI(CharacterController actor, FrightenedBehaviorController.FrightenedTurnDecision decision,
        FrightenedBehaviorController.FlightResult result = null)
    {
        _frightenedBehaviorController ??= new FrightenedBehaviorController();
        yield return StartCoroutine(_frightenedBehaviorController.ExecuteDecision(this, actor, decision, result));
    }

    // Public delegation helpers for AIService.
    public NPCAIBehavior GetNPCBehaviorForAI(CharacterController npc)
    {
        int npcIdx = NPCs.IndexOf(npc);
        return (npcIdx >= 0 && npcIdx < _npcAIBehaviors.Count)
            ? _npcAIBehaviors[npcIdx]
            : NPCAIBehavior.AggressiveMelee;
    }


    public IEnumerator ExecuteGrappleRestrictedTurnForAI(CharacterController npc)
        => AI_GrappleRestrictedTurn(npc);

    public IEnumerator ExecuteSummonedCreatureTurnForAI(CharacterController npc)
        => AI_SummonedCreature(npc);

    public bool ShouldNPCUseChargeForAI(CharacterController npc, CharacterController target)
        => _aiService != null ? _aiService.ShouldNPCCharge(npc, target) : false;

    /// <summary>Exposes charge path validation for AIService.</summary>
    public bool CanChargeTargetForAI(CharacterController npc, CharacterController target)
        => CanChargeTarget(npc, target, logFailures: false);

    /// <summary>Charge legality for the AI; forBullRush plans a bull rush charge (PHB p.154, CMB-102).</summary>
    public bool CanChargeTargetForAI(CharacterController npc, CharacterController target, bool forBullRush)
        => CanChargeTarget(npc, target, logFailures: false, forBullRush: forBullRush);

    public IEnumerator NPCExecuteChargeForAI(CharacterController npc, CharacterController target)
        => NPCExecuteCharge(npc, target);

    /// <summary>NPC charge; bullRush ends it with the shared charge bull rush (ResolveChargeBullRush). Through the catalog's charge entry (batch 13 step 6).</summary>
    public IEnumerator NPCExecuteChargeForAI(CharacterController npc, CharacterController target, bool bullRush)
        => NPCExecuteCharge(npc, target, bullRush);

    /// <summary>
    /// An NPC, summon or compulsion move through the one move executor (ExecuteMoveAction, batch 13 step 9) with the
    /// caller's <see cref="MoveRequest"/> (MoveRequest.ForAI: who pays; spent before the first step, D3); its Attempt says
    /// whether it started and why not (no path, or the shared movement legality: refused, nothing spent).
    /// </summary>
    public IEnumerator MoveCharacterAlongComputedPathForAI(MoveRequest request)
    {
        ApplyAiPlannedHeight(request);
        return RunAIActionInline(AiMoveContext(ActionIds.Move, request), new ActionOutcome());
    }

    /// <summary>
    /// The height an AI move ends at, from the plan the AI's move choice made for it (batch 16 step 8, DC10;
    /// AIService.ApplyPlannedHeight): the AI move wrappers and the catalog's AI move request call it, the PC's moves never.
    /// </summary>
    internal void ApplyAiPlannedHeight(MoveRequest request)
    {
        if (_aiService != null)
            _aiService.ApplyPlannedHeight(request);
    }

    /// <summary>
    /// The catalog context of an AI move or withdraw (batch 13 steps 6 and 9): the move entry with the caller's request,
    /// whose attempt the caller reads.
    /// </summary>
    private static ActionContext AiMoveContext(string id, MoveRequest request)
    {
        ActionContext ctx = ActionContext.For(id, request != null ? request.Mover : null, ActorSource.AI);
        if (request != null)
        {
            if (request.Attempt == null)
                request.Attempt = new MoveAttempt();
            ctx.Cell = request.Destination;
        }
        ctx.CoreRequest = request;
        return ctx;
    }

    /// <summary>
    /// An NPC or compulsion withdraw: the full-round withdraw, or a Restricted Withdraw (a standard action at speed) for a
    /// creature limited to a single action (PHB p.143-144), paid by the executor. Refused by the shared movement legality
    /// with a log.
    /// </summary>
    public IEnumerator ExecuteWithdrawMovementForAI(CharacterController mover, Vector2Int destination, float secondsPerStep, MoveAttempt attempt = null)
        => RunAIActionInline(AiMoveContext(ActionIds.Withdraw, MoveRequest.ForAIWithdraw(mover, destination, secondsPerStep, attempt)), new ActionOutcome());

    /// <summary>
    /// An NPC or compulsion run (combat basics step 13, CMB-202; the frightened flight's run, AI-044): the catalog's run
    /// entry with MoveRequest.ForAIRun, the straight line within the run budget, its own full-round action paid by the
    /// executor. Refused by the shared movement legality, the line or the Constitution limit with a log, nothing spent.
    /// </summary>
    public IEnumerator ExecuteRunMovementForAI(CharacterController mover, Vector2Int destination, float secondsPerStep, MoveAttempt attempt = null)
        => RunAIActionInline(AiMoveContext(ActionIds.Run, MoveRequest.ForAIRun(mover, destination, secondsPerStep, attempt)), new ActionOutcome());

    /// <summary>
    /// The 5-foot full-round move of an NPC, a summon or a compelled creature too slow for a square (PHB p.163; batch 17 step
    /// 4b, MinimumMoveRules): the catalog's entry, paid by the executor. Refused with a log and nothing spent.
    /// </summary>
    public IEnumerator ExecuteMinimumMoveForAI(CharacterController mover, Vector2Int destination, float secondsPerStep, MoveAttempt attempt = null)
        => RunAIActionInline(AiMoveContext(ActionIds.MinimumMove, MoveRequest.ForAIFullRound(MoveKind.MinimumMove, mover, destination, secondsPerStep, attempt)), new ActionOutcome());

    /// <summary>
    /// The NPC maneuver executor for a maneuver the AI (or a scripted step) chose: <paramref name="attackType"/> through the
    /// maneuver core (ManeuverRequest.ForAI, ExecuteManeuver). True when it acted (the cost was spent).
    /// </summary>
    public bool TryNPCSpecialAttackByTypeForAI(CharacterController npc, CharacterController target, SpecialAttackType attackType)
        => TryNPCSpecialAttackIfBeneficial(npc, target, attackType, out _);

    /// <summary>
    /// As <see cref="TryNPCSpecialAttackByTypeForAI(CharacterController, CharacterController, SpecialAttackType)"/>, and
    /// reports whether the maneuver succeeded (read by the static suites and logs; no AI choice keeps it since the AI-060
    /// stopgap's turn memory was deleted, batch 14 step 9).
    /// </summary>
    public bool TryNPCSpecialAttackByTypeForAI(CharacterController npc, CharacterController target, SpecialAttackType attackType, out bool succeeded)
        => TryNPCSpecialAttackIfBeneficial(npc, target, attackType, out succeeded);

    /// <summary>
    /// The no-profile proposer (<see cref="ChooseNPCFallbackManeuver"/>): the maneuver an AI-run creature with no AI profile
    /// proposes against <paramref name="target"/>, which DND35.AI.AiManeuverChooser then scores against the attack (batch 14
    /// step 9, AI-025: the one no-profile chooser).
    /// </summary>
    internal SpecialAttackType? ChooseNPCFallbackManeuverForAI(CharacterController npc, CharacterController target)
        => ChooseNPCFallbackManeuver(npc, target);

    /// <summary>
    /// NPC attack action for AI routines. <paramref name="tryStepManeuver"/>, when given, may replace
    /// any melee attack step with a maneuver (CMB-102); it returns true when it acted. <paramref name="maxSteps"/> caps
    /// the sequence's steps (1: the attack action alone, the catalog's attack entry); by default the sequence takes every
    /// step the action economy allows.
    /// </summary>
    public IEnumerator NPCPerformAttackForAI(
        CharacterController npc,
        CharacterController target,
        Func<CharacterController, CharacterController, bool> tryStepManeuver = null,
        int maxSteps = int.MaxValue)
    {
        // Through the catalog's attack entries (batch 13 step 6): the full attack entry when the sequence may take more
        // than one step and the full-round action is free, else the attack entry; the executor runs NPCPerformAttack with
        // these very arguments (ActionCore_NpcAttack).
        bool full = maxSteps > 1 && npc != null && npc.Actions != null && npc.Actions.HasFullRoundAction;
        ActionContext ctx = ActionContext.For(full ? ActionIds.FullAttack : ActionIds.Attack, npc, ActorSource.AI, target);
        ctx.CoreRequest = new NpcAttackRequest { MaxSteps = maxSteps };
        ctx.TryStepManeuver = tryStepManeuver;
        return RunAIActionInline(ctx, new ActionOutcome());
    }

    public bool TryNPCPerformSpellCastForAI(CharacterController npc, CharacterController target, SpellData spell)
        => TryNPCPerformSpellCastForAI(npc, target, spell, null);

    /// <summary>
    /// The NPC cast with <paramref name="metamagic"/> (a Scripted cast step's; null: the spell's own prepared metamagic,
    /// SpellCastRequest.ForAI; batch 11 step 21). The cast core runs the combat-end check after the cast, as for a PC's
    /// (batch 12 step 9, CORE-039).
    /// </summary>
    public bool TryNPCPerformSpellCastForAI(CharacterController npc, CharacterController target, SpellData spell, MetamagicData metamagic)
        => TryNPCPerformSpellCast(npc, target, spell, metamagic);

    /// <summary>
    /// The NPC area cast of <paramref name="spell"/> aimed at <paramref name="placement"/> (batch 11 step 25; the AI's aim
    /// search, AreaAimSearch); the cast core's area exit runs the combat-end check (batch 12 step 9, CORE-039).
    /// <paramref name="metamagic"/>: a Scripted cast step's (null: the spell's own prepared metamagic, SpellCastRequest.ForAI).
    /// </summary>
    public bool TryNPCPerformAreaSpellCastForAI(CharacterController npc, SpellData spell, AreaPlacement placement, MetamagicData metamagic = null)
        => TryNPCPerformAreaSpellCast(npc, spell, placement, metamagic);

    /// <summary>
    /// The NPC summon cast of <paramref name="spell"/> (batch 11 step 27, SPL-091; TryNPCPerformSummonSpellCast); the cast
    /// core runs the combat-end check (batch 12 step 9, CORE-039). <paramref name="metamagic"/> and
    /// <paramref name="destination"/>: a Scripted cast step's (null: the prepared slot's metamagic, the AI's square).
    /// </summary>
    public bool TryNPCPerformSummonSpellCastForAI(CharacterController npc, SpellData spell, MetamagicData metamagic = null, Vector2Int? destination = null)
        => TryNPCPerformSummonSpellCast(npc, spell, metamagic, destination);

    /// <summary>The NPC hold of a melee touch spell's charge (batch 11 step 27, SPL-115; TryNPCHoldTouchCharge).</summary>
    public bool TryNPCHoldTouchChargeForAI(CharacterController npc, SpellData spell, MetamagicData metamagic = null)
        => TryNPCHoldTouchCharge(npc, spell, metamagic);

    /// <summary>
    /// The NPC delivery of its held charge to <paramref name="target"/> (batch 11 step 27, SPL-115; TryNPCDeliverHeldCharge);
    /// the cast core's CombatEnd stage runs the combat-end check, as for the PC's delivery (batch 12 step 9, CORE-039).
    /// </summary>
    public bool TryNPCDeliverHeldChargeForAI(CharacterController npc, CharacterController target)
        => TryNPCDeliverHeldCharge(npc, target);

    /// <summary>
    /// The AI's legality filter for a summon (batch 11 step 27): <see cref="CheckLegality"/> on the request the NPC summon
    /// cast of <paramref name="spell"/> would build (SpellCastRequest.ForAISummon), then the AI decider's choices on a
    /// copy (a creature it may call and a square with room for it, AiFillSummonChoices) and the square's test
    /// (CheckSummonPlacementLegality), so the AI ranks only a summon the cast would make. "choice-refused" when it finds no
    /// creature or square. No side effect.
    /// </summary>
    internal CastOutcome CheckSummonLegalityForAI(CharacterController caster, SpellData spell)
    {
        SpellCastRequest probe = SpellCastRequest.ForAISummon(caster, spell);
        CastOutcome legality = CheckLegality(probe);
        if (legality.Kind == CastOutcomeKind.Refused)
            return legality;
        if (AiFillCasterChoices(probe) != CastChoiceFill.Filled)
            return new CastOutcome(CastOutcomeKind.Refused, CastStage.Legality, "choice-refused");
        return CheckSummonPlacementLegality(probe) ?? legality;
    }

    /// <summary>
    /// The AI's legality filter for holding <paramref name="spell"/>'s charge (batch 11 step 27): <see cref="CheckLegality"/>
    /// on the request TryNPCHoldTouchCharge would build (SpellCastRequest.ForAIHoldCharge). No side effect.
    /// </summary>
    internal CastOutcome CheckHoldLegalityForAI(CharacterController caster, SpellData spell)
        => CheckLegality(SpellCastRequest.ForAIHoldCharge(caster, spell));

    /// <summary>
    /// The AI's legality filter for delivering the held charge to <paramref name="target"/> (batch 11 step 27):
    /// <see cref="CheckLegality"/> on the delivery request (SpellCastRequest.ForAIHeldChargeDelivery: the target test and the
    /// touch's reach). Refused with no charge held. No side effect.
    /// </summary>
    internal CastOutcome CheckDeliveryLegalityForAI(CharacterController caster, CharacterController target)
    {
        SpellCastRequest request = SpellCastRequest.ForAIHeldChargeDelivery(caster, target);
        return request == null
            ? new CastOutcome(CastOutcomeKind.Refused, CastStage.Legality, "no-held-charge")
            : CheckLegality(request);
    }

    public bool HasActiveShieldSpellForAI(CharacterController target)
        => HasActiveShieldSpell(target);

    /// <summary>
    /// Everybody in the fight, the party first: for rules, which read the truth. An AI choice asks KnowledgeService.KnownTo for the
    /// creatures the chooser knows of (batch 17 step 17). The caller's own list.
    /// </summary>
    public List<CharacterController> GetCombatantsForRules()
        => GetAllCharacters();

    public bool IsEnemyTeamForAI(CharacterController source, CharacterController target)
        => TeamUtility.IsEnemy(source, target);

    public CharacterController GetTurnUndeadTurnerForAI(CharacterController undead)
        => GetTurnUndeadTurner(undead);

    public void RegisterTurnUndeadTrackerForAI(CharacterController undead, CharacterController turner)
        => RegisterTurnUndeadTracker(undead, turner);

    public float GetPlayerMoveSecondsPerStepForAI()
        => PlayerMoveSecondsPerStep;

    public bool CanTakeFiveFootStepForAI(CharacterController npc)
        => CanTakeFiveFootStep(npc);

    public bool CanTakeFiveFootStepToForAI(CharacterController npc, Vector2Int destination)
    {
        if (npc == null || _movementService == null)
            return false;

        return _movementService.CanTake5FootStep(npc, destination);
    }

    public bool TryTakeFiveFootStepForAI(CharacterController npc, Vector2Int destination)
    {
        if (npc == null || Grid == null)
            return false;

        SquareCell destinationCell = Grid.GetCell(destination);
        if (destinationCell == null)
            return false;

        // Through the catalog's 5-foot step entry (batch 13 step 6), whose executor runs ExecuteFiveFootStep.
        ActionContext ctx = ActionContext.For(ActionIds.FiveFootStep, npc, ActorSource.AI);
        ctx.Cell = destination;
        return RunAIActionNow(ctx).Performed;
    }

    private void CancelMovementSelection()
    {
        CharacterController pc = ActivePC;

        // An escaper finishes its escape by moving into a space adjacent to its former opponent (PHB p.156; D10): the escape
        // square selection cannot be cancelled while a square is free, so it stays open.
        if (_isFreeAdjacentGrappleMoveSelection && RefuseToSkipEscapeMove(_freeAdjacentGrappleMoveActor))
            return;

        if (_pathPreview != null) _pathPreview.HidePath();
        if (_hoverMarker != null) _hoverMarker.Hide();

        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        _uiMoveElevationFeet = null; // the move's height goes with the move mode (batch 16 step 7, DC9)
        _uiTumbleMode = TumbleMode.None; // the Tumble toggle goes with the move mode (combat basics step 14, D5)

        _waitingForAoOConfirmation = false;
        _pendingAoOAction = null;

        bool wasOverrunDestinationSelection = _isSelectingOverrunDestination;
        ClearOverrunDestinationSelectionState();
        ClearOverrunChoiceState();

        bool wasFreeAdjacentGrappleMoveSelection = _isFreeAdjacentGrappleMoveSelection;
        if (wasFreeAdjacentGrappleMoveSelection)
            ClearFreeAdjacentGrappleMoveSelectionState();

        bool wasGrappleMoveSelection = _isGrappleMoveSelection;
        if (wasGrappleMoveSelection)
            ClearGrappleMoveSelectionState();

        CombatUI?.HideAoOConfirmationPrompt();
        if (pc != null)
        {
            if (wasFreeAdjacentGrappleMoveSelection)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{PartyLog.Who(pc)} remains in place after ending the grapple."));
            }
            else
            {
                if (wasOverrunDestinationSelection)
                    CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{PartyLog.Who(pc)} cancels overrun destination selection."));
                else
                    CombatUI?.ShowCombatLog(wasGrappleMoveSelection
                        ? $"↩ {PartyLog.Who(pc)} chooses not to move after winning grapple control."
                        : (IsSelectingMoveAttackMove
                            ? $"↩ {PartyLog.Who(pc)} cancels {MoveAttackMoveRules.NameOf(_mamKind)}."
                            : _isSelectingWithdraw
                            ? $"↩ {PartyLog.Who(pc)} cancels Withdraw."
                            : _selectingFullRoundMove.HasValue
                                ? $"↩ {PartyLog.Who(pc)} cancels {(_selectingFullRoundMove == MoveKind.Run ? "Run" : "the 5-foot move")}."
                                : $"↩ {PartyLog.Who(pc)} cancels movement."));
            }
        }
        _selectingFullRoundMove = null;
        _mamStage = MoveAttackMoveStage.None; // combat basics step 18

        ShowActionChoices();
    }

    // ========== PATH PREVIEW ==========

    /// <summary>
    /// Update the dotted-line path preview during the movement phase.
    /// Called every frame from Update() — detects the cell under the mouse
    /// and shows the A* path from the active PC to that cell.
    /// </summary>
    /// <summary>
    /// Cached threatened squares for path preview (rebuilt when hovered cell changes).
    /// </summary>
    private HashSet<Vector2Int> _previewThreatenedSquares;

    /// <summary>
    /// Whether the threatened squares cache needs rebuilding (e.g., after turn change).
    /// </summary>
    private bool _previewThreatsDirty = true;

    /// <summary>The mover the cached threatened squares were built for (the set depends on its team).</summary>
    private CharacterController _previewThreatsMover;

    /// <summary>
    /// Mark the preview threat cache as dirty so it gets rebuilt on next hover.
    /// Call this when turn changes, characters move, or combat state changes.
    /// </summary>
    public void InvalidatePreviewThreats()
    {
        _previewThreatsDirty = true;
    }

    /// <summary>
    /// Build the set of all enemy-threatened squares for the given PC: the same set
    /// MovementService.FindPath(avoidThreats: true) routes the click path around, so the hover
    /// preview shows the path the click takes (ThreatSystem.GetSquaresThreatenedByEnemies, GRID-001).
    /// Cached per mover until invalidated to avoid per-frame recalculation.
    /// </summary>
    private HashSet<Vector2Int> GetPreviewThreatenedSquares(CharacterController pc)
    {
        if (!_previewThreatsDirty && _previewThreatenedSquares != null && _previewThreatsMover == pc)
            return _previewThreatenedSquares;

        _previewThreatenedSquares = ThreatSystem.GetSquaresThreatenedByEnemies(pc, KnownAttackersOf(pc) ?? GetAllCharacters());
        _previewThreatsMover = pc;
        _previewThreatsDirty = false;
        return _previewThreatenedSquares;
    }

    private void UpdatePathPreview()
    {
        if (_pathPreview == null)
            return;

        bool isMovementPreview = CurrentSubPhase == PlayerSubPhase.Moving && ActivePC != null;
        bool isFlamingSpherePreview = CurrentSubPhase == PlayerSubPhase.SelectingFlamingSphereTarget && _selectedFlamingSphereForControl != null;

        if (!isMovementPreview && !isFlamingSpherePreview)
        {
            if (_pathPreview.IsVisible) _pathPreview.HidePath();
            return;
        }

        if (_mainCam == null)
        {
            Debug.LogWarning("[PathPreview] Main camera is null; skipping preview update.");
            return;
        }

        if (Grid == null)
        {
            Debug.LogWarning("[PathPreview] Grid is null; skipping preview update.");
            if (_pathPreview.IsVisible) _pathPreview.HidePath();
            return;
        }

        if (_highlightedCells == null)
        {
            Debug.LogWarning("[PathPreview] Highlighted cell set is null; skipping preview update.");
            if (_pathPreview.IsVisible) _pathPreview.HidePath();
            return;
        }

        if (_inputService != null && _inputService.IsPointerOverUI())
        {
            if (_pathPreview.IsVisible) _pathPreview.HidePath();
            return;
        }

        Vector2 worldPoint = _inputService != null
            ? _inputService.GetMouseWorldPosition()
            : (Vector2)_mainCam.ScreenToWorldPoint(Input.mousePosition);
        Vector2Int gridCoord = SquareGridUtils.WorldToGrid(worldPoint);

        if (!_pathPreview.HasCoordChanged(gridCoord))
            return;

        SquareCell hoveredCell = Grid.GetCell(gridCoord);
        if (hoveredCell == null || !_highlightedCells.Contains(hoveredCell))
        {
            _pathPreview.HidePath();
            return;
        }

        if (isFlamingSpherePreview)
        {
            FlamingSphereEntity sphere = _selectedFlamingSphereForControl;
            if (sphere == null || gridCoord == sphere.GridPosition)
            {
                _pathPreview.HidePath();
                return;
            }

            if (!TryBuildFlamingSphereTravelPath(sphere, gridCoord, out List<Vector2Int> spherePath, out _)
                || spherePath == null
                || spherePath.Count <= 0)
            {
                _pathPreview.HidePath();
                return;
            }

            _pathPreview.ShowPath(sphere.GridPosition, spherePath, null);
            return;
        }

        CharacterController pc = ActivePC;
        // Spring Attack or Shot on the Run (combat basics step 18): the highlight shows the choices; no route preview.
        if (pc != null && IsOrdinaryMoveSelection && IsSelectingMoveAttackMove)
        {
            _pathPreview.HidePath();
            return;
        }
        // A run (combat basics step 13): its straight line, with the segments that provoke.
        if (pc != null && IsOrdinaryMoveSelection && _selectingFullRoundMove.HasValue)
        {
            UpdateRunPathPreview(pc, gridCoord);
            return;
        }
        // A flight that changes height (DC9, batch 16 step 7): the route at its heights and the cost on the turn indicator.
        if (pc != null && IsOrdinaryMoveSelection && UiMoveChangesHeight(pc))
        {
            UpdateFlightPathPreview(pc, gridCoord);
            return;
        }
        if (pc == null || gridCoord == pc.GridPosition)
        {
            _pathPreview.HidePath();
            return;
        }

        bool previewAllowThroughEnemies = _isSelectingOverrunDestination;
        bool previewIsSwarm = pc.Stats != null && pc.Stats.IsSwarm;
        HashSet<Vector2Int> threatenedSquares = previewAllowThroughEnemies
            ? null
            : GetPreviewThreatenedSquares(pc);

        int previewMaxRange = _isGrappleMoveSelection
            ? Mathf.Max(1, _grappleMoveMaxRangeSquares)
            : (_isFreeAdjacentGrappleMoveSelection ? 1 : UiMoveBudgetSquares(pc));
        // A swarm moves through and ends in enemy squares (MM p.316), as MovementService.FindPath allows it.
        // MovementService.FindPath also falls back to the direct route when the threat-avoiding one would stop
        // short, as the click path does (GRID-001).
        var pathResult = _movementService != null
            ? _movementService.FindPath(
                pc,
                gridCoord,
                threatenedSquares,
                previewMaxRange,
                allowThroughAllies: true,
                allowThroughEnemies: previewAllowThroughEnemies || previewIsSwarm,
                allowDestinationEnemyOverlap: previewIsSwarm)
            : Grid.FindPathAoOAware(
                pc.GridPosition,
                gridCoord,
                threatenedSquares,
                previewMaxRange,
                pc.GetVisualSquaresOccupied(),
                pc,
                allowThroughAllies: true,
                allowThroughEnemies: previewAllowThroughEnemies || previewIsSwarm,
                allowDestinationEnemyOverlap: previewIsSwarm);

        // A tumble may pass through an enemy's space when no other route reaches (MovementService.FindTumblePath; combat
        // basics step 14): the preview shows the route the click will take.
        if (_movementService != null && IsOrdinaryMoveSelection && !_isSelectingWithdraw && _uiTumbleMode != TumbleMode.None
            && (pathResult.Path == null || pathResult.Path.Count == 0 || pathResult.Path[pathResult.Path.Count - 1] != gridCoord))
            pathResult = _movementService.FindTumblePath(pc, gridCoord, avoidThreats: true, maxRange: previewMaxRange, attackers: KnownAttackersOf(pc));

        Debug.Log($"[PathPreview] mode={(previewAllowThroughEnemies ? "OverrunThroughEnemies" : "NormalMove")}, from=({pc.GridPosition.x},{pc.GridPosition.y}) to=({gridCoord.x},{gridCoord.y}), threatAware={(threatenedSquares != null)}");

        if (pathResult.Path != null && pathResult.Path.Count > 0)
        {
            var segmentThreatened = new List<bool>();
            bool hasThreatData = threatenedSquares != null;
            Vector2Int prev = pc.GridPosition;
            int segmentIndex = 0;
            foreach (var step in pathResult.Path)
            {
                bool leaving = hasThreatData && threatenedSquares.Contains(prev);
                if (_isSelectingWithdraw && segmentIndex == 0)
                    leaving = false;

                segmentThreatened.Add(leaving);
                prev = step;
                segmentIndex++;
            }

            _pathPreview.ShowPath(pc.GridPosition, pathResult.Path, segmentThreatened);
        }
        else
        {
            _pathPreview.HidePath();
        }
    }

    /// <summary>
    /// The PC's run preview (combat basics step 13): the straight line MovementService.FindRunPath finds to
    /// <paramref name="gridCoord"/>, its segments that provoke, or on the turn indicator why the run is refused.
    /// </summary>
    private void UpdateRunPathPreview(CharacterController pc, Vector2Int gridCoord)
    {
        if (gridCoord == pc.GridPosition || _movementService == null)
        {
            _pathPreview.HidePath();
            return;
        }
        AoOPathResult line = FindFullRoundPath(pc, _selectingFullRoundMove ?? MoveKind.Run, gridCoord, out string why);
        if (line == null || line.Path == null || line.Path.Count == 0)
        {
            _pathPreview.HidePath();
            CombatUI?.SetTurnIndicator($"{pc.Stats.CharacterName} - {RunIndicator(pc)} | ({gridCoord.x},{gridCoord.y}): {why}");
            return;
        }
        var threatenedStarts = new HashSet<Vector2Int>();
        if (line.ProvokedAoOs != null)
            foreach (AoOThreatInfo aoo in line.ProvokedAoOs)
                if (aoo != null && PartyView.CanPick(pc, aoo.Threatener))
                    threatenedStarts.Add(aoo.ProvokedAtSquare);
        var segmentThreatened = new List<bool>();
        Vector2Int prev = pc.GridPosition;
        foreach (Vector2Int step in line.Path)
        {
            segmentThreatened.Add(threatenedStarts.Contains(prev));
            prev = step;
        }
        CombatUI?.SetTurnIndicator($"{pc.Stats.CharacterName} - {RunIndicator(pc)}");
        _pathPreview.ShowPath(pc.GridPosition, line.Path, segmentThreatened);
    }

    /// <summary>
    /// The PC's flight preview (DC9, batch 16 step 7): the route MovementService.FindFlightPath finds to
    /// <paramref name="gridCoord"/> at the chosen height, its threatened segments, and on the turn indicator the climb or
    /// dive, its cost and the movement this action allows (FlightPlan.Describe), or why the flight is refused.
    /// </summary>
    private void UpdateFlightPathPreview(CharacterController pc, Vector2Int gridCoord)
    {
        int budget = UiMoveBudgetSquares(pc);
        FlightPlan plan = null;
        AoOPathResult flight = _movementService != null
            ? _movementService.FindFlightPath(pc, gridCoord, UiMoveElevationFeet(pc), budget, avoidThreats: true,
                suppressFirstSquareAoO: _isSelectingWithdraw, out plan, KnownAttackersOf(pc))
            : null;
        if (flight == null || flight.Path == null || plan == null || !plan.Ok)
        {
            _pathPreview.HidePath();
            _pathPreview.HasCoordChanged(gridCoord); // not planned again until the pointer moves or the height changes
            string why = plan != null && !string.IsNullOrEmpty(plan.Refusal) ? plan.Refusal : "no valid path";
            CombatUI?.SetTurnIndicator($"{MoveIndicatorText(pc)} | ({gridCoord.x},{gridCoord.y}): {why}");
            return;
        }
        CombatUI?.SetTurnIndicator($"{MoveIndicatorText(pc)} | ({gridCoord.x},{gridCoord.y}): {plan.Describe(budget)}");
        if (flight.Path.Count == 0)
        {
            _pathPreview.HidePath();
            _pathPreview.HasCoordChanged(gridCoord); // keep the in-place line until the pointer moves
            return;
        }
        var threatenedStarts = new HashSet<Vector2Int>();
        if (flight.ProvokedAoOs != null)
        {
            // A segment is drawn as dangerous when an attack of opportunity is provoked on leaving its start.
            foreach (AoOThreatInfo aoo in flight.ProvokedAoOs)
                if (aoo != null)
                    threatenedStarts.Add(aoo.ProvokedAtSquare);
        }
        var segmentThreatened = new List<bool>();
        Vector2Int prev = pc.GridPosition;
        foreach (Vector2Int step in flight.Path)
        {
            segmentThreatened.Add(threatenedStarts.Contains(prev));
            prev = step;
        }
        _pathPreview.ShowPath(pc.GridPosition, flight.Path, segmentThreatened);
    }

    // ========== HOVER MARKER ==========

    /// <summary>
    /// Shows a compact battlefield tooltip when hovering over a character token.
    /// </summary>
    private void UpdateCharacterHoverTooltip()
    {
        if (_mainCam == null || Grid == null)
        {
            HideCharacterHoverTooltip();
            return;
        }

        if (_inputService != null && _inputService.IsPointerOverUI())
        {
            HideCharacterHoverTooltip();
            return;
        }

        Vector2 worldPoint = _inputService != null
            ? _inputService.GetMouseWorldPosition()
            : (Vector2)_mainCam.ScreenToWorldPoint(Input.mousePosition);

        Vector2Int gridCoord = SquareGridUtils.WorldToGrid(worldPoint);
        SquareCell hoveredCell = Grid.GetCell(gridCoord);
        if (hoveredCell == null)
        {
            HideCharacterHoverTooltip();
            return;
        }

        // Under fair information what the map shows there, not who is there (batch 17 step 16).
        PartyMark mark = default;
        CharacterController hoveredCharacter = PartyView.InForce ? PartyView.At(gridCoord, GetAllCharacters(), out mark) : hoveredCell.Occupant;
        if (!IsActiveCombatant(hoveredCharacter))
        {
            HideCharacterHoverTooltip();
            return;
        }

        if (PartyView.IsOwn(hoveredCharacter))
            hoveredCharacter.RefreshAllTags();

        CharacterHoverTooltipUI tooltip = CharacterHoverTooltipUI.Instance;
        if (tooltip == null)
        {
            CharacterHoverTooltipUI.EnsureInstance();
            tooltip = CharacterHoverTooltipUI.Instance;
        }

        if (tooltip == null)
            return;

        Vector3 mouseScreenPos;
        if (_inputService != null && _inputService.TryGetMouseScreenPosition(out mouseScreenPos))
            tooltip.ShowTooltip(hoveredCharacter, mouseScreenPos, mark);
        else
            tooltip.ShowTooltip(hoveredCharacter, Input.mousePosition, mark);

        _lastHoveredCharacter = hoveredCharacter;
    }

    private void HideCharacterHoverTooltip()
    {
        if (_lastHoveredCharacter != null)
            _lastHoveredCharacter = null;

        CharacterHoverTooltipUI.Instance?.HideTooltip();
    }

    /// <summary>
    /// Updates the X hover marker to show which grid square the mouse is over
    /// during the movement phase. Only updates when the hovered cell changes.
    /// </summary>
    private void UpdateHoverMarker()
    {
        if (_hoverMarker == null)
            return;

        bool isMovementMarker = CurrentSubPhase == PlayerSubPhase.Moving && ActivePC != null;
        bool isFlamingSphereMarker = CurrentSubPhase == PlayerSubPhase.SelectingFlamingSphereTarget && _selectedFlamingSphereForControl != null;

        if (!isMovementMarker && !isFlamingSphereMarker)
        {
            if (_hoverMarker.IsVisible)
            {
                _hoverMarker.Hide();
                _lastHoverMarkerCoord = new Vector2Int(-999, -999);
            }
            return;
        }

        if (_mainCam == null)
            return;

        if (_inputService != null && _inputService.IsPointerOverUI())
        {
            if (_hoverMarker.IsVisible)
            {
                _hoverMarker.Hide();
                _lastHoverMarkerCoord = new Vector2Int(-999, -999);
            }
            return;
        }

        Vector2 worldPoint = _inputService != null
            ? _inputService.GetMouseWorldPosition()
            : (Vector2)_mainCam.ScreenToWorldPoint(Input.mousePosition);
        Vector2Int gridCoord = SquareGridUtils.WorldToGrid(worldPoint);

        if (gridCoord == _lastHoverMarkerCoord)
            return;

        _lastHoverMarkerCoord = gridCoord;

        SquareCell hoveredCell = Grid.GetCell(gridCoord);
        if (hoveredCell == null)
        {
            _hoverMarker.Hide();
            return;
        }

        bool isValidDestination;
        if (isFlamingSphereMarker)
        {
            FlamingSphereEntity sphere = _selectedFlamingSphereForControl;
            isValidDestination = sphere != null
                && _highlightedCells.Contains(hoveredCell)
                && gridCoord != sphere.GridPosition
                && TryBuildFlamingSphereTravelPath(sphere, gridCoord, out List<Vector2Int> spherePath, out _)
                && spherePath != null
                && spherePath.Count > 0;
        }
        else
        {
            isValidDestination = _highlightedCells.Contains(hoveredCell)
                                 && gridCoord != ActivePC.GridPosition;
        }

        Color markerColor = isValidDestination
            ? Color.white
            : new Color(1f, 0.3f, 0.3f, 0.6f);

        _hoverMarker.ShowAt(hoveredCell.transform.position, markerColor);
    }

    /// <summary>
    /// Everybody in the fight, the party first, for the rules and the screen in this class (<see cref="GetCombatantsForRules"/> outside
    /// it). An AI choice asks KnowledgeService.KnownTo instead (batch 17 step 17).
    /// </summary>
    private List<CharacterController> GetAllCharacters()
    {
        var all = new List<CharacterController>();
        foreach (var pc in PCs)
        {
            if (IsActiveCombatant(pc)) all.Add(pc);
        }
        foreach (var npc in NPCs)
        {
            if (IsActiveCombatant(npc)) all.Add(npc);
        }
        return all;
    }

    /// <summary>Delegates to <see cref="ConcentrationService.CalculateSuccessChancePercent"/>.</summary>
    private static float CalculateDefensiveCastSuccessChancePercent(int concentrationBonus, int defensiveDC)
        => ConcentrationService.CalculateSuccessChancePercent(concentrationBonus, defensiveDC);

    internal void ShowAoOActionConfirmation(AoOProvokingActionInfo actionInfo)
    {
        if (actionInfo == null)
            return;

        if (actionInfo.ThreateningEnemies == null)
            actionInfo.ThreateningEnemies = new List<CharacterController>();

        actionInfo.ThreateningEnemies.RemoveAll(enemy => enemy == null || enemy.Stats == null || enemy.Stats.IsDead || !ThreatSystem.CanMakeAoOAgainst(enemy, actionInfo.Actor));

        // The warning names the threats the actor knows (batch 17 step 22): with none it is not asked. The action keeps its own
        // list, so an unknown threat still strikes; Picks leaves that list as it is.
        actionInfo.ThreateningEnemies = PartyView.Picks(actionInfo.Actor, actionInfo.ThreateningEnemies);

        if (actionInfo.ThreateningEnemies.Count == 0)
        {
            actionInfo.OnProceed?.Invoke();
            return;
        }

        if (CombatUI == null)
        {
            actionInfo.OnProceed?.Invoke();
            return;
        }

        if (_waitingForAoOConfirmation)
            return;

        System.Action proceed = actionInfo.OnProceed;
        System.Action castDefensively = actionInfo.OnCastDefensively;
        System.Action cancel = actionInfo.OnCancel;

        actionInfo.OnProceed = () =>
        {
            _waitingForAoOConfirmation = false;
            _pendingAoOAction = null;
            proceed?.Invoke();
        };

        actionInfo.OnCastDefensively = () =>
        {
            _waitingForAoOConfirmation = false;
            _pendingAoOAction = null;
            castDefensively?.Invoke();
        };

        actionInfo.OnCancel = () =>
        {
            _waitingForAoOConfirmation = false;
            _pendingAoOAction = null;
            cancel?.Invoke();
        };

        _waitingForAoOConfirmation = true;
        _pendingAoOAction = actionInfo;
        CombatUI.ShowAoOConfirmationPrompt(actionInfo);
    }

    // ========== ATTACK TARGET SELECTION ==========

    /// <summary>
    /// Whether <paramref name="intent"/> throws <paramref name="weapon"/> (the main weapon when null): a declared throw
    /// with a throwable melee weapon that has a range increment. It reads only the intent (batch 12 step 17, CMB-096): a
    /// PC flow passes AttackIntent.ForUi, an NPC flow AttackIntent.ForAI; a null intent throws nothing.
    /// </summary>
    internal static bool IsUsingThrownAttackMode(CharacterController attacker, ItemData weapon, AttackIntent intent)
    {
        if (intent == null || !intent.ThrownSelected)
            return false;

        if (attacker == null)
            return false;

        weapon ??= attacker.GetEquippedMainWeapon();
        return weapon != null
            && weapon.WeaponCat == WeaponCategory.Melee
            && weapon.IsThrown
            && weapon.RangeIncrement > 0;
    }

    /// <summary>A ranged weapon, or a throw by the intent (<see cref="IsUsingThrownAttackMode"/>; a null intent throws nothing).</summary>
    internal static bool IsAttackModeRanged(CharacterController attacker, ItemData weapon, AttackIntent intent)
    {
        if (attacker == null)
            return false;

        weapon ??= attacker.GetEquippedMainWeapon();
        if (weapon == null)
            return false;

        if (weapon.WeaponCat == WeaponCategory.Ranged)
            return true;

        return IsUsingThrownAttackMode(attacker, weapon, intent);
    }

}
