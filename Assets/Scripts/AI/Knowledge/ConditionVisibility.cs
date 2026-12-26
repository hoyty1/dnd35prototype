using System;
using System.Collections.Generic;
using DND35e.Identifiers;

namespace DND35.AI.Knowledge
{
    /// <summary>
    /// Which conditions of another creature can be seen, and which are known only to whoever saw or made their cause (batch 17
    /// step 15b, docs/designs/fair_sight_batch17.md "What each side knows, fact by fact"). The books do not say what a condition looks
    /// like, so the split is a choice of the plan: a condition shows when it changes what the creature does or how it stands,
    /// in a way an onlooker cannot miss. Whether a creature is disabled, down or dead shows too (DR23). For AI knowledge
    /// and, from step 16 on, the player's screen; no rule reads it, and a question writes nothing.
    /// </summary>
    public static class ConditionVisibility
    {
        /// <summary>The conditions an onlooker sees by looking at the creature. The ones not listed have no sign.</summary>
        private static readonly HashSet<CombatConditionType> Visible = new HashSet<CombatConditionType>
        {
            // How it lies, stands or is held.
            CombatConditionType.Prone, CombatConditionType.KnockedDown, CombatConditionType.BlownAway, CombatConditionType.Checked,
            CombatConditionType.Grappling, CombatConditionType.Grappled, CombatConditionType.Pinned, CombatConditionType.Entangled,
            CombatConditionType.Paralyzed, CombatConditionType.Petrified, CombatConditionType.Helpless, CombatConditionType.Asleep,
            CombatConditionType.Cowering, CombatConditionType.HideousLaughter,
            // Its wounds at their worst (DR23); that a dying creature has become stable does not show (Knows).
            CombatConditionType.Disabled, CombatConditionType.Staggered, CombatConditionType.Dying,
            CombatConditionType.Unconscious, CombatConditionType.Dead, CombatConditionType.Bleeding,
            // It does not act, or not as it would.
            CombatConditionType.Stunned, CombatConditionType.Dazed, CombatConditionType.Nauseated, CombatConditionType.Confused,
            CombatConditionType.Fascinated, CombatConditionType.Blinded, CombatConditionType.Exhausted,
            CombatConditionType.Frightened, CombatConditionType.Panicked, CombatConditionType.Turned,
            // Its shape, and what everybody watched it do or fail to do.
            CombatConditionType.Incorporeal, CombatConditionType.Invisible, CombatConditionType.Blinking,
            CombatConditionType.Disarmed, CombatConditionType.LostShieldAC, CombatConditionType.Running, CombatConditionType.ChargePenalty,
            CombatConditionType.FlatFooted, CombatConditionType.Flanked, CombatConditionType.Feinted
        };

        /// <summary>Whether <paramref name="condition"/> can be told by looking at the creature that has it.</summary>
        public static bool HasVisibleSign(CombatConditionType condition) => Visible.Contains(ConditionRules.Normalize(condition));

        /// <summary>
        /// Whether <paramref name="observer"/>, which sees <paramref name="subject"/> (the caller's test), knows that it has
        /// <paramref name="condition"/>: it has it, and that shows, or the observer imposed it or saw the spell that did.
        /// </summary>
        public static bool Knows(CharacterController observer, CharacterController subject, CombatConditionType condition)
        {
            if (subject == null || subject.Stats == null)
                return false;
            // HasConditionDirect throughout: HasCondition rebuilds the condition records, and a question writes nothing.
            // A stable creature looks as a dying one does (KnowledgeFacts.VisibleStateOf): only its own side is told the two apart.
            bool ownSide = observer != null && PerceivedKnowledgeProvider.OwnSide(observer, subject);
            if (condition == CombatConditionType.Stable)
                return ownSide && subject.HasConditionDirect(condition);
            if (condition == CombatConditionType.Dying && !ownSide && subject.HasConditionDirect(CombatConditionType.Stable))
                return true;
            if (!subject.HasConditionDirect(condition))
                return false;
            if (HasVisibleSign(condition) || observer == subject)
                return true;
            GameManager gm = GameManager.Instance;
            ConditionService.ActiveCondition cause = gm != null ? gm.PeekCondition(subject, condition) : null;
            if (cause == null || observer == null)
                return false;
            // A condition imposed without its source's creature names it only, until the next rebuild of the records.
            bool own = cause.Source != null ? cause.Source == observer : observer.Stats != null && cause.SourceName == observer.Stats.CharacterName;
            return own || observer.Memory.SawSpellAt(subject, cause.SourceId);
        }

        /// <summary><see cref="Knows(CharacterController, CharacterController, CombatConditionType)"/> by a condition's name, any case; false for a name that is none.</summary>
        public static bool Knows(CharacterController observer, CharacterController subject, string conditionName)
            => Enum.TryParse(conditionName, ignoreCase: true, out CombatConditionType condition) && Enum.IsDefined(typeof(CombatConditionType), condition)
               && Knows(observer, subject, condition);

        /// <summary>
        /// Whether <paramref name="observer"/> knows that <paramref name="subject"/> is under <paramref name="spellId"/>: it saw it cast
        /// there, or cast it itself, and the effect is in force. That a spell has ended is not hidden from it.
        /// </summary>
        public static bool KnowsSpellOn(CharacterController observer, CharacterController subject, string spellId)
        {
            if (observer == null || subject == null || string.IsNullOrEmpty(spellId))
                return false;
            StatusEffectManager effects = subject.StatusEffectManager;
            if (effects == null || effects.ActiveEffects == null)
                return false;
            for (int i = 0; i < effects.ActiveEffects.Count; i++)
            {
                ActiveSpellEffect effect = effects.ActiveEffects[i];
                if (effect != null && effect.Spell != null && effect.Spell.SpellId == spellId)
                    return observer == subject || observer.Memory.SawSpellAt(subject, spellId)
                        || (observer.Stats != null && effect.CasterName == observer.Stats.CharacterName); // the memory holds what others cast
            }
            return false;
        }

        /// <summary>
        /// <see cref="KnowsSpellOn"/>, or the spell is there for all to see whoever cast it: the images of Mirror Image (PHB p.254), the
        /// wavering outline of Blur and the winking in and out of Blink (PHB p.206), the flames of Fire Shield (PHB p.230). The caller tests that the subject is seen.
        /// </summary>
        public static bool KnowsOfSpellOn(CharacterController observer, CharacterController subject, string spellId)
            => KnowsSpellOn(observer, subject, spellId)
               || ((spellId == SpellNames.MIRROR_IMAGE || spellId == SpellNames.BLUR || spellId == SpellNames.BLINK || spellId == SpellNames.FIRE_SHIELD)
                   && subject != null && subject.StatusEffectManager != null && subject.StatusEffectManager.HasEffect(spellId));
    }
}
