using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;

/// <summary>One row of the picker on the screen between fights: it leads on to more rows, or it is the action itself.</summary>
public sealed class CampPick
{
    public string Label;
    /// <summary>What the picker's title calls it while its rows are shown, where the label would grow old (hit points); null: the label.</summary>
    public string Title;
    /// <summary>What to know before choosing it, shown on the row; null: nothing.</summary>
    public string Note;
    /// <summary>Why it cannot be chosen, shown on the row; null: it can.</summary>
    public string Refusal;
    /// <summary>The rows it leads to; null for an action.</summary>
    public Func<List<CampPick>> Next;
    /// <summary>Takes the action; null when it was only written down for later.</summary>
    public Func<OutOfFightAction> Do;
}

/// <summary>
/// What the party can do between two fights, as rows to choose from: who, what, on whom (gameplay loop step 32). A choice the spell
/// needs is made on the way: an energy type with the spell, a weapon, a form or a shield's kind in the place of the target. It holds no
/// rule: whether a row can be chosen says GameManager.RefusalOutOfFight, what the screen offers at all SpellCampRules.
/// </summary>
public static class CampPicker
{
    /// <summary>Somebody has a spell or a spell-like ability ready: what the screen's entry asks.</summary>
    public static bool CanCast(GameManager gm)
        => gm.MembersOnField().Exists(c => (c.Spellcasting != null && c.Spellcasting.GetCastablePreparedSpells().Count > 0) || SpellLikeAbilityRules.HasUsable(c));

    public static List<CampPick> Cast(GameManager gm) => Who(gm, c => c.Spellcasting == null ? "casts no spells." : "has no spell left.", SpellsOf);

    public static bool HasItems(GameManager gm) => gm.MembersOnField().Exists(c => ItemsOf(c).Any());

    public static List<CampPick> UseItem(GameManager gm) => Who(gm, _ => "has nothing to use.", UsesOf);

    public static bool CanTend(GameManager gm) => gm.MembersOnField().Exists(c => AftermathRound.NeedsHelp(c) || (LayOnHandsRules.RemainingPool(c.Stats) > 0 && gm.MembersOnField().Exists(CanBeHealedByTouch)));

    public static List<CampPick> Tend(GameManager gm) => Who(gm, _ => "can help nobody.", CareOf);

    /// <summary>A morning's work, for a patient must have rested for eight hours (DMG p.293): who can, whom, and whether he takes 10 or rolls (PHB p.65).</summary>
    public static List<CampPick> Treat(GameManager gm) => Who(gm, _ => "cannot make a Heal check.", (_, healer) => !healer.Stats.CanAttemptSkill("Heal") ? new List<CampPick>()
        : Ill(gm).SelectMany(c => new[] { false, true }.Select(roll => new CampPick
        {
            Label = $"{c.Stats.CharacterName}: {string.Join(", ", HealSkillRules.Treatable(c).Select(d => d.DiseaseData.Name))}, {(roll ? "rolling the die" : "taking 10")}",
            Refusal = gm.RefusalBetweenFights(HealSkillRules.DiseaseRounds),
            Do = () => gm.RunTask(HealSkillRules.DiseaseTask(healer, c, roll), TimeReason.Care)
        })).ToList());

    private static List<CharacterController> Ill(GameManager gm) => Living(gm).Where(c => HealSkillRules.Treatable(c).Any()).ToList();

    public static bool IsAnybodyIll(GameManager gm) => Ill(gm).Count > 0;

    public static bool HasGearOfTheDead(GameManager gm) => gm.Campaign.Dead().Any(m => gm.GearOf(m).Count > 0);

    /// <summary>A row for each dead member who still has something: all he has on him goes into the stash, and it takes no time.</summary>
    public static List<CampPick> GearOfTheDead(GameManager gm)
        => gm.Campaign.Dead().Where(m => gm.GearOf(m).Count > 0).Select(m => new CampPick
        {
            Label = $"All that {m.Name} has",
            Note = string.Join(", ", gm.GearOf(m).Select(i => i.Name)),
            Do = () =>
            {
                gm.TakeGearOf(m);
                return new OutOfFightAction();
            }
        }).ToList();

    // ── Armor ───────────────────────────────────────────────────────────

    /// <summary>Somebody wears armor or has one with him.</summary>
    public static bool HasArmor(GameManager gm) => gm.MembersOnField().Exists(c => ArmorOf(c).Any());

    private static IEnumerable<ItemData> ArmorOf(CharacterController c)
    {
        Inventory inv = EquipmentActionRules.InventoryOf(c);
        return inv == null ? Enumerable.Empty<ItemData>() : inv.GeneralSlots.Append(inv.ArmorRobeSlot).Where(i => DonArmorRules.Group(i) != ArmorDonGroup.None);
    }

    /// <summary>
    /// Several members can change their armor at once: each row writes one change into <paramref name="plan"/>, and the first row begins
    /// them together. Whoever changes nothing helps, where help is of use (DonArmorRules.AssignHelpers).
    /// </summary>
    public static List<CampPick> ChangeArmor(GameManager gm, Dictionary<CharacterController, ArmorChange> plan)
    {
        List<CampPick> rows = Who(gm, _ => "has no armor.", (_, c) => ArmorRows(gm, c, plan));
        List<(CharacterController Actor, ArmorChange Change)> changes = plan.Select(e => (e.Key, e.Value)).ToList();
        DonArmorRules.AssignHelpers(changes, gm.FreeHelpers());
        // Who was chosen later may have been the other's only help, so the plan is asked as a whole.
        string WhyNot(CharacterController c, ArmorChange change) => gm.WhyCannotChoose(c) ?? DonArmorRules.Refusal(c, change);
        foreach ((CampPick row, CharacterController c) in rows.Zip(gm.MembersOnField(), (row, c) => (row, c)))
            row.Note = plan.TryGetValue(c, out ArmorChange planned) ? "Will " + Words(c, planned) + (WhyNot(c, planned) is string why ? $", but {why}" : "")
                : WornArmorOf(c) is ItemData worn ? "Wears " + NameOf(worn) : row.Note;
        if (plan.Count == 0)
            return rows;

        int longest = changes.Max(c => DonArmorRules.ChangeRounds(EquipmentActionRules.InventoryOf(c.Actor).ArmorRobeSlot, c.Change));
        rows.Insert(0, new CampPick
        {
            Label = $"Begin: {string.Join(", ", changes.Select(c => c.Actor.Stats.CharacterName))} ({PartyCards.Time(longest)})",
            Note = string.Join("; ", changes.Where(c => c.Change.Helper != null).Select(c => $"{c.Change.Helper.Stats.CharacterName} helps {c.Actor.Stats.CharacterName}")),
            Refusal = changes.Where(c => WhyNot(c.Actor, c.Change) != null).Select(c => $"{c.Actor.Stats.CharacterName}: {WhyNot(c.Actor, c.Change)}.").FirstOrDefault()
                ?? gm.RefusalBetweenFights(longest),
            Do = () =>
            {
                plan.Clear();
                List<OutOfFightAction> done = gm.ChangeArmorTogether(changes);
                string refused = string.Join(" ", done.Where(a => a.Refusal != null).Select(a => a.Refusal));
                return new OutOfFightAction { RoundsTaken = done.Max(a => a.RoundsTaken), Refusal = refused.Length > 0 ? refused : null };
            }
        });
        return rows;
    }

    private static ItemData WornArmorOf(CharacterController c) => EquipmentActionRules.InventoryOf(c)?.ArmorRobeSlot is ItemData item && item.IsArmor ? item : null;

    private static string NameOf(ItemData armor) => armor.Name + (armor.DonnedHastily ? ", put on in haste" : "");

    private static string Words(CharacterController c, ArmorChange change)
        => change.Item == null ? "take " + WornArmorOf(c)?.Name + " off" : $"put {change.Item.Name} on" + (change.Hasty ? " in haste" : "");

    private static List<CampPick> ArmorRows(GameManager gm, CharacterController c, Dictionary<CharacterController, ArmorChange> plan)
    {
        ItemData worn = WornArmorOf(c);
        CampPick Row(ItemData item, bool hasty)
        {
            var change = new ArmorChange { Item = item, Hasty = hasty };
            int alone = DonArmorRules.ChangeRounds(EquipmentActionRules.InventoryOf(c).ArmorRobeSlot, change);
            change.Helper = gm.FreeHelpers().FirstOrDefault(h => h != c && !plan.ContainsKey(h));
            int helped = DonArmorRules.ChangeRounds(EquipmentActionRules.InventoryOf(c).ArmorRobeSlot, change);
            string refusal = gm.RefusalOutOfFight(GameManager.ArmorContext(c, change));
            string words = Words(c, change);
            bool neverAlone = item != null && !hasty && DonArmorRules.NeedsHelper(item);
            return new CampPick
            {
                Label = char.ToUpperInvariant(words[0]) + words.Substring(1) + $" ({(neverAlone ? PartyCards.Time(helped) + " with help" : PartyCards.Time(alone) + (helped < alone ? $", {PartyCards.Time(helped)} with help" : ""))})",
                Note = hasty ? "Its armor bonus and check penalty are 1 worse until it is put on again in the ordinary time." : null,
                Refusal = refusal,
                Do = () =>
                {
                    plan[c] = change;
                    return null;
                }
            };
        }
        var rows = new List<CampPick>();
        if (plan.ContainsKey(c))
            rows.Add(new CampPick { Label = "Leave it as it is", Do = () => { plan.Remove(c); return null; } });
        foreach (ItemData item in ArmorOf(c).Where(i => i != worn || i.DonnedHastily))
        {
            rows.Add(Row(item, false));
            if (item != worn)
                rows.Add(Row(item, true));
        }
        if (worn != null)
            rows.Add(Row(null, false));
        return rows;
    }

    // ── Who ─────────────────────────────────────────────────────────────

    private static List<CampPick> Who(GameManager gm, Func<CharacterController, string> nothing, Func<GameManager, CharacterController, List<CampPick>> what)
        => gm.MembersOnField().Select(c => new CampPick
        {
            Label = Describe(c),
            Title = c.Stats.CharacterName,
            Note = c.StrenuousActWouldLeaveDying() ? "Disabled: an act costs him a hit point and leaves him dying, unless it heals him." : null, // PHB p.145
            Refusal = gm.WhyCannotChoose(c) ?? (what(gm, c).Count == 0 ? c.Stats.CharacterName + " " + nothing(c) : null),
            Next = () => what(gm, c)
        }).ToList();

    private static string Describe(CharacterController c) => $"{c.Stats.CharacterName} ({c.Stats.CurrentHP} of {c.Stats.TotalMaxHP} hp)";

    /// <summary>The living on the field: nobody here helps the dead.</summary>
    private static List<CharacterController> Living(GameManager gm) => gm.MembersOnField().Where(c => !c.IsDead && !c.Stats.IsDead).ToList();

    // ── Spells ──────────────────────────────────────────────────────────

    /// <summary>
    /// The spells <paramref name="caster"/> can cast now, those offered first: prepared and spontaneous ones, a prepared metamagic spell
    /// with its metamagic, a cleric's conversions with the spell that each gives up (PHB p.32), and spell-like abilities.
    /// </summary>
    private static List<CampPick> SpellsOf(GameManager gm, CharacterController caster)
    {
        var rows = new List<CampPick>();
        SpellcastingComponent casting = caster.Spellcasting;
        if (casting != null)
        {
            foreach (SpellData spell in casting.GetCastablePreparedSpells().OrderBy(casting.GetCastingSpellLevel).ThenBy(s => s.Name, StringComparer.Ordinal))
            {
                int ready = casting.CountAvailablePreparedSpell(spell);
                MetamagicData metamagic = SpellCastRequest.AiMetamagicFor(spell);
                string name = spell.Name + (metamagic != null && metamagic.HasAnyMetamagic ? $" [{metamagic.GetDisplayName()}]" : "");
                string about = PartyCards.Ordinal(casting.GetCastingSpellLevel(spell)) + " level" + (ready > 1 ? $", {ready} ready" : "");
                rows.AddRange(CastRows(gm, caster, spell, name, about, () => spell));
            }
            foreach (string cls in new[] { "Cleric", "Druid" })
                for (int level = 0; level <= 9; level++)
                {
                    SpellData instead = casting.CanSpontaneousCast(level, null, cls) ? casting.GetSpontaneousSpell(level, cls) : null;
                    if (!SpellCampRules.IsUseful(instead))
                        continue;
                    foreach (string given in casting.GetConvertiblePreparedSpellIds(level, cls).Distinct().Where(id => id != instead.SpellId))
                    {
                        int from = level;
                        SpellData Converted()
                        {
                            SpellData spell = instead.Clone();
                            spell.AiConversionLevel = from;
                            spell.AiConversionSacrificeId = given;
                            return spell;
                        }
                        rows.AddRange(CastRows(gm, caster, instead, instead.Name, $"gives up {SpellDatabase.GetSpell(given)?.Name ?? given}", Converted));
                    }
                }
        }
        foreach (SpellLikeAbility ability in SpellLikeAbilityRules.Listed(caster))
        {
            SpellData spell = SpellDatabase.GetSpell(ability.SpellId);
            if (spell != null && SpellLikeAbilityRules.Refusal(caster, ability.SpellId) == null)
                rows.Add(Spell(gm, $"{spell.Name} (spell-like, {SpellLikeAbilityRules.DescribeUses(caster, ability)})", caster, spell, new CastChoices(), target =>
                {
                    SpellCastRequest request = SpellCastRequest.ForUiSpellLike(caster, ability.SpellId);
                    request.Aim.Target = target;
                    return Casting(caster, target, request);
                }));
        }
        return OfferedFirst(rows);
    }

    private static IEnumerable<CampPick> CastRows(GameManager gm, CharacterController caster, SpellData spell, string name, string about, Func<SpellData> cast)
        => Variants(spell).Select(v => Spell(gm, $"{name}{v.Suffix} ({about})", caster, spell, v.Choices, target =>
        {
            SpellData it = cast();
            return Casting(caster, target, SpellCastRequest.ForCamp(caster, target, it, SpellCastRequest.AiMetamagicFor(it), SpellCastRequest.AiSourceFor(caster, it), null));
        }));

    private static ActionContext Casting(CharacterController caster, CharacterController target, SpellCastRequest request)
    {
        ActionContext ctx = ActionContext.For(ActionIds.CastSpell, caster, ActorSource.AI, target);
        ctx.CoreRequest = request;
        return ctx;
    }

    /// <summary>A spell against one energy is one row for each.</summary>
    private static IEnumerable<(string Suffix, CastChoices Choices)> Variants(SpellData spell)
        => spell.SpellId == SpellNames.RESIST_ENERGY || spell.SpellId == SpellNames.PROTECTION_FROM_ENERGY
            ? Enum.GetValues(typeof(ResistEnergyType)).Cast<ResistEnergyType>().Select(e => (": " + e.ToString().ToLowerInvariant(), new CastChoices { Energy = e }))
            : new[] { ("", new CastChoices()) };

    // ── Items ───────────────────────────────────────────────────────────

    private static IEnumerable<(ItemData Item, int Index)> ItemsOf(CharacterController c)
    {
        Inventory pack = c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
        return pack == null ? Enumerable.Empty<(ItemData, int)>()
            : pack.GeneralSlots.Select((item, i) => (item, i)).Where(e => e.item != null && e.item.IsConsumable && e.item.ConsumableEffect != ConsumableEffectType.None);
    }

    /// <summary>What tells two items of one name apart: a scroll's kind and save DC (DMG p.238), and the caster level.</summary>
    private static string Mark(ItemData item)
        => (item.IsScroll ? (item.ScrollType ?? "").ToLowerInvariant() + ", " : "") + "caster level " + item.ConsumableMinimumCasterLevel + (item.IsScroll ? ", DC " + item.ScrollSavedDC : "");

    /// <summary>What <paramref name="user"/> has in his own pack; of several alike one row. Two of one name that are not alike say how they differ.</summary>
    private static List<CampPick> UsesOf(GameManager gm, CharacterController user)
    {
        var rows = new List<CampPick>();
        List<(ItemData Item, int Index)> pack = ItemsOf(user).ToList();
        foreach (IGrouping<string, (ItemData Item, int Index)> alike in pack.GroupBy(e => e.Item.IsWand ? "#" + e.Index : e.Item.Name + "|" + Mark(e.Item)))
        {
            (ItemData item, int index) = alike.First();
            int pieces = alike.Sum(e => Math.Max(1, e.Item.StackCount));
            string label = item.Name + (pack.Exists(e => e.Item.Name == item.Name && Mark(e.Item) != Mark(item)) ? $" ({Mark(item)})" : "")
                + (item.IsWand ? $" ({item.CurrentCharges} charges)" : pieces > 1 ? $" x{pieces}" : "");
            ActionContext Use(CharacterController target)
            {
                ActionContext ctx = ActionContext.For(ActionIds.UseItem, user, ActorSource.AI, target);
                ctx.Item = item;
                ctx.InventoryIndex = index;
                return ctx;
            }
            SpellData spell = GameManager.SpellOfItem(item);
            string lost = GameManager.WhyChoiceIsLost(item);
            if (lost != null)
                rows.Add(new CampPick { Label = label, Refusal = lost });
            else if (spell != null)
                rows.AddRange(Variants(spell).Select(v => Spell(gm, label + v.Suffix, user, spell, v.Choices, Use)));
            else if (ItemUseRules.KindOf(item) == ItemUseKind.Potion)
                rows.Add(new CampPick
                {
                    Label = label,
                    Refusal = gm.RefusalBetweenFights(1),
                    Next = () => Living(gm).Where(c => c == user || c.IsUnconscious) // nobody pours it into a friend who is awake (DMG p.229)
                        .Select(c => Deed(gm, (c == user ? "" : "Give it to ") + Describe(c), () => Use(c))).ToList()
                });
            else
                rows.Add(Deed(gm, label, () => Use(user)));
        }
        return OfferedFirst(rows);
    }

    // ── A spell and its aim ─────────────────────────────────────────────

    private static CampPick Spell(GameManager gm, string label, CharacterController caster, SpellData spell, CastChoices made, Func<CharacterController, ActionContext> act)
    {
        string refusal = SpellCampRules.WhyNotOffered(spell) ?? gm.RefusalBetweenFights(Math.Max(1, spell.CastingTimeRounds));
        if (spell.CastingTimeRounds > 1)
            label += $", takes {PartyCards.Time(spell.CastingTimeRounds)}";
        if (refusal != null)
            return new CampPick { Label = label, Refusal = refusal };
        bool noTarget = AoESystem.RoutesToArea(spell) || spell.TargetType == SpellTargetType.Self;
        if (noTarget && SpellCampRules.MissingChoice(spell, made) == null)
            return Deed(gm, label, () => act(caster), made);
        return new CampPick { Label = label, Next = () => Aims(gm, caster, spell, made).Select(a => Deed(gm, a.Label, () => act(a.Target), a.Choices)).ToList() };
    }

    /// <summary>On whom, or with which choice: the living members, a weapon of theirs, or for a spell on the caster alone what it needs to know.</summary>
    private static IEnumerable<(string Label, CharacterController Target, CastChoices Choices)> Aims(GameManager gm, CharacterController caster, SpellData spell, CastChoices made)
    {
        CastChoices With(Action<CastChoices> choose)
        {
            CastChoices choices = made.Clone();
            choose(choices);
            return choices;
        }
        List<CharacterController> party = Living(gm);
        switch (spell.SpellId)
        {
            case SpellNames.FIRE_SHIELD:
                return new[] { ("Warm shield, against cold", caster, With(c => c.FireShieldWarm = true)), ("Chill shield, against fire", caster, With(c => c.FireShieldWarm = false)) };
            case SpellNames.DISGUISE_SELF:
                return RaceDatabase.GetRaceNamesBySizeCategory(caster.Stats.CurrentSizeCategory).Select(race => (race, caster, With(c => c.DisguiseRace = race)));
            case SpellNames.ALTER_SELF:
                return AlterSelfRules.GetAvailableForms(caster, CasterLevelRules.ForCaster(caster, spell)).Select(form => (form.Name, caster, With(c => c.AlterSelfFormId = form.Id)));
            case SpellNames.MAGIC_WEAPON:
            case SpellNames.GREATER_MAGIC_WEAPON:
                return party.SelectMany(who => GameManager.WeaponsToEnchant(who).Select(w => ($"{who.Stats.CharacterName}: {w.Label}", who,
                    With(c => { if (spell.SpellId == SpellNames.MAGIC_WEAPON) c.MagicWeaponItem = w.Item; else c.GreaterMagicWeaponItem = w.Item; }))));
            case SpellNames.KEEN_EDGE:
                IEnumerable<(string, CharacterController, CastChoices)> blades = party.SelectMany(who => GameManager.WeaponsToEnchant(who).Where(w => GameManager.IsKeenEdgeWeapon(w.Item))
                    .Select(w => ($"{who.Stats.CharacterName}: {w.Label}", who, With(c => c.KeenEdgeItem = w.Item))));
                return GameManager.CarriesAmmunition(caster) ? blades.Append(($"{caster.Stats.CharacterName}: ammunition", caster, With(c => c.KeenEdgeIsAmmo = true))) : blades;
            default:
                return party.Select(who => (Describe(who), who, made));
        }
    }

    // ── Tending ─────────────────────────────────────────────────────────

    private static List<CampPick> CareOf(GameManager gm, CharacterController helper)
    {
        var rows = new List<CampPick>();
        List<CharacterController> inNeed = Living(gm).Where(c => AftermathRound.NeedsHelp(c) && (c != helper || BleedingRules.IsBleeding(c))).ToList();
        if (inNeed.Count > 0)
            rows.Add(new CampPick
            {
                Label = $"First aid (Heal {inNeed.Max(c => HealSkillRules.BonusAgainst(helper, HealSkillRules.FirstAidDcFor(c))):+0;-0;+0})",
                Next = () => inNeed.Select(c => Deed(gm, $"{Describe(c)}, against {HealSkillRules.FirstAidDcFor(c)}",
                    () => AftermathPolicy.FirstAid(helper, c))).ToList()
            });
        int pool = LayOnHandsRules.RemainingPool(helper.Stats);
        List<CharacterController> hurt = Living(gm).Where(CanBeHealedByTouch).ToList();
        if (pool > 0 && hurt.Count > 0)
            rows.Add(new CampPick
            {
                Label = $"Lay on hands ({pool} hp left)",
                Next = () => hurt.Select(c => Deed(gm, Describe(c), () => ActionContext.For(ActionIds.LayOnHands, helper, ActorSource.AI, c))).ToList()
            });
        return rows;
    }

    private static bool CanBeHealedByTouch(CharacterController c) => !c.IsDead && !c.Stats.IsDead && LayOnHandsRules.HealingNeeded(c.Stats) > 0;

    // ── Rows ────────────────────────────────────────────────────────────

    /// <param name="make">A new context for each question and for the action (GameManager.RunOutOfFight).</param>
    private static CampPick Deed(GameManager gm, string label, Func<ActionContext> make, CastChoices choices = null)
        => new CampPick { Label = label, Refusal = gm.RefusalOutOfFight(make(), choices), Do = () => gm.RunOutOfFight(make(), choices) };

    private static List<CampPick> OfferedFirst(List<CampPick> rows) => rows.OrderBy(r => r.Refusal == null ? 0 : 1).ToList();
}
