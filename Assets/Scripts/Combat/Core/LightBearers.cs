// ============================================================================
// LightBearers.cs: which creatures and squares have a light source, and where a lantern points
//
// Batch 17 step 5b (docs/designs/fair_sight_batch17.md; reading R3; CMB-342, CRE-481). The radii are LightEmission's, the
// light itself is LightField's. The same for PCs and NPCs.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps the sources of <see cref="LightField"/> true to the game: what a creature holds, the light spells on it and its own
/// glow (<see cref="Sync"/>), and what lies on the ground (<see cref="Dropped"/>). Each such source has an
/// <see cref="LightSource.Origin"/>; a source without one, placed by hand, is never touched.
/// <list type="bullet">
/// <item>A light in a hand shines; one in the pack does not. No action lights a torch (ITM-504), so one in hand burns.</item>
/// <item>A light spell sits on something its target wears, so it goes along with the creature (delegated RAW reading
/// 2026-12-24, docs/systems/RULES_COVERAGE.md 4.1; choosing another object: SPL-361). Dancing Lights hover at the caster.</item>
/// <item>Driving sleet puts out open flames (PHB p.280), and a flame that went out stays out for the fight.</item>
/// </list>
/// Nothing here rolls a die or refuses anything, and it logs only a flame that goes out.
/// </summary>
public static class LightBearers
{
    private static readonly List<KeyValuePair<object, LightEmission>> _wanted = new List<KeyValuePair<object, LightEmission>>();

    // ── What a creature bears ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Makes the sources <paramref name="c"/> bears those it has now. Called whenever its gear is counted again
    /// (Inventory.RecalculateStats), a light spell on it starts or ends (StatusEffectManager), it spawns or a battle starts.
    /// </summary>
    public static void Sync(CharacterController c)
    {
        if (c == null || c.Stats == null)
            return;
        _wanted.Clear();
        if (c.Stats.Glow != null)
            _wanted.Add(new KeyValuePair<object, LightEmission>(c.Stats, c.Stats.Glow));
        Inventory gear = c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
        if (gear != null && !WildShapeRules.IsWildShaped(c.Stats)) // gear melds into the form (PHB p.37)
        {
            WantHeld(c, gear.RightHandSlot);
            WantHeld(c, gear.LeftHandSlot);
        }
        List<ActiveSpellEffect> effects = c.StatusEffectManager != null ? c.StatusEffectManager.ActiveEffects : null;
        List<ActiveSpellEffect> melded = c.Stats.ActiveWildShape != null ? c.Stats.ActiveWildShape.MeldedLights : null;
        for (int i = 0; effects != null && i < effects.Count; i++)
        {
            LightEmission light = effects[i] != null && effects[i].IsApplied ? LightEmission.OfSpell(effects[i].SpellId) : null;
            if (light != null && (melded == null || !melded.Contains(effects[i])))
                _wanted.Add(new KeyValuePair<object, LightEmission>(effects[i], light));
        }

        IReadOnlyList<LightSource> sources = LightField.Sources;
        for (int i = sources.Count - 1; i >= 0; i--)
            if (sources[i].Origin != null && sources[i].Bearer == c && !Wants(sources[i].Origin))
                LightField.Remove(sources[i]);
        for (int i = 0; i < _wanted.Count; i++)
        {
            LightSource source = SourceOf(_wanted[i].Key);
            if (source == null)
                LightField.Add(NewSource(_wanted[i].Key, _wanted[i].Value)).BorneBy(c);
            else if (source.Bearer != c)
                source.BorneBy(c);
        }
        _wanted.Clear();
    }

    private static void WantHeld(CharacterController c, ItemData item)
    {
        if (item == null || item.Light == null)
            return;
        if (!item.IsFlameOut && item.Light.IsOpenFlame && SleetStormAreaEffect.IsCreatureInAnySleetStorm(c))
            GoesOut(item, c);
        if (!item.IsFlameOut)
            _wanted.Add(new KeyValuePair<object, LightEmission>(item, item.Light));
    }

    private static bool Wants(object origin)
    {
        for (int i = 0; i < _wanted.Count; i++)
            if (ReferenceEquals(_wanted[i].Key, origin))
                return true;
        return false;
    }

    private static LightSource SourceOf(object origin)
    {
        IReadOnlyList<LightSource> sources = LightField.Sources;
        for (int i = 0; i < sources.Count; i++)
            if (ReferenceEquals(sources[i].Origin, origin))
                return sources[i];
        return null;
    }

    private static LightSource NewSource(object origin, LightEmission light)
    {
        // The level the cast had: its class's (Continual Flame is Clr 3, Sor/Wiz 2), or a heightened one (PHB p.95). A fire that
        // shines, like Fire Shield, is no light spell, whatever its level.
        int level = light.SpellLevel;
        if (origin is ActiveSpellEffect effect && effect.Spell != null && effect.Spell.HasDescriptor(SpellDescriptor.Light))
            level = effect.CastSpellLevel > 0 ? effect.CastSpellLevel : Mathf.Max(level, LightAgainstDarkness.CastLevelOf(effect.Spell));
        return new LightSource(light, level, origin);
    }

    /// <summary>
    /// The light spells on what <paramref name="c"/> wears, which meld with it into the wild shape that begins now
    /// (WildShapeRules.ApplyForm; PHB p.37): they give no light until the shape ends. One cast on it in that shape shines.
    /// </summary>
    internal static List<ActiveSpellEffect> OnGearOf(CharacterController c)
    {
        List<ActiveSpellEffect> effects = c != null && c.StatusEffectManager != null ? c.StatusEffectManager.ActiveEffects : null;
        return effects == null ? new List<ActiveSpellEffect>() : effects.FindAll(e => e != null && LightEmission.OfSpell(e.SpellId)?.IsOnGear == true);
    }

    /// <summary>
    /// A battle starts: every flame that went out in the last one is lit again (delegated RAW reading 2026-12-24: there is time
    /// between fights, PHB p.126), lanterns point to the middle of the field, and each creature bears what it has.
    /// </summary>
    public static void StartOfBattle(IEnumerable<CharacterController> combatants)
    {
        foreach (CharacterController c in combatants)
        {
            Inventory gear = c != null && c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null;
            if (gear != null)
            {
                for (int i = 0; gear.GeneralSlots != null && i < gear.GeneralSlots.Length; i++)
                    if (gear.GeneralSlots[i] != null)
                        gear.GeneralSlots[i].IsFlameOut = false;
                ReadyAtStart(gear.RightHandSlot);
                ReadyAtStart(gear.LeftHandSlot);
            }
            Sync(c);
        }
    }

    private static void ReadyAtStart(ItemData item)
    {
        if (item == null || item.Light == null)
            return;
        item.IsFlameOut = false;
        item.LightDirIndex = -1;
    }

    // ── What lies on the ground ──────────────────────────────────────────────────────────────────────────────────

    /// <summary><paramref name="item"/> now lies at <paramref name="square"/>: a light goes on burning there (DR18; SquareCell.AddGroundItem).</summary>
    internal static void Dropped(ItemData item, Vector2Int square)
    {
        if (item == null || item.Light == null || item.IsFlameOut)
            return;
        if (item.Light.IsOpenFlame && SleetStormAreaEffect.IsInAnySleetStorm(square))
        {
            GoesOut(item, null);
            return;
        }
        LightSource source = SourceOf(item);
        if (source == null)
            LightField.Add(NewSource(item, item.Light)).LyingAt(square);
        else
            source.LyingAt(square);
    }

    /// <summary><paramref name="item"/> left the ground (SquareCell.RemoveGroundItem); in a hand it shines again by <see cref="Sync"/>.</summary>
    internal static void PickedUp(ItemData item)
    {
        LightSource source = item != null && item.Light != null ? SourceOf(item) : null;
        if (source != null && ReferenceEquals(source.Bearer, null))
            LightField.Remove(source);
    }

    // ── Flames that go out ───────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Puts out every open flame <paramref name="holder"/> has in hand. The one helper for whatever does so: driving sleet today
    /// (PHB p.280), Gust of Wind (CMB-300) and a hovering creature's cloud (CRE-444) once they are built.
    /// </summary>
    public static void PutOutFlamesOf(CharacterController holder)
    {
        Inventory gear = holder != null && holder.InventoryComp != null ? holder.InventoryComp.CharacterInventory : null;
        if (gear == null || WildShapeRules.IsWildShaped(holder.Stats))
            return;
        PutOut(gear.RightHandSlot, holder);
        PutOut(gear.LeftHandSlot, holder);
    }

    /// <summary>Puts out every open flame that lies on <paramref name="cell"/> (<see cref="PutOutFlamesOf"/>).</summary>
    public static void PutOutFlamesOn(SquareCell cell)
    {
        for (int i = 0; cell != null && i < cell.GroundItems.Count; i++)
            PutOut(cell.GroundItems[i], null);
    }

    private static void PutOut(ItemData item, CharacterController holder)
    {
        if (item != null && item.Light != null && item.Light.IsOpenFlame && !item.IsFlameOut)
            GoesOut(item, holder);
    }

    private static void GoesOut(ItemData item, CharacterController holder)
    {
        item.IsFlameOut = true;
        LightSource source = SourceOf(item);
        if (source != null)
            LightField.Remove(source);
        string whose = holder != null && holder.Stats != null ? holder.Stats.CharacterName + "'s " + item.Name : item.Name + " on the ground";
        GameManager.Instance?.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", whose + " goes out."));
    }

    // ── Bearers that move and turn ───────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// <paramref name="bearer"/> went from <paramref name="from"/> to where it is now: its light goes along, a bullseye lantern
    /// points the way it went, unless it was <paramref name="carried"/>: pushed, dragged, put or teleported there. Whatever sets
    /// a creature's position in play calls this. (A flame carried into sleet: SleetStormAreaEffect.OnCreatureEntersArea.)
    /// </summary>
    internal static void Moved(CharacterController bearer, Vector2Int from, bool carried = false)
    {
        if (LightField.Sources.Count == 0)
            return;
        bool bears = false;
        IReadOnlyList<LightSource> sources = LightField.Sources;
        for (int i = 0; i < sources.Count; i++)
        {
            if (sources[i].Bearer != bearer || ReferenceEquals(sources[i].Bearer, null))
                continue;
            bears = true;
            ItemData item = sources[i].Item;
            if (!carried && sources[i].IsCone && item != null && bearer.GridPosition != from)
                item.LightDirIndex = AoESystem.GetClosestDirectionIndex(bearer.GridPosition - from);
        }
        if (bears && LightField.CanHide)
            LightField.Changed();
    }

    /// <summary>What <paramref name="bearer"/> bears shines otherwise than before, without a step: it rose or sank, died, came back or left play.</summary>
    internal static void Changed(CharacterController bearer)
    {
        if (LightField.CanHide)
            Moved(bearer, bearer.GridPosition);
    }

    /// <summary>
    /// <paramref name="bearer"/> attacks <paramref name="target"/>, with a weapon, a combat maneuver or a spell aimed at it alone:
    /// a bullseye lantern in its hand points there. A creature has no facing, so its last move or attack says where the lantern
    /// points (delegated RAW reading 2026-12-24, RULES_COVERAGE 4.1).
    /// </summary>
    internal static void TurnsTo(CharacterController bearer, CharacterController target)
    {
        if (bearer == null || target == null || LightField.Sources.Count == 0)
            return;
        IReadOnlyList<LightSource> sources = LightField.Sources;
        for (int i = 0; i < sources.Count; i++)
        {
            if (!sources[i].IsCone || sources[i].Item == null || sources[i].Bearer != bearer || bearer.GridPosition == target.GridPosition)
                continue;
            int dir = AoESystem.GetClosestDirectionIndex(target.GridPosition - bearer.GridPosition);
            if (dir == sources[i].Item.LightDirIndex)
                continue;
            sources[i].Item.LightDirIndex = dir;
            LightField.Changed();
        }
    }
}
