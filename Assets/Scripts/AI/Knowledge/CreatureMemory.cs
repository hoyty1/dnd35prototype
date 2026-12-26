using System;
using System.Collections.Generic;

namespace DND35.AI.Knowledge
{
    /// <summary>
    /// What one creature has learned about the others in this fight by watching what happened to them (batch 17 step 14,
    /// docs/designs/fair_sight_batch17.md; CharacterController.Memory, PCs and NPCs alike). Where it last saw them stays in
    /// LastKnownPositionTracker, and who hurt it in <see cref="AiDamageMemory"/>, which <see cref="HurtBy"/> reads.
    /// <list type="bullet">
    /// <item>Written by OutcomeRecorder alone, in both settings of the fair-information switch. No rule reads it: it feeds the
    /// answers of <see cref="PerceivedKnowledgeProvider"/> (step 15b). A question writes nothing.</item>
    /// <item>Kept by the other creature's running number (CharacterController.EncounterEntityId), so a new creature in a
    /// reused slot is a stranger. Cleared when its owner's slot gets a new creature (CharacterController.ResetForNewCreature,
    /// CRE-046) and between fights (GameManager.ResetCombatStateForNextEncounter; DC12).</item>
    /// <item>It holds what was there to see. What a creature is clever enough to conclude from it (the bounds of an armor
    /// class ask for Intelligence 8, DC8) is the reader's test.</item>
    /// </list>
    /// </summary>
    public sealed class CreatureMemory
    {
        private readonly CharacterController _owner;
        private readonly Dictionary<int, SubjectMemory> _known = new Dictionary<int, SubjectMemory>();

        internal CreatureMemory(CharacterController owner)
        {
            _owner = owner;
        }

        /// <summary>How many creatures it has learned something about.</summary>
        public int Count => _known.Count;

        /// <summary>What it learned about <paramref name="other"/>, or null when nothing.</summary>
        public SubjectMemory About(CharacterController other)
            => !ReferenceEquals(other, null) && _known.TryGetValue(other.EncounterEntityId, out SubjectMemory memory) ? memory : null;

        /// <summary>
        /// The damage <paramref name="other"/> did to it since its previous turn started (AiDamageMemory's window). Unlike the rest
        /// it is no witness's note: a creature it never saw strike is named too, so a reader under fair information asks the
        /// knowledge provider first whether it knows that creature.
        /// </summary>
        public int HurtBy(CharacterController other)
            => ReferenceEquals(other, null) ? 0 : _owner.DamageMemory.DamageFrom(other);

        /// <summary>Whether it saw anybody cast <paramref name="spellId"/> at <paramref name="other"/>.</summary>
        public bool SawSpellAt(CharacterController other, string spellId)
        {
            if (ReferenceEquals(other, null) || string.IsNullOrEmpty(spellId))
                return false;
            foreach (SubjectMemory caster in _known.Values)
                for (int i = 0; i < caster.SpellsSeen.Count; i++)
                    if (caster.SpellsSeen[i].SpellId == spellId && caster.SpellsSeen[i].WasAt(other))
                        return true;
            return false;
        }

        /// <summary>The entry for <paramref name="other"/>, made when there is none (OutcomeRecorder).</summary>
        internal SubjectMemory Open(CharacterController other)
        {
            if (!_known.TryGetValue(other.EncounterEntityId, out SubjectMemory memory))
                _known.Add(other.EncounterEntityId, memory = new SubjectMemory());
            return memory;
        }

        internal void Forget(CharacterController other)
        {
            if (!ReferenceEquals(other, null))
                _known.Remove(other.EncounterEntityId);
        }

        internal void Clear() => _known.Clear();
    }

    /// <summary>
    /// What one creature learned about another (<see cref="CreatureMemory"/>). Defenses are those seen to work, with the most
    /// they were seen to do; later evidence corrects them, because a spell can end and armor can come off.
    /// </summary>
    public sealed class SubjectMemory
    {
        private readonly Dictionary<DamageType, int> _reductionByType = new Dictionary<DamageType, int>();
        private readonly Dictionary<DamageBypassTag, int> _damageReduction = new Dictionary<DamageBypassTag, int>();
        private readonly HashSet<DamageType> _immuneTo = new HashSet<DamageType>();
        private readonly Dictionary<string, int> _failedSpells = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly HashSet<(string SpellId, string Reason)> _notUnderstood = new HashSet<(string SpellId, string Reason)>();
        private readonly List<SpellSeen> _spellsSeen = new List<SpellSeen>();
        private readonly HashSet<(int Bearer, string Aura)> _leftImmune = new HashSet<(int Bearer, string Aura)>();

        /// <summary>
        /// Its armor class is no higher than this, the lowest attack total seen to hit it (cover taken off); null: no hit seen.
        /// Not its armor class at every moment: a hit while it was flat-footed counts too, until a miss proves it too low.
        /// </summary>
        public int? ArmorClassAtMost { get; private set; }

        /// <summary>Its armor class is at least this, one more than the highest total seen to miss it; null: no such miss seen.</summary>
        public int? ArmorClassAtLeast { get; private set; }

        /// <summary>All the damage it was seen to take. Healing is not taken off: whether it is unhurt can be seen.</summary>
        public int DamageSeen { get; private set; }

        /// <summary>Weapons were seen to do nothing to it (a swarm of tiny creatures, MM p.316).</summary>
        public bool ImmuneToWeapons { get; private set; }

        /// <summary>Its spell resistance is at least this, one more than the highest check seen to fail; null: none seen to work.</summary>
        public int? SpellResistanceAtLeast { get; private set; }

        /// <summary>It was seen to take no damage where a successful save leaves others half (PHB p.50, p.42).</summary>
        public bool EvasionSeen { get; private set; }

        /// <summary>It was seen to take half where a failed save costs others all of it (PHB p.42, p.51).</summary>
        public bool ImprovedEvasionSeen { get; private set; }

        /// <summary>The memory's owner, a swarm, lay on it at the end of its move and did nothing to it (batch 17 step 19).</summary>
        public bool SwarmAttackFailed { get; private set; }

        /// <summary>The memory's owner saw its own mind-affecting spell do nothing to it because it is immune to all of them (batch 17 step 20).</summary>
        public bool MindImmunitySeen { get; private set; }

        private object _sanctuary;

        /// <summary>
        /// Whether an attack on it was seen to be lost to the Sanctuary <paramref name="casting"/> (WardSaveLedger.SanctuaryCasting). A save
        /// that succeeds does not show: the attack goes on as any other.
        /// </summary>
        public bool SawSanctuaryHold(object casting) => casting != null && ReferenceEquals(casting, _sanctuary);

        /// <summary>
        /// Whether it was in view when the aura or gaze <paramref name="aura"/> of <paramref name="bearer"/> left it immune for the day
        /// (batch 17 step 20b). Whether that could be told by looking is the reader's test (EstimatedNumbers.SeemsImmuneTo).
        /// </summary>
        public bool SawLeftImmune(CharacterController bearer, string aura) => !ReferenceEquals(bearer, null) && _leftImmune.Contains((bearer.EncounterEntityId, aura));

        /// <summary>The spells it was seen to cast, in order.</summary>
        public IReadOnlyList<SpellSeen> SpellsSeen => _spellsSeen;

        /// <summary>Whether damage of <paramref name="type"/> was seen to do nothing to it because it is immune.</summary>
        public bool ImmuneTo(DamageType type) => _immuneTo.Contains(type);

        /// <summary>The most damage of <paramref name="type"/> it was seen to shrug off from one hit by resistance or a protecting spell; 0: none.</summary>
        public int ReductionSeenAgainst(DamageType type) => _reductionByType.TryGetValue(type, out int amount) ? amount : 0;

        /// <summary>
        /// The most its damage reduction was seen to take off a weapon that counts as <paramref name="attackTags"/>
        /// (magic, silver, slashing ...); 0: none, or no such weapon seen to hit it.
        /// </summary>
        public int DamageReductionSeenAgainst(DamageBypassTag attackTags) => _damageReduction.TryGetValue(attackTags, out int amount) ? amount : 0;

        /// <summary>Whether anything was seen to take damage off a hit on it.</summary>
        internal bool KnowsADefense => ImmuneToWeapons || _immuneTo.Count > 0 || _reductionByType.Count > 0 || _damageReduction.Count > 0;

        /// <summary>
        /// How often the memory's owner knows that its own spell failed against it (R22): the creature saved against a spell
        /// cast at it, or the spell visibly did nothing. Not told: why (but <see cref="OwnWordsFailed"/>), or who saved in an area.
        /// </summary>
        public int TimesOwnSpellFailed(string spellId) => spellId != null && _failedSpells.TryGetValue(spellId, out int times) ? times : 0;

        /// <summary>
        /// Whether the memory's owner saw its own spell fail against it because the words did not reach it, for this reason of
        /// LanguageDependentRules. Any other failure, a save above all, says nothing about that (batch 17 step 17b).
        /// </summary>
        public bool OwnWordsFailed(string spellId, string reason) => _notUnderstood.Contains((spellId, reason));

        internal void NoteHit(int attackTotal)
        {
            if (!ArmorClassAtMost.HasValue || attackTotal < ArmorClassAtMost.Value)
                ArmorClassAtMost = attackTotal;
            if (ArmorClassAtLeast > attackTotal)
                ArmorClassAtLeast = null;
        }

        internal void NoteMiss(int attackTotal)
        {
            if (!ArmorClassAtLeast.HasValue || attackTotal + 1 > ArmorClassAtLeast.Value)
                ArmorClassAtLeast = attackTotal + 1;
            if (ArmorClassAtMost <= attackTotal)
                ArmorClassAtMost = null;
        }

        internal void NoteDamage(int taken) => DamageSeen += taken;

        internal void NoteWeaponImmunity(bool immune) => ImmuneToWeapons = immune;

        internal void NoteImmunity(DamageType type) => _immuneTo.Add(type);

        internal void NoteNoImmunity(DamageType type) => _immuneTo.Remove(type);

        internal void NoteReduction(DamageType type, int prevented, int outOf) => Note(_reductionByType, type, prevented, outOf);

        internal void NoteDamageReduction(DamageBypassTag attackTags, int prevented, int outOf) => Note(_damageReduction, attackTags, prevented, outOf);

        internal void NoteSpellResistanceHeld(int checkTotal)
        {
            if (!SpellResistanceAtLeast.HasValue || checkTotal + 1 > SpellResistanceAtLeast.Value)
                SpellResistanceAtLeast = checkTotal + 1;
        }

        internal void NoteSpellResistanceOvercome(int checkTotal)
        {
            if (SpellResistanceAtLeast > checkTotal)
                SpellResistanceAtLeast = null;
        }

        internal void NoteEvasion(bool saved)
        {
            if (saved)
                EvasionSeen = true;
            else
                ImprovedEvasionSeen = true;
        }

        internal void NoteSpell(SpellSeen spell) => _spellsSeen.Add(spell);

        internal void NoteSanctuaryHeld(object casting) => _sanctuary = casting;

        internal void NoteSwarmAttack(bool failed) => SwarmAttackFailed = failed;

        internal void NoteMindImmunity() => MindImmunitySeen = true;

        internal void NoteLeftImmune(CharacterController bearer, string aura) => _leftImmune.Add((bearer.EncounterEntityId, aura));

        internal void NoteOwnSpellFailed(string spellId)
        {
            if (!string.IsNullOrEmpty(spellId))
                _failedSpells[spellId] = TimesOwnSpellFailed(spellId) + 1;
        }

        internal void NoteOwnWordsFailed(string spellId, string reason)
        {
            if (!string.IsNullOrEmpty(spellId) && !string.IsNullOrEmpty(reason))
                _notUnderstood.Add((spellId, reason));
        }

        /// <summary>A hit that some damage got through shows the amount; one that was stopped whole shows only that it is at least that.</summary>
        private static void Note<TKey>(Dictionary<TKey, int> seen, TKey key, int prevented, int outOf)
        {
            if (prevented >= outOf && seen.TryGetValue(key, out int known) && known > prevented)
                return;
            if (prevented > 0)
                seen[key] = prevented;
            else
                seen.Remove(key);
        }
    }

    /// <summary>One casting that a creature saw (<see cref="SubjectMemory.SpellsSeen"/>).</summary>
    public sealed class SpellSeen
    {
        private readonly int[] _at;

        public string SpellId { get; }
        public int SpellLevel { get; }

        /// <summary>Where the spell came from: a scroll or a wand is no sign of a spellcaster.</summary>
        public CastSourceKind Source { get; }

        /// <summary>It cured: a healing spell, or an inflict spell on an undead creature.</summary>
        public bool Healed { get; }

        /// <summary>A counterspell or a Ring of Counterspells stopped it.</summary>
        public bool Countered { get; }

        public int Round { get; }

        internal SpellSeen(string spellId, int spellLevel, CastSourceKind source, bool healed, bool countered, int round, int[] at)
        {
            SpellId = spellId;
            SpellLevel = spellLevel;
            Source = source;
            Healed = healed;
            Countered = countered;
            Round = round;
            _at = at;
        }

        /// <summary>
        /// Whether the onlooker saw the spell cast at <paramref name="other"/>, or at an area it stood in. Whether it took hold
        /// is not told.
        /// </summary>
        public bool WasAt(CharacterController other)
            => !ReferenceEquals(other, null) && _at != null && Array.IndexOf(_at, other.EncounterEntityId) >= 0;
    }
}
