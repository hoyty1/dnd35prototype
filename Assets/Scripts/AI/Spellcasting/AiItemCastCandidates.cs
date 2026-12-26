using System.Collections.Generic;
using DND35.AI.Knowledge;
using UnityEngine;

/// <summary>
/// The scrolls and wands an AI-run caster would cast from (batch 15 step 16, AI-009; R13;
/// docs/designs/npc_spellcasting_batch15.md): each usable one becomes a candidate in the AI's spell chooser
/// (AIService.ScoreCastableSpells), scored on the same expected-hit-point scale as a slot's spell (step 12), as a clone of
/// the item's spell built at the item's caster level (GameManager.BuildScrollPipelineSpell, BuildWandPipelineSpell)
/// carrying the item's cast source (SpellData.AiItemSource). The AI's legality probes then test the item cast
/// (SpellCastRequest.ForAI and AiSourceFor read the source), and the chosen one is cast through the catalog's use-item
/// entry (GameManager.TryNPCUseItemCastForAI), the rule the PC's Use Item button runs. Tactics only: the rules are the
/// use-item entry's and the cast core's.
/// <list type="bullet">
/// <item>Usable (R13): the spell is on the user's class list, and for a scroll the user has the key score for its level
/// (DMG p.238; ScrollValidator), for a wand the spell is on its list (spell trigger, DMG p.213; wands, DMG p.245;
/// WandValidator) and a charge is left. Use Magic Device is not used by the AI (out of batch 15's scope).</item>
/// <item>Aimable: a summon's creature and square and a wall's ends are choices the AI's item cast cannot make
/// (GameManager.IsAiUnaimableItemSpell; AI-009 narrowed to them); an area is aimed by the chooser's area search.</item>
/// <item>The use's actions: the shared item gate (AiConsumableChooser.UseRefusal: the condition gate, the legal set,
/// GameManager.CheckItemUse, a standard action, and the move action that retrieves a stored scroll or draws a wand).</item>
/// <item>No scroll is read while a foe threatens the user: a stored scroll's retrieval provokes (PHB p.141) and the
/// reading provokes as casting (DMG p.213), and the use-item entry's direct path has no defensive reading (an AI choice;
/// a wand provokes nothing, DMG p.213, p.245, and stays a candidate).</item>
/// <item>Worth weighing: the chooser's cheap per-spell tests run before the cap (no modelled combat effect, a caster
/// choice the AI cannot give, a buff still active on the user), so a dropped item never takes a usable one's place.</item>
/// <item>At most <see cref="MaxItemCandidates"/> per decision (the plan's cap, so item candidates keep the AI's decision
/// time short; AiDecisionTimer reports it), the highest spell levels first, then the pack's order; one per item id, the
/// first copy that is a candidate (a spent wand does not hide a charged one of the same spell).</item>
/// <item>Valued and aimed at the item's caster level (DMG p.238, p.245): <see cref="CasterLevelFor"/> and
/// <see cref="RangeSquaresFor"/> for the AI's spell resistance, duration and range terms; a scroll read above the
/// reader's caster level weighs the failed check's lost effect and its mishap (<see cref="ExpectedMishapDamage"/>).</item>
/// </list>
/// </summary>
public static class AiItemCastCandidates
{
    /// <summary>At most this many scroll and wand candidates per decision (batch 15 step 16).</summary>
    public const int MaxItemCandidates = 4;

    /// <summary>True when <paramref name="spell"/> is an item candidate (it carries its item's source).</summary>
    public static bool IsItemCandidate(SpellData spell) => spell != null && spell.AiItemSource != null;

    /// <summary>
    /// The item candidates of <paramref name="caster"/> now, at most <see cref="MaxItemCandidates"/>, each a clone of its
    /// item's spell with SpellData.AiItemSource set. <paramref name="considered"/> counts the distinct scrolls and wands
    /// looked at. Empty without a GameManager or an inventory. <paramref name="log"/>: log why an item is no candidate
    /// (the cast's own walk, not every planning call).
    /// </summary>
    public static List<SpellData> Candidates(CharacterController caster, GameManager gm, List<CharacterController> all, bool log, out int considered)
    {
        considered = 0;
        var result = new List<SpellData>();
        Inventory inv = caster != null && caster.InventoryComp != null ? caster.InventoryComp.CharacterInventory : null;
        if (caster == null || gm == null || caster.Stats == null || inv == null || inv.GeneralSlots == null)
            return result;

        // One candidate per item id: the first copy that is one. An id is marked only when its copy is built, so a spent
        // wand (WandValidator refuses it) or a copy refused for its slot never hides a usable copy later in the pack.
        var seen = new HashSet<string>();
        var looked = new HashSet<string>();
        var built = new List<(SpellData spell, int level)>();
        for (int i = 0; i < inv.GeneralSlots.Length; i++)
        {
            ItemData item = inv.GeneralSlots[i];
            if (item == null || (!item.IsScroll && !item.IsWand))
                continue;
            string id = item.Id ?? ("#" + i);
            if (seen.Contains(id))
                continue;
            if (looked.Add(id))
                considered++;
            SpellData candidate = Build(caster, gm, all, i, item, out string refusal);
            if (candidate == null)
            {
                if (log)
                    Debug.Log($"[AI][Spell] {caster.Stats.CharacterName}: {item.Name} is no candidate ({refusal}).");
                continue;
            }
            seen.Add(id);
            built.Add((candidate, candidate.SpellLevel));
        }

        // The highest spell levels first; a stable insertion keeps the pack's order among equal levels.
        var ordered = new List<(SpellData spell, int level)>(built.Count);
        for (int i = 0; i < built.Count; i++)
        {
            int at = ordered.Count;
            while (at > 0 && ordered[at - 1].level < built[i].level)
                at--;
            ordered.Insert(at, built[i]);
        }
        for (int i = 0; i < ordered.Count && result.Count < MaxItemCandidates; i++)
            result.Add(ordered[i].spell);
        return result;
    }

    /// <summary>
    /// The candidate clone of the scroll or wand <paramref name="item"/> at pack slot <paramref name="index"/>, or null with
    /// <paramref name="refusal"/> (see the class summary for the tests).
    /// </summary>
    public static SpellData Build(CharacterController caster, GameManager gm, List<CharacterController> all, int index, ItemData item, out string refusal)
    {
        refusal = null;
        if (caster == null || caster.Stats == null || gm == null || item == null || (!item.IsScroll && !item.IsWand))
        {
            refusal = "not a scroll or wand";
            return null;
        }
        bool scroll = item.IsScroll;
        SpellData baseSpell = scroll ? GameManager.ResolveScrollSpell(item) : GameManager.ResolveWandSpell(item);
        if (baseSpell == null)
        {
            refusal = "no spell";
            return null;
        }

        // R13: the class list (and a scroll's key score), DMG p.238, p.213, p.245; no Use Magic Device.
        if (scroll)
        {
            ScrollValidator.ScrollValidationResult v = ScrollValidator.Validate(caster, item);
            if (v == null || !v.CanUse || v.UsedUMD)
            {
                refusal = v == null ? "no validation" : v.UsedUMD ? "only by Use Magic Device" : v.FailureReason;
                return null;
            }
        }
        else
        {
            WandValidator.WandValidationResult w = WandValidator.Validate(caster, item);
            if (w == null || !w.CanUse || w.UsedUMD || w.NeedsUMDCheck)
            {
                refusal = w == null ? "no validation" : (w.UsedUMD || w.NeedsUMDCheck) ? "only by Use Magic Device" : w.FailureReason;
                return null;
            }
        }

        if (GameManager.IsAiUnaimableItemSpell(baseSpell))
        {
            refusal = "a summon or wall item, which the AI cannot aim (AI-009)";
            return null;
        }

        // The chooser's cheap per-spell tests (AIService.ScoreCastableSpells), here as well so they run before the cap.
        if (AISpellcastingStrategist.HasNoModelledCombatEffect(baseSpell))
        {
            refusal = "no modelled combat effect";
            return null;
        }
        if (AISpellcastingStrategist.NeedsCasterChoiceAiCannotGive(baseSpell))
        {
            refusal = "a caster choice the AI cannot give (AI-071)";
            return null;
        }
        if (AISpellcastingStrategist.IsBuffStillActive(caster, baseSpell, out int remaining))
        {
            refusal = "already active (" + remaining + " rounds remaining)";
            return null;
        }

        if (scroll && all != null && ThreatSystem.GetActionAoOProvokers(caster, KnowledgeService.SeenOf(caster, all)).Count > 0)
        {
            refusal = "no scroll is read while threatened (the retrieval and the reading provoke, PHB p.141, DMG p.213)";
            return null;
        }

        // The shared use rule: a hostile single-target spell is probed at a foe (the real target is the cast's).
        bool hostile = baseSpell.TargetType == SpellTargetType.SingleEnemy || baseSpell.EffectType == SpellEffectType.Damage;
        CharacterController probe = hostile && !AreaAimSearch.IsAreaCastForAI(baseSpell) ? FirstFoe(caster, all) : null;
        if (hostile && probe == null && !AreaAimSearch.IsAreaCastForAI(baseSpell) && GameManager.ItemSpellNeedsTargeting(baseSpell))
        {
            refusal = "no foe to aim at";
            return null;
        }
        string use = AiConsumableChooser.UseRefusal(caster, gm, index, item, probe, null);
        if (use != null)
        {
            refusal = use;
            return null;
        }

        MetamagicData metamagic;
        int casterLevel;
        SpellData spell = scroll
            ? GameManager.BuildScrollPipelineSpell(item, baseSpell, out metamagic, out casterLevel)
            : GameManager.BuildWandPipelineSpell(item, baseSpell, out metamagic, out casterLevel);
        if (spell == null)
        {
            refusal = "no spell";
            return null;
        }
        spell.AiItemSource = new CastSource
        {
            Kind = scroll ? CastSourceKind.Scroll : CastSourceKind.Wand,
            Item = item,
            ItemIndex = index,
            ItemCasterLevel = casterLevel,
            SaveDCOverride = spell.SaveDC > 0 ? spell.SaveDC : (int?)null
        };
        spell.AiItemMetamagic = metamagic;
        return spell;
    }

    /// <summary>
    /// The chance the item's activation succeeds for <paramref name="caster"/>: 1 for a wand and for a scroll whose caster
    /// level is not above the reader's; else the caster level check's chance (DMG p.238: d20 + the reader's caster level
    /// against the scroll's caster level + 1, a natural 1 always failing; <see cref="CasterLevelCheckChance"/>). 1 for a
    /// spell that is no item candidate.
    /// </summary>
    public static float ActivationChance(CharacterController caster, SpellData spell)
    {
        if (!IsItemCandidate(spell) || spell.AiItemSource.Kind != CastSourceKind.Scroll || spell.AiItemSource.Item == null)
            return 1f;
        ScrollValidator.ScrollValidationResult v = ScrollValidator.Validate(caster, spell.AiItemSource.Item);
        if (v == null || !v.CanUse)
            return 0f;
        return v.NeedsCasterLevelCheck ? CasterLevelCheckChance(v.CharacterCasterLevel, v.CasterLevelCheckDC) : 1f;
    }

    /// <summary>
    /// The hit points <paramref name="caster"/> expects to lose to a mishap when it reads the scroll candidate
    /// <paramref name="spell"/>: 0 unless the reading needs the caster level check; else the check's failure chance times
    /// the chance of failing the DC 5 Wisdom check that follows it (d20 + the Wisdom modifier; an ability check has no
    /// automatic result) times the mishap's average damage, 1d6 per spell level, as the engine resolves the mishap
    /// (DMG p.238; ScrollValidator.PerformCasterLevelCheck, GameManager.TryUseScroll).
    /// </summary>
    public static float ExpectedMishapDamage(CharacterController caster, SpellData spell)
    {
        if (!IsItemCandidate(spell) || spell.AiItemSource.Kind != CastSourceKind.Scroll || spell.AiItemSource.Item == null
            || caster == null || caster.Stats == null)
            return 0f;
        float activation = ActivationChance(caster, spell);
        if (activation >= 1f)
            return 0f;
        float wisdomFails = Mathf.Clamp(4 - caster.Stats.WISMod, 0, 20) / 20f;
        float average = 3.5f * Mathf.Max(1, spell.AiItemSource.Item.ScrollSpellLevel);
        return (1f - activation) * wisdomFails * average;
    }

    /// <summary>
    /// The caster level the AI values <paramref name="spell"/> at: an item candidate's own caster level (a scroll's or
    /// wand's spell works at the item's, DMG p.238, p.245; the cast core reads it from the request's source,
    /// CasterLevelRules.For), a spell-like candidate's ability caster level (MM p.315; AiSpellLikeCandidates.CasterLevelFor,
    /// batch 16 step 16), else <see cref="CasterLevelRules.ForCaster"/>. Tactics only: the rules code reads the request.
    /// </summary>
    public static int CasterLevelFor(CharacterController caster, SpellData spell)
    {
        int? item = IsItemCandidate(spell) ? CasterLevelRules.ItemCasterLevel(spell.AiItemSource) : null;
        // A spell-like candidate works at its ability's caster level (MM p.315; batch 16 step 16, AiSpellLikeCandidates).
        return item ?? AiSpellLikeCandidates.CasterLevelFor(caster, spell) ?? CasterLevelRules.ForCaster(caster, spell);
    }

    /// <summary>
    /// The range in squares the AI measures <paramref name="spell"/> at: an item or spell-like candidate's at its own caster
    /// level (<see cref="CasterLevelFor"/>), as the cast core's CasterLevelRules.RangeSquares(request) gives it; else
    /// CasterLevelRules.RangeSquares(caster, spell).
    /// </summary>
    public static int RangeSquaresFor(CharacterController caster, SpellData spell)
    {
        if (spell == null)
            return 0;
        return IsItemCandidate(spell) || AiSpellLikeCandidates.IsSpellLikeCandidate(spell)
            ? spell.GetRangeSquaresForCasterLevel(CasterLevelFor(caster, spell))
            : CasterLevelRules.RangeSquares(caster, spell);
    }

    /// <summary>
    /// The chance that d20 + <paramref name="casterLevel"/> meets <paramref name="dc"/> when a natural 1 always fails
    /// (DMG p.238; ScrollValidator.PerformCasterLevelCheck): from 0 to 0.95, in twentieths.
    /// </summary>
    public static float CasterLevelCheckChance(int casterLevel, int dc)
    {
        int lowest = Mathf.Max(2, dc - casterLevel);
        int faces = Mathf.Clamp(21 - lowest, 0, 19);
        return faces / 20f;
    }

    private static CharacterController FirstFoe(CharacterController caster, List<CharacterController> all)
    {
        if (all == null)
            return null;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c != null && c != caster && c.Stats != null && !c.IsDead && TeamUtility.IsEnemy(caster, c))
                return c;
        }
        return null;
    }
}
