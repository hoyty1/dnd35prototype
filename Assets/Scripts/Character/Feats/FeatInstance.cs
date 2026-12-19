using System;
using System.Collections.Generic;

// ============================================================================
// Feats with a parameter and a count (combat basics step 4, CHR-008)
// ============================================================================

/// <summary>
/// One feat a creature took, with the choice it names and how many times it was taken (combat basics step 4, CHR-008).
/// <see cref="CharacterStats.Feats"/> keeps the bare names, so <c>HasFeat(name)</c> works for every caller; the
/// instances beside it (<see cref="CharacterStats.FeatInstances"/>) carry what a name cannot: the weapon of a Weapon Focus,
/// Weapon Specialization, Greater Weapon Focus, Greater Weapon Specialization or Improved Critical (PHB p.94-95, p.102),
/// the skill of a Skill Focus, the school of a Spell Focus, and the count of a feat that stacks (Toughness, PHB p.101;
/// Extra Turning, PHB p.94). Add feats through <see cref="CharacterStats.AddFeat"/>.
/// </summary>
public sealed class FeatInstance
{
    /// <summary>The feat's name as <see cref="FeatDefinitions"/> keys it ("Weapon Focus").</summary>
    public string Name;

    /// <summary>The choice the feat names ("bite", "Longsword", "Hide", "Evocation"), or null when it names none.</summary>
    public string Parameter;

    /// <summary>How many times the feat was taken with this parameter (more than 1 only for a feat that stacks).</summary>
    public int Count = 1;

    public FeatInstance(string name, string parameter, int count = 1)
    {
        Name = name;
        Parameter = parameter;
        Count = Math.Max(1, count);
    }

    /// <summary>"Name" or "Name (parameter)", with " x2" for a feat taken twice.</summary>
    public override string ToString()
    {
        string text = string.IsNullOrEmpty(Parameter) ? Name : Name + " (" + Parameter + ")";
        return Count > 1 ? text + " x" + Count : text;
    }
}

/// <summary>
/// Reads a feat entry in the stat-block form "Name (param)" (combat basics step 4, CHR-008): the MM and DMG print a feat
/// that names a choice that way ("Weapon Focus (bite)", "Skill Focus (Hide)", "Improved Critical (longsword)"), and the
/// NPC data copies it. A name that is itself a defined feat stays whole ("Rapid Reload (Light Crossbow)" is one feat per
/// crossbow in <see cref="FeatDefinitions"/>). The 3.0 name "Expertise" is the 3.5 Combat Expertise (PHB p.92; delegated RAW
/// reading 2026-12-19, docs/systems/RULES_COVERAGE.md 4.1).
/// </summary>
public static class FeatNameParser
{
    private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "Expertise", "Combat Expertise" }, // the 3.0 name some NPC entries keep (yuan-ti); MM p.264-265 prints Combat Expertise
    };

    /// <summary>
    /// Splits <paramref name="raw"/> into the feat's name and its parameter. Returns false for an empty entry. A defined
    /// feat name is returned whole with no parameter; otherwise a trailing "(...)" is the parameter.
    /// </summary>
    public static bool TryParse(string raw, out string name, out string parameter)
    {
        name = null;
        parameter = null;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        string text = raw.Trim();
        if (FeatDefinitions.GetFeat(text) != null)
        {
            name = text;
            return true;
        }

        // The parameter is the trailing "(...)" group, matched by its parentheses, so a parameter may hold its own:
        // "Martial Weapon Proficiency (Shield, Heavy Steel (Spiked))" names the spiked shield (combat basics step 5).
        int open = text.EndsWith(")", StringComparison.Ordinal) ? MatchingOpenParen(text) - 1 : -1;
        if (open <= 0 || text[open] != ' ')
            open = text.LastIndexOf(" (", StringComparison.Ordinal);
        if (open > 0 && text.EndsWith(")", StringComparison.Ordinal))
        {
            string head = text.Substring(0, open).Trim();
            string inner = text.Substring(open + 2, text.Length - open - 3).Trim();
            if (head.Length > 0 && inner.Length > 0)
            {
                name = Canonical(head);
                parameter = inner;
                return true;
            }
        }

        name = Canonical(text);
        return true;
    }

    /// <summary>The index of the "(" that the text's final ")" closes, or -1 when they do not balance.</summary>
    private static int MatchingOpenParen(string text)
    {
        int depth = 0;
        for (int i = text.Length - 1; i >= 0; i--)
        {
            if (text[i] == ')') depth++;
            else if (text[i] == '(' && --depth == 0) return i;
        }
        return -1;
    }

    /// <summary>The feat's name with the 3.0 aliases mapped (<see cref="Aliases"/>).</summary>
    public static string Canonical(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return name;
        string trimmed = name.Trim();
        return Aliases.TryGetValue(trimmed, out string mapped) ? mapped : trimmed;
    }

    /// <summary>"Name (parameter)", or the name alone when there is no parameter.</summary>
    public static string Format(string name, string parameter)
        => string.IsNullOrWhiteSpace(parameter) ? name : name + " (" + parameter.Trim() + ")";
}
