using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// What the player reads in the combat log (batch 17 step 22b; docs/designs/fair_sight_batch17.md Q4). Whoever writes a line that
/// prints a creature's armor class, hit points or defenses wraps that part in a tag that names the creature, with
/// <see cref="Ac"/>, <see cref="Hp"/>, <see cref="HpChange"/>, <see cref="Mitigation"/>, <see cref="Prevented"/> or <see cref="Hide"/>,
/// and its name in <see cref="Who(CharacterController)"/> (step 22d);
/// CombatUI.ShowCombatLog sends every line through <see cref="Filter"/> after the harness has read it.
/// <list type="bullet">
/// <item>Under open information the drawn line is the line without the tags, as it always was.</item>
/// <item>Under fair information the wrapped part of a stranger (<see cref="PartyView.IsOwn"/>) is left out as well, or, for damage that
/// was prevented, replaced by <see cref="SomePrevented"/> or <see cref="AllPrevented"/>. A line that held nothing else goes with it.</item>
/// <item>Roll totals, hit or miss, the damage dealt and a creature's fall stay (Q4).</item>
/// <item>A creature that the map does not draw is "something" (step 22d), with its square left out (<see cref="Place"/>). A name without
/// a tag is replaced only when nobody in view bears it (<see cref="WithoutUnseenNames"/>): what that lets through, <see cref="NamesLeft"/> counts.</item>
/// <item>A check that only a stranger made, or that failed, is not printed (<see cref="Noticed"/>, <see cref="Secret"/>; DMG p.18).</item>
/// </list>
/// Wrap a phrase, not a number, so that the rest still reads well: <c>$" = {total}{PartyLog.Ac(target, $" vs AC {ac}")} - MISS!"</c>. Keep
/// a tag within one line of text. The text itself must not depend on the setting: the harness compares it (<c>info=pair</c>).
/// Which lines are wrapped, and which are not: docs/systems/UI.md, "Numbers in the combat log" and "Names in the combat log".
/// Presentation only: no rule and no AI choice reads it.
/// </summary>
public static class PartyLog
{
    /// <summary>Why a part is hidden. The kind only decides what stands in its place.</summary>
    public enum Kind
    {
        ArmorClass,
        HitPoints,
        /// <summary>A resistance, an immunity or a ward that did nothing visible.</summary>
        Defense,
        /// <summary>What held back some of the damage: that it was held back shows (DMG p.292), by what and how much does not.</summary>
        PreventedSome,
        /// <summary>The same when nothing got through.</summary>
        PreventedAll,
        /// <summary>Why an effect did nothing to the creature: that it did nothing shows (step 22c).</summary>
        Unaffected,
        /// <summary>What a saving throw or a check of the creature adds, and its die: the total less the die is the bonus (step 22c).</summary>
        Bonus,
        HitDice,
        /// <summary>Who a creature is, where only a spell told of it (the detect spells' report, step 22c).</summary>
        Name,
        /// <summary>Who a creature is, while the map does not draw it (step 22d).</summary>
        Who,
        /// <summary>A name or a square of a creature that was drawn when the line was written: it stays, whatever has become of the creature since.</summary>
        Drawn,
        /// <summary>What was heard or smelled and has no name yet, whoever it was: a stranger is "something".</summary>
        Someone,
        /// <summary>The square of a creature that the map does not draw.</summary>
        Place,
        /// <summary>What a check told a stranger, or a roll's part that the player must not know.</summary>
        Check,
    }

    public const string SomePrevented = "partly prevented";
    public const string AllPrevented = "no effect";
    public const string NotAffected = "unaffected";
    /// <summary>What stands for the name of a creature that nobody of the party sees; "Something" where a line begins with it.</summary>
    public const string Unseen = "something";

    private const string OpenTag = "<link=\"n:";
    private const string AnyLink = "<link";
    private const string CloseTag = "</link>";
    /// <summary>The code of a <see cref="Count"/>, before the number that the player reads.</summary>
    private const string CountCode = "count:";
    private static readonly string[] KindCodes = { "ac", "hp", "def", "some", "all", "immune", "bonus", "hd", "name", "who", "drawn", "someone", "place", "check" };
    private static readonly string[] StyleTags = { "color", "b", "i", "size" };

    /// <summary>The creatures that a tag named, by EncounterEntityId.</summary>
    private static readonly Dictionary<int, CharacterController> _owners = new Dictionary<int, CharacterController>();

    /// <summary>For the tests: the creatures whose names a line may hold. Null: those of the fight.</summary>
    internal static List<CharacterController> CreaturesForTests;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void Clear()
    {
        _owners.Clear();
        CreaturesForTests = null;
    }

    // ── Writing a line ──

    /// <summary>
    /// <paramref name="text"/>, to be left out for a player who may not know that of <paramref name="owner"/>. Without an owner it is left
    /// out for everybody under fair information: a line that cannot say whose number it prints must not leak it.
    /// </summary>
    public static string Hide(CharacterController owner, Kind kind, string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;
        int id = owner != null ? owner.EncounterEntityId : 0;
        if (id != 0)
            _owners[id] = owner;
        return OpenTag + id.ToString(CultureInfo.InvariantCulture) + ":" + KindCodes[(int)kind] + "\">" + text + CloseTag;
    }

    /// <summary>A phrase with <paramref name="owner"/>'s armor class or a part of it.</summary>
    public static string Ac(CharacterController owner, string text) => Hide(owner, Kind.ArmorClass, text);

    /// <summary>A phrase with <paramref name="owner"/>'s hit points.</summary>
    public static string Hp(CharacterController owner, string text) => Hide(owner, Kind.HitPoints, text);

    /// <summary>A phrase that tells a resistance, spell resistance, an immunity or a ward of <paramref name="owner"/>.</summary>
    public static string Defense(CharacterController owner, string text) => Hide(owner, Kind.Defense, text);

    /// <summary>A phrase with <paramref name="owner"/>'s Hit Dice, or a pool's remainder that tells them.</summary>
    public static string Hd(CharacterController owner, string text) => Hide(owner, Kind.HitDice, text);

    /// <summary>A phrase with what a saving throw or a check of <paramref name="owner"/> adds, or with its die.</summary>
    public static string Bonus(CharacterController owner, string text) => Hide(owner, Kind.Bonus, text);

    /// <summary>
    /// A saving throw's roll with the space before it: " d20(14) + 5 = 19". <paramref name="dieAndBonus"/> ("d20(14) + 5 = ", empty for a
    /// line that prints the total alone) is hidden and the total stays; when a natural 1 or 20 decided the save
    /// (<paramref name="naturalSuffix"/>, SaveRoll.NaturalSuffix), the line says so, and the total goes too: with the die it is the bonus.
    /// </summary>
    public static string Save(CharacterController owner, string dieAndBonus, int total, string naturalSuffix)
        => Save(owner, " ", dieAndBonus, total.ToString(CultureInfo.InvariantCulture), naturalSuffix);

    /// <summary>
    /// The same for a line worded another way: <paramref name="lead"/> + die and bonus + <paramref name="total"/> (", rolled " + "14+5=" + "19").
    /// Beside a natural 1 or 20 that decided the save all three are hidden, whether or not the line itself names the natural roll.
    /// </summary>
    public static string Save(CharacterController owner, string lead, string dieAndBonus, string total, string naturalSuffix)
        => string.IsNullOrEmpty(naturalSuffix) ? lead + Bonus(owner, dieAndBonus) + total : Bonus(owner, lead + dieAndBonus + total);

    /// <summary>The name of <paramref name="owner"/> in a report that must not say who it is (a detect spell tells auras, PHB p.218).</summary>
    public static string Name(CharacterController owner, string text) => Hide(owner, Kind.Name, text);

    /// <summary>
    /// The name of <paramref name="c"/> in a line about it: "something" when the map does not draw it. It is asked here and again when the
    /// line is shown, and one yes is enough: a creature seen as it vanished, or as the spell that hid it was cast, keeps its name.
    /// For log lines alone: a name that is stored, compared or shown elsewhere stays plain.
    /// </summary>
    public static string Who(CharacterController c) => !ReferenceEquals(c, null) && c.Stats != null ? Who(c, c.Stats.CharacterName) : "?";

    /// <summary>The same with the words the line has for it, <paramref name="text"/>. Without a creature they stay as they are.</summary>
    public static string Who(CharacterController c, string text)
        => ReferenceEquals(c, null) ? text : Hide(c, IsDrawnNow(c) ? Kind.Drawn : Kind.Who, text);

    /// <summary>A phrase with the square of <paramref name="c"/>, its joining word included (" at (3,4)"): left out when its name is.</summary>
    public static string Place(CharacterController c, string text)
        => ReferenceEquals(c, null) ? text : Hide(c, IsDrawnNow(c) ? Kind.Drawn : Kind.Place, text);

    /// <summary><paramref name="text"/>, a phrase written elsewhere that names <paramref name="c"/> ("Goblin casts Sleep"), with <see cref="Who(CharacterController)"/> in the place of the name.</summary>
    public static string Naming(CharacterController c, string text)
        => ReferenceEquals(c, null) || c.Stats == null || string.IsNullOrEmpty(text) || string.IsNullOrEmpty(c.Stats.CharacterName)
            ? text : text.Replace(c.Stats.CharacterName, Who(c));

    /// <summary>The name of <paramref name="c"/> in the line that tells how somebody of the party found it: it stays, though the map draws it only afterwards.</summary>
    public static string Found(CharacterController c, string text) => Hide(c, Kind.Drawn, text);

    /// <summary>The name of <paramref name="c"/> where somebody only heard, smelled or felt it: "something" for a stranger, in view or not.</summary>
    public static string Someone(CharacterController c, string text) => Hide(c, Kind.Someone, text);

    /// <summary>
    /// A whole line with what a check, a sense or a blow told <paramref name="observer"/>: the player reads it of its own side only (DMG p.18
    /// leaves such rolls to the DM). Nothing is left of a stranger's, so ShowCombatLog draws no row.
    /// </summary>
    public static string Noticed(CharacterController observer, string line) => Hide(observer, Kind.Check, line);

    /// <summary>A failed check, or what a check was rolled against: under fair information nobody reads it.</summary>
    public static string Secret(string text) => Hide(null, Kind.Check, text);

    /// <summary>
    /// How many <paramref name="creatures"/> are: under fair information how many of them the map draws, whether or not there are more, since
    /// a number left out would betray the others as well.
    /// </summary>
    public static string Count(List<CharacterController> creatures)
    {
        int all = creatures != null ? creatures.Count : 0, drawn = all > 0 ? creatures.FindAll(IsKnownToStand).Count : 0;
        string text = all.ToString(CultureInfo.InvariantCulture);
        return drawn == all ? text : OpenTag + "0:" + CountCode + drawn.ToString(CultureInfo.InvariantCulture) + "\">" + text + CloseTag;
    }

    /// <summary>A line that only <paramref name="creatures"/> are the reason for ("casts while threatened"): left out when the map draws none of them.</summary>
    public static string Because(List<CharacterController> creatures, string line) => creatures.Exists(IsKnownToStand) ? line : Hide(null, Kind.Place, line);

    /// <summary>
    /// The same for one creature: a line that says nothing befell it, or a phrase that must stay hidden when nobody saw where it was, even if
    /// the creature is in view by the time the line is shown (<see cref="Place"/> would show it then).
    /// </summary>
    public static string Because(CharacterController c, string text) => IsKnownToStand(c) ? text : Hide(null, Kind.Place, text);

    /// <summary>
    /// The names of <paramref name="creatures"/>, with commas: one that the party knows of without seeing it is "something", and one it does
    /// not know of is left out with its comma, as on the initiative strip (<see cref="PartyView.StripName"/>).
    /// </summary>
    public static string List(List<CharacterController> creatures)
    {
        var text = new StringBuilder();
        bool told = false; // somebody before this one is on the player's list
        for (int i = 0; i < creatures.Count; i++)
        {
            bool known = IsKnownOf(creatures[i]);
            if (i > 0)
                text.Append(known && told ? ", " : Hide(null, Kind.Place, ", "));
            text.Append(known ? Who(creatures[i]) : Hide(null, Kind.Place, Who(creatures[i])));
            told |= known;
        }
        return text.ToString();
    }

    /// <summary>What is said about a <see cref="List"/>: left out when nobody is on the player's.</summary>
    public static string AboutList(List<CharacterController> creatures, string text) => creatures.Exists(IsKnownOf) ? text : Hide(null, Kind.Place, text);

    private static bool IsKnownToStand(CharacterController c) => !PartyView.InForce || (c != null && PartyView.Of(c).Draws);

    private static bool IsKnownOf(CharacterController c) => !PartyView.InForce || (c != null && PartyView.Of(c).Sight != PartySight.Unknown);

    private static bool IsDrawnNow(CharacterController c) => PartyView.InForce && c != null && PartyView.Of(c).Draws;

    /// <summary>"immune to poison": why an effect did nothing to <paramref name="owner"/>; "unaffected" stands in its place.</summary>
    public static string Unaffected(CharacterController owner, string why) => Hide(owner, Kind.Unaffected, why);

    /// <summary>"Goblin: 12 → 5 HP".</summary>
    public static string HpChange(CharacterController owner, string name, int before, int after)
        => Hp(owner, $"{name}: {before} → {after} HP");

    /// <summary><paramref name="summary"/>, what held damage back from <paramref name="owner"/> (DamageResolutionResult.GetMitigationSummary), when <paramref name="final"/> points got through.</summary>
    public static string Prevented(CharacterController owner, string summary, int final)
        => Hide(owner, final <= 0 ? Kind.PreventedAll : Kind.PreventedSome, summary);

    /// <summary>
    /// "Mitigation: ..." for a damage block that lists <paramref name="raw"/> and <paramref name="final"/>. When all of the damage got
    /// through, the summary only names a defense that did not count, which nobody saw: then the whole note is hidden.
    /// </summary>
    public static string Mitigation(CharacterController owner, string summary, int raw, int final)
        => final <= 0 || final < raw ? "Mitigation: " + Prevented(owner, summary, final) : Hide(owner, Kind.Defense, "Mitigation: " + summary);

    // ── Drawing it ──

    /// <summary>The line the player reads. Asked when the rules run, so a line that is played back later shows what was known then.</summary>
    public static string Filter(string message)
    {
        if (!PartyView.InForce || string.IsNullOrEmpty(message))
            return Render(message, false);
        var told = new HashSet<string>();
        string drawn = Render(message, true, told);
        return WithoutUnseenNames(drawn, told);
    }

    /// <summary>The line without its tags and with every number: what open information shows. For tests that read a log text.</summary>
    public static string Plain(string message) => Render(message, false);

    /// <summary>Whether <see cref="Filter"/> left nothing to read of a message that said something.</summary>
    public static bool TookAll(string message, string drawn) => !ReferenceEquals(message, drawn) && IsBlank(drawn) && !IsBlank(Plain(message));

    /// <summary>Whether a drawn text holds nothing but spaces and style tags.</summary>
    private static bool IsBlank(string text)
    {
        for (int i = 0; i < (text?.Length ?? 0);)
        {
            int end = text[i] == '<' ? StyleTagEnd(text, i) : -1;
            if (end < 0 && !char.IsWhiteSpace(text[i]))
                return false;
            i = end > 0 ? end : i + 1;
        }
        return true;
    }

    /// <param name="told">Under fair information: filled with the names of the creatures in view that a tag let through.</param>
    /// <param name="mask">Whether <see cref="Masked"/> stands for every tagged name (<see cref="NamesLeft"/>).</param>
    private static string Render(string message, bool fair, HashSet<string> told = null, bool mask = false)
    {
        if (string.IsNullOrEmpty(message)
            || (message.IndexOf(AnyLink, StringComparison.Ordinal) < 0 && message.IndexOf(CloseTag, StringComparison.Ordinal) < 0))
            return message;

        var drawn = new StringBuilder(message.Length);
        var open = new Stack<bool>(); // for each open tag, whether its text is left out
        int lineStart = 0;
        bool cut = false; // something of this line was left out
        for (int i = 0; i < message.Length;)
        {
            bool hidden = open.Count > 0 && open.Peek();
            if (message[i] == '<')
            {
                int end;
                if (StartsAt(message, i, CloseTag))
                {
                    if (open.Count > 0)
                        open.Pop();
                    i += CloseTag.Length;
                    continue;
                }
                if (StartsAt(message, i, AnyLink) && (end = message.IndexOf('>', i)) >= 0)
                {
                    string instead = null;
                    bool named = false;
                    bool hide = fair && !hidden && Hides(message, i, end, out instead, out named);
                    if (named && !hidden && !hide && told != null)
                        told.Add(TextOf(message, end + 1));
                    if (named && !hidden && mask)
                    {
                        hide = true;
                        instead = Masked;
                    }
                    if (hide)
                    {
                        cut = true;
                        drawn.Append(instead == Unseen && StartsLine(drawn, lineStart) ? UnseenFirst : instead);
                    }
                    open.Push(hidden || hide);
                    i = end + 1;
                    continue;
                }
                if (hidden && (end = StyleTagEnd(message, i)) > 0)
                {
                    drawn.Append(message, i, end - i); // so that no colour is left open
                    i = end;
                    continue;
                }
            }
            if (!hidden)
            {
                char c = message[i];
                if (c == '\n')
                {
                    if (!cut || !DropEmptyLine(drawn, lineStart, false))
                        drawn.Append(c);
                    lineStart = drawn.Length;
                    cut = false;
                }
                else
                    drawn.Append(c);
            }
            i++;
        }
        if (cut)
            DropEmptyLine(drawn, lineStart, true);
        return drawn.ToString();
    }

    /// <summary>Whether the link tag from <paramref name="start"/> to <paramref name="end"/> covers something the player may not read, and what stands there instead.</summary>
    /// <param name="named">Whether the tag stands around a creature's name.</param>
    private static bool Hides(string message, int start, int end, out string instead, out bool named)
    {
        instead = null;
        named = false;
        if (!StartsAt(message, start, OpenTag))
            return false;
        int idStart = start + OpenTag.Length;
        int colon = message.IndexOf(':', idStart, end - idStart);
        if (colon < 0 || !int.TryParse(message.Substring(idStart, colon - idStart), NumberStyles.None, CultureInfo.InvariantCulture, out int id))
            return false;
        string code = message.Substring(colon + 1, end - colon - 1).TrimEnd('"');
        if (code.StartsWith(CountCode, StringComparison.Ordinal))
        {
            instead = code.Substring(CountCode.Length);
            return true;
        }
        bool who = code == KindCodes[(int)Kind.Who], someone = code == KindCodes[(int)Kind.Someone];
        named = who || someone || code == KindCodes[(int)Kind.Drawn];
        if (code == KindCodes[(int)Kind.Drawn])
            return false;
        // A creature that has left its slot since, or is gone, is nobody's own.
        if (_owners.TryGetValue(id, out CharacterController owner) && owner != null && owner.EncounterEntityId == id
            && (PartyView.IsOwn(owner) || ((who || code == KindCodes[(int)Kind.Place]) && PartyView.Of(owner).Draws)))
            return false;
        instead = who || someone ? Unseen
            : code == KindCodes[(int)Kind.PreventedSome] ? SomePrevented
            : code == KindCodes[(int)Kind.PreventedAll] ? AllPrevented
            : code == KindCodes[(int)Kind.Unaffected] ? NotAffected : null;
        return true;
    }

    /// <summary>
    /// Takes the last line of <paramref name="drawn"/> out when nothing is left of it but spaces, colour tags and a label
    /// ("Special:"); the tags stay. False when it says something.
    /// </summary>
    private static bool DropEmptyLine(StringBuilder drawn, int lineStart, bool last)
    {
        string line = drawn.ToString(lineStart, drawn.Length - lineStart);
        var tags = new StringBuilder();
        char lastShown = '\0';
        for (int i = 0; i < line.Length;)
        {
            int end = line[i] == '<' ? StyleTagEnd(line, i) : -1;
            if (end > 0)
            {
                tags.Append(line, i, end - i);
                i = end;
            }
            else
            {
                if (!char.IsWhiteSpace(line[i]))
                    lastShown = line[i];
                i++;
            }
        }
        if (lastShown != '\0' && lastShown != ':')
            return false;
        drawn.Length = lineStart;
        if (last) // and the line break before it
            while (drawn.Length > 0 && (drawn[drawn.Length - 1] == '\n' || drawn[drawn.Length - 1] == '\r'))
                drawn.Length--;
        if (drawn.Length > 0 || !last)
            drawn.Append(tags);
        return true;
    }

    // ── Names without a tag ──

    private const string UnseenFirst = "Something";
    private const string Masked = "\u0001";

    /// <summary>The creatures of the fight, the dead included, but none that has left play: a line about one that just did says who it was.</summary>
    private static List<CharacterController> Creatures
        => CreaturesForTests ?? (GameManager.Instance != null ? GameManager.Instance.GetCombatantsForRules() : null);

    /// <summary>
    /// The drawn <paramref name="text"/> with "something" for every name that only creatures bear which the map does not draw. A name that a
    /// creature in view has too, or that is in <paramref name="told"/>, stays: the line may mean that one. The longest name counts
    /// ("Goblin Archer" is no "Goblin"), and only as whole words.
    /// </summary>
    private static string WithoutUnseenNames(string text, HashSet<string> told)
    {
        List<(string Name, bool Shown, bool Hidden)> names = NamesIn(text, told);
        if (!names.Exists(n => !n.Shown))
            return text;
        var drawn = new StringBuilder(text.Length);
        int lineStart = 0;
        for (int i = 0; i < text.Length;)
        {
            int tag = text[i] == '<' ? StyleTagEnd(text, i) : -1;
            if (tag > 0)
            {
                drawn.Append(text, i, tag - i);
                i = tag;
                continue;
            }
            int at = NameAt(text, i, names);
            if (at >= 0)
            {
                drawn.Append(names[at].Shown ? names[at].Name : StartsLine(drawn, lineStart) ? UnseenFirst : Unseen);
                i += names[at].Name.Length;
                continue;
            }
            drawn.Append(text[i]);
            if (text[i++] == '\n')
                lineStart = drawn.Length;
        }
        return drawn.ToString();
    }

    /// <summary>
    /// The names in the line that stand without a tag, as <see cref="Filter"/> draws it now, although a creature that nobody of the party
    /// sees bears them: the filter let them through because one in view has the same name. Null when there is none. For the scenario harness
    /// (step 22d); it says that the line may tell of an unseen creature, not that it does.
    /// </summary>
    internal static List<string> NamesLeft(string message)
    {
        if (!PartyView.InForce || string.IsNullOrEmpty(message))
            return null;
        string text = Render(message, true, null, true);
        List<(string Name, bool Shown, bool Hidden)> names = NamesIn(text, null);
        List<string> left = null;
        for (int i = 0; i < text.Length; i++)
        {
            int at = NameAt(text, i, names);
            if (at < 0)
                continue;
            if (names[at].Shown && names[at].Hidden)
            {
                left ??= new List<string>();
                if (!left.Contains(names[at].Name))
                    left.Add(names[at].Name);
            }
            i += names[at].Name.Length - 1;
        }
        return left;
    }

    /// <summary>
    /// The names of the fight's creatures that <paramref name="text"/> holds, the longest first, each with whether one that is drawn and
    /// whether one that is not bears it.
    /// </summary>
    private static List<(string Name, bool Shown, bool Hidden)> NamesIn(string text, HashSet<string> told)
    {
        var names = new List<(string Name, bool Shown, bool Hidden)>();
        List<CharacterController> all = Creatures;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            string name = all[i] != null && all[i].Stats != null ? all[i].Stats.CharacterName : null;
            if (string.IsNullOrEmpty(name) || text.IndexOf(name, StringComparison.Ordinal) < 0)
                continue;
            bool draws = PartyView.Of(all[i]).Draws;
            int at = names.FindIndex(n => n.Name == name);
            if (at < 0)
                names.Add((name, draws || (told != null && told.Contains(name)), !draws));
            else
                names[at] = (name, names[at].Shown || draws, names[at].Hidden || !draws);
        }
        names.Sort((a, b) => b.Name.Length != a.Name.Length ? b.Name.Length - a.Name.Length : string.CompareOrdinal(a.Name, b.Name));
        return names;
    }

    /// <summary>The name that stands at <paramref name="at"/> as whole words, as its place in <paramref name="names"/>, or -1.</summary>
    private static int NameAt(string text, int at, List<(string Name, bool Shown, bool Hidden)> names)
    {
        if (at > 0 && char.IsLetterOrDigit(text[at - 1]))
            return -1;
        for (int n = 0; n < names.Count; n++)
        {
            int end = at + names[n].Name.Length;
            if (StartsAt(text, at, names[n].Name) && (end >= text.Length || !char.IsLetterOrDigit(text[end])))
                return n;
        }
        return -1;
    }

    /// <summary>The plain text of the tag whose content begins at <paramref name="start"/>.</summary>
    private static string TextOf(string message, int start)
    {
        int end = message.IndexOf(CloseTag, start, StringComparison.Ordinal);
        return end < 0 ? message.Substring(start) : message.Substring(start, end - start);
    }

    /// <summary>Whether nothing but symbols, spaces and style tags stands in the line before the end of <paramref name="drawn"/>.</summary>
    private static bool StartsLine(StringBuilder drawn, int lineStart)
    {
        string line = drawn.ToString(lineStart, drawn.Length - lineStart);
        for (int i = 0; i < line.Length;)
        {
            int end = line[i] == '<' ? StyleTagEnd(line, i) : -1;
            if (end < 0 && char.IsLetterOrDigit(line[i]))
                return false;
            i = end > 0 ? end : i + 1;
        }
        return true;
    }

    private static bool StartsAt(string text, int at, string what) => string.CompareOrdinal(text, at, what, 0, what.Length) == 0;

    /// <summary>The place after the colour, bold, italic or size tag at <paramref name="at"/>, or -1: a plain "&lt;" is text.</summary>
    private static int StyleTagEnd(string text, int at)
    {
        int name = at + 1 < text.Length && text[at + 1] == '/' ? at + 2 : at + 1;
        for (int i = 0; i < StyleTags.Length; i++)
        {
            int after = name + StyleTags[i].Length;
            if (after < text.Length && StartsAt(text, name, StyleTags[i]) && (text[after] == '>' || text[after] == '='))
            {
                int close = text.IndexOf('>', after);
                return close < 0 ? -1 : close + 1;
            }
        }
        return -1;
    }
}
