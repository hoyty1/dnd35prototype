using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A monster that is hard to see by nature (batch 17 R18). What it does to sight: <see cref="NaturalHidingRules"/>.</summary>
public enum NaturalHiding
{
    None,
    /// <summary>Always invisible, attacks included (phantom fungus, MM p.207; invisible stalker, MM p.161).</summary>
    Invisible,
    /// <summary>Invisible wherever a human could see; a faint outline in the dark (hellcat, MM p.55).</summary>
    InvisibleInLight,
    /// <summary>Total concealment in anything but full daylight (shadow mastiff, MM p.222).</summary>
    ShadowBlend
}

/// <summary>
/// What a creature senses with, and how easily it is sensed (batch 17 step 1; CRE-480, CRE-308, CRE-292, CRE-357, CHR-019).
/// One record holds every sense, so no sense has two sources. An <see cref="NPCDefinition"/> stores only what its entry adds
/// to its type (<see cref="NPCDefinition.Senses"/>); <see cref="CharacterStats.Senses"/> holds type and entry together, a
/// race its own (<see cref="RaceData.Senses"/>) and worn items theirs (<see cref="CharacterStats.ItemSenses"/>).
/// Read a creature's senses through <see cref="SenseRules.Of(CharacterController)"/>, never from one of the parts.
/// Every field is a value, so <see cref="Clone"/> copies them all.
/// </summary>
[Serializable]
public sealed class CreatureSenses
{
    /// <summary>The usual scent range (MM p.314), before wind and the strength of the smell.</summary>
    public const int ScentRangeFeet = 30;

    /// <summary>Range in feet; 0 means the creature lacks the sense.</summary>
    public int DarkvisionFeet, BlindsightFeet, BlindsenseFeet, TremorsenseFeet, ScentFeet;

    /// <summary>
    /// How far light carries for these eyes, as a multiple of a human's, in bright and in shadowy light: 1 and 1; 2 and 2
    /// with low-light vision (PHB p.165); 2 and 4 for true dragons (keen senses, MM p.69); 2 and 5 for the giant owl (MM p.205).
    /// </summary>
    public int LowLightBright = 1, LowLightShadowy = 1;

    /// <summary>How strongly the creature itself smells: 1; 2 strong; 3 overpowering (multiplies a scent range, MM p.314).</summary>
    public int SmellStrength = 1;

    /// <summary>The Spot DC its entry prints for noticing the creature itself, or 0 (R19).</summary>
    public int OwnSpotDc;
    /// <summary><see cref="OwnSpotDc"/> counts only while it holds still (gargoyle; not the gelatinous cube or gray ooze).</summary>
    public bool OwnSpotDcOnlyWhenStill;
    /// <summary>It looks like something else while it holds still, and Spot meets its Hide check, cover or not: the cloaker and the darkmantle (MM p.36, p.38).</summary>
    public bool WaitsByHide;
    /// <summary>One of the creatures that wait for a fight unheard (DR35), but moving, not still: the gelatinous cube (MM p.202). Tremorsense feels it.</summary>
    public bool OnTheMove;

    /// <summary>How it hides by nature (R18).</summary>
    public NaturalHiding Hiding;
    /// <summary>Invisibility Purge does not reveal its natural invisibility (MM p.161, p.207).</summary>
    public bool PurgeProof;

    /// <summary>No sight at all: the grimlock, the destrachan and every ooze. It then has neither darkvision nor low-light vision.</summary>
    public bool Sightless;
    /// <summary>Dazzled in bright sunlight or a Daylight spell (R20): orc, kobold, duergar.</summary>
    public bool LightSensitive;
    /// <summary>Blinded for a round, then dazzled, in such light (R20): drow.</summary>
    public bool LightBlind;
    /// <summary>Sees in magical darkness too (MM p.51). By entry, never from the Baatezu tag (CRE-174, CRE-357).</summary>
    public bool SeesInMagicalDarkness;
    /// <summary>Its blindsight or blindsense works by hearing, so silence and deafness end it (MM p.38, p.50, p.63).</summary>
    public bool SensesByHearing;
    /// <summary>The part of its racial bonus on Listen and on Spot that it loses with that sense: 4 for the darkmantle and the bats (MM p.38, p.63, p.238).</summary>
    public int HearingSkillBonus;
    /// <summary>Constant true seeing (erinyes, MM p.54).</summary>
    public bool TrueSeeing;
    /// <summary>Range in feet at which it sees the invisible: 0 none, <see cref="int.MaxValue"/> without a limit (the spell).</summary>
    public int SeeInvisibleFeet;

    public bool HasLowLightVision => LowLightBright > 1 || LowLightShadowy > 1;

    public CreatureSenses Clone() => (CreatureSenses)MemberwiseClone();

    /// <summary>Low-light vision: twice a human's distance in bright and shadowy light (PHB p.165). Returns this record.</summary>
    public CreatureSenses WithLowLight()
    {
        LowLightBright = Mathf.Max(LowLightBright, 2);
        LowLightShadowy = Mathf.Max(LowLightShadowy, 2);
        return this;
    }

    /// <summary>
    /// Adds <paramref name="other"/> to this record: the best of each sense, since ranges of one sense do not add up.
    /// <see cref="SenseRules"/> takes the sight of a sightless creature away afterwards. Returns this record.
    /// </summary>
    public CreatureSenses Merge(CreatureSenses other)
    {
        if (other == null)
            return this;
        DarkvisionFeet = Mathf.Max(DarkvisionFeet, other.DarkvisionFeet);
        BlindsightFeet = Mathf.Max(BlindsightFeet, other.BlindsightFeet);
        BlindsenseFeet = Mathf.Max(BlindsenseFeet, other.BlindsenseFeet);
        TremorsenseFeet = Mathf.Max(TremorsenseFeet, other.TremorsenseFeet);
        ScentFeet = Mathf.Max(ScentFeet, other.ScentFeet);
        LowLightBright = Mathf.Max(LowLightBright, other.LowLightBright);
        LowLightShadowy = Mathf.Max(LowLightShadowy, other.LowLightShadowy);
        SmellStrength = Mathf.Max(SmellStrength, other.SmellStrength);
        if (other.OwnSpotDc > OwnSpotDc)
        {
            OwnSpotDc = other.OwnSpotDc;
            OwnSpotDcOnlyWhenStill = other.OwnSpotDcOnlyWhenStill;
        }
        WaitsByHide |= other.WaitsByHide;
        OnTheMove |= other.OnTheMove;
        if (other.Hiding != NaturalHiding.None)
            Hiding = other.Hiding;
        PurgeProof |= other.PurgeProof;
        Sightless |= other.Sightless;
        LightSensitive |= other.LightSensitive;
        LightBlind |= other.LightBlind;
        SeesInMagicalDarkness |= other.SeesInMagicalDarkness;
        SensesByHearing |= other.SensesByHearing;
        HearingSkillBonus = Mathf.Max(HearingSkillBonus, other.HearingSkillBonus);
        TrueSeeing |= other.TrueSeeing;
        SeeInvisibleFeet = Mathf.Max(SeeInvisibleFeet, other.SeeInvisibleFeet);
        return this;
    }

    /// <summary>
    /// What a creature keeps of its own senses in another shape (PHB p.197, p.263): the supernatural ones, that is sight in
    /// magical darkness (MM p.51), constant true seeing (MM p.54) and a supernatural invisibility or shadow blend (MM p.161,
    /// p.207, p.222). The extraordinary ones, darkvision and scent among them, go, and so does the hellcat's invisibility in
    /// light (MM p.55). A new record.
    /// </summary>
    public CreatureSenses SupernaturalPart()
    {
        bool keepsHiding = Hiding != NaturalHiding.InvisibleInLight;
        return new CreatureSenses
        {
            SeesInMagicalDarkness = SeesInMagicalDarkness,
            TrueSeeing = TrueSeeing,
            Hiding = keepsHiding ? Hiding : NaturalHiding.None,
            PurgeProof = keepsHiding && PurgeProof
        };
    }

    /// <summary>The record in one line, for logs and tests ("darkvision 60, low-light 2/2, scent 30"); "none" when plain.</summary>
    public override string ToString()
    {
        var parts = new List<string>();
        if (Sightless) parts.Add("sightless");
        if (DarkvisionFeet > 0) parts.Add("darkvision " + DarkvisionFeet);
        if (HasLowLightVision) parts.Add("low-light " + LowLightBright + "/" + LowLightShadowy);
        if (BlindsightFeet > 0) parts.Add("blindsight " + BlindsightFeet);
        if (BlindsenseFeet > 0) parts.Add("blindsense " + BlindsenseFeet);
        if (SensesByHearing) parts.Add("by hearing");
        if (TremorsenseFeet > 0) parts.Add("tremorsense " + TremorsenseFeet);
        if (ScentFeet > 0) parts.Add("scent " + ScentFeet);
        if (TrueSeeing) parts.Add("true seeing");
        if (SeeInvisibleFeet > (TrueSeeing ? OtherSenses.TrueSeeingFeet : 0)) parts.Add("sees invisible" + (SeeInvisibleFeet == int.MaxValue ? "" : " " + SeeInvisibleFeet));
        if (SeesInMagicalDarkness) parts.Add("sees in magical darkness");
        if (LightSensitive) parts.Add("light sensitive");
        if (LightBlind) parts.Add("light blind");
        if (SmellStrength > 1) parts.Add("smell " + SmellStrength);
        if (OwnSpotDc > 0) parts.Add("own Spot DC " + OwnSpotDc + (OwnSpotDcOnlyWhenStill ? " when still" : ""));
        if (WaitsByHide) parts.Add("waits by Hide");
        if (OnTheMove) parts.Add("on the move");
        if (Hiding != NaturalHiding.None) parts.Add("hiding " + Hiding);
        if (PurgeProof) parts.Add("purge-proof");
        return parts.Count > 0 ? string.Join(", ", parts) : "none";
    }
}

/// <summary>
/// Puts a creature's senses together from its type, entry, race, items and spells (batch 17 step 1). The same for PCs and NPCs.
/// </summary>
public static class SenseRules
{
    /// <summary>
    /// Darkvision of an animal met in a dungeon: the DMG says that dungeon animals have developed it and prints no range
    /// (DMG p.76). Delegated RAW reading 2026-12-23 (DR36): 60 ft, the usual range.
    /// </summary>
    public const int DungeonAnimalDarkvisionFeet = 60;

    /// <summary>
    /// A new record of the senses every creature of <paramref name="creatureType"/> has "unless otherwise noted" (MM
    /// p.305-317). A humanoid, or an unknown type, has a human's senses.
    /// </summary>
    public static CreatureSenses TypeDefault(string creatureType)
    {
        var senses = new CreatureSenses();
        if (!CreatureTypeProgressionDatabase.TryParseCreatureType(creatureType, out CreatureTypeId type))
            return senses;
        switch (type)
        {
            case CreatureTypeId.Aberration:        // MM p.305
            case CreatureTypeId.Elemental:         // MM p.308
            case CreatureTypeId.MonstrousHumanoid: // MM p.311
            case CreatureTypeId.Outsider:          // MM p.313
            case CreatureTypeId.Undead:            // MM p.317
            case CreatureTypeId.Vermin:            // MM p.317
                senses.DarkvisionFeet = 60;
                break;
            case CreatureTypeId.Construct:         // MM p.307
            case CreatureTypeId.Dragon:            // MM p.308
            case CreatureTypeId.MagicalBeast:      // MM p.311
                senses.DarkvisionFeet = 60;
                senses.WithLowLight();
                break;
            case CreatureTypeId.Animal:            // MM p.306
            case CreatureTypeId.Fey:               // MM p.309
            case CreatureTypeId.Giant:             // MM p.310
            case CreatureTypeId.Plant:             // MM p.313
                senses.WithLowLight();
                break;
            case CreatureTypeId.Ooze:              // MM p.313: blind, with blindsight (each entry prints the range)
                senses.Sightless = true;
                break;
        }
        return senses;
    }

    /// <summary>
    /// The senses of an entry by itself: its type's and its own, without a race (<see cref="OfDefinition"/> adds that). A
    /// new record; the spawn stores it in <see cref="CharacterStats.Senses"/>. The entry's "Sightless" tag feeds
    /// <see cref="CreatureSenses.Sightless"/>, so the tag stays the only place that says it.
    /// </summary>
    public static CreatureSenses TypeAndEntry(NPCDefinition def)
    {
        if (def == null)
            return new CreatureSenses();
        CreatureSenses senses = TypeDefault(def.CreatureType).Merge(def.Senses);
        if (def.CreatureTags != null)
            for (int i = 0; i < def.CreatureTags.Count; i++)
                senses.Sightless |= string.Equals(def.CreatureTags[i], MirrorImageRules.SightlessTag, StringComparison.OrdinalIgnoreCase);
        return WithoutLostSight(senses);
    }

    /// <summary>Everything a creature spawned from <paramref name="def"/> senses with: type, entry and race. A new record.</summary>
    public static CreatureSenses OfDefinition(NPCDefinition def)
    {
        RaceData race = RacialTraitRules.ResolveNpcRace(def);
        return WithoutLostSight(TypeAndEntry(def).Merge(race != null ? race.Senses : null));
    }

    /// <summary>
    /// The senses of <paramref name="stats"/> without the spells on it: type and entry, race and worn items. A new record.
    /// In a wild shape a creature loses its own extraordinary senses, whether its race or its entry gave them, and the form
    /// gives none (PHB p.37, p.197, p.263): only <see cref="CreatureSenses.SupernaturalPart"/> and slotless items stay.
    /// Alter Self should take them too and does not yet (SPL-354).
    /// </summary>
    public static CreatureSenses Of(CharacterStats stats)
    {
        var senses = new CreatureSenses();
        if (stats == null)
            return senses;
        CreatureSenses own = stats.Senses;
        if (own != null && WildShapeRules.IsWildShaped(stats))
            own = own.SupernaturalPart();
        senses.Merge(own).Merge(stats.Race != null ? stats.Race.Senses : null).Merge(stats.ItemSenses);
        return WithoutLostSight(senses);
    }

    /// <summary>
    /// Every sense <paramref name="c"/> has now: data, race, items, templates and spells together. A new record on each
    /// call, so a loop over targets asks once. The See Invisibility, True Seeing and Darkvision effects count; a scroll or wand of See
    /// Invisibility gives none today (ITM-487). True seeing sees the invisible within 120 ft. (PHB p.296).
    /// It says nothing about conditions: a blinded creature still has its eyes.
    /// </summary>
    public static CreatureSenses Of(CharacterController c)
    {
        CreatureSenses senses = Of(c != null ? c.Stats : null);
        if (c != null && c.HasActiveSeeInvisibilityEffect)
            senses.SeeInvisibleFeet = int.MaxValue; // PHB p.275: to the limit of its vision
        if (OtherSenses.HasTrueSeeing(c)) // PHB p.296, as the erinyes has it always (MM p.54)
        {
            senses.TrueSeeing = true;
            senses.SeeInvisibleFeet = Mathf.Max(senses.SeeInvisibleFeet, OtherSenses.TrueSeeingFeet);
        }
        if (!senses.Sightless && c != null && c.StatusEffectManager != null && c.StatusEffectManager.HasEffect(DND35e.Identifiers.SpellNames.DARKVISION))
            senses.DarkvisionFeet = UnityEngine.Mathf.Max(senses.DarkvisionFeet, 60); // PHB p.216 (batch 17 step 5b)
        return senses;
    }

    /// <summary>
    /// A creature without sight has no darkvision or low-light vision, whatever its type gives (MM p.140, p.313).
    /// </summary>
    private static CreatureSenses WithoutLostSight(CreatureSenses senses)
    {
        if (senses.Sightless)
        {
            senses.DarkvisionFeet = 0;
            senses.LowLightBright = 1;
            senses.LowLightShadowy = 1;
        }
        return senses;
    }
}
