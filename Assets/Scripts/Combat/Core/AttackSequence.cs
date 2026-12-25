using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Which attack flow an <see cref="AttackSequenceRequest"/> comes from (its builder).</summary>
public enum AttackSequenceKind
{
    /// <summary>One click of the PC's Attack button sequence (origin B): one step at the clicked target.</summary>
    UiAttack,
    /// <summary>The PC's Full Attack button (origin C): every step, the player picking a new target when one is needed.</summary>
    UiFullAttack,
    /// <summary>An NPC's attack or full attack (origins F, G, H): every step, the AI picking each step's target.</summary>
    AI,
    /// <summary>An attack of opportunity (origin I): one step, outside the attacker's attack sequence.</summary>
    AoO,
    /// <summary>
    /// The touch that delivers a held charge after its casting round (batch 12 step 18, SPL-156): one melee touch attack in
    /// place of a regular attack, PC and NPC alike (<see cref="AttackSequenceRequest.ForHeldChargeTouch"/>).
    /// </summary>
    HeldChargeTouch,
    /// <summary>
    /// The attack or pounce at the end of a charge (origin J; batch 12 step 21, <see cref="AttackSequenceRequest.ForCharge"/>):
    /// the charge core paid the charge's action, so the steps are prepaid (no attack-ladder commit and no ward commit: the
    /// charge's own commit covers its attacks), each with the charge's +2 (PHB p.154). One step for a charge attack; a
    /// pounce's natural attacks are its steps, then its rakes (MM p.313).
    /// </summary>
    Charge,
    /// <summary>
    /// A readied attack (combat basics step 16, CMB-029; PHB p.160; <see cref="AttackSequenceRequest.ForReadied"/>): one
    /// step at full base attack bonus, melee or ranged with the weapon in hand, outside the attacker's attack sequence.
    /// The Ready action paid for it, so the step is prepaid (no attack-ladder commit); the ward's commit, a ranged or
    /// unarmed attack's provocation and the post-attack hook run as for any attack. A weapon set against a charge doubles
    /// its damage on a charging target (CMB-273; ReadyRules.DamageMultiplier, worked out at the step from the weapon in hand).
    /// </summary>
    Readied,
    /// <summary>
    /// The attack of a Spring Attack or Shot on the Run (combat basics step 18, CMB-023; PHB p.100;
    /// <see cref="AttackSequenceRequest.ForMoveAttackMove"/>): the attack action's one attack, between the split move's two
    /// legs, at the request's target for both deciders; the first commit spends the standard action as any attack action's.
    /// No Rapid Shot, two-weapon fighting, maneuver in its place or natural attack beside the weapon.
    /// </summary>
    MoveAttackMove,
    /// <summary>
    /// Whirlwind Attack (combat basics step 19, CMB-022; PHB p.102; <see cref="AttackSequenceRequest.ForWhirlwind"/>): one
    /// melee attack at full base attack bonus against each opponent of <see cref="AttackSequenceRequest.FixedTargets"/>, in
    /// order, for both deciders. The full-round action is paid by the core before the sequence (prepaid: no attack-ladder
    /// commit); an opponent that is gone or no longer attackable is skipped, not a stop. No Cleave, haste, off-hand or
    /// natural attack beside the weapon, and no maneuver in an attack's place (WhirlwindAttackRules).
    /// </summary>
    Whirlwind,
    /// <summary>
    /// Manyshot (combat basics step 19, CMB-022; PHB p.97; <see cref="AttackSequenceRequest.ForManyshot"/>): one ranged attack
    /// roll for <see cref="AttackSequenceRequest.ManyshotArrows"/> arrows (CharacterController.ResolveManyshotAttack), the
    /// standard action paid by the core before the sequence (prepaid); each arrow is spent and each arrow that hits is a
    /// result of the step's post-attack hook (its damage, ammunition, Concentration). No Rapid Shot.
    /// </summary>
    Manyshot
}

/// <summary>
/// The stages of one step of <c>GameManager.RunAttackSequence</c>, in the order the executor runs them (batch 12 step 17).
/// A melee step skips <see cref="RangedWeaponChecks"/> and <see cref="RangedAoO"/>; an AoO skips
/// <see cref="CanCommitAttack"/> and <see cref="TryCommitAttack"/> (it is not a step of the attack sequence).
/// </summary>
public enum AttackSequenceStage
{
    /// <summary>1. The decider names the step's target, or stops (IAttackDecider.ChooseNextStep).</summary>
    ChooseNextStep,
    /// <summary>2. One more step of this kind may be committed (CharacterController.CanCommitAttack).</summary>
    CanCommitAttack,
    /// <summary>3. The attacker may attack the target: sphere, hold bar, known ward failure, reach or range (AttackLegality).</summary>
    CanDirectlyAttack,
    /// <summary>4. A ranged or thrown step: a weapon to throw, a loaded crossbow, ammunition; Rapid Shot declared before the first attack (D9).</summary>
    RangedWeaponChecks,
    /// <summary>5. The attempt rolls the attacker's one save against the target's Sanctuary or Hide from Undead (WardSaveLedger.Commit, D6).</summary>
    WardCommit,
    /// <summary>6. The step is paid and recorded (CharacterController.TryCommitAttack).</summary>
    TryCommitAttack,
    /// <summary>7. A ranged step provokes from each threatening foe (PHB p.141 Table 8-2; CombatFlowService.ResolveRangedAttackAoOIfProvoked).</summary>
    RangedAoO,
    /// <summary>
    /// 7 (an unarmed step). An unarmed attack provokes from the armed creature it attacks, before the attack (PHB p.139;
    /// GameManager.ResolveUnarmedAttackAoO; combat basics step 8, CMB-135). Marked only when the step provokes.
    /// </summary>
    UnarmedAoO,
    /// <summary>8. The attack roll (CharacterController.ResolveAttackSequenceStep; an AoO: Attack).</summary>
    ResolveStep,
    /// <summary>9. The post-attack hook (GameManager.OnAttackResolved).</summary>
    OnAttackResolved
}

/// <summary>
/// The square a player's attack was sent to (batch 17 step 8b; DMG p.295: the attacker picks the space): a free one, where the
/// attacker has no foe in mind, or the one it picked of the space that it believes an unseen target to fill.
/// </summary>
public readonly struct AttackSquare
{
    public readonly Vector2Int Coords;
    /// <summary>The height in feet that a free square is struck at; null: the attacker's own. A believed foe's height is the belief's.</summary>
    public readonly int? Feet;
    /// <summary>The step's target is the foe meant, believed to fill this square; else only a stand-in for the roll (<see cref="SquareAttackRules.StandIn"/>).</summary>
    public readonly bool OfTarget;

    private AttackSquare(Vector2Int coords, int? feet, bool ofTarget)
    {
        Coords = coords;
        Feet = feet;
        OfTarget = ofTarget;
    }

    public static AttackSquare Free(Vector2Int coords, int? feet = null) => new AttackSquare(coords, feet, false);
    public static AttackSquare OfBelievedFoe(Vector2Int coords) => new AttackSquare(coords, null, true);

    /// <summary>Whether a step goes to a square with no foe in mind there, so that its target is a stand-in.</summary>
    public static bool IsFree(AttackSquare? square) => square.HasValue && !square.Value.OfTarget;
}

/// <summary>The decider's answer to <c>IAttackDecider.ChooseNextStep</c>: the next step's target, or stop.</summary>
public sealed class AttackStepChoice
{
    public CharacterController Target;
    /// <summary>The square the step goes to, whoever is there; null when the attacker picked none. At a free one <see cref="Target"/> is only a stand-in.</summary>
    public AttackSquare? Square;
    public bool Stop;
    public string Reason;

    public static AttackStepChoice At(CharacterController target, AttackSquare? square = null) => new AttackStepChoice { Target = target, Square = square };

    public static AttackStepChoice StopWith(string reason) => new AttackStepChoice { Stop = true, Reason = reason };
}

/// <summary>One resolved step of an attack sequence, for the caller's log lines and the deciders.</summary>
public sealed class AttackSequenceStep
{
    public CharacterController Target;
    public AttackIntent Intent;
    public AttackStepKind Kind;
    /// <summary>The step's index in the attack sequence (CharacterController.TryCommitAttack); -1 for an AoO.</summary>
    public int StepIndex = -1;
    /// <summary>The natural attack made (a natural-sequence index), or -1.</summary>
    public int NaturalAttackIndex = -1;
    /// <summary>The step is Haste's extra natural attack (PHB p.239; CMB-106).</summary>
    public bool HasteNaturalStep;
    public bool IsRanged;
    public RangeInfo RangeInfo;
    public bool IsFlanking;
    public int FlankBonus;
    public string PartnerName;
    public CombatResult Result;
    /// <summary>The square the step went to; null for one at a creature the attacker saw.</summary>
    internal AttackAim Aim;
    public string Label;
    /// <summary>A Manyshot step's further arrows (the first is <see cref="Result"/>), or null.</summary>
    public List<CombatResult> ExtraResults;
}

/// <summary>What a decider sees when it chooses the next step: the request, the current target and the steps so far.</summary>
public sealed class AttackSequenceState
{
    public AttackSequenceRequest Request;
    public AttackSequenceOutcome Outcome;

    /// <summary>The target of the last step (the request's target before the first); a decider may change it.</summary>
    public CharacterController CurrentTarget;

    /// <summary>The square picked for the last step, if one was (the request's before the first).</summary>
    public AttackSquare? CurrentSquare;

    /// <summary>Steps attempted so far: attacks made and steps lost to a ward.</summary>
    public int StepsTaken;

    /// <summary>The step resolved since the decider last asked (null after a maneuver, a lost step or the first ask).</summary>
    public AttackSequenceStep PreviousStep;

    /// <summary>The first ranged step threw its weapon: a later step needs a weapon to throw in hand (PHB p.113).</summary>
    public bool ThrownSequence;
    public bool RangedChecked;

    /// <summary>The next index into <see cref="AttackSequenceRequest.FixedTargets"/> (a Whirlwind Attack's opponents).</summary>
    public int FixedTargetIndex;

    /// <summary>The step resolved since the last ask, once (the next ask sees null).</summary>
    public AttackSequenceStep TakePreviousStep()
    {
        AttackSequenceStep step = PreviousStep;
        PreviousStep = null;
        return step;
    }
}

/// <summary>
/// One attack or full attack for <c>GameManager.RunAttackSequence</c> (batch 12 step 17, docs/designs/pc_npc_parity_batch12.md;
/// the batch 11 cast-core pattern): who attacks, the first target, the intent, the decider that picks each step's target,
/// and the caller's own pieces. Built by <see cref="ForUiAttack"/>, <see cref="ForUiFullAttack"/>, <see cref="ForUiOffHand"/>,
/// <see cref="ForUiTwoWeaponFullAttack"/>, <see cref="ForAI"/>, <see cref="ForAoO"/>, <see cref="ForHeldChargeTouch"/> and
/// <see cref="ForCharge"/> (the charge core's, batch 12 step 21). The executor commits costs only through the
/// attack sequence (CharacterController.TryCommitAttack); the caller does the UI continuation.
/// </summary>
public sealed class AttackSequenceRequest
{
    public AttackSequenceKind Kind;
    public AttackOrigin Origin;
    public CharacterController Attacker;
    public CharacterController InitialTarget;

    /// <summary>
    /// The square the player chose (batch 17 step 8b), of the space where the character believes <see cref="InitialTarget"/> to be, or a free
    /// one, for which the target is only the stand-in. Null for a creature it sees, and for a decider that names none (the AI: the nearest
    /// square of the believed space).
    /// </summary>
    public AttackSquare? InitialSquare;

    /// <summary>The intent of every step (each step works on a copy with its own weapon and hand).</summary>
    public AttackIntent Intent;

    /// <summary>Who picks each step's target, the Haste natural attack and the post-attack choices.</summary>
    public IAttackDecider Decider;

    /// <summary>The AI profile that runs the turn (AI requests; null: no adaptive retargeting, as a creature without one).</summary>
    public DND35.AI.AIProfile Profile;

    /// <summary>Steps at most (the Attack button's click and an AoO: one).</summary>
    public int MaxSteps = int.MaxValue;

    /// <summary>The AI's maneuver in place of a melee attack (trip, disarm, sunder, grapple; CMB-102), tried before each melee step; null for none.</summary>
    public Func<CharacterController, CharacterController, bool> TryStepManeuver;

    /// <summary>False when the caller drives the executor synchronously (the AoO, the static suites): no target reaction may wait on a prompt.</summary>
    public bool CallerCanWait = true;

    /// <summary>The combat-end context of the steps' post-attack hook.</summary>
    public string CombatEndContext;

    /// <summary>
    /// Added to a main-hand step's BAB: the two-weapon main-hand penalty (PHB p.160) on the PC Attack button's sequence, the
    /// Dual Wield full attack and the AI's two-weapon attack.
    /// </summary>
    public int MainHandBabAdjustment;

    /// <summary>
    /// The executor picks off-hand steps itself (batch 12 step 18, PHB p.160): each step is the hand whose next attack has
    /// the higher BAB, the main hand on a tie, while that hand has one left (GameManager.TwoWeaponStepKind). Set by the
    /// Dual Wield full attack and the AI's two-weapon intent; the PC Attack button's clicks are main-hand steps and the
    /// Off-Hand buttons are one off-hand step each (<see cref="ForUiOffHand"/>).
    /// </summary>
    public bool InterleaveOffHand;

    /// <summary>
    /// The held-charge touch's resolution (<see cref="ForHeldChargeTouch"/>): runs the delivery through the cast core once
    /// the step is paid (SpellCastRequest.DeliveryStepCommitted set) at the paid step's BAB (the third argument: the full
    /// BAB for the attack action or a full attack's first step, the iterative BAB of a later step, PHB p.143), and returns
    /// whether the delivery passed the cast core's Legality stage.
    /// </summary>
    public Func<CharacterController, CharacterController, int, bool> DeliverHeldCharge;

    /// <summary>
    /// The natural attack the first natural step makes, picked by the attacker (a PC natural-attack button, batch 13 step 17,
    /// CMB-200): its natural-sequence index, or -1 for the executor's own order (the step's own when unused, else the first
    /// unused, else Haste's extra one). With <see cref="ChosenNaturalAttackIsHasteExtra"/> the step is Haste's extra natural
    /// attack made with that weapon (PHB p.239; CMB-106).
    /// </summary>
    public int ChosenNaturalAttackIndex = -1;
    public bool ChosenNaturalAttackIsHasteExtra;

    /// <summary>A charge's pounce (MM p.313): every natural attack is a step, then the rakes (<see cref="ForCharge"/>).</summary>
    public bool ChargePounce;

    /// <summary>A pounce's Haste natural attack, chosen before the pounce (PHB p.239; CMB-106, CMB-124); -1 for the default.</summary>
    public int ChargeHasteNaturalAttackIndex = -1;

    /// <summary>
    /// A charge attack's weapon damage multiplier (Spirited Charge, PHB p.100: x2, x3 with a lance), rolled into the weapon
    /// damage roll with a critical's (PHB p.134; CharacterController.ResolveChargeAttack); 1 for none.
    /// </summary>
    public int ChargeDamageMultiplier = 1;

    /// <summary>An AoO's weapon (null: unarmed or natural) and its attack modifier (Mobility's -4).</summary>
    public ItemData AoOWeapon;
    public int AoOAttackModifier;

    /// <summary>
    /// What the AoO is made with (ThreatSystem.ResolveAoOAttack; combat basics step 8, CMB-194): Weapon (<see cref="AoOWeapon"/>,
    /// or with no weapon in hand the unarmed or natural attack), Natural (the primary natural attack of a creature holding
    /// only a ranged weapon) or UnarmedStrike (an unarmed strike, likewise); never the ranged weapon in hand.
    /// </summary>
    public AoOAttackKind AoOKind = AoOAttackKind.Weapon;

    /// <summary>An AoO's caller work after the roll and before the post-attack hook (its flag, the scenario hook, its log).</summary>
    public Action<CombatResult> OnAoOResolved;

    /// <summary>A Whirlwind Attack's opponents, fixed when the action starts (WhirlwindAttackRules.Targets); null otherwise.</summary>
    public List<CharacterController> FixedTargets;

    /// <summary>A Manyshot attack's arrows (ManyshotRules.ArrowsToFire); 0 otherwise.</summary>
    public int ManyshotArrows;

    /// <summary>The caller's log lines for a step (null: the attack breakdown line and a stats refresh).</summary>
    public Action<AttackSequenceStep> ReportStep;

    /// <summary>Test seam: called as each stage starts (AttackSequenceStepTests); null in play.</summary>
    public Action<AttackSequenceStage> StageObserver;

    /// <summary>
    /// One click of the PC's attack sequence (origin B): the Attack button's click, and since batch 13 step 17 (CMB-200) the
    /// Fighting Defensively (Std) and natural-attack buttons' clicks too, so every PC single attack is a step of the
    /// sequence the PC may go on with (PHB p.143). The clicked target, the PC UI's intent (AttackIntent.ForUi), the
    /// attacker's decider, the two-weapon main-hand penalty when the PC fights with two weapons, and the natural attack a
    /// natural-attack button picked (<see cref="ChosenNaturalAttackIndex"/>).
    /// </summary>
    public static AttackSequenceRequest ForUiAttack(GameManager gm, CharacterController attacker, CharacterController target)
    {
        AttackIntent intent = AttackIntent.ForUi(gm, attacker);
        GameManager.AttackType type = intent.UiAttackType;
        bool twoWeaponMainHand = gm != null && gm.Combat_IsDualWielding()
            && (type == GameManager.AttackType.Melee || type == GameManager.AttackType.Thrown);
        bool naturalPick = gm != null && gm.Combat_HasPendingNaturalAttackSelection();
        return new AttackSequenceRequest
        {
            Kind = AttackSequenceKind.UiAttack,
            Origin = AttackOrigin.PcSequence,
            Attacker = attacker,
            InitialTarget = target,
            Intent = intent,
            Decider = AttackDeciders.For(attacker),
            MaxSteps = 1,
            CombatEndContext = "PerformIterativeSequenceAttack",
            MainHandBabAdjustment = twoWeaponMainHand ? gm.Combat_GetMainHandPenalty() : 0,
            ChosenNaturalAttackIndex = naturalPick ? Math.Max(0, gm.Combat_GetPendingNaturalAttackSequenceIndex()) : -1,
            ChosenNaturalAttackIsHasteExtra = naturalPick && gm.Combat_IsPendingNaturalAttackHasteExtra(),
        };
    }

    /// <summary>
    /// One click of a PC Off-Hand button (origin E, batch 12 step 18): one off-hand step (PHB p.160) at the clicked target
    /// with <paramref name="offHandWeapon"/>, melee or thrown (<paramref name="thrown"/>, PHB p.113), at the off-hand ladder's
    /// BAB and penalty (CharacterController.ResolveOffHandAttackStep), paid through the attack sequence like any attack.
    /// </summary>
    public static AttackSequenceRequest ForUiOffHand(GameManager gm, CharacterController attacker, CharacterController target,
        ItemData offHandWeapon, bool thrown)
    {
        AttackIntent intent = AttackIntent.ForUi(gm, attacker);
        intent.Mode = thrown ? AttackMode.Thrown : AttackMode.Melee;
        intent.UiType = thrown ? GameManager.AttackType.Thrown : GameManager.AttackType.Melee;
        intent.Hand = AttackStepKind.OffHand;
        intent.Weapon = offHandWeapon;
        intent.TwoWeapon = true;
        intent.RapidShot = false;
        return new AttackSequenceRequest
        {
            Kind = AttackSequenceKind.UiAttack,
            Origin = AttackOrigin.PcOffHand,
            Attacker = attacker,
            InitialTarget = target,
            Intent = intent,
            Decider = AttackDeciders.For(attacker),
            MaxSteps = 1,
            CombatEndContext = "ResolveOffHandAttack",
        };
    }

    /// <summary>
    /// The PC's Dual Wield full attack (origin D, batch 12 step 18): the Full Attack button's flow and decider with both
    /// weapons, every main-hand step at the main-hand penalty and every off-hand step at the off-hand one (PHB p.160;
    /// CharacterController.GetDualWieldPenalties), the executor choosing the hand of each step (<see cref="InterleaveOffHand"/>).
    /// </summary>
    public static AttackSequenceRequest ForUiTwoWeaponFullAttack(GameManager gm, CharacterController attacker, CharacterController target)
    {
        AttackSequenceRequest request = ForUiFullAttack(gm, attacker, target);
        request.Origin = AttackOrigin.PcDualWield;
        request.Intent.Mode = AttackMode.Melee;
        request.Intent.UiType = GameManager.AttackType.Melee;
        request.Intent.TwoWeapon = true;
        request.Intent.RapidShot = false;
        request.InterleaveOffHand = true;
        request.MainHandBabAdjustment = attacker != null ? attacker.GetDualWieldPenalties().mainPenalty : 0;
        request.CombatEndContext = "PerformDualWieldAttack";
        return request;
    }

    /// <summary>
    /// The delivery of a held touch charge after its casting round (batch 12 step 18, SPL-156; PHB p.141: a touch attack made
    /// instead of a regular attack; delegated RAW reading 2026-10-14): one melee touch step of the attack sequence, the
    /// attack action or one step of a full attack, for the PC Discharge button and the AI's delivery alike.
    /// <paramref name="deliver"/> runs the delivery's cast once the step is paid, at that step's BAB. The step is checked by the shared gate
    /// (the Resilient Sphere, the hold bar, the touch's reach: AttackLegality, DirectAttackKind.Touch); the ward's save and
    /// the touch's roll and effect are the cast core's (a spell's own ward commit, SpellCaster), and the post-attack hook is
    /// not run (the delivery's PostCast and CombatEnd stages are its after-effects).
    /// </summary>
    public static AttackSequenceRequest ForHeldChargeTouch(CharacterController caster, CharacterController target, IAttackDecider decider,
        Func<CharacterController, CharacterController, int, bool> deliver)
    {
        AttackIntent intent = AttackIntent.ForMode(AttackMode.Melee);
        intent.HeldChargeTouch = true;
        return new AttackSequenceRequest
        {
            Kind = AttackSequenceKind.HeldChargeTouch,
            Origin = AttackOrigin.PcSequence,
            Attacker = caster,
            InitialTarget = target,
            Intent = intent,
            Decider = decider ?? AttackDeciders.For(caster),
            MaxSteps = 1,
            CallerCanWait = false,
            DeliverHeldCharge = deliver,
            CombatEndContext = "DeliverHeldCharge",
            ReportStep = _ => { },
        };
    }

    /// <summary>
    /// The attack or pounce at the end of a charge (origin J; batch 12 step 21, GameManager.ExecuteCharge), PC and NPC alike:
    /// the charger's <paramref name="intent"/> (melee, IsCharge) and <paramref name="decider"/>, the charge target for every
    /// step. One charge attack with the charge's +2 and <paramref name="damageMultiplier"/> (Spirited Charge), or with
    /// <paramref name="pounce"/> a full natural attack, each step with the charge's +2, then the rakes (MM p.313). The charge
    /// core paid the action and committed the ward; the executor pays nothing.
    /// </summary>
    public static AttackSequenceRequest ForCharge(CharacterController charger, CharacterController target, AttackIntent intent,
        IAttackDecider decider, bool pounce, int hasteNaturalAttackIndex, int damageMultiplier, Action<AttackSequenceStep> reportStep)
    {
        if (intent == null)
            intent = AttackIntent.ForMode(AttackMode.Melee);
        intent.Mode = AttackMode.Melee;
        intent.IsCharge = true;
        intent.IsPounce = pounce;
        return new AttackSequenceRequest
        {
            Kind = AttackSequenceKind.Charge,
            Origin = AttackOrigin.Charge,
            Attacker = charger,
            InitialTarget = target,
            Intent = intent,
            Decider = decider ?? AttackDeciders.For(charger),
            MaxSteps = pounce ? int.MaxValue : 1,
            ChargePounce = pounce,
            ChargeHasteNaturalAttackIndex = pounce ? hasteNaturalAttackIndex : -1,
            ChargeDamageMultiplier = pounce ? 1 : Math.Max(1, damageMultiplier),
            CombatEndContext = pounce ? "Charge.Pounce" : null,
            ReportStep = reportStep,
        };
    }

    /// <summary>The PC's Full Attack button (origin C): the PC UI's intent, read once, for every step; the attacker's decider.</summary>
    public static AttackSequenceRequest ForUiFullAttack(GameManager gm, CharacterController attacker, CharacterController target)
    {
        return new AttackSequenceRequest
        {
            Kind = AttackSequenceKind.UiFullAttack,
            Origin = AttackOrigin.PcFullAttackButton,
            Attacker = attacker,
            InitialTarget = target,
            Intent = AttackIntent.ForUi(gm, attacker),
            Decider = AttackDeciders.For(attacker),
            CombatEndContext = "ExecuteFullAttackSequence",
        };
    }

    /// <summary>
    /// An NPC's attack or full attack (origins F, G, H): the NPC's own intent (AttackIntent.ForAI: melee, ranged or a throw),
    /// the AI decider (the NPC turn path is AI-run for every creature on it), <paramref name="profile"/> for its retargeting
    /// and 5-foot steps, and its maneuver evaluation for the melee steps.
    /// </summary>
    public static AttackSequenceRequest ForAI(GameManager gm, CharacterController npc, CharacterController target,
        Func<CharacterController, CharacterController, bool> tryStepManeuver, DND35.AI.AIProfile profile)
    {
        AttackIntent intent = AttackIntent.ForAI(gm, npc, target);
        bool twoWeapon = intent.Mode == AttackMode.Melee && intent.TwoWeapon;
        return new AttackSequenceRequest
        {
            Kind = AttackSequenceKind.AI,
            Origin = intent.Mode == AttackMode.Melee ? AttackOrigin.NpcMelee : AttackOrigin.NpcRangedFull,
            Attacker = npc,
            InitialTarget = target,
            Intent = intent,
            Decider = AttackDeciders.For(npc, ActorSource.AI),
            Profile = profile,
            TryStepManeuver = intent.Mode == AttackMode.Melee ? tryStepManeuver : null,
            CombatEndContext = "NPCPerformAttack.Sequence",
            // Two-weapon fighting (AI-055 stopgap, AttackIntent.ForAI): both hands' steps, the main hand at its penalty.
            InterleaveOffHand = twoWeapon,
            MainHandBabAdjustment = twoWeapon && npc != null ? npc.GetDualWieldPenalties().mainPenalty : 0,
        };
    }

    /// <summary>
    /// A readied attack (combat basics step 16, CMB-029; PHB p.160): one step at <paramref name="target"/> at full base
    /// attack bonus with the weapon in hand (melee or ranged), prepaid by the Ready action; the synchronous decider, since a
    /// readied attack fires inside another creature's action and cannot wait on a prompt (as an AoO, CMB-190).
    /// </summary>
    public static AttackSequenceRequest ForReadied(CharacterController readier, CharacterController target)
    {
        return new AttackSequenceRequest
        {
            Kind = AttackSequenceKind.Readied,
            Origin = AttackOrigin.Readied,
            Attacker = readier,
            InitialTarget = target,
            Intent = ReadyRules.AttackIntentFor(readier),
            Decider = AttackDeciders.For(readier, ActorSource.AI),
            MaxSteps = 1,
            CallerCanWait = false,
            CombatEndContext = "ReadiedAttack",
        };
    }

    /// <summary>
    /// The attack of a Spring Attack (melee) or Shot on the Run (ranged) at <paramref name="target"/> (combat basics step 18,
    /// CMB-023; PHB p.100), PC and NPC alike: one step with the weapon in hand (or the unarmed strike or a natural weapon for
    /// Spring Attack), the declarations kept (fighting defensively) but no Rapid Shot or two-weapon fighting, the
    /// <paramref name="source"/>'s decider answering the request's own target. The origin is the PC's attack step for a Ui
    /// actor, the NPC's melee or single ranged attack for an AI one (the post-attack hook's ammunition and thrown-weapon
    /// bookkeeping read it).
    /// </summary>
    public static AttackSequenceRequest ForMoveAttackMove(GameManager gm, CharacterController attacker, CharacterController target,
        MoveAttackMoveKind kind, ActorSource source)
    {
        AttackIntent intent = source == ActorSource.Ui ? AttackIntent.ForUi(gm, attacker) : AttackIntent.ForAI(gm, attacker, target);
        ItemData weapon = attacker != null ? attacker.GetEquippedMainWeapon() : null;
        bool ranged = kind == MoveAttackMoveKind.ShotOnTheRun;
        intent.Mode = ranged ? AttackMode.Ranged : AttackMode.Melee;
        intent.Weapon = ranged || (weapon != null && weapon.WeaponCat == WeaponCategory.Melee) ? weapon : null;
        if (source == ActorSource.Ui)
            intent.UiType = ranged ? GameManager.AttackType.Ranged : GameManager.AttackType.Melee;
        intent.RapidShot = false;
        intent.TwoWeapon = false;
        intent.Hand = AttackStepKind.MainHand;
        return new AttackSequenceRequest
        {
            Kind = AttackSequenceKind.MoveAttackMove,
            Origin = source == ActorSource.Ui ? AttackOrigin.PcSequence : ranged ? AttackOrigin.NpcRangedSingle : AttackOrigin.NpcMelee,
            Attacker = attacker,
            InitialTarget = target,
            Intent = intent,
            Decider = AttackDeciders.For(attacker, source),
            MaxSteps = 1,
            CombatEndContext = "MoveAttackMove",
        };
    }

    /// <summary>
    /// A Whirlwind Attack (combat basics step 19, CMB-022; PHB p.102), PC and NPC alike: one melee step at full BAB per
    /// opponent of <paramref name="targets"/> (fixed when the action starts), with the weapon in hand or the unarmed strike
    /// or primary natural attack, the side's declarations kept (fighting defensively, Combat Expertise) but no two-weapon
    /// fighting. The origin is the PC's full attack button for a Ui actor, the NPC's melee attack for an AI one.
    /// </summary>
    public static AttackSequenceRequest ForWhirlwind(GameManager gm, CharacterController attacker, List<CharacterController> targets, ActorSource source)
    {
        CharacterController first = targets != null && targets.Count > 0 ? targets[0] : null;
        AttackIntent intent = source == ActorSource.Ui ? AttackIntent.ForUi(gm, attacker) : AttackIntent.ForAI(gm, attacker, first);
        AttackIntent melee = WhirlwindAttackRules.MeleeIntent(attacker);
        intent.Mode = melee.Mode;
        intent.Weapon = melee.Weapon;
        if (source == ActorSource.Ui)
            intent.UiType = GameManager.AttackType.Melee;
        intent.RapidShot = false;
        intent.TwoWeapon = false;
        intent.Hand = AttackStepKind.MainHand;
        return new AttackSequenceRequest
        {
            Kind = AttackSequenceKind.Whirlwind,
            Origin = source == ActorSource.Ui ? AttackOrigin.PcFullAttackButton : AttackOrigin.NpcMelee,
            Attacker = attacker,
            InitialTarget = first,
            Intent = intent,
            Decider = AttackDeciders.For(attacker, source),
            MaxSteps = targets != null ? targets.Count : 0,
            FixedTargets = targets != null ? new List<CharacterController>(targets) : new List<CharacterController>(),
            CombatEndContext = "WhirlwindAttack",
        };
    }

    /// <summary>
    /// A Manyshot attack at <paramref name="target"/> with <paramref name="arrows"/> arrows (combat basics step 19, CMB-022;
    /// PHB p.97), PC and NPC alike: one ranged step with the bow in hand, no Rapid Shot. The origin is the PC's attack step
    /// for a Ui actor, the NPC's single ranged attack for an AI one (the post-attack hook's ammunition reads it).
    /// </summary>
    public static AttackSequenceRequest ForManyshot(GameManager gm, CharacterController attacker, CharacterController target, int arrows, ActorSource source)
    {
        AttackIntent intent = source == ActorSource.Ui ? AttackIntent.ForUi(gm, attacker) : AttackIntent.ForAI(gm, attacker, target);
        AttackIntent ranged = ManyshotRules.RangedIntent(attacker);
        intent.Mode = ranged.Mode;
        intent.Weapon = ranged.Weapon;
        if (source == ActorSource.Ui)
            intent.UiType = GameManager.AttackType.Ranged;
        intent.RapidShot = false;
        intent.TwoWeapon = false;
        intent.Hand = AttackStepKind.MainHand;
        return new AttackSequenceRequest
        {
            Kind = AttackSequenceKind.Manyshot,
            Origin = source == ActorSource.Ui ? AttackOrigin.PcSequence : AttackOrigin.NpcRangedSingle,
            Attacker = attacker,
            InitialTarget = target,
            Intent = intent,
            Decider = AttackDeciders.For(attacker, source),
            MaxSteps = 1,
            ManyshotArrows = arrows,
            CombatEndContext = "Manyshot",
        };
    }

    /// <summary>
    /// An attack of opportunity (origin I): one melee attack at full BAB with <paramref name="weapon"/> (PHB p.137) and
    /// <paramref name="attackModifier"/>, outside the attacker's attack sequence; the AI decider, since an AoO happens inside
    /// another creature's action and cannot wait on a prompt (CMB-190). ThreatSystem.ExecuteAoO spends the AoO first.
    /// <paramref name="kind"/> is ThreatSystem.ResolveAoOAttack's (a held charge's touch is not an attack-sequence step).
    /// </summary>
    public static AttackSequenceRequest ForAoO(CharacterController threatener, CharacterController target, ItemData weapon,
        int attackModifier, Action<CombatResult> onResolved, AoOAttackKind kind = AoOAttackKind.Weapon)
    {
        AttackIntent intent = AttackIntent.ForMode(AttackMode.Melee, weapon);
        intent.IsAoO = true;
        return new AttackSequenceRequest
        {
            Kind = AttackSequenceKind.AoO,
            Origin = AttackOrigin.AoO,
            Attacker = threatener,
            InitialTarget = target,
            Intent = intent,
            Decider = AttackDeciders.For(threatener, ActorSource.AI),
            MaxSteps = 1,
            CallerCanWait = false,
            AoOWeapon = kind == AoOAttackKind.Weapon ? weapon : null,
            AoOAttackModifier = attackModifier,
            AoOKind = kind,
            OnAoOResolved = onResolved,
            CombatEndContext = "ExecuteAoO",
            // The AoO's callers log it themselves (the provoking flow's "AoO vs ..." line), so the step adds no line.
            ReportStep = _ => { },
        };
    }
}

/// <summary>What <c>GameManager.RunAttackSequence</c> did, for the caller's continuation.</summary>
public sealed class AttackSequenceOutcome
{
    /// <summary>Every attack made, with its label (Defender: the first target).</summary>
    public FullAttackResult Aggregate;

    public int AttacksMade;
    public int StepsLostToWard;
    public int ManeuversUsed;
    public int TargetSwitches;

    /// <summary>Why the sequence stopped before its steps ran out (null when they ran out).</summary>
    public string StopReason;

    public bool CombatEnded;
    public bool AttackerOutOfFight;

    /// <summary>The stop came from the step's legality (stage 3: the sphere, the hold bar, a known ward failure, reach or range).</summary>
    public bool StoppedByLegality;

    /// <summary>The attacker started grappling in the sequence (a maneuver, an Improved Grab): its remaining attacks are grapple actions (PHB p.156).</summary>
    public bool StartedGrapple;

    /// <summary>Rapid Shot was declared for this round (PHB p.99, D9).</summary>
    public bool RapidShotDeclared;

    /// <summary>A held charge's touch was spent on a square where nobody is (batch 17 step 8); the charge is still held.</summary>
    public bool TouchedNobody;

    /// <summary>The foes attacked at a square without being seen (batch 17 step 8), and whether an attack there hit. It is what the attacker itself knows.</summary>
    internal readonly Dictionary<CharacterController, bool> AttackedUnseen = new Dictionary<CharacterController, bool>();

    public CombatResult LastResult;
    public AttackSequenceStep LastStep;

    /// <summary>The sequence stopped to wait (a prompt, a counter-trip answer) and finishes as a coroutine.</summary>
    public bool Suspended;
    public bool Finished;

    /// <summary>The stages run, in order (AttackSequenceStepTests reads them).</summary>
    public readonly List<AttackSequenceStage> Stages = new List<AttackSequenceStage>();
}
