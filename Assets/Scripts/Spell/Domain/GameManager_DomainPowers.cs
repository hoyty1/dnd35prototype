using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// D&D 3.5e Domain Powers — activated abilities for cleric domains.
/// Implementation:
///   Strength: Enhancement bonus to STR (+CL) for 1 round, 1/day
///   Destruction: Smite — single melee attack at +4 attack, +cleric level damage, 1/day
///   Death: Death Touch — roll 1d6 per cleric level, target dies if roll >= current HP (no save), 1/day
///   Sun: Greater Turning — next turn undead at +2 effective level, +1d10 turning damage, 1/day
///   Travel: Freedom of Movement for 1 round per cleric level, 1/day (personal)
///   Plant: Rebuke/Command plant creatures (uses Turn Undead attempts pool)
///   Air/Earth/Fire/Water: Turn or rebuke elementals of matching subtype (uses Turn Undead attempts pool)
///     Good clerics turn/destroy; evil clerics rebuke/command.
/// </summary>
public partial class GameManager
{
    // ==================== VALIDATION ====================

    /// <summary>
    /// Check if a cleric can activate a specific domain power.
    /// </summary>
    public bool CanActivateDomainPower(CharacterController cleric, string domain, out string reason)
    {
        reason = "";

        if (cleric == null || cleric.Stats == null)
        {
            reason = "Invalid character";
            return false;
        }

        if (!cleric.Stats.IsCleric)
        {
            reason = "Must be a Cleric";
            return false;
        }

        if (cleric.Stats.ChosenDomains == null || !cleric.Stats.ChosenDomains.Contains(domain))
        {
            reason = $"Does not have {domain} domain";
            return false;
        }

        if (cleric.Stats.CurrentHP <= 0)
        {
            reason = "Character is dead or dying";
            return false;
        }

        switch (domain)
        {
            case "Strength":
                if (cleric.Stats.StrengthDomainUsesToday >= 1)
                {
                    reason = "Already used Feat of Strength today";
                    return false;
                }
                break;
            case "Destruction":
                if (cleric.Stats.DestructionDomainUsesToday >= 1)
                {
                    reason = "Already used Smite today";
                    return false;
                }
                break;
            case "Death":
                if (cleric.Stats.DeathDomainUsesToday >= 1)
                {
                    reason = "Already used Death Touch today";
                    return false;
                }
                break;
            case "Sun":
                if (cleric.Stats.SunDomainUsesToday >= 1)
                {
                    reason = "Already used Greater Turning today";
                    return false;
                }
                // Greater Turning still requires a Turn Undead attempt
                if (cleric.Stats.TurnUndeadAttemptsUsedToday >= cleric.Stats.MaxTurnUndeadAttemptsPerDay)
                {
                    reason = "No Turn Undead attempts remaining";
                    return false;
                }
                break;
            case "Travel":
                if (cleric.Stats.TravelDomainUsesToday >= 1)
                {
                    reason = "Already used Freedom of Movement today";
                    return false;
                }
                break;
            case "Plant":
                // Plant domain rebuke uses the Turn Undead attempts pool
                if (cleric.Stats.TurnUndeadAttemptsUsedToday >= cleric.Stats.MaxTurnUndeadAttemptsPerDay)
                {
                    reason = "No Turn Undead attempts remaining";
                    return false;
                }
                break;
            case "Luck":
                if (cleric.Stats.LuckDomainUsesToday >= 1)
                {
                    reason = "Already used Luck reroll today";
                    return false;
                }
                if (cleric.Stats.LuckRerollPending)
                {
                    reason = "Luck reroll is already armed";
                    return false;
                }
                break;
            case "Air":
            case "Earth":
            case "Fire":
            case "Water":
                // Elemental domains use the Turn Undead attempts pool
                if (cleric.Stats.TurnUndeadAttemptsUsedToday >= cleric.Stats.MaxTurnUndeadAttemptsPerDay)
                {
                    reason = "No Turn Undead attempts remaining";
                    return false;
                }
                break;
            default:
                reason = $"{domain} domain has no activated ability";
                return false;
        }

        return true;
    }

    /// <summary>
    /// Returns a list of domain powers available for activation by this character.
    /// </summary>
    public List<(string domain, string label)> GetAvailableDomainPowers(CharacterController cleric)
    {
        var result = new List<(string domain, string label)>();
        if (cleric == null || cleric.Stats == null || cleric.Stats.ChosenDomains == null)
            return result;

        foreach (string domain in cleric.Stats.ChosenDomains)
        {
            if (string.IsNullOrEmpty(domain)) continue;
            string reason;
            if (CanActivateDomainPower(cleric, domain, out reason))
            {
                switch (domain)
                {
                    case "Strength":
                        result.Add((domain, "Feat of Strength"));
                        break;
                    case "Destruction":
                        result.Add((domain, "Smite"));
                        break;
                    case "Death":
                        result.Add((domain, "Death Touch"));
                        break;
                    case "Sun":
                        result.Add((domain, "Greater Turning"));
                        break;
                    case "Travel":
                        result.Add((domain, "Freedom of Movement"));
                        break;
                    case "Plant":
                        result.Add((domain, "Rebuke Plants"));
                        break;
                    case "Luck":
                        result.Add((domain, "Luck Reroll"));
                        break;
                    case "Air":
                    case "Earth":
                    case "Fire":
                    case "Water":
                        result.Add((domain, GetElementalTurningLabel(cleric, domain)));
                        break;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Returns appropriate label for elemental turning based on cleric alignment.
    /// Good clerics turn; evil clerics rebuke; neutral clerics default to turn.
    /// </summary>
    private string GetElementalTurningLabel(CharacterController cleric, string domain)
    {
        bool isEvil = AlignmentHelper.IsEvil(cleric.Stats.CharacterAlignment);
        string action = isEvil ? "Rebuke" : "Turn";
        return $"{action} {domain} Creatures";
    }

    // ==================== ACTIVATION METHODS ====================

    /// <summary>
    /// Strength Domain: Feat of Strength — enhancement bonus to STR equal to cleric level for 1 round.
    /// D&D 3.5e: "You can perform a feat of strength as a supernatural ability. You gain an
    /// enhancement bonus to Strength equal to your cleric level. Activating the power is a free
    /// action, the power lasts 1 round, and it is usable once per day."
    /// </summary>
    public bool ActivateStrengthDomain(CharacterController cleric)
    {
        string reason;
        if (!CanActivateDomainPower(cleric, "Strength", out reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{cleric.Stats.CharacterName} cannot use Feat of Strength: {reason}."));
            return false;
        }

        int clericLevel = cleric.Stats.GetClassLevel("Cleric");
        int enhBonus = Mathf.Max(1, clericLevel);

        cleric.Stats.StrengthDomainUsesToday++;
        cleric.Stats.StrengthDomainBonusRounds = 1;

        // Apply enhancement bonus to STR (tracked as temporary bonus)
        // Enhancement bonuses don't stack with magic item enhancement bonuses to STR
        cleric.Stats.TemporarySTRBonus += enhBonus;

        var sb = new StringBuilder();
        sb.AppendLine($"<color=#FFD700>💪 {cleric.Stats.CharacterName} activates Feat of Strength!</color>");
        sb.AppendLine($"   Enhancement bonus to STR: +{enhBonus} for 1 round");
        sb.AppendLine($"   STR: {cleric.Stats.STR} (effective {cleric.Stats.STR + enhBonus})");
        CombatUI?.ShowCombatLog(sb.ToString().TrimEnd());
        return true;
    }

    /// <summary>
    /// Destruction Domain: Smite — single melee attack with +4 attack and +cleric level damage.
    /// D&D 3.5e: "Once per day, you may make a single melee attack with a +4 bonus on attack rolls
    /// and a bonus on damage rolls equal to your cleric level (if you hit). You must declare the
    /// smite before making the attack."
    /// </summary>
    public bool ActivateDestructionSmite(CharacterController cleric)
    {
        string reason;
        if (!CanActivateDomainPower(cleric, "Destruction", out reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{cleric.Stats.CharacterName} cannot use Smite: {reason}."));
            return false;
        }

        cleric.Stats.DestructionDomainUsesToday++;
        cleric.Stats.DestructionSmiteActive = true;

        CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("⚔️", $"{cleric.Stats.CharacterName} invokes Destruction Smite!"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"   Next melee attack: +4 attack, +{cleric.Stats.GetClassLevel("Cleric")} damage"));
        return true;
    }

    /// <summary>
    /// Death Domain: Death Touch — supernatural ability, melee touch attack.
    /// D&D 3.5e PHB: "You can use a death touch once per day. Your death touch is a supernatural ability
    /// that produces a death effect. You must succeed on a melee touch attack against a living creature
    /// (using the rules for touch spells). When you touch, roll 1d6 per cleric level you possess.
    /// If the total at least equals the creature's current hit points, it dies (no save)."
    /// 
    /// Key rules: 1d6 per cleric level (no cap), no damage on failure, no save,
    /// death effect (does not affect undead, constructs, or creatures immune to death effects).
    /// </summary>
    public bool ActivateDeathTouch(CharacterController cleric, CharacterController target)
    {
        string reason;
        if (!CanActivateDomainPower(cleric, "Death", out reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{cleric.Stats.CharacterName} cannot use Death Touch: {reason}."));
            return false;
        }

        if (target == null || target.Stats == null || target.Stats.CurrentHP <= 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"Invalid target for Death Touch."));
            return false;
        }

        // The touch is made against a living creature (PHB p.186): an undead or a construct is no target, refused before
        // anything is spent. A death ward does not make the target invalid; it only stops the death effect (below).
        if (!DeathTouchTargetValid(target, out string invalid))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"Death Touch cannot target {target.Stats.CharacterName} ({invalid})."));
            return false;
        }

        // A direct attack's gates, as every attack's (AttackLegality, batch 12 step 12): the resilient sphere, the charm
        // link, the Improved Grab hold bar, natural reach, and a ward save already failed. The executor checks the same
        // before any cost (DomainPowerActionExecutor.CanExecute); this keeps the core sound for any caller.
        Legality gate = AttackLegality.Check(cleric, target, DirectAttackKind.Touch, null, AttackLegalityChecks.All);
        if (!gate.Ok)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{cleric.Stats.CharacterName} cannot use Death Touch on {target.Stats.CharacterName}: {gate.Reason}."));
            return false;
        }

        // The standard action (a supernatural ability, PHB p.142), spent before the day's use so a creature without one
        // keeps the use.
        if (!cleric.CommitStandardAction())
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{cleric.Stats.CharacterName} cannot use Death Touch: standard action unavailable."));
            return false;
        }

        // A melee touch attack is an attack: the cleric's own Sanctuary and Hide from Undead end (PHB p.274, p.241), and the
        // target's ward rolls its one save now (WardSaveLedger, D6). A failed save loses the attempt and its standard action
        // but not the day's use, since the touch was never made (the delegated RAW reading of D6, 2026-10-28, for a ranged
        // special attack and a spell's slot, applied to the touch; batch 14 step 14 review).
        CombatFlowService.BreakProtectiveWardsOnAttack(cleric);
        if (AttackLegality.CommitWard(cleric, target, DirectAttackKind.Touch) == WardVerdict.Failed)
            return true;

        // Consume the ability
        cleric.Stats.DeathDomainUsesToday++;

        // Invisibility ends when the subject attacks any creature (PHB p.245; greater invisibility does not); the touch is
        // still made unseen if the target could not see the cleric just before (PHB p.151 Table 8-5; combat basics step 7).
        UnseenAttacker unseen = UnseenAttacker.Capture(cleric, target);
        cleric.BreakInvisibility("attack action", target);
        NoticeRules.Attacked(cleric);

        int clericLevel = cleric.Stats.GetClassLevel("Cleric");
        int numDice = Mathf.Max(1, clericLevel); // 1d6 per cleric level, no cap

        // Melee touch attack: the one touch attack roll (TouchAttackRules), then the concealment miss chance (PHB p.152) and
        // a blinking cleric's own 20% (PHB p.206; a supernatural ability, not a spell).
        int attackRoll = DiceRoller.D20();
        RecordMeleeAttackRoll(cleric, target); // "actually being attacked" (PHB p.140; ShootingIntoMeleeRules)
        int attackMod = DeathTouchAttackModifier(cleric, target, unseen);
        int attackTotal = attackRoll + attackMod;
        int targetTouchAC = DeathTouchArmorClass(cleric, target, unseen);
        bool hit = CombatCalculationService.IsHit(attackRoll, attackTotal, targetTouchAC);
        string concealment = string.Empty;
        if (hit && TouchAttackRules.NonspellTouchMissesAfterHit(cleric, target, false, out concealment))
            hit = false;

        var sb = new StringBuilder();
        sb.AppendLine($"<color=#8B008B>💀 {cleric.Stats.CharacterName} reaches out with Death Touch against {target.Stats.CharacterName}!</color>");
        sb.AppendLine($"   Melee Touch: d20({attackRoll})+{attackMod}={attackTotal}{PartyLog.Ac(target, $" vs Touch AC {targetTouchAC}")} → {(hit ? "HIT" : string.IsNullOrEmpty(concealment) ? "MISS" : "HIT" + concealment)}");

        if (!hit)
        {
            CombatUI?.ShowCombatLog(sb.ToString().TrimEnd());
            return true; // the touch was made (the use and the action are spent)
        }
        NoticeRules.OnStruck(target, cleric, ranged: false, this);

        // Death ward (PHB p.217): immune to magical death effects, and a supernatural ability is magical, so the touch lands
        // and has no effect (CRE-296 narrowed).
        if (DeathWardBlocks(target))
        {
            sb.AppendLine($"   {target.Stats.CharacterName} is protected by death ward: Death Touch has no effect.");
            CombatUI?.ShowCombatLog(sb.ToString().TrimEnd());
            return true;
        }

        // Roll 1d6 per cleric level
        int totalRoll = 0;
        var diceResults = new List<int>();
        for (int i = 0; i < numDice; i++)
        {
            int roll = DiceRoller.D6();
            diceResults.Add(roll);
            totalRoll += roll;
        }

        string diceStr = string.Join("+", diceResults);
        sb.AppendLine($"   Death Touch: {numDice}d6 = [{diceStr}] = {totalRoll}{PartyLog.Hp(target, $" vs {target.Stats.CurrentHP} HP")}");

        if (totalRoll >= target.Stats.CurrentHP)
        {
            // Instant death — no save
            int hpBefore = target.Stats.CurrentHP;
            target.Stats.CurrentHP = -10;
            sb.AppendLine($"<color=#FF0000>   {target.Stats.CharacterName} is slain! ({PartyLog.Hp(target, $"{totalRoll} ≥ {hpBefore} HP — ")}no save)</color>");
        }
        else
        {
            // Death Touch fails — no damage dealt per PHB
            sb.AppendLine($"   Death Touch fails{PartyLog.Hp(target, $" — {totalRoll} < {target.Stats.CurrentHP} HP")}. No effect.");
        }

        CombatUI?.ShowCombatLog(sb.ToString().TrimEnd());
        return true;
    }

    /// <summary>
    /// Whether <paramref name="target"/> is a creature the death touch may be made against (PHB p.186: "a living
    /// creature"): not an undead or a construct (neither is living, and both are immune to death effects, MM p.317,
    /// p.307). <paramref name="invalid"/> says why not. The touch's target rule, checked before any cost by the core and the
    /// domain-power entry (DomainPowerActionExecutor.CanExecute), so the PC's button and the AI share it.
    /// </summary>
    public static bool DeathTouchTargetValid(CharacterController target, out string invalid)
    {
        invalid = null;
        if (target == null || target.Stats == null)
        {
            invalid = "no creature";
            return false;
        }
        bool isUndead = SpellTargetingService.IsUndead(target);
        if (isUndead || SpellTargetingService.IsConstruct(target))
        {
            invalid = (isUndead ? "an undead" : "a construct") + " is not a living creature and is immune to death effects";
            return false;
        }
        return true;
    }

    /// <summary>
    /// Whether death ward (PHB p.217: immune to magical death effects) stops <paramref name="target"/>'s death from the
    /// touch (CRE-296). Read only after the touch hits: the use and the action are spent, and the touch has no effect.
    /// </summary>
    public static bool DeathWardBlocks(CharacterController target)
        => target != null && target.Stats != null && target.Stats.DeathWardActive;

    /// <summary>
    /// The death touch's melee touch attack modifier on <paramref name="target"/> (PHB p.186, "using the rules for touch
    /// spells"): the shared melee touch modifier (TouchAttackRules.Attack, CharacterController.GetManeuverTouchAttackModifierAgainst,
    /// the trip's and grapple's touch formula; combat basics step 7, CMB-172, CMB-081: BAB, Strength, size, the racial
    /// bonus against its kind, the typed attack bonuses, the condition terms such as shaken's -2 (PHB p.311), the prone
    /// attacker, higher ground, flanking, the helpless target and the unseen attacker). <paramref name="unseen"/>: the
    /// cleric's unseen state captured before the touch broke its invisibility (null reads it now). The one formula of the
    /// core and of the AI's estimate (TargetNumbers.TouchAttackModifier).
    /// </summary>
    public static int DeathTouchAttackModifier(CharacterController cleric, CharacterController target, UnseenAttacker? unseen = null)
        => cleric != null && cleric.Stats != null
            ? TouchAttackRules.Attack(cleric, cleric.Stats, target, target != null ? target.Stats : null, isRanged: false, unseen: unseen).Total
            : 0;

    /// <summary><paramref name="target"/>'s touch AC against <paramref name="cleric"/>'s death touch: the one per-attacker touch AC (TouchAttackRules.ArmorClass, CharacterController.GetManeuverTouchArmorClassAgainst; combat basics step 7, CMB-172).</summary>
    public static int DeathTouchArmorClass(CharacterController cleric, CharacterController target, UnseenAttacker? unseen = null)
        => target != null && target.Stats != null
            ? TouchAttackRules.ArmorClass(target, target.Stats, cleric, cleric != null ? cleric.Stats : null, isRanged: false, unseen).Total
            : 0;

    // ==================== AI CHOICE (batch 14 step 14) ====================

    /// <summary>The domains whose activated power the AI chooses (design choice C14): Strength, Destruction and Death.</summary>
    internal static readonly string[] AiChosenDomains = { "Strength", "Destruction", "Death" };

    /// <summary>Whether <paramref name="npc"/> is a cleric with one of <see cref="AiChosenDomains"/> whose power is left today.</summary>
    internal bool HasAiDomainPowerLeft(CharacterController npc)
    {
        if (npc == null || npc.Stats == null || !npc.Stats.IsCleric || npc.Stats.ChosenDomains == null)
            return false;
        for (int i = 0; i < AiChosenDomains.Length; i++)
            if (npc.Stats.ChosenDomains.Contains(AiChosenDomains[i]) && CanActivateDomainPower(npc, AiChosenDomains[i], out _))
                return true;
        return false;
    }

    /// <summary>
    /// The AI's domain power at <paramref name="site"/> (batch 14 step 14, batch 13's C5 leftover, D7, C14): the cleric's
    /// AIProfile.ChooseDomainPower (the default without a profile) on AIService.BuildDomainPowerContext, run through the
    /// domain-power entry with the domain as the Variant (RunAIActionNow; the executor the PC's button runs). After a feat
    /// of strength it asks once more, so a touch or a smite at the same site gets the bonus. Returns the power used (Death
    /// over the others: the touch took the standard action, and the caller makes no attack), or None. A creature that is
    /// not a cleric with Strength, Destruction or Death left returns at once, so no other creature's turn changes.
    /// </summary>
    public DND35.AI.DomainPowerChoice TryNPCDomainPowerForAI(CharacterController npc, DND35.AI.DomainPowerSite site, CharacterController target = null)
    {
        if (_aiService == null || CurrentPhase == TurnPhase.CombatOver || !HasAiDomainPowerLeft(npc))
            return DND35.AI.DomainPowerChoice.None;
        DND35.AI.DomainPowerChoice used = DND35.AI.DomainPowerChoice.None;
        for (int pass = 0; pass < 2; pass++)
        {
            DND35.AI.DomainPowerChoice choice = _aiService.ChooseDomainPowerForAI(npc, site, target, out ActionContext action);
            if (choice == DND35.AI.DomainPowerChoice.None || action == null)
                break;
            ActionOutcome outcome = RunAIActionNow(action);
            if (!outcome.Performed)
            {
                Debug.Log($"[AI][DomainPower] {npc.Stats.CharacterName}: {choice} refused ({outcome.Refusal.Reason})");
                break;
            }
            used = choice;
            if (choice != DND35.AI.DomainPowerChoice.Strength || CurrentPhase == TurnPhase.CombatOver || !npc.CanTakeTurnActions())
                break;
        }
        return used;
    }

    /// <summary>
    /// Sun Domain: Greater Turning — the next turn undead attempt is enhanced.
    /// D&D 3.5e: "Once per day, you can perform a greater turning against undead in place of
    /// a regular turning (or rebuking) attempt. Undead that would be turned are destroyed instead."
    /// 
    /// Implementation: spends the day's use and sets GreaterTurningActive; ActionCore_DomainPower then runs the turning
    /// core (ActionCore_TurnUndead) at once in the same action, which destroys every undead it would turn and clears the flag.
    /// </summary>
    public bool ActivateGreaterTurning(CharacterController cleric)
    {
        string reason;
        if (!CanActivateDomainPower(cleric, "Sun", out reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{cleric.Stats.CharacterName} cannot use Greater Turning: {reason}."));
            return false;
        }

        cleric.Stats.SunDomainUsesToday++;

        // Set flag for TurnUndeadSystem to pick up
        cleric.Stats.GreaterTurningActive = true;

        CombatUI?.ShowCombatLog(CombatLogHelper.Special("☀️", $"{cleric.Stats.CharacterName} channels the power of the Sun for Greater Turning!"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"   This turning destroys the undead it would turn (PHB p.188)."));
        return true;
    }

    /// <summary>
    /// Travel Domain: Freedom of Movement — personal, for 1 round per cleric level.
    /// D&D 3.5e: "You can act normally regardless of magical effects that impede movement as if
    /// you were affected by the spell freedom of movement. This is a supernatural ability that
    /// lasts a number of rounds equal to your cleric level. It is usable once per day."
    /// </summary>
    public bool ActivateTravelFreedom(CharacterController cleric)
    {
        string reason;
        if (!CanActivateDomainPower(cleric, "Travel", out reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{cleric.Stats.CharacterName} cannot use Freedom of Movement: {reason}."));
            return false;
        }

        int clericLevel = cleric.Stats.GetClassLevel("Cleric");
        int durationRounds = Mathf.Max(1, clericLevel);

        cleric.Stats.TravelDomainUsesToday++;
        cleric.Stats.TravelDomainFreedomRounds = durationRounds;

        // Freedom of Movement: immune to movement-impairing effects
        // This is checked in grapple, web, entangle, hold person, etc.
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"🗺️ {cleric.Stats.CharacterName} activates Freedom of Movement!"));
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"   Duration: {durationRounds} rounds. Immune to movement-impairing effects."));
        return true;
    }

    // ==================== ROUND TICK ====================

    /// <summary>
    /// Called at the start of each character's turn to tick down domain power durations.
    /// </summary>
    public void TickDomainPowerDurations(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return;

        // Strength Domain: tick down enhancement bonus
        if (character.Stats.StrengthDomainBonusRounds > 0)
        {
            character.Stats.StrengthDomainBonusRounds--;
            if (character.Stats.StrengthDomainBonusRounds <= 0)
            {
                int clericLevel = character.Stats.GetClassLevel("Cleric");
                character.Stats.TemporarySTRBonus -= Mathf.Max(1, clericLevel);
                if (character.Stats.TemporarySTRBonus < 0) character.Stats.TemporarySTRBonus = 0;
                CombatUI?.ShowCombatLog(CombatLogHelper.ConditionFaded("💪", character.Stats.CharacterName, "Feat of Strength"));
            }
        }

        // Travel Domain: tick down freedom of movement
        if (character.Stats.TravelDomainFreedomRounds > 0)
        {
            character.Stats.TravelDomainFreedomRounds--;
            if (character.Stats.TravelDomainFreedomRounds <= 0)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.ConditionFaded("🗺️", character.Stats.CharacterName, "Freedom of Movement"));
            }
        }
    }

    // ==================== DESTRUCTION SMITE HELPERS ====================

    /// <summary>
    /// Returns the smite attack bonus if Destruction Smite is active, else 0.
    /// Called by attack resolution code.
    /// </summary>
    public static int GetDestructionSmiteAttackBonus(CharacterController attacker)
    {
        if (attacker == null || attacker.Stats == null || !attacker.Stats.DestructionSmiteActive)
            return 0;
        return 4;
    }

    /// <summary>
    /// Returns the smite damage bonus if Destruction Smite is active, else 0.
    /// Called by attack resolution code.
    /// </summary>
    public static int GetDestructionSmiteDamageBonus(CharacterController attacker)
    {
        if (attacker == null || attacker.Stats == null || !attacker.Stats.DestructionSmiteActive)
            return 0;
        return Mathf.Max(1, attacker.Stats.GetClassLevel("Cleric"));
    }

    /// <summary>
    /// Consume the Destruction Smite after a melee attack resolves (hit or miss).
    /// </summary>
    public static void ConsumeDestructionSmite(CharacterController attacker)
    {
        if (attacker != null && attacker.Stats != null)
            attacker.Stats.DestructionSmiteActive = false;
    }

    // ==================== LUCK DOMAIN ====================

    /// <summary>
    /// Luck Domain: Arm the reroll — the next d20 roll (attack, save, skill check, ability check)
    /// will be rolled twice, taking the better result. Once per day.
    /// </summary>
    public bool ActivateLuckReroll(CharacterController cleric)
    {
        string reason;
        if (!CanActivateDomainPower(cleric, "Luck", out reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{cleric.Stats.CharacterName} cannot use Luck Reroll: {reason}."));
            return false;
        }

        cleric.Stats.LuckRerollPending = true;

        CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"🍀 {cleric.Stats.CharacterName} invokes the Luck domain — next d20 roll will be rerolled!"));
        return true;
    }

    /// <summary>
    /// Deactivate (disarm) Luck reroll without consuming the daily use.
    /// Called when the player toggles off or when combat ends with it still armed.
    /// </summary>
    public void DeactivateLuckReroll(CharacterController cleric)
    {
        if (cleric == null || cleric.Stats == null) return;

        if (cleric.Stats.LuckRerollPending)
        {
            cleric.Stats.LuckRerollPending = false;
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"🍀 {cleric.Stats.CharacterName} disarms the Luck reroll (not consumed)."));
        }
    }

    /// <summary>
    /// If a Luck reroll was triggered during the last d20 roll, emit the combat log and clear the flag.
    /// Call this after any d20 roll that may have triggered a reroll (attack, save, skill).
    /// </summary>
    public void LogLuckRerollIfTriggered(CharacterStats stats)
    {
        if (stats == null || !stats.LastLuckRerollTriggered) return;

        string usedLabel = stats.LastLuckRerollUsed == stats.LastLuckRerollOriginal ? "original" : "reroll";
        CombatUI?.ShowCombatLog(CombatLogHelper.Success("🍀", $"Luck reroll on {stats.LastLuckRerollContext}: original {stats.LastLuckRerollOriginal}, reroll {stats.LastLuckRerollSecond} → using {usedLabel} ({stats.LastLuckRerollUsed}). Luck domain power expended for today."));

        stats.LastLuckRerollTriggered = false;
    }

    // ==================== UI BUTTON HANDLER ====================

    /// <summary>
    /// The PC's Domain Power button. It disarms an armed Luck reroll (not consumed); otherwise it takes the first
    /// available power (a power chooser is CHR-060's fix) through the catalog's domain-power entry, the executor the AI
    /// can run too (DomainPowerActionExecutor, RunPlayerAction; batch 13 step 16, AI-054). Death Touch still only waits
    /// for a target no click delivers (CHR-060); Sun opens the turning preview, whose click runs the greater turning.
    /// </summary>
    public void OnDomainPowerButtonPressed()
    {
        CharacterController activePC = ActivePC;
        if (activePC == null || activePC.Stats == null)
            return;

        // Toggle off Luck reroll if it is currently armed
        if (activePC.Stats.LuckRerollPending)
        {
            DeactivateLuckReroll(activePC);
            return;
        }

        var powers = GetAvailableDomainPowers(activePC);
        if (powers.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{activePC.Stats.CharacterName} has no domain powers available."));
            return;
        }

        if (powers.Count > 1)
        {
            // Multiple powers: list them in the combat log and use the first available (CHR-060: no chooser yet).
            var sb = new StringBuilder();
            sb.AppendLine($"<color=#CC99FF>Domain Powers available for {activePC.Stats.CharacterName}:</color>");
            for (int i = 0; i < powers.Count; i++)
                sb.AppendLine($"  {i + 1}. {powers[i].label} ({powers[i].domain} domain)");
            sb.AppendLine("<color=#CC99FF>Activating: " + powers[0].label + "</color>");
            CombatUI?.ShowCombatLog(sb.ToString().TrimEnd());
        }

        string domain = powers[0].domain;
        switch (domain)
        {
            case DomainPowerActionExecutor.DeathVariant:
                // Death Touch needs a target: stored pending (CHR-060: no click resolves it yet).
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("💀", $"Select an adjacent target for Death Touch (click an enemy)."));
                _pendingDomainPower = "Death";
                _pendingDomainPowerCleric = activePC;
                return;
            case DomainPowerActionExecutor.SunVariant:
                // A greater turning replaces a turning attempt (PHB p.188): the turning preview, then the click.
                if (!CanUseTurnUndead(activePC, out string turnReason))
                {
                    CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{activePC.Stats.CharacterName} cannot use Greater Turning: {turnReason}."));
                    return;
                }
                EnterTurnUndeadTargeting(activePC, greaterTurning: true);
                return;
        }

        ActionContext ctx = ActionContext.For(ActionIds.DomainPower, activePC, ActorSource.Ui);
        ctx.Variant = domain;
        RunPlayerAction(ctx);
    }

    // Pending domain power state for targeted abilities
    private string _pendingDomainPower;
    private CharacterController _pendingDomainPowerCleric;

    /// <summary>
    /// Called when a target is selected for a domain power (e.g., Death Touch).
    /// </summary>
    public void ResolveDomainPowerOnTarget(CharacterController target)
    {
        if (_pendingDomainPower == "Death" && _pendingDomainPowerCleric != null)
        {
            // Through the catalog's domain-power entry (batch 13 step 16); still uncalled (CHR-060).
            ActionContext ctx = ActionContext.For(ActionIds.DomainPower, _pendingDomainPowerCleric, ActorSource.Ui, target);
            ctx.Variant = DomainPowerActionExecutor.DeathVariant;
            RunPlayerAction(ctx);
        }

        _pendingDomainPower = null;
        _pendingDomainPowerCleric = null;
    }

    // ==================== PLANT DOMAIN ====================

    /// <summary>
    /// Plant Domain: Rebuke/Command plant creatures.
    /// D&D 3.5e: "Rebuke or command plant creatures as an evil cleric rebukes or commands undead."
    /// Uses Turn Undead attempts pool. Checks for plant creatures in range.
    /// </summary>
    public bool ActivatePlantRebuke(CharacterController cleric)
    {
        string reason;
        if (!CanActivateDomainPower(cleric, "Plant", out reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{cleric.Stats.CharacterName} cannot use Rebuke Plants: {reason}."));
            return false;
        }

        // Consume standard action
        if (!cleric.CommitStandardAction())
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{cleric.Stats.CharacterName} cannot use Rebuke Plants: standard action unavailable."));
            return false;
        }

        cleric.Stats.TurnUndeadAttemptsUsedToday++;
        int attemptsRemaining = cleric.Stats.MaxTurnUndeadAttemptsPerDay - cleric.Stats.TurnUndeadAttemptsUsedToday;

        // Find plant creatures in 60ft range
        var plants = GetPlantCreaturesInRange(cleric, 12); // 60ft = 12 squares
        if (plants.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("🌿", $"{cleric.Stats.CharacterName} channels energy to rebuke plants, but none are in range."));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"   Remaining attempts today: {attemptsRemaining}"));
            return true; // the attempt and the action are spent
        }

        // Turning check (like evil cleric rebuke)
        int checkRoll = DiceRoller.D20();
        int checkTotal = checkRoll + cleric.Stats.CHAMod;
        int clericLevel = cleric.Stats.GetClassLevel("Cleric");
        int maxHD = GetMaxTurnableHD(checkTotal, clericLevel);

        // Turning damage: 2d6 + cleric level + CHA mod
        int turnDamageRoll = DiceRoller.D6() + DiceRoller.D6();
        int turnPoolHd = turnDamageRoll + clericLevel + cleric.Stats.CHAMod;
        if (turnPoolHd < 0) turnPoolHd = 0;

        var sb = new StringBuilder();
        sb.AppendLine($"<color=#228B22>🌿 {cleric.Stats.CharacterName} channels energy to rebuke plant creatures!</color>");
        sb.AppendLine($"   Rebuke Check: {PartyLog.Bonus(cleric, $"d20({checkRoll}) + CHA {CharacterStats.FormatMod(cleric.Stats.CHAMod)} = ")}{checkTotal} → affects plants up to {maxHD} HD");
        sb.AppendLine($"   Rebuke Pool: {PartyLog.Bonus(cleric, $"2d6({turnDamageRoll}) + level {clericLevel} + CHA {CharacterStats.FormatMod(cleric.Stats.CHAMod)} = ")}{turnPoolHd} total HD");

        // Apply rebuke to plants (by HD, lowest first)
        plants.Sort((a, b) => a.Stats.GetHitDice().CompareTo(b.Stats.GetHitDice()));
        int hdUsed = 0;
        int rebuked = 0;
        foreach (var plant in plants)
        {
            int plantHD = plant.Stats.GetHitDice();
            if (plantHD > maxHD)
            {
                sb.AppendLine($"   {plant.Stats.CharacterName}{PartyLog.Hd(plant, $" ({plantHD} HD)")} is too powerful to rebuke.");
                continue;
            }
            if (hdUsed + plantHD > turnPoolHd)
            {
                sb.AppendLine($"   Insufficient HD pool for {plant.Stats.CharacterName}{PartyLog.Hd(plant, $" ({plantHD} HD)")}.");
                break;
            }
            hdUsed += plantHD;
            rebuked++;

            // Rebuke: plant cowers for 10 rounds (like evil rebuke of undead)
            sb.AppendLine($"<color=#00CC00>   {plant.Stats.CharacterName}{PartyLog.Hd(plant, $" ({plantHD} HD)")} is rebuked! (Cowers for 10 rounds)</color>");
            // Apply cowering condition via the standard condition system
            plant.ApplyCondition(CombatConditionType.Cowering, 10, cleric.Stats.CharacterName);
        }

        if (rebuked == 0)
            sb.AppendLine("   No plant creatures were affected.");

        sb.AppendLine($"   Remaining attempts today: {attemptsRemaining}");
        CombatUI?.ShowCombatLog(sb.ToString().TrimEnd());
        return true;
    }

    /// <summary>
    /// Find plant creatures within range (in grid squares).
    /// </summary>
    private List<CharacterController> GetPlantCreaturesInRange(CharacterController turner, int rangeSquares)
    {
        var result = new List<CharacterController>();
        if (turner == null) return result;

        Vector2Int turnerPos = turner.GridPosition;
        var allCharacters = GetAllCharacters();
        if (allCharacters == null) return result;

        foreach (var character in allCharacters)
        {
            if (character == turner || character == null || character.Stats == null)
                continue;
            if (character.Stats.CurrentHP <= 0)
                continue;
            if (!IsPlantCreature(character))
                continue;

            // The turner's square to the creature's anchor square (Chebyshev, as before on the ground), with DR10's vertical
            // term across heights (batch 16 step 4; the anchor and the count are SPL-355).
            int dist = VerticalGeometry.AnchorToCellDistanceSquares(character, turnerPos, turner.ElevationFeet, chebyshev: true);
            if (dist <= rangeSquares)
                result.Add(character);
        }

        return result;
    }

    /// <summary>
    /// Check if a character is a plant creature.
    /// </summary>
    public static bool IsPlantCreature(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return false;
        if (character.Stats.CreatureType == "Plant")
            return true;
        if (character.Stats.CreatureTags != null && character.Stats.CreatureTags.Contains("Plant"))
            return true;
        return false;
    }

    /// <summary>
    /// Get the maximum HD of creature that can be affected by a turning check result.
    /// D&D 3.5e Table 8-16: Turning Undead.
    /// </summary>
    private int GetMaxTurnableHD(int checkTotal, int turnerLevel)
    {
        // Simplified version of the Turn Undead table
        if (checkTotal <= 0) return turnerLevel - 4;
        if (checkTotal <= 3) return turnerLevel - 3;
        if (checkTotal <= 6) return turnerLevel - 2;
        if (checkTotal <= 9) return turnerLevel - 1;
        if (checkTotal <= 12) return turnerLevel;
        if (checkTotal <= 15) return turnerLevel + 1;
        if (checkTotal <= 18) return turnerLevel + 2;
        if (checkTotal <= 21) return turnerLevel + 3;
        return turnerLevel + 4;
    }

    // ==================== ELEMENTAL DOMAIN TURNING ====================

    /// <summary>
    /// Air/Earth/Fire/Water Domain: Turn or rebuke elementals of the matching subtype.
    /// D&D 3.5e PHB:
    ///   "Turn or destroy [element] creatures as a good cleric turns undead.
    ///    Rebuke, command, or bolster [element] creatures as an evil cleric rebukes undead."
    /// Uses the Turn Undead attempts pool. Good clerics turn (destroy on 2x HD or less);
    /// evil clerics rebuke (command on 2x HD or less). Neutral clerics default to turning.
    /// </summary>
    public bool ActivateElementalTurning(CharacterController cleric, string domain)
    {
        string reason;
        if (!CanActivateDomainPower(cleric, domain, out reason))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{cleric.Stats.CharacterName} cannot use {domain} domain power: {reason}."));
            return false;
        }

        // Consume standard action
        if (!cleric.CommitStandardAction())
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{cleric.Stats.CharacterName} cannot use {domain} domain power: standard action unavailable."));
            return false;
        }

        bool isEvil = AlignmentHelper.IsEvil(cleric.Stats.CharacterAlignment);
        string actionVerb = isEvil ? "rebuke" : "turn";
        string actionVerbCap = isEvil ? "Rebuke" : "Turn";
        string elementalSubtype = domain; // "Air", "Earth", "Fire", "Water"

        cleric.Stats.TurnUndeadAttemptsUsedToday++;
        int attemptsRemaining = cleric.Stats.MaxTurnUndeadAttemptsPerDay - cleric.Stats.TurnUndeadAttemptsUsedToday;

        // Find matching elemental creatures in 60ft range
        var elementals = GetElementalCreaturesInRange(cleric, 12, elementalSubtype); // 60ft = 12 squares
        if (elementals.Count == 0)
        {
            string emoji = GetElementalEmoji(domain);
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{emoji} {cleric.Stats.CharacterName} channels energy to {actionVerb} {domain.ToLower()} creatures, but none are in range."));
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"   Remaining attempts today: {attemptsRemaining}"));
            return true; // the attempt and the action are spent
        }

        // Turning check: d20 + CHA mod
        int checkRoll = DiceRoller.D20();
        int checkTotal = checkRoll + cleric.Stats.CHAMod;
        int clericLevel = cleric.Stats.GetClassLevel("Cleric");
        int maxHD = GetMaxTurnableHD(checkTotal, clericLevel);

        // Turning damage: 2d6 + cleric level + CHA mod
        int turnDamageRoll = DiceRoller.D6() + DiceRoller.D6();
        int turnPoolHd = turnDamageRoll + clericLevel + cleric.Stats.CHAMod;
        if (turnPoolHd < 0) turnPoolHd = 0;

        string emoji2 = GetElementalEmoji(domain);
        string color = GetElementalColor(domain);
        var sb = new StringBuilder();
        sb.AppendLine($"<color={color}>{emoji2} {cleric.Stats.CharacterName} channels energy to {actionVerb} {domain.ToLower()} creatures!</color>");
        sb.AppendLine($"   {actionVerbCap} Check: {PartyLog.Bonus(cleric, $"d20({checkRoll}) + CHA {CharacterStats.FormatMod(cleric.Stats.CHAMod)} = ")}{checkTotal} → affects creatures up to {maxHD} HD");
        sb.AppendLine($"   {actionVerbCap} Pool: {PartyLog.Bonus(cleric, $"2d6({turnDamageRoll}) + level {clericLevel} + CHA {CharacterStats.FormatMod(cleric.Stats.CHAMod)} = ")}{turnPoolHd} total HD");

        // Apply turning/rebuking to elementals (by HD, lowest first)
        elementals.Sort((a, b) => a.Stats.GetHitDice().CompareTo(b.Stats.GetHitDice()));
        int hdUsed = 0;
        int affected = 0;
        foreach (var elemental in elementals)
        {
            int elemHD = elemental.Stats.GetHitDice();
            if (elemHD > maxHD)
            {
                sb.AppendLine($"   {elemental.Stats.CharacterName}{PartyLog.Hd(elemental, $" ({elemHD} HD)")} is too powerful to {actionVerb}.");
                continue;
            }
            if (hdUsed + elemHD > turnPoolHd)
            {
                sb.AppendLine($"   Insufficient HD pool for {elemental.Stats.CharacterName}{PartyLog.Hd(elemental, $" ({elemHD} HD)")}.");
                break;
            }
            hdUsed += elemHD;
            affected++;

            if (isEvil)
            {
                // Rebuke: creature cowers for 10 rounds
                // Command: if HD <= clericLevel / 2, creature is commanded instead
                if (elemHD <= clericLevel / 2)
                {
                    sb.AppendLine($"<color={color}>   {elemental.Stats.CharacterName}{PartyLog.Hd(elemental, $" ({elemHD} HD)")} is commanded! (Under cleric's control)</color>");
                    // With the cleric as the tracked source, so the combat end sees who commands it (CORE-038).
                    if (_conditionService != null)
                        ApplyCondition(elemental, CombatConditionType.Commanded, 100, source: cleric,
                            sourceNameOverride: cleric.Stats.CharacterName, sourceCategory: "Domain");
                    else
                        elemental.ApplyCondition(CombatConditionType.Commanded, 100, cleric.Stats.CharacterName);
                }
                else
                {
                    sb.AppendLine($"<color={color}>   {elemental.Stats.CharacterName}{PartyLog.Hd(elemental, $" ({elemHD} HD)")} is rebuked! (Cowers for 10 rounds)</color>");
                    elemental.ApplyCondition(CombatConditionType.Cowering, 10, cleric.Stats.CharacterName);
                }
            }
            else
            {
                // Turn: creature flees for 10 rounds
                // Destroy: if HD <= clericLevel / 2, creature is destroyed instead
                if (elemHD <= clericLevel / 2)
                {
                    int hpBefore = elemental.Stats.CurrentHP;
                    elemental.Stats.CurrentHP = -10;
                    sb.AppendLine($"<color=#FF0000>   {elemental.Stats.CharacterName}{PartyLog.Hd(elemental, $" ({elemHD} HD)")} is destroyed!{PartyLog.Hp(elemental, $" ({hpBefore} HP → -10)")}</color>");
                }
                else
                {
                    sb.AppendLine($"<color={color}>   {elemental.Stats.CharacterName}{PartyLog.Hd(elemental, $" ({elemHD} HD)")} is turned! (Flees for 10 rounds)</color>");
                    elemental.ApplyCondition(CombatConditionType.Turned, 10, cleric.Stats.CharacterName);
                }
            }
        }

        if (affected == 0)
            sb.AppendLine($"   No {domain.ToLower()} creatures were affected.");

        sb.AppendLine($"   Remaining attempts today: {attemptsRemaining}");
        CombatUI?.ShowCombatLog(sb.ToString().TrimEnd());
        return true;
    }

    /// <summary>
    /// Find elemental creatures of a specific subtype within range (in grid squares).
    /// Matches creatures with CreatureType "Elemental" AND the matching subtype tag in CreatureTags.
    /// </summary>
    private List<CharacterController> GetElementalCreaturesInRange(CharacterController turner, int rangeSquares, string elementalSubtype)
    {
        var result = new List<CharacterController>();
        if (turner == null) return result;

        Vector2Int turnerPos = turner.GridPosition;
        var allCharacters = GetAllCharacters();
        if (allCharacters == null) return result;

        foreach (var character in allCharacters)
        {
            if (character == turner || character == null || character.Stats == null)
                continue;
            if (character.Stats.CurrentHP <= 0)
                continue;
            if (!IsElementalOfSubtype(character, elementalSubtype))
                continue;

            // The turner's square to the creature's anchor square (Chebyshev, as before on the ground), with DR10's vertical
            // term across heights (batch 16 step 4; the anchor and the count are SPL-355).
            int dist = VerticalGeometry.AnchorToCellDistanceSquares(character, turnerPos, turner.ElevationFeet, chebyshev: true);
            if (dist <= rangeSquares)
                result.Add(character);
        }

        return result;
    }

    /// <summary>
    /// Check if a character is an elemental creature of the specified subtype.
    /// Checks for CreatureType "Elemental" with the subtype in CreatureTags,
    /// or a CreatureType that directly matches (e.g., "Air Elemental").
    /// </summary>
    public static bool IsElementalOfSubtype(CharacterController character, string subtype)
    {
        if (character == null || character.Stats == null || string.IsNullOrEmpty(subtype))
            return false;

        string creatureType = character.Stats.CreatureType ?? "";

        // Direct match: CreatureType is "Elemental" and has subtype tag
        if (creatureType == "Elemental")
        {
            if (character.Stats.CreatureTags != null && character.Stats.CreatureTags.Contains(subtype))
                return true;
        }

        // Also match compound type like "Air Elemental", "Fire Elemental", etc.
        if (creatureType.Equals($"{subtype} Elemental", System.StringComparison.OrdinalIgnoreCase))
            return true;

        // Check tags for both "Elemental" type and subtype
        if (character.Stats.CreatureTags != null)
        {
            bool hasElementalTag = character.Stats.CreatureTags.Contains("Elemental");
            bool hasSubtypeTag = character.Stats.CreatureTags.Contains(subtype);
            if (hasElementalTag && hasSubtypeTag)
                return true;
        }

        return false;
    }

    /// <summary>Get a thematic emoji for an elemental domain.</summary>
    private static string GetElementalEmoji(string domain)
    {
        switch (domain)
        {
            case "Air":   return "🌪️";
            case "Earth": return "🪨";
            case "Fire":  return "🔥";
            case "Water": return "🌊";
            default:      return "✨";
        }
    }

    /// <summary>Get a thematic color for an elemental domain's combat log messages.</summary>
    private static string GetElementalColor(string domain)
    {
        switch (domain)
        {
            case "Air":   return "#87CEEB"; // sky blue
            case "Earth": return "#CD853F"; // peru/brown
            case "Fire":  return "#FF6347"; // tomato red
            case "Water": return "#4169E1"; // royal blue
            default:      return "#FFFFFF";
        }
    }
}
