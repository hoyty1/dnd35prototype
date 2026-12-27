// ============================================================================
// CallRules.cs: telling an ally where a foe stands that it cannot see
//
// Batch 17 step 7b (docs/designs/fair_sight_batch17.md; R23, DR12 and DR34 of the plan, recorded in
// docs/systems/RULES_COVERAGE.md 4.1). One rule for PCs and NPCs. With SightRecorder and NoticeRules the only writer of
// sightings.
// ============================================================================
using System.Collections.Generic;

/// <summary>
/// The one call of a creature's round, at the end of its turn (DR12; PHB p.144, speaking is a free action): it tells every ally
/// that hears and understands it the square, and the height, where it believes a foe to be, when that is news to the ally.
/// <list type="bullet">
/// <item><b>News</b> is a square the caller learned later than the last one the ally knew, and another than the ally believes in
/// or has found wrong since (<see cref="LastKnownPositionTracker.IsNewsFrom"/>). So what an ally sees itself is never news, an old
/// square replaces no newer one, and an ally that found a square empty is not sent back to it, but may be told another. The
/// caller may be wrong: it tells what it believes, not where the foe is.</item>
/// <item><b>Who calls:</b> a creature that can take free actions (not a nauseated or panicked one, DMG p.301) and decide what it
/// does (not a confused one, PHB p.212), knows a language, can speak (<see cref="CharacterStats.NoSpeechTag"/>; not in an
/// animal's form, PHB p.37) and is not silenced. It has just had a turn, so it is never flat-footed. It gives away no friend: a
/// charmed or controlled creature says nothing of its charmer or master (PHB p.209; <see cref="CharmRules.RefusesToHarm"/>).</item>
/// <item><b>Who hears:</b> an ally that is conscious, not deafened, not silenced and knows a language
/// (<see cref="LanguageDependentRules"/>; a hellwasp swarm only while it has its hive mind, MM p.238). No Listen check, whatever
/// the distance.</item>
/// <item><b>Without words:</b> telepathy reaches every ally in its range that knows a language (MM p.316), the formians' hive
/// mind every conscious formian of the side (MM p.108). Neither needs hearing, and neither is heard.</item>
/// </list>
/// Spoken words are heard by the foes too, an incorporeal creature's as well (NoticeRules.CalledOut). The warning at the battle start is no call: it names no
/// square (DR34, EncounterAwareness). Rolls nothing.
/// </summary>
public static class CallRules
{
    private enum Channel { None, Speech, Thought }

    /// <summary>The call of <paramref name="speaker"/> at the end of its turn (GameManager.RunEndOfTurnEffects, once everybody has looked around).</summary>
    internal static void AtTurnEnd(CharacterController speaker, List<CharacterController> all, GameManager gameManager)
    {
        if (all == null || !IsInPlay(speaker) || !CanCall(speaker))
            return;
        LastKnownPositionTracker knows = speaker.GetComponent<LastKnownPositionTracker>();
        if (knows == null)
            return;

        List<string> places = null;
        bool aloud = false;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController foe = all[i];
            if (!IsInPlay(foe) || !knows.HasLastKnownPosition(foe) || !TeamUtility.IsEnemy(speaker, foe)
                || CharmRules.RefusesToHarm(speaker, foe))
                continue;
            for (int j = 0; j < all.Count; j++)
            {
                CharacterController ally = all[j];
                if (ally == speaker || !IsInPlay(ally) || !TeamUtility.IsAlly(speaker, ally) || !TeamUtility.IsEnemy(ally, foe))
                    continue;
                LastKnownPositionTracker allyKnows = LastKnownPositionTracker.Ensure(ally);
                if (!allyKnows.IsNewsFrom(knows, foe))
                    continue;
                Channel channel = ChannelTo(speaker, ally);
                if (channel == Channel.None)
                    continue;
                allyKnows.LearnFrom(knows, foe);
                aloud |= channel == Channel.Speech;
                string place = NoticeRules.PlaceText(knows.GetLastKnownPosition(foe).Value, knows.GetLastKnownElevation(foe) ?? 0);
                places ??= new List<string>();
                if (!places.Contains(place))
                    places.Add(place);
            }
        }
        if (places == null)
            return;

        if (aloud)
            NoticeRules.CalledOut(speaker);
        // Nobody but its allies knows what a creature tells them without a sound.
        NoticeRules.Show(gameManager, "📣", PartyLog.Who(speaker) + (aloud ? " calls out" : " tells its allies without a sound")
            + " where an unseen foe is: " + string.Join("; ", places) + ".", aloud ? null : speaker);
    }

    /// <summary>
    /// Whether <paramref name="c"/> can tell anybody anything now: it may take a free action (PHB p.144) and is master of what it
    /// does. A nauseated creature takes a move action and nothing else, a panicked one only flees (DMG p.301).
    /// </summary>
    private static bool CanCall(CharacterController c)
        => !ConditionRules.DeniesAllActions(c) && !EncounterAwareness.IsUnconscious(c) && !c.HasCondition(CombatConditionType.Confused)
           && !c.HasCondition(CombatConditionType.Nauseated) && !c.HasCondition(CombatConditionType.Panicked);

    /// <summary>Whether <paramref name="c"/> can say something in a language.</summary>
    internal static bool CanSpeak(CharacterController c)
        => c != null && c.Stats != null && LanguageDependentRules.HasLanguage(c.Stats) && !c.Stats.HasCreatureTag(CharacterStats.NoSpeechTag)
           && !WildShapeRules.IsWildShaped(c.Stats) && !AuraEffectRules.IsSilenced(c);

    /// <summary>How <paramref name="speaker"/> reaches <paramref name="ally"/>: by thought when it can, else by speech.</summary>
    private static Channel ChannelTo(CharacterController speaker, CharacterController ally)
    {
        if (EncounterAwareness.IsUnconscious(ally)
            || (ally.Stats.HasCreatureTag(CharacterStats.SwarmHiveMindTag) && !SwarmRules.HasIntelligenceAndHiveMind(ally.Stats)))
            return Channel.None;
        if (EncounterAwareness.HasHiveMind(speaker) && EncounterAwareness.HasHiveMind(ally))
            return Channel.Thought;
        int telepathy = SpellLikeAbilityRules.TelepathyFeet(speaker.Stats);
        if (telepathy > 0 && EncounterAwareness.DistanceFeet(speaker, ally) <= telepathy
            && LanguageDependentRules.Problem(speaker, ally, telepathic: true) == null)
            return Channel.Thought;
        return CanSpeak(speaker) && LanguageDependentRules.Problem(speaker, ally) == null ? Channel.Speech : Channel.None;
    }

    private static bool IsInPlay(CharacterController c)
        => c != null && c.Stats != null && !c.Stats.IsDead && !c.IsRemovedFromPlay && c.gameObject.activeInHierarchy;
}
