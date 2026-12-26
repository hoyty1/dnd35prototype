#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Scenarios
{
    /// <summary>What a scripted step does (docs/TESTING.md 3.4, step vocabulary).</summary>
    public enum StepKind
    {
        Move, Withdraw, FiveFootStep, StandUp, Crawl, DropProne, Reload,
        Attack, AttackAgain, FullAttack, Maneuver, GrappleAction, Cast, Charge,
        AnswerAoO, Pass, EndTurn, Assert, Wait, NaturalAttack, AnswerImprovedGrab, AnswerCleave, Flurry, Smite, LayOnHands,
        WildShape, RevertWildShape, BardicMusic, BardicConcentrate, BardicSuggestion, BardicStop,
        UseItem, CastHeld, DeliverHeld, MaintainConcentration, Convert, DualWield, Overrun, TotalDefense, Action,
        AidAnother, WakeAlly, AttackWall, TurnUndead, Rage, FightDefensively, MonsterAbility, GazeStance, FirstAid, Run, MinimumMove, Tumble, Delay, Ready, MoveAttackMove,
        WhirlwindAttack, Manyshot, StunningFist, StartFullRound, AnswerRetarget,
        Grope, LookAgain
    }

    /// <summary>An answer to the PC's AoO confirmation (the panel's three buttons).</summary>
    public enum AoOAnswer { Proceed = 0, Defensive = 1, Cancel = 2 }

    /// <summary>
    /// One typed step of a scripted turn. Scripted actors run it through the GameManager *ForAI entry points
    /// (the NPC executors); Ui actors run it through the PC button and cell-click callbacks. Build steps with the
    /// static factories; <see cref="Problem"/> rejects a step the actor's path cannot run.
    /// </summary>
    public sealed class Step
    {
        public StepKind Kind { get; private set; }
        public Vector2Int Cell { get; private set; }
        public string Target { get; private set; }
        public SpecialAttackType ManeuverType { get; private set; }
        public bool OffHand { get; private set; }
        public bool BullRush { get; private set; }
        public string GrappleKind { get; private set; }
        public string SpellId { get; private set; }
        public MetamagicData Metamagic { get; private set; }
        public AoOAnswer Answer { get; private set; }
        public string AssertName { get; private set; }
        public Func<ScenarioContext, bool> Check { get; private set; }
        public int Frames { get; private set; }
        public string NaturalAttackName { get; private set; }
        /// <summary>The square a grapple Move or Escape step clicks after the button (<see cref="GrappleMove"/>, <see cref="GrappleEscape"/>).</summary>
        public bool HasCell { get; private set; }
        /// <summary>The option label prefix an <see cref="AnswerImprovedGrab"/> or <see cref="GrappleDamage"/> step clicks.</summary>
        public string MenuChoice { get; private set; }
        /// <summary>The bestiary id of the animal a <see cref="WildShape"/> step takes (NPCDatabase).</summary>
        public string FormId { get; private set; }
        /// <summary>The song a <see cref="BardicMusic"/> step starts.</summary>
        public BardicAbility Ability { get; private set; }
        /// <summary>The actors a <see cref="BardicMusic"/> step fascinates (or the one ally it inspires with competence).</summary>
        public string[] Targets { get; private set; }
        /// <summary>The skill an Inspire Competence step helps.</summary>
        public string Skill { get; private set; }
        /// <summary>The ItemDatabase id of the scroll or wand a <see cref="UseItem"/> step uses.</summary>
        public string ItemId { get; private set; }
        /// <summary>
        /// The selection-list answers of a <see cref="CastChoosing"/> step, in order: an option label prefix, or "*" for
        /// the first option (the Resist Energy type, the Magic Weapon weapon). Null for every other step.
        /// </summary>
        public string[] Choices { get; private set; }
        /// <summary>The level of the prepared spell a <see cref="Convert"/> step gives up (the Convert button's row).</summary>
        public int ConvertLevel { get; private set; }
        /// <summary>
        /// The class a <see cref="CastAs"/> step casts as (the spell menu block of a multiclass caster: a prepared class, or
        /// a spontaneous class's "(spontaneous)" block; batch 15 step 7, SPL-011). Null for every other step.
        /// </summary>
        public string CastingClass { get; private set; }
        /// <summary>
        /// True for a <see cref="CastSpellLike"/> step: the cast is a use of the actor's spell-like ability, not a slot
        /// (batch 16 step 15). False for every other step.
        /// </summary>
        public bool SpellLike { get; private set; }
        /// <summary>The catalog entry an <see cref="Action"/> step takes (an ActionIds constant).</summary>
        public string ActionId { get; private set; }
        /// <summary>A <see cref="Ready"/> step's trigger and readied action (combat basics step 16).</summary>
        public global::ReadyTrigger ReadyTrigger { get; private set; }
        public global::ReadiedActionKind ReadyKind { get; private set; }
        /// <summary>An <see cref="Action"/> step's sub-choice (ActionContext.Variant: a wild shape form, a bardic music variant).</summary>
        public string Variant { get; private set; }
        /// <summary>The opponent an aid another aids against (<see cref="AidAnother"/>, <see cref="ActionAgainst"/>; ActionContext.Opponent).</summary>
        public string Opponent { get; private set; }
        /// <summary>
        /// The breath mode a <see cref="MonsterAbility"/> breath step uses (ActionContext.BreathMode; batch 16 step 10), or -1
        /// when the step names none (mode 0, the step's text unchanged).
        /// </summary>
        public int BreathMode { get; private set; } = -1;

        /// <summary>The grapple actions a Ui step can press (GrappleSystem buttons).</summary>
        public static readonly string[] GrappleKinds = { "Pin", "ReleasePin", "Damage", "Escape", "Attack", "Move", "EscapeArtist", "Retrieve", "LightWeapon" };

        /// <summary>The height in feet a <see cref="Fly"/> step's move ends at (null for every other step).</summary>
        public int? ElevationFeet { get; private set; }
        /// <summary>A Tumble step's mode (half speed or accelerated; combat basics step 14).</summary>
        public TumbleMode TumbleMode { get; private set; }
        /// <summary>A <see cref="SpringAttack"/> or <see cref="ShotOnTheRun"/> step's feat (combat basics step 18).</summary>
        public global::MoveAttackMoveKind MoveAttackKind { get; private set; }
        /// <summary>Where a split move ends (<see cref="Cell"/> is the attack square; combat basics step 18).</summary>
        public Vector2Int EndCell { get; private set; }
        /// <summary>The height a split move ends at (<see cref="ElevationFeet"/> is the attack square's); null: level.</summary>
        public int? EndElevationFeet { get; private set; }

        private Step(StepKind kind) { Kind = kind; }

        public static Step Move(int x, int y) => new Step(StepKind.Move) { Cell = new Vector2Int(x, y) };
        /// <summary>
        /// A move that ends at <paramref name="feet"/> above the ground (batch 16 step 7, DC9; its own square climbs or dives
        /// in place). Scripted: the catalog's move with MoveRequest.AtElevation, through RunAIAction. Ui: the Move button,
        /// the PC's Up or Down control (GameManager.AdjustUiMoveElevation) to the height, then the square.
        /// </summary>
        public static Step Fly(int x, int y, int feet) => new Step(StepKind.Move) { Cell = new Vector2Int(x, y), ElevationFeet = feet };
        /// <summary>Withdraw (full-round double move; vacating the starting space provokes no AoO from the visible creatures threatening it, PHB p.143, GRID-021).</summary>
        public static Step Withdraw(int x, int y) => new Step(StepKind.Withdraw) { Cell = new Vector2Int(x, y) };

        /// <summary>
        /// Run to (<paramref name="x"/>, <paramref name="y"/>) in a straight line (a full-round action, four times speed; PHB
        /// p.144; combat basics step 13, CMB-202). Scripted: the catalog's run entry (GameManager.ExecuteRunMovementForAI).
        /// Ui: the Run button, then a click on the square. The attack-of-opportunity prompt it may open is answered by a
        /// following AnswerAoO step.
        /// </summary>
        public static Step Run(int x, int y) => new Step(StepKind.Run) { Cell = new Vector2Int(x, y) };

        /// <summary>
        /// Move 5 ft. into (<paramref name="x"/>, <paramref name="y"/>) as a full-round action, for a creature too slow for one
        /// square (PHB p.163; batch 17 step 4b). Scripted: the catalog's entry (GameManager.ExecuteMinimumMoveForAI). Ui: the
        /// Move 5 ft button, then a click on the square.
        /// </summary>
        public static Step MinimumMove(int x, int y) => new Step(StepKind.MinimumMove) { Cell = new Vector2Int(x, y) };

        /// <summary>
        /// Spring Attack (combat basics step 18, CMB-023; PHB p.100): move to (<paramref name="ax"/>, <paramref name="ay"/>),
        /// one melee attack on <paramref name="target"/>, then move on to (<paramref name="bx"/>, <paramref name="by"/>), all
        /// within speed, at least 5 ft before and after. Scripted: the catalog's spring-attack entry with a
        /// MoveAttackMoveRequest through RunAIAction (heights <paramref name="attackFeet"/>, <paramref name="endFeet"/> for
        /// a flier's legs). Ui: the Spring Attack button, then the attack square, the target and the end square (level legs).
        /// </summary>
        public static Step SpringAttack(string target, int ax, int ay, int bx, int by, int? attackFeet = null, int? endFeet = null)
            => new Step(StepKind.MoveAttackMove) { MoveAttackKind = global::MoveAttackMoveKind.SpringAttack, Target = target, Cell = new Vector2Int(ax, ay), EndCell = new Vector2Int(bx, by), ElevationFeet = attackFeet, EndElevationFeet = endFeet };

        /// <summary>Shot on the Run (combat basics step 18, CMB-023; PHB p.100): as <see cref="SpringAttack"/> with a ranged attack, no minimum movement.</summary>
        public static Step ShotOnTheRun(string target, int ax, int ay, int bx, int by, int? attackFeet = null, int? endFeet = null)
            => new Step(StepKind.MoveAttackMove) { MoveAttackKind = global::MoveAttackMoveKind.ShotOnTheRun, Target = target, Cell = new Vector2Int(ax, ay), EndCell = new Vector2Int(bx, by), ElevationFeet = attackFeet, EndElevationFeet = endFeet };
        /// <summary>
        /// A move with Tumble to (<paramref name="x"/>, <paramref name="y"/>) (combat basics step 14, CMB-027; PHB p.84): at
        /// half speed, or at full speed with -10 when <paramref name="accelerated"/>; <paramref name="feet"/> names the height
        /// a flier's move ends at. Scripted: the catalog's move with MoveRequest.WithTumble, through the move executor (a
        /// route through an enemy's space when no other reaches, MovementService.FindTumblePath). Ui: the Tumble button
        /// (half speed), the T key's cycle (GameManager.CycleUiTumbleMode) to full speed when accelerated, the height
        /// control for a flier, then the square.
        /// </summary>
        public static Step Tumble(int x, int y, bool accelerated = false, int? feet = null)
            => new Step(StepKind.Tumble) { Cell = new Vector2Int(x, y), TumbleMode = accelerated ? TumbleMode.Accelerated : TumbleMode.HalfSpeed, ElevationFeet = feet };
        public static Step FiveFootStep(int x, int y) => new Step(StepKind.FiveFootStep) { Cell = new Vector2Int(x, y) };
        public static Step StandUp() => new Step(StepKind.StandUp);
        /// <summary>Crawl 5 ft while prone. Scripted: the catalog's crawl entry through RunAIAction. Ui: the Crawl button, then the square (batch 13 step 12).</summary>
        public static Step Crawl(int x, int y) => new Step(StepKind.Crawl) { Cell = new Vector2Int(x, y) };
        /// <summary>Drop prone. Scripted: the catalog's drop-prone entry through RunAIAction. Ui: the Drop Prone button (batch 13 step 12).</summary>
        public static Step DropProne() => new Step(StepKind.DropProne);
        /// <summary>Reload the main weapon. Scripted: the catalog's reload entry through RunAIAction. Ui: the Reload button (batch 13 step 12, D4).</summary>
        public static Step Reload() => new Step(StepKind.Reload);
        /// <summary>
        /// An attack on <paramref name="target"/>. Scripted: NPCPerformAttackForAI, which runs the creature's whole
        /// attack sequence (a full attack when the full round is still free; one attack after a move). Ui: one click of
        /// the Attack button (the first attack of the sequence).
        /// </summary>
        public static Step Attack(string target) => new Step(StepKind.Attack) { Target = target };
        /// <summary>
        /// Ui only: the Attack button, then the square (<paramref name="x"/>, <paramref name="y"/>), whatever the actor knows of it
        /// (batch 17 step 8b). A Ui attack step that names a creature clicks its square, or, when the actor does not see it, the one where
        /// it believes the creature to be, if any.
        /// </summary>
        public static Step AttackSquare(int x, int y) => new Step(StepKind.Attack) { Cell = new Vector2Int(x, y), HasCell = true };
        /// <summary>Ui only: the Full Attack button, then the square, as <see cref="AttackSquare"/>.</summary>
        public static Step FullAttackSquare(int x, int y) => new Step(StepKind.FullAttack) { Cell = new Vector2Int(x, y), HasCell = true };
        /// <summary>
        /// Ui only: the square to click when the full attack before it asks for another target (a foe fell, or the square no longer
        /// serves). Without such a step the rest of the full attack is cancelled.
        /// </summary>
        public static Step AnswerRetarget(int x, int y) => new Step(StepKind.AnswerRetarget) { Cell = new Vector2Int(x, y), HasCell = true };
        /// <summary>Ui: the next Attack click of the iterative sequence. Scripted: as Attack (the sequence continues).</summary>
        public static Step AttackAgain(string target) => new Step(StepKind.AttackAgain) { Target = target };
        /// <summary>
        /// Ui only: the Fighting Defensively (Std) button, then the target square (PHB p.140): one step of the PC's attack
        /// sequence since batch 13 step 17 (CMB-200), so an <see cref="AttackAgain"/> after it goes on into a full attack.
        /// </summary>
        public static Step FightDefensively(string target) => new Step(StepKind.FightDefensively) { Target = target };
        /// <summary>
        /// Ui only: one natural-attack button press for the natural attack named <paramref name="attackName"/>, then the
        /// target square. Like the button (ActionButtonPanel.BuildNaturalAttackButtonOptions), it presses the first
        /// unused attack of that name, or, when every one of that name is used and Haste's extra natural attack is
        /// unused, that attack again as the Haste attack (CMB-106).
        /// </summary>
        public static Step NaturalAttack(string target, string attackName)
            => new Step(StepKind.NaturalAttack) { Target = target, NaturalAttackName = attackName };
        /// <summary>
        /// A full attack; refused when the full round is no longer free. Ui: the Full Attack button, then the target; the
        /// coroutine's optional 5-foot step prompts are skipped (the actor's own square is clicked, as a player skips), and
        /// when Haste's natural-attack chooser opens (CMB-124) the option for <paramref name="hasteAttack"/> is clicked, or
        /// Cancel (the default natural attack) when it is null. The AI path picks with NaturalAttackChoice, so
        /// <paramref name="hasteAttack"/> is Ui only.
        /// </summary>
        public static Step FullAttack(string target, string hasteAttack = null)
            => new Step(StepKind.FullAttack) { Target = target, NaturalAttackName = hasteAttack };
        /// <summary>
        /// Ui only: the PC's two-weapon full attack (the Dual Wield button, then the target; AttackSequenceRequest
        /// .ForUiTwoWeaponFullAttack through the Full Attack flow and GameManager.RunAttackSequence, origin D): every
        /// main-hand and off-hand attack against that one target.
        /// </summary>
        public static Step DualWield(string target) => new Step(StepKind.DualWield) { Target = target };
        /// <summary>
        /// A monk's flurry of blows (PHB p.40-41; CHR-003); refused when the shared rules refuse it. Scripted:
        /// CharacterController.TryBeginFlurryOfBlows, then NPCPerformAttackForAI, which steps the flurry. Ui: the Flurry of
        /// Blows button (it declares the flurry and starts the progressive attack sequence), then the target: the first
        /// flurry step only; continue with AttackAgain or a Maneuver step.
        /// </summary>
        public static Step Flurry(string target) => new Step(StepKind.Flurry) { Target = target };
        /// <summary>
        /// A smite (a paladin's Smite Evil or a template smite; SmiteRules, CHR-020), then an attack on
        /// <paramref name="target"/>. Scripted: SmiteRules.TryDeclare (whatever the target's alignment, so a wasted smite
        /// can be scripted), then NPCPerformAttackForAI. Ui: the Smite button (it declares), then the Attack button and the
        /// target: the first attack of the sequence.
        /// </summary>
        public static Step Smite(string target) => new Step(StepKind.Smite) { Target = target };
        /// <summary>
        /// Lay on Hands on <paramref name="target"/> (the actor itself, a creature within touch, or an undead creature;
        /// LayOnHandsRules, CHR-020). Scripted: GameManager.TryLayOnHandsForAI. Ui: the Lay on Hands button, then the
        /// target's square.
        /// </summary>
        public static Step LayOnHands(string target) => new Step(StepKind.LayOnHands) { Target = target };
        /// <summary>
        /// Wild Shape into the bestiary animal <paramref name="formId"/> (WildShapeRules, CHR-020). Scripted:
        /// GameManager.TryWildShapeForAI. Ui: the Wild Shape button, then the form's option in the list.
        /// </summary>
        public static Step WildShape(string formId) => new Step(StepKind.WildShape) { FormId = formId };
        /// <summary>Changing back from a wild shape (a standard action). Scripted: TryWildShapeRevertForAI. Ui: the Wild Shape button.</summary>
        public static Step RevertWildShape() => new Step(StepKind.RevertWildShape);
        /// <summary>
        /// Starts a bardic music song (BardicMusicRules, CHR-026): Inspire Courage or Countersong with no targets, Fascinate
        /// with the actors to fascinate. Scripted: GameManager.TryBardicMusicForAI. Ui: the Bardic Music button, the song's
        /// option, then each target's option and, when fewer than the bard's count were named, Begin Fascinate.
        /// </summary>
        public static Step BardicMusic(BardicAbility ability, params string[] targets)
            => new Step(StepKind.BardicMusic) { Ability = ability, Targets = targets ?? new string[0] };
        /// <summary>Inspire Competence on <paramref name="ally"/> for <paramref name="skill"/> (Ui: the song, the ally, the skill).</summary>
        public static Step InspireCompetence(string ally, string skill)
            => new Step(StepKind.BardicMusic) { Ability = BardicAbility.InspireCompetence, Targets = new[] { ally }, Skill = skill };
        /// <summary>Concentrates on the bard's song (a standard action). Scripted: TryBardicConcentrateForAI. Ui: the list's Concentrate option.</summary>
        public static Step BardicConcentrate() => new Step(StepKind.BardicConcentrate);
        /// <summary>The bard's Suggestion to a creature he fascinates. Scripted: TryBardicSuggestionForAI. Ui: the list's Suggestion option.</summary>
        public static Step BardicSuggestion(string target) => new Step(StepKind.BardicSuggestion) { Target = target };
        /// <summary>Stops the bard's song (no action). Scripted: TryBardicStopForAI. Ui: the list's Stop option.</summary>
        public static Step BardicStop() => new Step(StepKind.BardicStop);

        /// <summary>
        /// Keeps the actor's concentration spell going this turn (a standard action, PHB p.176; ConcentrationRules).
        /// Scripted: TryMaintainConcentrationForAI. Ui: the Maintain button (OnMaintainConcentrationButtonPressed).
        /// </summary>
        public static Step MaintainConcentration() => new Step(StepKind.MaintainConcentration);

        /// <summary>
        /// Total defense (PHB p.142; CMB-179): the Ui path presses the Total Defense button; the AI path runs the catalog
        /// action through GameManager.RunAIAction, as the cornered panicked creature does.
        /// </summary>
        public static Step TotalDefense() => new Step(StepKind.TotalDefense);

        /// <summary>
        /// The gaze stance (batch 16 step 13, MM p.310, DR5, DC4): <paramref name="variant"/> is "normal", "averted" or
        /// "shut" (GazeRules.NormalVariant and the like), or a gazer's "gaze-off" or "gaze-on" (batch 17 step 3). The Ui path presses the Gaze Stance button and picks the stance
        /// from its list; the AI path runs the catalog's gaze-stance entry through GameManager.RunAIAction.
        /// </summary>
        public static Step GazeStance(string variant) => new Step(StepKind.GazeStance) { Variant = variant };

        /// <summary>
        /// Groping in two adjacent squares (batch 17 step 9, DMG p.295): the Ui path presses the Grope button and clicks both; the AI path
        /// runs the catalog's grope entry through GameManager.RunAIAction.
        /// </summary>
        public static Step Grope(int x, int y, int x2, int y2)
            => new Step(StepKind.Grope) { Cell = new Vector2Int(x, y), EndCell = new Vector2Int(x2, y2), HasCell = true };

        /// <summary>
        /// Looking, listening or smelling again (batch 17 step 9, PHB p.79, p.83): <paramref name="how"/> is "spot", "listen" or "smell". The Ui
        /// path presses the Look / Listen button and picks it from the list; the AI path runs the catalog's look-again entry.
        /// </summary>
        public static Step LookAgain(string how) => new Step(StepKind.LookAgain) { Variant = how };

        /// <summary>
        /// Whirlwind Attack (combat basics step 19, PHB p.102): the Ui path presses the Whirlwind Attack button; the AI path
        /// runs the catalog's whirlwind-attack entry through GameManager.RunAIAction.
        /// </summary>
        public static Step WhirlwindAttack() => new Step(StepKind.WhirlwindAttack);

        /// <summary>
        /// Manyshot at <paramref name="target"/> with <paramref name="arrows"/> arrows (0: the most; combat basics step 19,
        /// PHB p.97): the Ui path presses the Manyshot button and picks the target (and the arrows when it may fire more
        /// than two) from its lists; the AI path runs the catalog's manyshot entry through GameManager.RunAIAction.
        /// </summary>
        public static Step Manyshot(string target, int arrows = 0)
            => new Step(StepKind.Manyshot) { Target = target, Variant = arrows > 0 ? arrows.ToString() : null };

        /// <summary>
        /// The Stunning Fist declaration before the next unarmed attack (combat basics step 19, PHB p.101): the Ui path
        /// presses the Stunning Fist button; the AI path runs the catalog's stunning-fist entry through GameManager.RunAIAction.
        /// </summary>
        public static Step StunningFist() => new Step(StepKind.StunningFist);

        /// <summary>
        /// Takes the catalog entry <paramref name="actionId"/> (an ActionIds constant; batch 13 step 6) through the one
        /// executor both sides share: a Scripted or AI-run actor through GameManager.RunAIAction, a Ui actor through
        /// RunPlayerAction (the runner's UI follow-up included). The actor and round are the turn's
        /// (<c>.Turn(actor, round, Step.Action(...))</c>, or <c>ScenarioBuilder.Action(actor, round, actionId, ...)</c>).
        /// A Delegating entry builds its core's request from the context by the side's own rules; an entry whose executor
        /// needs a caller's request (a cast, an overrun path) is refused by it, with the reason as the step's note.
        /// </summary>
        public static Step Action(string actionId, string target = null, string variant = null)
            => new Step(StepKind.Action) { ActionId = actionId, Target = target, Variant = variant };

        /// <summary><see cref="Action(string, string, string)"/> aimed at a square (move, withdraw, 5-foot step).</summary>
        public static Step ActionAt(string actionId, int x, int y, string variant = null)
            => new Step(StepKind.Action) { ActionId = actionId, Cell = new Vector2Int(x, y), HasCell = true, Variant = variant };

        /// <summary><see cref="Action(string, string, string)"/> with an item of the actor's (its ItemDatabase id) and an optional target.</summary>
        public static Step ActionItem(string actionId, string itemId, string target = null)
            => new Step(StepKind.Action) { ActionId = actionId, ItemId = itemId, Target = target };

        /// <summary>
        /// <see cref="Action(string, string, string)"/> with an opponent (ActionContext.Opponent): the aid-another entry aids
        /// <paramref name="target"/>, the ally, against <paramref name="opponent"/>, <paramref name="variant"/> "offense" or
        /// "defense" (AidAnotherActionExecutor; batch 13 step 13, D6).
        /// </summary>
        public static Step ActionAgainst(string actionId, string target, string opponent, string variant = null)
            => new Step(StepKind.Action) { ActionId = actionId, Target = target, Opponent = opponent, Variant = variant };

        /// <summary>
        /// Aid another (PHB p.154, D6): aid <paramref name="ally"/>'s next attack roll (or, with <paramref name="defense"/>, its
        /// AC) against <paramref name="opponent"/>. Scripted: the aid-another entry through RunAIAction. Ui: the Aid Another
        /// button and its lists (the kind when both are offered, the opponent, the aid, the ally; batch 13 step 13).
        /// </summary>
        public static Step AidAnother(string ally, string opponent, bool defense = false)
            => new Step(StepKind.AidAnother)
            {
                Target = ally, Opponent = opponent,
                Variant = defense ? AidAnotherActionExecutor.DefenseVariant : AidAnotherActionExecutor.OffenseVariant,
            };

        /// <summary>
        /// Shake <paramref name="ally"/> awake (PHB p.280, D6). Scripted: the wake-ally entry through RunAIAction. Ui: the Aid
        /// Another button, "Wake Sleeping Ally" when both kinds are offered, then the ally (batch 13 step 13).
        /// </summary>
        public static Step WakeAlly(string ally) => new Step(StepKind.WakeAlly) { Target = ally };

        /// <summary>
        /// First aid on <paramref name="patient"/>, an adjacent dying creature (PHB p.75-76; combat basics step 12, CMB-224).
        /// Scripted: the first-aid entry through RunAIAction. Ui: the First Aid button, then the patient when more than one
        /// dying creature is adjacent. The attack-of-opportunity prompt it may open is answered by a following AnswerAoO step.
        /// </summary>
        public static Step FirstAid(string patient) => new Step(StepKind.FirstAid) { Target = patient };

        /// <summary>
        /// Delay (combat basics step 15, CMB-029; PHB p.160, D2): the actor takes no action now and acts right after
        /// <paramref name="actAfter"/> (an actor key: this round when it comes later, the next round when it already acted;
        /// null: until the actor's own next count, where the delayed action is lost). The steps after it in the same turn script
        /// run on the delayed turn (a lost delay drops them; the actor then takes its round's own script). Scripted: the
        /// catalog's delay entry through RunAIAction. Ui: the Delay button, then the creature's option in its list (or "Until
        /// my next turn").
        /// </summary>
        public static Step Delay(string actAfter) => new Step(StepKind.Delay) { Target = actAfter };

        /// <summary>
        /// Ready (combat basics step 16, CMB-029; PHB p.160): the actor spends a standard action to ready
        /// <paramref name="kind"/> (an attack, the spell <paramref name="spellId"/>, or a counterspell) until
        /// <paramref name="trigger"/> holds (T1 an enemy enters a square it threatens; T2 <paramref name="watched"/> casts;
        /// T3 it attacks; T4 it moves; a null <paramref name="watched"/> for a readied attack or spell at T2 or T3 is any enemy;
        /// a counterspell names its opponent, PHB p.170). Scripted: the catalog's ready entry through RunAIAction; Ui: the
        /// PC's Ready panel (combat basics step 17: the Ready button, then the action, the trigger and the creature watched,
        /// picked by label), which runs the same entry.
        /// </summary>
        public static Step Ready(global::ReadyTrigger trigger, global::ReadiedActionKind kind, string watched = null, string spellId = null)
            => new Step(StepKind.Ready) { ReadyTrigger = trigger, ReadyKind = kind, Target = watched, SpellId = spellId };

        /// <summary>
        /// Start a full-round action (combat basics step 22, CMB-278; PHB p.142): the actor spends a standard action to start
        /// <paramref name="variant"/> ("reload": its heavy crossbow's load; "coup-de-grace" on <paramref name="target"/>;
        /// "cast" the spell <paramref name="spellId"/>), which it completes next round with the action's own step (Reload,
        /// Maneuver(CoupDeGrace, target), Cast) at a standard action's cost. Scripted: the catalog's start entry through
        /// RunAIAction. Ui: the Start Full-Round button, then the option by its label (GameManager.StartFullRoundLabel).
        /// </summary>
        public static Step StartFullRound(string variant, string target = null, string spellId = null)
            => new Step(StepKind.StartFullRound) { Variant = variant, Target = target, SpellId = spellId };

        /// <summary>
        /// Turn undead (PHB p.159, D9; batch 13 step 16). Scripted: the turn-undead entry through RunAIAction (already
        /// turned undead skipped unless <paramref name="includeTurned"/>). Ui: the Turn Undead button, a click on the
        /// actor's square (the range preview's invoke), and, when undead in range are already turned, the skip question
        /// answered "skip" or, with <paramref name="includeTurned"/>, "include".
        /// </summary>
        public static Step TurnUndead(bool includeTurned = false)
            => new Step(StepKind.TurnUndead) { Variant = includeTurned ? "include" : "skip" };

        /// <summary>
        /// Enter a rage (PHB p.25, D10; batch 13 step 16). Scripted: the rage entry through RunAIAction. Ui: the Rage button.
        /// </summary>
        public static Step Rage() => new Step(StepKind.Rage);

        /// <summary>
        /// A monster ability (batch 13 step 18, D11): <paramref name="actionId"/> is ActionIds.BreathWeapon, Spittle, Engulf or
        /// RangedSpecial, aimed at <paramref name="target"/>. Scripted: the entry through RunAIAction, as the Dragon profile
        /// and the AI routines run it. Ui: the Monster Abilities button, the ability in its list ("Name ("), then the target
        /// in the second list (its name).
        /// </summary>
        public static Step MonsterAbility(string actionId, string target)
            => new Step(StepKind.MonsterAbility) { ActionId = actionId, Target = target };

        /// <summary>
        /// A breath weapon in mode <paramref name="breathMode"/> (0 the primary, 1 a metallic dragon's gas or the digester's
        /// stream; batch 16 step 10). Scripted: the breath entry with ActionContext.BreathMode through RunAIAction. Ui: the
        /// Monster Abilities button, the mode's entry (GameManager.MonsterAbilityLabel: "Breath Weapon: sleep gas (Std)"),
        /// then the target.
        /// </summary>
        public static Step MonsterAbility(string actionId, string target, int breathMode)
            => new Step(StepKind.MonsterAbility) { ActionId = actionId, Target = target, BreathMode = breathMode };

        /// <summary>
        /// A sonic attack (batch 16 step 18, CRE-079: the krenshar's scare, the cloaker's moan, the shadow mastiff's bay):
        /// the effect <paramref name="variant"/> (a moan's ModeLabel: unnerve, fear, nausea, stupor; null for an ability with
        /// one effect) aimed at <paramref name="target"/> (null for a spread). Scripted: the sonic-attack entry with
        /// ActionContext.Variant through RunAIAction. Ui: the Monster Abilities button, the effect's entry
        /// (GameManager.MonsterAbilityLabel: "Moan: fear (Std)", "Scare (Std)"), then the target when the effect is aimed.
        /// </summary>
        public static Step SonicAttack(string target, string variant = null)
            => new Step(StepKind.MonsterAbility) { ActionId = ActionIds.SonicAttack, Target = target, Variant = variant };

        /// <summary>
        /// Attack the Wall of Ice square (<paramref name="x"/>, <paramref name="y"/>) (PHB p.165-166, p.299; batch 13 step 13
        /// review): with the weapon, or with <paramref name="strength"/> a Strength check to break through. Scripted: the
        /// attack-wall entry through RunAIAction (Variant weapon or strength). Ui: the Attack button, then the square (the
        /// attack step the button pays, AttackWallRequest.ActionPaid), or the Break Wall button, then the square.
        /// </summary>
        public static Step AttackWall(int x, int y, bool strength = false)
            => new Step(StepKind.AttackWall)
            {
                Cell = new Vector2Int(x, y), HasCell = true,
                Variant = strength ? AttackWallActionExecutor.StrengthVariant : AttackWallActionExecutor.WeaponVariant,
            };
        /// <summary>A special attack. Scripted: TryNPCSpecialAttackByTypeForAI. Ui: the Special Attack menu, then the target square.</summary>
        public static Step Maneuver(SpecialAttackType type, string target, bool offHand = false)
            => new Step(StepKind.Maneuver) { ManeuverType = type, Target = target, OffHand = offHand };
        /// <summary>
        /// A grapple action button: Pin, ReleasePin, Damage, Escape, Move, LightWeapon (the attack with the light weapon in
        /// hand) or Retrieve (Retrieve a Spell Component; with one spell to take no menu opens) (or Attack: use
        /// <see cref="GrappleAttack"/>). The AI path runs Escape, Move, EscapeArtist, Pin, and since combat basics step 21
        /// Attack (the grapple attack, its natural attack the AI's pick), LightWeapon and Retrieve.
        /// </summary>
        public static Step GrappleAction(string kind) => new Step(StepKind.GrappleAction) { GrappleKind = kind };
        /// <summary>
        /// Ui only: a grapple check button (Pin, Escape or Move) by an Improved Grab grabber whose won check also deals the
        /// grabbing attack's damage (MM p.310; CMB-148): the button opens the hold damage-mode menu, and the option whose
        /// label starts with <paramref name="holdDamageOptionPrefix"/> ("Lethal damage" or "Nonlethal damage") is clicked.
        /// A plain <see cref="GrappleAction"/> answers that menu "Lethal damage".
        /// </summary>
        public static Step GrappleAction(string kind, string holdDamageOptionPrefix)
            => new Step(StepKind.GrappleAction) { GrappleKind = kind, MenuChoice = holdDamageOptionPrefix };
        /// <summary>
        /// Ui only: the grapple attack button (Attack Unarmed, or Natural Attack for a creature fighting with its natural
        /// attacks). With <paramref name="naturalAttackName"/>, the natural-attack menu option that starts with that name
        /// is clicked: the first unused attack of that name, else its Haste option (CMB-127, CMB-106). With one option
        /// left the game makes it at once and no menu opens.
        /// </summary>
        public static Step GrappleAttack(string naturalAttackName = null)
            => new Step(StepKind.GrappleAction) { GrappleKind = "Attack", NaturalAttackName = naturalAttackName };
        /// <summary>
        /// Ui only: the Grapple: Damage button (also a holder's Damage check, CMB-163), then the damage-mode menu option
        /// whose label starts with <paramref name="optionPrefix"/> ("Lethal damage" or "Nonlethal damage").
        /// </summary>
        public static Step GrappleDamage(string optionPrefix = "Lethal damage")
            => new Step(StepKind.GrappleAction) { GrappleKind = "Damage", MenuChoice = optionPrefix };
        /// <summary>
        /// Ui only: the Grapple: Move button (an opposed check, PHB p.156), then, when the check is won, the destination
        /// square (x, y) of the drag (GrappleSystem.ExecuteGrappleMovement; CMB-152).
        /// </summary>
        public static Step GrappleMove(int x, int y)
            => new Step(StepKind.GrappleAction) { GrappleKind = "Move", Cell = new Vector2Int(x, y), HasCell = true };
        /// <summary>
        /// Ui only: the Grapple: Escape Check button, then, when the escape succeeds, the adjacent square (x, y) of the
        /// free escape move (PHB p.157; GrappleSystem.ExecuteFreeAdjacentGrappleMovement, CMB-152).
        /// </summary>
        public static Step GrappleEscape(int x, int y)
            => new Step(StepKind.GrappleAction) { GrappleKind = "Escape", Cell = new Vector2Int(x, y), HasCell = true };
        /// <summary>
        /// Ui: answers the PC's Improved Grab menu (MM p.310; CMB-148) that the step before it opens: "grapple" (conduct
        /// the grapple normally), "hold" (hold with the body part that hit, -20) or "skip". With no such step the menu
        /// is answered "skip". Skipped on the AI path (the AI chooses with AIProfile.ShouldHoldWithImprovedGrab).
        /// </summary>
        public static Step AnswerImprovedGrab(string choice) => new Step(StepKind.AnswerImprovedGrab) { MenuChoice = choice };

        /// <summary>
        /// Ui: answers the PC's Cleave target menu (PHB p.92; D7) that the step before it opens when it drops a foe (the
        /// menu opens unless the only candidate is a foe still in the fight): the option for actor <paramref name="target"/>,
        /// or "No Cleave attack" with null. With no
        /// such step the menu is answered "No Cleave attack". Skipped on the AI path (the AI picks with ChooseCleaveTargetForAI).
        /// </summary>
        public static Step AnswerCleave(string target) => new Step(StepKind.AnswerCleave) { Target = target };

        /// <summary>The ImprovedGrabMenu label prefix for an <see cref="AnswerImprovedGrab"/> choice.</summary>
        internal static string ImprovedGrabOptionPrefix(string choice)
        {
            switch ((choice ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "grapple": return "Improved Grab: grapple";
                case "hold": return "Improved Grab: hold";
                default: return "Skip the grapple";
            }
        }
        /// <summary>
        /// Casts a prepared spell at <paramref name="target"/>. Scripted: TryNPCPerformSpellCastForAI with a clone of the
        /// database spell (never the template) and <paramref name="metamagic"/> (batch 11 step 21: the NPC path casts it as
        /// the PC menu does); an area spell (AreaAimSearch.IsAreaCastForAI, Prayer's burst included) goes through
        /// TryNPCPerformAreaSpellCastForAI at the aim search's best aim whose area holds the target (batch 11 step 25
        /// review). Ui: the cast menu with the first unused prepared slot holding that spell, with
        /// <paramref name="metamagic"/> as the menu passes it (a prepared slot's, or a spontaneous caster's panel choice),
        /// then the target square (or, for a self-centered burst such as Prayer, the preview's confirmation).
        /// </summary>
        public static Step Cast(string spellId, string target, MetamagicData metamagic = null)
            => new Step(StepKind.Cast) { SpellId = spellId, Target = target, Metamagic = metamagic };
        /// <summary>
        /// Ui only: a cleric's spontaneous conversion (PHB p.32): the spell menu's Convert button on the prepared
        /// <paramref name="sacrificedSpellId"/> of <paramref name="level"/>, the metamagic panel's choice
        /// (<paramref name="metamagic"/>, null for none; PHB p.88), then the cure or inflict spell's target, as
        /// <see cref="Cast"/> (GameManager.Harness_SelectSpontaneousConversion; batch 11 step 21).
        /// </summary>
        public static Step Convert(string sacrificedSpellId, int level, string target, MetamagicData metamagic = null)
            => new Step(StepKind.Convert) { SpellId = sacrificedSpellId, ConvertLevel = level, Target = target, Metamagic = metamagic };
        /// <summary>
        /// Ui only: <see cref="Convert"/> aimed at the square (<paramref name="x"/>, <paramref name="y"/>), answering the
        /// selection lists the converted spell opens with <paramref name="choices"/> (an option label prefix, or "*" for the
        /// first): a druid's prepared spell given up for a summon nature's ally, whose creature and square the player picks
        /// (PHB p.35; batch 15 step 7, SPL-108).
        /// </summary>
        public static Step ConvertAt(string sacrificedSpellId, int level, int x, int y, params string[] choices)
            => new Step(StepKind.Convert)
            {
                SpellId = sacrificedSpellId, ConvertLevel = level, Cell = new Vector2Int(x, y), HasCell = true, Choices = choices ?? new string[0]
            };
        /// <summary>
        /// Ui only: <see cref="Cast"/> from the spell menu block of <paramref name="className"/> (a multiclass caster's
        /// prepared block or a spontaneous class's block, CombatUI.BeginClassCast; PHB p.59, batch 15 step 7, SPL-011,
        /// SPL-159), with <paramref name="metamagic"/> as the menu passes it.
        /// </summary>
        /// <summary>
        /// Uses the actor's spell-like ability <paramref name="spellId"/> on <paramref name="target"/> (batch 16 step 15, MM
        /// p.315): Ui, the spell menu's "Spell-like abilities" button (GameManager.Harness_SelectSpellLike) and the target
        /// square; Scripted, TryNPCPerformSpellCastForAI with the ability's AI candidate (SpellLikeAbilityRules.AiCandidate:
        /// the spell-like DC preset and the source tag, never cloned away). A single-target or self spell only on the NPC
        /// path.
        /// </summary>
        public static Step CastSpellLike(string spellId, string target)
            => new Step(StepKind.Cast) { SpellId = spellId, Target = target, SpellLike = true };
        public static Step CastAs(string spellId, string target, string className, MetamagicData metamagic = null)
            => new Step(StepKind.Cast) { SpellId = spellId, Target = target, Metamagic = metamagic, CastingClass = className };
        /// <summary>
        /// Ui only: <see cref="Cast"/>, answering each selection list the cast opens (the Resist Energy type after the spell
        /// is picked, the Magic Weapon weapon after the target is clicked) with <paramref name="choices"/> in order: an
        /// option label prefix, or "*" for the first option.
        /// </summary>
        public static Step CastChoosing(string spellId, string target, params string[] choices)
            => new Step(StepKind.Cast) { SpellId = spellId, Target = target, Choices = choices ?? new string[0] };
        /// <summary>
        /// <see cref="CastChoosing"/> aimed at the square (<paramref name="x"/>, <paramref name="y"/>) rather than at an actor:
        /// the destination of a Summon Monster or Summon Swarm cast, or the anchor of a Grease area. Ui: the choices answer
        /// the selection lists the cast opens (the Grease mode, the summoned creature, the swarm type) in order. Scripted (a
        /// Summon Monster or Summon Nature's Ally only, batch 11 step 27): the NPC summon cast places the creature the AI
        /// decider picks on that square (GameManager.TryNPCPerformSummonSpellCastForAI); <see cref="Cast"/> of a summon
        /// spell lets the AI pick the square too.
        /// </summary>
        public static Step CastAt(string spellId, int x, int y, params string[] choices)
            => new Step(StepKind.Cast) { SpellId = spellId, Cell = new Vector2Int(x, y), HasCell = true, Choices = choices ?? new string[0] };
        /// <summary>
        /// Ui only: casts a prepared melee touch spell and answers its touch-spell prompt Discharge Later
        /// (GameManager.BeginHoldTouchCharge, the cast core's HoldCharge resolve), so the caster holds the charge.
        /// </summary>
        public static Step CastHeld(string spellId) => new Step(StepKind.CastHeld) { SpellId = spellId };
        /// <summary>Ui only: the Discharge button (GameManager.OnDischargeHeldTouchButtonPressed), then the target's square.</summary>
        public static Step DeliverHeld(string target) => new Step(StepKind.DeliverHeld) { Target = target };
        /// <summary>
        /// Ui only: uses the first scroll or wand with ItemDatabase id <paramref name="itemId"/> in the actor's pack through
        /// GameManager.TryUseConsumableFromInventory (the Use Item panel's call), so a targeted spell enters the cast
        /// pipeline (InitiateScrollCastThroughPipeline, InitiateWandCastThroughPipeline). The target's square is clicked as
        /// soon as the target selection opens, after any AoO confirmation the item use raises (answer those with
        /// <see cref="AnswerAoO"/> steps).
        /// </summary>
        public static Step UseItem(string itemId, string target) => new Step(StepKind.UseItem) { ItemId = itemId, Target = target };
        /// <summary>
        /// A charge (with <paramref name="bullRush"/>, a bull rush on a charge). Ui: the Charge button (or the menu's Bull
        /// Rush (Charge) button), the target and the path confirmation; a pounce's Haste natural-attack chooser (CMB-124) is
        /// answered as in <see cref="FullAttack"/> with <paramref name="hasteAttack"/> (Ui only).
        /// </summary>
        public static Step Charge(string target, bool bullRush = false, string hasteAttack = null)
            => new Step(StepKind.Charge) { Target = target, BullRush = bullRush, NaturalAttackName = hasteAttack };
        /// <summary>
        /// An overrun the AI plans against <paramref name="target"/> (PHB p.157; batch 12 step 20): a move through its space,
        /// GameManager.TryPlanOverrunPathForAI then the one overrun (NPCExecuteOverrunForAI). AI path only; a Ui overrun
        /// names its square (<see cref="OverrunTo"/>).
        /// </summary>
        public static Step Overrun(string target) => new Step(StepKind.Overrun) { Target = target };
        /// <summary>
        /// An overrun move to (<paramref name="x"/>, <paramref name="y"/>) (PHB p.157; batch 12 step 20). Ui: the Special Attack
        /// menu's Overrun, the square and, when the "Overrun or Normal Move" dialog asks, Overrun. AI path: the overrun path to
        /// the square (GameManager.TryBuildOverrunPathForAI) and the one overrun.
        /// </summary>
        public static Step OverrunTo(int x, int y) => new Step(StepKind.Overrun) { Cell = new Vector2Int(x, y), HasCell = true };
        /// <summary>Ui: answers the pending AoO confirmation; skipped when no confirmation is open. Skipped on the AI path.</summary>
        public static Step AnswerAoO(AoOAnswer answer) => new Step(StepKind.AnswerAoO) { Answer = answer };
        /// <summary>Does nothing (an Ui turn still ends with End Turn when the steps run out).</summary>
        public static Step Pass() => new Step(StepKind.Pass);
        /// <summary>Ends the turn at once; later steps are dropped. Ui: the End Turn button.</summary>
        public static Step EndTurn() => new Step(StepKind.EndTurn);
        /// <summary>Records an 'assert' trace event with the check's result (read it with Expect.AssertsPass).</summary>
        public static Step Assert(string name, Func<ScenarioContext, bool> check) => new Step(StepKind.Assert) { AssertName = name, Check = check };
        public static Step Wait(int frames) => new Step(StepKind.Wait) { Frames = frames };

        /// <summary>A short label for the trace, such as "Move(14,10)" or "Maneuver(Trip,orc)".</summary>
        public string Describe()
        {
            switch (Kind)
            {
                case StepKind.Move:
                case StepKind.Withdraw:
                case StepKind.Run:
                case StepKind.MinimumMove:
                case StepKind.Tumble:
                case StepKind.FiveFootStep:
                case StepKind.Crawl:
                    if (Kind == StepKind.Tumble)
                        return "Tumble(" + Cell.x + "," + Cell.y + (ElevationFeet.HasValue ? "," + ElevationFeet.Value + "ft" : "") + (TumbleMode == TumbleMode.Accelerated ? ",accelerated" : "") + ")";
                    if (ElevationFeet.HasValue)
                        return "Fly(" + Cell.x + "," + Cell.y + "," + ElevationFeet.Value + "ft)";
                    return Kind + "(" + Cell.x + "," + Cell.y + ")";
                case StepKind.Attack:
                case StepKind.AttackAgain:
                case StepKind.Flurry:
                case StepKind.Smite:
                case StepKind.LayOnHands:
                case StepKind.FightDefensively:
                case StepKind.AnswerRetarget:
                    return Kind + "(" + (HasCell ? Cell.x + "," + Cell.y : Target) + ")";
                case StepKind.FullAttack:
                    return "FullAttack(" + (HasCell ? Cell.x + "," + Cell.y : Target) + (string.IsNullOrEmpty(NaturalAttackName) ? "" : ",haste=" + NaturalAttackName) + ")";
                case StepKind.NaturalAttack:
                    return "NaturalAttack(" + NaturalAttackName + "," + Target + ")";
                case StepKind.Maneuver:
                    return "Maneuver(" + ManeuverType + "," + Target + (OffHand ? ",offhand" : "") + ")";
                case StepKind.GrappleAction:
                    return "GrappleAction(" + GrappleKind + (string.IsNullOrEmpty(NaturalAttackName) ? "" : "," + NaturalAttackName)
                        + (HasCell ? "," + Cell.x + "," + Cell.y : "") + ")";
                case StepKind.AnswerImprovedGrab:
                    return "AnswerImprovedGrab(" + MenuChoice + ")";
                case StepKind.AnswerCleave:
                    return "AnswerCleave(" + (Target ?? "none") + ")";
                case StepKind.DualWield:
                    return "DualWield(" + Target + ")";
                case StepKind.Cast when SpellLike:
                    return "CastSpellLike(" + SpellId + "," + Target + ")";
                case StepKind.Cast:
                    return "Cast(" + SpellId + "," + (HasCell ? Cell.x + "," + Cell.y : Target) + (Metamagic != null && Metamagic.HasAnyMetamagic ? ",metamagic" : "")
                        + (Choices != null ? ",choose=" + string.Join("|", Choices) : "") + (CastingClass != null ? ",as=" + CastingClass : "") + ")";
                case StepKind.Convert:
                    return "Convert(" + SpellId + ",L" + ConvertLevel + "," + (HasCell ? Cell.x + "," + Cell.y : Target) + (Metamagic != null && Metamagic.HasAnyMetamagic ? ",metamagic" : "")
                        + (Choices != null ? ",choose=" + string.Join("|", Choices) : "") + ")";
                case StepKind.CastHeld:
                    return "CastHeld(" + SpellId + ")";
                case StepKind.DeliverHeld:
                    return "DeliverHeld(" + Target + ")";
                case StepKind.UseItem:
                    return "UseItem(" + ItemId + "," + Target + ")";
                case StepKind.Overrun:
                    return "Overrun(" + (HasCell ? Cell.x + "," + Cell.y : Target) + ")";
                case StepKind.Charge:
                    return "Charge(" + Target + (BullRush ? ",bullrush" : "") + (string.IsNullOrEmpty(NaturalAttackName) ? "" : ",haste=" + NaturalAttackName) + ")";
                case StepKind.AnswerAoO:
                    return "AnswerAoO(" + Answer + ")";
                case StepKind.Assert:
                    return "Assert(" + AssertName + ")";
                case StepKind.WildShape:
                    return "WildShape(" + FormId + ")";
                case StepKind.BardicMusic:
                    return "BardicMusic(" + Ability + (Targets != null && Targets.Length > 0 ? "," + string.Join(",", Targets) : "")
                        + (string.IsNullOrEmpty(Skill) ? "" : "," + Skill) + ")";
                case StepKind.BardicSuggestion:
                    return "BardicSuggestion(" + Target + ")";
                case StepKind.Wait:
                    return "Wait(" + Frames + ")";
                case StepKind.AidAnother:
                    return "AidAnother(" + Target + ",vs=" + Opponent + "," + Variant + ")";
                case StepKind.WakeAlly:
                    return "WakeAlly(" + Target + ")";
                case StepKind.FirstAid:
                    return "FirstAid(" + Target + ")";
                case StepKind.Delay:
                    return "Delay(" + (Target ?? "own count") + ")";
                case StepKind.StartFullRound:
                    return "StartFullRound(" + Variant + (Target != null ? "," + Target : "") + (SpellId != null ? "," + SpellId : "") + ")";
                case StepKind.MoveAttackMove:
                    return (MoveAttackKind == global::MoveAttackMoveKind.SpringAttack ? "SpringAttack(" : "ShotOnTheRun(") + Target + "," + Cell.x + "," + Cell.y
                        + (ElevationFeet.HasValue ? "," + ElevationFeet.Value + "ft" : "") + "->" + EndCell.x + "," + EndCell.y
                        + (EndElevationFeet.HasValue ? "," + EndElevationFeet.Value + "ft" : "") + ")";
                case StepKind.Ready:
                    return "Ready(" + ReadyTrigger + "," + ReadyKind + (Target != null ? "," + Target : "") + (SpellId != null ? "," + SpellId : "") + ")";
                case StepKind.TurnUndead:
                    return "TurnUndead(" + Variant + ")";
                case StepKind.GazeStance:
                    return "GazeStance(" + Variant + ")";
                case StepKind.Grope:
                    return "Grope(" + Cell.x + "," + Cell.y + " " + EndCell.x + "," + EndCell.y + ")";
                case StepKind.LookAgain:
                    return "LookAgain(" + Variant + ")";
                case StepKind.Manyshot:
                    return "Manyshot(" + Target + (Variant != null ? "," + Variant + " arrows" : "") + ")";
                case StepKind.MonsterAbility:
                    return "MonsterAbility(" + ActionId + "," + Target + (BreathMode >= 0 ? ",mode=" + BreathMode : "") + (Variant != null ? ",variant=" + Variant : "") + ")";
                case StepKind.AttackWall:
                    return "AttackWall(" + Cell.x + "," + Cell.y + "," + Variant + ")";
                case StepKind.Action:
                    return "Action(" + ActionId + (Target != null ? "," + Target : "") + (Opponent != null ? ",vs=" + Opponent : "") + (HasCell ? "," + Cell.x + "," + Cell.y : "")
                        + (ItemId != null ? ",item=" + ItemId : "") + (Variant != null ? ",variant=" + Variant : "") + ")";
                default:
                    return Kind.ToString();
            }
        }

        public override string ToString() => Describe();

        /// <summary>Null when an actor with <paramref name="control"/> can run this step, else the problem.</summary>
        internal string Problem(Control control, ScenarioDef def)
        {
            bool needsTarget = ((Kind == StepKind.Attack || Kind == StepKind.FullAttack) && !HasCell) || Kind == StepKind.AttackAgain || Kind == StepKind.Flurry
                || Kind == StepKind.Smite || Kind == StepKind.LayOnHands
                || Kind == StepKind.Maneuver || (Kind == StepKind.Cast && !HasCell) || Kind == StepKind.Charge || Kind == StepKind.NaturalAttack
                || Kind == StepKind.UseItem || Kind == StepKind.DeliverHeld || (Kind == StepKind.Convert && !HasCell) || Kind == StepKind.DualWield
                || (Kind == StepKind.Overrun && !HasCell) || Kind == StepKind.AidAnother || Kind == StepKind.WakeAlly || Kind == StepKind.FirstAid
                || Kind == StepKind.FightDefensively || Kind == StepKind.MoveAttackMove || Kind == StepKind.Manyshot;
            if (Opponent != null && def.Find(Opponent) == null)
                return Describe() + ": opponent '" + Opponent + "' is not an actor";
            if (Kind == StepKind.AidAnother && string.IsNullOrEmpty(Opponent))
                return Describe() + ": no opponent";
            if (needsTarget && (string.IsNullOrEmpty(Target) || def.Find(Target) == null))
                return Describe() + ": target '" + Target + "' is not an actor";
            bool hasCell = Kind == StepKind.Move || Kind == StepKind.Withdraw || Kind == StepKind.Run || Kind == StepKind.MinimumMove || Kind == StepKind.Tumble || Kind == StepKind.FiveFootStep || Kind == StepKind.Crawl || HasCell;
            if (hasCell && (Cell.x < 0 || Cell.y < 0 || Cell.x >= ScenarioLimits.GridWidth || Cell.y >= ScenarioLimits.GridHeight))
                return Describe() + ": square off the grid";
            if (Kind == StepKind.MoveAttackMove && (Cell.x < 0 || Cell.y < 0 || Cell.x >= ScenarioLimits.GridWidth || Cell.y >= ScenarioLimits.GridHeight
                || EndCell.x < 0 || EndCell.y < 0 || EndCell.x >= ScenarioLimits.GridWidth || EndCell.y >= ScenarioLimits.GridHeight))
                return Describe() + ": square off the grid";
            if (Kind == StepKind.MoveAttackMove && control == Control.Ui && (ElevationFeet.HasValue || EndElevationFeet.HasValue))
                return Describe() + ": the PC panel's split move is level (heights only on a Scripted step)";
            if (Kind == StepKind.GrappleAction && Array.IndexOf(GrappleKinds, GrappleKind) < 0)
                return Describe() + ": unknown grapple action (" + string.Join(", ", GrappleKinds) + ")";
            if ((Kind == StepKind.Cast || Kind == StepKind.CastHeld || Kind == StepKind.Convert) && string.IsNullOrEmpty(SpellId))
                return Kind + " without a spell id";
            if (Kind == StepKind.UseItem && string.IsNullOrEmpty(ItemId))
                return "UseItem without an item id";
            if (Kind == StepKind.Action)
            {
                if (ActionCatalog.Get(ActionId) == null)
                    return Describe() + ": no catalog action '" + ActionId + "'";
                if (Target != null && def.Find(Target) == null)
                    return Describe() + ": target '" + Target + "' is not an actor";
                if (ItemId != null && !ItemDatabase.HasItem(ItemId))
                    return Describe() + ": no item '" + ItemId + "' in ItemDatabase";
            }
            if (Kind == StepKind.MonsterAbility)
            {
                ActionDefinition monsterEntry = ActionCatalog.Get(ActionId);
                if (monsterEntry == null || monsterEntry.Category != ActionCategory.MonsterAbility)
                    return Describe() + ": '" + ActionId + "' is not a monster-ability entry";
                // A sonic attack's spread needs no target (batch 16 step 18).
                bool targetOptional = ActionId == ActionIds.SonicAttack && string.IsNullOrEmpty(Target);
                if (!targetOptional && (string.IsNullOrEmpty(Target) || def.Find(Target) == null))
                    return Describe() + ": target '" + Target + "' is not an actor";
            }
            if (Kind == StepKind.Delay && Target != null && def.Find(Target) == null)
                return Describe() + ": actor '" + Target + "' is not an actor";
            if (Kind == StepKind.StartFullRound)
            {
                if (Variant != global::StartedFullRoundRules.ReloadVariant && Variant != global::StartedFullRoundRules.CoupDeGraceVariant
                    && Variant != global::StartedFullRoundRules.CastVariant)
                    return Describe() + ": no full-round action named (reload, coup-de-grace or cast)";
                if (Variant == global::StartedFullRoundRules.CoupDeGraceVariant && (string.IsNullOrEmpty(Target) || def.Find(Target) == null))
                    return Describe() + ": target '" + Target + "' is not an actor";
                if (Variant == global::StartedFullRoundRules.CastVariant && (string.IsNullOrEmpty(SpellId) || SpellDatabase.GetSpell(SpellId) == null))
                    return Describe() + ": no spell '" + SpellId + "' in SpellDatabase";
            }
            if (Kind == StepKind.Ready)
            {
                if (Target != null && def.Find(Target) == null)
                    return Describe() + ": actor '" + Target + "' is not an actor";
                if (ReadyKind == global::ReadiedActionKind.CastSpell && (string.IsNullOrEmpty(SpellId) || SpellDatabase.GetSpell(SpellId) == null))
                    return Describe() + ": no spell '" + SpellId + "' in SpellDatabase";
            }
            if (Kind == StepKind.GazeStance && !GazeRules.TryParseStance(Variant, out global::GazeStance _) && !GazeRules.TryParseGazeSwitch(Variant, out bool _))
                return Describe() + ": no stance named (normal, averted, shut, gaze-off or gaze-on)";
            if (Kind == StepKind.Grope && (EndCell.x < 0 || EndCell.y < 0 || EndCell.x >= ScenarioLimits.GridWidth || EndCell.y >= ScenarioLimits.GridHeight))
                return Describe() + ": square off the grid";
            if (Kind == StepKind.LookAgain && Variant != NoticeRules.SpotVariant && Variant != NoticeRules.ListenVariant && Variant != NoticeRules.SmellVariant)
                return Describe() + ": no way of looking named (spot, listen or smell)";
            if (Kind == StepKind.WildShape && (string.IsNullOrEmpty(FormId) || NPCDatabase.Get(FormId) == null))
                return Describe() + ": no bestiary entry '" + FormId + "'";
            if (Kind == StepKind.AnswerCleave && Target != null && def.Find(Target) == null)
                return Describe() + ": target '" + Target + "' is not an actor";
            if (Kind == StepKind.BardicSuggestion && (string.IsNullOrEmpty(Target) || def.Find(Target) == null))
                return Describe() + ": target '" + Target + "' is not an actor";
            if (Kind == StepKind.BardicMusic && Targets != null)
                foreach (string t in Targets)
                    if (def.Find(t) == null)
                        return Describe() + ": target '" + t + "' is not an actor";
            if (Kind == StepKind.Maneuver && ManeuverType == SpecialAttackType.BullRushCharge)
                return Describe() + ": a bull rush on a charge is Charge(target, bullRush: true)";
            if (Kind == StepKind.Assert && Check == null)
                return Describe() + ": no check";
            if (Kind == StepKind.Wait && Frames < 0)
                return Describe() + ": negative frames";
            if (Kind == StepKind.NaturalAttack && string.IsNullOrEmpty(NaturalAttackName))
                return Describe() + ": no natural attack name";
            if (control == Control.Ui && Kind == StepKind.Overrun && !HasCell)
                return Describe() + ": a Ui overrun names its square (OverrunTo(x, y)); the AI plan is Overrun(target) on the AI path";
            if (control != Control.Ui && HasCell && (Kind == StepKind.Attack || Kind == StepKind.FullAttack))
                return Describe() + ": an attack at a square is a Ui click";
            if (control != Control.Ui)
            {
                // A grapple escape, move or pin has the AI-path executor (GameManager.RunGrappleActionForAI, batch 12 step 19;
                // the pin since batch 16 step 14, for the blood drain's AI scenario).
                // The grapple attack and Retrieve a Spell Component since combat basics step 21 (CMB-145, CMB-033).
                bool aiGrapple = Kind == StepKind.GrappleAction && (GrappleKind == "Escape" || GrappleKind == "Move" || GrappleKind == "EscapeArtist" || GrappleKind == "Pin"
                    || (GrappleKind == "Attack" && string.IsNullOrEmpty(NaturalAttackName)) || GrappleKind == "LightWeapon" || GrappleKind == "Retrieve") && !HasCell;
                // Holding a touch charge and delivering it have shared executors since batch 13 step 6 (the cast entry with
                // the AI hold request, TryNPCHoldTouchChargeForAI; the deliver-held-charge entry), so they run on both paths.
                if ((Kind == StepKind.GrappleAction && !aiGrapple) || Kind == StepKind.NaturalAttack
                    || Kind == StepKind.UseItem || Kind == StepKind.Convert
                    || Kind == StepKind.DualWield || Kind == StepKind.FightDefensively)
                    return Describe() + " is Ui only (the NPC path has no executor for it)";
                // A summon aimed at a square is the one square cast the NPC path has (batch 11 step 27, SPL-091).
                bool summonAtSquare = Kind == StepKind.Cast && SummoningService.IsSummonMonsterSpell(SpellDatabase.GetSpell(SpellId));
                if (Kind == StepKind.Cast && HasCell && !summonAtSquare)
                    return Describe() + ": a cast aimed at a square is Ui only (the NPC path casts at an actor, or a summon at a square)";
                if (Kind == StepKind.Cast && Choices != null && Choices.Length > 0)
                    return Describe() + ": selection-list choices are Ui only (the NPC path makes its own)";
                if (Kind == StepKind.Cast && CastingClass != null)
                    return Describe() + ": the spell menu's class block is Ui only (the NPC path's class is SpellcastingComponent.CastingClassFor)";
                if (Kind == StepKind.Cast && SpellLike && AreaAimSearch.IsAreaCastForAI(SpellDatabase.GetSpell(SpellId)))
                    return Describe() + ": a Scripted spell-like area use has no step yet (the AI's area candidates are batch 16 step 16)";

                if ((Kind == StepKind.FullAttack || Kind == StepKind.Charge) && !string.IsNullOrEmpty(NaturalAttackName))
                    return Describe() + ": the Haste pick is Ui only (the AI path picks with NaturalAttackChoice)";
            }
            return null;
        }
    }

    /// <summary>The typed steps one actor takes in one round (round 0: every round without its own script).</summary>
    public sealed class TurnScript
    {
        public string Actor;
        public int Round;
        public List<Step> Steps = new List<Step>();
    }

    /// <summary>
    /// Runs typed steps. The AI path (<see cref="RunAi"/>) is the coroutine ScenarioHooks.ScriptedTurn hands to
    /// AIService.ExecuteNPCTurn; the UI path (<see cref="UiTurnDriver"/>) is ticked by the runner every frame.
    /// Every step ends as a 'step' trace event with status done, refused (no state change), skipped or dropped.
    /// </summary>
    internal static class ScriptedSteps
    {
        /// <summary>
        /// A Ui step (or End Turn, or the return of the action menu) that has not settled after this many frames AND
        /// <see cref="UiSettleGameSeconds"/> game-seconds ends the job as SoftLock. Both must pass, as in the core
        /// watchdog (ScenarioChecks.Frame): fast mode runs about one game-second per frame, while watch mode runs
        /// hundreds of frames per real second and a maneuver with its AoO and attack delays can take a few seconds.
        /// </summary>
        public const int UiSettleFrames = 600;
        public const float UiSettleGameSeconds = 30f;

        private static readonly HashSet<string> ActingEvents = new HashSet<string>
        {
            "attack", "aoo", "maneuver", "move", "cond", "threatened_cast", "hp", "nl"
        };

        /// <summary>
        /// A state fingerprint for refused-step detection: the count of game events in the trace plus the actor's
        /// position, action economy and conditions. Unchanged across a step means the step changed nothing.
        /// </summary>
        public static string Fingerprint(ScenarioJob job, CharacterController a)
        {
            int n = 0;
            IReadOnlyList<TraceEvent> events = job.Trace.Events;
            for (int i = 0; i < events.Count; i++)
                if (ActingEvents.Contains(events[i].Ev))
                    n++;
            var sb = new StringBuilder();
            sb.Append(n).Append('|');
            if (a != null && a.Stats != null)
            {
                sb.Append(a.GridPosition).Append('|');
                ActionEconomy act = a.Actions;
                if (act != null)
                    sb.Append(act.StandardActionUsed).Append(act.MoveActionUsed).Append(act.FullRoundActionUsed)
                      .Append(act.StandardConvertedToMove).Append(act.HasMoved5Ft).Append(act.SwiftActionUsed);
                sb.Append('|').Append(string.Join(",", ScenarioTrace.ConditionNames(a)));
                // A bardic music stop costs no action: the song under way and the uses left show the change.
                sb.Append('|').Append(BardicMusicRules.ActiveAbility(a.Stats)).Append(BardicMusicRules.UsesLeft(a.Stats));
                // A spittle costs no action (MM p.126; batch 13 step 18): its once-per-round mark shows the change.
                sb.Append('|').Append(a.FreeRangedSpecialUsedThisRound);
                // A gaze stance costs no action (batch 16 step 13): the stance shows the change, or the one waiting for the
                // next turn and a gaze turned off (batch 17 step 3).
                sb.Append('|').Append(a.GazeStance).Append(',').Append(a.PendingGazeStance).Append(',').Append(a.GazeTurnedOff);
                // A delay costs no action (combat basics step 15): the turn order's delay record shows the change.
                sb.Append('|').Append(job.Gm != null && job.Gm.IsDelaying(a));
                // A Stunning Fist declaration costs no action (combat basics step 19): the declaration shows the change.
                sb.Append('|').Append(a.Stats.StunningFistDeclared);
                // A free draw or drop costs no action either (Quick Draw, a draw with a move, a drop; batch 13 step 15): the
                // items in hand show the change.
                global::Inventory held = a.InventoryComp != null ? a.InventoryComp.CharacterInventory : null;
                sb.Append('|').Append(held != null && held.RightHandSlot != null ? held.RightHandSlot.Id : "-")
                  .Append(',').Append(held != null && held.LeftHandSlot != null ? held.LeftHandSlot.Id : "-")
                  .Append(',').Append(a.RetrievedItem != null ? a.RetrievedItem.Id : "-");
            }
            return sb.ToString();
        }

        public static void EmitStep(ScenarioJob job, CharacterController actor, string path, int index, Step step, string status, string note)
        {
            if (job.Trace == null || job.Trace.Closed)
                return;
            TraceEvent ev = job.Trace.Emit("step").Set("actor", job.Trace.KeyOf(actor)).Set("path", path).Set("i", index)
                .Set("step", step != null ? step.Describe() : "EndTurn").Set("kind", step != null ? step.Kind.ToString() : "EndTurn")
                .Set("status", status);
            if (note != null)
                ev.Set("note", note);
        }

        public static void EmitAssert(ScenarioJob job, CharacterController actor, Step step, bool ok, string error)
        {
            if (job.Trace == null || job.Trace.Closed)
                return;
            TraceEvent ev = job.Trace.Emit("assert").Set("actor", job.Trace.KeyOf(actor)).Set("name", step.AssertName).Set("ok", ok);
            if (error != null)
                ev.Set("error", error);
        }

        /// <summary>Why the actor's remaining steps are dropped, or null to go on.</summary>
        public static string StopReason(ScenarioJob job, CharacterController a)
        {
            if (job.Decided)
                return "job decided";
            if (job.Gm == null || job.Gm.CurrentPhase == GameManager.TurnPhase.CombatOver)
                return "combat over";
            if (ScenarioChecks.IsDown(a))
                return "actor down";
            return null;
        }

        public static void DropRest(ScenarioJob job, CharacterController a, string path, List<Step> steps, int from, string why)
        {
            for (int j = from; j < steps.Count; j++)
                EmitStep(job, a, path, j, steps[j], "dropped", why);
        }

        private static void RunAssert(ScenarioJob job, CharacterController a, Step step, string path, int index)
        {
            bool ok;
            string error = null;
            try { ok = step.Check(job.Ctx); }
            catch (Exception ex) { ok = false; error = ex.GetType().Name + ": " + ex.Message; }
            EmitAssert(job, a, step, ok, error);
            EmitStep(job, a, path, index, step, "done", ok ? "assert ok" : "assert failed");
        }

        /// <summary>
        /// The AI-path executor for a Scripted actor's turn. Each step calls the same GameManager *ForAI entry point
        /// AIService uses, with the same bookkeeping at the call site (a move spends the move action afterwards, or
        /// the standard action converted to a move, as ConsumeMoveAction does).
        /// </summary>
        public static IEnumerator RunAi(ScenarioJob job, CharacterController a, List<Step> steps)
        {
            GameManager gm = job.Gm;
            const string path = "ai";
            for (int i = 0; i < steps.Count; i++)
            {
                Step s = steps[i];
                string stop = StopReason(job, a);
                if (stop != null)
                {
                    DropRest(job, a, path, steps, i, stop);
                    yield break;
                }

                if (s.Kind == StepKind.Pass)
                {
                    EmitStep(job, a, path, i, s, "done", null);
                    continue;
                }
                if (s.Kind == StepKind.EndTurn)
                {
                    EmitStep(job, a, path, i, s, "done", null);
                    DropRest(job, a, path, steps, i + 1, "turn ended by EndTurn");
                    yield break;
                }
                if (s.Kind == StepKind.Assert)
                {
                    RunAssert(job, a, s, path, i);
                    continue;
                }
                if (s.Kind == StepKind.AnswerAoO || s.Kind == StepKind.AnswerImprovedGrab || s.Kind == StepKind.AnswerCleave || s.Kind == StepKind.AnswerRetarget)
                {
                    EmitStep(job, a, path, i, s, "skipped", "no prompts on the AI path");
                    continue;
                }
                if (s.Kind == StepKind.Wait)
                {
                    for (int f = 0; f < s.Frames; f++)
                        yield return null;
                    EmitStep(job, a, path, i, s, "done", null);
                    continue;
                }

                // A grappling creature's turn belongs to the grapple rules (AIService.RunGrappleTurnForAI), which the
                // AI executors below bypass: refuse movement and ordinary attacks instead of breaking those rules.
                if (a.IsGrappling() && (s.Kind == StepKind.Move || s.Kind == StepKind.Withdraw || s.Kind == StepKind.Run || s.Kind == StepKind.MinimumMove || s.Kind == StepKind.Tumble || s.Kind == StepKind.FiveFootStep
                    || s.Kind == StepKind.MoveAttackMove || s.Kind == StepKind.WhirlwindAttack || s.Kind == StepKind.Manyshot
                    || s.Kind == StepKind.Attack || s.Kind == StepKind.AttackAgain || s.Kind == StepKind.FullAttack || s.Kind == StepKind.Flurry
                    || s.Kind == StepKind.Smite || s.Kind == StepKind.Charge || s.Kind == StepKind.Overrun
                    || (s.Kind == StepKind.Action && BypassesGrappleRules(s.ActionId))))
                {
                    EmitStep(job, a, path, i, s, "refused", "grappling (no AI-path grapple executor; let the AI run this turn)");
                    continue;
                }

                string before = Fingerprint(job, a);
                int hookErrorsBefore = ScenarioHooks.HookErrors.Count;
                bool? ok = null;
                string note = null;
                CharacterController target = s.Target != null ? job.Ctx.Get(s.Target) : null;
                ActionEconomy act = a.Actions;

                // The step's actions are probes (batch 14 step 10, AI-080): a scripted step may try a refused action on
                // purpose, so the legal set's shadow record counts it apart from an AI-run pick. Restored in the finally,
                // so a step that throws leaves no probe actor set (and cleared at each job's start and end, should a
                // stopped coroutine skip the finally).
                bool delayedNow = false; // a Delay step that delayed: the rest of the script waits for the delayed turn
                ActionContext.ProbeScope probeScope = ActionContext.BeginProbe(a);
                try
                {
                switch (s.Kind)
                {
                    case StepKind.Move:
                    {
                        // The executor asks the shared movement legality (MovementService.CanStartMovement, batch 12 step 22):
                        // a 5-ft step taken, no move action, prone or grappling refuse the move there, as for the AI. It
                        // spends the move action (or converts the standard action) before the first step, as every move
                        // (D3, batch 13 step 10); no path refuses the move with nothing spent.
                        var moveAttempt = new MoveAttempt();
                        // A Fly step names the height the move ends at (batch 16 step 7, DC9).
                        yield return gm.MoveCharacterAlongComputedPathForAI(
                            MoveRequest.ForAI(a, s.Cell, gm.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, moveAttempt).ConvertingStandard()
                                .AtElevation(s.ElevationFeet).WithTumble(TumbleMode.None)); // a scripted Move never tumbles; Step.Tumble does
                        if (moveAttempt.Refused) { ok = false; note = moveAttempt.NoPath ? "no path" : moveAttempt.Reason; break; }
                        if (!moveAttempt.Started) { ok = false; note = "no path"; break; }
                        break;
                    }

                    case StepKind.Tumble:
                    {
                        // The catalog's move with Tumble (combat basics step 14, PHB p.84): the executor refuses it for a
                        // creature that may not tumble, halves the budget at half speed and makes the checks while it walks.
                        var tumbleAttempt = new MoveAttempt();
                        yield return gm.MoveCharacterAlongComputedPathForAI(
                            MoveRequest.ForAI(a, s.Cell, gm.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, tumbleAttempt).ConvertingStandard()
                                .AtElevation(s.ElevationFeet).WithTumble(s.TumbleMode));
                        if (tumbleAttempt.Refused) { ok = false; note = tumbleAttempt.NoPath ? "no path" : tumbleAttempt.Reason; break; }
                        if (!tumbleAttempt.Started) { ok = false; note = "no path"; break; }
                        break;
                    }

                    case StepKind.Withdraw:
                    {
                        // The executor spends the full-round action, or a Restricted Withdraw's standard action, after the
                        // shared legality (PHB p.143-144; GRID-022).
                        var withdrawAttempt = new MoveAttempt();
                        yield return gm.ExecuteWithdrawMovementForAI(a, s.Cell, gm.GetPlayerMoveSecondsPerStepForAI(), withdrawAttempt);
                        if (withdrawAttempt.Refused) { ok = false; note = withdrawAttempt.Reason; }
                        else if (!withdrawAttempt.Started) { ok = false; note = "no path"; }
                        break;
                    }

                    case StepKind.MinimumMove:
                    {
                        var slowAttempt = new MoveAttempt();
                        yield return gm.ExecuteMinimumMoveForAI(a, s.Cell, gm.GetPlayerMoveSecondsPerStepForAI(), slowAttempt);
                        if (slowAttempt.Refused) { ok = false; note = slowAttempt.Reason; }
                        else if (!slowAttempt.Started) { ok = false; note = "no path"; }
                        break;
                    }

                    case StepKind.Run:
                    {
                        // The catalog's run entry (combat basics step 13): the shared run legality, the straight line, the
                        // Constitution limit and the full-round action, all in the executor (PHB p.144).
                        var runAttempt = new MoveAttempt();
                        yield return gm.ExecuteRunMovementForAI(a, s.Cell, gm.GetPlayerMoveSecondsPerStepForAI(), runAttempt);
                        if (runAttempt.Refused) { ok = false; note = runAttempt.Reason; }
                        else if (!runAttempt.Started) { ok = false; note = "no path"; }
                        break;
                    }

                    case StepKind.FiveFootStep:
                        ok = gm.TryTakeFiveFootStepForAI(a, s.Cell);
                        yield return null;
                        break;

                    case StepKind.StandUp:
                        if (!a.HasCondition(CombatConditionType.Prone)) { ok = false; note = "not prone"; break; }
                        yield return gm.TryStandUpFromProneForAI(a);
                        break;

                    case StepKind.Crawl:
                    case StepKind.DropProne:
                    case StepKind.Reload:
                    {
                        // The catalog's shared executors (batch 13 step 12, D4, D5), the PC buttons' own.
                        string postureId = s.Kind == StepKind.Crawl ? ActionIds.Crawl : s.Kind == StepKind.DropProne ? ActionIds.DropProne : ActionIds.Reload;
                        ActionContext postureCtx = ActionContext.For(postureId, a, global::ActorSource.AI);
                        if (s.Kind == StepKind.Crawl)
                            postureCtx.Cell = s.Cell;
                        var postureOutcome = new ActionOutcome();
                        yield return gm.RunAIAction(postureCtx, postureOutcome);
                        ok = postureOutcome.Performed;
                        if (!postureOutcome.Performed) note = postureOutcome.Refusal.Reason;
                        break;
                    }

                    case StepKind.Attack:
                    case StepKind.AttackAgain:
                    case StepKind.FullAttack:
                        if (target == null || target.Stats == null || target.Stats.IsDead) { ok = false; note = "no live target"; break; }
                        if (s.Kind == StepKind.FullAttack && !act.HasFullRoundAction) { ok = false; note = "no full-round action"; break; }
                        yield return gm.NPCPerformAttackForAI(a, target);
                        break;

                    case StepKind.Flurry:
                        if (target == null || target.Stats == null || target.Stats.IsDead) { ok = false; note = "no live target"; break; }
                        if (!a.TryBeginFlurryOfBlows(out string flurryRefusal)) { ok = false; note = flurryRefusal; break; }
                        yield return gm.NPCPerformAttackForAI(a, target);
                        break;

                    case StepKind.Smite:
                        if (target == null || target.Stats == null || target.Stats.IsDead) { ok = false; note = "no live target"; break; }
                        if (SmiteRules.TryDeclare(a, out string smiteRefusal) == null) { ok = false; note = smiteRefusal; break; }
                        yield return gm.NPCPerformAttackForAI(a, target);
                        break;

                    case StepKind.LayOnHands:
                        if (target == null) { ok = false; note = "no target"; break; }
                        if (!LayOnHandsRules.CanUse(a, out string lohRefusal)) { ok = false; note = lohRefusal; break; }
                        ok = gm.TryLayOnHandsForAI(a, target);
                        yield return null;
                        break;

                    case StepKind.WildShape:
                        if (!WildShapeRules.CanAssume(a, out string wildShapeRefusal)) { ok = false; note = wildShapeRefusal; break; }
                        ok = gm.TryWildShapeForAI(a, s.FormId);
                        if (ok == false) note = "refused (see the combat log)";
                        yield return null;
                        break;

                    case StepKind.RevertWildShape:
                        if (!WildShapeRules.CanRevert(a, out string revertRefusal)) { ok = false; note = revertRefusal; break; }
                        ok = gm.TryWildShapeRevertForAI(a);
                        yield return null;
                        break;

                    case StepKind.BardicMusic:
                    {
                        if (!BardicMusicRules.CanStart(a, s.Ability, out string bardicRefusal)) { ok = false; note = bardicRefusal; break; }
                        var bardicTargets = new List<CharacterController>();
                        if (s.Targets != null)
                            foreach (string key in s.Targets)
                                bardicTargets.Add(job.Ctx.Get(key));
                        ok = gm.TryBardicMusicForAI(a, s.Ability, bardicTargets, s.Skill);
                        if (ok == false) note = "refused (see the combat log)";
                        yield return null;
                        break;
                    }

                    case StepKind.BardicConcentrate:
                        if (!BardicMusicRules.CanConcentrate(a, out string concentrateRefusal)) { ok = false; note = concentrateRefusal; break; }
                        ok = gm.TryBardicConcentrateForAI(a);
                        yield return null;
                        break;

                    case StepKind.BardicSuggestion:
                    {
                        string suggestionRefusal = BardicMusicRules.SuggestionTargetProblem(a, target);
                        if (suggestionRefusal != null) { ok = false; note = suggestionRefusal; break; }
                        ok = gm.TryBardicSuggestionForAI(a, target);
                        yield return null;
                        break;
                    }

                    case StepKind.BardicStop:
                        if (!BardicMusicRules.IsPerforming(a.Stats)) { ok = false; note = "not performing"; break; }
                        ok = gm.TryBardicStopForAI(a);
                        yield return null;
                        break;

                    case StepKind.MaintainConcentration:
                        if (!ConcentrationRules.CanMaintain(a, out string maintainRefusal)) { ok = false; note = maintainRefusal; break; }
                        ok = gm.TryMaintainConcentrationForAI(a);
                        yield return null;
                        break;

                    case StepKind.Action:
                    {
                        var actionOutcome = new ActionOutcome();
                        ActionContext actionCtx = BuildActionContext(a, s, target, global::ActorSource.AI, out string itemNote,
                            s.Opponent != null ? job.Ctx.Get(s.Opponent) : null);
                        yield return gm.RunAIAction(actionCtx, actionOutcome);
                        ok = actionOutcome.Performed;
                        if (!actionOutcome.Performed) note = actionOutcome.Refusal.Reason;
                        if (itemNote != null) note = note == null ? itemNote : itemNote + "; " + note;
                        break;
                    }

                    case StepKind.AidAnother:
                    case StepKind.WakeAlly:
                    case StepKind.FirstAid:
                    {
                        // The catalog's shared executors (batch 13 step 13, D6; first aid, combat basics step 12), as the PC menu runs them.
                        ActionContext supportCtx = ActionContext.For(s.Kind == StepKind.AidAnother ? ActionIds.AidAnother
                                : s.Kind == StepKind.FirstAid ? ActionIds.FirstAid : ActionIds.WakeAlly,
                            a, global::ActorSource.AI, target);
                        if (s.Kind == StepKind.AidAnother)
                        {
                            supportCtx.Opponent = s.Opponent != null ? job.Ctx.Get(s.Opponent) : null;
                            supportCtx.Variant = s.Variant;
                        }
                        var supportOutcome = new ActionOutcome();
                        yield return gm.RunAIAction(supportCtx, supportOutcome);
                        ok = supportOutcome.Performed;
                        if (!supportOutcome.Performed) note = supportOutcome.Refusal.Reason;
                        break;
                    }

                    case StepKind.MonsterAbility:
                    {
                        // The catalog's monster-ability entries (batch 13 step 18, D11), as the AI runs them.
                        var monsterOutcome = new ActionOutcome();
                        ActionContext monsterCtx = ActionContext.For(s.ActionId, a, global::ActorSource.AI, target);
                        monsterCtx.BreathMode = Mathf.Max(0, s.BreathMode);
                        monsterCtx.Variant = s.Variant; // a sonic attack's effect (batch 16 step 18)
                        yield return gm.RunAIAction(monsterCtx, monsterOutcome);
                        ok = monsterOutcome.Performed;
                        if (!monsterOutcome.Performed) note = monsterOutcome.Refusal.Reason;
                        break;
                    }

                    case StepKind.TurnUndead:
                    case StepKind.Rage:
                    {
                        // The catalog's class-ability entries (batch 13 step 16, D9, D10), as the AI runs them.
                        ActionContext classCtx = ActionContext.For(s.Kind == StepKind.TurnUndead ? ActionIds.TurnUndead : ActionIds.Rage, a, global::ActorSource.AI);
                        if (s.Kind == StepKind.TurnUndead)
                            classCtx.CoreRequest = new TurnUndeadRequest { IncludeTurned = s.Variant == "include" };
                        var classOutcome = new ActionOutcome();
                        yield return gm.RunAIAction(classCtx, classOutcome);
                        ok = classOutcome.Performed;
                        if (!classOutcome.Performed) note = classOutcome.Refusal.Reason;
                        break;
                    }

                    case StepKind.AttackWall:
                    {
                        // The catalog's attack-wall entry (batch 13 step 13), as the NPC's wall branch runs it.
                        ActionContext wallCtx = ActionContext.For(ActionIds.AttackWall, a, global::ActorSource.AI);
                        wallCtx.Cell = s.Cell;
                        wallCtx.Variant = s.Variant;
                        var wallOutcome = new ActionOutcome();
                        yield return gm.RunAIAction(wallCtx, wallOutcome);
                        ok = wallOutcome.Performed;
                        if (!wallOutcome.Performed) note = wallOutcome.Refusal.Reason;
                        break;
                    }

                    case StepKind.CastHeld:
                    {
                        // The AI's hold of a touch charge (the cast entry with SpellCastRequest.ForAIHoldCharge, PHB p.141).
                        SpellData heldTemplate = SpellDatabase.GetSpell(s.SpellId);
                        if (heldTemplate == null) { ok = false; note = "unknown spell"; break; }
                        string preH = Preconditions(a, null);
                        ok = gm.TryNPCHoldTouchChargeForAI(a, heldTemplate.Clone(), s.Metamagic);
                        if (ok == false) note = "hold executor returned false (" + preH + ")";
                        yield return null;
                        break;
                    }

                    case StepKind.DeliverHeld:
                    {
                        if (target == null || target.Stats == null || target.Stats.IsDead) { ok = false; note = "no live target"; break; }
                        var delivery = new ActionOutcome();
                        yield return gm.RunAIAction(ActionContext.For(ActionIds.DeliverHeldCharge, a, global::ActorSource.AI, target), delivery);
                        ok = delivery.Performed;
                        if (!delivery.Performed) note = delivery.Refusal.Reason;
                        break;
                    }

                    case StepKind.GazeStance:
                    {
                        // The catalog's gaze-stance entry (batch 16 step 13), as the AI's turn-start choice runs it.
                        ActionContext stanceCtx = ActionContext.For(ActionIds.GazeStance, a, global::ActorSource.AI);
                        stanceCtx.Variant = s.Variant;
                        var stanceOutcome = new ActionOutcome();
                        yield return gm.RunAIAction(stanceCtx, stanceOutcome);
                        ok = stanceOutcome.Performed;
                        if (!stanceOutcome.Performed) note = stanceOutcome.Refusal.Reason;
                        break;
                    }

                    case StepKind.Grope:
                    case StepKind.LookAgain:
                    {
                        // The catalog's grope and look-again entries (batch 17 step 9), as the AI's search runs them.
                        ActionContext searchCtx = ActionContext.For(s.Kind == StepKind.Grope ? ActionIds.Grope : ActionIds.LookAgain, a, global::ActorSource.AI);
                        searchCtx.Variant = s.Variant;
                        if (s.Kind == StepKind.Grope)
                            searchCtx.CoreRequest = new GropeRequest(AttackSquare.Free(s.Cell), AttackSquare.Free(s.EndCell));
                        var searchOutcome = new ActionOutcome();
                        yield return gm.RunAIAction(searchCtx, searchOutcome);
                        ok = searchOutcome.Performed;
                        if (!searchOutcome.Performed) note = searchOutcome.Refusal.Reason;
                        break;
                    }

                    case StepKind.Delay:
                    {
                        // The catalog's delay entry (combat basics step 15, PHB p.160): the actor waits to act after the named
                        // actor (null: its own next count); the steps after this one run on the delayed turn.
                        CharacterController actAfter = s.Target != null ? target : a;
                        if (actAfter == null) { ok = false; note = "no actor " + s.Target; break; }
                        var delay = new ActionOutcome();
                        yield return gm.RunAIAction(ActionContext.For(ActionIds.Delay, a, global::ActorSource.AI, actAfter), delay);
                        ok = delay.Performed;
                        if (!delay.Performed) note = delay.Refusal.Reason;
                        else delayedNow = true;
                        break;
                    }

                    case StepKind.StartFullRound:
                    {
                        // The catalog's start entry (combat basics step 22, PHB p.142): the variant names the action; a cast
                        // names its spell (cast from the slot the shared rule picks).
                        ActionContext startCtx = ActionContext.For(ActionIds.StartFullRound, a, global::ActorSource.AI, target);
                        startCtx.Variant = s.Variant;
                        startCtx.Spell = s.SpellId != null ? SpellDatabase.GetSpell(s.SpellId) : null;
                        var startOutcome = new ActionOutcome();
                        yield return gm.RunAIAction(startCtx, startOutcome);
                        ok = startOutcome.Performed;
                        if (!startOutcome.Performed) note = startOutcome.Refusal.Reason;
                        break;
                    }

                    case StepKind.MoveAttackMove:
                    {
                        // The catalog's spring-attack or shot-on-the-run entry (combat basics step 18, PHB p.100): the split
                        // move's plan, its legs and its attack, all in GameManager.ActionCore_MoveAttackMove.
                        if (target == null) { ok = false; note = "no actor " + s.Target; break; }
                        var split = new global::MoveAttackMoveRequest
                        {
                            Mover = a,
                            Kind = s.MoveAttackKind,
                            Target = target,
                            AttackSquare = s.Cell,
                            AttackElevationFeet = s.ElevationFeet,
                            EndSquare = s.EndCell,
                            EndElevationFeet = s.EndElevationFeet,
                            Source = global::ActorSource.AI,
                            SecondsPerStep = gm.GetPlayerMoveSecondsPerStepForAI(),
                        };
                        ActionContext splitCtx = ActionContext.For(global::MoveAttackMoveRules.ActionIdOf(s.MoveAttackKind), a, global::ActorSource.AI, target);
                        splitCtx.Cell = s.EndCell;
                        splitCtx.CoreRequest = split;
                        var splitOutcome = new ActionOutcome();
                        yield return gm.RunAIAction(splitCtx, splitOutcome);
                        ok = splitOutcome.Performed;
                        if (!splitOutcome.Performed) note = splitOutcome.Refusal.Reason;
                        else if (!string.IsNullOrEmpty(split.StopReason)) note = split.StopReason;
                        break;
                    }

                    case StepKind.Ready:
                    {
                        // The catalog's ready entry (combat basics step 16, PHB p.160): the readied action waits for its trigger.
                        var readied = new global::ReadiedAction
                        {
                            Trigger = s.ReadyTrigger,
                            Kind = s.ReadyKind,
                            Watched = s.Target != null ? target : null,
                            Spell = s.SpellId != null ? SpellDatabase.GetSpell(s.SpellId) : null
                        };
                        ActionContext readyCtx = ActionContext.For(ActionIds.Ready, a, global::ActorSource.AI);
                        readyCtx.CoreRequest = readied;
                        var readyOutcome = new ActionOutcome();
                        yield return gm.RunAIAction(readyCtx, readyOutcome);
                        ok = readyOutcome.Performed;
                        if (!readyOutcome.Performed) note = readyOutcome.Refusal.Reason;
                        break;
                    }

                    case StepKind.WhirlwindAttack:
                    case StepKind.Manyshot:
                    case StepKind.StunningFist:
                    {
                        // The catalog's whirlwind-attack, manyshot and stunning-fist entries (combat basics step 19), as the AI runs them.
                        string featId = s.Kind == StepKind.WhirlwindAttack ? ActionIds.WhirlwindAttack
                            : s.Kind == StepKind.Manyshot ? ActionIds.Manyshot : ActionIds.StunningFist;
                        if (s.Kind == StepKind.Manyshot && target == null) { ok = false; note = "no actor " + s.Target; break; }
                        ActionContext featCtx = ActionContext.For(featId, a, global::ActorSource.AI, s.Kind == StepKind.Manyshot ? target : null);
                        featCtx.Variant = s.Variant;
                        var featOutcome = new ActionOutcome();
                        yield return gm.RunAIAction(featCtx, featOutcome);
                        ok = featOutcome.Performed;
                        if (!featOutcome.Performed) note = featOutcome.Refusal.Reason;
                        break;
                    }

                    case StepKind.TotalDefense:
                    {
                        var totalDefense = new ActionOutcome();
                        yield return gm.RunAIAction(ActionContext.For(ActionIds.TotalDefense, a, global::ActorSource.AI), totalDefense);
                        ok = totalDefense.Performed;
                        if (!totalDefense.Performed) note = totalDefense.Refusal.Reason;
                        break;
                    }

                    case StepKind.GrappleAction:
                    {
                        // The AI grapple turn's own executor with the action given (batch 12 step 19): an escape through the
                        // grappler's opposition choice (D10) and the escape square, a grapple move (CMB-103), or a pin or its
                        // renewal (PHB p.156; batch 16 step 14).
                        GrappleActionType action = s.GrappleKind == "Escape" ? GrappleActionType.OpposedGrappleEscape
                            : s.GrappleKind == "EscapeArtist" ? GrappleActionType.EscapeArtist
                            : s.GrappleKind == "Pin" ? GrappleActionType.PinOpponent
                            : s.GrappleKind == "Attack" ? GrappleActionType.AttackUnarmed
                            : s.GrappleKind == "LightWeapon" ? GrappleActionType.AttackWithLightWeapon
                            : GrappleActionType.MoveHalfSpeed;
                        if (!a.IsGrappling()) { ok = false; note = "not grappling"; break; }
                        if (s.GrappleKind == "Retrieve")
                        {
                            // The AI's Retrieve a Spell Component (combat basics step 21, CMB-033): the shared executor.
                            ok = gm.TryRetrieveGrappleSpellComponentForAI(a);
                            if (ok != true) note = "no component retrieved";
                            break;
                        }
                        yield return gm.StartCoroutine(gm.RunGrappleActionForAI(a, action));
                        break;
                    }

                    case StepKind.Maneuver:
                        if (target == null) { ok = false; note = "no target"; break; }
                        // The game logs its refusal reason below Warning, which fast mode filters: note the preconditions.
                        string preM = Preconditions(a, s.ManeuverType);
                        ok = gm.TryNPCSpecialAttackByTypeForAI(a, target, s.ManeuverType);
                        if (ok == false) note = "executor returned false (" + preM + ")";
                        yield return null;
                        // A failed trip against a controllable defender opens its counter-trip prompt (CMB-079); the
                        // runner answers it, and the step settles after the answer, as the NPC coroutines wait for it.
                        for (int w = 0; w < UiSettleFrames && gm.IsAwaitingCounterTripChoice; w++)
                            yield return null;
                        break;

                    case StepKind.Cast when s.SpellLike:
                    {
                        // A spell-like use (batch 16 step 15): the ability's AI candidate, passed as built (a Clone would
                        // drop its source tag and the cast would look for a slot).
                        SpellData candidate = SpellLikeAbilityRules.AiCandidate(a, s.SpellId);
                        if (candidate == null || target == null) { ok = false; note = candidate == null ? "unknown spell" : "no target"; break; }
                        string preL = Preconditions(a, null);
                        ok = gm.WithReadiedCastDeferral(() => gm.TryNPCPerformSpellCastForAI(a, target, candidate, null));
                        if (ok == false) note = "spell-like executor returned false (" + preL + ")";
                        yield return null;
                        while (gm.ReadiedCastDeferred) yield return null; // a cast waiting for a player's readied-action answer (combat basics step 17)
                        break;
                    }

                    case StepKind.Cast:
                    {
                        SpellData template = SpellDatabase.GetSpell(s.SpellId);
                        if (template != null && SummoningService.IsSummonMonsterSpell(template))
                        {
                            // A summon (batch 11 step 27, SPL-091) goes through the NPC summon cast, as the AI casts it: the AI
                            // decider picks the creature and, unless the step names a square (CastAt), its square.
                            string preS = Preconditions(a, null);
                            ok = gm.WithReadiedCastDeferral(() => gm.TryNPCPerformSummonSpellCastForAI(a, template.Clone(), s.Metamagic, s.HasCell ? s.Cell : (Vector2Int?)null));
                            if (ok == false) note = "summon executor returned false (" + preS + ")";
                            yield return null;
                            while (gm.ReadiedCastDeferred) yield return null; // a cast waiting for a player's readied-action answer (combat basics step 17)
                            break;
                        }
                        if (template == null || target == null) { ok = false; note = template == null ? "unknown spell" : "no target"; break; }
                        string preC = Preconditions(a, null);
                        // The step's metamagic goes with the cast (batch 11 step 21): the NPC path applies it as the PC menu
                        // does and spends the slot or spell per day the metamagic spell takes.
                        if (AreaAimSearch.IsAreaCastForAI(template))
                        {
                            // An area spell (Prayer's burst; batch 11 step 25 review) goes through the NPC area cast, as
                            // the AI casts it: the best of the aim search's aims whose area takes in the step's target.
                            SpellData areaSpell = template.Clone();
                            AreaPlacement aim = ScriptedAreaAim(gm, a, areaSpell, target, s.Metamagic);
                            if (aim == null) { ok = false; note = "no aim of " + s.SpellId + " takes in " + s.Target; break; }
                            ok = gm.WithReadiedCastDeferral(() => gm.TryNPCPerformAreaSpellCastForAI(a, areaSpell, aim, s.Metamagic));
                            if (ok == false) note = "area executor returned false (" + preC + ")";
                            yield return null;
                            while (gm.ReadiedCastDeferred) yield return null; // a cast waiting for a player's readied-action answer (combat basics step 17)
                            break;
                        }
                        ok = gm.WithReadiedCastDeferral(() => gm.TryNPCPerformSpellCastForAI(a, target, template.Clone(), s.Metamagic));
                        if (ok == false) note = "executor returned false (" + preC + ")";
                        yield return null;
                        while (gm.ReadiedCastDeferred) yield return null; // a cast waiting for a player's readied-action answer (combat basics step 17)
                        break;
                    }

                    case StepKind.Charge:
                        if (target == null || !gm.CanChargeTargetForAI(a, target, s.BullRush)) { ok = false; note = "charge not legal"; break; }
                        yield return gm.NPCExecuteChargeForAI(a, target, s.BullRush);
                        break;

                    case StepKind.Overrun:
                    {
                        // The one overrun (batch 12 step 20): the AI's plan against the target, or the path to the step's square.
                        List<Vector2Int> overrunPath;
                        string overrunWhy = null;
                        bool planned = s.HasCell
                            ? gm.TryBuildOverrunPathForAI(a, s.Cell, out overrunPath, out overrunWhy)
                            : gm.TryPlanOverrunPathForAI(a, target, out overrunPath);
                        if (!planned) { ok = false; note = "no overrun path (" + (overrunWhy ?? "the AI plan found none") + ")"; break; }
                        var overrun = new OverrunMoveOutcome();
                        yield return gm.StartCoroutine(gm.NPCExecuteOverrunForAI(a, overrunPath, overrun));
                        note = "overrun: " + overrun.Describe();
                        break;
                    }

                    default:
                        ok = false;
                        note = s.Kind + " has no AI-path executor";
                        break;
                }
                }
                finally
                {
                    probeScope.Dispose();
                }

                bool changed = Fingerprint(job, a) != before;
                string status = ok.HasValue ? (ok.Value ? "done" : "refused") : (changed ? "done" : "refused");
                if (ok == true && !changed && note == null)
                    note = "reported success without a state change";
                // An executor that threw: SafeEnumerate recorded it in HookErrors (the job fails on it) and the script goes on.
                if (ScenarioHooks.HookErrors.Count > hookErrorsBefore)
                {
                    status = "error";
                    note = (note != null ? note + "; " : "") + ScenarioHooks.HookErrors[ScenarioHooks.HookErrors.Count - 1];
                }
                EmitStep(job, a, path, i, s, status, note);
                if (delayedNow)
                {
                    job.SetDelayedSteps(a, steps.GetRange(i + 1, steps.Count - i - 1));
                    yield break;
                }
            }
        }

        /// <summary>
        /// The catalog entries whose AI executors bypass the grapple rules (AIService.RunGrappleTurnForAI owns a grappling
        /// creature's movement and attacks): an <see cref="Step.Action"/> step with one of them is refused for a grappler,
        /// as the matching typed steps are.
        /// </summary>
        private static bool BypassesGrappleRules(string actionId)
            => actionId == ActionIds.Move || actionId == ActionIds.Withdraw || actionId == ActionIds.Run || actionId == ActionIds.MinimumMove || actionId == ActionIds.FiveFootStep
               || actionId == ActionIds.Attack || actionId == ActionIds.FullAttack || actionId == ActionIds.FlurryOfBlows
               || actionId == ActionIds.Smite || actionId == ActionIds.Charge || actionId == ActionIds.BullRushCharge
               || actionId == ActionIds.Overrun;

        /// <summary>
        /// The catalog context of an <see cref="Step.Action"/> step (batch 13 step 6): the entry, the actor, the side whose
        /// choices these are (<paramref name="source"/>), the target, the square, the item (the first of the actor's wielded
        /// items, main hand then off hand, or carried items with the step's ItemDatabase id) and the variant.
        /// <paramref name="itemNote"/> says "item ID not carried" when the step names an item the actor does not have.
        /// </summary>
        internal static ActionContext BuildActionContext(CharacterController a, Step s, CharacterController target, global::ActorSource source,
            out string itemNote, CharacterController opponent = null)
        {
            itemNote = null;
            ActionContext ctx = ActionContext.For(s.ActionId, a, source, target);
            ctx.Opponent = opponent;
            if (s.HasCell)
                ctx.Cell = s.Cell;
            ctx.Variant = s.Variant;
            if (!string.IsNullOrEmpty(s.ItemId) && a != null)
            {
                global::Inventory inv = a.InventoryComp != null ? a.InventoryComp.CharacterInventory : null;
                ItemData main = a.GetEquippedMainWeapon();
                if (main != null && main.Id == s.ItemId)
                    ctx.Item = main;
                else if (inv != null && inv.RightHandSlot != null && inv.RightHandSlot.Id == s.ItemId)
                    ctx.Item = inv.RightHandSlot;
                else if (inv != null && inv.LeftHandSlot != null && inv.LeftHandSlot.Id == s.ItemId)
                    ctx.Item = inv.LeftHandSlot;
                else if (inv != null && inv.GeneralSlots != null)
                    for (int i = 0; i < inv.GeneralSlots.Length; i++)
                        if (inv.GeneralSlots[i] != null && inv.GeneralSlots[i].Id == s.ItemId)
                        {
                            ctx.Item = inv.GeneralSlots[i];
                            ctx.InventoryIndex = i;
                            break;
                        }
                if (ctx.Item == null)
                    itemNote = "item " + s.ItemId + " not carried";
            }
            return ctx;
        }

        /// <summary>The action-economy facts an AI-path maneuver or cast depends on, for a refused step's note.</summary>
        private static string Preconditions(CharacterController a, SpecialAttackType? maneuver)
        {
            ActionEconomy act = a.Actions;
            var sb = new StringBuilder();
            sb.Append("std=").Append(act != null && act.HasStandardAction)
              .Append(", full=").Append(act != null && act.HasFullRoundAction);
            if (maneuver.HasValue)
            {
                bool next = a.CanCommitAttack(AttackStepKind.MainHand, out string why);
                sb.Append(", nextAttack=").Append(next);
                if (!next && !string.IsNullOrEmpty(why))
                    sb.Append(" (").Append(why).Append(')');
                sb.Append(", canPerform=").Append(a.CanPerformSpecialAttack(maneuver.Value));
            }
            sb.Append(", grappled=").Append(a.HasCondition(CombatConditionType.Grappled));
            return sb.ToString();
        }

        /// <summary>
        /// A Scripted cast step's aim for an area spell (batch 11 step 25 review): of the AI aim search's aims
        /// (AreaAimSearch.Search, on the clone the cast will use, its metamagic applied), the best (AreaAimSearch.IsBetter)
        /// whose area takes in <paramref name="target"/>, worthwhile or not, since the script chose the cast. Null when none does.
        /// </summary>
        private static AreaPlacement ScriptedAreaAim(GameManager gm, CharacterController caster, SpellData spell, CharacterController target, MetamagicData metamagic)
        {
            SpellData searched = gm.BuildAiAreaRequest(caster, spell, null, metamagic).Spell;
            AreaPlacement best = null;
            foreach (AreaPlacement p in AreaAimSearch.Search(searched, caster, gm.GetCombatantsForRules(), gm.Grid))
                if (AoESystem.IsCreatureInArea(p.Cells, p.Volume, target) && (best == null || AreaAimSearch.IsBetter(p, best)))
                    best = p;
            return best;
        }
    }

    /// <summary>
    /// Drives one Ui actor's turn through the PC callbacks, one step per settled frame. A step acts only on a fresh
    /// frame when the actor is the active PC, the sub-phase is ChoosingAction and no prompt is open; AnswerAoO acts
    /// only while the AoO confirmation is open (an unscripted confirmation is answered Proceed and noted; a refused
    /// answer is followed by Cancel, never Proceed). A step is settled when the action menu returns, the turn passes
    /// or combat ends; one that does not settle within <see cref="ScriptedSteps.UiSettleFrames"/> frames and
    /// <see cref="ScriptedSteps.UiSettleGameSeconds"/> game-seconds ends the job as SoftLock with a diagnosis. When
    /// the steps run out and the actor still has the turn, End Turn is pressed.
    /// </summary>
    internal sealed class UiTurnDriver
    {
        /// <summary>
        /// How the Ready and Delay lists call <paramref name="c"/> (batch 17 step 22): its name, or "Unseen creature" under fair information
        /// for one the party does not see (of several unseen ones the first is picked).
        /// </summary>
        private static string ListedName(CharacterController c) => PartyView.StripName(c) ?? c.Stats.CharacterName;

        private const string PathName = "ui";
        private readonly ScenarioJob _job;
        private readonly CharacterController _actor;
        private readonly List<Step> _steps;
        private int _index;
        private bool _awaiting;
        private Step _current;
        private int _currentIndex;
        private string _before;
        private string _awaitNote;
        /// <summary>The outcome of the running <see cref="Step.Action"/> step (Ui path), folded into its note when it ends.</summary>
        private ActionOutcome _actionOutcome;
        private int _actionFrame;
        private float _actionTime;
        private int _readySince;
        private float _readySinceTime;
        private bool _endPressed;
        private readonly bool _scripted;
        /// <summary>The actor whose square a UseItem step clicks once the target selection opens (null: none pending).</summary>
        private CharacterController _pendingClick;

        public bool Done { get; private set; }

        /// <summary>The Ui actor this driver runs the turn of.</summary>
        public CharacterController Actor => _actor;

        /// <summary>
        /// The turn is no longer the actor's (the trace's turn end, ScenarioJob.OnTurnEnded, or the next tick): the step in
        /// flight is emitted, the rest dropped unless End Turn was pressed, and the driver is done.
        /// </summary>
        public void TurnLeft(GameManager gm)
        {
            if (Done)
                return;
            bool over = gm != null && gm.CurrentPhase == GameManager.TurnPhase.CombatOver;
            // A Delay step that delayed (combat basics step 15): the steps after it wait for the delayed turn.
            if (!over && _awaiting && _current != null && _current.Kind == StepKind.Delay && gm != null && gm.IsDelaying(_actor))
            {
                _job.SetDelayedSteps(_actor, _steps.GetRange(_index, _steps.Count - _index));
                _index = _steps.Count;
                FinishCurrent("delayed");
                Done = true;
                return;
            }
            FinishCurrent(over ? "combat ended" : "turn passed");
            if (!_endPressed)
                ScriptedSteps.DropRest(_job, _actor, PathName, _steps, _index, over ? "combat over" : "turn ended");
            Done = true;
        }

        public UiTurnDriver(ScenarioJob job, CharacterController actor, List<Step> steps)
        {
            _job = job;
            _actor = actor;
            _scripted = steps != null;
            _steps = steps ?? new List<Step>();
            _actionFrame = Time.frameCount;
            _actionTime = Time.time;
            _readySince = Time.frameCount;
            _readySinceTime = Time.time;
        }

        /// <summary>
        /// Gives up the turn without acting (the runner calls it when another Ui turn starts before this one settled,
        /// for example when the game ended the turn inside a step): the in-flight step is emitted and the rest dropped.
        /// </summary>
        public void Abandon(string why)
        {
            if (Done)
                return;
            FinishCurrent(why);
            if (!_endPressed)
                ScriptedSteps.DropRest(_job, _actor, PathName, _steps, _index, why);
            Done = true;
        }

        /// <summary>True when both the frame and the game-second budgets since (frame, time) are spent.</summary>
        private static bool Overdue(int frame, int sinceFrame, float sinceTime)
            => frame - sinceFrame > ScriptedSteps.UiSettleFrames && Time.time - sinceTime > ScriptedSteps.UiSettleGameSeconds;

        private static string Budget => ScriptedSteps.UiSettleFrames + " frames and " + ScriptedSteps.UiSettleGameSeconds.ToString("0") + " game-seconds";

        public void Tick(GameManager gm)
        {
            if (Done)
                return;
            if (_job.Decided)
            {
                Done = true;
                return;
            }

            int frame = Time.frameCount;
            bool ourTurn = gm.CurrentCharacter == _actor && gm.CurrentPhase != GameManager.TurnPhase.CombatOver;
            if (!ourTurn)
            {
                TurnLeft(gm);
                return;
            }
            if (frame <= _actionFrame)
                return;

            string prompt = gm.Harness_PendingPrompt();
            if (prompt == "aoo")
            {
                if (_index < _steps.Count && _steps[_index].Kind == StepKind.AnswerAoO)
                {
                    Step answer = _steps[_index];
                    bool ok = gm.Harness_AnswerAoO((int)answer.Answer);
                    if (!ok)
                    {
                        // Never fall through to Proceed: a scenario that asked for another answer must not run the provoking path.
                        bool cancelled = gm.Harness_AnswerAoO((int)AoOAnswer.Cancel);
                        ScriptedSteps.EmitStep(_job, _actor, PathName, _index, answer, "refused",
                            "that answer is not offered; " + (cancelled ? "answered Cancel" : "Cancel failed too"));
                    }
                    else
                    {
                        ScriptedSteps.EmitStep(_job, _actor, PathName, _index, answer, "done", null);
                    }
                    _index++;
                }
                else
                {
                    gm.Harness_AnswerAoO((int)AoOAnswer.Proceed);
                    const string auto = "AoO confirmation answered Proceed (no AnswerAoO step)";
                    if (_awaiting)
                        _awaitNote = _awaitNote == null ? auto : _awaitNote + "; " + auto;
                    else
                        ScriptedSteps.EmitStep(_job, _actor, PathName, _index, Step.AnswerAoO(AoOAnswer.Proceed), "done", "auto: " + auto);
                }
                _actionFrame = frame;
                _actionTime = Time.time;
                return;
            }

            // Prompts a Full Attack or a pounce opens while the step is in flight: the optional 5-foot steps are skipped,
            // and Haste's natural-attack chooser (CMB-124) is answered from the step.
            if (_awaiting && prompt == "full-attack-5ft")
            {
                SkipFullAttackFiveFootStep(gm);
                _actionFrame = frame;
                _actionTime = Time.time;
                return;
            }
            if (_awaiting && prompt == "submenu" && gm.CombatUI != null
                && gm.CombatUI.Harness_OpenSpecialStyleMenuName() == GameManager.HasteNaturalAttackMenuName)
            {
                AnswerHasteNaturalAttackChooser(gm);
                _actionFrame = frame;
                _actionTime = Time.time;
                return;
            }
            // The Improved Grab menu a hit opens (MM p.310; CMB-148): answered from the next AnswerImprovedGrab step, else Skip.
            if (prompt == "submenu" && gm.CombatUI != null && gm.CombatUI.Harness_OpenSpecialStyleMenuName() == "ImprovedGrabMenu")
            {
                AnswerImprovedGrabMenu(gm);
                _actionFrame = frame;
                _actionTime = Time.time;
                return;
            }
            // The Cleave target menu a drop opens with several foes in reach (PHB p.92; D7): answered from the next
            // AnswerCleave step, else "No Cleave attack".
            if (prompt == "submenu" && gm.CombatUI != null && gm.CombatUI.Harness_OpenSpecialStyleMenuName() == GameManager.CleaveTargetMenuName)
            {
                AnswerCleaveMenu(gm);
                _actionFrame = frame;
                _actionTime = Time.time;
                return;
            }

            // The full attack asks for another target (batch 17 step 8b): answered from the next AnswerRetarget step, else cancelled.
            if (_awaiting && prompt == "ranged-retarget")
            {
                AnswerRetargetPrompt(gm);
                _actionFrame = frame;
                _actionTime = Time.time;
                return;
            }

            // A UseItem step's target selection opens only after the item use (and any AoO it provoked) resolved.
            if (_awaiting && _pendingClick != null && prompt == null && ClickPendingTarget(gm))
            {
                _actionFrame = frame;
                _actionTime = Time.time;
                return;
            }

            bool ready = gm.IsPlayerTurn && gm.ActivePC == _actor && gm.CurrentSubPhase == GameManager.PlayerSubPhase.ChoosingAction && prompt == null
                && !gm.PresentationBlocksInput; // the playback has caught up, as a player would wait for it (grouped AI turns step 9)
            // Playback time is not settle time: while the presentation blocks input the settle clocks restart, so a long
            // timed group never ends as a false SoftLock (a group that never drains ends at the wall cap, which names it).
            if (gm.PresentationBlocksInput)
            {
                _readySince = frame;
                _readySinceTime = Time.time;
                _actionFrame = frame;
                _actionTime = Time.time;
            }
            if (_awaiting)
            {
                if (ready)
                {
                    FinishCurrent(null);
                    _readySince = frame;
                    _readySinceTime = Time.time;
                }
                else if (Overdue(frame, _actionFrame, _actionTime))
                {
                    SoftLock(gm, "Ui step " + _current.Describe() + " did not settle within " + Budget + " (prompt " + (prompt ?? "none") + ", subPhase " + gm.CurrentSubPhase + ")");
                }
                return;
            }

            if (!ready || _endPressed)
            {
                bool actionLater = _actionFrame >= _readySince;
                if (Overdue(frame, actionLater ? _actionFrame : _readySince, actionLater ? _actionTime : _readySinceTime))
                    SoftLock(gm, (_endPressed ? "End Turn did not pass the turn" : "the action menu did not return") + " within " + Budget + " (prompt " + (prompt ?? "none") + ", subPhase " + gm.CurrentSubPhase + ")");
                return;
            }

            while (_index < _steps.Count && (_steps[_index].Kind == StepKind.AnswerAoO || _steps[_index].Kind == StepKind.AnswerImprovedGrab
                       || _steps[_index].Kind == StepKind.AnswerCleave || _steps[_index].Kind == StepKind.AnswerRetarget))
            {
                ScriptedSteps.EmitStep(_job, _actor, PathName, _index, _steps[_index], "skipped",
                    _steps[_index].Kind == StepKind.AnswerAoO ? "no AoO confirmation open"
                    : _steps[_index].Kind == StepKind.AnswerRetarget ? "no new target was asked for"
                    : _steps[_index].Kind == StepKind.AnswerCleave ? "no Cleave menu open" : "no Improved Grab menu open");
                _index++;
            }

            if (_index >= _steps.Count)
            {
                ScriptedSteps.EmitStep(_job, _actor, PathName, _index, null, "done", _scripted ? "steps done" : "no Ui steps");
                _endPressed = true;
                _actionFrame = frame;
                _actionTime = Time.time;
                gm.OnEndTurnButtonPressed();
                return;
            }

            Step step = _steps[_index];
            int stepIndex = _index;
            _index++;
            Execute(gm, step, stepIndex, frame);
        }

        private void FinishCurrent(string why)
        {
            if (!_awaiting)
                return;
            _awaiting = false;
            bool changed = ScriptedSteps.Fingerprint(_job, _actor) != _before;
            if (_pendingClick != null)
            {
                _awaitNote = (_awaitNote == null ? "" : _awaitNote + "; ") + "the target selection never opened";
                _pendingClick = null;
            }
            if (_actionOutcome != null)
            {
                if (!_actionOutcome.Performed)
                {
                    string refused = _actionOutcome.Cancelled ? "cancelled" : _actionOutcome.Refusal.Reason;
                    if (!string.IsNullOrEmpty(refused))
                        _awaitNote = (_awaitNote == null ? "" : _awaitNote + "; ") + refused;
                }
                _actionOutcome = null;
            }
            string note = _awaitNote;
            if (why != null)
                note = note == null ? why : note + "; " + why;
            ScriptedSteps.EmitStep(_job, _actor, PathName, _currentIndex, _current, changed ? "done" : "refused", note);
            _awaitNote = null;
        }

        private void SoftLock(GameManager gm, string reason)
        {
            string diag = _job.Checks != null ? _job.Checks.Diagnose() : gm.Harness_DumpState();
            // The presentation's state goes in the unhashed diag (grouped AI turns step 9): a stuck playback is named there.
            if (diag == null || !diag.Contains("presentation holding="))
                diag = (diag != null ? diag + " " : "") + GameManager.Harness_PresentationState();
            _job.Decide(Outcome.SoftLock, reason, haltNow: false, diag: diag);
            Done = true;
        }

        private void Execute(GameManager gm, Step s, int index, int frame)
        {
            _actionFrame = frame;
            _actionTime = Time.time;
            CharacterController target = s.Target != null ? _job.Ctx.Get(s.Target) : null;

            switch (s.Kind)
            {
                case StepKind.Pass:
                    ScriptedSteps.EmitStep(_job, _actor, PathName, index, s, "done", null);
                    return;
                case StepKind.Assert:
                {
                    bool ok;
                    string error = null;
                    try { ok = s.Check(_job.Ctx); }
                    catch (Exception ex) { ok = false; error = ex.GetType().Name + ": " + ex.Message; }
                    ScriptedSteps.EmitAssert(_job, _actor, s, ok, error);
                    ScriptedSteps.EmitStep(_job, _actor, PathName, index, s, "done", ok ? "assert ok" : "assert failed");
                    return;
                }
                case StepKind.Wait:
                    _actionFrame = frame + s.Frames;
                    _actionTime = Time.time;
                    ScriptedSteps.EmitStep(_job, _actor, PathName, index, s, "done", null);
                    return;
                case StepKind.EndTurn:
                    ScriptedSteps.EmitStep(_job, _actor, PathName, index, s, "done", null);
                    ScriptedSteps.DropRest(_job, _actor, PathName, _steps, index + 1, "turn ended by EndTurn");
                    _index = _steps.Count;
                    _endPressed = true;
                    gm.OnEndTurnButtonPressed();
                    return;
            }

            _current = s;
            _currentIndex = index;
            _before = ScriptedSteps.Fingerprint(_job, _actor);
            _awaiting = true;
            _awaitNote = null;

            switch (s.Kind)
            {
                case StepKind.Move:
                    gm.OnMoveButtonPressed();
                    if (s.ElevationFeet.HasValue && gm.CurrentSubPhase == GameManager.PlayerSubPhase.Moving)
                    {
                        // The PC's Up or Down control (DC9), one 5-ft step per press, until the height or a limit.
                        for (int press = 0; press < 64 && gm.UiMoveElevationFeet(_actor) != s.ElevationFeet.Value; press++)
                        {
                            int dir = s.ElevationFeet.Value > gm.UiMoveElevationFeet(_actor) ? VerticalGeometry.FeetPerSquare : -VerticalGeometry.FeetPerSquare;
                            if (!gm.AdjustUiMoveElevation(dir))
                                break;
                        }
                    }
                    ClickIf(gm, GameManager.PlayerSubPhase.Moving, s.Cell);
                    break;
                case StepKind.Withdraw:
                    gm.OnWithdrawButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.Moving, s.Cell);
                    break;
                case StepKind.Run:
                    gm.OnRunButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.Moving, s.Cell);
                    break;
                case StepKind.MinimumMove:
                    gm.OnMinimumMoveButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.Moving, s.Cell);
                    break;
                case StepKind.MoveAttackMove:
                {
                    // The Spring Attack or Shot on the Run button, then the attack square, the target and the end square
                    // (combat basics step 18), each a click in the move mode.
                    if (target == null) { _awaitNote = "no actor " + s.Target; break; }
                    gm.OnMoveAttackMoveButtonPressed(s.MoveAttackKind);
                    if (gm.CurrentSubPhase != GameManager.PlayerSubPhase.Moving) { _awaitNote = "the button did not open the move mode"; break; }
                    SquareCell attackCell = gm.Grid != null ? gm.Grid.GetCell(s.Cell) : null;
                    SquareCell targetCell = gm.Grid != null ? gm.Grid.GetCell(AimedSquare(target)) : null;
                    if (attackCell == null || targetCell == null) { _awaitNote = "no square"; gm.Harness_CancelToActionChoices(); break; }
                    ClickAt(gm, attackCell);
                    ClickAt(gm, targetCell);
                    ClickIf(gm, GameManager.PlayerSubPhase.Moving, s.EndCell);
                    break;
                }
                case StepKind.Tumble:
                    // The Tumble button opens the move mode at half speed; the T key's cycle reaches full speed at -10 (D5).
                    gm.OnTumbleButtonPressed();
                    if (s.TumbleMode == TumbleMode.Accelerated && gm.CurrentSubPhase == GameManager.PlayerSubPhase.Moving)
                        gm.CycleUiTumbleMode();
                    if (s.ElevationFeet.HasValue && gm.CurrentSubPhase == GameManager.PlayerSubPhase.Moving)
                    {
                        for (int press = 0; press < 64 && gm.UiMoveElevationFeet(_actor) != s.ElevationFeet.Value; press++)
                        {
                            int dir = s.ElevationFeet.Value > gm.UiMoveElevationFeet(_actor) ? VerticalGeometry.FeetPerSquare : -VerticalGeometry.FeetPerSquare;
                            if (!gm.AdjustUiMoveElevation(dir))
                                break;
                        }
                    }
                    ClickIf(gm, GameManager.PlayerSubPhase.Moving, s.Cell);
                    break;
                case StepKind.FiveFootStep:
                    gm.OnFiveFootStepButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.TakingFiveFootStep, s.Cell);
                    break;
                case StepKind.Crawl:
                    gm.OnCrawlButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.Crawling, s.Cell);
                    break;
                case StepKind.StandUp:
                    gm.OnStandUpButtonPressed();
                    break;
                case StepKind.DropProne:
                    gm.OnDropProneButtonPressed();
                    break;
                case StepKind.Reload:
                    gm.OnReloadButtonPressed();
                    break;
                case StepKind.Attack:
                case StepKind.AttackAgain:
                    if (target == null && !s.HasCell) { _awaitNote = "no target"; break; }
                    gm.OnAttackButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.SelectingAttackTarget, AttackClick(s, target));
                    break;
                case StepKind.FullAttack:
                    if (target == null && !s.HasCell) { _awaitNote = "no target"; break; }
                    gm.OnFullAttackButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.SelectingAttackTarget, AttackClick(s, target));
                    break;
                case StepKind.FightDefensively:
                    if (target == null) { _awaitNote = "no target"; break; }
                    gm.OnAttackDefensivelyButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.SelectingAttackTarget, AttackClick(s, target));
                    break;
                case StepKind.DualWield:
                    if (target == null) { _awaitNote = "no target"; break; }
                    gm.OnDualWieldButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.SelectingAttackTarget, AttackClick(s, target));
                    break;
                case StepKind.Flurry:
                    if (target == null) { _awaitNote = "no target"; break; }
                    gm.OnFlurryOfBlowsButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.SelectingAttackTarget, AttackClick(s, target));
                    break;
                case StepKind.Smite:
                    if (target == null) { _awaitNote = "no target"; break; }
                    gm.OnSmiteButtonPressed();
                    if (_actor.Stats.DeclaredSmite == SmiteSource.None) { _awaitNote = "the Smite button declared nothing"; break; }
                    gm.OnAttackButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.SelectingAttackTarget, AttackClick(s, target));
                    break;
                case StepKind.LayOnHands:
                    if (target == null) { _awaitNote = "no target"; break; }
                    gm.OnLayOnHandsButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.SelectingAttackTarget, target.GridPosition);
                    break;
                case StepKind.WildShape:
                    if (WildShapeRules.IsWildShaped(_actor.Stats)) { _awaitNote = "already in animal form"; break; }
                    gm.OnWildShapeButtonPressed();
                    if (!gm.Harness_ChooseWildShapeForm(s.FormId))
                    {
                        _awaitNote = "the Wild Shape list did not offer " + s.FormId;
                        gm.CombatUI?.HidePickUpItemSelection();
                    }
                    break;
                case StepKind.RevertWildShape:
                    if (!WildShapeRules.IsWildShaped(_actor.Stats)) { _awaitNote = "not in animal form"; break; }
                    gm.OnWildShapeButtonPressed();
                    break;
                case StepKind.BardicMusic:
                {
                    gm.OnBardicMusicButtonPressed();
                    string song = BardicAbilityInfo.GetDisplayName(s.Ability) + " (";
                    if (!gm.Harness_ChooseSelectionOption(song)) { _awaitNote = "the Bardic Music list did not offer " + song; gm.CombatUI?.HidePickUpItemSelection(); break; }
                    bool picked = true;
                    if (s.Targets != null)
                    {
                        foreach (string key in s.Targets)
                        {
                            CharacterController t = _job.Ctx.Get(key);
                            if (t == null || !gm.Harness_ChooseSelectionOption(t.Stats.CharacterName + " ("))
                            {
                                _awaitNote = "the list did not offer " + key;
                                picked = false;
                                break;
                            }
                        }
                    }
                    if (picked && s.Ability == BardicAbility.InspireCompetence && !gm.Harness_ChooseSelectionOption(s.Skill + " ("))
                    {
                        _awaitNote = "the skill list did not offer " + s.Skill;
                        picked = false;
                    }
                    if (picked && s.Ability == BardicAbility.Fascinate)
                        gm.Harness_ChooseSelectionOption("Begin Fascinate");
                    if (!picked)
                        gm.CombatUI?.HidePickUpItemSelection();
                    break;
                }
                case StepKind.BardicConcentrate:
                    gm.OnBardicMusicButtonPressed();
                    if (!gm.Harness_ChooseSelectionOption("Concentrate on")) { _awaitNote = "no Concentrate option"; gm.CombatUI?.HidePickUpItemSelection(); }
                    break;
                case StepKind.BardicSuggestion:
                    if (target == null) { _awaitNote = "no target"; break; }
                    gm.OnBardicMusicButtonPressed();
                    if (!gm.Harness_ChooseSelectionOption("Suggestion: " + target.Stats.CharacterName)) { _awaitNote = "no Suggestion option for " + s.Target; gm.CombatUI?.HidePickUpItemSelection(); }
                    break;
                case StepKind.MaintainConcentration:
                    if (!ConcentrationRules.CanMaintain(_actor, out string maintainRefusal)) { _awaitNote = maintainRefusal; break; }
                    gm.OnMaintainConcentrationButtonPressed();
                    break;
                case StepKind.TotalDefense:
                    gm.OnTotalDefenseButtonPressed();
                    break;
                case StepKind.WhirlwindAttack:
                    gm.OnWhirlwindAttackButtonPressed();
                    break;
                case StepKind.StunningFist:
                    gm.OnStunningFistButtonPressed();
                    break;
                case StepKind.Manyshot:
                {
                    // The Manyshot button, the target by its name, then the arrows ("<n> arrows") when more than two are possible
                    // (combat basics step 19).
                    if (target == null) { _awaitNote = "no target"; break; }
                    gm.OnManyshotButtonPressed();
                    if (!gm.Harness_ChooseSelectionOption(target.Stats.CharacterName + " ("))
                    {
                        _awaitNote = "the Manyshot list did not offer " + target.Stats.CharacterName;
                        gm.CombatUI?.HidePickUpItemSelection();
                        break;
                    }
                    if (global::ManyshotRules.ArrowsToFire(_actor, 0) > 2)
                    {
                        string arrowsOption = (int.TryParse(s.Variant, out int wantArrows) ? wantArrows : global::ManyshotRules.ArrowsToFire(_actor, 0)) + " arrows";
                        if (!gm.Harness_ChooseSelectionOption(arrowsOption)) { _awaitNote = "the arrows list did not offer " + arrowsOption; gm.CombatUI?.HidePickUpItemSelection(); }
                    }
                    break;
                }
                case StepKind.Rage:
                    gm.OnRageButtonPressed();
                    break;
                case StepKind.Ready:
                {
                    // The Ready button, then the action, the trigger and the creature watched (combat basics step 17, D1),
                    // each picked by its label as a player would.
                    if (s.Target != null && target == null) { _awaitNote = "no actor " + s.Target; break; }
                    string kindOption = s.ReadyKind == global::ReadiedActionKind.Attack ? GameManager.ReadyAttackLabel
                        : s.ReadyKind == global::ReadiedActionKind.Counterspell ? GameManager.ReadyCounterspellLabel
                        : GameManager.ReadyCastLabelPrefix + (SpellDatabase.GetSpell(s.SpellId) != null ? SpellDatabase.GetSpell(s.SpellId).Name : s.SpellId);
                    gm.OnReadyButtonPressed();
                    if (!gm.Harness_ChooseSelectionOption(kindOption)) { _awaitNote = "the Ready list did not offer " + kindOption; gm.CombatUI?.HidePickUpItemSelection(); break; }
                    if (s.ReadyKind != global::ReadiedActionKind.Counterspell)
                    {
                        string triggerOption = s.ReadyTrigger == global::ReadyTrigger.EnemyEntersThreatenedSquare ? GameManager.ReadyT1Label
                            : s.ReadyTrigger == global::ReadyTrigger.CreatureCasts ? GameManager.ReadyT2Label
                            : s.ReadyTrigger == global::ReadyTrigger.CreatureAttacks ? GameManager.ReadyT3Label
                            : GameManager.ReadyT4Label;
                        if (!gm.Harness_ChooseSelectionOption(triggerOption)) { _awaitNote = "the trigger list did not offer " + triggerOption; gm.CombatUI?.HidePickUpItemSelection(); break; }
                        if (s.ReadyTrigger == global::ReadyTrigger.EnemyEntersThreatenedSquare)
                            break;
                    }
                    string watchOption = target != null ? ListedName(target) : GameManager.ReadyAnyEnemyLabel;
                    if (!gm.Harness_ChooseSelectionOption(watchOption)) { _awaitNote = "the creature list did not offer " + watchOption; gm.CombatUI?.HidePickUpItemSelection(); }
                    break;
                }
                case StepKind.Delay:
                {
                    // The Delay button, then the creature's option ("Act after <name> (") or "Until my next turn" (combat
                    // basics step 15, D2). The turn then passes; TurnLeft keeps the rest of the steps for the delayed turn.
                    if (s.Target != null && target == null) { _awaitNote = "no actor " + s.Target; break; }
                    string delayOption = target != null ? "Act after " + ListedName(target) + " (" : GameManager.DelayUntilNextTurnLabel;
                    gm.OnDelayButtonPressed();
                    if (!gm.Harness_ChooseSelectionOption(delayOption)) { _awaitNote = "the Delay list did not offer " + delayOption; gm.CombatUI?.HidePickUpItemSelection(); }
                    break;
                }
                case StepKind.StartFullRound:
                {
                    // The Start Full-Round button, then the option by its label (combat basics step 22).
                    var wanted = new global::StartedFullRoundAction
                    {
                        Kind = s.Variant == global::StartedFullRoundRules.ReloadVariant ? global::StartedFullRoundKind.Reload
                            : s.Variant == global::StartedFullRoundRules.CoupDeGraceVariant ? global::StartedFullRoundKind.CoupDeGrace
                            : global::StartedFullRoundKind.CastSpell,
                        Target = target,
                        Weapon = _actor.GetEquippedMainWeapon(),
                        Spell = s.SpellId != null ? SpellDatabase.GetSpell(s.SpellId) : null,
                    };
                    string option = GameManager.StartFullRoundLabel(wanted);
                    if (wanted.Kind == global::StartedFullRoundKind.CastSpell)
                        option = "Cast " + (wanted.Spell != null ? wanted.Spell.Name : "?");
                    gm.OnStartFullRoundButtonPressed();
                    if (!gm.Harness_ChooseSelectionOption(option)) { _awaitNote = "the Start Full-Round list did not offer " + option; gm.CombatUI?.HidePickUpItemSelection(); }
                    break;
                }
                case StepKind.GazeStance:
                {
                    // The Gaze Stance button, then the stance by its label's prefix (batch 16 step 13).
                    GazeRules.TryParseStance(s.Variant, out global::GazeStance wanted);
                    string stanceOption = GazeRules.TryParseGazeSwitch(s.Variant, out bool _) ? "Turn" : wanted == global::GazeStance.Averted ? "Avert" : wanted == global::GazeStance.Shut ? "Shut" : "Normal";
                    gm.OnGazeStanceButtonPressed();
                    if (!gm.Harness_ChooseSelectionOption(stanceOption)) { _awaitNote = "the Gaze Stance list did not offer " + stanceOption; gm.CombatUI?.HidePickUpItemSelection(); }
                    break;
                }
                case StepKind.Grope:
                    // The Grope button, then the two squares (batch 17 step 9).
                    gm.OnGropeButtonPressed();
                    if (gm.CurrentSubPhase != GameManager.PlayerSubPhase.SelectingAttackTarget) { _awaitNote = "the Grope button did not wait for a square"; break; }
                    ClickAt(gm, gm.Grid.GetCell(s.Cell));
                    ClickIf(gm, GameManager.PlayerSubPhase.SelectingAttackTarget, s.EndCell);
                    break;
                case StepKind.LookAgain:
                {
                    string way = s.Variant == NoticeRules.SpotVariant ? "Look" : s.Variant == NoticeRules.ListenVariant ? "Listen" : "Smell";
                    gm.OnLookAgainButtonPressed();
                    if (!gm.Harness_ChooseSelectionOption(way)) { _awaitNote = "the Look or Listen list did not offer " + way; gm.CombatUI?.HidePickUpItemSelection(); }
                    break;
                }
                case StepKind.MonsterAbility:
                {
                    // The Monster Abilities button, the ability, then the target (batch 13 step 18).
                    bool sonic = s.ActionId == ActionIds.SonicAttack;
                    AuraAbilityDefinition sonicMode = sonic ? AuraTriggerRules.ModeOf(_actor, s.Variant) : null;
                    bool needsTarget = !sonic || AuraTriggerRules.NeedsTarget(sonicMode);
                    if (needsTarget && target == null) { _awaitNote = "no target"; break; }
                    ActionDefinition monsterEntry = ActionCatalog.Get(s.ActionId);
                    gm.OnMonsterAbilityButtonPressed();
                    // A breather with more than one mode lists each by its label (batch 16 step 10); a sonic attack each
                    // effect by its own (batch 16 step 18: "Moan: fear (Std)", "Scare (Std)").
                    int modes = s.ActionId == ActionIds.BreathWeapon ? _actor.BreathModeCount : 1;
                    string entryLabel;
                    if (sonic)
                    {
                        List<AuraAbilityDefinition> sonicModes = AuraTriggerRules.ModesOf(AuraTriggerRules.ActionAuraOf(_actor));
                        entryLabel = GameManager.MonsterAbilityLabel(_actor, monsterEntry, Mathf.Max(0, sonicModes.IndexOf(sonicMode)), sonicModes.Count);
                    }
                    else
                    {
                        entryLabel = modes > 1
                            ? GameManager.MonsterAbilityLabel(_actor, monsterEntry, Mathf.Max(0, s.BreathMode), modes)
                            : monsterEntry.Name + " (";
                    }
                    if (!gm.Harness_ChooseSelectionOption(entryLabel))
                    {
                        _awaitNote = "the Monster Abilities list did not offer " + (modes > 1 || sonic ? entryLabel : monsterEntry.Name);
                        gm.CombatUI?.HidePickUpItemSelection();
                        break;
                    }
                    if (!needsTarget)
                        break;
                    if (!gm.Harness_ChooseSelectionOption(target.Stats.CharacterName))
                    {
                        _awaitNote = "the target list did not offer " + target.Stats.CharacterName;
                        gm.CombatUI?.HidePickUpItemSelection();
                    }
                    break;
                }
                case StepKind.TurnUndead:
                {
                    // The button's range preview, any click to invoke, then the skip question when it opens (D9).
                    gm.OnTurnUndeadButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.ConfirmingTurnUndead, _actor.GridPosition);
                    string answer = s.Variant == "include" ? GameManager.TurnUndeadIncludeOption : GameManager.TurnUndeadSkipOption;
                    if (gm.Harness_ChooseSelectionOption(answer))
                        _awaitNote = "answered '" + answer + "'";
                    break;
                }
                case StepKind.Action:
                {
                    // The PC runner: the executor, then the entry's UI follow-up (batch 13 step 6). Its outcome is read
                    // when the step's wait ends (FinishCurrent), so a refused or cancelled step says why.
                    ActionContext uiCtx = ScriptedSteps.BuildActionContext(_actor, s, target, global::ActorSource.Ui, out string uiItemNote,
                        s.Opponent != null ? _job.Ctx.Get(s.Opponent) : null);
                    if (uiItemNote != null)
                        _awaitNote = uiItemNote;
                    _actionOutcome = new ActionOutcome();
                    gm.RunPlayerAction(uiCtx, _actionOutcome);
                    break;
                }
                case StepKind.AidAnother:
                {
                    // The PC aid menu (batch 13 step 13): the kind (only when waking is offered too), the opponent, the aid, the ally.
                    CharacterController opponent = s.Opponent != null ? _job.Ctx.Get(s.Opponent) : null;
                    if (target == null || opponent == null) { _awaitNote = "no ally or opponent"; break; }
                    gm.OnAidAnotherButtonPressed();
                    gm.Harness_ChooseSelectionOption("Aid Attack/Defense");
                    string aidOption = s.Variant == AidAnotherActionExecutor.DefenseVariant ? "Aid Defense" : "Aid Offense";
                    if (!gm.Harness_ChooseSelectionOption(opponent.Stats.CharacterName)) { _awaitNote = "no opponent option " + opponent.Stats.CharacterName; gm.CombatUI?.HidePickUpItemSelection(); break; }
                    if (!gm.Harness_ChooseSelectionOption(aidOption)) { _awaitNote = "no option " + aidOption; gm.CombatUI?.HidePickUpItemSelection(); break; }
                    if (!gm.Harness_ChooseSelectionOption(target.Stats.CharacterName)) { _awaitNote = "no ally option " + target.Stats.CharacterName; gm.CombatUI?.HidePickUpItemSelection(); break; }
                    break;
                }
                case StepKind.AttackWall:
                    // The Attack button (its attack step paid before the click) or the Break Wall button, then the square.
                    if (s.Variant == AttackWallActionExecutor.StrengthVariant)
                        gm.OnBreakWallButtonPressed();
                    else
                        gm.OnAttackButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.SelectingAttackTarget, s.Cell);
                    break;
                case StepKind.FirstAid:
                    // The First Aid button (combat basics step 12); the patient list opens only with two or more dying creatures adjacent.
                    if (target == null) { _awaitNote = "no patient"; break; }
                    if (gm.GetFirstAidPatients(_actor).Count > 1)
                    {
                        gm.OnFirstAidButtonPressed();
                        if (!gm.Harness_ChooseSelectionOption(target.Stats.CharacterName)) { _awaitNote = "no patient option " + target.Stats.CharacterName; gm.CombatUI?.HidePickUpItemSelection(); }
                    }
                    else
                        gm.OnFirstAidButtonPressed();
                    break;
                case StepKind.WakeAlly:
                    if (target == null) { _awaitNote = "no ally"; break; }
                    gm.OnAidAnotherButtonPressed();
                    gm.Harness_ChooseSelectionOption("Wake Sleeping Ally");
                    if (!gm.Harness_ChooseSelectionOption(target.Stats.CharacterName)) { _awaitNote = "no sleeping-ally option " + target.Stats.CharacterName; gm.CombatUI?.HidePickUpItemSelection(); }
                    break;
                case StepKind.BardicStop:
                    gm.OnBardicMusicButtonPressed();
                    if (!gm.Harness_ChooseSelectionOption("Stop ")) { _awaitNote = "no Stop option"; gm.CombatUI?.HidePickUpItemSelection(); }
                    break;
                case StepKind.NaturalAttack:
                {
                    if (target == null) { _awaitNote = "no target"; break; }
                    int sequenceIndex = FindNaturalAttackOption(gm, _actor, s.NaturalAttackName);
                    if (sequenceIndex < 0) { _awaitNote = "no natural-attack option named " + s.NaturalAttackName; break; }
                    gm.OnNaturalAttackButtonPressed(sequenceIndex, s.NaturalAttackName);
                    ClickIf(gm, GameManager.PlayerSubPhase.SelectingAttackTarget, AttackClick(s, target));
                    break;
                }
                case StepKind.Maneuver:
                    if (target == null) { _awaitNote = "no target"; break; }
                    if (!PressMenuButton(gm, s.ManeuverType, s.OffHand))
                        break;
                    ClickIf(gm, GameManager.PlayerSubPhase.SelectingSpecialTarget, ManeuverAimRules.GoesAtSquares(s.ManeuverType) ? AimedSquare(target) : target.GridPosition);
                    break;
                case StepKind.GrappleAction:
                    PressGrapple(gm, s.GrappleKind);
                    if (s.GrappleKind == "Attack")
                        PickGrappleNaturalAttack(gm, s.NaturalAttackName);
                    else if (s.GrappleKind == "Damage")
                        PickGrappleDamageMode(gm, s.MenuChoice);
                    else if (gm.CombatUI != null && gm.CombatUI.Harness_OpenSpecialStyleMenuName() == "GrappleHoldDamageModeMenu")
                        PickGrappleDamageMode(gm, s.MenuChoice, "GrappleHoldDamageModeMenu");
                    // A won grapple move check, or a successful escape, opens the destination selection (CMB-152).
                    if (s.HasCell && gm.CurrentSubPhase == GameManager.PlayerSubPhase.Moving)
                        ClickIf(gm, GameManager.PlayerSubPhase.Moving, s.Cell);
                    else if (s.HasCell)
                        _awaitNote = "no destination selection opened (the check failed or the move is not offered)";
                    break;
                case StepKind.Cast:
                case StepKind.Convert:
                {
                    if (target == null && !s.HasCell) { _awaitNote = "no target"; break; }
                    if (s.Kind == StepKind.Convert)
                    {
                        gm.OnCastSpellButtonPressed();
                        if (!gm.Harness_SelectSpontaneousConversion(_actor, s.ConvertLevel, s.SpellId, s.Metamagic))
                        {
                            _awaitNote = "no convertible prepared " + s.SpellId + " of level " + s.ConvertLevel;
                            break;
                        }
                    }
                    else if (s.SpellLike)
                    {
                        // The menu's "Spell-like abilities" button (batch 16 step 15).
                        gm.OnCastSpellButtonPressed();
                        gm.Harness_SelectSpellLike(s.SpellId);
                    }
                    else if (s.CastingClass != null)
                    {
                        // The entry of that class's menu block (batch 15 step 7, SPL-011).
                        SpellData spell = FindSpellForClass(_actor, s.SpellId, s.CastingClass);
                        if (spell == null) { _awaitNote = "no " + s.CastingClass + " entry for " + s.SpellId; break; }
                        gm.OnCastSpellButtonPressed();
                        gm.Harness_SelectSpellAsClass(spell, s.Metamagic, s.CastingClass);
                    }
                    else
                    {
                        SpellData spell = FindPreparedSpell(_actor, s.SpellId);
                        if (spell == null) { _awaitNote = "no unused prepared slot holds " + s.SpellId; break; }
                        gm.OnCastSpellButtonPressed();
                        gm.Harness_SelectSpell(spell, s.Metamagic);
                    }
                    // A melee touch spell first asks Cast Now or Discharge Later; the step casts now, as a player would.
                    if (gm.Harness_PendingPrompt() == "touch-spell")
                        _awaitNote = gm.Harness_AnswerTouchSpellPromptCastNow()
                            ? "touch-spell prompt answered Cast Now"
                            : "the touch-spell prompt had no Cast Now button";
                    int choice = 0;
                    if (s.Choices != null)
                        AnswerChoices(gm, s, ref choice);
                    GameManager.PlayerSubPhase sub = gm.CurrentSubPhase;
                    if (sub == GameManager.PlayerSubPhase.SelectingAttackTarget || sub == GameManager.PlayerSubPhase.SelectingAoETarget)
                        ClickIf(gm, sub, s.HasCell ? s.Cell : sub == GameManager.PlayerSubPhase.SelectingAttackTarget ? AimedSquare(target) : target.GridPosition);
                    // A self-centered burst (Bless, Prayer) opens a preview that a left click confirms; the step confirms it.
                    else if (sub == GameManager.PlayerSubPhase.ConfirmingSelfAoE && !gm.Harness_ConfirmSelfAoE())
                        _awaitNote = "the self-centered area preview could not be confirmed";
                    AnswerSharedSquare(gm, target);
                    if (s.Choices != null)
                    {
                        AnswerChoices(gm, s, ref choice);
                        if (choice < s.Choices.Length)
                            _awaitNote = (_awaitNote == null ? "" : _awaitNote + "; ") + "no selection list offered '" + s.Choices[choice] + "'";
                    }
                    break;
                }
                case StepKind.CastHeld:
                {
                    SpellData spell = FindPreparedSpell(_actor, s.SpellId);
                    if (spell == null) { _awaitNote = "no unused prepared slot holds " + s.SpellId; break; }
                    gm.OnCastSpellButtonPressed();
                    gm.Harness_SelectSpell(spell, s.Metamagic);
                    if (gm.Harness_PendingPrompt() != "touch-spell") { _awaitNote = "no touch-spell prompt opened"; break; }
                    if (!gm.Harness_AnswerTouchSpellPromptDischargeLater())
                        _awaitNote = "the touch-spell prompt had no Discharge Later button";
                    break;
                }
                case StepKind.DeliverHeld:
                    if (target == null) { _awaitNote = "no target"; break; }
                    gm.OnDischargeHeldTouchButtonPressed();
                    ClickIf(gm, GameManager.PlayerSubPhase.SelectingAttackTarget, AimedSquare(target));
                    AnswerSharedSquare(gm, target);
                    break;
                case StepKind.UseItem:
                {
                    if (target == null) { _awaitNote = "no target"; break; }
                    int packSlot = FindPackItem(_actor, s.ItemId);
                    if (packSlot < 0) { _awaitNote = "no " + s.ItemId + " in the pack"; break; }
                    if (!gm.TryUseConsumableFromInventory(_actor, packSlot, out string feedback))
                    {
                        _awaitNote = "the item use was refused: " + feedback;
                        break;
                    }
                    _pendingClick = target;
                    if (gm.Harness_PendingPrompt() == null)
                        ClickPendingTarget(gm);
                    break;
                }
                case StepKind.Overrun:
                    if (!s.HasCell) { _awaitNote = "a Ui overrun names its square"; break; }
                    if (!PressMenuButton(gm, SpecialAttackType.Overrun, false))
                        break;
                    ClickIf(gm, GameManager.PlayerSubPhase.Moving, s.Cell);
                    // A destination a normal move also reaches asks "Overrun or Normal Move"; the step overruns.
                    if (gm.Harness_PendingPrompt() == "overrun-choice")
                        _awaitNote = gm.Harness_AnswerOverrunChoice(true) ? "overrun choice answered Overrun" : "the overrun choice could not be answered";
                    break;
                case StepKind.Charge:
                    if (target == null) { _awaitNote = "no target"; break; }
                    if (s.BullRush)
                    {
                        if (!PressMenuButton(gm, SpecialAttackType.BullRushCharge, false))
                            break;
                    }
                    else
                    {
                        gm.OnChargeButtonPressed();
                    }
                    if (gm.CurrentSubPhase == GameManager.PlayerSubPhase.SelectingChargeTarget)
                        gm.OnCellClicked(gm.Grid.GetCell(target.GridPosition));
                    if (gm.CurrentSubPhase == GameManager.PlayerSubPhase.ConfirmingChargePath)
                        gm.OnCellClicked(gm.Grid.GetCell(target.GridPosition));
                    CancelIfStillSelecting(gm, GameManager.PlayerSubPhase.SelectingChargeTarget, GameManager.PlayerSubPhase.ConfirmingChargePath);
                    break;
                default:
                    _awaitNote = s.Kind + " has no Ui executor";
                    break;
            }
        }

        /// <summary>
        /// Opens the Special Attack menu and clicks the button for <paramref name="type"/> as a player would; false
        /// (with the reason noted and the menu closed) when the menu does not open or that button is hidden or disabled.
        /// </summary>
        private bool PressMenuButton(GameManager gm, SpecialAttackType type, bool offHand)
        {
            if (!gm.Harness_OpenSpecialAttackMenu(out string stale))
            {
                _awaitNote = "the Special Attack menu did not open" + (stale != null ? "; " + stale : "");
                return false;
            }
            if (stale != null)
                _awaitNote = stale;
            if (!gm.Harness_PressSpecialAttackButton(type, offHand, out string why))
            {
                _awaitNote = (_awaitNote != null ? _awaitNote + "; " : "") + why;
                gm.Harness_CancelToActionChoices();
                return false;
            }
            return true;
        }

        /// <summary>
        /// The sequence index a natural-attack button for <paramref name="attackName"/> carries, as
        /// ActionButtonPanel.BuildNaturalAttackButtonOptions builds it: the first unused attack of that name, else the
        /// first used one while it is offered again for Haste's extra attack (CMB-106); -1 when there is none.
        /// </summary>
        private static int FindNaturalAttackOption(GameManager gm, CharacterController actor, string attackName)
        {
            if (actor == null || actor.Stats == null)
                return -1;
            int count = actor.Stats.GetTotalNaturalAttackCount();
            int hasteOption = -1;
            for (int i = 0; i < count; i++)
            {
                NaturalAttackDefinition natural = actor.Stats.GetNaturalAttackAtSequenceIndex(i);
                if (natural == null || !string.Equals(natural.Name != null ? natural.Name.Trim() : null, attackName, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!gm.IsNaturalAttackSequenceIndexUsed(actor, i))
                    return i;
                if (hasteOption < 0 && gm.IsHasteExtraNaturalAttackOption(actor, i))
                    hasteOption = i;
            }
            return hasteOption;
        }

        /// <summary>Clicks <paramref name="cell"/> when the button opened <paramref name="expected"/>; cancels back to the menu when the click chose nothing.</summary>
        private void ClickIf(GameManager gm, GameManager.PlayerSubPhase expected, Vector2Int cell)
        {
            if (gm.CurrentSubPhase != expected)
            {
                _awaitNote = "the button did not open " + expected;
                return;
            }
            SquareCell c = gm.Grid != null ? gm.Grid.GetCell(cell) : null;
            if (c == null)
            {
                _awaitNote = "no square " + cell;
                gm.Harness_CancelToActionChoices();
                return;
            }
            ClickAt(gm, c);
            CancelIfStillSelecting(gm, expected);
        }

        /// <summary>
        /// Clicks <paramref name="c"/> with the area targeting's cursor on the square's centre (GameManager.Harness_AimPoint),
        /// so an aim does not depend on where the editor's cursor is: a burst originates at the square's north-east corner,
        /// a cone or a line starts at the caster's corner nearest it (batch 11 step 24).
        /// </summary>
        private static void ClickAt(GameManager gm, SquareCell c)
        {
            gm.Harness_AimPoint = new UnityEngine.Vector2(c.Coords.x, c.Coords.y);
            try
            {
                gm.OnCellClicked(c);
            }
            finally
            {
                gm.Harness_AimPoint = null;
            }
        }

        private void CancelIfStillSelecting(GameManager gm, params GameManager.PlayerSubPhase[] selecting)
        {
            string pendingPrompt = gm.Harness_PendingPrompt();
            if (pendingPrompt == "aoo" || pendingPrompt == "overrun-choice")
                return; // the confirmation answers next frame; the overrun choice right after the click
            if (gm.CurrentCharacter != _actor)
                return;
            if (Array.IndexOf(selecting, gm.CurrentSubPhase) >= 0)
            {
                _awaitNote = (_awaitNote != null ? _awaitNote + "; " : "") + "the click chose nothing; selection cancelled";
                gm.Harness_CancelToActionChoices();
            }
        }

        private void PressGrapple(GameManager gm, string kind)
        {
            switch (kind)
            {
                case "Pin": gm.OnGrapplePinButtonPressed(); break;
                case "ReleasePin": gm.OnGrappleReleasePinButtonPressed(); break;
                case "Damage": gm.OnGrappleDamageButtonPressed(); break;
                case "Escape": gm.OnGrappleEscapeCheckButtonPressed(); break;
                case "EscapeArtist": gm.OnGrappleEscapeArtistButtonPressed(); break;
                case "Attack": gm.OnGrappleUnarmedAttackButtonPressed(); break;
                case "Move": gm.OnGrappleMoveButtonPressed(); break;
                case "Retrieve": gm.OnGrappleRetrieveComponentButtonPressed(); break;
                case "LightWeapon": gm.OnGrappleLightWeaponAttackButtonPressed(); break;
            }
        }

        /// <summary>
        /// After the Grapple: Damage button: clicks the damage-mode option whose label starts with
        /// <paramref name="optionPrefix"/> (default "Lethal damage"); no menu (the action was refused): noted.
        /// </summary>
        private void PickGrappleDamageMode(GameManager gm, string optionPrefix, string menuName = "GrappleDamageModeMenu")
        {
            string menu = gm.CombatUI != null ? gm.CombatUI.Harness_OpenSpecialStyleMenuName() : null;
            if (menu != menuName)
            {
                _awaitNote = "no damage-mode menu opened";
                return;
            }
            string prefix = string.IsNullOrEmpty(optionPrefix) ? "Lethal damage" : optionPrefix;
            UnityEngine.UI.Button option = gm.CombatUI.Harness_FindSpecialStyleOption(prefix);
            if (option == null || !option.interactable)
            {
                _awaitNote = "no damage-mode option starting with " + prefix + "; cancelled";
                gm.CombatUI.HideSpecialStyleSelectionMenu();
                gm.Harness_CancelToActionChoices();
                return;
            }
            option.onClick.Invoke();
            _awaitNote = "damage mode: " + prefix;
        }

        /// <summary>
        /// Answers the PC's Improved Grab menu (MM p.310; CMB-148): with the next step an AnswerImprovedGrab, clicks its
        /// option ("grapple", "hold" or "skip") and records that step; otherwise clicks Skip and notes it on the step in flight.
        /// </summary>
        private void AnswerImprovedGrabMenu(GameManager gm)
        {
            Step answer = _index < _steps.Count && _steps[_index].Kind == StepKind.AnswerImprovedGrab ? _steps[_index] : null;
            string prefix = Step.ImprovedGrabOptionPrefix(answer != null ? answer.MenuChoice : "skip");
            UnityEngine.UI.Button option = gm.CombatUI.Harness_FindSpecialStyleOption(prefix);
            bool clicked = option != null && option.interactable;
            if (clicked)
                option.onClick.Invoke();
            else
            {
                UnityEngine.UI.Button cancel = gm.CombatUI.Harness_FindSpecialStyleCancel();
                if (cancel != null)
                    cancel.onClick.Invoke();
                else
                    gm.CombatUI.HideSpecialStyleSelectionMenu();
            }

            if (answer != null)
            {
                ScriptedSteps.EmitStep(_job, _actor, PathName, _index, answer, clicked ? "done" : "refused",
                    clicked ? null : "no option starting with " + prefix + "; answered Skip");
                _index++;
            }
            else
            {
                string note = "Improved Grab menu answered Skip (no AnswerImprovedGrab step)";
                _awaitNote = _awaitNote == null ? note : _awaitNote + "; " + note;
            }
        }

        /// <summary>
        /// Answers the PC's Cleave target menu (PHB p.92; D7): with the next step an AnswerCleave, clicks the option of its
        /// target actor (GameManager.CleaveTargetLabel) or "No Cleave attack", and records that step; otherwise clicks "No Cleave attack"
        /// and notes it on the step in flight.
        /// </summary>
        private void AnswerCleaveMenu(GameManager gm)
        {
            Step answer = _index < _steps.Count && _steps[_index].Kind == StepKind.AnswerCleave ? _steps[_index] : null;
            CharacterController target = answer != null && answer.Target != null ? _job.Ctx.Get(answer.Target) : null;
            string prefix = target != null && target.Stats != null ? GameManager.CleaveTargetLabel(_actor, target) : "No Cleave attack";
            UnityEngine.UI.Button option = gm.CombatUI.Harness_FindSpecialStyleOption(prefix);
            bool clicked = option != null && option.interactable;
            if (clicked)
                option.onClick.Invoke();
            else
            {
                UnityEngine.UI.Button cancel = gm.CombatUI.Harness_FindSpecialStyleCancel();
                if (cancel != null)
                    cancel.onClick.Invoke();
                else
                    gm.CombatUI.HideSpecialStyleSelectionMenu();
            }

            if (answer != null)
            {
                ScriptedSteps.EmitStep(_job, _actor, PathName, _index, answer, clicked ? "done" : "refused",
                    clicked ? null : "no option starting with " + prefix + "; no Cleave attack");
                _index++;
            }
            else
            {
                string note = "Cleave menu answered No Cleave attack (no AnswerCleave step)";
                _awaitNote = _awaitNote == null ? note : _awaitNote + "; " + note;
            }
        }

        /// <summary>
        /// After the grapple attack button: clicks the natural-attack menu option for <paramref name="attackName"/> as a
        /// player would (CMB-127). The options read "Name (primary ...)" or "Name (Haste, ...)", unused ones first, so the
        /// first label starting with "Name (" is the unused attack of that name, else its Haste option. No menu: noted.
        /// </summary>
        private void PickGrappleNaturalAttack(GameManager gm, string attackName)
        {
            string menu = gm.CombatUI != null ? gm.CombatUI.Harness_OpenSpecialStyleMenuName() : null;
            if (menu != "GrappleNaturalAttackMenu")
            {
                if (!string.IsNullOrEmpty(attackName))
                    _awaitNote = "no natural-attack menu opened (one option is made at once)";
                return;
            }
            if (string.IsNullOrEmpty(attackName))
            {
                _awaitNote = "the natural-attack menu opened but the step names no attack; cancelled";
                gm.CombatUI.HideSpecialStyleSelectionMenu();
                gm.Harness_CancelToActionChoices();
                return;
            }
            UnityEngine.UI.Button option = gm.CombatUI.Harness_FindSpecialStyleOption(attackName.Trim() + " (");
            if (option == null || !option.interactable)
            {
                _awaitNote = "no natural-attack option named " + attackName + "; cancelled";
                gm.CombatUI.HideSpecialStyleSelectionMenu();
                gm.Harness_CancelToActionChoices();
                return;
            }
            option.onClick.Invoke();
        }

        /// <summary>Clicks the next step's square when the full attack asks for another target, or cancels the rest of it.</summary>
        private void AnswerRetargetPrompt(GameManager gm)
        {
            Step answer = _index < _steps.Count && _steps[_index].Kind == StepKind.AnswerRetarget ? _steps[_index] : null;
            SquareCell cell = answer != null && gm.Grid != null ? gm.Grid.GetCell(answer.Cell) : null;
            if (cell != null)
                ClickAt(gm, cell);
            bool chosen = gm.Harness_PendingPrompt() != "ranged-retarget";
            if (!chosen)
                gm.Harness_CancelRetarget();
            if (answer != null)
            {
                ScriptedSteps.EmitStep(_job, _actor, PathName, _index, answer, chosen ? "done" : "refused", chosen ? null : "the click chose nothing; the rest is cancelled");
                _index++;
            }
            else
            {
                const string note = "no AnswerRetarget step; the rest of the full attack is cancelled";
                _awaitNote = _awaitNote == null ? note : _awaitNote + "; " + note;
            }
        }

        /// <summary>The square a player would click to attack: the step's own, else the target's, where the actor sees it or believes it to be.</summary>
        private Vector2Int AttackClick(Step s, CharacterController target)
            => s.HasCell ? s.Cell : AimedSquare(target);

        private Vector2Int AimedSquare(CharacterController target)
            => !SightRules.Sees(_actor, target) && DND35.AI.Valuation.TargetNumbers.BelievedSquareOf(_actor, target) is Vector2Int believed ? believed
                : target.GridPosition;

        /// <summary>
        /// Skips the Full Attack coroutine's optional 5-foot step prompt by clicking the actor's own square, as a player
        /// skips it (GameManager.HandleFiveFootStepClick -> CancelFiveFootStepSelection). Noted once per step.
        /// </summary>
        private void SkipFullAttackFiveFootStep(GameManager gm)
        {
            SquareCell own = gm.Grid != null ? gm.Grid.GetCell(_actor.GridPosition) : null;
            if (own == null)
                return;
            gm.OnCellClicked(own);
            const string note = "full-attack 5-foot step prompts skipped";
            if (_awaitNote == null || !_awaitNote.Contains(note))
                _awaitNote = _awaitNote == null ? note : _awaitNote + "; " + note;
        }

        /// <summary>
        /// Answers Haste's natural-attack chooser on a Full Attack or a pounce (CMB-124): clicks the option whose label
        /// starts with the step's natural attack name and " (", or Cancel (the default natural attack) when the step names
        /// none or no such option exists. The answer is noted on the step.
        /// </summary>
        private void AnswerHasteNaturalAttackChooser(GameManager gm)
        {
            string attackName = _current != null ? _current.NaturalAttackName : null;
            string note;
            UnityEngine.UI.Button option = !string.IsNullOrEmpty(attackName)
                ? gm.CombatUI.Harness_FindSpecialStyleOption(attackName.Trim() + " (")
                : null;
            if (option != null && option.interactable)
            {
                option.onClick.Invoke();
                note = "Haste chooser: " + attackName;
            }
            else
            {
                UnityEngine.UI.Button cancel = gm.CombatUI.Harness_FindSpecialStyleCancel();
                if (cancel != null)
                    cancel.onClick.Invoke();
                else
                    gm.CombatUI.HideSpecialStyleSelectionMenu();
                note = string.IsNullOrEmpty(attackName)
                    ? "Haste chooser cancelled (default)"
                    : "Haste chooser has no option named " + attackName + "; cancelled (default)";
            }
            _awaitNote = _awaitNote == null ? note : _awaitNote + "; " + note;
        }

        /// <summary>Answers open selection lists with the step's choices from <paramref name="next"/> on, while one is offered.</summary>
        private static void AnswerChoices(GameManager gm, Step s, ref int next)
        {
            while (next < s.Choices.Length)
            {
                string c = s.Choices[next];
                bool ok = c == "*" ? gm.Harness_ChooseFirstSelectionOption() : gm.Harness_ChooseSelectionOption(c);
                if (!ok)
                    return;
                next++;
            }
        }

        /// <summary>
        /// Clicks the pending UseItem target's square when a target selection is open; true when it clicked. A click that
        /// picks nothing leaves the selection, as <see cref="ClickIf"/> does.
        /// </summary>
        private bool ClickPendingTarget(GameManager gm)
        {
            GameManager.PlayerSubPhase sub = gm.CurrentSubPhase;
            if (sub != GameManager.PlayerSubPhase.SelectingAttackTarget && sub != GameManager.PlayerSubPhase.SelectingAoETarget)
                return false;
            CharacterController target = _pendingClick;
            _pendingClick = null;
            SquareCell c = gm.Grid != null && target != null ? gm.Grid.GetCell(target.GridPosition) : null;
            if (c == null)
            {
                _awaitNote = "no square for the item's target";
                gm.Harness_CancelToActionChoices();
                return true;
            }
            ClickAt(gm, c);
            AnswerSharedSquare(gm, target);
            CancelIfStillSelecting(gm, sub);
            return true;
        }

        /// <summary>
        /// When the clicked square holds several creatures the spell may take, the game lists them (SPL-554): the step
        /// names its own target. A target the list does not offer is noted and the selection cancelled.
        /// </summary>
        private void AnswerSharedSquare(GameManager gm, CharacterController target)
        {
            if (gm.Harness_PendingPrompt() != "shared-square")
                return;
            if (gm.Harness_AnswerSharedSquare(target))
            {
                _awaitNote = (_awaitNote != null ? _awaitNote + "; " : "") + "shared square: chose " + target.Stats.CharacterName;
                return;
            }
            _awaitNote = (_awaitNote != null ? _awaitNote + "; " : "") + "the shared square's list does not offer the target; cancelled";
            gm.CombatUI.HidePickUpItemSelection();
            gm.Harness_CancelToActionChoices();
        }

        /// <summary>The pack slot of the first item with ItemDatabase id <paramref name="itemId"/>, or -1.</summary>
        private static int FindPackItem(CharacterController a, string itemId)
        {
            global::Inventory inv = a.InventoryComp != null ? a.InventoryComp.CharacterInventory : null;
            if (inv == null || inv.GeneralSlots == null)
                return -1;
            for (int i = 0; i < inv.GeneralSlots.Length; i++)
                if (inv.GeneralSlots[i] != null && inv.GeneralSlots[i].Id == itemId)
                    return i;
            return -1;
        }

        /// <summary>
        /// The menu entry of <paramref name="className"/>'s block for <paramref name="spellId"/>: a spontaneous class's known
        /// spell (a clone of the database spell), or an unused slot of that prepared class holding it; null when the block
        /// has none (batch 15 step 7, SPL-011).
        /// </summary>
        private static SpellData FindSpellForClass(CharacterController a, string spellId, string className)
        {
            SpellcastingComponent sc = a.Spellcasting;
            if (sc == null)
                return null;
            SpontaneousCastingData data = sc.GetSpontaneousData(className);
            if (data != null)
                return data.IsSpellKnownAtAnyLevel(spellId) ? SpellDatabase.GetSpell(spellId)?.Clone() : null;
            if (sc.SpellSlots == null)
                return null;
            foreach (SpellSlot slot in sc.SpellSlots)
                if (slot != null && !slot.IsUsed && slot.PreparedSpell != null && slot.PreparedSpell.SpellId == spellId
                    && string.Equals(slot.CasterClassName, className, StringComparison.OrdinalIgnoreCase))
                    return slot.PreparedSpell;
            return null;
        }

        private static SpellData FindPreparedSpell(CharacterController a, string spellId)
        {
            SpellcastingComponent sc = a.Spellcasting;
            if (sc == null)
                return null;
            // A spontaneous caster has no prepared slots: the PC menu offers its known spells with a slot left
            // (GetCastablePreparedSpells, SPL-123), so the step picks from the same list.
            if (sc.IsSpontaneousCaster)
            {
                foreach (SpellData known in sc.GetCastablePreparedSpells())
                    if (known != null && known.SpellId == spellId)
                        return known;
                return null;
            }
            if (sc.SpellSlots == null)
                return null;
            foreach (SpellSlot slot in sc.SpellSlots)
                if (slot != null && !slot.IsUsed && slot.PreparedSpell != null && slot.PreparedSpell.SpellId == spellId)
                    return slot.PreparedSpell;
            return null;
        }
    }
}
#endif
