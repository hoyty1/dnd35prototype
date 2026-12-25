/// <summary>
/// The ids of the action catalog's entries (batch 13 step 3), one constant per combat action in scope. ActionCatalogTests
/// checks that each constant has exactly one entry.
/// </summary>
public static class ActionIds
{
    // Attacks (PHB p.139-141, p.143, p.154)
    public const string Attack = "attack";
    public const string FullAttack = "full-attack";
    public const string FlurryOfBlows = "flurry-of-blows";
    public const string Charge = "charge";
    public const string DeliverHeldCharge = "deliver-held-charge";
    public const string AttackWall = "attack-wall";
    /// <summary>Spring Attack: the attack action's melee attack with movement before and after it (PHB p.100; combat basics step 18, CMB-023).</summary>
    public const string SpringAttack = "spring-attack";
    /// <summary>Shot on the Run: the attack action's ranged attack with movement before and after it (PHB p.100; combat basics step 18, CMB-023).</summary>
    public const string ShotOnTheRun = "shot-on-the-run";
    /// <summary>Whirlwind Attack: a full attack of one melee attack at full BAB against each opponent within reach (PHB p.102; combat basics step 19, CMB-022).</summary>
    public const string WhirlwindAttack = "whirlwind-attack";
    /// <summary>Manyshot: two or more arrows on one attack roll at a foe within 30 ft. (PHB p.97; combat basics step 19, CMB-022).</summary>
    public const string Manyshot = "manyshot";

    // Maneuvers (PHB p.153-160); one per SpecialAttackType
    public const string Trip = "trip";
    public const string Disarm = "disarm";
    public const string Grapple = "grapple";
    public const string Sunder = "sunder";
    public const string BullRush = "bull-rush";
    public const string BullRushCharge = "bull-rush-charge";
    public const string Overrun = "overrun";
    public const string Feint = "feint";
    public const string CoupDeGrace = "coup-de-grace";
    public const string AidAnother = "aid-another";
    public const string WakeAlly = "wake-ally";
    public const string TurnUndead = "turn-undead";

    // Skill uses (PHB p.75-76)
    /// <summary>First aid: a DC 15 Heal check makes an adjacent dying creature stable (PHB p.75-76, p.145; combat basics step 12, CMB-224).</summary>
    public const string FirstAid = "first-aid";
    /// <summary>Groping for an unseen foe: a touch into each of two adjacent squares (DMG p.295; batch 17 step 9, CMB-303).</summary>
    public const string Grope = "grope";
    /// <summary>Looking, listening or smelling again (PHB p.79, p.83, MM p.314; batch 17 step 9, CMB-183). Variant "spot", "listen", "smell".</summary>
    public const string LookAgain = "look-again";

    // Defense
    public const string TotalDefense = "total-defense";

    // Magic and items
    public const string CastSpell = "cast-spell";
    public const string MaintainConcentration = "maintain-concentration";
    public const string DismissSummon = "dismiss-summon";
    public const string DirectSpellEffect = "direct-spell-effect";
    public const string UseItem = "use-item";
    public const string RetrieveItem = "retrieve-item";

    // Movement and posture (PHB p.143-144, p.311)
    public const string Move = "move";
    public const string Withdraw = "withdraw";
    public const string FiveFootStep = "five-foot-step";
    public const string Run = "run";
    /// <summary>The 5-foot move, as a full-round action, of a creature too slow for one square (PHB p.163; batch 17 step 4b).</summary>
    public const string MinimumMove = "minimum-move";
    public const string Crawl = "crawl";
    public const string StandUp = "stand-up";
    public const string DropProne = "drop-prone";
    /// <summary>Levitate's vertical move: up or down 5-20 ft. as a move action (PHB p.248; batch 16 step 6). Variant "+20", "-10".</summary>
    public const string LevitateMove = "levitate-move";

    // Class abilities
    public const string Smite = "smite";
    /// <summary>Stunning Fist: the free declaration before an unarmed attack (PHB p.101; combat basics step 19, CMB-022).</summary>
    public const string StunningFist = "stunning-fist";
    public const string LayOnHands = "lay-on-hands";
    public const string WildShape = "wild-shape";
    public const string BardicMusic = "bardic-music";
    public const string Rage = "rage";
    public const string DomainPower = "domain-power";

    // Equipment (PHB p.141-142, p.115, p.123)
    public const string Reload = "reload";
    public const string DrawWeapon = "draw-weapon";
    public const string SheatheWeapon = "sheathe-weapon";
    public const string ReadyShield = "ready-shield";
    public const string DonArmor = "don-armor";
    public const string PickUpItem = "pick-up-item";
    public const string DropItem = "drop-item";

    // Monster abilities (MM p.306-315); per creature
    public const string BreathWeapon = "breath-weapon";
    public const string Spittle = "spittle";
    public const string Engulf = "engulf";
    public const string RangedSpecial = "ranged-special";
    public const string Gaze = "gaze";
    // A sonic attack or fear ability used as a standard action (MM p.315; batch 16 step 18): the krenshar's scare, the
    // cloaker's moan (ActionContext.Variant picks its effect), the shadow mastiff's bay
    public const string SonicAttack = "sonic-attack";

    // Gaze stances (MM p.310; batch 16 step 13): any creature, against a gazer
    public const string GazeStance = "gaze-stance";

    // Turn order (PHB p.160)
    public const string Ready = "ready";
    public const string Delay = "delay";

    // Start/Complete Full-Round Action (PHB p.142; combat basics step 22): start a full-round action with a standard action
    public const string StartFullRound = "start-full-round";
}
