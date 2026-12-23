using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The condition tags of <see cref="ConditionalSkillBonus"/> (CHR-067, combat basics step 10b). Each names the situation
/// an MM entry's conditional skill bonus needs; nothing reads them yet (batch 17, fair sight, will match them against the
/// terrain, the light and the creature's form).
/// </summary>
public static class SkillBonusConditions
{
    /// <summary>Tall grass or heavy undergrowth (lion, celestial lion, hyena, dire lion, dire tiger, leopard, tiger; MM
    /// p.31, p.63, p.65, p.274-275, p.281), scrubland or brush (chimera, MM p.34) and forested or overgrown areas (monitor
    /// lizard, MM p.275).</summary>
    public const string TallGrassOrUndergrowth = "TallGrassOrUndergrowth";
    /// <summary>A natural setting (basilisk, MM p.24).</summary>
    public const string NaturalSetting = "NaturalSetting";
    /// <summary>Natural rocky areas (grick, MM p.139; stone giant in rocky terrain, MM p.124).</summary>
    public const string RockyArea = "RockyArea";
    /// <summary>Mountains or underground (grimlock, MM p.140).</summary>
    public const string MountainsOrUnderground = "MountainsOrUnderground";
    /// <summary>Rocky or underground surroundings (troglodyte, MM p.247).</summary>
    public const string RockyOrUnderground = "RockyOrUnderground";
    /// <summary>Underground (svirfneblin: its +2 Hide becomes +4, MM p.132).</summary>
    public const string Underground = "Underground";
    /// <summary>In its lair, covered in refuse (otyugh, MM p.205).</summary>
    public const string InLair = "InLair";
    /// <summary>A web-spinning monstrous spider using its webs (MM p.289: +8 Hide and Move Silently).</summary>
    public const string UsingOwnWebs = "UsingOwnWebs";
    /// <summary>While its chameleon power is in use (yuan-ti halfblood, MM p.264; yuan-ti abomination, MM p.265).</summary>
    public const string ChameleonPower = "ChameleonPower";
    /// <summary>Concealed against a background of stone (gargoyle, MM p.113).</summary>
    public const string StoneBackground = "StoneBackground";
    /// <summary>Surrounded by foliage (giant praying mantis, MM p.285) or in a forest (treant, MM p.245).</summary>
    public const string Foliage = "Foliage";
    /// <summary>In the water (crocodile and giant crocodile, MM p.271; skum underwater, MM p.228).</summary>
    public const string InWater = "InWater";
    /// <summary>Areas of shadowy illumination (shadow and greater shadow, MM p.222; owl's Spot, MM p.277).</summary>
    public const string ShadowyIllumination = "ShadowyIllumination";
    /// <summary>Brightly lit areas (shadow and greater shadow take a -4 penalty on Hide there, MM p.222).</summary>
    public const string BrightLight = "BrightLight";
    /// <summary>While flying (giant owl, MM p.205).</summary>
    public const string InFlight = "InFlight";
    /// <summary>In wolf form (barghest and greater barghest, MM p.23).</summary>
    public const string WolfForm = "WolfForm";
    /// <summary>In canine form (hound archon, MM p.17).</summary>
    public const string CanineForm = "CanineForm";
}

/// <summary>
/// One conditional skill bonus from a creature's MM entry: <see cref="Value"/> of <see cref="Type"/> on
/// <see cref="SkillName"/> while <see cref="Condition"/> holds (a <see cref="SkillBonusConditions"/> tag). The base skill
/// total never includes it (CHR-067, combat basics step 10b): the MM prints totals without it, marked with an asterisk.
/// <para><see cref="Value"/> is ADDED to the creature's unconditional terms, its unconditional racial bonus included: the
/// lion's "Hide bonus improves to +12" (MM p.275) is stored as +8 on top of its +4 racial bonus. Whoever applies it (batch
/// 17) must enter it in the bonus ledger under its own source, <see cref="NpcSkillRules.ConditionalLedgerSource"/>, never
/// under the unconditional bonus's source or owner: <see cref="BonusStacking"/> keeps only the largest bonus of one source,
/// so a shared source would give the lion +8 instead of +12 (racial bonuses of different sources stack, CHR-019).</para>
/// </summary>
[Serializable]
public sealed class ConditionalSkillBonus
{
    public string SkillName;
    /// <summary>Added to the unconditional total while the condition holds (a penalty when negative); see the class notes.</summary>
    public int Value;
    public BonusType Type = BonusType.Racial;
    public string Condition;
    /// <summary>The MM page that states it.</summary>
    public int SourcePage;

    public ConditionalSkillBonus() { }

    public ConditionalSkillBonus(string skillName, int value, BonusType type, string condition, int sourcePage)
    {
        SkillName = skillName;
        Value = value;
        Type = type;
        Condition = condition;
        SourcePage = sourcePage;
    }

    public ConditionalSkillBonus Clone() => new ConditionalSkillBonus(SkillName, Value, Type, Condition, SourcePage);

    /// <summary>A deep copy of <paramref name="source"/> (entries are mutable; CRE-023). Never null.</summary>
    public static List<ConditionalSkillBonus> CloneList(List<ConditionalSkillBonus> source)
    {
        var copy = new List<ConditionalSkillBonus>();
        if (source == null)
            return copy;
        for (int i = 0; i < source.Count; i++)
        {
            if (source[i] != null)
                copy.Add(source[i].Clone());
        }
        return copy;
    }

    public override string ToString() => $"{(Value >= 0 ? "+" : "")}{Value} {Type} on {SkillName} when {Condition}";
}

/// <summary>
/// Gives a spawned NPC the skills of its definition (CHR-067, combat basics step 10b): the ranks of
/// <see cref="NPCDefinition.SkillRanks"/> become the creature's <see cref="CharacterStats.Skills"/> entries, the entry's
/// own racial bonuses (<see cref="NPCDefinition.RacialSkillBonuses"/>) go in <see cref="CharacterStats.Bonuses"/> as
/// <see cref="BonusType.Racial"/>, and its conditional bonuses are copied to
/// <see cref="CharacterStats.ConditionalSkillBonuses"/>, off the total. Every other term of the check (ability, size on
/// Hide, feats, the race's own bonuses, armor check penalty) comes from <see cref="CharacterStats.GetSkillBonus"/>, the
/// same path a PC's check takes.
/// </summary>
public static class NpcSkillRules
{
    /// <summary>The <see cref="BonusLedger"/> owner of an NPC's MM racial skill bonuses.</summary>
    public static readonly object RacialBonusOwner = new object();

    /// <summary>
    /// Writes <paramref name="def"/>'s skills into <paramref name="stats"/> (called by
    /// GameManager.InitializeNPCFromDefinition after the race is attached). Replaces earlier MM racial bonuses and
    /// conditional bonuses; a rank already set by a class rule (the bard's Perform) is kept unless the entry names that
    /// skill. Returns the number of skills given ranks.
    /// </summary>
    public static int ApplyFromDefinition(CharacterStats stats, NPCDefinition def)
    {
        if (stats == null || def == null)
            return 0;

        stats.Skills ??= new Dictionary<string, Skill>(StringComparer.OrdinalIgnoreCase);
        int written = 0;
        if (def.SkillRanks != null)
        {
            foreach (KeyValuePair<string, int> kvp in def.SkillRanks)
            {
                Skill skill = GetOrCreateSkill(stats, kvp.Key);
                if (skill == null)
                    continue;
                skill.Ranks = Mathf.Max(0, kvp.Value);
                skill.IsClassSkill = IsClassSkillOf(def, skill.SkillName);
                written++;
            }
        }

        stats.Bonuses.RemoveOwner(RacialBonusOwner);
        if (def.RacialSkillBonuses != null)
        {
            foreach (KeyValuePair<string, int> kvp in def.RacialSkillBonuses)
            {
                string name = CanonicalSkillName(kvp.Key);
                stats.Bonuses.Add(RacialBonusOwner, BonusTarget.Skill, BonusType.Racial, kvp.Value,
                    "MM racial " + name, label: "racial", detail: name);
            }
        }

        stats.ConditionalSkillBonuses = ConditionalSkillBonus.CloneList(def.ConditionalSkillBonuses);
        return written;
    }

    /// <summary>
    /// Whether <paramref name="skillName"/> is a class skill of <paramref name="def"/> (PHB p.62; MM p.291): a class skill of
    /// its real class levels (<see cref="ClassSkillDefinitions.GetClassSkills"/>), or, when it has racial Hit Dice, one of
    /// the skills its MM entry lists (the skills racial Hit Dice buy are class skills). A creature with racial Hit Dice only
    /// and no entry here counts every skill it holds ranks in as a class skill. So the MM 1st-level warriors' four skills
    /// (a goblin's Hide) and a DMG sample's cross-class picks (the fighter's Move Silently) are cross-class skills.
    /// </summary>
    public static bool IsClassSkillOf(NPCDefinition def, string skillName)
    {
        if (def == null || string.IsNullOrEmpty(skillName))
            return false;
        bool racialOnly = def.ResolveClassLevelsAreRacialHitDice();
        if (!racialOnly && def.Level > 0 && !string.IsNullOrWhiteSpace(def.CharacterClass)
            && ContainsSkill(ClassSkillDefinitions.GetClassSkills(def.CharacterClass), skillName))
            return true;
        if (def.ResolveRacialHitDice() <= 0)
            return false;
        MonsterSkillData.Entry entry = MonsterSkillData.Get(def.Id);
        return entry == null ? racialOnly : entry.Ranks.ContainsKey(skillName);
    }

    /// <summary>
    /// The bonus-ledger source a conditional bonus must use when it is applied (batch 17): its own string, so it stacks
    /// with the unconditional racial bonus instead of competing with it (see <see cref="ConditionalSkillBonus"/>).
    /// </summary>
    public static string ConditionalLedgerSource(ConditionalSkillBonus bonus)
        => bonus == null ? null : "MM " + CanonicalSkillName(bonus.SkillName) + " (" + bonus.Condition + ")";

    private static bool ContainsSkill(HashSet<string> skills, string skillName)
    {
        if (skills == null)
            return false;
        if (skills.Contains(skillName))
            return true;
        foreach (string s in skills)
        {
            if (string.Equals(s, skillName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>The creature's conditional bonuses on <paramref name="skillName"/> (none when it has none).</summary>
    public static List<ConditionalSkillBonus> ConditionalBonusesFor(CharacterStats stats, string skillName)
    {
        var list = new List<ConditionalSkillBonus>();
        if (stats?.ConditionalSkillBonuses == null || string.IsNullOrEmpty(skillName))
            return list;
        foreach (ConditionalSkillBonus bonus in stats.ConditionalSkillBonuses)
        {
            if (bonus != null && string.Equals(bonus.SkillName, skillName, StringComparison.OrdinalIgnoreCase))
                list.Add(bonus);
        }
        return list;
    }

    /// <summary>The PHB name of <paramref name="skillName"/> (ClassSkillDefinitions.AllSkills), else the name as given.</summary>
    public static string CanonicalSkillName(string skillName)
    {
        if (string.IsNullOrWhiteSpace(skillName))
            return skillName;
        string trimmed = skillName.Trim();
        foreach (var skillDef in ClassSkillDefinitions.AllSkills)
        {
            if (string.Equals(skillDef.name, trimmed, StringComparison.OrdinalIgnoreCase))
                return skillDef.name;
        }
        return trimmed;
    }

    private static Skill GetOrCreateSkill(CharacterStats stats, string skillName)
    {
        string name = CanonicalSkillName(skillName);
        if (string.IsNullOrEmpty(name))
            return null;
        if (stats.Skills.TryGetValue(name, out Skill existing) && existing != null)
            return existing;

        foreach (var skillDef in ClassSkillDefinitions.AllSkills)
        {
            if (!string.Equals(skillDef.name, name, StringComparison.OrdinalIgnoreCase))
                continue;
            var skill = new Skill(skillDef.name, skillDef.ability, isClassSkill: true, trainedOnly: skillDef.trainedOnly);
            stats.Skills[skillDef.name] = skill;
            return skill;
        }

        Debug.LogWarning($"[NpcSkills] {stats.CharacterName}: unknown skill '{skillName}' in the definition's ranks (CHR-067).");
        return null;
    }
}
