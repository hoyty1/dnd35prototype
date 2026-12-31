using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Runtime manager for D&D 3.5e combat conditions (non-spell status states).
///
/// Design goals:
/// - Keep CharacterStats.ActiveConditions as the source list for backward compatibility.
/// - Enforce normalization + stacking behavior in one place.
/// - Provide extension hooks for condition-specific behavior (rules-as-written stubs).
/// </summary>
public class ConditionManager : MonoBehaviour
{
    private CharacterStats _stats;
    private SpriteRenderer _spriteRenderer;
    private Color _baseColor = Color.white;
    private bool _capturedBaseColor;
    private CharacterController _owner;

    private CharacterController Owner => _owner != null ? _owner : (_owner = GetComponent<CharacterController>());

    public void Init(CharacterStats stats)
    {
        _stats = stats;
        if (_stats != null && _stats.ActiveConditions == null)
            _stats.ActiveConditions = new List<StatusEffect>();

        _spriteRenderer = GetComponent<SpriteRenderer>();
        if (_spriteRenderer != null)
        {
            _baseColor = _spriteRenderer.color;
            _capturedBaseColor = true;
        }
    }

    public IReadOnlyList<StatusEffect> ActiveConditions
        => _stats != null && _stats.ActiveConditions != null
            ? _stats.ActiveConditions
            : new List<StatusEffect>();

    public bool HasCondition(CombatConditionType type)
    {
        if (_stats == null || _stats.ActiveConditions == null) return false;
        CombatConditionType normalized = ConditionRules.Normalize(type);
        return _stats.ActiveConditions.Any(c => ConditionRules.Normalize(c.Type) == normalized);
    }

    public void ApplyCondition(CombatConditionType type, int rounds, string sourceName)
    {
        if (_stats == null) return;
        if (_stats.ActiveConditions == null)
            _stats.ActiveConditions = new List<StatusEffect>();

        // Immune to fear (Aura of Courage, PHB p.44): no shaken, frightened or panicked from any source (CHR-018).
        if (_stats.BlocksFearCondition(type))
        {
            Debug.Log($"[Fear] {_stats.CharacterName} is immune to fear (Aura of Courage): {type} from {sourceName} not applied");
            return;
        }

        CombatConditionType normalized = ConditionRules.Normalize(type);
        ConditionDefinition def = ConditionRules.GetDefinition(normalized);

        if (def.StackingRule == ConditionStackingRule.StackBySource)
        {
            if (normalized == CombatConditionType.EnergyDrained)
            {
                var created = new StatusEffect(normalized, sourceName, rounds);
                _stats.ActiveConditions.Add(created);
                OnConditionApplied(created);
            }
            else
            {
                var existingSameSource = _stats.ActiveConditions.FirstOrDefault(c =>
                    ConditionRules.Normalize(c.Type) == normalized && c.SourceName == sourceName);

                if (existingSameSource == null)
                {
                    var created = new StatusEffect(normalized, sourceName, rounds);
                    _stats.ActiveConditions.Add(created);
                    OnConditionApplied(created);
                }
                else
                {
                    RefreshDuration(existingSameSource, rounds);
                }
            }

            EnsureLinkedUnconsciousOrParalyzedHelpless(rounds, sourceName, normalized);
            _stats?.RefreshNegativeLevelState();
            return;
        }

        // Refresh-style default: one active instance per normalized condition type.
        var existing = _stats.ActiveConditions.FirstOrDefault(c => ConditionRules.Normalize(c.Type) == normalized);
        if (existing == null)
        {
            var created = new StatusEffect(normalized, sourceName, rounds);
            _stats.ActiveConditions.Add(created);
            OnConditionApplied(created);
        }
        else if (IsShutEyesBlindness(existing) && sourceName != GazeRules.ShutEyesSource)
        {
            // The blindness of shut eyes (GazeRules.SetStance; batch 16 step 13 review) gives way to another source's, which
            // runs for its own rounds; the shut eyes' blindness returns when that ends while the eyes are still shut
            // (OnConditionRemoved), and opening the eyes leaves the other source's rounds (delegated RAW reading 2026-12-03).
            var created = new StatusEffect(normalized, sourceName, rounds);
            _stats.ActiveConditions.Add(created);
            OnConditionApplied(created);
            _stats.ActiveConditions.Remove(existing);
            OnConditionRemoved(existing);
        }
        else if (sourceName == GazeRules.ShutEyesSource && existing.SourceName != sourceName)
        {
            // Shutting the eyes while blinded by another source keeps that source's rounds; the shut eyes' blindness
            // follows when they end (OnConditionRemoved).
        }
        else
        {
            existing.SourceName = sourceName;
            RefreshDuration(existing, rounds);
        }

        EnsureLinkedUnconsciousOrParalyzedHelpless(rounds, sourceName, normalized);
        _stats?.RefreshNegativeLevelState();
    }

    private void EnsureLinkedUnconsciousOrParalyzedHelpless(int rounds, string sourceName, CombatConditionType normalized)
    {
        if (normalized != CombatConditionType.Paralyzed && normalized != CombatConditionType.Unconscious)
            return;

        // Unconscious and paralyzed creatures are helpless by rule. Ensure helpless is present and at least as long.
        var helpless = _stats.ActiveConditions.FirstOrDefault(c => ConditionRules.Normalize(c.Type) == CombatConditionType.Helpless);
        if (helpless == null)
        {
            var linkedHelpless = new StatusEffect(CombatConditionType.Helpless, sourceName, rounds);
            _stats.ActiveConditions.Add(linkedHelpless);
            OnConditionApplied(linkedHelpless);
            return;
        }

        helpless.SourceName = sourceName;
        RefreshDuration(helpless, rounds);
    }

    public bool RemoveCondition(CombatConditionType type)
    {
        if (_stats == null || _stats.ActiveConditions == null) return false;

        CombatConditionType normalized = ConditionRules.Normalize(type);
        int idx = _stats.ActiveConditions.FindIndex(c => ConditionRules.Normalize(c.Type) == normalized);
        if (idx < 0) return false;

        StatusEffect removed = _stats.ActiveConditions[idx];
        _stats.ActiveConditions.RemoveAt(idx);
        OnConditionRemoved(removed);

        if (normalized == CombatConditionType.Paralyzed || normalized == CombatConditionType.Unconscious)
            RemoveLinkedHelplessIfNoOtherDriver(removed != null ? removed.SourceName : null);

        _stats?.RefreshNegativeLevelState();
        return true;
    }

    public List<StatusEffect> TickConditions() => TickConditions(null);

    /// <summary>
    /// Ticks by one round the conditions whose <see cref="StatusEffect.DurationAnchor"/> passes
    /// <paramref name="ticksForAnchor"/> (null: every condition) and removes the expired ones (CMB-006).
    /// </summary>
    public List<StatusEffect> TickConditions(System.Func<CharacterController, bool> ticksForAnchor)
    {
        var expired = new List<StatusEffect>();
        if (_stats == null || _stats.ActiveConditions == null) return expired;

        for (int i = _stats.ActiveConditions.Count - 1; i >= 0; i--)
        {
            var cond = _stats.ActiveConditions[i];
            if (ticksForAnchor != null && !ticksForAnchor(cond.DurationAnchor)) continue;
            if (!cond.Tick()) continue;

            CombatConditionType normalized = ConditionRules.Normalize(cond.Type);
            expired.Add(cond);
            _stats.ActiveConditions.RemoveAt(i);
            OnConditionRemoved(cond);

            if (normalized == CombatConditionType.Paralyzed || normalized == CombatConditionType.Unconscious)
                RemoveLinkedHelplessIfNoOtherDriver(cond != null ? cond.SourceName : null);
        }

        _stats?.RefreshNegativeLevelState();
        return expired;
    }

    private void RemoveLinkedHelplessIfNoOtherDriver(string paralyzedSourceName)
    {
        if (_stats == null || _stats.ActiveConditions == null)
            return;

        bool hasOtherHelplessDriver = _stats.ActiveConditions.Any(c =>
        {
            if (c == null)
                return false;

            CombatConditionType normalized = ConditionRules.Normalize(c.Type);
            return normalized != CombatConditionType.Helpless
                && normalized != CombatConditionType.Paralyzed
                && normalized != CombatConditionType.Unconscious
                && ConditionRules.IsHelplessLike(normalized);
        });

        if (hasOtherHelplessDriver)
            return;

        int helplessIndex = _stats.ActiveConditions.FindIndex(c => ConditionRules.Normalize(c.Type) == CombatConditionType.Helpless);
        if (helplessIndex < 0)
            return;

        StatusEffect helpless = _stats.ActiveConditions[helplessIndex];
        bool linkedSource = string.Equals(helpless != null ? helpless.SourceName : null, paralyzedSourceName, System.StringComparison.Ordinal);
        if (!linkedSource && !string.IsNullOrEmpty(paralyzedSourceName))
            return;

        _stats.ActiveConditions.RemoveAt(helplessIndex);
        OnConditionRemoved(helpless);
    }

    public string GetConditionSummary()
    {
        if (_stats == null || _stats.ActiveConditions == null || _stats.ActiveConditions.Count == 0)
            return string.Empty;

        var parts = new List<string>();
        foreach (var c in _stats.ActiveConditions)
        {
            var def = ConditionRules.GetDefinition(c.Type);
            string color = GetConditionColor(c.Type);
            parts.Add($"<color={color}>{def.DisplayName}</color>({c.GetDurationLabel()})");
        }

        return string.Join(" ", parts);
    }

    private static string GetConditionColor(CombatConditionType type)
    {
        switch (ConditionRules.Normalize(type))
        {
            case CombatConditionType.Grappled: return "#FFAA44";
            case CombatConditionType.Prone: return "#FF7777";
            case CombatConditionType.Feinted: return "#66CCFF";
            case CombatConditionType.ChargePenalty: return "#FF9966";
            case CombatConditionType.Flanked: return "#FFB347";
            case CombatConditionType.Invisible: return "#88CCFF";
            case CombatConditionType.Disabled: return "#FFD966";
            case CombatConditionType.Staggered: return "#FFCC88";
            case CombatConditionType.Dying: return "#FF6666";
            case CombatConditionType.Stable: return "#FFB366";
            case CombatConditionType.Unconscious: return "#99AACC";
            case CombatConditionType.Turned: return "#FFF2A8";
            default: return "#FFFF66";
        }
    }

    private static void RefreshDuration(StatusEffect existing, int rounds) => TurnDurations.Refresh(existing, rounds);

    private void OnConditionApplied(StatusEffect condition)
    {
        if (_stats == null || condition == null) return;

        // Inert test hook: a new condition instance was stored (refreshing an existing one is not reported).
        ScenarioHooks.ConditionChanged?.Invoke(Owner, condition.Type, true, condition.RemainingRounds, condition.SourceName);

        // ===== RULE STUBS =====
        // These hooks are intentionally lightweight: we centralize where richer per-condition
        // behavior will be added without changing the rest of the combat pipeline.
        switch (ConditionRules.Normalize(condition.Type))
        {
            case CombatConditionType.Stunned:
            {
                CharacterController owner = GetComponent<CharacterController>();
                if (owner != null)
                {
                    int dropped = owner.DropHeldItemsDueToCondition("stunned");
                    if (dropped > 0)
                        Debug.Log($"[ConditionManager] {_stats.CharacterName}: dropped {dropped} held item(s) from Stunned.");
                }

                Debug.Log($"[ConditionManager] {_stats.CharacterName}: {condition.Type} applied (action-limiting stub hook)");
                break;
            }
            case CombatConditionType.Nauseated:
                // A single move action per turn (PHB p.310; CharacterController.RefreshActionLimits, CMB-095).
                Owner?.RefreshActionLimits();
                Debug.Log($"[ConditionManager] {_stats.CharacterName}: {condition.Type} applied (move action only)");
                break;
            case CombatConditionType.Panicked:
                // A panicked creature drops anything it holds (PHB glossary p.311): when the condition takes hold, PC or
                // NPC, with the drop entry's core ("all-held"; batch 13 step 15, CMB-181; a readied shield is strapped on,
                // not held, PHB p.143). It is a consequence of the condition, not an action, so no action runner. The flee
                // controller's turn-start drop is the backstop (FrightenedBehaviorController.DropHeldItemsInPanic).
                if (GameManager.Instance != null && Owner != null)
                    GameManager.Instance.DropItemNow(Owner, null, EquipmentActionRules.VariantAllHeld, "panicked: everything it holds");
                Debug.Log($"[ConditionManager] {_stats.CharacterName}: {condition.Type} applied (held items dropped)");
                break;
            case CombatConditionType.Paralyzed:
            case CombatConditionType.Helpless:
            case CombatConditionType.Asleep:
            case CombatConditionType.Dazed:
                Debug.Log($"[ConditionManager] {_stats.CharacterName}: {condition.Type} applied (action-limiting stub hook)");
                break;
            case CombatConditionType.Invisible:
                Debug.Log($"[ConditionManager] {_stats.CharacterName}: Invisible applied (visibility/combat advantage stub hook)");
                break;
            case CombatConditionType.Petrified:
                ApplyPetrifiedVisual();
                Debug.Log($"[ConditionManager] {_stats.CharacterName}: Petrified applied (stone visual + hardness).");
                break;
        }
    }

    private void OnConditionRemoved(StatusEffect condition)
    {
        if (_stats == null || condition == null) return;

        // Inert test hook: removal, expiry on tick and linked-helpless cleanup all land here.
        ScenarioHooks.ConditionChanged?.Invoke(Owner, condition.Type, false, condition.RemainingRounds, condition.SourceName);

        switch (ConditionRules.Normalize(condition.Type))
        {
            case CombatConditionType.Blinded:
                if (!HasCondition(CombatConditionType.Blinded))
                    Owner?.DropBlindnessDeafnessRecordFor(CombatConditionType.Blinded); // SPL-523
                ReassertShutEyesBlindness();
                break;
            case CombatConditionType.Deafened:
                if (!HasCondition(CombatConditionType.Deafened))
                    Owner?.DropBlindnessDeafnessRecordFor(CombatConditionType.Deafened); // SPL-523
                break;
            case CombatConditionType.Nauseated:
                Owner?.RefreshActionLimits(); // never gives back an action already spent
                Debug.Log($"[ConditionManager] {_stats.CharacterName}: {condition.Type} removed (move-only limit lifted)");
                break;
            case CombatConditionType.Shaken:
            case CombatConditionType.Frightened:
                if (!HasCondition(condition.Type))
                    Owner?.DropFearAndParalysisRecordsFor(ConditionRules.Normalize(condition.Type));
                break;
            case CombatConditionType.Stunned:
            case CombatConditionType.Paralyzed:
            case CombatConditionType.Helpless:
            case CombatConditionType.Asleep:
            case CombatConditionType.Dazed:
            case CombatConditionType.Panicked:
            case CombatConditionType.Invisible:
                if (!HasCondition(condition.Type))
                    Owner?.DropFearAndParalysisRecordsFor(ConditionRules.Normalize(condition.Type));
                Debug.Log($"[ConditionManager] {_stats.CharacterName}: {condition.Type} removed (stub hook)");
                break;
            case CombatConditionType.Petrified:
                RemovePetrifiedVisual();
                Debug.Log($"[ConditionManager] {_stats.CharacterName}: Petrified removed (stone visual reset).");
                break;
        }
    }

    private static bool IsShutEyesBlindness(StatusEffect e)
        => e != null && ConditionRules.Normalize(e.Type) == CombatConditionType.Blinded && e.SourceName == GazeRules.ShutEyesSource;

    /// <summary>
    /// The stance is the authority for the blindness of shut eyes (DR5, DMG p.300; batch 16 step 13 review): while the
    /// creature's <see cref="CharacterController.GazeStance"/> is Shut, a blindness that ends (another source's expiry, a
    /// Remove Blindness/Deafness, the stance's own entry swept by a cure) is replaced by the shut eyes' blindness, with no
    /// end. GazeRules.SetStance sets the stance to its new value before it removes that blindness, so opening the eyes
    /// does not bring it back.
    /// </summary>
    private void ReassertShutEyesBlindness()
    {
        CharacterController owner = Owner;
        if (owner == null || owner.GazeStance != GazeStance.Shut || _stats == null || _stats.IsDead || HasCondition(CombatConditionType.Blinded))
            return;
        var created = new StatusEffect(CombatConditionType.Blinded, GazeRules.ShutEyesSource, -1);
        _stats.ActiveConditions.Add(created);
        OnConditionApplied(created);
        Debug.Log($"[Gaze] {_stats.CharacterName}: its eyes are still shut, so it stays blinded");
    }

    private void ApplyPetrifiedVisual()
    {
        if (_spriteRenderer == null)
            _spriteRenderer = GetComponent<SpriteRenderer>();

        if (_spriteRenderer == null)
            return;

        if (!_capturedBaseColor)
        {
            _baseColor = _spriteRenderer.color;
            _capturedBaseColor = true;
        }

        _spriteRenderer.color = new Color(0.62f, 0.62f, 0.62f, _baseColor.a);
    }

    private void RemovePetrifiedVisual()
    {
        if (_spriteRenderer == null)
            _spriteRenderer = GetComponent<SpriteRenderer>();

        if (_spriteRenderer == null || !_capturedBaseColor)
            return;

        _spriteRenderer.color = _baseColor;
    }
}
