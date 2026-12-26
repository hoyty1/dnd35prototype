using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

// ============================================================================
// AlignmentDetectionEffectData.cs — Runtime data for Detect Alignment / Undead
// spells (Detect Chaos, Detect Evil, Detect Good, Detect Law, Detect Undead).
// D&D 3.5e PHB p.218-220.
// ============================================================================

/// <summary>
/// Enumerates the type of detection active (alignment axis or undead).
/// </summary>
public enum DetectionType
{
    Chaos,
    Evil,
    Good,
    Law,
    Undead
}

/// <summary>
/// Info about a single detected creature, per D&D 3.5e rules.
/// Aura strength is based on creature type and HD, and on cleric level.
/// </summary>
[System.Serializable]
public class DetectedCreatureInfo
{
    public CharacterController Creature;
    public string CreatureName;
    public string AuraStrength; // "Faint", "Moderate", "Strong", "Overwhelming"
    public int HitDice;
    public Vector2Int GridPosition;

    /// <summary>
    /// Aura strength of a detected creature. Detect Undead grades by the undead's Hit Dice (PHB p.220). The alignment
    /// spells use the aura power table (PHB p.218-219): each row gives the highest value that is still Faint, Moderate
    /// and Strong, and the stronger of the creature's row and its cleric row counts.
    /// </summary>
    public static string CalculateAuraStrength(CharacterStats stats, DetectionType type)
    {
        if (stats == null) return "Faint";

        int hitDice = stats.GetHitDice();
        if (type == DetectionType.Undead)
            return StrengthName(Grade(hitDice, 1, 4, 10));

        int grade;
        if (IsCreatureType(stats, "Undead"))
            grade = Grade(hitDice, 2, 8, 20);
        else if (IsCreatureType(stats, "Outsider"))
            grade = Grade(hitDice, 1, 4, 10);
        else
            grade = Grade(hitDice, 10, 25, 50);

        int clericLevel = stats.GetClassLevel("Cleric");
        if (clericLevel > 0 && HasClericAura(stats, type))
            grade = Mathf.Max(grade, Grade(clericLevel, 1, 4, 10));

        return StrengthName(grade);
    }

    /// <summary>0 = Faint, 1 = Moderate, 2 = Strong, 3 = Overwhelming.</summary>
    private static int Grade(int value, int faintMax, int moderateMax, int strongMax)
    {
        if (value <= faintMax) return 0;
        if (value <= moderateMax) return 1;
        return value <= strongMax ? 2 : 3;
    }

    private static string StrengthName(int grade)
    {
        switch (grade)
        {
            case 0: return "Faint";
            case 1: return "Moderate";
            case 2: return "Strong";
            default: return "Overwhelming";
        }
    }

    private static bool IsCreatureType(CharacterStats stats, string creatureType)
    {
        return string.Equals((stats.CreatureType ?? "").Trim(), creatureType, System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether a cleric has the cleric aura of this alignment: its deity's alignment, or without a deity the matching
    /// alignment domain (PHB p.32).
    /// </summary>
    private static bool HasClericAura(CharacterStats stats, DetectionType type)
    {
        DeityData deity = stats.Deity;
        if (deity == null)
            return stats.ChosenDomains != null && stats.ChosenDomains.Contains(type.ToString());

        switch (type)
        {
            case DetectionType.Chaos: return AlignmentHelper.IsChaotic(deity.DeityAlignment);
            case DetectionType.Evil: return AlignmentHelper.IsEvil(deity.DeityAlignment);
            case DetectionType.Good: return AlignmentHelper.IsGood(deity.DeityAlignment);
            case DetectionType.Law: return AlignmentHelper.IsLawful(deity.DeityAlignment);
            default: return false;
        }
    }
}

/// <summary>
/// Runtime metadata for an active Detect Alignment/Undead effect.
/// Tracks the detection type, detected creatures, concentration rounds,
/// and caster attribution.
/// </summary>
[System.Serializable]
public class AlignmentDetectionEffectData
{
    /// <summary>What type of detection is active.</summary>
    public DetectionType Type;

    /// <summary>The spell ID that created this detection effect.</summary>
    public string SourceSpellId;

    /// <summary>Display name of the spell.</summary>
    public string SpellDisplayName;

    /// <summary>Duration remaining in rounds.</summary>
    public int DurationRemainingRounds;

    /// <summary>
    /// Number of consecutive rounds the caster has been concentrating.
    /// Per PHB: Round 1 = presence/absence, Round 2 = number + strongest,
    /// Round 3+ = location + strength of each.
    /// </summary>
    public int ConcentrationRounds;

    /// <summary>List of creatures currently detected.</summary>
    public List<DetectedCreatureInfo> DetectedCreatures = new List<DetectedCreatureInfo>();

    /// <summary>Caster reference.</summary>
    [System.NonSerialized] public CharacterController Caster;
    public string CasterName;

    /// <summary>Color used for visual highlighting of detected creatures.</summary>
    public Color HighlightColor;

    /// <summary>Short label for the status indicator (e.g., "DC", "DE", "DG", "DL", "DU").</summary>
    public string StatusLabel;

    public void SetCaster(CharacterController caster)
    {
        Caster = caster;
        CasterName = caster != null && caster.Stats != null ? caster.Stats.CharacterName : string.Empty;
    }

    /// <summary>
    /// Check whether a creature matches this detection type.
    /// </summary>
    public static bool CreatureMatchesDetection(CharacterController creature, DetectionType type)
    {
        if (creature == null || creature.Stats == null) return false;

        switch (type)
        {
            case DetectionType.Chaos:
                return AlignmentHelper.IsChaotic(creature.Stats.CharacterAlignment);
            case DetectionType.Evil:
                return AlignmentHelper.IsEvil(creature.Stats.CharacterAlignment);
            case DetectionType.Good:
                return AlignmentHelper.IsGood(creature.Stats.CharacterAlignment);
            case DetectionType.Law:
                return AlignmentHelper.IsLawful(creature.Stats.CharacterAlignment);
            case DetectionType.Undead:
                string ct = creature.Stats.CreatureType;
                return !string.IsNullOrWhiteSpace(ct)
                    && ct.Trim().Equals("Undead", System.StringComparison.OrdinalIgnoreCase);
            default:
                return false;
        }
    }

    /// <summary>
    /// Scan all characters within 60 ft (12 squares) of the caster and build DetectedCreatures list.
    /// Uses Chebyshev distance for the "cone" (simplified as range in tactical combat).
    /// </summary>
    public void ScanForCreatures(List<CharacterController> allCharacters)
    {
        DetectedCreatures.Clear();

        if (Caster == null || Caster.Stats == null || Caster == null)
            return;

        Vector2Int casterPos = Caster.GridPosition;
        const int detectionRangeSquares = 12; // 60 ft = 12 squares at 5ft/sq

        foreach (var creature in allCharacters)
        {
            if (creature == null || creature.Stats == null || creature == Caster)
                continue;

            if (creature.Stats.CurrentHP <= 0)
                continue;

            if (creature == null)
                continue;

            // The caster's square to the creature's anchor square (Chebyshev, as before on the ground), with DR10's vertical
            // term across heights (batch 16 step 4; the anchor and the count are SPL-355).
            int dist = VerticalGeometry.AnchorToCellDistanceSquares(creature, casterPos, Caster != null ? Caster.ElevationFeet : 0, chebyshev: true);

            if (dist > detectionRangeSquares)
                continue;

            if (!CreatureMatchesDetection(creature, Type))
                continue;

            int hd = creature.Stats.GetHitDice();
            DetectedCreatures.Add(new DetectedCreatureInfo
            {
                Creature = creature,
                CreatureName = creature.Stats.CharacterName,
                AuraStrength = DetectedCreatureInfo.CalculateAuraStrength(creature.Stats, Type),
                HitDice = hd,
                GridPosition = creature.GridPosition
            });
        }
    }

    /// <summary>
    /// Build a summary string based on how many concentration rounds have passed.
    /// Per D&D 3.5e PHB:
    ///   Round 1: Presence or absence
    ///   Round 2: Number of auras and strength of strongest
    ///   Round 3+: Location and strength of each aura
    /// The names and Hit Dice, which no detect spell tells, are tagged for PartyLog: draw the text through PartyLog.Filter.
    /// </summary>
    public string GetDetectionSummary()
    {
        string typeLabel = Type == DetectionType.Undead ? "undead" : Type.ToString().ToLower();
        int count = DetectedCreatures.Count;

        if (count == 0)
            return $"No {typeLabel} auras detected within 60 ft.";

        if (ConcentrationRounds <= 1)
        {
            return $"You sense the presence of {typeLabel} auras nearby.";
        }
        else if (ConcentrationRounds == 2)
        {
            // Find strongest aura
            string strongest = "Faint";
            foreach (var dc in DetectedCreatures)
            {
                if (dc.AuraStrength == "Overwhelming") { strongest = "Overwhelming"; break; }
                if (dc.AuraStrength == "Strong" && strongest != "Overwhelming") strongest = "Strong";
                if (dc.AuraStrength == "Moderate" && strongest != "Strong" && strongest != "Overwhelming") strongest = "Moderate";
            }
            return $"{count} {typeLabel} aura(s) detected. Strongest: {strongest}.";
        }
        else
        {
            // Full detail
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"{count} {typeLabel} aura(s) detected:");
            foreach (var dc in DetectedCreatures)
            {
                sb.AppendLine($"  • {PartyLog.Name(dc.Creature, $"{dc.CreatureName}: ")}{dc.AuraStrength} aura{PartyLog.Hd(dc.Creature, $" (HD {dc.HitDice})")}");
            }
            return sb.ToString().TrimEnd();
        }
    }

    /// <summary>
    /// Create detection data from a spell ID.
    /// </summary>
    public static AlignmentDetectionEffectData CreateFromSpell(string spellId, CharacterController caster)
    {
        var data = new AlignmentDetectionEffectData();
        data.SetCaster(caster);
        data.SourceSpellId = spellId;

        switch (spellId)
        {
            case SpellNames.DETECT_CHAOS:
                data.Type = DetectionType.Chaos;
                data.SpellDisplayName = "Detect Chaos";
                data.StatusLabel = "DC";
                data.HighlightColor = new Color(0.6f, 0.2f, 0.85f, 0.85f); // Purple for chaos
                break;
            case SpellNames.DETECT_EVIL:
                data.Type = DetectionType.Evil;
                data.SpellDisplayName = "Detect Evil";
                data.StatusLabel = "DE";
                data.HighlightColor = new Color(0.85f, 0.15f, 0.15f, 0.85f); // Red for evil
                break;
            case SpellNames.DETECT_GOOD:
                data.Type = DetectionType.Good;
                data.SpellDisplayName = "Detect Good";
                data.StatusLabel = "DG";
                data.HighlightColor = new Color(1f, 0.85f, 0.2f, 0.85f); // Gold for good
                break;
            case SpellNames.DETECT_LAW:
                data.Type = DetectionType.Law;
                data.SpellDisplayName = "Detect Law";
                data.StatusLabel = "DL";
                data.HighlightColor = new Color(0.2f, 0.5f, 0.9f, 0.85f); // Blue for law
                break;
            case SpellNames.DETECT_UNDEAD:
                data.Type = DetectionType.Undead;
                data.SpellDisplayName = "Detect Undead";
                data.StatusLabel = "DU";
                data.HighlightColor = new Color(0.4f, 0.9f, 0.3f, 0.85f); // Sickly green for undead
                break;
            default:
                Debug.LogWarning($"[AlignmentDetection] Unknown detection spell: {spellId}");
                data.Type = DetectionType.Evil;
                data.SpellDisplayName = "Detect Evil";
                data.StatusLabel = "D?";
                data.HighlightColor = Color.white;
                break;
        }

        return data;
    }

    /// <summary>
    /// Helper to check if a spellId is one of the alignment/undead detection spells.
    /// </summary>
    public static bool IsDetectionSpell(string spellId)
    {
        return spellId == SpellNames.DETECT_CHAOS
            || spellId == SpellNames.DETECT_EVIL
            || spellId == SpellNames.DETECT_GOOD
            || spellId == SpellNames.DETECT_LAW
            || spellId == SpellNames.DETECT_UNDEAD;
    }
}
