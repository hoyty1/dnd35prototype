// ============================================================================
// HidingRules.cs: who has noticed a creature that hides, or that waits and looks like something else
//
// Batch 17 step 10 (docs/designs/fair_sight_batch17.md; readings R19, DR7 and DR35 of the plan, recorded in
// docs/systems/RULES_COVERAGE.md 4.1; CMB-028). One rule for PCs and NPCs. The state is the hider's (CharacterController.Hiding);
// SightRules reads it, and only this file writes it.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

/// <summary>What keeps a creature from being noticed (<see cref="HidingState"/>).</summary>
public enum HidingKind
{
    /// <summary>It hides in cover or concealment: Hide against Spot (PHB p.76).</summary>
    InCover,
    /// <summary>It looks like something else until it moves or attacks: the gargoyle (MM p.113), the cloaker (MM p.36), the darkmantle (MM p.38).</summary>
    HoldingStill,
    /// <summary>It is hard to see even when it moves: the gelatinous cube and the gray ooze (MM p.202).</summary>
    HardToSee
}

/// <summary>From whom one creature is hidden, and the numbers a Spot check against it meets.</summary>
public sealed class HidingState
{
    public HidingKind Kind;
    /// <summary>The Spot DC its entry prints, or 0: then <see cref="HideRoll"/> counts.</summary>
    public int OwnDc;
    /// <summary>Its Hide check without its skill bonus: the d20, what the setting adds, and the penalty for its pace or its attack.</summary>
    public int HideRoll;
    /// <summary>
    /// Who has noticed it, or was on its side when the fight began. From every other foe it is hidden, one that arrives later included.
    /// </summary>
    internal readonly HashSet<CharacterController> Who = new HashSet<CharacterController>();
    /// <summary>The foes whose Spot check has met its present result. Any other rolls one when a turn of its own begins and it could see it (<see cref="HidingRules.OwesCheck"/>).</summary>
    internal readonly HashSet<CharacterController> Checked = new HashSet<CharacterController>();
    /// <summary>The reading of NoticeRules' clock at its last check.</summary>
    internal long CheckedAt;

    internal bool IsUnnoticedBy(CharacterController viewer, CharacterController hider)
        => !Who.Contains(viewer) && TeamUtility.IsEnemy(viewer, hider);

    /// <summary>Nothing is known any more of <paramref name="c"/>: another creature takes its slot (CRE-046).</summary>
    internal void Forget(CharacterController c)
    {
        Who.Remove(c);
        Checked.Remove(c);
    }
}

/// <summary>
/// Hide against Spot (R19; PHB p.76, p.83), at the battle start and after:
/// <list type="bullet">
/// <item><b>At the start</b> a creature with cover (not soft) or concealment from an opponent that would see it rolls Hide once, and each such
/// opponent rolls Spot once for the whole other side (DR7), -1 per 10 ft. On a tie the higher modifier wins, then a new roll (PHB p.64).
/// Who fails does not see it. That decides who is seen, not who is aware, and nobody shares it: a square reaches an ally by a call only
/// (DR12). A creature that is unseen anyway rolls nothing, and with nobody to hide, or nobody to look, no die is rolled.</item>
/// <item><b>Creatures that wait</b> (DR35) need no cover. The Spot DC is the entry's, or their Hide result.
/// <see cref="EncounterAwareness.Decide"/> rolls those checks, because they also decide awareness.</item>
/// <item><b>Afterwards</b> a hider that moves rolls Hide anew, at -5 above half its speed, and at -20 when it attacks, runs or charges, against
/// a new Spot roll of each foe that has not noticed it (+2 for one that remembers its square, DMG p.32). The attack itself is still made from hiding. One that stands without cover and
/// concealment from a foe is seen by it at once. One that held still is noticed by all when it moves or attacks; the cube and the ooze are
/// looked for again, and whoever they touch, or who touches them, has noticed them (delegated RAW reading 2026-12-25). A foe that has made
/// no check yet, because it came later, slept or could not see the place, makes its free one when its turn begins (PHB p.83). An unconscious
/// creature no longer hides.</item>
/// <item>Blindsight, scent within 5 ft. and the like work as against any unseen creature; true seeing does not help (PHB p.296).</item>
/// </list>
/// A line is shown only when somebody spots a hider, or a still creature gives itself away to a foe that had not noticed it.
/// </summary>
public static class HidingRules
{
    /// <summary>The d20 contexts (a scenario can force them).</summary>
    public const string HideDiceContext = "Hide from the other side";
    public const string SpotDiceContext = "Spot a hidden foe";

    public const int FastMovePenalty = -5, AttackPenalty = -20;

    // ── Who waits (pure) ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Whether <paramref name="c"/> is one of the monsters that wait or are transparent (DR35), and awake.</summary>
    internal static bool IsWaiting(CharacterController c)
    {
        CreatureSenses own = c != null && c.Stats != null ? c.Stats.Senses : null;
        return own != null && (own.OwnSpotDc > 0 || own.WaitsByHide) && !EncounterAwareness.IsUnconscious(c);
    }

    /// <summary>
    /// Whether a Spot check of <paramref name="observer"/> can find <paramref name="hider"/> at all: it is conscious, and nothing but the hiding
    /// keeps its eyes from it. What its blindsight reaches needs no check.
    /// </summary>
    internal static bool CouldSpot(CharacterController observer, CharacterController hider)
        => observer != null && observer.Stats != null && !observer.Stats.IsDead && !EncounterAwareness.IsUnconscious(observer)
           && observer.Stats.CanAttemptSkill("Spot") && SightRules.SeesButForHiding(observer, hider) && !OtherSenses.PerceivesByBlindsight(observer, hider);

    /// <summary>What a Spot result against <paramref name="hider"/> gains or loses: -1 per 10 ft. (PHB p.83), a ranger's favored enemy (PHB p.47).</summary>
    internal static int SpotAdjustment(CharacterController observer, CharacterController hider)
        => RangerRules.FavoredEnemySkillBonus(observer.Stats, hider.Stats, "Spot") - EncounterAwareness.DistanceDcModifier(EncounterAwareness.DistanceFeet(observer, hider));

    /// <summary>Whether a Spot result, already adjusted, beats a Hide result (PHB p.64).</summary>
    internal static bool SpotBeatsHide(CharacterController observer, int spot, CharacterController hider, int hide)
        => CharacterController.DoesAttackerWinOpposedCheck(spot,
            SkillSettingRules.Bonus(observer, "Spot") + RangerRules.FavoredEnemySkillBonus(observer.Stats, hider.Stats, "Spot"), hide,
            hider.Stats.GetHideSkillBonusAgainstObserver(observer) + SkillSettingRules.Modifier(hider, "Hide"));

    // ── What sight asks (pure) ───────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Whether <paramref name="subject"/> is hidden from <paramref name="viewer"/>: not noticed, and still in cover or concealment if it needs
    /// that. An outline shows it. <paramref name="at"/>: as if it stood there (null: where it does).
    /// </summary>
    internal static bool IsHiddenFrom(CharacterController viewer, CharacterController subject, CreatureLineOfEffect.Space? at = null)
    {
        HidingState hiding = subject.Hiding;
        if (hiding == null || viewer == null || viewer == subject || !hiding.IsUnnoticedBy(viewer, subject))
            return false;
        return hiding.Kind == HidingKind.InCover ? !EncounterAwareness.IsUnconscious(subject) && SightRules.OffersHidingPlace(viewer, subject, at)
            : !subject.IsOutlinedByFaerieFire && !subject.IsOutlinedByGlitterdust;
    }

    // ── The battle start ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Sets who has not noticed whom as the fight begins, before the first look (SightRecorder.StartOfBattle) and after the awareness, whose
    /// Spot results it uses. A scripted awareness list rolls nothing: who is aware has noticed the creatures that wait.
    /// </summary>
    internal static void StartOfBattle(EncounterAwarenessResult awareness, IList<CharacterController> all, GameManager gameManager)
    {
        for (int i = 0; all != null && i < all.Count; i++)
            if (all[i] != null)
                all[i].Hiding = null;
        if (awareness == null)
            return;

        bool scripted = awareness.Source == AwarenessSource.Scripted;
        List<CharacterController> creatures = awareness.Combatants;
        foreach (CharacterController hider in creatures)
        {
            if (!IsWaiting(hider))
                continue;
            CreatureSenses own = hider.Stats.Senses;
            var hiding = new HidingState
            {
                Kind = own.OwnSpotDc > 0 && !own.OwnSpotDcOnlyWhenStill ? HidingKind.HardToSee : HidingKind.HoldingStill,
                OwnDc = own.OwnSpotDc,
                // A scripted list rolled none: an average check stands for it, for whoever looks later.
                HideRoll = awareness.HideTotals.TryGetValue(hider, out int hide) ? hide - hider.Stats.GetSkillBonus("Hide") : 10
            };
            foreach (AwarenessEntry entry in awareness.Entries)
            {
                if (!TeamUtility.IsEnemy(entry.Creature, hider) || (scripted ? entry.Aware : entry.Noticed.Contains(hider)))
                    hiding.Who.Add(entry.Creature);
                if (scripted || (entry.SpotTotal.HasValue && CouldSpot(entry.Creature, hider)))
                    hiding.Checked.Add(entry.Creature);
            }
            hider.Hiding = hiding;
        }
        if (scripted)
            return;

        // Everybody else that has a place to hide. The pairs come first, so nothing is rolled for nobody.
        var hiders = new List<CharacterController>();
        var watchers = new List<List<CharacterController>>();
        foreach (CharacterController hider in creatures)
        {
            if (hider.Hiding != null || EncounterAwareness.IsUnconscious(hider))
                continue;
            List<CharacterController> from = null;
            foreach (CharacterController observer in creatures)
                if (observer != hider && TeamUtility.IsEnemy(observer, hider) && CouldSpot(observer, hider) && SightRules.OffersHidingPlace(observer, hider, null))
                    (from ??= new List<CharacterController>()).Add(observer);
            if (from == null)
                continue;
            hiders.Add(hider);
            watchers.Add(from);
        }
        if (hiders.Count == 0)
            return;
        for (int i = 0; i < hiders.Count; i++)
        {
            CharacterController hider = hiders[i];
            var hiding = new HidingState { Kind = HidingKind.InCover, HideRoll = RollHide(hider) };
            foreach (CharacterController other in creatures)
                if (!TeamUtility.IsEnemy(other, hider) || (!watchers[i].Contains(other) && HasInPlainView(other, hider)))
                    hiding.Who.Add(other);
            hider.Hiding = hiding;
        }
        foreach (AwarenessEntry entry in awareness.Entries)
        {
            CharacterController observer = entry.Creature;
            int? spot = entry.SpotTotal;
            for (int i = 0; i < hiders.Count; i++)
            {
                if (!watchers[i].Contains(observer))
                    continue;
                if (!spot.HasValue)
                    spot = SkillSettingRules.Roll(observer, "Spot", SpotDiceContext);
                hiders[i].Hiding.Checked.Add(observer);
                if (Spots(observer, hiders[i], spot.Value, gameManager))
                    hiders[i].Hiding.Who.Add(observer);
            }
        }
        foreach (CharacterController hider in hiders)
            EndIfFound(hider, creatures);
    }

    /// <summary>Whether nothing keeps <paramref name="hider"/>, which hides in cover, from <paramref name="viewer"/>: it has no hiding place from its eyes, or is within its blindsight.</summary>
    private static bool HasInPlainView(CharacterController viewer, CharacterController hider)
        => OtherSenses.PerceivesByBlindsight(viewer, hider) || (CouldSpot(viewer, hider) && !SightRules.OffersHidingPlace(viewer, hider, null));

    private static int RollHide(CharacterController hider)
        => SkillSettingRules.Roll(hider, "Hide", HideDiceContext) - hider.Stats.GetSkillBonus("Hide");

    /// <summary>One Spot result against one hider, with its line when it is found.</summary>
    private static bool Spots(CharacterController observer, CharacterController hider, int spotTotal, GameManager gameManager)
    {
        HidingState hiding = hider.Hiding;
        int spot = spotTotal + SpotAdjustment(observer, hider);
        int against = hiding.OwnDc > 0 ? hiding.OwnDc : hiding.HideRoll + hider.Stats.GetHideSkillBonusAgainstObserver(observer);
        bool found = hiding.OwnDc > 0 ? spot >= against : SpotBeatsHide(observer, spot, hider, against);
        string seen = $"Spot {spot} at {EncounterAwareness.DistanceFeet(observer, hider)} ft", needed = $" against {(hiding.OwnDc > 0 ? "DC" : "Hide")} {against}";
        Debug.Log($"[Hiding] {observer.Stats.CharacterName} {(found ? "spots" : "does not spot")} {hider.Stats.CharacterName}: {seen}{needed}");
        if (found)
            NoticeRules.Show(gameManager, "👁", $"{observer.Stats.CharacterName} spots {PartyLog.Found(hider, hider.Stats.CharacterName)}: {seen}{PartyLog.Secret(needed)}.", observer);
        return found;
    }

    // ── During the fight ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary><paramref name="c"/> took a step: one that looked like something else is noticed by whoever sees it.</summary>
    internal static void AfterStep(CharacterController c)
    {
        if (c.Hiding != null && c.Hiding.Kind == HidingKind.HoldingStill)
            GivesItselfAway(c, null, null);
    }

    /// <summary>The end of a move of <paramref name="c"/>: a new Hide check at its pace (PHB p.76), or a new look for one that is hard to see.</summary>
    internal static void AfterMove(CharacterController c, MovePace pace, IList<CharacterController> all = null, GameManager gameManager = null)
        => LookedForAgain(c, pace == MovePace.Headlong ? AttackPenalty : pace == MovePace.Full ? FastMovePenalty : 0, all, gameManager);

    /// <summary><paramref name="c"/> has attacked, from hiding if it was hidden: then it is looked for again at -20 (PHB p.76).</summary>
    internal static void AfterAttack(CharacterController c, IList<CharacterController> all = null, GameManager gameManager = null)
        => LookedForAgain(c, AttackPenalty, all, gameManager);

    /// <summary>The end of <paramref name="c"/>'s turn: movement that no check has answered yet (a grapple's, a push through).</summary>
    internal static void AtTurnEnd(CharacterController c, IList<CharacterController> all, GameManager gameManager)
    {
        if (c == null || c.Hiding == null)
            return;
        NoticeableActivity activity = LastKnownPositionTracker.Ensure(c).Activity;
        if (activity.MovedAt > c.Hiding.CheckedAt)
            AfterMove(c, activity.Pace, all, gameManager);
    }

    private static void LookedForAgain(CharacterController c, int penalty, IList<CharacterController> all, GameManager gameManager)
    {
        HidingState hiding = c != null ? c.Hiding : null;
        if (hiding == null || c.Stats == null || c.Stats.IsDead)
            return;
        if (hiding.Kind == HidingKind.HoldingStill)
        {
            GivesItselfAway(c, all, gameManager);
            return;
        }
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        all ??= gm != null ? gm.GetCombatantsForRules() : null;
        if (all == null)
            return;
        DropLostPlaces(c, all);
        if (c.Hiding == null)
        {
            if (EncounterAwareness.IsUnconscious(c))
                SightRecorder.OnRevealed(c); // struck down on its way
            return;
        }
        hiding.CheckedAt = NoticeRules.Reading;
        bool rolled = false, found = false;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController observer = all[i];
            if (observer == null || observer == c || !hiding.IsUnnoticedBy(observer, c) || !CouldSpot(observer, c))
                continue;
            if (!rolled && hiding.Kind == HidingKind.InCover)
            {
                hiding.HideRoll = RollHide(c) + penalty;
                hiding.Checked.Clear();
            }
            rolled = true;
            hiding.Checked.Add(observer);
            int spot = SkillSettingRules.Roll(observer, "Spot", SpotDiceContext);
            if (LastKnownPositionTracker.Ensure(observer).HasLastKnownPosition(c))
                spot += NoticeRules.SpotRememberedBonus;
            if (!Spots(observer, c, spot, gm))
                continue;
            hiding.Who.Add(observer);
            found = true;
        }
        EndIfFound(c, all);
        if (found)
            SightRecorder.OnRevealed(c);
    }

    private static void GivesItselfAway(CharacterController c, IList<CharacterController> all, GameManager gameManager)
    {
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        all ??= gm != null ? gm.GetCombatantsForRules() : null;
        bool news = false;
        for (int i = 0; all != null && i < all.Count && !news; i++)
            news = all[i] != null && c.Hiding.IsUnnoticedBy(all[i], c);
        c.Hiding = null;
        SightRecorder.OnRevealed(c);
        if (news)
            NoticeRules.Show(gm, "👁", $"{PartyLog.Who(c)} no longer holds still and is plain to see.");
    }

    /// <summary>
    /// Whether <paramref name="observer"/> has a free Spot check to make against <paramref name="hider"/>, which hides from it: it could see it now, and
    /// has made none against its present result, since it came later, was unconscious or did not see the place (PHB p.83).
    /// </summary>
    internal static bool OwesCheck(CharacterController observer, CharacterController hider)
        => hider.Hiding != null && !hider.Hiding.Checked.Contains(observer) && IsHiddenFrom(observer, hider) && CouldSpot(observer, hider);

    /// <summary>
    /// A look with the result <paramref name="spotTotal"/>: the free check that is still owed, or a second one (<see cref="NoticeRules.TryAgain"/>).
    /// True: <paramref name="observer"/> has found it.
    /// </summary>
    internal static bool LookFinds(CharacterController observer, CharacterController hider, int spotTotal, GameManager gameManager)
    {
        if (hider.Hiding == null || !IsHiddenFrom(observer, hider) || !CouldSpot(observer, hider))
            return false;
        hider.Hiding.Checked.Add(observer);
        if (!Spots(observer, hider, spotTotal, gameManager))
            return false;
        NoticedBy(observer, hider);
        return true;
    }

    /// <summary><paramref name="observer"/> was touched by <paramref name="other"/>, or touched it: it takes a transparent or a still creature for what it is.</summary>
    internal static void Touched(CharacterController observer, CharacterController other)
    {
        if (observer != null && other != null && other.Hiding != null && other.Hiding.Kind != HidingKind.InCover)
            NoticedBy(observer, other);
    }

    private static void NoticedBy(CharacterController observer, CharacterController hider)
    {
        hider.Hiding.Who.Add(observer);
        if (SightRules.Sees(observer, hider))
            SightRecorder.Saw(observer, hider);
    }

    /// <summary>
    /// Whoever could see a hider that has neither cover nor concealment from it any more has seen it, for good (PHB p.76). One that is
    /// unconscious hides no more, as none does at the start.
    /// </summary>
    internal static void DropLostPlaces(IList<CharacterController> all)
    {
        for (int i = 0; i < all.Count; i++)
            if (all[i] != null && all[i].Hiding != null)
                DropLostPlaces(all[i], all);
    }

    private static void DropLostPlaces(CharacterController hider, IList<CharacterController> all)
    {
        if (hider.Hiding.Kind != HidingKind.InCover)
            return;
        if (EncounterAwareness.IsUnconscious(hider))
        {
            hider.Hiding = null;
            return;
        }
        for (int i = 0; i < all.Count; i++)
            if (all[i] != null && all[i] != hider && hider.Hiding.IsUnnoticedBy(all[i], hider) && HasInPlainView(all[i], hider))
                hider.Hiding.Who.Add(all[i]);
        EndIfFound(hider, all);
    }

    /// <summary>A creature that every living foe has noticed no longer hides, not from one that comes later either: it is observed (PHB p.76).</summary>
    private static void EndIfFound(CharacterController hider, IList<CharacterController> all)
    {
        if (hider.Hiding.Kind != HidingKind.InCover)
            return;
        for (int i = 0; i < all.Count; i++)
            if (all[i] != null && all[i] != hider && all[i].Stats != null && !all[i].Stats.IsDead && hider.Hiding.IsUnnoticedBy(all[i], hider))
                return;
        hider.Hiding = null;
    }
}
