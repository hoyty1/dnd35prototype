// ============================================================================
// OutcomeRecorder.cs: who saw which result
//
// Batch 17 step 14 (docs/designs/fair_sight_batch17.md; readings R21 and R22, choices DC3, DC7 and DC12 of the plan; R22 is
// recorded in docs/systems/RULES_COVERAGE.md 4.1). The only writer of CreatureMemory.
// ============================================================================
using System.Collections.Generic;
using DND35.AI.Knowledge;

/// <summary>
/// Notes the results of a fight in the memory of the creatures that see them happen: attack rolls against a creature, damage
/// it took or shrugged off, its spell resistance and its evasion, the spells somebody casts, and for a caster which of its own
/// spells failed. PCs and NPCs alike, in both settings of the fair-information switch.
/// <para>
/// Rolls nothing, logs nothing, and no rule reads what it writes. Outside a fight it notes nothing. An onlooker is a living,
/// conscious creature that sees the one it happens to (<see cref="SightRules.Sees"/>), its ally or its foe.
/// </para>
/// </summary>
internal static class OutcomeRecorder
{
    /// <summary>The creatures of a static test, which has no fight running; null in play.</summary>
    internal static IList<CharacterController> TestField;

    /// <summary>The creatures of the running fight, or null when there is none.</summary>
    private static IList<CharacterController> Field()
    {
        if (TestField != null)
            return TestField;
        GameManager gm = GameManager.Instance;
        return gm != null && gm.TurnOrder != null && gm.TurnOrder.IsCombatActive ? gm.GetCombatantsForRules() : null;
    }

    /// <summary>Who sees <paramref name="subject"/> now, itself left out: a creature needs no memory of itself.</summary>
    private static List<CharacterController> Onlookers(CharacterController subject, IList<CharacterController> field, bool clear)
    {
        var seeing = new List<CharacterController>(field.Count);
        for (int i = 0; i < field.Count; i++)
            if (field[i] != subject && CanWatch(field[i]) && (clear || SightRules.Sees(field[i], subject)))
                seeing.Add(field[i]);
        return seeing;
    }

    private static bool CanWatch(CharacterController c)
        => c != null && c.Stats != null && !c.Stats.IsDead && !EncounterAwareness.IsUnconscious(c);

    /// <summary>The memories about <paramref name="subject"/> of everybody who sees it; empty outside a fight.</summary>
    private static List<SubjectMemory> MemoriesOf(CharacterController subject)
    {
        var memories = new List<SubjectMemory>();
        IList<CharacterController> field = subject != null && subject.Stats != null ? Field() : null;
        if (field == null)
            return memories;
        List<CharacterController> seeing = Onlookers(subject, field, SightRules.IsClearField(field));
        for (int i = 0; i < seeing.Count; i++)
            memories.Add(seeing[i].Memory.Open(subject));
        return memories;
    }

    // ── Attacks ──

    /// <summary>
    /// The attack rolls of one step (GameManager.OnAttackResolved): a total that hits or misses bounds the target's armor class.
    /// A natural 1 or 20 tells nothing, nor does a miss by concealment, at an image or at a square (DC7).
    /// </summary>
    public static void OnAttacks(CharacterController target, List<CombatResult> results)
    {
        List<SubjectMemory> memories = null;
        for (int i = 0; results != null && i < results.Count; i++)
        {
            CombatResult r = results[i];
            if (!TellsArmorClass(r))
                continue;
            if (memories == null)
                memories = MemoriesOf(target);
            // Cover is where the target stands, not what it wears.
            int total = r.TotalRoll - r.CoverBonusToAc;
            for (int m = 0; m < memories.Count; m++)
                if (r.Hit)
                    memories[m].NoteHit(total);
                else
                    memories[m].NoteMiss(total);
        }
    }

    internal static bool TellsArmorClass(CombatResult r)
        => r != null && r.DieRoll > 0 && !r.NotMade && !r.NaturalOne && !r.NaturalTwenty
           && !r.StruckEmptySquare && !r.AtUnseenSquare && !r.MirrorImageFigure
           && !r.MissedDueToConcealment && !r.ArrowDeflected && !r.ProtectionSummonedBarrierBlocked
           // A brilliant energy weapon that hits went through the armor (DMG p.224); one that misses still tells a lower bound.
           && !(r.Hit && r.ArmorIgnoredByBrilliantEnergy > 0);

    // ── Damage ──

    /// <summary>
    /// One hit's damage as <paramref name="target"/>'s defenses left it (CharacterStats.ApplyIncomingDamage, for every caller):
    /// the damage taken, and what an immunity, a resistance or damage reduction visibly stopped (DMG p.292; R21).
    /// </summary>
    public static void OnDamage(CharacterController target, DamagePacket packet, DamageResolutionResult result)
    {
        if (target == null || result == null || result.RawDamage <= 0)
            return;
        List<SubjectMemory> memories = MemoriesOf(target);
        for (int i = 0; i < memories.Count; i++)
            NoteDamage(memories[i], packet, result);
    }

    private static void NoteDamage(SubjectMemory memory, DamagePacket packet, DamageResolutionResult result)
    {
        if (result.ImmuneToWeapons)
        {
            memory.NoteWeaponImmunity(true);
            return;
        }
        if (result.ImmunityTriggered)
        {
            memory.NoteImmunity(result.ImmunityType);
            return;
        }

        memory.NoteDamage(result.FinalDamage);
        if (packet == null)
            return;
        // What came off before damage reduction: resistance, Protection from Energy, Fire Shield.
        int byType = result.RawDamage - result.DamageAfterResistance;
        foreach (DamageType type in packet.Types)
        {
            memory.NoteNoImmunity(type);
            // Damage of two kinds does not show which of them was held back.
            if (type != DamageType.Untyped && (packet.Types.Count == 1 || byType == 0))
                memory.NoteReduction(type, byType, result.RawDamage);
        }
        if (packet.Source == AttackSource.Weapon && !packet.Types.Contains(DamageType.Fire))
            memory.NoteWeaponImmunity(false);
        if ((packet.Source == AttackSource.Weapon || packet.Source == AttackSource.Natural) && result.DamageAfterResistance > 0)
            memory.NoteDamageReduction(TagsOf(packet), result.DamageReductionApplied, result.DamageAfterResistance);
    }

    /// <summary>The key of <see cref="SubjectMemory.DamageReductionSeenAgainst"/>: what the weapon counts as, and whether it was a shot.</summary>
    internal static DamageBypassTag TagsOf(DamagePacket packet)
        => packet.IsRanged ? packet.AttackTags | DamageBypassTag.Ranged : packet.AttackTags;

    /// <summary>
    /// An attack on <paramref name="target"/> was lost to its Sanctuary (WardSaveLedger.Commit), which everybody who sees it notices.
    /// A save that succeeds shows nobody that there was one (batch 17 step 19).
    /// </summary>
    public static void OnSanctuaryHeld(CharacterController target)
    {
        List<SubjectMemory> memories = MemoriesOf(target);
        for (int i = 0; i < memories.Count; i++)
            memories[i].NoteSanctuaryHeld(WardSaveLedger.SanctuaryCasting(target));
    }

    /// <summary>
    /// <paramref name="swarm"/> has ended its move on <paramref name="victim"/> (AIService.ApplySwarmDamageToOccupants): it feels whether
    /// its attack can do anything there, seen or not (batch 17 step 19).
    /// </summary>
    public static void OnSwarmAttack(CharacterController swarm, CharacterController victim, bool failed)
    {
        if (Field() != null && (failed || swarm.Memory.About(victim) != null))
            swarm.Memory.Open(victim).NoteSwarmAttack(failed);
    }

    /// <summary>
    /// The aura or gaze <paramref name="aura"/> of <paramref name="bearer"/> has left <paramref name="target"/> immune for the day
    /// (AIService.GrantAuraSaveImmunity). Noted for whoever sees the target now (batch 17 step 20b).
    /// </summary>
    public static void OnLeftImmune(CharacterController target, CharacterController bearer, string aura)
    {
        List<SubjectMemory> memories = bearer != null ? MemoriesOf(target) : new List<SubjectMemory>();
        for (int i = 0; i < memories.Count; i++)
            memories[i].NoteLeftImmune(bearer, aura);
    }

    // ── Spells against a creature ──

    /// <summary>A caster level check against <paramref name="target"/>'s spell resistance: only one that fails shows that it has any.</summary>
    public static void OnSpellResistance(CharacterController target, SRResult check)
    {
        if (check.Skipped)
            return;
        List<SubjectMemory> memories = MemoriesOf(target);
        for (int i = 0; i < memories.Count; i++)
            if (check.Overcame)
                memories[i].NoteSpellResistanceOvercome(check.Total);
            else
                memories[i].NoteSpellResistanceHeld(check.Total);
    }

    /// <summary>Evasion (<paramref name="saved"/>) or Improved Evasion changed the damage <paramref name="target"/> takes.</summary>
    public static void OnEvasion(CharacterController target, bool saved)
    {
        List<SubjectMemory> memories = MemoriesOf(target);
        for (int i = 0; i < memories.Count; i++)
            memories[i].NoteEvasion(saved);
    }

    /// <summary>
    /// <paramref name="saver"/> made its save. The caster of a spell cast at it senses that the spell failed; the caster of an
    /// area or an effect does not, nor does any onlooker (PHB p.177; R22). Only the save the casting itself calls for: a later
    /// one against a spell that already took hold shows in the condition that ends.
    /// </summary>
    public static void OnSaveMade(CharacterController saver, SaveContext save)
    {
        if (saver == null || save == null || save.SourceSpell == null || Field() == null)
            return;
        CastContext cast = GameManager.Instance != null ? GameManager.Instance.ResolvingCast : null;
        CharacterController caster = save.SourceCaster != null ? save.SourceCaster : save.SourceCasterStats?.OwnerCharacter;
        if (cast != null && caster != null && cast.Request.Caster == caster && cast.Request.Spell?.SpellId == save.SourceSpell.SpellId)
            NoteFailedSpell(cast, saver);
    }

    /// <summary>
    /// The caster of <paramref name="cast"/> knows that its spell failed against <paramref name="target"/>: once for each cast,
    /// though the target may save against a spell that would do nothing to it anyway.
    /// </summary>
    private static void NoteFailedSpell(CastContext cast, CharacterController target)
    {
        CharacterController caster = cast.Request.Caster;
        SpellData spell = cast.Request.Spell;
        if (target == caster || !SwarmRules.TargetsSpecificNumberOfCreatures(spell))
            return;
        // A touch or a ray at a square does not tell whom it met (batch 17 steps 8 and 9).
        if (cast.WentToSquare && !SightRules.Sees(caster, target))
            return;
        if (cast.KnownToHaveFailedAgainst == null)
            cast.KnownToHaveFailedAgainst = new HashSet<CharacterController>();
        if (!cast.KnownToHaveFailedAgainst.Add(target))
            return;
        caster.Memory.Open(target).NoteOwnSpellFailed(spell.SpellId);
    }

    /// <summary>
    /// Why the spell did nothing, for a caster that was told of the failure (<see cref="NoteFailedSpell"/>): no spell touches the
    /// target's mind, or a language-dependent one was not understood (LanguageDependentRules). A mindless target shows that it has
    /// no language by shrugging off the spell as mindless creatures do, before the words are looked at (SpellCaster.Cast).
    /// </summary>
    private static void NoteWhyItFailed(CastContext cast, CharacterController target)
    {
        SpellResult r = cast.Result;
        if (r == null || cast.KnownToHaveFailedAgainst == null || !cast.KnownToHaveFailedAgainst.Contains(target))
            return;
        SubjectMemory memory = cast.Request.Caster.Memory.Open(target);
        if (r.MindAffectingImmunityBlocked)
            memory.NoteMindImmunity();
        SpellData spell = cast.Request.Spell;
        string reason = r.LanguageProblem;
        if (reason == null && r.MindAffectingImmunityBlocked && target.Stats != null && target.Stats.IsMindless && LanguageDependentRules.IsLanguageDependent(spell))
            reason = LanguageDependentRules.ReasonNoLanguage;
        memory.NoteOwnWordsFailed(spell.SpellId, reason);
    }

    // ── Spells somebody casts ──

    /// <summary>
    /// The casting is over and the spell goes off, unless it is countered (the cast core's Counterspell stage). Whoever sees the
    /// caster now saw it cast, a caster that its own spell hides included, and so did whoever sees it once an attack spell has
    /// given it away (<see cref="OnInvisibilityBreak"/>).
    /// </summary>
    public static void OnSpellCast(CastContext cast)
    {
        IList<CharacterController> field = Field();
        if (field == null || cast.Request.Caster == null || cast.Request.Spell == null)
            return;
        cast.Watchers = new SpellWatchers();
        Watch(cast, field);
    }

    /// <summary>
    /// The spell has ended its caster's invisibility, if it was an attack (PHB p.245; the cast core's InvisibilityBreak stage):
    /// whoever sees the caster now saw it cast. Not looked at again later: a caster that its spell carried into view
    /// (Dimension Door), or whose cover of fog it blew away, was not seen casting.
    /// </summary>
    public static void OnInvisibilityBreak(CastContext cast)
    {
        IList<CharacterController> field = cast.Watchers != null ? Field() : null;
        if (field != null)
            cast.Watchers.OfCaster.UnionWith(Onlookers(cast.Request.Caster, field, SightRules.IsClearField(field)));
    }

    /// <summary>The cast has ended (GameManager.FinishCast): the onlookers remember the spell, and its caster whether it visibly did nothing.</summary>
    public static void OnCastFinished(CastContext cast, CastOutcome outcome)
    {
        IList<CharacterController> field = Field();
        if (field == null || outcome == null || !outcome.WasCast)
            return;
        CharacterController caster = cast.Request.Caster;
        SpellData spell = cast.Request.Spell;
        if (caster == null || spell == null)
            return;

        if (cast.Request.Aim?.Target != null && HadNoEffect(cast, outcome))
        {
            NoteFailedSpell(cast, cast.Request.Aim.Target);
            NoteWhyItFailed(cast, cast.Request.Aim.Target);
        }

        if (cast.Watchers == null) // no casting: a held charge delivered, or a spell lost before it went off
            return;
        // A Ring of Counterspells counters as a counterspell does (DMG p.230): the spell reached nobody.
        bool countered = outcome.At == CastStage.Counterspell || outcome.At == CastStage.RingCounterspell;
        bool healed = cast.Result != null ? cast.Result.IsHealingEffect : spell.EffectType == SpellEffectType.Healing;
        int round = GameManager.Instance != null ? GameManager.Instance.CurrentRound : 0;
        foreach (CharacterController onlooker in cast.Watchers.OfCaster)
            onlooker.Memory.Open(caster).NoteSpell(new SpellSeen(spell.SpellId, spell.SpellLevel, cast.Request.Source?.Kind ?? CastSourceKind.PreparedSlot,
                healed, countered, round, countered ? null : cast.Watchers.TargetsSeenBy(onlooker)));
    }

    /// <summary>
    /// The spell reached the creature it was cast at, and its caster sees that nothing came of it: an immunity, a language it
    /// does not understand, silence, a globe, a Shield against missiles, spell resistance. A save is told where it is rolled,
    /// and a touch that misses is no failure of the spell.
    /// </summary>
    private static bool HadNoEffect(CastContext cast, CastOutcome outcome)
    {
        if (cast.AtNobody)
            return false;
        if (outcome.At == CastStage.Globe || outcome.At == CastStage.SwarmImmunity)
            return true;
        SpellResult r = cast.Result;
        // A miss, by concealment too, and a touch that a ward against summoned creatures keeps off (PHB p.266) say why nothing
        // happened, but the spell never reached the target.
        if (r == null || (r.RequiredAttackRoll && !r.AttackHit) || r.SummonedContactBlockedByProtection)
            return false;
        return (r.BlockedByGlobe || r.BlockedBySwarmImmunity || r.MindAffectingImmunityBlocked || r.LanguageNotUnderstood
                || r.SonicBlockedBySilence || r.MagicMissileBlockedByShield || !string.IsNullOrEmpty(r.NoEffectReason)
                || (r.SpellResistanceChecked && !r.SpellResistancePassed));
    }

    /// <summary>Notes who sees the caster now, and who sees each creature the spell is cast at.</summary>
    private static void Watch(CastContext cast, IList<CharacterController> field)
    {
        bool clear = SightRules.IsClearField(field);
        cast.Watchers.OfCaster.UnionWith(Onlookers(cast.Request.Caster, field, clear));
        CastAim aim = cast.Request.Aim;
        if (aim == null)
            return;
        if (aim.AreaTargets != null)
            for (int i = 0; i < aim.AreaTargets.Count; i++)
                WatchTarget(cast.Watchers, aim.AreaTargets[i], field, clear);
        // At a square, the caster's target is whom it means, not whom the spell met.
        if (cast.SquareAim == null && (aim.AreaTargets == null || !aim.AreaTargets.Contains(aim.Target)))
            WatchTarget(cast.Watchers, aim.Target, field, clear);
    }

    private static void WatchTarget(SpellWatchers watchers, CharacterController target, IList<CharacterController> field, bool clear)
    {
        if (target == null || target.Stats == null)
            return;
        HashSet<CharacterController> seeing = watchers.OfTarget(target);
        seeing.UnionWith(Onlookers(target, field, clear));
        if (CanWatch(target))
            seeing.Add(target); // it knows what is cast at itself, when it sees the caster
    }
}

/// <summary>Who saw a spell cast (<see cref="CastContext.Watchers"/>): who saw its caster, and who saw each creature it was cast at.</summary>
internal sealed class SpellWatchers
{
    public readonly HashSet<CharacterController> OfCaster = new HashSet<CharacterController>();
    private readonly Dictionary<CharacterController, HashSet<CharacterController>> _ofTargets = new Dictionary<CharacterController, HashSet<CharacterController>>();

    public HashSet<CharacterController> OfTarget(CharacterController target)
    {
        if (!_ofTargets.TryGetValue(target, out HashSet<CharacterController> seeing))
            _ofTargets.Add(target, seeing = new HashSet<CharacterController>());
        return seeing;
    }

    /// <summary>The running numbers of the targets <paramref name="onlooker"/> saw.</summary>
    public int[] TargetsSeenBy(CharacterController onlooker)
    {
        var seen = new List<int>();
        foreach (KeyValuePair<CharacterController, HashSet<CharacterController>> target in _ofTargets)
            if (target.Value.Contains(onlooker))
                seen.Add(target.Key.EncounterEntityId);
        return seen.ToArray();
    }
}
