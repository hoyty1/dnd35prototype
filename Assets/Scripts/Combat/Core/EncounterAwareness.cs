using System.Collections.Generic;

/// <summary>Why a creature is aware or unaware at the start of a battle (<see cref="EncounterAwareness"/>).</summary>
public enum AwarenessReason
{
    /// <summary>It heard at least one opponent (PHB p.78-79; R8).</summary>
    Heard,
    /// <summary>A formian of its group heard the other side (hive mind, MM p.108).</summary>
    HiveMind,
    /// <summary>It heard no opponent: every Listen comparison failed.</summary>
    Unheard,
    /// <summary>It is deafened: it fails every Listen check (PHB p.307; DMG p.300).</summary>
    Deafened,
    /// <summary>It is inside a silence: no noise enters the area (PHB p.279).</summary>
    Silenced,
    /// <summary>
    /// It is unconscious (dying, stable, knocked out or magically asleep: DMG p.301 "knocked out and helpless"): it makes
    /// no Listen check (delegated RAW reading, 2026-12-20; the natural sleeper's -10 of PHB p.79 is not modelled).
    /// </summary>
    Unconscious,
    /// <summary>
    /// No opponent can be heard: each is inside a silence (PHB p.279), incorporeal and moving quietly (MM p.311) or
    /// unconscious (it makes no noise of approach; delegated RAW reading, 2026-12-20).
    /// </summary>
    NoOpponentAudible,
    /// <summary>
    /// It has no opponent in the battle; it counts as aware (delegated RAW reading, 2026-12-20: there is no one to be
    /// surprised by, PHB p.137).
    /// </summary>
    NoOpponent,
    /// <summary>
    /// An ally on its side was aware by its own hearing and warned it before contact (combat basics step 22d; the owner's
    /// decision of 2026-12-21, "share awareness"; DMG p.23, PHB p.137). The warning is a silent gesture, touch or word: no
    /// sense condition (deafened, silenced or blinded) bars it, and it calls for no Listen check by the other side
    /// (delegated RAW reading, 2026-12-21). An unconscious or magically asleep creature cannot be warned.
    /// </summary>
    Warned,
    /// <summary>The scenario harness set the aware list (no dice, no log line).</summary>
    Scripted,
}

/// <summary>Where an <see cref="EncounterAwarenessResult"/> came from.</summary>
public enum AwarenessSource
{
    /// <summary>The rule (<see cref="EncounterAwareness.Decide"/>): dice rolled and one log line per creature.</summary>
    Rule,
    /// <summary>A list given by the scenario harness (ScenarioHooks.AwarenessOverride): no dice and no log line.</summary>
    Scripted,
}

/// <summary>
/// One creature's awareness at the start of a battle, with the numbers its log line shows. <see cref="ListenTotal"/>,
/// <see cref="NamedDc"/> and <see cref="HeardCount"/> carry values only for <see cref="AwarenessReason.Heard"/> and
/// <see cref="AwarenessReason.Unheard"/> (a <see cref="AwarenessReason.HiveMind"/> entry keeps its own Listen total, if it
/// rolled one, with NamedDc 0); every other reason leaves them 0.
/// </summary>
public sealed class AwarenessEntry
{
    public CharacterController Creature;
    public bool Aware;
    public AwarenessReason Reason;
    /// <summary>
    /// Its reason by its own hearing (Heard, Unheard, Deafened, Silenced, Unconscious, NoOpponentAudible, NoOpponent),
    /// before the hive mind or an ally's warning (step 22d) changed <see cref="Reason"/>; Scripted for a scripted result.
    /// </summary>
    public AwarenessReason OwnReason;
    /// <summary>Its Listen result (the d20 plus its modifier, which can be negative); 0 when it rolled none.</summary>
    public int ListenTotal;
    /// <summary>Whether it made a Listen check.</summary>
    public bool Listened;
    /// <summary>
    /// The opponent its line names: the one it heard most easily (lowest DC), or, when it heard no one, the one it came
    /// closest to hearing; for <see cref="AwarenessReason.HiveMind"/>, the formian that heard the other side; for
    /// <see cref="AwarenessReason.Warned"/>, the ally that warned it.
    /// </summary>
    public CharacterController Named;
    /// <summary>The DC of the named opponent (its Move Silently result, or 0, plus the distance term); 0 for HiveMind and Warned.</summary>
    public int NamedDc;
    /// <summary>How many opponents it heard.</summary>
    public int HeardCount;
    /// <summary>Its log line (null for a scripted result).</summary>
    public string Line;
}

/// <summary>
/// The awareness decided at the start of a battle (combat basics step 22b, CMB-028): who is aware of its opponents. Stored
/// by GameManager.StartCombat (<c>GameManager.BattleStartAwareness</c>) for step 22c's surprise round; it changes no turn
/// by itself.
/// </summary>
public sealed class EncounterAwarenessResult
{
    private readonly HashSet<CharacterController> _aware = new HashSet<CharacterController>();

    public readonly AwarenessSource Source;
    /// <summary>The combatants the decision covered, in the order given.</summary>
    public readonly List<CharacterController> Combatants;
    /// <summary>One entry per combatant, in the order given.</summary>
    public readonly List<AwarenessEntry> Entries = new List<AwarenessEntry>();

    public EncounterAwarenessResult(AwarenessSource source, IReadOnlyList<CharacterController> combatants)
    {
        Source = source;
        Combatants = combatants != null ? new List<CharacterController>(combatants) : new List<CharacterController>();
    }

    internal void Add(AwarenessEntry entry)
    {
        Entries.Add(entry);
        if (entry.Aware && entry.Creature != null)
            _aware.Add(entry.Creature);
    }

    /// <summary>Whether <paramref name="c"/> is aware of its opponents (false for a creature the decision did not cover).</summary>
    public bool IsAware(CharacterController c) => c != null && _aware.Contains(c);

    public int AwareCount => _aware.Count;

    /// <summary>Every combatant is aware.</summary>
    public bool AllAware => _aware.Count == Entries.Count;

    /// <summary>No combatant is aware.</summary>
    public bool NoneAware => _aware.Count == 0;

    /// <summary>Some but not all combatants are aware: the case in which a surprise round would be run (PHB p.137; R7).</summary>
    public bool SomeAware => !AllAware && !NoneAware;

    /// <summary>The entry of <paramref name="c"/>, or null.</summary>
    public AwarenessEntry EntryOf(CharacterController c)
    {
        for (int i = 0; i < Entries.Count; i++)
            if (Entries[i].Creature == c)
                return Entries[i];
        return null;
    }

    /// <summary>The log lines, one per combatant, in order (empty for a scripted result).</summary>
    public List<string> LogLines
    {
        get
        {
            var lines = new List<string>();
            for (int i = 0; i < Entries.Count; i++)
                if (!string.IsNullOrEmpty(Entries[i].Line))
                    lines.Add(Entries[i].Line);
            return lines;
        }
    }
}

/// <summary>
/// Awareness at the start of a battle by hearing (combat basics step 22b; CMB-028; the owner's Q5 answer "Yes, use
/// hearing", 2026-12-02), shared within a side (step 22d; the owner's answer "share awareness", 2026-12-21). A pure, actor-agnostic rule: PCs and NPCs alike, no UI and no AI state; the caller shows the
/// lines. Rules applied (delegated RAW readings R8 and R9, D6-D8, recorded in docs/systems/RULES_COVERAGE.md 4.1):
/// <list type="bullet">
/// <item>The two sides approach out of sight and meet at the arena's starting layout (D6; DMG p.22 leaves the dungeon
/// case to the DM). Awareness is decided before contact, by hearing; sight is not rolled (D8; batch 17 adds it).</item>
/// <item>Each creature with an Intelligence score approaches moving quietly (D7): it makes one Move Silently check, with
/// its armor check penalty (PHB p.79; half speed, off the map, costs nothing). A mindless creature does not: its DC is 0,
/// the PHB Listen table's nearest row (people talking, PHB p.78).</item>
/// <item>Each creature makes one Listen check (PHB p.78) and compares it with each opponent's DC: that opponent's Move
/// Silently result, or 0, plus 1 per 10 ft between their starting spaces (PHB p.78), measured by batch 16's 3D creature
/// distance (R9). The table's note lets a Move Silently result replace the DC, and the listener hears when its result
/// equals or exceeds it (PHB p.64, the opposed check). Any result counts, a negative one included. A ranger's favored
/// enemy bonus applies against a creature of a favored type (PHB p.47).</item>
/// <item>A creature that hears at least one opponent is aware. A deafened creature fails every Listen check (PHB p.307).
/// A creature inside a silence cannot be heard and hears nothing: no noise issues from or enters the area (PHB p.279; the
/// silenced creature itself, as the game models Silence, SPL-166). An incorporeal creature that moves quietly (D7) cannot
/// be heard (MM p.311: it moves silently and cannot be heard if it does not wish to be). An unconscious creature (dying,
/// stable, knocked out, magically asleep; DMG p.301) makes no Listen check and is not approaching, so it makes no noise
/// (delegated RAW reading, 2026-12-20). A creature with no opponent counts as aware (delegated RAW reading, 2026-12-20).
/// A formian group shares awareness (hive mind, MM p.108): one aware formian makes every formian on its side aware.</item>
/// <item>Awareness is shared within a side (combat basics step 22d; the owner's decision of 2026-12-21, "share awareness";
/// DMG p.23: the orc lookout warns his comrades, and the surprise round is stated per side, when only one side is aware
/// of the other; PHB p.137: Lidda hears the snarling and warns the party, so neither side is surprised). After every
/// creature's own hearing and the hive mind, each side (the creatures of one team, TeamUtility.IsAlly) with at least one
/// creature aware by its own hearing warns every other creature of that side that can be warned (a hive-mind side always
/// holds its hearer). Delegated RAW readings (2026-12-21): every conscious creature is warned, whatever its type or
/// Intelligence (the per-side wording of the surprise round); the warning is a silent gesture, touch or word, so no
/// sense condition (deafened, silenced or blinded) bars it and the other side makes no Listen check for it (DMG p.22's
/// aware side that gives itself away to its foes is a different case, which a silent signal does not trigger); an
/// unconscious or magically asleep creature cannot be warned and stays unaware. A scripted list
/// (<see cref="FromList"/>) is taken as written, with no sharing, so a scenario can still set a mixed side (the DMG's
/// scout ahead of her party).</item>
/// <item>Not covered (batch 17, fair sight): sight (D8) and the non-visual special senses (blindsight, blindsense and
/// tremorsense, MM p.306-307, p.315; scent, MM p.314), which notice a creature in range without a Listen check.</item>
/// </list>
/// Dice order: every quiet mover's Move Silently in combatant order, then every listener's Listen in combatant order; the
/// hive mind and the warning roll no dice.
/// </summary>
public static class EncounterAwareness
{
    /// <summary>The d20 context of a Listen check at the battle start (a scenario can force it).</summary>
    public const string ListenDiceContext = "Listen at the battle start (awareness)";

    /// <summary>The d20 context of a Move Silently check at the battle start (a scenario can force it).</summary>
    public const string MoveSilentlyDiceContext = "Move Silently at the battle start (awareness)";

    /// <summary>The prefix of every awareness log line.</summary>
    public const string LinePrefix = "Awareness: ";

    /// <summary>
    /// A skill check: the creature, the skill, the dice context. Returns whether the check was made; <paramref name="total"/>
    /// is its result (d20 plus modifier, which can be negative). The default checks CharacterStats.CanAttemptSkill, then
    /// rolls CharacterStats.RollSkillCheck (a deafened listener never reaches it: <see cref="CannotHear"/>).
    /// </summary>
    public delegate bool SkillCheck(CharacterController creature, string skill, string diceContext, out int total);

    private static readonly SkillCheck DefaultCheck = DefaultSkillCheck;

    private static bool DefaultSkillCheck(CharacterController c, string skill, string ctx, out int total)
    {
        total = 0;
        if (c == null || c.Stats == null || !c.Stats.CanAttemptSkill(skill))
            return false;
        total = c.Stats.RollSkillCheck(skill, ctx);
        return true;
    }

    /// <summary>D7: a creature with an Intelligence score approaches moving quietly; a mindless one does not.</summary>
    public static bool MovesQuietly(CharacterController c)
        => c != null && c.Stats != null && c.Stats.HasIntelligence();

    /// <summary>Whether <paramref name="c"/> is unconscious: dying, stable, knocked out or magically asleep (DMG p.301).</summary>
    public static bool IsUnconscious(CharacterController c)
        => c != null && (c.IsUnconscious || c.HasConditionDirect(CombatConditionType.Asleep));

    /// <summary>
    /// Why no one can hear <paramref name="c"/>, or null: inside a silence (PHB p.279), incorporeal and moving quietly
    /// (MM p.311), or unconscious and not approaching (delegated RAW reading, 2026-12-20).
    /// </summary>
    public static string InaudibleReason(CharacterController c)
    {
        if (c == null)
            return null;
        if (AuraEffectRules.IsSilenced(c))
            return "inside a silence";
        if (c.IsIncorporeal && MovesQuietly(c))
            return "incorporeal";
        if (IsUnconscious(c))
            return "unconscious";
        return null;
    }

    /// <summary>Whether no one can hear <paramref name="c"/> (<see cref="InaudibleReason"/>).</summary>
    public static bool CannotBeHeard(CharacterController c) => InaudibleReason(c) != null;

    /// <summary>
    /// Whether nothing but its wish keeps <paramref name="c"/> from being heard: an incorporeal creature cannot be heard if it does
    /// not wish to be (MM p.311), and is neither in a silence nor unconscious. One that calls out is heard (NoticeRules).
    /// </summary>
    internal static bool IsQuietOnlyByChoice(CharacterController c)
        => c != null && c.IsIncorporeal && !AuraEffectRules.IsSilenced(c) && !IsUnconscious(c);

    /// <summary>
    /// Why <paramref name="c"/> cannot hear at all, or null: unconscious (DMG p.301), deafened (PHB p.307) or inside a
    /// silence (PHB p.279).
    /// </summary>
    public static AwarenessReason? CannotHear(CharacterController c)
    {
        if (c == null)
            return null;
        if (IsUnconscious(c))
            return AwarenessReason.Unconscious;
        if (c.IsDeaf())
            return AwarenessReason.Deafened;
        if (AuraEffectRules.IsSilenced(c))
            return AwarenessReason.Silenced;
        return null;
    }

    /// <summary>The distance in feet between two creatures' spaces (batch 16's 3D creature distance; R9).</summary>
    public static int DistanceFeet(CharacterController listener, CharacterController mover)
    {
        int squares = listener.GetMinimumDistanceToTarget(mover, chebyshev: false);
        if (squares == int.MaxValue || squares < 0)
            squares = 0;
        return squares * VerticalGeometry.FeetPerSquare;
    }

    /// <summary>The Listen DC term for distance: +1 per 10 ft (PHB p.78).</summary>
    public static int DistanceDcModifier(int feet) => feet <= 0 ? 0 : feet / 10;

    /// <summary>
    /// The aware set for <paramref name="combatants"/> at their current spaces (GameManager.StartCombat calls this after
    /// placement, so these are the starting spaces). Dead creatures and nulls are left out. <paramref name="check"/>
    /// replaces the skill roll (a static suite gives fixed results); null rolls the real checks.
    /// </summary>
    public static EncounterAwarenessResult Decide(IReadOnlyList<CharacterController> combatants, SkillCheck check = null)
    {
        List<CharacterController> living = Living(combatants);
        var result = new EncounterAwarenessResult(AwarenessSource.Rule, living);
        SkillCheck roll = check ?? DefaultCheck;

        // 1. Every quiet mover's one Move Silently check (D7), in order; a creature no one can hear (silenced, incorporeal,
        //    unconscious) makes none. Any result counts, a negative one included.
        var moveSilently = new Dictionary<CharacterController, int>();
        for (int i = 0; i < living.Count; i++)
        {
            CharacterController c = living[i];
            if (!MovesQuietly(c) || CannotBeHeard(c) || !HasOpponent(c, living))
                continue;
            if (roll(c, "Move Silently", MoveSilentlyDiceContext, out int total))
                moveSilently[c] = total;
        }

        // 2. Every listener's one Listen check, compared with each opponent's DC.
        var entries = new AwarenessEntry[living.Count];
        for (int i = 0; i < living.Count; i++)
        {
            CharacterController listener = living[i];
            var entry = new AwarenessEntry { Creature = listener };
            entries[i] = entry;
            if (!HasOpponent(listener, living))
            {
                // Delegated RAW reading (2026-12-20): with no opponent there is no one to be surprised by (PHB p.137).
                entry.Aware = true;
                entry.Reason = AwarenessReason.NoOpponent;
                entry.Line = LinePrefix + Name(listener) + " has no opponent.";
                continue;
            }

            AwarenessReason? deaf = CannotHear(listener);
            if (deaf.HasValue)
            {
                entry.Reason = deaf.Value;
                entry.Line = LinePrefix + Name(listener) + (deaf.Value == AwarenessReason.Unconscious
                    ? " is unconscious and hears no one."
                    : deaf.Value == AwarenessReason.Deafened
                        ? " is deafened and hears no one."
                        : " is inside a silence and hears no one.");
                continue;
            }

            bool anyAudible = false;
            var inaudible = new List<string>();
            for (int j = 0; j < living.Count && !anyAudible; j++)
            {
                if (!IsOpponent(listener, living[j]))
                    continue;
                string why = InaudibleReason(living[j]);
                if (why == null)
                    anyAudible = true;
                else if (!inaudible.Contains(why))
                    inaudible.Add(why);
            }
            if (!anyAudible)
            {
                entry.Reason = AwarenessReason.NoOpponentAudible;
                entry.Line = LinePrefix + Name(listener) + " hears no one: every opponent is " + JoinOr(inaudible) + ".";
                continue;
            }

            bool listened = roll(listener, "Listen", ListenDiceContext, out int listen);
            entry.Listened = listened;
            entry.ListenTotal = listened ? listen : 0;
            if (!listened)
            {
                entry.Reason = AwarenessReason.Unheard;
                entry.Line = LinePrefix + Name(listener) + " cannot make a Listen check and hears no one.";
                continue;
            }

            CharacterController best = null;
            int bestMargin = int.MinValue, bestDc = 0, bestFeet = 0, bestFavored = 0;
            for (int j = 0; j < living.Count; j++)
            {
                CharacterController mover = living[j];
                if (!IsOpponent(listener, mover) || CannotBeHeard(mover))
                    continue;
                int feet = DistanceFeet(listener, mover);
                int dc = BaseDc(mover, moveSilently) + DistanceDcModifier(feet);
                int favored = listener.Stats != null && mover.Stats != null
                    ? RangerRules.FavoredEnemySkillBonus(listener.Stats, mover.Stats, "Listen")
                    : 0;
                // PHB p.64: the Listen result must equal or exceed the Move Silently result (here the DC).
                int margin = listen + favored - dc;
                if (margin >= 0)
                    entry.HeardCount++;
                if (best == null || margin > bestMargin)
                {
                    best = mover;
                    bestMargin = margin;
                    bestDc = dc;
                    bestFeet = feet;
                    bestFavored = favored;
                }
            }

            entry.Named = best;
            entry.NamedDc = bestDc;
            entry.Aware = entry.HeardCount > 0;
            entry.Reason = entry.Aware ? AwarenessReason.Heard : AwarenessReason.Unheard;
            string dcText = DcText(best, moveSilently, bestFeet);
            string favoredText = bestFavored != 0 ? " (favored enemy +" + bestFavored + ")" : "";
            if (entry.Aware)
            {
                string more = entry.HeardCount > 1 ? " (and " + (entry.HeardCount - 1) + " more)" : "";
                entry.Line = LinePrefix + Name(listener) + " hears " + Name(best) + more + ": Listen " + entry.ListenTotal
                    + favoredText + " against " + dcText + ".";
            }
            else
            {
                entry.Line = LinePrefix + Name(listener) + " hears no one: Listen " + entry.ListenTotal + favoredText
                    + "; the easiest to hear, " + Name(best) + ", needed " + dcText + ".";
            }
        }

        for (int i = 0; i < entries.Length; i++)
            entries[i].OwnReason = entries[i].Reason;

        // 3. The formian hive mind (MM p.108): one aware formian makes its whole group aware.
        for (int i = 0; i < entries.Length; i++)
        {
            AwarenessEntry entry = entries[i];
            if (entry.Aware || !HasHiveMind(entry.Creature))
                continue;
            for (int j = 0; j < entries.Length; j++)
            {
                AwarenessEntry mate = entries[j];
                if (j == i || mate.Reason != AwarenessReason.Heard || !HasHiveMind(mate.Creature)
                    || mate.Creature.Team != entry.Creature.Team)
                    continue;
                entry.Aware = true;
                entry.Reason = AwarenessReason.HiveMind;
                entry.Named = mate.Creature;
                entry.NamedDc = 0;
                entry.HeardCount = 0;
                entry.Line = LinePrefix + Name(entry.Creature) + " is aware through the hive mind: " + Name(mate.Creature)
                    + " heard the other side.";
                break;
            }
        }

        // 4. Awareness is shared within a side (step 22d; the owner's decision, 2026-12-21): an ally aware by its own
        //    hearing warns every creature of its side that can be warned. No dice.
        ShareWithinSides(entries);

        for (int i = 0; i < entries.Length; i++)
            result.Add(entries[i]);
        return result;
    }

    /// <summary>
    /// Whether <paramref name="c"/> can be warned by an ally at the battle start (step 22d): not if it is unconscious or
    /// magically asleep (DMG p.301; the reading step 22b applies to its own hearing). Any conscious ally can be warned by
    /// a gesture, a touch or a word, so no sense condition (deafened, silenced or blinded) bars a warning (delegated RAW
    /// reading, 2026-12-21).
    /// </summary>
    public static bool CanBeWarned(CharacterController c) => c != null && !IsUnconscious(c);

    /// <summary>
    /// Step 22d: each unaware creature that can be warned and has an ally aware by its own hearing becomes aware, warned
    /// by the first such ally in combatant order. A side aware through the hive mind always holds the formian that heard,
    /// so that formian is the warner. A warned creature's line keeps what its own hearing found and names the ally.
    /// </summary>
    private static void ShareWithinSides(AwarenessEntry[] entries)
    {
        for (int i = 0; i < entries.Length; i++)
        {
            AwarenessEntry entry = entries[i];
            if (entry.Aware || !CanBeWarned(entry.Creature))
                continue;
            // Only a hearer warns: a side with a hive-mind formian always holds the formian that heard (the hive mind
            // needs one of the same team), so a search for hive-mind warners could never find one first.
            AwarenessEntry warner = FirstAwareAlly(entries, i, AwarenessReason.Heard);
            if (warner == null)
                continue;
            string own = entry.Line ?? (LinePrefix + Name(entry.Creature) + " hears no one.");
            if (own.EndsWith("."))
                own = own.Substring(0, own.Length - 1);
            entry.Aware = true;
            entry.Reason = AwarenessReason.Warned;
            entry.Named = warner.Creature;
            entry.NamedDc = 0;
            entry.HeardCount = 0;
            entry.Line = own + "; warned by its ally " + Name(warner.Creature) + ", it is aware.";
        }
    }

    private static AwarenessEntry FirstAwareAlly(AwarenessEntry[] entries, int self, AwarenessReason reason)
    {
        for (int j = 0; j < entries.Length; j++)
        {
            AwarenessEntry mate = entries[j];
            if (j != self && mate.Aware && mate.Reason == reason && TeamUtility.IsAlly(mate.Creature, entries[self].Creature))
                return mate;
        }
        return null;
    }

    /// <summary>
    /// A result from a given aware list (the scenario harness's awareness=all or scripted list): no dice and no log line.
    /// A combatant in <paramref name="aware"/> is aware; any other is not. Taken as written: no sharing within a side
    /// (step 22d), so a scenario can set a mixed side.
    /// </summary>
    public static EncounterAwarenessResult FromList(IReadOnlyList<CharacterController> combatants, IEnumerable<CharacterController> aware)
    {
        List<CharacterController> living = Living(combatants);
        var set = aware != null ? new HashSet<CharacterController>(aware) : new HashSet<CharacterController>();
        var result = new EncounterAwarenessResult(AwarenessSource.Scripted, living);
        for (int i = 0; i < living.Count; i++)
            result.Add(new AwarenessEntry { Creature = living[i], Aware = set.Contains(living[i]), Reason = AwarenessReason.Scripted, OwnReason = AwarenessReason.Scripted });
        return result;
    }

    private static List<CharacterController> Living(IReadOnlyList<CharacterController> combatants)
    {
        var living = new List<CharacterController>();
        if (combatants == null)
            return living;
        for (int i = 0; i < combatants.Count; i++)
        {
            CharacterController c = combatants[i];
            if (c != null && c.Stats != null && !c.Stats.IsDead && !living.Contains(c))
                living.Add(c);
        }
        return living;
    }

    private static bool IsOpponent(CharacterController a, CharacterController b)
        => a != null && b != null && a != b && TeamUtility.IsEnemy(a, b);

    private static bool HasOpponent(CharacterController c, List<CharacterController> living)
    {
        for (int i = 0; i < living.Count; i++)
            if (IsOpponent(c, living[i]))
                return true;
        return false;
    }

    internal static bool HasHiveMind(CharacterController c)
        => c != null && c.Stats != null && c.Stats.HasCreatureTag(CharacterStats.HiveMindTag);

    private static int BaseDc(CharacterController mover, Dictionary<CharacterController, int> moveSilently)
        => moveSilently.TryGetValue(mover, out int ms) ? ms : 0;

    private static string DcText(CharacterController mover, Dictionary<CharacterController, int> moveSilently, int feet)
    {
        int mod = DistanceDcModifier(feet);
        string distance = " + " + mod + " (" + feet + " ft)";
        return moveSilently.TryGetValue(mover, out int ms)
            ? "Move Silently " + ms + distance
            : "DC 0" + distance + ", not moving quietly";
    }

    private static string JoinOr(List<string> parts)
    {
        if (parts.Count == 0)
            return "inaudible";
        if (parts.Count == 1)
            return parts[0];
        return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " or " + parts[parts.Count - 1];
    }

    private static string Name(CharacterController c)
        => c == null ? "?" : (c.Stats != null && !string.IsNullOrEmpty(c.Stats.CharacterName) ? c.Stats.CharacterName : c.name);
}
