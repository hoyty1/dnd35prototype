// ============================================================================
// LightEmission.cs: how much light each thing gives (PHB Table 9-7, p.165)
//
// Batch 17 step 5b (docs/designs/fair_sight_batch17.md; reading R3; CMB-342, CRE-481). Who bears what is LightBearers', where
// the light falls is LightField's.
// ============================================================================
using System.Collections.Generic;
using DND35e.Identifiers;

/// <summary>
/// The light a thing gives while it shines: how far it is bright and how far dim, in feet, for a human's eyes. Never changes,
/// so items, creature entries and their copies share one. The rows below are PHB Table 9-7; how long each burns is not kept
/// (CMB-342).
/// </summary>
public sealed class LightEmission
{
    public readonly string Name;
    public readonly int BrightFeet, ShadowyFeet;
    /// <summary>A cone the way its bearer points it, not a radius (the bullseye lantern).</summary>
    public readonly bool IsCone;
    /// <summary>
    /// A small flame with nothing around it, which driving sleet puts out (PHB p.280): torch, candle and common lamp ("an open
    /// flame", PHB p.126). A lantern's shutters shield its flame, and a sunrod and a continual flame are none (PHB p.128, p.213).
    /// </summary>
    public readonly bool IsOpenFlame;
    /// <summary>The level of the light spell in it; 0 for ordinary light (PHB p.216: a light spell of a lower level cannot brighten a magical darkness).</summary>
    public readonly int SpellLevel;
    /// <summary>It gives no light at all while it is itself in magical darkness, and shines again outside: the Light spell (PHB p.248).</summary>
    public readonly bool FailsInMagicalDarkness;
    /// <summary>It shines from something the creature wears, which melds into a wild shape (PHB p.37; <see cref="WildShapeState.MeldedLights"/>).</summary>
    public readonly bool IsOnGear;
    /// <summary>A creature's own glow that its death does not end: the glands of a fire beetle (MM p.285).</summary>
    public readonly bool OutlastsDeath;

    private LightEmission(string name, int bright, int shadowy, bool cone = false, bool flame = false, int spellLevel = 0, bool failsInDarkness = false,
        bool onGear = false, bool outlastsDeath = false)
    {
        Name = name;
        BrightFeet = bright;
        ShadowyFeet = shadowy;
        IsCone = cone;
        IsOpenFlame = flame;
        SpellLevel = spellLevel;
        FailsInMagicalDarkness = failsInDarkness;
        IsOnGear = onGear;
        OutlastsDeath = outlastsDeath;
    }

    // ── What is carried ──────────────────────────────────────────────────────────────────────────────────────────

    public static readonly LightEmission Candle = new LightEmission("Candle", 0, 5, flame: true);
    public static readonly LightEmission Torch = new LightEmission("Torch", 20, 40, flame: true);
    public static readonly LightEmission CommonLamp = new LightEmission("Common lamp", 15, 30, flame: true);
    public static readonly LightEmission BullseyeLantern = new LightEmission("Bullseye lantern", 60, 120, cone: true);
    public static readonly LightEmission HoodedLantern = new LightEmission("Hooded lantern", 30, 60);
    public static readonly LightEmission Sunrod = new LightEmission("Sunrod", 30, 60);
    /// <summary>A torch with a continual flame on it (PHB p.128): the wizard's 2nd-level spell.</summary>
    public static readonly LightEmission EverburningTorch = new LightEmission("Everburning torch", 20, 40, spellLevel: 2);

    // ── What glows by itself ─────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A lantern archon and a will-o'-wisp glow about as brightly as a torch (MM p.16, p.255-256).</summary>
    public static readonly LightEmission TorchlikeGlow = new LightEmission("Glow", 20, 40);
    /// <summary>
    /// The two glands of a giant fire beetle light 10 ft. (MM p.285), and go on for days after its death. Dim light as far again,
    /// as every row but the candle has it (delegated RAW reading 2026-12-24, docs/systems/RULES_COVERAGE.md 4.1).
    /// </summary>
    public static readonly LightEmission BeetleGlow = new LightEmission("Glowing glands", 10, 20, outlastsDeath: true);
    /// <summary>A Flaming Sphere lights what a torch does (PHB p.232); it is a fire, no light spell (FlamingSphereEntity).</summary>
    public static readonly LightEmission FlamingSphere = new LightEmission("Flaming Sphere", 20, 40);

    // ── Spells on a creature or on what it wears ─────────────────────────────────────────────────────────────────

    private static readonly Dictionary<string, LightEmission> Spells = new Dictionary<string, LightEmission>(System.StringComparer.Ordinal)
    {
        { SpellNames.LIGHT, new LightEmission("Light", 20, 40, failsInDarkness: true, onGear: true) },
        { SpellNames.CONTINUAL_FLAME, new LightEmission("Continual Flame", 20, 40, spellLevel: 2, onGear: true) },
        { SpellNames.DANCING_LIGHTS, new LightEmission("Dancing Lights", 20, 40) },
        { SpellNames.FAERIE_FIRE, new LightEmission("Faerie Fire", 0, 5, spellLevel: 1) }, // outlined subjects shed light as candles (PHB p.229)
        { SpellNames.FIRE_SHIELD, new LightEmission("Fire Shield", 10, 20) }, // half a torch's light (PHB p.230)
    };

    /// <summary>The light a tracked effect of <paramref name="spellId"/> gives, or null. Daylight is a zone (DaylightAreaEffect).</summary>
    public static LightEmission OfSpell(string spellId)
        => spellId != null && Spells.TryGetValue(spellId, out LightEmission light) ? light : null;
}
