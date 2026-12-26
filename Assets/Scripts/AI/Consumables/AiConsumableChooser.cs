using System.Collections.Generic;
using System.Globalization;
using DND35.AI.Knowledge;
using DND35.AI.Personality;
using DND35.AI.Profiles;
using DND35.AI.Valuation;
using UnityEngine;

/// <summary>What an AI consumable choice does (batch 15 step 15, DC4).</summary>
public enum AiConsumableUse
{
    /// <summary>The creature drinks a healing potion itself (a standard action that provokes, DMG p.229).</summary>
    Drink,
    /// <summary>It gives a healing potion to an adjacent unconscious ally (a full-round action, DMG p.229, that provokes by the delegated RAW reading of 2026-10-29, D7).</summary>
    Administer
}

/// <summary>
/// One AI consumable choice (<see cref="AiConsumableChooser"/>): the pack item, its slot, the recipient and the values the
/// choice weighed, all in expected hit points (the scale of AttackValue).
/// </summary>
public sealed class AiConsumableChoice
{
    public AiConsumableUse Use;
    public ItemData Item;
    public int InventoryIndex = -1;
    /// <summary>The creature the potion is for: the user itself (a drink) or the unconscious ally (an administer).</summary>
    public CharacterController Recipient;
    /// <summary>The expected healing the recipient can take (capped at the hit points it lacks).</summary>
    public float Healing;
    /// <summary>The attacks of opportunity the use provokes, in expected hit points, priced by the traits (<see cref="AiConsumableChooser.AoOHitPointCost"/>).</summary>
    public float AoOCost;
    /// <summary>The best attack the user gives up this turn (AIService.AttackValueThisTurn); 0 for an administer.</summary>
    public float AttackValue;
    /// <summary>
    /// The best castable spell the use was weighed against, in expected hit points (AIService.BestSpellValueThisTurn: the
    /// spell's outcome terms on batch 15 step 12's scale, without the profile's preference terms; batch 15 follow-up,
    /// AI-101), and its name; 0 and null when no spell was weighed (none castable, or the drink had already lost to the
    /// attack). An administer carries the spell that kept the user from drinking, when one did.
    /// </summary>
    public float SpellValue;
    public string SpellName;
    public string Reason;

    /// <summary>The healing net of the attacks of opportunity.</summary>
    public float Net => Healing - AoOCost;

    /// <summary>The variant of the use-item entry (ItemUseRules.VariantAdminister for an administer).</summary>
    public string Variant => Use == AiConsumableUse.Administer ? ItemUseRules.VariantAdminister : null;
}

/// <summary>
/// The AI's choice of a consumable (batch 15 step 15, docs/designs/npc_spellcasting_batch15.md DC4, R11, R13, Q6 default;
/// it replaces the unused AIConsumableManager). It picks; the use itself is batch 13's use-item entry
/// (UseItemActionExecutor, GameManager.ActionCore_UseItem), which the PC's Use Item button runs too, so every cost,
/// provocation and refusal is the shared rule's (PCs and NPCs follow one rule, owner 2026-10-07).
/// <para>Drink (DC4): the creature is at or below 40% of its maximum hit points (<see cref="DrinkThresholdFraction"/>,
/// fixed, Q6 default), has no castable spell that cures it (HealerAIProfile.CastableCures, CastableUndeadHeals), can
/// handle items at all (GameManager.ItemManipulationConditionRefusal: not pinned, not in a wild shape, not incorporeal,
/// DMG p.229, p.295), the use-item entry is legal now, and its best healing potion's expected healing, net of the
/// attacks of opportunity the drink provokes (<see cref="AoOHitPointCost"/>), is worth more than the best attack it can
/// make this turn (AIService.AttackValueThisTurn) and more than its best castable spell this turn
/// (AIService.BestSpellValueThisTurn: the spell the routine's cast step would try first, valued by its outcome terms on
/// batch 15 step 12's expected-hit-point scale, SpellScoreTerms.OutcomeValue; batch 15 follow-up, AI-101: a caster in
/// danger casts its escape rather than drink). The spell list is scored only when the drink beats the attack.</para>
/// <para>Administer (DC4): only to an unconscious, not dead ally beside the user, only when the user has no castable cure,
/// and only when the potion's healing net of the attacks of opportunity is above 0, and above the spell that kept the
/// user from drinking this turn when one did (AI-101 review). A stored potion is retrieved first (a move action), so the
/// full-round administer follows on a later turn.</para>
/// <para>A potion that would harm or not help its recipient (a cure on an undead or a construct, PHB p.215; R11) is no
/// candidate. Scrolls and wands are step 16's (AI-009). No per-creature state is kept: every answer is read from the
/// creature and the field now. Pure: no dice, no log, no state change.</para>
/// </summary>
public static class AiConsumableChooser
{
    /// <summary>
    /// The value of <paramref name="self"/>'s best castable spell this turn in expected hit points (0 with none) and its
    /// name (null with none): the probe AIService.ExecuteNPCTurnBody passes (AIService.BestSpellValueThisTurn; AI-101).
    /// </summary>
    public delegate float BestSpellProbe(CharacterController self, out string spellName);

    /// <summary>DC4 and Q6 (default 2026-11-16): the hit-point fraction at or below which a creature drinks.</summary>
    public const float DrinkThresholdFraction = 0.4f;

    // ── The rules' reads ────────────────────────────────────────────────

    /// <summary>
    /// True when <paramref name="stats"/> is at or below 40% of its maximum hit points (DC4): current * 5 at most
    /// maximum * 2, in whole numbers.
    /// </summary>
    public static bool AtOrBelowThreshold(CharacterStats stats)
        => stats != null && stats.TotalMaxHP > 0 && stats.CurrentHP * 5 <= stats.TotalMaxHP * 2;

    /// <summary>
    /// True when <paramref name="item"/> is a potion or oil (ItemUseRules.KindOf: not a scroll, wand, staff or activated
    /// item) that restores hit points: a HealHP potion, a legacy flat-heal potion, or the potion of a spell that cures
    /// hit points (SpellDiceRules.CuresHitPoints).
    /// </summary>
    public static bool IsHealingPotion(ItemData item)
    {
        if (item == null || !item.IsConsumable || ItemUseRules.KindOf(item) != ItemUseKind.Potion)
            return false;
        if (item.ConsumableEffect == ConsumableEffectType.HealHP)
            return (item.HealDiceCount > 0 && item.HealDiceSides > 0) || item.HealAmount > 0;
        if (item.ConsumableEffect == ConsumableEffectType.SpellEffect)
            return SpellDiceRules.CuresHitPoints(SpellOf(item));
        return item.HealAmount > 0;
    }

    /// <summary>
    /// The average healing of <paramref name="item"/> on <paramref name="recipient"/> (DMG p.229: a potion works at its
    /// own caster level; a HealHP potion's dice, a spell potion's dice at that level, SpellDiceRules.Healing): 0 when it
    /// is no healing potion, or when its positive energy would harm (an undead) or not help (a construct) the recipient
    /// (PHB p.215; R11). Not capped at the hit points the recipient lacks (<see cref="UsefulHealing"/>).
    /// </summary>
    public static float ExpectedHealing(ItemData item, CharacterStats recipient)
    {
        if (!IsHealingPotion(item))
            return 0f;
        SpellData spell = SpellOf(item);
        bool positive = spell == null || spell.Energy == SpellEnergy.Positive;
        if (positive && recipient != null && SpellDiceRules.PositiveEnergyOutcome(recipient) != SpellEnergyOutcome.Normal)
            return 0f;
        if (item.ConsumableEffect == ConsumableEffectType.HealHP)
        {
            if (item.HealDiceCount > 0 && item.HealDiceSides > 0)
                return Mathf.Max(0f, item.HealDiceCount * (item.HealDiceSides + 1) * 0.5f + item.HealBonus);
            return Mathf.Max(0, item.HealAmount);
        }
        if (item.ConsumableEffect == ConsumableEffectType.SpellEffect && spell != null)
            return Mathf.Max(0f, SpellDiceRules.Healing(spell, Mathf.Max(1, item.ConsumableMinimumCasterLevel)).Average);
        return Mathf.Max(0, item.HealAmount);
    }

    /// <summary>
    /// The expected healing <paramref name="recipient"/> can take: <see cref="ExpectedHealing"/>, at most the hit points it
    /// lacks plus its nonlethal damage, since healing also removes nonlethal damage (PHB p.146; the game's
    /// CharacterStats.HealDamage removes it first, CHR-011), so a creature knocked out by nonlethal damage alone is helped.
    /// </summary>
    public static float UsefulHealing(ItemData item, CharacterStats recipient)
    {
        float expected = ExpectedHealing(item, recipient);
        if (recipient == null || expected <= 0f)
            return expected;
        int lacking = Mathf.Max(0, recipient.TotalMaxHP - recipient.CurrentHP) + Mathf.Max(0, recipient.NonlethalDamage);
        return Mathf.Min(expected, lacking);
    }

    /// <summary>
    /// The pack slot of <paramref name="holder"/>'s best healing potion for <paramref name="recipient"/>, or -1: the most
    /// useful healing; on a tie the smaller potion (less healing wasted), then the earlier slot. <paramref name="useful"/>
    /// gets its <see cref="UsefulHealing"/>. The charmed creature's potion for its charmer reads it too
    /// (CharmedBehaviorController.AdministerHealingPotion).
    /// </summary>
    public static int BestHealingPotion(CharacterController holder, CharacterStats recipient, out float useful)
    {
        useful = 0f;
        Inventory inv = holder != null && holder.InventoryComp != null ? holder.InventoryComp.CharacterInventory : null;
        if (inv == null || inv.GeneralSlots == null || recipient == null)
            return -1;
        int best = -1;
        float bestExpected = 0f;
        for (int i = 0; i < inv.GeneralSlots.Length; i++)
        {
            ItemData item = inv.GeneralSlots[i];
            float u = UsefulHealing(item, recipient);
            if (u <= 0f)
                continue;
            float e = ExpectedHealing(item, recipient);
            if (best < 0 || u > useful + 0.0001f || (Mathf.Abs(u - useful) <= 0.0001f && e < bestExpected - 0.0001f))
            {
                best = i;
                useful = u;
                bestExpected = e;
            }
        }
        return best;
    }

    /// <summary>
    /// The attacks of opportunity a use provokes, in expected hit points (DC4: "net of AoOCost"): each provoker's expected
    /// damage of one attack on the user (<paramref name="provokerDamage"/>, AttackValue.ExpectedSingleAttackDamage against
    /// its AC after its mitigation) times <paramref name="price"/> / AiBlend.AoOForCeiling, where the price is batch 14's
    /// per-provoker price (AiBlend.AoOCost: the Role's 2, or 1000 when it avoids attacks of opportunity, voted on by the
    /// traits). So a neutral price counts the expected damage itself, Against (6) three times it, Insist (0) nothing, and
    /// a Forbid (1000 or more) is a flat 1000 whenever anyone threatens. 0 with no provoker. Pure.
    /// </summary>
    public static float AoOHitPointCost(float price, IList<float> provokerDamage)
    {
        if (provokerDamage == null || provokerDamage.Count == 0)
            return 0f;
        if (price >= AiBlend.AoOForbidPrice)
            return AiBlend.AoOForbidPrice;
        if (price <= 0f)
            return 0f;
        float total = 0f;
        for (int i = 0; i < provokerDamage.Count; i++)
            total += Mathf.Max(0f, provokerDamage[i]);
        return total * price / AiBlend.AoOForCeiling;
    }

    /// <summary>DC4's drink test with no spell weighed (the overload below with no spell name).</summary>
    public static bool DrinkBeats(bool atThreshold, bool hasCastableSelfHeal, string itemRefusal, float usefulHealing, float aooCost,
        float attackValue, out string why)
        => DrinkBeats(atThreshold, hasCastableSelfHeal, itemRefusal, usefulHealing, aooCost, attackValue, 0f, null, out why);

    /// <summary>
    /// DC4's drink test on its numbers: at or below the threshold, no castable self-heal, nothing bars item use, and the
    /// healing net of the attacks of opportunity above the best attack this turn and, when <paramref name="spellName"/> is
    /// not null, above the best castable spell this turn (<paramref name="spellValue"/>; batch 15 follow-up, AI-101). A tie
    /// keeps the attack or the spell. <paramref name="why"/> names the first failed condition, or the comparison with the
    /// spell it was weighed against. Pure.
    /// </summary>
    public static bool DrinkBeats(bool atThreshold, bool hasCastableSelfHeal, string itemRefusal, float usefulHealing, float aooCost,
        float attackValue, float spellValue, string spellName, out string why)
    {
        if (!atThreshold)
        {
            why = "above 40% of maximum hit points";
            return false;
        }
        if (hasCastableSelfHeal)
        {
            why = "a castable spell cures it";
            return false;
        }
        if (itemRefusal != null)
        {
            why = itemRefusal;
            return false;
        }
        if (usefulHealing <= 0f)
        {
            why = "no potion heals it";
            return false;
        }
        float net = usefulHealing - aooCost;
        why = "heal " + F(usefulHealing) + " - AoO " + F(aooCost) + " = " + F(net) + (net > attackValue ? " > " : " <= ") + "attack " + F(attackValue);
        if (spellName != null)
            why += (net > spellValue ? ", > " : ", <= ") + "spell " + spellName + " " + F(spellValue);
        return net > attackValue && (spellName == null || net > spellValue);
    }

    /// <summary>
    /// DC4's administer test on its numbers: the patient is unconscious and beside the user, the user has no castable cure,
    /// nothing bars item use, and the healing net of the attacks of opportunity is above 0. Pure.
    /// </summary>
    public static bool AdministerAllowed(bool patientUnconsciousAndAdjacent, bool hasCastableCure, string itemRefusal, float usefulHealing,
        float aooCost, out string why)
        => AdministerAllowed(patientUnconsciousAndAdjacent, hasCastableCure, itemRefusal, usefulHealing, aooCost, 0f, null, out why);

    /// <summary>
    /// DC4's administer test with a spell to beat: as the overload above, and when <paramref name="spellName"/> is not null
    /// the healing net of the attacks of opportunity must also be above <paramref name="spellValue"/>, the best castable
    /// spell that already kept the user from drinking this turn (batch 15 follow-up, AI-101: a creature that judged its
    /// spell worth more than its own drink does not spend the turn on a weaker administer instead). A tie keeps the spell.
    /// Pure.
    /// </summary>
    public static bool AdministerAllowed(bool patientUnconsciousAndAdjacent, bool hasCastableCure, string itemRefusal, float usefulHealing,
        float aooCost, float spellValue, string spellName, out string why)
    {
        if (!patientUnconsciousAndAdjacent)
        {
            why = "no unconscious ally beside it";
            return false;
        }
        if (hasCastableCure)
        {
            why = "a castable spell cures the ally";
            return false;
        }
        if (itemRefusal != null)
        {
            why = itemRefusal;
            return false;
        }
        float net = usefulHealing - aooCost;
        why = "heal " + F(usefulHealing) + " - AoO " + F(aooCost) + " = " + F(net);
        if (spellName != null)
            why += (net > spellValue ? " > " : " <= ") + "spell " + spellName + " " + F(spellValue);
        return usefulHealing > 0f && net > 0f && (spellName == null || net > spellValue);
    }

    // ── The creature's choice ───────────────────────────────────────────

    /// <summary>
    /// The AI's consumable this turn for <paramref name="self"/>, or null: a drink first (DC4), else an administer to an
    /// adjacent unconscious ally. <paramref name="all"/> is whom the creature knows of (null: KnowledgeService.KnownTo).
    /// <paramref name="bestSpell"/> values its best castable spell this turn (AIService.BestSpellValueThisTurn; null weighs
    /// no spell). <paramref name="why"/> says why nothing was chosen, or what was. Pure (the probe only scores).
    /// </summary>
    public static AiConsumableChoice Choose(CharacterController self, GameManager gm, List<CharacterController> all, out string why,
        BestSpellProbe bestSpell = null)
    {
        why = "no creature";
        if (self == null || self.Stats == null || gm == null || self.IsDead)
            return null;
        if (all == null)
            all = KnowledgeService.KnownTo(self);
        using (AiDecision.Open(AiTimeBucket.Action, self))
        {
            AiConsumableChoice drink = ChooseDrink(self, gm, all, out string drinkWhy, bestSpell, out float spellValue, out string spellName);
            if (drink != null)
            {
                why = drink.Reason;
                return drink;
            }
            // A spell that beat the drink must beat the administer too (AI-101 review): the creature does not trade the
            // spell it judged worth more than its own healing for a weaker potion to an ally. spellName is null when no
            // spell was weighed (the drink failed earlier, or no spell is castable), and the administer is then weighed as
            // before (AI-098: against nothing).
            AiConsumableChoice give = ChooseAdminister(self, gm, all, out string giveWhy, spellValue, spellName);
            why = give != null ? give.Reason : "drink: " + drinkWhy + "; administer: " + giveWhy;
            return give;
        }
    }

    /// <summary>
    /// DC4's drink for <paramref name="self"/>, or null with <paramref name="why"/>. The best castable spell
    /// (<paramref name="bestSpell"/>) is valued only when the drink beats the best attack, so the spell list is scored only
    /// for a creature that would otherwise drink (AiDecisionTimer budget; AI-101).
    /// </summary>
    public static AiConsumableChoice ChooseDrink(CharacterController self, GameManager gm, List<CharacterController> all, out string why,
        BestSpellProbe bestSpell = null)
        => ChooseDrink(self, gm, all, out why, bestSpell, out _, out _);

    /// <summary>
    /// As the overload above; <paramref name="beatBySpellValue"/> and <paramref name="beatBySpellName"/> give the spell that
    /// kept the creature from drinking (0 and null when the drink was chosen or failed for another reason).
    /// </summary>
    public static AiConsumableChoice ChooseDrink(CharacterController self, GameManager gm, List<CharacterController> all, out string why,
        BestSpellProbe bestSpell, out float beatBySpellValue, out string beatBySpellName)
    {
        why = "no creature";
        beatBySpellValue = 0f;
        beatBySpellName = null;
        if (self == null || self.Stats == null || gm == null)
            return null;
        bool atThreshold = AtOrBelowThreshold(self.Stats);
        if (!atThreshold)
        {
            why = "above 40% of maximum hit points";
            return null;
        }
        int index = BestHealingPotion(self, self.Stats, out float useful);
        if (index < 0)
        {
            why = "no potion heals it";
            return null;
        }
        ItemData potion = self.InventoryComp.CharacterInventory.GeneralSlots[index];
        string refusal = UseRefusal(self, gm, index, potion, null, null);
        bool selfHeal = HasCastableSelfHeal(self, gm);
        float aoo = refusal == null && !selfHeal ? ProvocationCost(self, all) : 0f;
        float attack = refusal == null && !selfHeal ? AIService.AttackValueThisTurn(gm, self, all, out _) : 0f;
        if (!DrinkBeats(true, selfHeal, refusal, useful, aoo, attack, out why))
            return null;
        // The drink beats the attack: weigh it against the best castable spell too (AI-101), on step 12's scale.
        float spell = 0f;
        string spellName = null;
        if (bestSpell != null)
        {
            spell = bestSpell(self, out spellName);
            if (spellName != null && !DrinkBeats(true, false, null, useful, aoo, attack, spell, spellName, out why))
            {
                beatBySpellValue = spell;
                beatBySpellName = spellName;
                return null;
            }
        }
        return new AiConsumableChoice
        {
            Use = AiConsumableUse.Drink, Item = potion, InventoryIndex = index, Recipient = self,
            Healing = useful, AoOCost = aoo, AttackValue = attack, SpellValue = spellName != null ? spell : 0f, SpellName = spellName,
            Reason = "drink " + potion.Name + ": " + why
        };
    }

    /// <summary>
    /// DC4's administer for <paramref name="self"/>: the first unconscious ally beside it that a potion helps most, or null.
    /// With <paramref name="spellName"/> (the spell that already kept it from drinking this turn) the administer's healing
    /// net of the attacks of opportunity must also be above <paramref name="spellValue"/> (AdministerAllowed; AI-101 review).
    /// </summary>
    public static AiConsumableChoice ChooseAdminister(CharacterController self, GameManager gm, List<CharacterController> all, out string why,
        float spellValue = 0f, string spellName = null)
    {
        why = "no unconscious ally beside it";
        if (self == null || self.Stats == null || gm == null || all == null)
            return null;
        AiConsumableChoice best = null;
        bool castableCure = false;
        bool curesChecked = false;
        float aoo = -1f;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController ally = all[i];
            if (!IsAdjacentUnconsciousAlly(self, ally, gm))
                continue;
            int index = BestHealingPotion(self, ally.Stats, out float useful);
            if (index < 0)
            {
                why = "no potion heals " + ally.Stats.CharacterName;
                continue;
            }
            if (!curesChecked)
            {
                castableCure = HealerAIProfile.HasCastableCure(self, gm);
                curesChecked = true;
            }
            ItemData potion = self.InventoryComp.CharacterInventory.GeneralSlots[index];
            string refusal = UseRefusal(self, gm, index, potion, ally, ItemUseRules.VariantAdminister);
            if (aoo < 0f && refusal == null && !castableCure)
                aoo = ProvocationCost(self, all);
            if (!AdministerAllowed(true, castableCure, refusal, useful, Mathf.Max(0f, aoo), spellValue, spellName, out string allyWhy))
            {
                why = ally.Stats.CharacterName + ": " + allyWhy;
                continue;
            }
            if (best == null || useful - aoo > best.Net)
                best = new AiConsumableChoice
                {
                    Use = AiConsumableUse.Administer, Item = potion, InventoryIndex = index, Recipient = ally,
                    Healing = useful, AoOCost = Mathf.Max(0f, aoo), SpellValue = spellName != null ? spellValue : 0f, SpellName = spellName,
                    Reason = "administer " + potion.Name + " to " + ally.Stats.CharacterName + ": " + allyWhy
                };
        }
        return best;
    }

    /// <summary>
    /// True when <paramref name="ally"/> is a creature of <paramref name="self"/>'s side beside it that is unconscious by its
    /// hit points (DMG p.229): dying or stable below 0, or knocked out by nonlethal damage (CharacterController.CurrentHPState
    /// Dying, Stable or Unconscious), which healing ends. A creature only asleep by a spell (Sleep, Color Spray: the
    /// Unconscious condition) is no potion patient, since healing does not wake it.
    /// </summary>
    public static bool IsAdjacentUnconsciousAlly(CharacterController self, CharacterController ally, GameManager gm)
        => self != null && ally != null && ally != self && ally.Stats != null && !ally.IsDead && UnconsciousByHitPoints(ally)
           && !ally.IsRemovedFromPlay && gm != null && !gm.IsEnemyTeamForAI(self, ally)
           && self.GetMinimumDistanceToTarget(ally, chebyshev: true) <= 1;

    /// <summary>True when <paramref name="c"/>'s hit-point state keeps it unconscious (Dying, Stable, or Unconscious from nonlethal damage).</summary>
    public static bool UnconsciousByHitPoints(CharacterController c)
        => c != null && (c.CurrentHPState == HPState.Dying || c.CurrentHPState == HPState.Stable || c.CurrentHPState == HPState.Unconscious);

    /// <summary>
    /// True when <paramref name="self"/> can cast a spell that cures itself now (DC4): a castable cure (living) or inflict
    /// spell (undead) that restores its hit points (HealerAIProfile.CastableCures and CastableUndeadHeals, the cast core's
    /// caster tests included; SpellDiceRules.RestoresHitPointsTo).
    /// </summary>
    public static bool HasCastableSelfHeal(CharacterController self, GameManager gm)
    {
        if (self == null || self.Stats == null || self.Spellcasting == null || !self.Spellcasting.CanCastSpells)
            return false;
        List<SpellData> heals = SpellDiceRules.IsUndead(self.Stats)
            ? HealerAIProfile.CastableUndeadHeals(self, gm)
            : HealerAIProfile.CastableCures(self, gm);
        for (int i = 0; i < heals.Count; i++)
            if (SpellDiceRules.RestoresHitPointsTo(heals[i], self.Stats))
                return true;
        return false;
    }

    /// <summary>
    /// The attacks of opportunity using an item in place provokes from the field (ThreatSystem.GetActionAoOProvokers: the
    /// living foes that threaten the user's space and can still make one), in expected hit points
    /// (<see cref="AoOHitPointCost"/>) at the user's traits-voted price (AiBlend.AoOCost over the Role's legacy price,
    /// AIService.AvoidsAoOs). One attack per provoker: a stored potion's retrieval provokes too (PHB p.141), but a second
    /// attack from the same foe needs Combat Reflexes and is not counted.
    /// </summary>
    public static float ProvocationCost(CharacterController self, List<CharacterController> all)
    {
        if (self == null || self.Stats == null || all == null)
            return 0f;
        List<CharacterController> provokers = ThreatSystem.GetActionAoOProvokers(self, KnowledgeService.SeenOf(self, all));
        if (provokers.Count == 0)
            return 0f;
        float legacy = AIService.AvoidsAoOs(self, self.aiProfile) ? AiBlend.AoOForbidPrice : AiBlend.AoOForCeiling;
        float price = AiBlend.AoOCost(self, legacy);
        int ac = TargetNumbers.ArmorClassOf(self, self);
        var damage = new List<float>(provokers.Count);
        for (int i = 0; i < provokers.Count; i++)
            damage.Add(AttackValue.ExpectedSingleAttackDamage(provokers[i], ac, self, self));
        return AoOHitPointCost(price, damage);
    }

    /// <summary>
    /// Why the use-item entry would refuse <paramref name="self"/>'s use of the pack item now, or null (the shared rule:
    /// the condition gate, the legal set, GameManager.CheckItemUse with its costs), and whether the action the use needs
    /// is left this turn: a drink needs its standard action (and the move action to retrieve a stored potion first); an
    /// administer of a potion in hand needs the full-round action, of a stored one the move action that retrieves it.
    /// </summary>
    public static string UseRefusal(CharacterController self, GameManager gm, int index, ItemData item, CharacterController target, string variant)
    {
        string condition = GameManager.ItemManipulationConditionRefusal(self);
        if (condition != null)
            return condition;
        if (!AiLegal.CanUse(self, ActionIds.UseItem, gm))
            return "the use-item entry is not legal now";
        Legality legal = gm.CheckItemUse(self, index, item, target, variant, aiCast: true);
        if (!legal.Ok)
            return legal.Reason;
        ActionEconomy a = self.Actions;
        if (a == null)
            return "no actions";
        bool inHand = self.IsHoldingRetrievedItem(item);
        // A disabled or staggered creature takes a single move or standard action this turn (PHB p.145-146;
        // ActionEconomy.SingleActionOnly): a stored potion's retrieval would be the whole turn, so no drink is weighed
        // against this turn's attack, and the full-round administer is never open to it.
        if (a.SingleActionOnly && variant == ItemUseRules.VariantAdminister)
            return "a single action this turn: no full-round administer";
        if (a.SingleActionOnly && !inHand)
            return "a single action this turn: only the retrieval";
        if (variant == ItemUseRules.VariantAdminister)
            return inHand ? (a.HasFullRoundAction ? null : "no full-round action left") : (a.HasMoveAction ? null : "no move action left to retrieve it");
        if (!a.HasStandardAction)
            return "no standard action left";
        return inHand || a.HasMoveAction ? null : "no move action left to retrieve it and still drink";
    }

    /// <summary>The trace row of a consumable decision (batch 14's AiDecisionTrace, outside the hash).</summary>
    public static void Trace(CharacterController self, AiConsumableChoice choice, string why)
    {
        if (!AiDecisionTrace.HasOpenTurn(self))
            return;
        string chosen = choice == null ? "None"
            : choice.Use == AiConsumableUse.Drink ? "Drink"
            : "Administer";
        float bonus = choice == null ? 0f : choice.Net - Mathf.Max(choice.AttackValue, choice.SpellName != null ? choice.SpellValue : 0f);
        AiDecisionTrace.Record(self, "Consumable", chosen, "None", bonus, why ?? string.Empty);
    }

    private static SpellData SpellOf(ItemData item)
    {
        if (item == null || string.IsNullOrWhiteSpace(item.ConsumableSpellName))
            return null;
        SpellDatabase.Init();
        return SpellDatabase.GetSpellQuiet(item.ConsumableSpellName) ?? SpellDatabase.GetSpellByName(item.ConsumableSpellName);
    }

    private static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}
