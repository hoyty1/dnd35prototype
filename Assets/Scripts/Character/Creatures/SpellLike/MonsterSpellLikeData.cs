using System;
using System.Collections.Generic;
using System.Text;
using DND35e.Identifiers;

/// <summary>
/// The Monster Manual's spell-like ability lists (Sp) of the in-scope creatures, the couatl (step 19) and
/// five MM creatures added on 2026-12-23 (aboleth, bearded devil, blue slaad, bralani, green slaad), as data (batch 16 step 17,
/// docs/designs/mm_specials_batch16.md, finding F6; CRE-015, CRE-017, CRE-320; MM p.315). Each entry is the MM's list in
/// the MM's order, re-read in the MM on 2026-12-03: the uses (at will, per day or per hour), the stated caster level (0 =
/// the Hit Dice, MM p.315), "self only" and the entry's notes. <see cref="For"/> gives an NPC entry a fresh copy for
/// <see cref="NPCDefinition.SpellLikeAbilities"/> and <see cref="Text"/> prints its <c>SpecialAbilities</c> line from the
/// same data, so the text never drifts from what the creature can cast. The dragons' lists come by age and colour from
/// <see cref="ForDragon"/> (MM p.68-91 age tables).
/// <para>RAW and readings applied:</para>
/// <list type="bullet">
/// <item>An ability whose spell <c>SpellDatabase</c> lacks stays in the data under its own snake_case id (the MM's list
/// is complete here) and is left out at the spawn by <see cref="SpellLikeAbilityRules.GrantAll"/>, which logs it
/// (delegated RAW reading DR4: an SLA works like its spell, so without the spell there is no ability; nothing is
/// substituted). <see cref="MissingSpellIds"/> lists them (SPL-365, SPL-363 for speak with animals).</item>
/// <item>A listed use of a game spell that changes the spell's shape or the creatures it can affect (the quasit's cause
/// fear as a 30-ft. burst around itself; the genies' and the earth mephit's change size, enlarge or reduce person that
/// also works on the creature itself, an outsider) is left out the same way, under a variant id, rather than cast as the
/// plain spell (DR4 reading 2026-12-03, RULES_COVERAGE 4.1): casting the plain spell would change the creature's power.
/// A use that only scales an area the plain spell already has (the black dragon's darkness and the brass dragon's
/// endure elements, radius 10 ft. per age category) is the plain spell, its radius noted (SPL-365).</item>
/// <item>Abilities the MM lists as (Sp) that are not spells (summon tanar'ri, a genie's plane shift, the efreeti's
/// wishes, the yuan-ti's produce acid, aversion and chameleon power, the salt mephit's moisture drain) are not in these
/// lists; they stay as text (<see cref="Entry.NotSpells"/>; the plan's Deferred list keeps summoning).</item>
/// <item>A (Su) ability the MM describes "as the spell" (the doppelganger's detect thoughts, the lantern archon's
/// teleport) is not a spell-like ability (MM p.315) and is not here.</item>
/// </list>
/// </summary>
public static class MonsterSpellLikeData
{
    /// <summary>One creature's MM list (a definition's or the dragons' builder's source).</summary>
    public sealed class Entry
    {
        public string NpcId;
        /// <summary>The MM page(s) the list was read from.</summary>
        public string Source;
        /// <summary>The list, in the MM's order (spells the game lacks included; GrantAll leaves those out, DR4).</summary>
        public List<SpellLikeAbility> Abilities = new List<SpellLikeAbility>();
        /// <summary>The caster level as the MM states it, for the text ("3rd", "equals its Hit Dice").</summary>
        public string CasterLevelText;
        /// <summary>The (Sp) abilities of the entry that are not spells, kept as text only (not cast).</summary>
        public List<string> NotSpells = new List<string>();
    }

    private static Dictionary<string, Entry> _entries;

    /// <summary>The creatures with an MM list, in the plan's F6 order.</summary>
    public static IReadOnlyCollection<Entry> Entries
    {
        get { EnsureBuilt(); return _order; }
    }

    private static List<Entry> _order;

    /// <summary>The entry of <paramref name="npcId"/>, or null.</summary>
    public static Entry Get(string npcId)
    {
        EnsureBuilt();
        return npcId != null && _entries.TryGetValue(npcId, out Entry e) ? e : null;
    }

    /// <summary>A fresh copy of <paramref name="npcId"/>'s list for its definition (never shared, CRE-023); null when it has none.</summary>
    public static List<SpellLikeAbility> For(string npcId)
    {
        Entry e = Get(npcId);
        if (e == null || e.Abilities.Count == 0)
            return null;
        return SpellLikeAbility.CloneList(e.Abilities);
    }

    /// <summary>The spell ids of <paramref name="abilities"/> that SpellDatabase lacks (left out at the spawn, DR4).</summary>
    public static List<string> MissingSpellIds(List<SpellLikeAbility> abilities)
    {
        var missing = new List<string>();
        if (abilities == null)
            return missing;
        for (int i = 0; i < abilities.Count; i++)
        {
            SpellLikeAbility a = abilities[i];
            if (a != null && !string.IsNullOrEmpty(a.SpellId) && SpellDatabase.GetSpellQuiet(a.SpellId) == null && !missing.Contains(a.SpellId))
                missing.Add(a.SpellId);
        }
        return missing;
    }

    /// <summary>
    /// The entry's <c>SpecialAbilities</c> line, printed from the data: "Spell-Like Abilities (Sp): at will—aid, continual
    /// flame, detect evil; caster level 3rd (MM p.16)", with the uses left out by DR4 named after it. Empty when the
    /// creature has no list.
    /// </summary>
    public static string Text(string npcId)
    {
        Entry e = Get(npcId);
        if (e == null || e.Abilities.Count == 0)
            return "";
        string text = Describe(e.Abilities, e.CasterLevelText, e.Source);
        // The entry's (Sp) abilities that are no spell (summon tanar'ri, change size, a genie's plane shift, a mephit's
        // moisture drain or boiling rainstorm): named, so the line keeps the MM's list; they have no rules path.
        if (e.NotSpells.Count > 0)
            text += ". Not a spell, no effect in play: " + string.Join(", ", e.NotSpells);
        return text;
    }

    /// <summary>The text of any list (the dragons' too): the groups by frequency in list order, the caster level, and the DR4 omissions.</summary>
    public static string Describe(List<SpellLikeAbility> abilities, string casterLevelText, string source)
    {
        if (abilities == null || abilities.Count == 0)
            return "";
        var groups = new List<KeyValuePair<string, List<string>>>();
        for (int i = 0; i < abilities.Count; i++)
        {
            SpellLikeAbility a = abilities[i];
            if (a == null)
                continue;
            string freq = a.DescribeFrequency();
            int index = groups.FindIndex(g => g.Key == freq);
            if (index < 0)
            {
                groups.Add(new KeyValuePair<string, List<string>>(freq, new List<string>()));
                index = groups.Count - 1;
            }
            groups[index].Value.Add(NameOf(a));
        }
        var sb = new StringBuilder("Spell-Like Abilities (Sp): ");
        for (int g = 0; g < groups.Count; g++)
        {
            if (g > 0)
                sb.Append("; ");
            sb.Append(groups[g].Key).Append("—").Append(string.Join(", ", groups[g].Value));
        }
        if (!string.IsNullOrEmpty(casterLevelText))
            sb.Append("; caster level ").Append(casterLevelText);
        if (!string.IsNullOrEmpty(source))
            sb.Append(" (").Append(source).Append(")");
        List<string> missing = MissingSpellIds(abilities);
        if (missing.Count > 0)
            sb.Append(". Not in the game, left out (DR4): ").Append(string.Join(", ", missing.ConvertAll(Humanize)));
        return sb.ToString();
    }

    private static string NameOf(SpellLikeAbility a)
    {
        SpellData spell = SpellDatabase.GetSpellQuiet(a.SpellId);
        string name = spell != null ? spell.Name.ToLowerInvariant() : Humanize(a.SpellId);
        var notes = new List<string>();
        if (a.SelfOnly)
            notes.Add("self only");
        if (!string.IsNullOrEmpty(a.Notes))
            notes.Add(a.Notes);
        return notes.Count > 0 ? name + " (" + string.Join("; ", notes) + ")" : name;
    }

    private static string Humanize(string id)
        => string.IsNullOrEmpty(id) ? "" : id.Replace("_", " ");

    // ── Data ──────────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Ids of spells the game lacks (DR4; SPL-365, SPL-363): kept in the data so the list is the MM's, left out at the spawn.</summary>
    public const string Misdirection = "misdirection";
    public const string MassBullsStrength = "mass_bulls_strength";
    public const string Commune = "commune";
    public const string PassWithoutTrace = "pass_without_trace";
    public const string Tongues = "tongues";
    public const string WaterBreathing = "water_breathing";
    public const string GaseousForm = "gaseous_form";
    public const string AnimalTrance = "animal_trance";
    public const string BalefulPolymorph = "baleful_polymorph";
    public const string GreaterTeleport = "greater_teleport";
    public const string EtherealJaunt = "ethereal_jaunt";
    public const string ClairaudienceClairvoyance = "clairaudience_clairvoyance";
    public const string SpeakWithAnimals = "speak_with_animals";
    public const string CreateFoodAndWater = "create_food_and_water";
    public const string CreateWine = "create_wine";
    public const string MajorCreation = "major_creation";
    public const string PermanentImage = "permanent_image";
    public const string WindWalk = "wind_walk";
    public const string ChillMetal = "chill_metal";
    public const string StoneShape = "stone_shape";
    public const string IllusoryWall = "illusory_wall";
    public const string MirageArcana = "mirage_arcana";
    public const string ProgrammedImage = "programmed_image";
    public const string ProjectImage = "project_image";
    public const string Veil = "veil";
    public const string DispelLaw = "dispel_law";
    /// <summary>The quasit's cause fear as a 30-ft. radius burst around itself (MM p.46): not the single-target spell, so left out (DR4).</summary>
    public const string CauseFearQuasitBurst = "cause_fear_30ft_burst";
    /// <summary>
    /// Change size (MM p.116-117 the janni and the efreeti, p.182 the earth mephit): enlarge or reduce person that also
    /// works on the creature itself (an outsider, which the spell cannot affect, PHB p.226), the equivalent of a 2nd-level
    /// spell; a variant, so left out (DR4).
    /// </summary>
    public const string ChangeSize = "change_size";

    private static SpellLikeAbility AtWill(string id, int cl = 0, bool self = false, string notes = null)
        => new SpellLikeAbility { SpellId = id, UsesPerDay = 0, CasterLevel = cl, SelfOnly = self, Notes = notes, Source = SpellLikeAbility.SourceCreature };

    private static SpellLikeAbility PerDay(int uses, string id, int cl = 0, bool self = false, string notes = null)
        => new SpellLikeAbility { SpellId = id, UsesPerDay = uses, CasterLevel = cl, SelfOnly = self, Notes = notes, Source = SpellLikeAbility.SourceCreature };

    private static SpellLikeAbility PerHour(string id, int cl = 0, bool self = false, string notes = null)
        => new SpellLikeAbility { SpellId = id, UsesPerDay = 1, PerHour = true, CasterLevel = cl, SelfOnly = self, Notes = notes, Source = SpellLikeAbility.SourceCreature };

    private static void Add(string id, string source, string clText, params SpellLikeAbility[] abilities)
        => AddEntry(id, source, clText, null, abilities);

    private static void AddEntry(string id, string source, string clText, string[] notSpells, params SpellLikeAbility[] abilities)
    {
        var e = new Entry { NpcId = id, Source = source, CasterLevelText = clText };
        if (abilities != null)
            e.Abilities.AddRange(abilities);
        if (notSpells != null)
            e.NotSpells.AddRange(notSpells);
        _entries[id] = e;
        _order.Add(e);
    }

    private static void EnsureBuilt()
    {
        if (_entries != null)
            return;
        _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        _order = new List<Entry>();

        // Lantern archon (MM p.16): at will aid, detect evil, continual flame; caster level 3rd.
        Add("lantern_archon", "MM p.16", "3rd",
            AtWill(SpellNames.AID, 3), AtWill(SpellNames.DETECT_EVIL, 3), AtWill(SpellNames.CONTINUAL_FLAME, 3));
        // Hound archon (MM p.17): at will aid, continual flame, detect evil, message; caster level 6th.
        Add("hound_archon", "MM p.17", "6th",
            AtWill(SpellNames.AID, 6), AtWill(SpellNames.CONTINUAL_FLAME, 6), AtWill(SpellNames.DETECT_EVIL, 6), AtWill(SpellNames.MESSAGE, 6));
        // Barghest (MM p.22): at will blink, levitate, misdirection (DC 14), rage (DC 15); 1/day charm monster (DC 16),
        // crushing despair (DC 16), dimension door; caster level = its Hit Dice.
        Add("barghest", "MM p.22", "equal to its Hit Dice", BarghestList());
        // Greater barghest (MM p.23): every barghest ability plus at will invisibility sphere; 1/day mass bull's strength,
        // mass enlarge; caster level = its Hit Dice.
        var greater = new List<SpellLikeAbility>(BarghestList())
        {
            AtWill(SpellNames.INVISIBILITY_SPHERE), PerDay(1, MassBullsStrength), PerDay(1, SpellNames.MASS_ENLARGE_PERSON)
        };
        Add("greater_barghest", "MM p.22-23", "equal to its Hit Dice", greater.ToArray());
        // Drow (MM p.103): 1/day dancing lights, darkness, faerie fire; caster level = its class levels (the Hit Dice of a
        // 1st-level warrior).
        Add("drow", "MM p.103", "equal to its class levels",
            PerDay(1, SpellNames.DANCING_LIGHTS), PerDay(1, SpellNames.DARKNESS), PerDay(1, SpellNames.FAERIE_FIRE));
        // Derro (MM p.49): at will darkness, ghost sound; 1/day daze (DC 13), sound burst (DC 15); caster level 3rd.
        Add("derro", "MM p.49", "3rd",
            AtWill(SpellNames.DARKNESS, 3), AtWill(SpellNames.GHOST_SOUND, 3), PerDay(1, SpellNames.DAZE, 3), PerDay(1, SpellNames.SOUND_BURST, 3));
        // Svirfneblin (MM p.132): 1/day blindness/deafness (DC 13 typical), blur, disguise self; caster level = class
        // levels; the DCs are Charisma-based with a +4 racial modifier (DcBonus).
        Add("svirfneblin", "MM p.132", "equal to its class levels",
            Svirf(SpellNames.BLINDNESS_DEAFNESS), Svirf(SpellNames.BLUR), Svirf(SpellNames.DISGUISE_SELF));
        // Duergar (MM p.92): 1/day enlarge person and invisibility as a wizard of twice its class level (minimum 3rd),
        // affecting only the duergar (a 1st-level warrior: caster level 3rd).
        Add("duergar", "MM p.92", "twice its class level, minimum 3rd",
            PerDay(1, SpellNames.ENLARGE_PERSON, 3, self: true), PerDay(1, SpellNames.INVISIBILITY, 3, self: true));
        // Imp (MM p.56): at will detect good, detect magic, invisibility (self only); 1/day suggestion (DC 15); caster level
        // 6th; once per week commune (caster level 12th).
        Add("imp", "MM p.56", "6th",
            AtWill(SpellNames.DETECT_GOOD, 6), AtWill(SpellNames.DETECT_MAGIC, 6), AtWill(SpellNames.INVISIBILITY, 6, self: true),
            PerDay(1, SpellNames.SUGGESTION, 6), PerDay(1, Commune, 12, notes: "1/week"));
        // Quasit (MM p.46): at will detect good, detect magic, invisibility (self only); 1/day cause fear as a 30-ft.
        // radius around the quasit (DC 11); caster level 6th; once per week commune (caster level 12th).
        Add("quasit", "MM p.46", "6th",
            AtWill(SpellNames.DETECT_GOOD, 6), AtWill(SpellNames.DETECT_MAGIC, 6), AtWill(SpellNames.INVISIBILITY, 6, self: true),
            PerDay(1, CauseFearQuasitBurst, 6), PerDay(1, Commune, 12, notes: "1/week"));
        // Dretch (MM p.42-43): 1/day cause fear (DC 11), stinking cloud (DC 13); caster level 2nd. Summon tanar'ri is
        // not a spell (Deferred).
        AddEntry("dretch", "MM p.43", "2nd", new[] { "summon tanar'ri" },
            PerDay(1, SpellNames.CAUSE_FEAR, 2), PerDay(1, SpellNames.STINKING_CLOUD, 2));
        // Green hag (MM p.143): at will dancing lights, disguise self, ghost sound (DC 12), invisibility, pass without
        // trace, tongues, water breathing; caster level 9th.
        Add("green_hag", "MM p.143", "9th",
            AtWill(SpellNames.DANCING_LIGHTS, 9), AtWill(SpellNames.DISGUISE_SELF, 9), AtWill(SpellNames.GHOST_SOUND, 9),
            AtWill(SpellNames.INVISIBILITY, 9), AtWill(PassWithoutTrace, 9), AtWill(Tongues, 9), AtWill(WaterBreathing, 9));
        // Annis (MM p.143): 3/day disguise self, fog cloud; caster level 8th.
        Add("annis", "MM p.143", "8th",
            PerDay(3, SpellNames.DISGUISE_SELF, 8), PerDay(3, SpellNames.FOG_CLOUD, 8));
        // Mind flayer (MM p.187), psionics (Sp): at will charm monster (DC 17), detect thoughts (DC 15), levitate, plane
        // shift, suggestion (DC 16); effective caster level 8th.
        Add("mind_flayer", "MM p.187", "8th",
            AtWill(SpellNames.CHARM_MONSTER, 8), AtWill(SpellNames.DETECT_THOUGHTS, 8), AtWill(SpellNames.LEVITATE, 8),
            AtWill(SpellNames.PLANE_SHIFT, 8), AtWill(SpellNames.SUGGESTION, 8));
        // Ogre mage (MM p.200): at will darkness, invisibility; 1/day charm person (DC 14), cone of cold (DC 18), gaseous
        // form, sleep (DC 14); caster level 9th. (Change shape is supernatural, not a polymorph SLA.)
        Add("ogre_mage", "MM p.200", "9th",
            AtWill(SpellNames.DARKNESS, 9), AtWill(SpellNames.INVISIBILITY, 9), PerDay(1, SpellNames.CHARM_PERSON, 9),
            PerDay(1, SpellNames.CONE_OF_COLD, 9), PerDay(1, GaseousForm, 9), PerDay(1, SpellNames.SLEEP, 9));
        // Yuan-ti (MM p.262-265): every yuan-ti has detect poison as a psionic ability (caster level 6th; no use limit
        // stated, so at will). Alternate form, chameleon power, produce acid and aversion are not spells.
        // Pureblood (MM p.263): 1/day animal trance (DC 13), cause fear (DC 12), charm person (DC 12), darkness, entangle
        // (DC 12); caster level 4th.
        AddEntry("yuan_ti_pureblood", "MM p.263", "4th", new[] { "alternate form" },
            AtWill(SpellNames.DETECT_POISON, 6, notes: "caster level 6th"), PerDay(1, AnimalTrance, 4), PerDay(1, SpellNames.CAUSE_FEAR, 4),
            PerDay(1, SpellNames.CHARM_PERSON, 4), PerDay(1, SpellNames.DARKNESS, 4), PerDay(1, SpellNames.ENTANGLE, 4));
        // Halfblood (MM p.264): 3/day animal trance (DC 15), cause fear (DC 14), entangle (DC 14); 1/day deeper darkness,
        // neutralize poison (DC 17), suggestion (DC 16); caster level 8th.
        AddEntry("yuan_ti_halfblood", "MM p.264", "8th", new[] { "alternate form", "chameleon power", "produce acid" },
            AtWill(SpellNames.DETECT_POISON, 6, notes: "caster level 6th"), PerDay(3, AnimalTrance, 8), PerDay(3, SpellNames.CAUSE_FEAR, 8),
            PerDay(3, SpellNames.ENTANGLE, 8), PerDay(1, SpellNames.DEEPER_DARKNESS, 8), PerDay(1, SpellNames.NEUTRALIZE_POISON, 8),
            PerDay(1, SpellNames.SUGGESTION, 8));
        // Abomination (MM p.265): at will animal trance (DC 16), entangle (DC 15); 3/day deeper darkness, neutralize poison
        // (DC 18), suggestion (DC 17); 1/day baleful polymorph (DC 19, into snake form only), fear (DC 18); caster level 10th.
        AddEntry("yuan_ti_abomination", "MM p.265", "10th", new[] { "alternate form", "chameleon power", "produce acid", "aversion" },
            AtWill(SpellNames.DETECT_POISON, 6, notes: "caster level 6th"), AtWill(AnimalTrance, 10), AtWill(SpellNames.ENTANGLE, 10),
            PerDay(3, SpellNames.DEEPER_DARKNESS, 10), PerDay(3, SpellNames.NEUTRALIZE_POISON, 10), PerDay(3, SpellNames.SUGGESTION, 10),
            PerDay(1, BalefulPolymorph, 10), PerDay(1, SpellNames.FEAR, 10));
        // Janni (MM p.116-117): 3/day invisibility (self only), speak with animals; caster level 12th; once per day create
        // food and water (caster level 7th) and ethereal jaunt (caster level 12th, for 1 hour). Change size, 2/day: enlarge
        // or reduce person that also works on the janni, Fortitude DC 13 negates, a 2nd-level equivalent (a variant, DR4).
        // Plane shift (linked hands only) is an (Sp) ability that is not the spell.
        AddEntry("janni", "MM p.116-117", "12th", new[] { "plane shift" },
            PerDay(3, SpellNames.INVISIBILITY, 12, self: true), PerDay(3, SpeakWithAnimals, 12),
            PerDay(1, CreateFoodAndWater, 7), PerDay(1, EtherealJaunt, 12),
            PerDay(2, ChangeSize, 12, notes: "enlarge or reduce person, also on itself; Fortitude DC 13 negates; a 2nd-level equivalent"));
        // Succubus (MM p.47-48): at will charm monster (DC 22), detect good, detect thoughts (DC 20), ethereal jaunt (self
        // plus 50 pounds), suggestion (DC 21), greater teleport (self plus 50 pounds); caster level 12th.
        AddEntry("succubus", "MM p.48", "12th", new[] { "summon tanar'ri" },
            AtWill(SpellNames.CHARM_MONSTER, 12), AtWill(SpellNames.DETECT_GOOD, 12), AtWill(SpellNames.DETECT_THOUGHTS, 12),
            AtWill(EtherealJaunt, 12, self: true), AtWill(SpellNames.SUGGESTION, 12), AtWill(GreaterTeleport, 12, self: true));
        // Erinyes (MM p.54): at will greater teleport (self plus 50 pounds), charm monster (DC 19), minor image (DC 17),
        // unholy blight (DC 19); caster level 12th.
        AddEntry("erinyes", "MM p.54", "12th", new[] { "summon baatezu" },
            AtWill(GreaterTeleport, 12, self: true), AtWill(SpellNames.CHARM_MONSTER, 12), AtWill(SpellNames.MINOR_IMAGE, 12),
            AtWill(SpellNames.UNHOLY_BLIGHT, 12));
        // Babau (MM p.40): at will darkness, dispel magic, see invisibility, greater teleport (self plus 50 pounds); caster
        // level 7th.
        AddEntry("babau", "MM p.40", "7th", new[] { "summon tanar'ri" },
            AtWill(SpellNames.DARKNESS, 7), AtWill(SpellNames.DISPEL_MAGIC, 7), AtWill(SpellNames.SEE_INVISIBLE, 7),
            AtWill(GreaterTeleport, 7, self: true));
        // Djinni (MM p.114): at will invisibility (self only); 1/day create food and water, create wine, major creation,
        // persistent image (DC 17), wind walk; once per day gaseous form; caster level 20th.
        AddEntry("djinni", "MM p.114", "20th", new[] { "plane shift" },
            AtWill(SpellNames.INVISIBILITY, 20, self: true), PerDay(1, CreateFoodAndWater, 20), PerDay(1, CreateWine, 20),
            PerDay(1, MajorCreation, 20), PerDay(1, SpellNames.PERSISTENT_IMAGE, 20), PerDay(1, WindWalk, 20), PerDay(1, GaseousForm, 20));
        // Efreeti (MM p.115-116): at will detect magic, produce flame, pyrotechnics (DC 14), scorching ray (1 ray only);
        // 3/day invisibility, wall of fire (DC 16); 1/day gaseous form, permanent image (DC 18); caster level 12th. The one
        // ray holds only while the game's scorching ray fires one ray: SPL-125's fix must cap this ability at one. Change
        // size, 2/day: enlarge or reduce person that also works on the efreeti, Fortitude DC 13 negates, a 2nd-level
        // equivalent (a variant, DR4). Granting wishes (to nongenies only) is no combat ability; plane shift is not the spell.
        AddEntry("efreeti", "MM p.116-117", "12th", new[] { "plane shift", "grant wishes (to nongenies only)" },
            AtWill(SpellNames.DETECT_MAGIC, 12), AtWill(SpellNames.PRODUCE_FLAME, 12), AtWill(SpellNames.PYROTECHNICS, 12),
            AtWill(SpellNames.SCORCHING_RAY, 12, notes: "1 ray only"), PerDay(3, SpellNames.INVISIBILITY, 12), PerDay(3, SpellNames.WALL_OF_FIRE, 12),
            PerDay(1, GaseousForm, 12), PerDay(1, PermanentImage, 12),
            PerDay(2, ChangeSize, 12, notes: "enlarge or reduce person, also on itself; Fortitude DC 13 negates; a 2nd-level equivalent"));

        // The ten mephits (MM p.181-185): save DC 12 + spell level (Charisma-based). Summon mephit is not a spell (Deferred).
        string[] summonMephit = { "summon mephit (1/day, a 25% chance of one mephit of its kind)" };
        AddEntry("air_mephit", "MM p.181", "3rd (blur), 6th (gust of wind)", summonMephit,
            PerHour(SpellNames.BLUR, 3, self: true), PerDay(1, SpellNames.GUST_OF_WIND, 6));
        AddEntry("dust_mephit", "MM p.181", "3rd (blur), 6th (wind wall)", summonMephit,
            PerHour(SpellNames.BLUR, 3, self: true), PerDay(1, SpellNames.WIND_WALL, 6));
        // Earth: 1/day soften earth and stone (caster level 6th); its change size, once per hour, is enlarge person on itself
        // only, a 2nd-level equivalent: it works on a non-humanoid, so it is a variant left out (DR4).
        AddEntry("earth_mephit", "MM p.182", "6th", summonMephit,
            PerDay(1, SpellNames.SOFTEN_EARTH, 6), PerHour(ChangeSize, 0, self: true, notes: "enlarge person on itself only; a 2nd-level equivalent"));
        // Fire: 1/hour scorching ray (DC 14) as cast by a 3rd-level sorcerer; 1/day heat metal (DC 14); caster level 6th.
        AddEntry("fire_mephit", "MM p.182", "6th (scorching ray as a 3rd-level sorcerer)", summonMephit,
            PerHour(SpellNames.SCORCHING_RAY, 3), PerDay(1, SpellNames.HEAT_METAL, 6));
        // Ice: 1/hour magic missile (caster level 3rd); 1/day chill metal (DC 14, caster level 6th).
        AddEntry("ice_mephit", "MM p.183", "3rd (magic missile), 6th (chill metal)", summonMephit,
            PerHour(SpellNames.MAGIC_MISSILE, 3), PerDay(1, ChillMetal, 6));
        // Magma: 1/day pyrotechnics (DC 14), itself the fire source; caster level 6th.
        AddEntry("magma_mephit", "MM p.183", "6th", new[] { "summon mephit (1/day, a 25% chance of one mephit of its kind)", "change shape (Su, lava form)" },
            PerDay(1, SpellNames.PYROTECHNICS, 6, notes: "its own body is the fire source"));
        // Ooze: 1/hour Melf's acid arrow (caster level 3rd); 1/day stinking cloud (DC 15, caster level 6th).
        AddEntry("ooze_mephit", "MM p.184", "3rd (acid arrow), 6th (stinking cloud)", summonMephit,
            PerHour(SpellNames.MELFS_ACID_ARROW, 3), PerDay(1, SpellNames.STINKING_CLOUD, 6));
        // Salt: 1/hour glitterdust (DC 14, caster level 3rd); its 1/day moisture drain is no spell.
        AddEntry("salt_mephit", "MM p.184", "3rd", new[] { "summon mephit (1/day, a 25% chance of one mephit of its kind)", "moisture drain (1/day, 20-ft. radius, 2d8)" },
            PerHour(SpellNames.GLITTERDUST, 3));
        // Steam: 1/hour blur (caster level 3rd); its 1/day boiling rainstorm is no spell.
        AddEntry("steam_mephit", "MM p.184", "3rd", new[] { "summon mephit (1/day, a 25% chance of one mephit of its kind)", "boiling rainstorm (1/day)" },
            PerHour(SpellNames.BLUR, 3, self: true));
        // Water: 1/hour Melf's acid arrow (caster level 3rd); 1/day stinking cloud (DC 15, caster level 6th).
        AddEntry("water_mephit", "MM p.185", "3rd (acid arrow), 6th (stinking cloud)", summonMephit,
            PerHour(SpellNames.MELFS_ACID_ARROW, 3), PerDay(1, SpellNames.STINKING_CLOUD, 6));

        // Unicorn (MM p.249-250): at will detect evil (a free action); 3/day cure light wounds and 1/day cure moderate
        // wounds (caster level 5th) by a touch of its horn; 1/day neutralize poison (DC 21, caster level 8th); 1/day
        // greater teleport, within its forest home only.
        Add("unicorn", "MM p.249-250", "5th (cures), 8th (neutralize poison)",
            AtWill(SpellNames.DETECT_EVIL, 0, notes: "free action"), PerDay(3, SpellNames.CURE_LIGHT_WOUNDS, 5),
            PerDay(1, SpellNames.CURE_MODERATE_WOUNDS, 5), PerDay(1, SpellNames.NEUTRALIZE_POISON, 8),
            PerDay(1, GreaterTeleport, 0, self: true, notes: "within its forest home"));
        // Drider (MM p.89-90): 1/day dancing lights (DC 13), clairaudience/clairvoyance, darkness, detect good, detect
        // law, detect magic, dispel magic, faerie fire, levitate, suggestion (DC 16); caster level 6th.
        Add("drider", "MM p.90", "6th",
            PerDay(1, SpellNames.DANCING_LIGHTS, 6), PerDay(1, ClairaudienceClairvoyance, 6), PerDay(1, SpellNames.DARKNESS, 6),
            PerDay(1, SpellNames.DETECT_GOOD, 6), PerDay(1, SpellNames.DETECT_LAW, 6), PerDay(1, SpellNames.DETECT_MAGIC, 6),
            PerDay(1, SpellNames.DISPEL_MAGIC, 6), PerDay(1, SpellNames.FAERIE_FIRE, 6), PerDay(1, SpellNames.LEVITATE, 6),
            PerDay(1, SpellNames.SUGGESTION, 6));
        // Couatl (MM p.37), psionics (Sp), batch 16 step 19 (outside the levels 1-8 tables, owner question Q2's default): at
        // will detect chaos, evil, good, law, detect thoughts (DC 15), invisibility, plane shift (DC 20); effective caster
        // level 9th. Its ethereal jaunt is supernatural, so not here.
        Add("couatl", "MM p.37", "9th",
            AtWill(SpellNames.DETECT_CHAOS, 9), AtWill(SpellNames.DETECT_EVIL, 9), AtWill(SpellNames.DETECT_GOOD, 9),
            AtWill(SpellNames.DETECT_LAW, 9), AtWill(SpellNames.DETECT_THOUGHTS, 9), AtWill(SpellNames.INVISIBILITY, 9),
            AtWill(SpellNames.PLANE_SHIFT, 9));

        // Creatures added by the 2026-12-23 comparison with the MM, most of them outside the levels 1-8 tables.
        // Aboleth (MM p.8), psionics (Sp): at will hypnotic pattern (DC 15), illusory wall (DC 17), mirage arcana (DC 18),
        // persistent image (DC 18), programmed image (DC 19), project image (DC 20), veil (DC 19); caster level 16th.
        Add("aboleth", "MM p.8", "16th",
            AtWill(SpellNames.HYPNOTIC_PATTERN, 16), AtWill(IllusoryWall, 16), AtWill(MirageArcana, 16),
            AtWill(SpellNames.PERSISTENT_IMAGE, 16), AtWill(ProgrammedImage, 16), AtWill(ProjectImage, 16), AtWill(Veil, 16));
        // Bearded devil (MM p.52): at will greater teleport (self plus 50 pounds); caster level 12th. Summon baatezu is
        // not a spell.
        AddEntry("bearded_devil", "MM p.52", "12th", new[] { "summon baatezu" },
            AtWill(GreaterTeleport, 12, self: true));
        // Blue slaad (MM p.230): at will hold person (DC 13), passwall, telekinesis (DC 15); 1/day chaos hammer (DC 14);
        // caster level 8th. Its summon slaad is a line of its own in the NPC entry.
        Add("blue_slaad", "MM p.230", "8th",
            AtWill(SpellNames.HOLD_PERSON, 8), AtWill(SpellNames.PASSWALL, 8), AtWill(SpellNames.TELEKINESIS, 8),
            PerDay(1, SpellNames.CHAOS_HAMMER, 8));
        // Bralani (MM p.94): at will blur, charm person (DC 13), gust of wind (DC 14), mirror image, wind wall; 2/day
        // lightning bolt (DC 15), cure serious wounds (DC 15); caster level 6th.
        Add("bralani", "MM p.94", "6th",
            AtWill(SpellNames.BLUR, 6), AtWill(SpellNames.CHARM_PERSON, 6), AtWill(SpellNames.GUST_OF_WIND, 6),
            AtWill(SpellNames.MIRROR_IMAGE, 6), AtWill(SpellNames.WIND_WALL, 6),
            PerDay(2, SpellNames.LIGHTNING_BOLT, 6), PerDay(2, SpellNames.CURE_SERIOUS_WOUNDS, 6));
        // Green slaad (MM p.230): at will chaos hammer (DC 15), detect magic, detect thoughts (DC 13), fear (DC 15),
        // protection from law, see invisibility, shatter (DC 13); 3/day dispel law (DC 16), deeper darkness, fireball
        // (DC 14); caster level 9th. Its summon slaad is a line of its own in the NPC entry.
        Add("green_slaad", "MM p.230", "9th",
            AtWill(SpellNames.CHAOS_HAMMER, 9), AtWill(SpellNames.DETECT_MAGIC, 9), AtWill(SpellNames.DETECT_THOUGHTS, 9),
            AtWill(SpellNames.FEAR, 9), AtWill(SpellNames.PROTECTION_FROM_LAW, 9), AtWill(SpellNames.SEE_INVISIBLE, 9),
            AtWill(SpellNames.SHATTER, 9), PerDay(3, DispelLaw, 9), PerDay(3, SpellNames.DEEPER_DARKNESS, 9),
            PerDay(3, SpellNames.FIREBALL, 9));
    }

    private static SpellLikeAbility[] BarghestList() => new[]
    {
        AtWill(SpellNames.BLINK), AtWill(SpellNames.LEVITATE), AtWill(Misdirection), AtWill(SpellNames.RAGE),
        PerDay(1, SpellNames.CHARM_MONSTER), PerDay(1, SpellNames.CRUSHING_DESPAIR), PerDay(1, SpellNames.DIMENSION_DOOR)
    };

    private static SpellLikeAbility Svirf(string id)
    {
        SpellLikeAbility a = PerDay(1, id);
        a.DcBonus = 4;
        return a;
    }

    // ── Dragons (CRE-015) ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// A true dragon's spell-like abilities at <paramref name="age"/> (MM p.68-91, the colour's age table and its "Spell-
    /// Like Abilities" line; the game's ages are wyrmling to adult): the abilities of its age and every earlier age, once
    /// per day unless noted, at a caster level equal to its age category or its sorcerer caster level, whichever is
    /// higher (MM p.69). Spells the game lacks stay in the list and are left out at the spawn (DR4): the brass and bronze
    /// dragons' speak with animals, the bronze's create food and water, the copper's stone shape. The black dragon's
    /// corrupt water is not a spell and is not listed (its text keeps it). Every list is a fresh copy.
    /// </summary>
    public static List<SpellLikeAbility> ForDragon(DragonType type, DragonAgeCategory age, int sorcererCasterLevel)
    {
        int a = (int)age;
        int cl = Math.Max(a, sorcererCasterLevel);
        bool juvenile = a >= (int)DragonAgeCategory.Juvenile;
        bool adult = a >= (int)DragonAgeCategory.Adult;
        var list = new List<SpellLikeAbility>();
        switch (type)
        {
            case DragonType.Black:
                // 3/day darkness (juvenile or older; radius 10 ft. per age category, MM p.72; the game's darkness keeps
                // its own radius, SPL-365).
                if (juvenile) list.Add(PerDay(3, SpellNames.DARKNESS, cl, notes: "radius 10 ft. per age category"));
                break;
            case DragonType.Blue:
                // Create/destroy water 3/day at every age (MM p.73); ventriloquism 3/day (adult or older).
                list.Add(PerDay(3, SpellNames.CREATE_WATER, cl, notes: "or destroy water"));
                if (adult) list.Add(PerDay(3, SpellNames.VENTRILOQUISM, cl));
                break;
            case DragonType.Green:
                // Suggestion 3/day (adult or older; MM p.75).
                if (adult) list.Add(PerDay(3, SpellNames.SUGGESTION, cl));
                break;
            case DragonType.Red:
                // Locate object once per day per age category (juvenile or older; MM p.76).
                if (juvenile) list.Add(PerDay(a, SpellNames.LOCATE_OBJECT, cl));
                break;
            case DragonType.White:
                // Fog cloud 3/day (juvenile or older), gust of wind 3/day (adult or older; MM p.77-78).
                if (juvenile) list.Add(PerDay(3, SpellNames.FOG_CLOUD, cl));
                if (adult) list.Add(PerDay(3, SpellNames.GUST_OF_WIND, cl));
                break;
            case DragonType.Brass:
                // At will speak with animals; 3/day endure elements (juvenile or older; radius 10 ft. per age category);
                // 1/day suggestion (adult or older; MM p.80).
                list.Add(AtWill(SpeakWithAnimals, cl));
                if (juvenile) list.Add(PerDay(3, SpellNames.ENDURE_ELEMENTS, cl, notes: "radius 10 ft. per age category"));
                if (adult) list.Add(PerDay(1, SpellNames.SUGGESTION, cl));
                break;
            case DragonType.Bronze:
                // At will speak with animals; 3/day create food and water and fog cloud (adult or older; MM p.82).
                list.Add(AtWill(SpeakWithAnimals, cl));
                if (adult) { list.Add(PerDay(3, CreateFoodAndWater, cl)); list.Add(PerDay(3, SpellNames.FOG_CLOUD, cl)); }
                break;
            case DragonType.Copper:
                // 2/day stone shape (adult or older; MM p.83).
                if (adult) list.Add(PerDay(2, StoneShape, cl));
                break;
            case DragonType.Gold:
                // 3/day bless (juvenile or older; MM p.85).
                if (juvenile) list.Add(PerDay(3, SpellNames.BLESS, cl));
                break;
            case DragonType.Silver:
                // 2/day feather fall (juvenile or older); 3/day fog cloud (adult or older; MM p.87).
                if (adult) list.Add(PerDay(3, SpellNames.FOG_CLOUD, cl));
                if (juvenile) list.Add(PerDay(2, SpellNames.FEATHER_FALL, cl));
                break;
        }
        return list;
    }
}
