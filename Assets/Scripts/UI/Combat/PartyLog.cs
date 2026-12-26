using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// What the player reads in the combat log (batch 17 step 22b; docs/designs/fair_sight_batch17.md Q4). Whoever writes a line that
/// prints a creature's armor class, hit points or defenses wraps that part in a tag that names the creature, with
/// <see cref="Ac"/>, <see cref="Hp"/>, <see cref="HpChange"/>, <see cref="Mitigation"/>, <see cref="Prevented"/> or <see cref="Hide"/>;
/// CombatUI.ShowCombatLog sends every line through <see cref="Filter"/> after the harness has read it.
/// <list type="bullet">
/// <item>Under open information the drawn line is the line without the tags, as it always was.</item>
/// <item>Under fair information the wrapped part of a stranger (<see cref="PartyView.IsOwn"/>) is left out as well, or, for damage that
/// was prevented, replaced by <see cref="SomePrevented"/> or <see cref="AllPrevented"/>. A line that held nothing else goes with it.</item>
/// <item>Roll totals, hit or miss, the damage dealt and a creature's fall stay (Q4).</item>
/// </list>
/// Wrap a phrase, not a number, so that the rest still reads well: <c>$" = {total}{PartyLog.Ac(target, $" vs AC {ac}")} - MISS!"</c>. Keep
/// a tag within one line of text. The text itself must not depend on the setting: the harness compares it (<c>info=pair</c>).
/// Which lines are wrapped, and which are not yet: docs/systems/UI.md, "Numbers in the combat log".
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
    }

    public const string SomePrevented = "partly prevented";
    public const string AllPrevented = "no effect";
    public const string NotAffected = "unaffected";

    private const string OpenTag = "<link=\"n:";
    private const string AnyLink = "<link";
    private const string CloseTag = "</link>";
    private static readonly string[] KindCodes = { "ac", "hp", "def", "some", "all", "immune", "bonus", "hd", "name" };
    private static readonly string[] StyleTags = { "color", "b", "i", "size" };

    /// <summary>The creatures that a tag named, by EncounterEntityId.</summary>
    private static readonly Dictionary<int, CharacterController> _owners = new Dictionary<int, CharacterController>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void Clear() => _owners.Clear();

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
    public static string Filter(string message) => Render(message, PartyView.InForce);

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

    private static string Render(string message, bool fair)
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
                    bool hide = fair && !hidden && Hides(message, i, end, out instead);
                    if (hide)
                    {
                        cut = true;
                        drawn.Append(instead);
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
    private static bool Hides(string message, int start, int end, out string instead)
    {
        instead = null;
        if (!StartsAt(message, start, OpenTag))
            return false;
        int idStart = start + OpenTag.Length;
        int colon = message.IndexOf(':', idStart, end - idStart);
        if (colon < 0 || !int.TryParse(message.Substring(idStart, colon - idStart), NumberStyles.None, CultureInfo.InvariantCulture, out int id))
            return false;
        // A creature that has left its slot since, or is gone, is nobody's own.
        if (_owners.TryGetValue(id, out CharacterController owner) && owner != null && owner.EncounterEntityId == id && PartyView.IsOwn(owner))
            return false;
        string code = message.Substring(colon + 1, end - colon - 1).TrimEnd('"');
        instead = code == KindCodes[(int)Kind.PreventedSome] ? SomePrevented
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
