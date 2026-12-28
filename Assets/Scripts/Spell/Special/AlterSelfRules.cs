using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// What a creature was before Alter Self changed its form, kept on <see cref="CharacterStats.ActiveAlterSelf"/> so that
/// <see cref="AlterSelfRules.End"/> restores it exactly (SPL-135).
/// </summary>
public sealed class AlterSelfState
{
    public string FormId;
    public string FormName;
    public int FormHitDice;

    public int NaturalArmorBonus;
    public List<NaturalAttackDefinition> NaturalAttacks;
    public SizeCategory BaseSize;
    public int BaseSpeed;
    public int FlySpeedFeet;
    public FlyManeuverability FlyManeuverability;
    public bool IsTallCreature;
    public bool IsQuadruped;
    public bool IsExceptionallyStable;
    /// <summary>The form's racial bonus feats the caster did not have, gained for the form (PHB p.197) and removed after.</summary>
    public List<string> GainedFeats = new List<string>();
}

/// <summary>
/// The one Alter Self rule for PCs and NPCs (PHB p.197; batch 15 step 19, SPL-135, R16, DC7). The form is the caster's
/// choice on the cast's <see cref="CastChoices.AlterSelfFormId"/>: the PC picks it from the list the UI shows
/// (GameManager.ShowAlterSelfFormSelection), the AI decider takes <see cref="ChooseFormForAI"/>; the handler
/// (GameManager.ApplyAlterSelfEffect) applies it through <see cref="Apply"/> and the spell's end (expiry, dispel, the
/// post-combat rest) reverts it through <see cref="End"/> (StatusEffectManager).
///
/// RAW applied: the form is a creature of the caster's own type, within one size category of its normal size, of at most
/// the caster level in Hit Dice and never more than 5, and not one with a template. The caster keeps its ability scores,
/// class levels, hit points, base attack bonus and base saves, and takes the form's physical qualities: its size, its
/// mundane land speed (at most 60 ft.), its natural armor bonus, its natural weapons and its racial bonus feats, and its
/// body shape (number of legs, tall or long). It gains none of the form's extraordinary or supernatural special attacks or
/// qualities (its natural weapons come without their on-hit poison, paralysis, drain, disease or the like:
/// <see cref="NaturalWeaponsOf"/>). Not modelled (SPL-354): the form's fly, swim, climb and burrow speeds (no creature has
/// them in this build), racial skill bonuses, the loss of the caster's own racial extraordinary qualities and special
/// attacks, the +10 Disguise bonus, gear the form cannot wear, a held weapon keeping its size (PHB p.113), and the
/// components a form without speech or hands cannot provide.
///
/// Delegated RAW readings 2026-11-30 (RULES_COVERAGE 4.1): the forms are the Monster Manual entries of the game's
/// bestiary (NPCDatabase entries tagged MM35), one kind each: an entry whose class levels are real class levels other
/// than the warrior levels the MM gives its 1-HD humanoids (a sample paladin, monk or adept) is a member of its kind with
/// a class, not a kind, and is left out; an entry's Hit Dice are its total Hit Dice; the type is compared without its
/// subtypes ("Humanoid (Reptilian)" is a humanoid); every offered form, being of the caster's type, wears and holds the
/// caster's gear, so nothing melds; Alter Self and a wild shape do not combine (the second change is refused while the
/// first lasts).
/// </summary>
public static class AlterSelfRules
{
    /// <summary>The largest Hit Dice of a form at any caster level (PHB p.197: 5 HD at 5th level).</summary>
    public const int MaxFormHitDiceCap = 5;

    /// <summary>The fastest land speed a form gives, in squares (PHB p.197: 60 ft. for nonflying movement).</summary>
    public const int MaxLandSpeedSquares = 12;

    /// <summary>Refusal reason: the chosen form is not one this caster may take.</summary>
    public const string ReasonIllegalForm = "alter-self-form";

    /// <summary>Refusal reason: the form's size does not fit where the caster stands.</summary>
    public const string ReasonNoRoom = "alter-self-no-room";

    /// <summary>The highest Hit Dice of a form at <paramref name="casterLevel"/>: the caster level, at most 5 (PHB p.197).</summary>
    public static int MaxFormHitDice(int casterLevel) => Mathf.Clamp(casterLevel, 0, MaxFormHitDiceCap);

    /// <summary>The type without subtypes, case or spaces ("Monstrous Humanoid (Earth)" is "monstroushumanoid").</summary>
    public static string BaseType(string creatureType)
    {
        if (string.IsNullOrWhiteSpace(creatureType))
            return string.Empty;
        string t = creatureType;
        int paren = t.IndexOf('(');
        if (paren >= 0)
            t = t.Substring(0, paren);
        return t.Replace(" ", string.Empty).Trim().ToLowerInvariant();
    }

    /// <summary>
    /// True for a natural weapon (PHB p.197: claws, bite and so on): an attack named as one of the MM p.312 natural weapon
    /// types (NaturalAttackDefinition.GetDefaultPhysicalDamageTypes: bite, claw, gore, slam, sting, tentacle and the like),
    /// not an unarmed strike. A manufactured weapon's stand-in (a natural attack named "Battleaxe") carries
    /// its damage type in its data but not a natural weapon's name, so it is left out.
    /// </summary>
    public static bool IsNaturalWeapon(NaturalAttackDefinition attack)
        => attack != null && attack.DamageDice > 0 && !attack.IsUnarmedStrike
           && NaturalAttackDefinition.GetDefaultPhysicalDamageTypes(attack.Name) != DamageBypassTag.None;

    /// <summary>
    /// <paramref name="form"/>'s natural weapons (<see cref="IsNaturalWeapon"/>), in its order, each the physical weapon
    /// only (<see cref="PhysicalWeaponOf"/>): PHB p.197 gives the caster the form's natural weapons but none of its
    /// extraordinary or supernatural special attacks, so a ghoul's paralysis, a wight's energy drain, a stirge's blood drain
    /// or a hell hound's fiery bite stay behind.
    /// </summary>
    public static List<NaturalAttackDefinition> NaturalWeaponsOf(NPCDefinition form)
    {
        var list = new List<NaturalAttackDefinition>();
        if (form == null || form.NaturalAttacks == null)
            return list;
        for (int i = 0; i < form.NaturalAttacks.Count; i++)
        {
            if (IsNaturalWeapon(form.NaturalAttacks[i]))
                list.Add(PhysicalWeaponOf(form.NaturalAttacks[i]));
        }
        return list;
    }

    /// <summary>
    /// A new natural attack with only <paramref name="attack"/>'s physical weapon: its name, dice, count, Strength share,
    /// reach, primary or secondary place, damage types and body part (UsesHand). No on-hit poison, paralysis, energy or ability drain, disease,
    /// petrification, bonus energy dice or blood drain (special attacks, not gained by Alter Self, PHB p.197).
    /// </summary>
    public static NaturalAttackDefinition PhysicalWeaponOf(NaturalAttackDefinition attack)
    {
        if (attack == null)
            return null;
        return new NaturalAttackDefinition
        {
            Name = attack.Name,
            DamageDice = attack.DamageDice,
            DamageCount = Mathf.Max(1, attack.DamageCount),
            Count = Mathf.Max(1, attack.Count),
            BonusDamageSource = attack.BonusDamageSource,
            Range = Mathf.Max(1, attack.Range),
            IsPrimary = attack.IsPrimary,
            PhysicalDamageTypes = attack.PhysicalDamageTypes,
            // The body part it is made with (a hand or not; combat basics step 6, CMB-077).
            UsesHand = attack.UsesHand
        };
    }

    /// <summary>The form's land speed in squares, at most <see cref="MaxLandSpeedSquares"/> (PHB p.197).</summary>
    public static int FormLandSpeedSquares(NPCDefinition form)
        => form == null ? 0 : Mathf.Min(Mathf.Max(0, form.BaseSpeed), MaxLandSpeedSquares);

    /// <summary>True while the creature is in a form Alter Self gave it.</summary>
    public static bool IsAltered(CharacterStats stats) => stats != null && stats.ActiveAlterSelf != null;

    /// <summary>
    /// A kind the bestiary holds (the delegated reading above): an MM entry, untemplated, not a summon alias, a single
    /// creature of flesh, whose class levels are its racial Hit Dice or the MM's warrior levels.
    /// </summary>
    public static bool IsKindEntry(NPCDefinition form)
    {
        if (form == null || form.CreatureTags == null || !HasTag(form, "MM35") || HasTag(form, "SummonAlias"))
            return false;
        if (!string.IsNullOrEmpty(form.SourceTemplateId)
            || (form.AppliedTemplateIds != null && form.AppliedTemplateIds.Count > 0)
            || (form.BakedTemplateIds != null && form.BakedTemplateIds.Count > 0))
            return false;
        if (form.IsSwarm || (form.SwarmTraits != null && form.SwarmTraits.IsSwarm) || form.IsIncorporeal)
            return false;
        return form.ResolveClassLevelsAreRacialHitDice() || string.IsNullOrWhiteSpace(form.CharacterClass)
               || string.Equals(form.CharacterClass, "Warrior", System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether a caster of <paramref name="caster"/>'s type and normal size may take <paramref name="form"/> at
    /// <paramref name="casterLevel"/> (PHB p.197): a kind of the bestiary (<see cref="IsKindEntry"/>) of the same type,
    /// within one size category of the caster's normal size, with Hit Dice no higher than <see cref="MaxFormHitDice"/>.
    /// </summary>
    public static bool IsLegalForm(CharacterStats caster, int casterLevel, NPCDefinition form, out string reason)
    {
        reason = string.Empty;
        if (caster == null || form == null)
        {
            reason = "No such form";
            return false;
        }
        if (!IsKindEntry(form))
        {
            reason = $"{form.Name} is not a creature kind of the bestiary (a template, a class sample or a swarm)";
            return false;
        }
        if (BaseType(form.CreatureType) != BaseType(caster.CreatureType))
        {
            reason = $"{form.Name} is not of the caster's type ({caster.CreatureType})";
            return false;
        }
        SizeCategory normal = NormalSize(caster);
        if (Mathf.Abs((int)form.SizeCategory - (int)normal) > 1)
        {
            reason = $"{form.Name} is {form.SizeCategory}, more than one size from {normal}";
            return false;
        }
        int hd = form.ResolveTotalHitDice();
        int max = MaxFormHitDice(casterLevel);
        if (hd > max)
        {
            reason = $"{form.Name} has {hd} HD (at most {max} at caster level {casterLevel})";
            return false;
        }
        return true;
    }

    /// <summary>
    /// The forms <paramref name="caster"/> may take at <paramref name="casterLevel"/> by type, size and Hit Dice
    /// (<see cref="IsLegalForm"/>), by Hit Dice then name. The deciders use the actor overload, which also applies what the
    /// cast core's Legality stage tests where the caster stands.
    /// </summary>
    public static List<NPCDefinition> GetAvailableForms(CharacterStats caster, int casterLevel)
    {
        var forms = new List<NPCDefinition>();
        if (caster == null)
            return forms;
        NPCDatabase.Init();
        foreach (NPCDefinition def in NPCDatabase.AllNPCs)
        {
            if (IsLegalForm(caster, casterLevel, def, out _))
                forms.Add(def);
        }
        forms.Sort((a, b) =>
        {
            int byHd = a.ResolveTotalHitDice().CompareTo(b.ResolveTotalHitDice());
            return byHd != 0 ? byHd : string.CompareOrdinal(a.Name, b.Name);
        });
        return forms;
    }

    /// <summary>
    /// The forms <paramref name="actor"/> may take now at <paramref name="casterLevel"/>: those of
    /// <see cref="GetAvailableForms(CharacterStats, int)"/> that <see cref="Refusal"/> passes (no wild shape in force, room
    /// for the form's size where it stands), so the PC's list and the AI's candidates are the set the cast core's Legality
    /// stage (CheckAlterSelfFormLegality) accepts.
    /// </summary>
    public static List<NPCDefinition> GetAvailableForms(CharacterController actor, int casterLevel)
    {
        var forms = new List<NPCDefinition>();
        if (actor == null || actor.Stats == null)
            return forms;
        List<NPCDefinition> legal = GetAvailableForms(actor.Stats, casterLevel);
        for (int i = 0; i < legal.Count; i++)
        {
            if (Refusal(actor, casterLevel, legal[i].Id, out _) == null)
                forms.Add(legal[i]);
        }
        return forms;
    }

    /// <summary>
    /// Why <paramref name="actor"/> cannot take <paramref name="formId"/> now, or null: an unknown or illegal form
    /// (<see cref="ReasonIllegalForm"/>), a wild shape in force (the delegated reading above), or no room for the form's
    /// size where it stands (<see cref="ReasonNoRoom"/>). A null or empty id is the caster's own form: always legal.
    /// </summary>
    public static string Refusal(CharacterController actor, int casterLevel, string formId, out string detail)
    {
        detail = null;
        if (string.IsNullOrEmpty(formId) || actor == null || actor.Stats == null)
            return null;
        NPCDefinition form = NPCDatabase.Get(formId);
        if (!IsLegalForm(actor.Stats, casterLevel, form, out string why))
        {
            detail = why;
            return ReasonIllegalForm;
        }
        if (WildShapeRules.IsWildShaped(actor.Stats))
        {
            detail = $"{actor.Stats.CharacterName} is in a wild shape";
            return ReasonIllegalForm;
        }
        if (!actor.CanTakeNaturalSize(form.SizeCategory))
        {
            detail = $"no room for a {form.SizeCategory} {form.Name} here";
            return ReasonNoRoom;
        }
        return null;
    }

    // ── The AI's pick (DC7) ─────────────────────────────────────────

    /// <summary>
    /// The expected damage of a full attack with <paramref name="form"/>'s natural weapons by <paramref name="caster"/>
    /// against <paramref name="foe"/> (an AI estimate in AttackValue's unit, no criticals or riders): each weapon, repeated
    /// by its count, at the caster's melee bonus with the form's size modifier in place of its own and the secondary
    /// attack penalty (MM p.312: -5, or -2 with Multiattack, the caster's own or a racial bonus feat of the form that
    /// <see cref="Apply"/> gives it), each hit the weapon's dice at the form's size plus its Strength share of the caster's
    /// own Strength (PHB p.197: the caster keeps its ability scores), after the foe's mitigation. 0 for a form with no
    /// natural weapon, or without a caster or foe.
    /// </summary>
    public static float FormAttackValue(CharacterController caster, NPCDefinition form, CharacterController foe)
    {
        if (caster == null || caster.Stats == null || form == null || foe == null || foe.Stats == null)
            return 0f;
        List<NaturalAttackDefinition> weapons = NaturalWeaponsOf(form);
        if (weapons.Count == 0)
            return 0f;
        CharacterStats st = caster.Stats;
        // The form's size replaces the caster's normal size; a size change on top (Enlarge Person) stays on top.
        int shift = (int)st.CurrentSizeCategory - (int)st.BaseSizeCategory;
        SizeCategory formCurrent = (SizeCategory)Mathf.Clamp((int)form.SizeCategory + shift, (int)SizeCategory.Fine, (int)SizeCategory.Colossal);
        int melee = st.GetMeleeAttackBonus() - st.SizeModifier + formCurrent.GetAttackAndAcModifier();
        int foeAC = DND35.AI.Valuation.TargetNumbers.ArmorClassOf(caster, foe);
        bool multiattack = st.HasFeat("Multiattack") || (form.BonusFeats != null && form.BonusFeats.Contains("Multiattack"));
        float total = 0f;
        for (int i = 0; i < weapons.Count; i++)
        {
            NaturalAttackDefinition a = weapons[i];
            int penalty = a.IsPrimary ? 0 : (multiattack ? -2 : -5);
            float hit = DND35.AI.Valuation.AttackValue.HitChance(melee + penalty, foeAC);
            int count = Mathf.Max(1, a.DamageCount), sides = Mathf.Max(1, a.DamageDice);
            if (shift != 0 && !WeaponDamageScaler.TryScaleDamageDice(count, sides, form.SizeCategory, formCurrent, out count, out sides))
            {
                count = Mathf.Max(1, a.DamageCount);
                sides = Mathf.Max(1, a.DamageDice);
            }
            int bonus = a.GetDamageBonus(st.STRMod) + a.BonusDamage;
            total += Mathf.Max(1, a.Count) * hit
                * DND35.AI.Valuation.TargetNumbers.HitAfterMitigation(caster, caster, foe, count, sides, bonus, null, isRangedAttack: false, a);
        }
        return total;
    }

    /// <summary>
    /// The AI's form (DC7, an AI choice): of <see cref="GetAvailableForms(CharacterController, int)"/> (the forms the cast
    /// core would accept), the one whose natural weapons have the
    /// highest <see cref="FormAttackValue"/> against <paramref name="foe"/> (the turn's target or, with none, the nearest
    /// foe); ties by the higher natural armor bonus, then fewer Hit Dice, then name. Null when no form is available.
    /// </summary>
    public static NPCDefinition ChooseFormForAI(CharacterController caster, int casterLevel, CharacterController foe, out float value)
    {
        value = 0f;
        if (caster == null || caster.Stats == null)
            return null;
        List<NPCDefinition> forms = GetAvailableForms(caster, casterLevel);
        NPCDefinition best = null;
        float bestValue = -1f;
        for (int i = 0; i < forms.Count; i++)
        {
            NPCDefinition f = forms[i];
            float v = FormAttackValue(caster, f, foe);
            if (best == null || v > bestValue + 0.0001f
                || (Mathf.Abs(v - bestValue) <= 0.0001f && f.NaturalArmorBonus > best.NaturalArmorBonus))
            {
                best = f;
                bestValue = v;
            }
        }
        value = Mathf.Max(0f, bestValue);
        return best;
    }

    // ── Applying and ending ─────────────────────────────────────────

    /// <summary>
    /// Gives <paramref name="actor"/> the physical qualities of <paramref name="form"/> (see the class summary); a form
    /// already in force ends first. Call only for a legal form (<see cref="Refusal"/> null). Returns the log line.
    /// </summary>
    public static string Apply(CharacterController actor, NPCDefinition form)
    {
        if (actor == null || actor.Stats == null || form == null)
            return null;
        End(actor);
        CharacterStats stats = actor.Stats;
        var state = new AlterSelfState
        {
            FormId = form.Id,
            FormName = form.Name,
            FormHitDice = form.ResolveTotalHitDice(),
            NaturalArmorBonus = stats.NaturalArmorBonus,
            NaturalAttacks = CloneAttacks(stats.NaturalAttacks),
            BaseSize = stats.BaseSizeCategory,
            BaseSpeed = stats.BaseSpeed,
            FlySpeedFeet = stats.FlySpeedFeet,
            FlyManeuverability = stats.FlyManeuverability,
            IsTallCreature = stats.IsTallCreature,
            IsQuadruped = stats.IsQuadruped,
            IsExceptionallyStable = stats.IsExceptionallyStable
        };

        stats.NaturalArmorBonus = form.NaturalArmorBonus;
        stats.SetNaturalAttacks(NaturalWeaponsOf(form));
        stats.BaseSpeed = FormLandSpeedSquares(form);
        // Flight with wings, at most 120 ft. (PHB p.197; batch 16 step 2): the form's fly speed and maneuverability.
        stats.FlySpeedFeet = AerialMovementRules.FormFlySpeedFeet(form);
        stats.FlyManeuverability = stats.FlySpeedFeet > 0 ? form.FlyManeuverability : FlyManeuverability.None;
        stats.IsTallCreature = form.IsTallCreature;
        stats.IsQuadruped = form.IsQuadruped;
        stats.IsExceptionallyStable = form.IsExceptionallyStable;
        if (form.BonusFeats != null)
        {
            for (int i = 0; i < form.BonusFeats.Count; i++)
            {
                string feat = form.BonusFeats[i];
                if (string.IsNullOrWhiteSpace(feat) || stats.Feats.Contains(feat))
                    continue;
                stats.Feats.Add(feat);
                state.GainedFeats.Add(feat);
            }
        }
        stats.ActiveAlterSelf = state;
        actor.SetNaturalSize(form.SizeCategory);
        actor.GetInventoryData()?.RecalculateStats();
        actor.SetDisplayedRace(form.Name);
        return Describe(actor, state);
    }

    /// <summary>
    /// Ends the form and restores the caster's own physical qualities (the spell expired, was dispelled or dismissed, or
    /// the rest cleared it). False when no form was in force.
    /// </summary>
    public static bool End(CharacterController actor)
    {
        if (actor == null || actor.Stats == null || !IsAltered(actor.Stats))
            return false;
        CharacterStats stats = actor.Stats;
        AlterSelfState state = stats.ActiveAlterSelf;
        stats.ActiveAlterSelf = null;
        stats.NaturalArmorBonus = state.NaturalArmorBonus;
        stats.SetNaturalAttacks(state.NaturalAttacks);
        stats.BaseSpeed = state.BaseSpeed;
        stats.FlySpeedFeet = state.FlySpeedFeet;
        stats.FlyManeuverability = state.FlyManeuverability;
        stats.IsTallCreature = state.IsTallCreature;
        stats.IsQuadruped = state.IsQuadruped;
        stats.IsExceptionallyStable = state.IsExceptionallyStable;
        if (state.GainedFeats != null)
        {
            for (int i = 0; i < state.GainedFeats.Count; i++)
                stats.Feats.Remove(state.GainedFeats[i]);
        }
        actor.SetNaturalSize(state.BaseSize);
        actor.GetInventoryData()?.RecalculateStats();
        if (actor.ActiveDisguiseSelfEffect != null)
            actor.SetDisplayedRace(actor.ActiveDisguiseSelfEffect.DisguisedRace);
        else
            actor.ResetDisplayedRaceToActual();
        return true;
    }

    // ── Helpers ─────────────────────────────────────────────────────

    /// <summary>The creature's normal size: its natural size before an Alter Self form (PHB p.197). Its gear was made for that size (Inventory.GetTotalCarriedWeightLbs).</summary>
    public static SizeCategory NormalSize(CharacterStats caster)
        => caster.ActiveAlterSelf != null ? caster.ActiveAlterSelf.BaseSize : caster.BaseSizeCategory;

    private static bool HasTag(NPCDefinition form, string tag)
    {
        for (int i = 0; i < form.CreatureTags.Count; i++)
        {
            if (string.Equals(form.CreatureTags[i], tag, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static List<NaturalAttackDefinition> CloneAttacks(List<NaturalAttackDefinition> attacks)
    {
        var list = new List<NaturalAttackDefinition>();
        if (attacks == null)
            return list;
        for (int i = 0; i < attacks.Count; i++)
        {
            if (attacks[i] != null)
                list.Add(attacks[i].Clone());
        }
        return list;
    }

    private static string Describe(CharacterController actor, AlterSelfState state)
    {
        CharacterStats stats = actor.Stats;
        var sb = new StringBuilder();
        sb.Append($"{stats.CharacterName} takes the form of a {state.FormName}: {stats.CurrentSizeCategory},{PartyLog.Ac(actor, $" natural armor +{stats.NaturalArmorBonus}, AC {stats.ArmorClass},")} speed {stats.BaseSpeed * 5} ft");
        if (stats.FlySpeedFeet > 0)
            sb.Append(", " + AerialMovementRules.Describe(stats.FlySpeedFeet, stats.FlyManeuverability));
        if (stats.NaturalAttacks != null && stats.NaturalAttacks.Count > 0)
        {
            var names = new List<string>();
            foreach (NaturalAttackDefinition a in stats.NaturalAttacks)
                names.Add((a.Count > 1 ? a.Count + " " : string.Empty) + a.Name + " " + a.DamageCount + "d" + a.DamageDice);
            sb.Append("; natural attacks: " + string.Join(", ", names));
        }
        sb.Append(" (keeps its own ability scores)");
        return sb.ToString();
    }
}
