using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>
/// The terms of one AI spell score, each with its value in expected hit points and its reason (batch 15 step 12,
/// docs/designs/npc_spellcasting_batch15.md "Composition with batch 14": every term goes to AiDecisionTrace). The scorers
/// (AISpellcastingStrategist.ScoreSpellComprehensive, SpellcasterAIProfile.ScoreSpell) report each term through
/// <see cref="Note"/>; a term is kept only while a collector is open (<see cref="Begin"/>). Outside the AI's traced cast
/// walk nothing is stored, and the long reasons (SpellValue's effect reasons, the resource term's, the profile's school
/// term) are built only while a collector is open (<see cref="Current"/> not null); the short inline reasons at the other
/// Note sites are still built on every scoring (batch 15 step 12 review). AIService's cast walk opens one per candidate
/// and writes each candidate's terms as one "SpellScore" decision row (<see cref="Describe"/>); a gap between a score and
/// its noted terms is written as an "untraced" term. No dice and nothing the game reads: never in a scenario hash.
/// </summary>
public sealed class SpellScoreTerms
{
    public struct Term
    {
        public string Name;
        public float Value;
        public string Reason;
    }

    private readonly List<Term> _terms = new List<Term>();

    /// <summary>The non-zero terms in the order they were noted.</summary>
    public IReadOnlyList<Term> Terms => _terms;

    /// <summary>The sum of the terms.</summary>
    public float Total
    {
        get
        {
            float sum = 0f;
            for (int i = 0; i < _terms.Count; i++)
                sum += _terms[i].Value;
            return sum;
        }
    }

    /// <summary>The value of the first term named <paramref name="name"/>, or 0 when none was noted.</summary>
    public float ValueOf(string name)
    {
        for (int i = 0; i < _terms.Count; i++)
            if (string.Equals(_terms[i].Name, name, StringComparison.Ordinal))
                return _terms[i].Value;
        return 0f;
    }

    /// <summary>
    /// The terms that state a preference rather than an outcome (batch 15 follow-up, AI-101): the profile's school, single,
    /// buildup, counter, conserve and utility terms (SpellcasterAIProfile.ScoreSpell), a profile's role adjustment (the
    /// Healer, Lich and Vampire profiles), and the strategist's domain, components, bard and druid terms
    /// (AISpellcastingStrategist.ScoreSpellComprehensive). They rank one spell against another for a caster; they are no
    /// hit points gained or avoided, so a choice that weighs a spell against something that is not a spell (a potion's
    /// healing; AiConsumableChooser) leaves them out (<see cref="OutcomeValue"/>). Every other term (effect, allies,
    /// finish, selfheal, prebuff, threatened, item, resource, dispel, summon, plan, combo, area, casualties, escape,
    /// enemytype, noeffect, metamagic, untraced) is an outcome.
    /// </summary>
    public static bool IsPreference(string name)
    {
        switch (name)
        {
            case "school":
            case "single":
            case "buildup":
            case "counter":
            case "conserve":
            case "utility":
            case "role":
            case "domain":
            case "components":
            case "bard":
            case "druid":
                return true;
            default:
                return false;
        }
    }

    /// <summary>The sum of the preference terms (<see cref="IsPreference"/>).</summary>
    public float PreferenceTotal
    {
        get
        {
            float sum = 0f;
            for (int i = 0; i < _terms.Count; i++)
                if (IsPreference(_terms[i].Name))
                    sum += _terms[i].Value;
            return sum;
        }
    }

    /// <summary>
    /// A spell's value in expected hit points without its preference terms: <paramref name="score"/> (the full score, every
    /// term) less <paramref name="terms"/>' <see cref="PreferenceTotal"/>; the full score when no terms were collected.
    /// Weighs a spell against a choice that is not a spell (batch 15 follow-up, AI-101: AIService.BestSpellValueThisTurn).
    /// </summary>
    public static float OutcomeValue(float score, SpellScoreTerms terms)
        => terms == null ? score : score - terms.PreferenceTotal;

    /// <summary>Whether a term named <paramref name="name"/> was noted.</summary>
    public bool Has(string name)
    {
        for (int i = 0; i < _terms.Count; i++)
            if (string.Equals(_terms[i].Name, name, StringComparison.Ordinal))
                return true;
        return false;
    }

    /// <summary>Adds a term; a zero term is dropped.</summary>
    public void Add(string name, float value, string reason)
    {
        if (value == 0f || float.IsNaN(value))
            return;
        _terms.Add(new Term { Name = name, Value = value, Reason = reason });
    }

    /// <summary>"effect +12.3 [damage 17.5 x save 0.7]; school +12 [Evocation 10/10]" (every term with its value and reason).</summary>
    public string Describe()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < _terms.Count; i++)
        {
            Term t = _terms[i];
            if (i > 0)
                sb.Append("; ");
            sb.Append(t.Name).Append(' ').Append(t.Value.ToString("+0.##;-0.##", CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(t.Reason))
                sb.Append(" [").Append(t.Reason).Append(']');
        }
        return sb.ToString();
    }

    [ThreadStatic] private static SpellScoreTerms _current;

    /// <summary>The open collector, or null.</summary>
    public static SpellScoreTerms Current => _current;

    /// <summary>Opens a new collector (replacing any open one) and returns it.</summary>
    public static SpellScoreTerms Begin()
    {
        _current = new SpellScoreTerms();
        return _current;
    }

    /// <summary>Closes the open collector and returns it (null when none was open).</summary>
    public static SpellScoreTerms End()
    {
        SpellScoreTerms t = _current;
        _current = null;
        return t;
    }

    /// <summary>Notes a term in the open collector, if any, and returns <paramref name="value"/> (so a scorer adds what it notes).</summary>
    public static float Note(string name, float value, string reason)
    {
        _current?.Add(name, value, reason);
        return value;
    }
}
