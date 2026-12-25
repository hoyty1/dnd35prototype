using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Runtime creature-template framework for spawn-time mutation of NPC definitions.
/// Keeps template logic decoupled from encounter setup.
/// </summary>
public interface ICreatureTemplate
{
    string TemplateId { get; }

    /// <summary>
    /// Determines the order in which templates are applied when multiple templates
    /// are composed onto a single creature.  Lower values are applied first.
    /// Recommended tiers:
    ///   10 = Undead (Skeleton, Zombie) — radical creature-type change
    ///   15 = Lycanthrope — creature merger
    ///   20 = Outsider (Celestial, Fiendish) — stat overlay enhancement
    /// </summary>
    int ApplicationOrder { get; }

    void ApplyToDefinition(NPCDefinition definition);
}

public static class CreatureTemplateRegistry
{
    private static readonly Dictionary<string, ICreatureTemplate> _templates = new Dictionary<string, ICreatureTemplate>(StringComparer.OrdinalIgnoreCase)
    {
        // Undead templates — ApplicationOrder 10
        { "skeleton", new SkeletonCreatureTemplate() },
        { "zombie", new ZombieCreatureTemplate() },
        // Lycanthrope templates — ApplicationOrder 15
        { "werewolf", new WerewolfCreatureTemplate() },
        { "wererat", new WereratCreatureTemplate() },
        { "wereboar", new WereboarCreatureTemplate() },
        { "weretiger", new WeretigerCreatureTemplate() },
        { "werebear", new WerebearCreatureTemplate() },
        // Outsider templates — ApplicationOrder 20
        { "celestial", new CelestialTemplate() },
        { "fiendish", new FiendishTemplate() },
    };

    public static List<ICreatureTemplate> ResolveTemplates(NPCDefinition definition)
    {
        List<ICreatureTemplate> resolved = new List<ICreatureTemplate>();
        if (definition == null)
            return resolved;

        if (definition.AppliedTemplateIds != null)
        {
            for (int i = 0; i < definition.AppliedTemplateIds.Count; i++)
            {
                string id = definition.AppliedTemplateIds[i];
                if (string.IsNullOrWhiteSpace(id))
                    continue;

                if (_templates.TryGetValue(id.Trim(), out ICreatureTemplate template) && !resolved.Contains(template))
                    resolved.Add(template);
            }
        }

        return resolved;
    }

    /// <summary>
    /// Returns a clone of <paramref name="source"/> with every template in its <c>AppliedTemplateIds</c> applied once.
    /// A template already in <c>BakedTemplateIds</c> (a factory-built skeleton, zombie or lycanthrope entry, or a
    /// definition that already went through this method, such as a dungeon spawn definition that the encounter spawn
    /// passes here again) is skipped: a template is a single set of changes to a base creature, applied one at a time
    /// (MM p.291, p.293), never twice (CRE-001). Each template that is applied, and not refused, is recorded as baked,
    /// so calling this method again on the result changes nothing. PCs and NPCs share this one path.
    /// </summary>
    public static NPCDefinition ApplyTemplatesClone(NPCDefinition source)
    {
        if (source == null)
            return null;

        NPCDefinition clone = source.Clone();
        List<ICreatureTemplate> templates = ResolveTemplates(clone);
        templates.RemoveAll(t => IsTemplateBaked(clone, t.TemplateId));
        // Sort by ApplicationOrder so radical changes (undead) happen before enhancements (outsider)
        templates.Sort((a, b) => a.ApplicationOrder.CompareTo(b.ApplicationOrder));
        for (int i = 0; i < templates.Count; i++)
        {
            templates[i].ApplyToDefinition(clone);
            // A refused template (an illegal base, CRE-057) removes its own id; only an applied one is baked.
            if (ContainsId(clone.AppliedTemplateIds, templates[i].TemplateId))
                MarkTemplateBaked(clone, templates[i].TemplateId);
        }

        return clone;
    }

    /// <summary>Whether the changes of template <paramref name="templateId"/> are already in the definition's statistics (CRE-001).</summary>
    public static bool IsTemplateBaked(NPCDefinition definition, string templateId)
        => definition != null && ContainsId(definition.BakedTemplateIds, templateId);

    /// <summary>Records that the changes of template <paramref name="templateId"/> are in the definition's statistics (CRE-001).</summary>
    public static void MarkTemplateBaked(NPCDefinition definition, string templateId)
    {
        if (definition == null || string.IsNullOrWhiteSpace(templateId))
            return;
        if (definition.BakedTemplateIds == null)
            definition.BakedTemplateIds = new List<string>();
        if (!ContainsId(definition.BakedTemplateIds, templateId))
            definition.BakedTemplateIds.Add(templateId.Trim());
    }

    /// <summary>
    /// Records that template <paramref name="templateId"/> has been applied: adds it to both <c>AppliedTemplateIds</c>
    /// and <c>BakedTemplateIds</c>, keeping every id already there (a template applied earlier stays recorded; CRE-001).
    /// The skeleton, zombie and lycanthrope factories call this on their clone of the base creature.
    /// </summary>
    public static void MarkTemplateApplied(NPCDefinition definition, string templateId)
    {
        if (definition == null || string.IsNullOrWhiteSpace(templateId))
            return;
        if (definition.AppliedTemplateIds == null)
            definition.AppliedTemplateIds = new List<string>();
        if (!ContainsId(definition.AppliedTemplateIds, templateId))
            definition.AppliedTemplateIds.Add(templateId.Trim());
        MarkTemplateBaked(definition, templateId);
    }

    private static bool ContainsId(List<string> ids, string templateId)
    {
        if (ids == null || string.IsNullOrWhiteSpace(templateId))
            return false;
        string wanted = templateId.Trim();
        for (int i = 0; i < ids.Count; i++)
        {
            if (ids[i] != null && string.Equals(ids[i].Trim(), wanted, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}

public abstract class OutsiderTemplateBase : ICreatureTemplate
{
    public abstract string TemplateId { get; }

    /// <summary>Outsider templates are stat-overlay enhancements, applied last.</summary>
    public int ApplicationOrder => 20;

    protected abstract bool IsGoodTemplate { get; }

    /// <summary>
    /// Whether this template may be added to <paramref name="definition"/>: the celestial template only to a good or
    /// neutral (nonevil) base (MM p.31), the fiendish template only to an evil or neutral (nongood) base (MM p.108). A
    /// base with no alignment set counts as neutral (every registered definition has one since the CRE-056 data fix;
    /// NpcAlignmentGearTests checks it).
    /// </summary>
    public bool CanApplyTo(NPCDefinition definition)
    {
        if (definition == null)
            return false;
        Alignment baseAlignment = definition.CharacterAlignment;
        return IsGoodTemplate ? !AlignmentHelper.IsEvil(baseAlignment) : !AlignmentHelper.IsGood(baseAlignment);
    }

    public void ApplyToDefinition(NPCDefinition definition)
    {
        if (definition == null)
            return;

        // An illegal base is refused: the definition stays untemplated (owner ruling 2026-10-11, CRE-057).
        if (!CanApplyTo(definition))
        {
            Debug.LogWarning($"[CreatureTemplate] The {TemplateId} template cannot be added to {definition.Name} ({definition.CharacterAlignment}): " +
                             (IsGoodTemplate ? "celestial needs a nonevil base (MM p.31)" : "fiendish needs a nongood base (MM p.108)") +
                             "; the creature keeps its base statistics (CRE-057).");
            if (definition.AppliedTemplateIds != null)
                definition.AppliedTemplateIds.RemoveAll(id => string.Equals(id, TemplateId, StringComparison.OrdinalIgnoreCase));
            return;
        }

        AddTemplateId(definition, TemplateId);

        // Alignment: always good (any) for celestial, always evil (any) for fiendish (MM p.31, p.108). The templates fix
        // only the good-evil component; the creature keeps the base creature's law-chaos component (owner
        // interpretation 2026-10-11, CRE-057): an LN monk becomes LG as a celestial, a neutral wolf NE as a fiendish one.
        // A summoned creature then takes the Summon Monster table's alignment (PHB p.287; GameManager.SpawnSummonedCreature).
        definition.CharacterAlignment = AlignmentHelper.WithGoodEvilAxis(definition.CharacterAlignment, IsGoodTemplate);

        int hd = Mathf.Max(1, definition.HitDice > 0 ? definition.HitDice : definition.Level);
        ApplyStatAdjustments(definition, hd);
        ApplyMitigation(definition, hd);
        ApplyTemplateTags(definition);
        ApplySenses(definition);
        ApplySpecialAbilities(definition, hd);
    }

    private void ApplyStatAdjustments(NPCDefinition definition, int hd)
    {
        int strBonus = GetSizeScaledStrengthBonus(definition.SizeCategory);
        int conBonus = string.Equals(definition.CreatureType, "Undead", StringComparison.OrdinalIgnoreCase)
            || string.Equals(definition.CreatureType, "Construct", StringComparison.OrdinalIgnoreCase)
            ? 0
            : 2;
        int chaBonus = hd >= 5 ? 2 : 1;

        // A nonability stays one (MM p.312; CRE-044): an incorporeal base keeps no Strength score.
        if (definition.STR != CharacterStats.NO_SCORE) definition.STR += strBonus;
        definition.CHA += chaBonus;
        if (definition.CON != CharacterStats.NO_SCORE) definition.CON += conBonus;

        bool animalLike = string.Equals(definition.CreatureType, "Animal", StringComparison.OrdinalIgnoreCase)
            || string.Equals(definition.CreatureType, "Magical Beast", StringComparison.OrdinalIgnoreCase);

        if (animalLike && definition.INT < 3)
        {
            // The template raises its Intelligence but gives it no language to speak (MM p.31, p.108, p.7; CallRules).
            definition.INT = 3;
            AddTag(definition, CharacterStats.NoSpeechTag);
        }

        if (IsGoodTemplate)
            definition.WIS += 1;
        else
            definition.DEX += definition.SizeCategory <= SizeCategory.Small ? 2 : 1;
    }

    private void ApplyMitigation(NPCDefinition definition, int hd)
    {
        int resistanceValue = hd >= 8 ? 10 : 5;

        if (hd >= 4)
        {
            int drAmount = hd >= 12 ? 10 : 5;
            definition.DamageReductionAmount = Mathf.Max(definition.DamageReductionAmount, drAmount);
            definition.DamageReductionBypass |= DamageBypassTag.Magic;
        }

        if (hd >= 8)
        {
            int sr = hd + (hd >= 12 ? 10 : 5);
            definition.SpellResistance = Mathf.Max(definition.SpellResistance, sr);
        }

        if (IsGoodTemplate)
        {
            AddOrRaiseResistance(definition, DamageType.Acid, resistanceValue);
            AddOrRaiseResistance(definition, DamageType.Cold, resistanceValue);
            AddOrRaiseResistance(definition, DamageType.Electricity, resistanceValue);
            definition.GainsSmiteEvil = true;
            definition.GainsSmiteGood = false;
        }
        else
        {
            AddOrRaiseResistance(definition, DamageType.Cold, resistanceValue);
            AddOrRaiseResistance(definition, DamageType.Fire, resistanceValue);
            definition.GainsSmiteGood = true;
            definition.GainsSmiteEvil = false;
        }
    }

    private void ApplyTemplateTags(NPCDefinition definition)
    {
        AddTag(definition, "Templated");
        // No good or evil subtype comes with the celestial or fiendish template (MM p.31, p.107-108).
        AddTag(definition, IsGoodTemplate ? "Celestial" : "Fiendish");
    }

    /// <summary>
    /// Darkvision 60 ft. (MM p.31, p.108). A templated animal or vermin becomes a magical beast, whose type also has
    /// low-light vision (MM p.311); the definition keeps its old type (CRE-008), so the sense is added here.
    /// </summary>
    private static void ApplySenses(NPCDefinition definition)
    {
        if (definition.Senses == null)
            definition.Senses = new CreatureSenses();
        definition.Senses.DarkvisionFeet = Mathf.Max(definition.Senses.DarkvisionFeet, 60);
        if (string.Equals(definition.CreatureType, "Animal", StringComparison.OrdinalIgnoreCase)
            || string.Equals(definition.CreatureType, "Vermin", StringComparison.OrdinalIgnoreCase))
            definition.Senses.WithLowLight();
    }

    private void ApplySpecialAbilities(NPCDefinition definition, int hd)
    {
        AddSpecialAbility(definition, "Darkvision 60 ft");
        AddSpecialAbility(definition, IsGoodTemplate ? "Smite Evil 1/day" : "Smite Good 1/day");

        if (definition.DamageReductionAmount > 0)
            AddSpecialAbility(definition, $"DR {definition.DamageReductionAmount}/magic");

        if (definition.SpellResistance > 0)
            AddSpecialAbility(definition, $"SR {definition.SpellResistance}");

        if (IsGoodTemplate)
            AddSpecialAbility(definition, BuildResistanceSummary(definition, new[] { DamageType.Acid, DamageType.Cold, DamageType.Electricity }, hd));
        else
            AddSpecialAbility(definition, BuildResistanceSummary(definition, new[] { DamageType.Cold, DamageType.Fire }, hd));
    }

    private static string BuildResistanceSummary(NPCDefinition definition, DamageType[] types, int hd)
    {
        int amount = hd >= 8 ? 10 : 5;
        string joined = string.Join(", ", Array.ConvertAll(types, DamageTextUtils.GetDamageTypeDisplay));
        return $"Resist {amount} ({joined})";
    }

    private static int GetSizeScaledStrengthBonus(SizeCategory size)
    {
        if (size >= SizeCategory.Large)
            return 4;
        if (size <= SizeCategory.Small)
            return 1;
        return 2;
    }

    private static void AddOrRaiseResistance(NPCDefinition definition, DamageType type, int amount)
    {
        if (definition.DamageResistances == null)
            definition.DamageResistances = new List<DamageResistanceEntry>();

        for (int i = 0; i < definition.DamageResistances.Count; i++)
        {
            DamageResistanceEntry entry = definition.DamageResistances[i];
            if (entry != null && entry.Type == type)
            {
                entry.Amount = Mathf.Max(entry.Amount, amount);
                return;
            }
        }

        definition.DamageResistances.Add(new DamageResistanceEntry { Type = type, Amount = amount });
    }

    private static void AddTag(NPCDefinition definition, string tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
            return;

        if (definition.CreatureTags == null)
            definition.CreatureTags = new List<string>();

        for (int i = 0; i < definition.CreatureTags.Count; i++)
        {
            if (string.Equals(definition.CreatureTags[i], tag, StringComparison.OrdinalIgnoreCase))
                return;
        }

        definition.CreatureTags.Add(tag);
    }

    private static void AddSpecialAbility(NPCDefinition definition, string trait)
    {
        if (string.IsNullOrWhiteSpace(trait))
            return;

        if (definition.SpecialAbilities == null)
            definition.SpecialAbilities = new List<string>();

        for (int i = 0; i < definition.SpecialAbilities.Count; i++)
        {
            if (string.Equals(definition.SpecialAbilities[i], trait, StringComparison.OrdinalIgnoreCase))
                return;
        }

        definition.SpecialAbilities.Add(trait);
    }

    private static void AddTemplateId(NPCDefinition definition, string templateId)
    {
        if (string.IsNullOrWhiteSpace(templateId))
            return;

        if (definition.AppliedTemplateIds == null)
            definition.AppliedTemplateIds = new List<string>();

        for (int i = 0; i < definition.AppliedTemplateIds.Count; i++)
        {
            if (string.Equals(definition.AppliedTemplateIds[i], templateId, StringComparison.OrdinalIgnoreCase))
                return;
        }

        definition.AppliedTemplateIds.Add(templateId);
    }
}

public sealed class CelestialTemplate : OutsiderTemplateBase
{
    public override string TemplateId => "celestial";
    protected override bool IsGoodTemplate => true;
}

public sealed class FiendishTemplate : OutsiderTemplateBase
{
    public override string TemplateId => "fiendish";
    protected override bool IsGoodTemplate => false;
}
