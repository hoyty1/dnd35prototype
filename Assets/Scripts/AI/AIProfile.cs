using System;
using System.Collections.Generic;
using DND35e.Identifiers;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DND35.AI
{
    /// <summary>
    /// Data-driven AI profile for NPC behavior.
    /// Assign to CharacterController.aiProfile.
    /// </summary>
    [CreateAssetMenu(fileName = "New AI Profile", menuName = "DND35/AI/AI Profile")]
    public class AIProfile : ScriptableObject
    {
        [Header("Identity")]
        public string ProfileName = "Default AI";

        [TextArea(2, 6)]
        public string Description = "";

        [Header("Combat Style")]
        public CombatStyle CombatStyle = CombatStyle.Melee;

        [Range(0f, 1f)]
        [Tooltip("High aggression = less retreating and more direct pressure.")]
        public float Aggression = 0.5f;

        [Header("Target Selection")]
        [Tooltip("Weighted target tag preferences.")]
        public List<TagPriority> TagPriorities = new List<TagPriority>();

        public bool PrioritizeWounded;
        public bool PrioritizeIsolated;
        public bool SwitchTargetsOften;

        /// <summary>
        /// When true, target selection strongly prefers enemies with lower concealment miss chance.
        /// </summary>
        public virtual bool PrioritizeVisibleTargets => true;

        /// <summary>
        /// Multiplier applied to concealment visibility bonuses/penalties during target selection.
        /// 0 disables concealment weighting, 1 uses default weighting, values >1 increase weighting.
        /// </summary>
        public virtual float ConcealmentPenaltyMultiplier => 1f;

        [Header("Movement")]
        public MovementPreferences Movement = new MovementPreferences();

        [Header("Grapple")]
        public GrappleBehavior GrappleBehavior = GrappleBehavior.EscapeOnly;

        [Header("Maneuvers")]
        public ManeuverPreferences Maneuvers = new ManeuverPreferences();

#if UNITY_EDITOR
        [Header("Custom")]
        [Tooltip("Optional metadata reference for custom extension script.")]
        public MonoScript CustomAIScript;
#endif

        /// <summary>
        /// Writes this profile type's tuning (name, description, style, aggression, movement, maneuver, spell and tag
        /// defaults) onto a runtime instance. Called only by <see cref="CreateRuntime{T}"/>, never from OnEnable, so a
        /// profile saved as an .asset keeps its Inspector values when Unity loads it (AI-017). An override calls the
        /// base first, then writes its own values; it sets <see cref="ProfileName"/> unconditionally (AI-053).
        /// </summary>
        public virtual void ApplyRuntimeDefaults()
        {
        }

        /// <summary>
        /// A new runtime instance of <typeparamref name="T"/> with its <see cref="ApplyRuntimeDefaults"/> applied: the
        /// one way code creates a profile (the spawn path through GameManager.CreateRuntimeAIProfile, which also tracks
        /// it for destruction; the scenario harness and the static suites directly). The caller owns the instance.
        /// </summary>
        public static T CreateRuntime<T>() where T : AIProfile
        {
            T profile = CreateInstance<T>();
            profile.ApplyRuntimeDefaults();
            return profile;
        }

        /// <summary>
        /// <see cref="CreateRuntime{T}"/> for a profile type known only at run time (GameManager.RuntimeAIProfileTypeFor);
        /// null when <paramref name="type"/> is not a concrete AIProfile type.
        /// </summary>
        public static AIProfile CreateRuntime(Type type)
        {
            if (type == null || type.IsAbstract || !typeof(AIProfile).IsAssignableFrom(type))
                return null;
            var profile = (AIProfile)CreateInstance(type);
            profile.ApplyRuntimeDefaults();
            return profile;
        }

        public virtual float ScoreTarget(CharacterController target, CharacterController self)
        {
            if (target == null || target.Stats == null || target.Stats.IsDead || self == null)
                return float.MinValue;

            float score = 10f;

            // Fact priorities, read through the knowledge provider (batch 13 step 7, tags v2).
            score = AddFactPriorities(score, target, self);

            // Wounded bonus
            if (PrioritizeWounded)
            {
                float hpPct = Mathf.Clamp01(Valuation.TargetNumbers.HitPointFraction(self, target));
                score += (1f - hpPct) * 8f;
            }

            // Isolated bonus (simple approximation by adjacent allies)
            if (PrioritizeIsolated)
            {
                int adjacentAllies = CountAdjacentAllies(self, target);
                if (adjacentAllies == 0)
                    score += 4f;
                else
                    score -= adjacentAllies * 1.25f;
            }

            int distance = Knowledge.KnownPlace.AnchorDistance(self, target);
            if (CombatStyle == CombatStyle.Ranged)
            {
                int preferred = Mathf.Max(1, Movement != null ? AiRangeRules.ProfilePreferredRange(self, this) : 4);
                score -= Mathf.Abs(distance - preferred) * 0.9f;
                if (distance <= 1)
                    score -= 5f;
            }
            else if (CombatStyle == CombatStyle.Melee)
            {
                score += Mathf.Max(0, 6 - distance) * 0.7f;
            }

            return score;
        }

        public virtual bool ShouldEscapeGrapple(CharacterController self)
        {
            return GrappleBehavior == GrappleBehavior.Avoid || GrappleBehavior == GrappleBehavior.EscapeOnly;
        }

        /// <summary>
        /// Multiplier for how much AoO risk this profile tolerates before preferring safer ranged tactics.
        /// Lower values = more conservative behavior.
        /// </summary>
        public virtual float GetRangedAoORiskToleranceMultiplier()
        {
            return 1f;
        }

        /// <summary>
        /// Profile-level hook for charge preference after baseline charge validity has passed.
        /// Return true to take charge pressure, false to continue with normal attack/move flow.
        /// </summary>
        public virtual bool ShouldPreferCharge(CharacterController self, CharacterController target, int distanceSquares, bool preferAggression)
        {
            if (self == null || target == null)
                return false;

            // Default preserves existing behavior: if charging is legally available, profiles allow it.
            return true;
        }

        /// <summary>
        /// When true, profile target selection should ignore unconscious targets as long as at least one conscious enemy is available.
        /// </summary>
        public virtual bool ShouldIgnoreUnconsciousTargets(CharacterController self)
        {
            return false;
        }

        /// <summary>
        /// When true, this profile can swap targets mid full-attack sequence if the current target drops unconscious/dead.
        /// </summary>
        public virtual bool ShouldSwitchTargetsMidFullAttack(CharacterController self)
        {
            return false;
        }

        /// <summary>
        /// When true, this profile is allowed to spend an available 5-foot step to continue a full attack on a new target.
        /// </summary>
        public virtual bool ShouldTakeFiveFootStepToContinueFullAttack(CharacterController self)
        {
            return false;
        }

        /// <summary>
        /// When true, this profile will execute adjacent helpless targets with Coup de Grace when legal.
        /// </summary>
        public virtual bool ShouldUseCoupDeGrace(CharacterController self)
        {
            return false;
        }

        /// <summary>
        /// When true, this profile is willing to ignore attacks of opportunity while moving.
        /// </summary>
        public virtual bool ShouldIgnoreAoO(CharacterController self)
        {
            return false;
        }

        /// <summary>
        /// True for the casting profiles (SpellcasterAIProfile and its subclasses: Evoker, Abjurer, Healer, Necromancer,
        /// Lich, Vampire), whose out-of-reach fallback without a usable ranged weapon is total defense (C1).
        /// </summary>
        public virtual bool IsCastingProfile => false;

        /// <summary>
        /// AI choice, not a rule (batch 13 step 8, AI-002): whether a creature on a melee routine (AIService's aggressive
        /// and defensive melee turns) tries the turn's spell (AIService.TryExecuteSpellcastAction, the catalog's cast
        /// entry) before it fights in melee. <see cref="DefaultShouldTryCastBeforeMelee"/>. Batch 14's personalities
        /// weigh it; batch 22's evaluator replaces it.
        /// </summary>
        public virtual bool ShouldTryCastBeforeMelee(CharacterController self) => DefaultShouldTryCastBeforeMelee(self);

        /// <summary>
        /// The default, also used for creatures without a profile: true when <paramref name="self"/> has a castable spell
        /// (a prepared spell or a spontaneous slot it can spend now) that <see cref="IsCastFirstCandidate"/> accepts. The
        /// cast itself (AIService.TryCastBeforeMelee) takes only such spells too, so the gate and the cast agree, and still
        /// picks among the legal (spell, target) pairs and spends nothing when none is worth casting.
        /// </summary>
        public static bool DefaultShouldTryCastBeforeMelee(CharacterController self)
        {
            if (self == null || self.Stats == null)
                return false;
            // A spell-like ability it may use now counts too (batch 16 step 16; AiSpellLikeCandidates, the same tests as
            // the spell chooser's candidates).
            if (HasCastFirstSpellLikeAbility(self))
                return true;
            if (!self.Stats.IsSpellcaster)
                return false;
            SpellcastingComponent spellcasting = self.Spellcasting;
            List<SpellData> castable = spellcasting != null ? spellcasting.GetCastablePreparedSpells() : null;
            if (castable == null)
                return false;
            for (int i = 0; i < castable.Count; i++)
            {
                if (IsCastFirstCandidate(castable[i]))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Whether <paramref name="self"/> has a spell-like ability the AI's spell chooser would take as a candidate now
        /// (AiSpellLikeCandidates.Candidates) that <see cref="IsCastFirstCandidate"/> accepts (batch 16 step 16).
        /// </summary>
        public static bool HasCastFirstSpellLikeAbility(CharacterController self)
        {
            if (self == null || self.Stats == null || self.Stats.SpellLikeAbilities == null || self.Stats.SpellLikeAbilities.Count == 0)
                return false;
            List<SpellData> candidates = AiSpellLikeCandidates.Candidates(self, false, out _);
            for (int i = 0; i < candidates.Count; i++)
            {
                if (IsCastFirstCandidate(candidates[i]))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// AI choice, not a rule (batch 13 step 8, AI-002): whether a melee routine's cast-first step may cast
        /// <paramref name="spell"/> instead of fighting. False for a spell with no combat effect: one the AI never casts
        /// (<see cref="AISpellcastingStrategist.HasNoModelledCombatEffect"/>: placeholders and the out-of-combat
        /// spells such as Light, Prestidigitation and Read Magic; AI-069, whose list moved there in batch 15 step 12, when
        /// every routine's scoring started to skip them), and a Utility or Divination spell by
        /// <see cref="SpellCategoryClassifier.ClassifySpell"/>.
        /// </summary>
        public static bool IsCastFirstCandidate(SpellData spell)
        {
            if (spell == null)
                return false;
            if (AISpellcastingStrategist.HasNoModelledCombatEffect(spell))
                return false;
            SpellEffectType kind = SpellCategoryClassifier.ClassifySpell(spell);
            return kind != SpellEffectType.Utility && kind != SpellEffectType.Divination;
        }

        private static readonly OutOfReachAlternative[] MeleeAlternatives =
            { OutOfReachAlternative.AttackOtherTarget, OutOfReachAlternative.Approach };
        private static readonly OutOfReachAlternative[] RangedAlternatives =
            { OutOfReachAlternative.AttackOtherTarget, OutOfReachAlternative.PreferredRange, OutOfReachAlternative.Approach };
        private static readonly OutOfReachAlternative[] CasterAlternatives =
            { OutOfReachAlternative.AttackOtherTarget, OutOfReachAlternative.PreferredRange, OutOfReachAlternative.TotalDefense };

        /// <summary>
        /// AI choice, not a rule (design choice C1, 2026-10-29; game direction the owner may overrule): what
        /// <paramref name="self"/> does, in order, when no target passes its attack guard (AiAttackGuard, decision D1),
        /// tried by AiOutOfReach.Run through the action catalog until one is performed. <see cref="DefaultOutOfReachAlternatives"/>.
        /// </summary>
        public virtual IReadOnlyList<OutOfReachAlternative> GetOutOfReachAlternatives(CharacterController self)
            => DefaultOutOfReachAlternatives(self, CombatStyle, IsCastingProfile);

        /// <summary>
        /// The C1 defaults, also used for creatures without a profile:
        /// - a casting profile that does not fight in melee and holds no ranged attack it can use (no ranged or throwable
        ///   weapon, or a projectile weapon without ammunition): attack another target in reach, then the preferred range,
        ///   then total defense (it does not walk into melee with its staff);
        /// - Ranged: another target in range, then the preferred range, then approach;
        /// - Melee and Mixed: another target the guard allows, then approach.
        /// </summary>
        public static IReadOnlyList<OutOfReachAlternative> DefaultOutOfReachAlternatives(CharacterController self, CombatStyle style, bool castingProfile)
        {
            if (castingProfile && style != CombatStyle.Melee && !HasUsableRangedWeapon(self))
                return CasterAlternatives;
            return style == CombatStyle.Ranged ? RangedAlternatives : MeleeAlternatives;
        }

        /// <summary>
        /// AI choice, not a rule (batch 14 step 11, AI-077, design choice C8; game direction the owner may overrule): what
        /// <paramref name="self"/> does with the move action left after a standard action that is not an attack (a cast, a
        /// song, a maintained spell, Lay on Hands, Turn Undead, the healer's cure or buff). A turn is a standard and a move
        /// action in either order and not moving is legal (PHB p.135, p.138, decision D1). AIService runs it only when the
        /// standard action is spent: a quickened or free cast (PHB p.98) keeps the routine going instead.
        /// <see cref="DefaultChooseAfterStandardAction"/>; the traits tilt the answer (AiBlend.AfterStandardAction).
        /// </summary>
        public virtual AfterStandardActionChoice ChooseAfterStandardAction(CharacterController self, in AfterStandardActionContext ctx)
            => DefaultChooseAfterStandardAction(ctx);

        /// <summary>
        /// The default, also used for creatures without a profile (C8):
        /// - a Ranged or casting Role (AiBlend.IsRangedOrCastingRole without Mixed: a Mixed Role that does not cast, such as
        ///   a dragon, fights in melee) keeps its distance when a foe is within the keep-away distance or threatens it and
        ///   it can still fight from range (AI-039, as the kiter's retreat);
        /// - a Melee or Mixed Role approaches a focus out of reach, as after a wild shape;
        /// - otherwise it stays;
        /// - batch 15 step 14: a creature that can direct its own spell effect into a foe (DirectEffectValue above 0) does
        ///   that instead when it is worth more (<see cref="DirectEffectBeats"/>); it needs no move of its own (a prone or
        ///   slowed-to-nothing creature may still direct it).
        /// A prone creature that wants to move stands up instead (<see cref="StandFirstIfProne"/>).
        /// </summary>
        public static AfterStandardActionChoice DefaultChooseAfterStandardAction(in AfterStandardActionContext ctx)
        {
            AfterStandardActionChoice wish = AfterStandardActionChoice.Stay;
            if (ctx.CanMove)
            {
                if (KeepsDistanceRole(ctx))
                {
                    if (ctx.CanKeepDistance && ctx.CanFightFromRange)
                        wish = AfterStandardActionChoice.KeepDistance;
                }
                else if (ctx.CanApproach)
                {
                    wish = AfterStandardActionChoice.Approach;
                }
            }
            if (DirectEffectBeats(wish, ctx))
                return AfterStandardActionChoice.DirectEffect;
            return ctx.CanMove ? StandFirstIfProne(wish, ctx) : AfterStandardActionChoice.Stay;
        }

        /// <summary>
        /// Batch 15 step 14 (R12; design choice C8, game direction the owner may overrule): directing the creature's own spell
        /// effect (a Flaming Sphere ram, worth <see cref="AfterStandardActionContext.DirectEffectValue"/> expected hit points)
        /// takes the move action in place of <paramref name="moveWish"/> when it is open and worth more: staying or approaching
        /// deals nothing this turn, so any ram beats them; keeping distance is worth the full attacks of the foes that
        /// threaten the creature (<see cref="AfterStandardActionContext.ThreatenedDamage"/>), which a step away denies them.
        /// </summary>
        public static bool DirectEffectBeats(AfterStandardActionChoice moveWish, in AfterStandardActionContext ctx)
        {
            if (!ctx.CanDirectEffect)
                return false;
            if (moveWish == AfterStandardActionChoice.KeepDistance && ctx.Threatened)
                return ctx.DirectEffectValue > ctx.ThreatenedDamage;
            return true;
        }

        /// <summary>
        /// AI choice, not a rule (batch 14 step 12, AI-047, AI-063, design choice C8; game direction the owner may overrule):
        /// what a Healer-Role creature <paramref name="self"/> does when its cure found no target in reach. AIService runs it
        /// only on a Healing turn (HealerAIProfile.DetermineActionPriority: an ally needs healing and a cure is castable).
        /// <see cref="DefaultChooseHealerApproach"/>; the traits tilt the answer (AiBlend.HealerApproach).
        /// </summary>
        public virtual HealerApproachChoice ChooseHealerApproach(CharacterController self, in HealerApproachContext ctx)
            => DefaultChooseHealerApproach(ctx);

        /// <summary>
        /// The default (C8): move beside the patient and cure it in the same turn when a square beside it is reached this
        /// turn (a 5-foot step, or one move action, PHB p.138, p.144); otherwise move toward it when a move gets closer;
        /// otherwise today's turn (the spell walk, then the kiter). Which paths may provoke is already in the context
        /// (HealerApproachContext.AoOPrice, Q8).
        /// </summary>
        public static HealerApproachChoice DefaultChooseHealerApproach(in HealerApproachContext ctx)
        {
            if (ctx.CanMoveAndCast)
                return HealerApproachChoice.MoveAndCast;
            if (ctx.CanApproachPartly)
                return HealerApproachChoice.PartialApproach;
            return HealerApproachChoice.Kiter;
        }

        /// <summary>
        /// AI choice, not a rule (batch 14 step 13, AI-063, batch 13's C5, design choice C8; game direction the owner may
        /// overrule): what <paramref name="self"/> does with the standard action of a melee turn whose target is in reach:
        /// the attack, aid another on an ally's attack or AC (PHB p.154, D3) or total defense (PHB p.142, D4). AIService runs
        /// it before the attack of the aggressive and defensive melee routines. <see cref="DefaultChooseMeleeTurnOption"/>; the
        /// traits tilt the answer (AiBlend.MeleeTurn).
        /// </summary>
        public virtual MeleeTurnOption ChooseMeleeTurnOption(CharacterController self, in MeleeTurnOptionContext ctx)
            => DefaultChooseMeleeTurnOption(ctx);

        /// <summary>
        /// The default (C8): the attack is kept unless an open alternative beats it by max(0.5, 0.15 S)
        /// (MeleeTurnOptionContext.Margin, starter constant); among those that do, the highest value wins (ties in the order
        /// aid offense, aid defense, total defense). Total defense is open only when a foe can reach the creature.
        /// </summary>
        public static MeleeTurnOption DefaultChooseMeleeTurnOption(in MeleeTurnOptionContext ctx)
        {
            MeleeTurnOption best = MeleeTurnOption.Attack;
            float threshold = ctx.AttackValue + ctx.Margin;
            float bestValue = float.NegativeInfinity;
            foreach (MeleeTurnOption option in AlternativeMeleeTurnOptions)
            {
                if (!ctx.IsOpen(option))
                    continue;
                float v = ctx.ValueOf(option);
                if (v >= threshold && v > bestValue)
                {
                    best = option;
                    bestValue = v;
                }
            }
            return best;
        }

        /// <summary>The alternatives to the attack, in their tie order.</summary>
        public static readonly MeleeTurnOption[] AlternativeMeleeTurnOptions =
            { MeleeTurnOption.AidOffense, MeleeTurnOption.AidDefense, MeleeTurnOption.TotalDefense };

        /// <summary>
        /// AI choice, not a rule (batch 14 step 13, D5, design choice C8; game direction the owner may overrule): what a prone
        /// <paramref name="self"/> does at the start of its turn (a grappling creature stays down for the grapple turn and is
        /// never asked). <see cref="DefaultChooseProneStart"/>.
        /// </summary>
        public virtual ProneStartChoice ChooseProneStart(CharacterController self, in ProneStartContext ctx)
            => DefaultChooseProneStart(ctx);

        /// <summary>
        /// The default (C8): the creature stays prone when no foe threatens it, its planned action works prone (a cast, or a
        /// crossbow or shuriken shot; PHB p.151) and a foe in view attacks at range (+4 AC against it). Then, when a foe could threaten
        /// its square next turn and a crawl reaches a square no foe threatens now or could next turn, it crawls there (PHB
        /// p.142; such a crawl provokes nothing). Otherwise it stands up, as before.
        /// </summary>
        public static ProneStartChoice DefaultChooseProneStart(in ProneStartContext ctx)
        {
            if (ctx.Threatened || !ctx.PlannedActionWorksProne || !ctx.RangedFoeInView)
                return ProneStartChoice.StandUp;
            if (ctx.SquareReachableNextTurn && ctx.CanCrawl && ctx.CrawlSquare.HasValue)
                return ProneStartChoice.Crawl;
            return ProneStartChoice.StayProne;
        }

        /// <summary>
        /// AI choice, not a rule (batch 14 step 14, batch 13's C5 leftover, D7, design choices C8 and C14; game direction the
        /// owner may overrule): which activated domain power an AI-run cleric <paramref name="self"/> uses at
        /// <see cref="DomainPowerContext.Site"/>, if any: the Strength domain's feat of strength (PHB p.188), the Destruction
        /// domain's smite or the Death domain's touch (PHB p.186). The rules are the PC button's (DomainPowerActionExecutor).
        /// GameManager.TryNPCDomainPowerForAI asks again after a feat of strength, so the touch or the attack that follows
        /// gets its bonus. <see cref="DefaultChooseDomainPower"/>. No trait tilts it: each power is weighed against the attack
        /// it rides on or replaces, and both are Attack-role actions, so RoleDesire(Attack) would scale both sides alike.
        /// </summary>
        public virtual DomainPowerChoice ChooseDomainPower(CharacterController self, in DomainPowerContext ctx)
            => DefaultChooseDomainPower(ctx);

        /// <summary>
        /// The default (the plan's "Leftover hooks", C14), also used for creatures without a profile, in this order:
        /// - Strength when the creature makes melee attacks this turn (a free action that lasts the round);
        /// - Death when its value, P(touch) x P(sum of level d6 >= current hit points) x those hit points, beats S, the
        ///   attack it replaces;
        /// - Destruction on the first melee swing when its gain, HitChance(mod + 4) x (D + level) - HitChance(mod) x D,
        ///   beats 0;
        /// - otherwise none.
        /// </summary>
        public static DomainPowerChoice DefaultChooseDomainPower(in DomainPowerContext ctx)
        {
            if (ctx.StrengthOpen && ctx.WillMakeMeleeAttacks)
                return DomainPowerChoice.Strength;
            if (ctx.DeathOpen && ctx.DeathTouchValue > ctx.AttackValue)
                return DomainPowerChoice.Death;
            if (ctx.DestructionOpen && ctx.SmiteGain > 0f)
                return DomainPowerChoice.Destruction;
            return DomainPowerChoice.None;
        }

        /// <summary>True for the Roles that keep their distance after a standard action (C8): a Ranged Role or a casting one.</summary>
        public static bool KeepsDistanceRole(in AfterStandardActionContext ctx)
            => ctx.Style == CombatStyle.Ranged || ctx.CastingRole;

        /// <summary>
        /// A prone creature's move wish becomes standing up (PHB p.141-142: a prone creature cannot take ordinary movement).
        /// A threatened prone creature that wants distance stays down instead: standing up provokes (PHB p.141, Table 8-2)
        /// and gains it no distance this turn. So does one that chose at its turn start to stay prone
        /// (AfterStandardActionContext.StayingProne, batch 14 step 13): standing gains it no distance either, and gives up the
        /// +4 AC against ranged attacks (PHB p.311).
        /// </summary>
        public static AfterStandardActionChoice StandFirstIfProne(AfterStandardActionChoice wish, in AfterStandardActionContext ctx)
        {
            if (!ctx.Prone || (wish != AfterStandardActionChoice.Approach && wish != AfterStandardActionChoice.KeepDistance))
                return wish;
            if (wish == AfterStandardActionChoice.KeepDistance && (ctx.Threatened || ctx.StayingProne))
                return AfterStandardActionChoice.Stay;
            return AfterStandardActionChoice.StandUp;
        }

        /// <summary>A ranged weapon in hand that can shoot now (AiAttackGuard.CheckWeapon), or a throwable melee weapon (PHB p.113).</summary>
        public static bool HasUsableRangedWeapon(CharacterController self)
        {
            if (self == null || self.Stats == null)
                return false;
            ItemData weapon = self.GetEquippedMainWeapon();
            if (weapon != null && weapon.WeaponCat == WeaponCategory.Ranged)
                return AiAttackGuard.CheckWeapon(self, AttackIntent.ForMode(AttackMode.Ranged, weapon)).Ok;
            return GameManager.IsThrowableWeapon(weapon, meleeOnly: true);
        }

        /// <summary>
        /// AI choice, not a rule: the weapon fallback (batch 13 step 15, AI-073), run at the AI turn's start and in the NPC
        /// attack prelude (<see cref="EnsureWeapon"/>). By default a creature that holds no weapon it can fight with draws
        /// one through the catalog's draw entry at its RAW cost (AiWeaponFallback: a melee weapon first unless the profile
        /// is Ranged; an archer with an empty quiver draws its melee weapon); a casting profile keeps its move action.
        /// True when it drew a weapon.
        /// </summary>
        public virtual bool TryEnsureWeaponFallback(CharacterController self)
        {
            if (IsCastingProfile)
                return false;
            return AiWeaponFallback.TryDraw(self, preferMelee: CombatStyle != CombatStyle.Ranged);
        }

        /// <summary>The weapon fallback of <paramref name="self"/>'s profile, or the default's for a creature without one.</summary>
        public static bool EnsureWeapon(CharacterController self)
        {
            if (self == null)
                return false;
            return self.aiProfile != null ? self.aiProfile.TryEnsureWeaponFallback(self) : AiWeaponFallback.TryDraw(self, preferMelee: true);
        }

        /// <summary>
        /// AI choice, not a rule: whether a creature with an unused smite (a paladin's Smite Evil, a celestial or fiendish
        /// template smite) declares it before attacking <paramref name="target"/> (CHR-020). The rules (SmiteRules) are
        /// shared with the PC Smite button. <see cref="DefaultShouldDeclareSmite"/>.
        /// </summary>
        public virtual bool ShouldDeclareSmite(CharacterController self, CharacterController target)
            => DefaultShouldDeclareSmite(self, target);

        /// <summary>
        /// The default smite choice, also used for creatures without a profile: smite the first target the creature
        /// believes is of the smitten alignment (SmiteRules.AiBelievesSmiteFoe), never one it does not.
        /// </summary>
        public static bool DefaultShouldDeclareSmite(CharacterController self, CharacterController target)
        {
            if (!SmiteRules.CanDeclare(self, out _, out _))
                return false;
            return SmiteRules.AiBelievesSmiteFoe(self, target);
        }

        /// <summary>
        /// AI choice, not a rule: the bard's bardic music this turn (CHR-020, CHR-026): start a song, concentrate on it,
        /// make a suggestion to a fascinated creature, stop (free, to cast while Inspire Courage lingers), or nothing
        /// (null). The rules (BardicMusicRules) are shared with the PC Bardic Music button. <see cref="DefaultBardicMusicChoice"/>.
        /// </summary>
        public virtual BardicMusicChoice ChooseBardicMusic(CharacterController self, IList<CharacterController> combatants)
            => DefaultBardicMusicChoice(self, combatants);

        /// <summary>
        /// AI choice, not a rule: whether to spend this turn's standard action keeping the caster's concentration spell
        /// going (PHB p.176; ConcentrationRules, decision D2, batch 11 step 16) rather than use it otherwise, which ends the
        /// spell (or starts its tail) at the end of the turn, or at once if it casts (decision D1). The rule is shared with
        /// the PC's Maintain button. <see cref="DefaultShouldMaintainConcentration"/>.
        /// </summary>
        /// <param name="otherSpellLevel">The level of the spell the caster would cast now (AIService.SelectSpell), or -1 for none.</param>
        /// <param name="canAttackNow">The caster can attack a foe without moving (in its weapon's reach or range), or is
        /// grappling and could make a grapple attack instead.</param>
        /// <param name="holdsSummon">The caster keeps a creature summoned by the spell (Summon Swarm).</param>
        public virtual bool ShouldMaintainConcentration(CharacterController self, IList<CharacterController> combatants, int otherSpellLevel, bool canAttackNow, bool holdsSummon)
            => DefaultShouldMaintainConcentration(self, combatants, otherSpellLevel, canAttackNow, holdsSummon);

        /// <summary>
        /// The default choice, also for creatures without a profile: maintain when the spell is worth more than the other
        /// standard action, and always when there is no other (letting it lapse would gain nothing). The spell's worth: 3
        /// when its effect sits on a foe (a foe it holds), 2 when it sits on an ally or keeps a summoned creature, 1 when it
        /// sits on the caster or on no creature (an image, a detection); 1 less when letting it lapse still keeps it 2 rounds
        /// or more (its "+N rounds" tail), but never below 1. The other action's worth: 2 for a spell of 1st level or higher
        /// the AI would cast, 1 for a cantrip or an attack it can make without moving, else 0.
        /// </summary>
        public static bool DefaultShouldMaintainConcentration(CharacterController self, IList<CharacterController> combatants, int otherSpellLevel, bool canAttackNow, bool holdsSummon)
        {
            if (!ConcentrationRules.CanMaintain(self, out _))
                return false;
            ActiveSpellEffect effect = self.Concentration.ConcentratingOn;
            int worth = holdsSummon ? 2 : 1;
            if (effect != null && combatants != null)
            {
                for (int i = 0; i < combatants.Count; i++)
                {
                    CharacterController c = combatants[i];
                    if (c == null || c == self || c.Stats == null || c.IsDead || c.StatusEffectManager == null)
                        continue;
                    if (c.StatusEffectManager.ActiveEffects.Contains(effect))
                        worth = Mathf.Max(worth, TeamUtility.IsEnemy(self, c) ? 3 : 2);
                }
            }
            if (effect != null && ConcentrationRules.TailRounds(effect.Spell, effect.CasterLevel) >= 2)
                worth = Mathf.Max(1, worth - 1);
            int other = otherSpellLevel >= 1 ? 2 : (otherSpellLevel == 0 || canAttackNow) ? 1 : 0;
            return other == 0 || worth > other;
        }

        /// <summary>
        /// The default bardic music choice, also used for creatures without a profile:
        /// - fascinating: a suggestion to a fascinated foe when the bard has it, else concentrate to keep the song up;
        /// - inspiring competence: concentrate;
        /// - singing Inspire Courage: stop (no action) when the bard has a spell to cast, so the song lingers 5 rounds while
        ///   it casts; otherwise keep singing;
        /// - not performing, with a living foe: Fascinate the best foes it can (highest Hit Dice first, up to its count) when
        ///   it can fascinate two, or one while Inspire Courage still lingers or no one else would gain from it; else Inspire
        ///   Courage when no song of its own lingers and it would help two creatures (or the bard alone, when it has no
        ///   spell to cast). The AI never starts Countersong or Inspire Competence (AI-067).
        /// </summary>
        public static BardicMusicChoice DefaultBardicMusicChoice(CharacterController self, IList<CharacterController> combatants)
        {
            if (self == null || self.Stats == null || combatants == null || !BardicMusicRules.HasBardicMusic(self.Stats))
                return null;
            BardicMusicData d = BardicMusicRules.Data(self.Stats);
            if (d == null)
                return null;

            bool anyFoe = false;
            for (int i = 0; i < combatants.Count; i++)
            {
                CharacterController c = combatants[i];
                if (c != null && c.Stats != null && !c.IsDead && !Valuation.TargetNumbers.LiesUnconscious(self, c) && TeamUtility.IsEnemy(self, c))
                {
                    anyFoe = true;
                    break;
                }
            }

            switch (d.ActiveAbility)
            {
                case BardicAbility.Fascinate:
                    for (int i = 0; i < d.FascinatedTargets.Count; i++)
                    {
                        CharacterController t = d.FascinatedTargets[i];
                        if (TeamUtility.IsEnemy(self, t) && BardicMusicRules.SuggestionTargetProblem(self, t) == null)
                            return BardicMusicChoice.Suggest(t);
                    }
                    return BardicMusicRules.CanConcentrate(self, out _) ? BardicMusicChoice.Concentrate() : null;
                case BardicAbility.InspireCompetence:
                    return BardicMusicRules.CanConcentrate(self, out _) ? BardicMusicChoice.Concentrate() : null;
                case BardicAbility.InspireCourage:
                    return anyFoe && BardicMusicRules.HasCastableSpellIgnoringPerformance(self) ? BardicMusicChoice.Stop() : null;
                case BardicAbility.Countersong:
                    return null;
            }
            if (!anyFoe)
                return null;

            bool icLingers = d.LingerRoundsRemaining > 1;
            int icGain = 0;
            for (int i = 0; i < combatants.Count; i++)
            {
                CharacterController c = combatants[i];
                if (BardicMusicRules.IsInspireCourageRecipient(self, c) && !c.Stats.HasInspireCourageBonus)
                    icGain++;
            }

            if (BardicMusicRules.CanStart(self, BardicAbility.Fascinate, out _))
            {
                List<CharacterController> candidates = BardicMusicRules.FascinateCandidates(self, combatants);
                candidates.RemoveAll(c => !TeamUtility.IsEnemy(self, c));
                if (candidates.Count > 0 && (candidates.Count >= 2 || icLingers || icGain <= 1))
                {
                    candidates.Sort((a, b) =>
                    {
                        int hd = Valuation.TargetNumbers.HitDiceOf(self, b).CompareTo(Valuation.TargetNumbers.HitDiceOf(self, a));
                        return hd != 0 ? hd : Knowledge.KnownPlace.Distance(self, a, chebyshev: false).CompareTo(Knowledge.KnownPlace.Distance(self, b, chebyshev: false));
                    });
                    int cap = d.FascinateTargetCount;
                    if (candidates.Count > cap)
                        candidates.RemoveRange(cap, candidates.Count - cap);
                    return BardicMusicChoice.Start(BardicAbility.Fascinate, candidates);
                }
            }

            if (!icLingers && BardicMusicRules.CanStart(self, BardicAbility.InspireCourage, out _)
                && (icGain >= 2 || (icGain >= 1 && !BardicMusicRules.HasCastableSpellIgnoringPerformance(self))))
                return BardicMusicChoice.Start(BardicAbility.InspireCourage, null);
            return null;
        }

        /// <summary>
        /// AI choice, not a rule: whether a paladin lays on hands this turn, and on whom (CHR-020). The rules
        /// (LayOnHandsRules) are shared with the PC Lay on Hands button. Null for no lay on hands.
        /// <see cref="DefaultLayOnHandsTarget"/>.
        /// </summary>
        public virtual CharacterController ChooseLayOnHandsTarget(CharacterController self, System.Collections.Generic.IList<CharacterController> combatants)
            => DefaultLayOnHandsTarget(self, combatants);

        /// <summary>
        /// The default lay on hands choice: heal the most hurt creature within touch, itself or an ally, once it is at half
        /// its hit points or less (dying included); else, when no one needs healing, touch an undead foe within reach that
        /// the remaining pool reduces to 0 hit points (destroyed once CRE-051 is fixed; until then it is disabled at 0).
        /// Otherwise null (the creature fights as usual).
        /// </summary>
        public static CharacterController DefaultLayOnHandsTarget(CharacterController self, System.Collections.Generic.IList<CharacterController> combatants)
        {
            if (self == null || self.Stats == null || combatants == null)
                return null;
            if (!LayOnHandsRules.CanUse(self, out _))
                return null;

            int pool = LayOnHandsRules.RemainingPool(self.Stats);
            CharacterController healPick = null;
            float healPickFraction = float.MaxValue;
            CharacterController harmPick = null;
            for (int i = 0; i < combatants.Count; i++)
            {
                CharacterController c = combatants[i];
                if (c == null || c.Stats == null || c.Stats.IsDead)
                    continue;
                // It touches whom it sees (batch 17 step 18).
                if (!Knowledge.KnownPlace.IsSeen(self, c) || !LayOnHandsRules.IsValidTarget(self, c, out bool harms, out _))
                    continue;
                if (harms)
                {
                    if (harmPick == null && TeamUtility.IsEnemy(self, c) && Valuation.TargetNumbers.CurrentHitPoints(self, c) <= pool)
                        harmPick = c;
                    continue;
                }
                if (c != self && !TeamUtility.IsAlly(self, c))
                    continue;
                int max = Mathf.Max(1, Valuation.TargetNumbers.MaxHitPoints(self, c));
                float fraction = (float)Valuation.TargetNumbers.CurrentHitPoints(self, c) / max;
                if (fraction > 0.5f)
                    continue;
                if (fraction < healPickFraction)
                {
                    healPick = c;
                    healPickFraction = fraction;
                }
            }
            return healPick ?? harmPick;
        }

        /// <summary>
        /// AI choice, not a rule: whether a cleric or paladin turns undead this turn (design choice C6, batch 13 step 16).
        /// The rules (the turn-undead executor, D9) are the PC Turn Undead button's. <see cref="DefaultShouldTurnUndead"/>.
        /// </summary>
        public virtual bool ShouldTurnUndead(CharacterController self) => DefaultShouldTurnUndead(self);

        /// <summary>
        /// The default turn undead choice (C6): turn when the creature may turn now, the nearest undead within 60 ft with
        /// line of effect that the turning would take first (already turned undead skipped, as the AI skips them, D9), as far as it
        /// knows (<see cref="UndeadToTurn"/>), is hostile, and its best turning check (a natural 20 + Cha, +2 with 5 ranks in Knowledge (religion), PHB p.159
        /// Table 8-9) could affect it. An evil cleric does not turn: under RAW it rebukes (PHB p.159-160), which is not
        /// built yet (CMB-026), so the AI leaves its positive-energy turning alone (an AI choice; the rule is unchanged).
        /// </summary>
        public static bool DefaultShouldTurnUndead(CharacterController self)
        {
            GameManager gm = GameManager.Instance;
            if (self == null || self.Stats == null || gm == null || !gm.CanUseTurnUndead(self, out _))
                return false;
            if (self.Stats.GetClassLevel("Cleric") > 0 && AlignmentHelper.IsEvil(self.Stats.CharacterAlignment))
                return false;
            CharacterController nearest = null;
            int nearestDistance = Knowledge.KnownPlace.NoIdea, nearestHitDice = 0;
            foreach (CharacterController undead in UndeadToTurn(self, gm))
            {
                if (Valuation.TargetNumbers.HeldByTurning(self, undead))
                    continue;
                // Nearest first, ties to the lower Hit Dice, as the turning takes them; both as far as it knows them.
                int d = Knowledge.KnownPlace.Distance(self, undead, chebyshev: false);
                int hitDice = Valuation.TargetNumbers.HitDiceOf(self, undead);
                if (nearest != null && (d > nearestDistance || (d == nearestDistance && hitDice >= nearestHitDice)))
                    continue;
                nearest = undead;
                nearestDistance = d;
                nearestHitDice = hitDice;
            }
            // The turning takes the nearest first, whatever its side (PHB p.159): no turning that would start on an ally.
            if (nearest == null || !TeamUtility.IsEnemy(self, nearest))
                return false;
            int bestCheck = 20 + self.Stats.CHAMod + GameManager.TurningCheckBonusAgainstUndead(self);
            int best = GameManager.ComputeTurnUndeadMaxHitDice(bestCheck, GameManager.GetTurnUndeadEffectiveLevel(self));
            return nearestHitDice <= best;
        }

        /// <summary>
        /// The undead that <paramref name="self"/> takes its turning to reach (batch 17 step 19): of those it sees the rule's own
        /// candidates (GameManager.GetTurnUndeadCandidates), and a creature out of sight that looked undead while it is believed to be
        /// within 60 ft. and in line of effect. The turning itself keeps the rule, wherever they are.
        /// </summary>
        private static List<CharacterController> UndeadToTurn(CharacterController self, GameManager gm)
        {
            List<CharacterController> known = Knowledge.KnowledgeService.KnownTo(self);
            List<CharacterController> undead = gm.GetTurnUndeadCandidates(self, out _);
            undead.RemoveAll(c => !known.Contains(c) || !Knowledge.KnownPlace.IsSeen(self, c));
            for (int i = 0; i < known.Count; i++)
                if (known[i] != self && !Knowledge.KnownPlace.IsSeen(self, known[i])
                    && Knowledge.KnowledgeService.ViewOf(self, known[i]).Has(Knowledge.FactKey.CreatureType, "Undead")
                    && Knowledge.KnownPlace.Distance(self, known[i], chebyshev: false) <= GameManager.TurnUndeadRangeSquares
                    && Knowledge.KnownPlace.TrySpace(self, known[i], out CreatureLineOfEffect.Space there)
                    && CreatureLineOfEffect.HasLineOfEffect(CreatureLineOfEffect.Space.Of(self), there))
                    undead.Add(known[i]);
            return undead;
        }

        /// <summary>
        /// AI choice, not a rule: whether a barbarian rages at the start of its turn (design choice C6, AI-079). The rules
        /// (RageActionExecutor, D10: no action, only on its own turn) are the PC Rage button's. <see cref="DefaultShouldRage"/>.
        /// </summary>
        public virtual bool ShouldRage(CharacterController self, IList<CharacterController> combatants) => DefaultShouldRage(self, combatants);

        /// <summary>
        /// The default rage choice (C6): rage when it may and an able foe is within its melee reach (the melee weapon in
        /// hand, else natural reach; a ranged weapon's range does not count), or within charge range (twice its speed,
        /// PHB p.154), measured as every distance on the grid is (PHB p.147).
        /// </summary>
        public static bool DefaultShouldRage(CharacterController self, IList<CharacterController> combatants)
        {
            if (self == null || self.Stats == null || combatants == null)
                return false;
            ActionDefinition rage = ActionCatalog.Get(ActionIds.Rage);
            if (rage == null || rage.Executor == null || !rage.Executor.CanStart(self).Ok)
                return false;
            int chargeSquares = 2 * Mathf.Max(0, self.Stats.MoveRange);
            for (int i = 0; i < combatants.Count; i++)
            {
                CharacterController foe = combatants[i];
                if (foe == null || foe == self || foe.Stats == null || foe.Stats.IsDead || Valuation.TargetNumbers.LiesUnconscious(self, foe) || !TeamUtility.IsEnemy(self, foe))
                    continue;
                if ((Knowledge.KnownPlace.IsSeen(self, foe) && AttackLegality.IsInReachOrRange(self, foe, DirectAttackKind.Charge, null, out _))
                    || Knowledge.KnownPlace.Distance(self, foe, chebyshev: false) <= chargeSquares)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// AI choice, not a rule: whether a druid takes a wild shape this turn, and which form (CHR-020). The rules
        /// (WildShapeRules) are shared with the PC Wild Shape button. Null for no wild shape. <see cref="DefaultWildShapeForm"/>.
        /// </summary>
        public virtual NPCDefinition ChooseWildShapeForm(CharacterController self, System.Collections.Generic.IList<CharacterController> combatants)
            => DefaultWildShapeForm(self, combatants);

        /// <summary>
        /// The default wild shape choice, also used for creatures without a profile: the available form with the best
        /// expected melee damage per full attack against the nearest foe's AC (each natural attack at the druid's base
        /// attack bonus with the form's Strength and size, a secondary attack at -5), taken when it beats the druid's
        /// own weapon attacks, and only while the druid has no castable spell left or a foe already stands next to it (a
        /// caster keeps casting while it can). Null otherwise, or when no foe is left.
        /// </summary>
        public static NPCDefinition DefaultWildShapeForm(CharacterController self, System.Collections.Generic.IList<CharacterController> combatants)
        {
            if (self == null || self.Stats == null || combatants == null)
                return null;
            if (!WildShapeRules.CanAssume(self, out _))
                return null;

            CharacterController nearest = null;
            int nearestDistance = int.MaxValue;
            for (int i = 0; i < combatants.Count; i++)
            {
                CharacterController c = combatants[i];
                // A dying, unconscious or dead foe is no threat (CHR-031); distance is footprint to footprint, so a
                // Large foe touching the druid counts as adjacent.
                if (c == null || c == self || c.Stats == null || c.IsDead || Valuation.TargetNumbers.LiesUnconscious(self, c) || !TeamUtility.IsEnemy(self, c))
                    continue;
                int d = Knowledge.KnownPlace.Distance(self, c, chebyshev: false);
                if (d < nearestDistance)
                {
                    nearest = c;
                    nearestDistance = d;
                }
            }
            if (nearest == null)
                return null;

            SpellcastingComponent spells = self.Spellcasting;
            bool canStillCast = spells != null && spells.CanCastSpells && spells.HasAnyCastablePreparedSpell();
            if (canStillCast && nearestDistance > 1)
                return null;

            int targetAC = Valuation.TargetNumbers.ArmorClassOf(self, nearest);
            float own = ExpectedWeaponDamage(self.Stats, targetAC);
            NPCDefinition best = null;
            float bestScore = own;
            System.Collections.Generic.List<NPCDefinition> forms = WildShapeRules.GetAvailableForms(self.Stats);
            for (int i = 0; i < forms.Count; i++)
            {
                float score = ExpectedFormDamage(self.Stats, forms[i], targetAC);
                if (score > bestScore)
                {
                    best = forms[i];
                    bestScore = score;
                }
            }
            return best;
        }

        /// <summary>Expected damage of a full attack in <paramref name="form"/> (AI estimate; see DefaultWildShapeForm).</summary>
        public static float ExpectedFormDamage(CharacterStats stats, NPCDefinition form, int targetAC)
        {
            if (stats == null || form == null || form.NaturalAttacks == null)
                return 0f;
            int strMod = CharacterStats.GetAbilityModifier(form.STR);
            int baseBonus = stats.BaseAttackBonus + strMod + form.SizeCategory.GetAttackAndAcModifier();
            float total = 0f;
            for (int i = 0; i < form.NaturalAttacks.Count; i++)
            {
                NaturalAttackDefinition a = form.NaturalAttacks[i];
                if (a == null)
                    continue;
                int bonus = baseBonus + (a.IsPrimary ? 0 : -5);
                float average = Mathf.Max(1f, Mathf.Max(1, a.DamageCount) * (a.DamageDice + 1) / 2f + a.GetDamageBonus(strMod));
                total += Mathf.Max(1, a.Count) * HitChance(bonus, targetAC) * average;
            }
            return total;
        }

        /// <summary>Expected damage of the creature's own full attack with its current weapon (AI estimate).</summary>
        public static float ExpectedWeaponDamage(CharacterStats stats, int targetAC)
        {
            if (stats == null)
                return 0f;
            int bab = stats.BaseAttackBonus;
            // The attack adds Dexterity without a Strength score (MM p.312; CRE-044); the damage keeps Strength.
            int bonus = bab + stats.MeleeAttackAbilityModifier + stats.SizeModifier;
            float average = Mathf.Max(1f, Mathf.Max(1, stats.BaseDamageCount) * (stats.BaseDamageDice + 1) / 2f + stats.STRMod + stats.BonusDamage);
            float total = 0f;
            for (int step = 0; step == 0 || bab - 5 * step >= 1; step++)
                total += HitChance(bonus - 5 * step, targetAC) * average;
            return total;
        }

        /// <summary>
        /// AI choice, not a rule: whether a monk declares a flurry of blows before its melee sequence (CHR-003). The rules
        /// (CharacterController.CanUseFlurryOfBlows) are shared with the PC Flurry button. <see cref="DefaultShouldUseFlurryOfBlows"/>.
        /// </summary>
        public virtual bool ShouldUseFlurryOfBlows(CharacterController self, CharacterController target)
            => DefaultShouldUseFlurryOfBlows(self, target);

        /// <summary>
        /// The default flurry choice, also used for creatures without a profile: flurry when the flurry's expected hits
        /// against the target's AC (each step at the flurry penalty, PHB p.40) beat those of the plain iterative attacks,
        /// which is nearly always while a hit needs less than a natural 20. Damage per hit is taken as equal.
        /// </summary>
        public static bool DefaultShouldUseFlurryOfBlows(CharacterController self, CharacterController target)
        {
            if (self == null || self.Stats == null || target == null || target.Stats == null)
                return false;
            if (!self.CanUseFlurryOfBlows(out _))
                return false;

            ItemData weapon = self.GetEquippedMainWeapon();
            // Every per-attack term except the BAB step (ability, size, feats, effects, conditions).
            int otherTerms = self.BuildAttackBonus(Knowledge.KnownPlace.InView(self, target), weapon, false, null, false, 0, 0,
                CharacterController.IsWeaponTwoHanded(weapon)).Total;
            int targetAC = Valuation.TargetNumbers.ArmorClassOf(self, target);
            int penalty = self.Stats.FlurryOfBlowsAttackPenalty;

            float flurryHits = 0f;
            foreach (int bab in self.Stats.GetFlurryOfBlowsBaseAttackBonuses())
                flurryHits += HitChance(bab + penalty + otherTerms, targetAC);

            float plainHits = 0f;
            // The plain ladder (CMB-044), not the controller's current steps, which are the flurry's while flurrying.
            foreach (int bab in CharacterCombatStats.GetBaseAttackLadder(self.Stats.BaseAttackBonus))
                plainHits += HitChance(bab + otherTerms, targetAC);

            return flurryHits > plainHits;
        }

        /// <summary>
        /// The Rapid Shot choice of the attack entries' AiModeValuation (AI-055, owner decision Q2, 2026-10-23; batch 13
        /// step 6, design choice C2): an interim rule, replaced by batch 22's evaluator. Every creature uses it through the
        /// catalog (AttackIntent.ForAI); the profile hook it had is gone (no profile overrode it). The rules
        /// (CharacterController.CanDeclareRapidShot, the declaration before the first attack, D9) are the PC toggle's. Declare it
        /// when it may be declared now (the feat, no attack made yet, the full-round action free) and the expected hits of the
        /// turn's shots with it (one extra shot at the highest bonus, -2 on every shot, PHB p.99) beat those without it.
        /// Damage per hit is taken as equal; Haste's extra shot is in both. A thrown weapon (a javelin, or a dagger the NPC
        /// throws, PHB p.113) counts only the throws it can make this turn: the one in hand, then the like ones it carries
        /// only with Quick Draw (each next thrown weapon is a draw, PHB p.98; batch 13 step 15, D8), else a like throwable
        /// weapon in its other hand.
        /// </summary>
        public static bool DefaultShouldUseRapidShot(CharacterController self, CharacterController target, ItemData weapon)
        {
            if (self == null || self.Stats == null || target == null || target.Stats == null || weapon == null)
                return false;
            if (!self.CanDeclareRapidShot(weapon, true, out _))
                return false;

            int otherTerms = self.BuildAttackBonus(Knowledge.KnownPlace.InView(self, target), weapon, true, null, false, 0, 0,
                CharacterController.IsWeaponTwoHanded(weapon)).Total;
            int targetAC = Valuation.TargetNumbers.ArmorClassOf(self, target);
            System.Collections.Generic.List<int> ladder = CharacterCombatStats.GetBaseAttackLadder(self.Stats.BaseAttackBonus);
            if (ladder.Count == 0)
                return false;

            int shots = ThrowsAvailable(self, weapon);
            float plain = 0f;
            float rapid = 0f;
            var rapidLadder = new System.Collections.Generic.List<int> { ladder[0] };
            rapidLadder.AddRange(ladder);
            for (int i = 0; i < ladder.Count && i < shots; i++)
                plain += HitChance(ladder[i] + otherTerms, targetAC);
            for (int i = 0; i < rapidLadder.Count && i < shots; i++)
                rapid += HitChance(rapidLadder[i] + otherTerms + RapidShotPenalty, targetAC);
            return rapid > plain;
        }

        /// <summary>
        /// The throws <paramref name="weapon"/> allows this turn: unlimited for a projectile weapon; for a thrown one the
        /// weapon in hand plus, with Quick Draw, the like throwable weapons carried (the post-attack free draw's pick,
        /// GameManager.TryEquipNextThrowableWeapon, PHB p.98); without it, plus a like throwable weapon in the other hand
        /// (the hand empties after each throw and the attack sequence stops, batch 13 step 15, D8).
        /// </summary>
        private static int ThrowsAvailable(CharacterController self, ItemData weapon)
        {
            if (!GameManager.IsThrowableWeapon(weapon))
                return int.MaxValue;
            int count = 1;
            Inventory inv = self.InventoryComp != null ? self.InventoryComp.CharacterInventory : null;
            if (!EquipmentActionRules.HasQuickDraw(self))
            {
                ItemData other = inv == null ? null : ReferenceEquals(inv.RightHandSlot, weapon) ? inv.LeftHandSlot : inv.RightHandSlot;
                return GameManager.IsThrowableWeapon(other) && other.WeaponCat == weapon.WeaponCat ? count + 1 : count;
            }
            if (inv != null && inv.GeneralSlots != null)
                foreach (ItemData item in inv.GeneralSlots)
                    if (GameManager.IsThrowableWeapon(item) && item.WeaponCat == weapon.WeaponCat)
                        count++;
            return count;
        }

        private const int RapidShotPenalty = -2; // PHB p.99

        /// <summary>
        /// The two-weapon choice of the attack entries' AiModeValuation (AI-055, owner decision Q2, 2026-10-23; batch 13 step
        /// 6, design choice C2): an interim rule, replaced by batch 22's evaluator, read through the catalog by
        /// AttackIntent.ForAI for every creature. The rules (the off-hand steps of GameManager.RunAttackSequence,
        /// CharacterController.GetDualWieldPenalties, GetOffHandAttackCount) are the PC Off-Hand button's. Fight with
        /// two weapons when it holds one in each hand (CanDualWield; a shield bash only with Improved Shield Bash, since the
        /// lost shield AC is a cost it cannot weigh), the turn can still become a full attack (PHB p.143:
        /// the off-hand attack needs the full attack action), no flurry is declared, and the expected damage of the turn's
        /// attacks with both weapons (each main-hand step at the main-hand penalty, each off-hand step at the off-hand
        /// penalty with half the Strength bonus, PHB p.160, p.134) beats that of the main-hand attacks alone.
        /// </summary>
        public static bool DefaultShouldUseTwoWeaponFighting(CharacterController self, CharacterController target)
        {
            if (self == null || self.Stats == null || target == null || target.Stats == null)
                return false;
            if (!self.CanDualWield() || self.IsUsingFlurryOfBlows || !self.CanStillReachFullAttack())
                return false;
            if (self.ProgressiveAttackPool.HasStartedAttacking)
                return false;
            // A shield bash in the off hand costs the shield's AC until the next turn (PHB p.125) unless Improved Shield Bash
            // keeps it (PHB p.96): a defensive cost this damage-only stopgap cannot weigh, so it does not bash.
            if (self.IsDualWieldOffHandShieldBash() && !FeatManager.HasImprovedShieldBash(self.Stats))
                return false;
            ItemData main = self.GetDualWieldMainWeapon();
            ItemData off = self.GetDualWieldOffHandWeapon();
            int offCount = self.GetOffHandAttackCount();
            if (main == null || off == null || offCount <= 0)
                return false;

            var (mainPenalty, offPenalty, _) = self.GetDualWieldPenalties();
            int mainTerms = self.BuildAttackBonus(Knowledge.KnownPlace.InView(self, target), main, false, null, false, 0, 0, false).Total;
            int offTerms = self.BuildAttackBonus(Knowledge.KnownPlace.InView(self, target), off, false, null, false, 0, 0, false).Total;
            float mainDamage = AverageWeaponDamage(self, main, offHand: false);
            // In the two-weapon turn the main weapon is in one hand: no 1-1/2 times Strength for a one-handed weapon held
            // with the off hand empty (a spiked gauntlet in the off hand; PHB p.160, CMB-312).
            float mainDamageTwoWeapons = DND35.AI.Valuation.AttackValue.AverageWeaponDamage(self, main, offHand: false, twoWeaponTurn: true);
            float offDamage = AverageWeaponDamage(self, off, offHand: true);
            int targetAC = Valuation.TargetNumbers.ArmorClassOf(self, target);
            int bab = self.Stats.BaseAttackBonus;

            float plain = 0f;
            float twoWeapons = 0f;
            foreach (int step in CharacterCombatStats.GetBaseAttackLadder(bab))
            {
                plain += HitChance(step + mainTerms, targetAC) * mainDamage;
                twoWeapons += HitChance(step + mainTerms + mainPenalty, targetAC) * mainDamageTwoWeapons;
            }
            for (int i = 0; i < offCount; i++)
                twoWeapons += HitChance(self.GetOffHandAttackBAB(i) + offTerms + offPenalty, targetAC) * offDamage;
            return twoWeapons > plain;
        }

        /// <summary>The average damage of one hit with <paramref name="weapon"/> (dice at the wielder's size, the Strength share, its flat bonus): an AI estimate
        /// (<see cref="DND35.AI.Valuation.AttackValue.AverageWeaponDamage"/>, batch 14 step 2).</summary>
        private static float AverageWeaponDamage(CharacterController self, ItemData weapon, bool offHand)
            => DND35.AI.Valuation.AttackValue.AverageWeaponDamage(self, weapon, offHand);

        // d20 + modifier against AC: a natural 1 misses and a natural 20 hits (PHB p.134); AttackValue.HitChance (batch 14 step 2).
        private static float HitChance(int attackModifier, int targetAC)
            => DND35.AI.Valuation.AttackValue.HitChance(attackModifier, targetAC);

        public virtual bool ShouldInitiateGrapple(CharacterController self, CharacterController target)
        {
            if (self == null || target == null || target.Stats == null)
                return false;

            if (self.Stats != null && self.Stats.HasImprovedGrab)
                return false;

            if (GrappleBehavior == GrappleBehavior.Avoid || GrappleBehavior == GrappleBehavior.EscapeOnly)
                return false;

            if (GrappleBehavior == GrappleBehavior.Aggressive)
                return true;

            if (GrappleBehavior == GrappleBehavior.Maintain)
                return self.IsGrappling();

            // InitiateWhenSafe
            return self.Stats != null && self.Stats.STRMod >= Valuation.TargetNumbers.StrengthModifierOf(self, target);
        }

        /// <summary>
        /// AI choice after an Improved Grab trigger hit (MM p.310; owner ruling 2026-10-11, CMB-148): grapple normally
        /// (false) or hold with the body part that hit (true: -20 on grapple checks, the free one included, but not
        /// grappled, so it keeps threatening and attacking others). <see cref="DefaultShouldHoldWithImprovedGrab"/>.
        /// </summary>
        public virtual bool ShouldHoldWithImprovedGrab(CharacterController self, CharacterController target, IList<CharacterController> allCharacters)
            => DefaultShouldHoldWithImprovedGrab(self, target, allCharacters);

        /// <summary>
        /// The default hold choice, also used for creatures without a profile: hold only while another able enemy is
        /// within the creature's reach (the hold's point is to keep fighting it) and the -20 still leaves the free grapple
        /// check at least even odds (its modifier -20 at least the target's).
        /// </summary>
        public static bool DefaultShouldHoldWithImprovedGrab(CharacterController self, CharacterController target, IList<CharacterController> allCharacters)
        {
            if (self == null || target == null || self.Stats == null || target.Stats == null || allCharacters == null)
                return false;

            if (self.GetGrappleModifier() + CharacterController.ImprovedGrabHoldGrappleCheckPenalty < Valuation.TargetNumbers.GrappleModifierOf(self, target))
                return false;

            return HasOtherEnemyInReach(self, target, allCharacters);
        }

        /// <summary>True when an able enemy of <paramref name="self"/> other than <paramref name="excluded"/>, one that it sees, is within its reach.</summary>
        public static bool HasOtherEnemyInReach(CharacterController self, CharacterController excluded, IList<CharacterController> allCharacters)
        {
            if (self == null || allCharacters == null)
                return false;

            allCharacters = Knowledge.KnowledgeService.SeenOf(self, allCharacters);
            for (int i = 0; i < allCharacters.Count; i++)
            {
                CharacterController other = allCharacters[i];
                if (other == null || other == self || other == excluded || other.Stats == null || other.Stats.IsDead || other.IsUnconscious)
                    continue;
                if (!TeamUtility.IsEnemy(self, other))
                    continue;
                if (self.IsTargetInCurrentWeaponRange(other))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Validates whether trip is meaningful against the current target: it is standing, and, when
        /// <paramref name="self"/> is given, the shared trip legality allows it (size, swarm, incorporeal;
        /// CharacterController.CanTrip, PHB p.158, CMB-079).
        /// </summary>
        protected virtual bool IsValidTripTarget(CharacterController target, CharacterController self = null)
        {
            if (target == null)
            {
                Debug.LogWarning("[AI Validation] Trip target is null.");
                return false;
            }

            if (Valuation.TargetNumbers.Suffers(self, target, CombatConditionType.Prone))
            {
                Debug.Log($"[AI Validation] Cannot trip {target.Stats?.CharacterName ?? "Unknown"} - target is already prone.");
                return false;
            }

            if (self != null && !self.CanTrip(target, out string reason))
            {
                Debug.Log($"[AI Validation] Cannot trip {target.Stats?.CharacterName ?? "Unknown"} - {reason}.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// Lowest chance of winning the opposed check at which an AI-run creature trips back after a failed
        /// trip against it (PHB p.158, CMB-079). A failed counter-trip costs nothing by RAW, so the AI declines
        /// only a clearly bad one: about 1 in 10 or worse, a check some 10 or more points weaker.
        /// </summary>
        public const float CounterTripMinimumWinChance = 0.10f;

        /// <summary>
        /// The defender's choice after a failed trip against <paramref name="self"/> (PHB p.158): whether this
        /// AI-run creature tries to trip <paramref name="tripper"/> back. Asked by AIService.ShouldCounterTrip
        /// only when the rule allows it (CharacterController.CanCounterTrip). The default is
        /// <see cref="DefaultShouldCounterTrip"/>; a profile may override it.
        /// </summary>
        public virtual bool ShouldCounterTrip(CharacterController self, CharacterController tripper)
        {
            return DefaultShouldCounterTrip(self, tripper);
        }

        /// <summary>
        /// Default counter-trip choice (CMB-079; owner direction 2026-10-07: counter-trip unless it is clearly
        /// bad). Declines against an ally (TeamUtility.IsAlly: a tripper on this creature's own side, such as a
        /// confused or charmed companion; the rule lets any defender react, so the side is this choice's
        /// concern, owner ruling 2026-10-08, CMB-136); when the reaction would end this creature's invisibility
        /// or Sanctuary (it counts as an attack); or when its chance to win the opposed check is below
        /// <see cref="CounterTripMinimumWinChance"/> (CharacterController.EstimateOpposedCheckWinChance with
        /// the counter-trip modifiers); otherwise trips back.
        /// </summary>
        public static bool DefaultShouldCounterTrip(CharacterController self, CharacterController tripper)
        {
            if (self == null || tripper == null || self.Stats == null || tripper.Stats == null)
                return false;

            if (TeamUtility.IsAlly(self, tripper))
                return false;

            if (self.AttackEndsInvisibility || self.Stats.SanctuaryActive)
                return false;

            float chance = CharacterController.EstimateOpposedCheckWinChance(
                self.GetTripAttackerCheckModifier(),
                Valuation.TargetNumbers.TripResistModifier(self, tripper));
            return chance >= CounterTripMinimumWinChance;
        }

        /// <summary>
        /// Validates whether target currently has a disarmable held item, as <paramref name="self"/> knows (null: the truth).
        /// </summary>
        protected virtual bool IsValidDisarmTarget(CharacterController target, CharacterController self = null)
        {
            if (target == null)
            {
                Debug.LogWarning("[AI Validation] Disarm target is null.");
                return false;
            }

            bool hasDisarmable = Valuation.TargetNumbers.HoldsDisarmableItem(self, target);
            if (!hasDisarmable)
            {
                Debug.Log($"[AI Validation] Cannot disarm {target.Stats?.CharacterName ?? "Unknown"} - no disarmable held weapon.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// Validates whether target currently has a sunderable item equipped, as <paramref name="self"/> knows (null: the truth).
        /// </summary>
        protected virtual bool IsValidSunderTarget(CharacterController target, CharacterController self = null)
        {
            if (target == null)
            {
                Debug.LogWarning("[AI Validation] Sunder target is null.");
                return false;
            }

            bool hasSunderable = Valuation.TargetNumbers.WearsSunderableItem(self, target);
            if (!hasSunderable)
            {
                Debug.Log($"[AI Validation] Cannot sunder {target.Stats?.CharacterName ?? "Unknown"} - no sunderable equipment.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// Shared bull rush legality (size, swarm, incorporeal, grappling, adjacency; PHB p.154),
        /// the same check the PC wrapper uses (CharacterController.CanBullRush, CMB-102).
        /// </summary>
        protected virtual bool IsValidBullRushTarget(CharacterController target, CharacterController self)
        {
            return self != null && self.CanBullRush(target, false, out _);
        }

        /// <summary>
        /// After a successful bull rush (PHB p.154): stay and push the defender 5 ft (follow false,
        /// return 1), or move with it and push 1 to <paramref name="maxIfFollowing"/> squares (follow
        /// true). Asked by AIService.ChooseBullRushPush for a non-controllable attacker; the PC
        /// prompt makes the same choice (CMB-098). The default follows for the maximum.
        /// </summary>
        public virtual int ChooseBullRushPush(CharacterController self, CharacterController target, int maxIfFollowing, out bool follow)
        {
            follow = true;
            return Mathf.Max(1, maxIfFollowing);
        }

        // ── Maneuver choices (batch 12 step 19, AiManeuverDecider; CMB-098, D10, D15). AI stopgaps until the batch 13
        //    catalog: each answers one choice the rules leave to the creature, never a rule. ──

        /// <summary>
        /// The item a disarm or sunder by this creature aims at (the attacker chooses, PHB p.155, p.158; D15): a slot of
        /// the target's disarmable held items or sunderable items, or null when it has none. <see cref="DefaultChooseManeuverItem"/>.
        /// </summary>
        public virtual EquipSlot? ChooseManeuverItem(CharacterController self, CharacterController target, SpecialAttackType type)
            => DefaultChooseManeuverItem(self, target, type);

        /// <summary>
        /// The default item choice: the item whose loss costs the target most, by a fixed score (AI stopgap): a weapon first
        /// (100, plus 10 per enhancement point, plus its average damage die), then a shield (50 plus 10 per enhancement
        /// point), then armor (20 plus 10 per enhancement point); any other held item 10 plus 10 per enhancement point. The
        /// first listed wins a tie. An enhancement counts when <paramref name="self"/> knows of it (TargetNumbers.EnhancementOf).
        /// </summary>
        public static EquipSlot? DefaultChooseManeuverItem(CharacterController self, CharacterController target, SpecialAttackType type)
        {
            if (target == null)
                return null;

            EquipSlot? best = null;
            float bestScore = float.NegativeInfinity;
            if (type == SpecialAttackType.Sunder)
            {
                List<SunderableItemOption> options = target.GetSunderableItemOptions();
                for (int i = 0; i < options.Count; i++)
                {
                    float score = ScoreManeuverItem(options[i].Item, options[i].Kind == SunderTargetKind.Shield, options[i].Kind == SunderTargetKind.Armor, Valuation.TargetNumbers.EnhancementOf(self, target, options[i].Item));
                    if (score > bestScore) { bestScore = score; best = options[i].Slot; }
                }
                return best;
            }

            List<DisarmableHeldItemOption> held = target.GetDisarmableHeldItemOptions();
            for (int i = 0; i < held.Count; i++)
            {
                ItemData item = held[i].HeldItem;
                float score = ScoreManeuverItem(item, item != null && item.Type == ItemType.Shield, false, Valuation.TargetNumbers.EnhancementOf(self, target, item));
                if (score > bestScore) { bestScore = score; best = held[i].HandSlot; }
            }
            return best;
        }

        private static float ScoreManeuverItem(ItemData item, bool shield, bool armor, int enhancementBonus)
        {
            if (item == null)
                return 0f;
            float enhancement = 10f * enhancementBonus;
            if (item.IsWeapon)
                return 100f + enhancement + item.DamageCount * (item.DamageDice + 1) * 0.5f;
            if (shield)
                return 50f + enhancement;
            if (armor)
                return 20f + enhancement;
            return 10f + enhancement;
        }

        /// <summary>
        /// Where this creature takes the grapple after a won move check (PHB p.156; CMB-103): one of the destinations of
        /// <paramref name="paths"/>, or null to stay. <see cref="DefaultChooseGrappleMoveDestination"/>.
        /// </summary>
        public virtual Vector2Int? ChooseGrappleMoveDestination(CharacterController self, IReadOnlyDictionary<Vector2Int, List<Vector2Int>> paths,
            IList<CharacterController> opponents, IList<CharacterController> allCharacters)
            => DefaultChooseGrappleMoveDestination(self, paths, opponents, allCharacters);

        /// <summary>
        /// The default grapple move (AI stopgap): the destination where the fewest enemies outside the grapple threaten the
        /// grappler, then the path that provokes the fewest attacks of opportunity from those third parties (the move provokes
        /// from them, CMB-152; ThreatSystem.AnalyzePathForAoOs), then the one nearest to an able ally of the grappler (to
        /// bring the held foe to its friends), then the shortest path, then the lowest square (x, then y), so the choice is
        /// deterministic. The current square is scored the same way (no path, so no AoO): when it is at least as good as the
        /// best destination the grappler stays (null).
        /// </summary>
        public static Vector2Int? DefaultChooseGrappleMoveDestination(CharacterController self, IReadOnlyDictionary<Vector2Int, List<Vector2Int>> paths,
            IList<CharacterController> opponents, IList<CharacterController> allCharacters)
        {
            if (self == null || paths == null || paths.Count == 0)
                return null;

            // Whom it does not see it cannot place, so nobody unseen threatens a square in this choice.
            allCharacters = Knowledge.KnowledgeService.SeenOf(self, allCharacters);
            var all = new List<CharacterController>(allCharacters);
            if (opponents != null)
                all.RemoveAll(c => opponents.Contains(c));

            var excluded = opponents != null ? new List<CharacterController>(opponents) : new List<CharacterController>();
            Vector2Int? best = null;
            int bestThreats = int.MaxValue, bestAoOs = int.MaxValue, bestAlly = int.MaxValue, bestLength = int.MaxValue;
            foreach (KeyValuePair<Vector2Int, List<Vector2Int>> kv in paths)
            {
                int threats = ThreatSystem.GetThreateningEnemies(kv.Key, self, all).Count;
                int aoos = kv.Value != null && kv.Value.Count > 0
                    ? ThreatSystem.AnalyzePathForAoOs(self, kv.Value, all, excludedThreateners: excluded).Count
                    : 0;
                int ally = NearestAllyDistance(self, kv.Key, allCharacters);
                int length = kv.Value != null ? kv.Value.Count : int.MaxValue;
                if (IsBetterMoveSquare(threats, aoos, ally, length, kv.Key, bestThreats, bestAoOs, bestAlly, bestLength, best))
                {
                    best = kv.Key;
                    bestThreats = threats;
                    bestAoOs = aoos;
                    bestAlly = ally;
                    bestLength = length;
                }
            }
            if (!best.HasValue)
                return null;

            // Stay when the current square is at least as good (by threats, then the ally distance; staying provokes nothing).
            int hereThreats = ThreatSystem.GetThreateningEnemies(self.GridPosition, self, all).Count;
            int hereAlly = NearestAllyDistance(self, self.GridPosition, allCharacters);
            if (hereThreats < bestThreats || (hereThreats == bestThreats && bestAoOs > 0))
                return null;
            if (hereThreats == bestThreats && hereAlly <= bestAlly)
                return null;
            return best;
        }

        /// <summary>
        /// The space this creature moves into after escaping a grapple (PHB p.156-157; D10): one of
        /// <paramref name="squares"/>, or null to stay. <see cref="DefaultChooseGrappleEscapeSquare"/>.
        /// </summary>
        public virtual Vector2Int? ChooseGrappleEscapeSquare(CharacterController self, IList<Vector2Int> squares, CharacterController formerOpponent,
            IList<CharacterController> allCharacters)
            => DefaultChooseGrappleEscapeSquare(self, squares, formerOpponent, allCharacters);

        /// <summary>
        /// The default escape square (AI stopgap), replacing the old random pick: the square the fewest enemies threaten
        /// (the former grapple opponent included: it may attack next turn), then the one nearest to an able ally, then the
        /// lowest square (x, then y).
        /// </summary>
        public static Vector2Int? DefaultChooseGrappleEscapeSquare(CharacterController self, IList<Vector2Int> squares, CharacterController formerOpponent,
            IList<CharacterController> allCharacters)
        {
            if (self == null || squares == null || squares.Count == 0)
                return null;

            List<CharacterController> all = Knowledge.KnowledgeService.SeenOf(self, allCharacters);
            Vector2Int? best = null;
            int bestThreats = int.MaxValue, bestAlly = int.MaxValue;
            for (int i = 0; i < squares.Count; i++)
            {
                int threats = ThreatSystem.GetThreateningEnemies(squares[i], self, all).Count;
                int ally = NearestAllyDistance(self, squares[i], all);
                if (IsBetterSquare(threats, ally, 0, squares[i], bestThreats, bestAlly, 0, best))
                {
                    best = squares[i];
                    bestThreats = threats;
                    bestAlly = ally;
                }
            }
            return best;
        }

        private static bool IsBetterMoveSquare(int threats, int aoos, int ally, int length, Vector2Int square,
            int bestThreats, int bestAoOs, int bestAlly, int bestLength, Vector2Int? best)
        {
            if (!best.HasValue) return true;
            if (threats != bestThreats) return threats < bestThreats;
            if (aoos != bestAoOs) return aoos < bestAoOs;
            return IsBetterSquare(threats, ally, length, square, bestThreats, bestAlly, bestLength, best);
        }

        private static bool IsBetterSquare(int threats, int ally, int length, Vector2Int square,
            int bestThreats, int bestAlly, int bestLength, Vector2Int? best)
        {
            if (!best.HasValue) return true;
            if (threats != bestThreats) return threats < bestThreats;
            if (ally != bestAlly) return ally < bestAlly;
            if (length != bestLength) return length < bestLength;
            if (square.x != best.Value.x) return square.x < best.Value.x;
            return square.y < best.Value.y;
        }

        private static int NearestAllyDistance(CharacterController self, Vector2Int square, IList<CharacterController> allCharacters)
        {
            int best = int.MaxValue;
            if (allCharacters == null)
                return best;
            for (int i = 0; i < allCharacters.Count; i++)
            {
                CharacterController c = allCharacters[i];
                if (c == null || c == self || c.Stats == null || c.IsDead || c.Stats.IsDead || !TeamUtility.IsAlly(self, c))
                    continue;
                best = Mathf.Min(best, SquareGridUtils.GetDistance(square, c.GridPosition));
            }
            return best;
        }

        /// <summary>
        /// Whether this creature opposes an escape attempt from its grapple (PHB p.156: an opponent need not try to hold an
        /// escaping creature; D10). The AI always opposes; a profile may let go.
        /// </summary>
        public virtual bool ShouldOpposeGrappleEscape(CharacterController self, CharacterController escaper) => true;

        /// <summary>
        /// Whether this creature blocks an overrun rather than letting the overrunner by (PHB p.157 step 2; batch 12 step 20,
        /// D11). An AI stopgap until the batch 13 catalog: the AI always blocks, as before; a profile may avoid.
        /// </summary>
        public virtual bool ShouldBlockOverrun(CharacterController self, CharacterController overrunner) => true;

        /// <summary>
        /// Whether this creature overruns <paramref name="target"/> this turn: a move through the target's space (PHB p.157;
        /// batch 12 step 20), planned by GameManager.TryPlanOverrunPathForAI and made through the one overrun before the attack
        /// (AIService.ExecuteAggressiveMeleeTurn). An AI stopgap: when the profile asks for it (ManeuverPreferences.AttemptOverrun,
        /// which no shipped profile sets).
        /// </summary>
        public virtual bool ShouldOverrun(CharacterController self, CharacterController target)
            => Maneuvers != null && Maneuvers.AttemptOverrun && IsValidOverrunTarget(target, self);

        /// <summary>
        /// Whether this creature skips the grab after an Improved Grab trigger hit (the creature "can attempt" it, MM p.310;
        /// CMB-098). <see cref="DefaultShouldSkipImprovedGrab"/>.
        /// </summary>
        public virtual bool ShouldSkipImprovedGrab(CharacterController self, CharacterController target, IList<CharacterController> allCharacters)
            => DefaultShouldSkipImprovedGrab(self, target, allCharacters);

        /// <summary>
        /// The default (AI stopgap): skip only a hopeless grab, one whose opposed grapple check the grabber cannot win even
        /// with a natural 20 against a natural 1: its grapple modifier + 19 at most the target's, since a tie goes to the
        /// higher modifier (PHB p.64), the target's.
        /// </summary>
        public static bool DefaultShouldSkipImprovedGrab(CharacterController self, CharacterController target, IList<CharacterController> allCharacters)
        {
            if (self == null || target == null || self.Stats == null || target.Stats == null)
                return false;
            return self.GetGrappleModifier() + 19 <= Valuation.TargetNumbers.GrappleModifierOf(self, target);
        }

        /// <summary>
        /// Whether this creature feints <paramref name="target"/> before its attack (PHB p.155; a move action with Improved
        /// Feint, PHB p.95; CMB-102). <see cref="DefaultShouldFeint"/>.
        /// </summary>
        public virtual bool ShouldFeint(CharacterController self, CharacterController target) => DefaultShouldFeint(self, target);

        /// <summary>
        /// The default (AI stopgap, kept minimal): feint only as a move action (Improved Feint) with both actions left, a
        /// sneak attack to land (a rogue level) and one attack a turn anyway (BAB below +6), against a target in reach that
        /// is not already flat-footed and has an Intelligence score (a feint against a nonintelligent creature is impossible,
        /// PHB p.155), when the Bluff modifier is at least the target's opposed modifier as PHB p.155 gives it: Sense Motive
        /// plus base attack bonus, with the Bluff at -4 against a nonhumanoid and -8 against animal Intelligence (1 or 2). The
        /// resolver still rolls the CMB-177 formula; this estimate is the RAW one.
        /// </summary>
        public static bool DefaultShouldFeint(CharacterController self, CharacterController target)
        {
            if (self == null || target == null || self.Stats == null || target.Stats == null || self.Actions == null)
                return false;
            if (!self.Stats.HasFeat("Improved Feint") || self.Stats.GetClassLevel("Rogue") <= 0 || self.Stats.BaseAttackBonus >= 6)
                return false;
            if (!self.Actions.HasMoveAction || !self.Actions.HasStandardAction || Valuation.TargetNumbers.Suffers(self, target, CombatConditionType.FlatFooted))
                return false;
            if (!Knowledge.KnownPlace.InWeaponRange(self, target) || self.IsEquippedWeaponRanged())
                return false;
            if (Valuation.TargetNumbers.WithoutMind(self, target))
                return false;
            int bluff = self.Stats.GetSkillBonus("Bluff");
            if (Valuation.TargetNumbers.AnimalMind(self, target))
                bluff -= 8;
            else if (!Valuation.TargetNumbers.Humanoid(self, target))
                bluff -= 4;
            return bluff >= Valuation.TargetNumbers.FeintResistModifier(self, target);
        }

        /// <summary>
        /// Which natural attack this creature uses for Haste's extra attack on a full attack (PHB p.239;
        /// owner decision 2026-10-07, CMB-106): a natural-sequence index. Asked by the NPC melee
        /// sequence and the NPC pounce. The default takes the best <see cref="ScoreHasteNaturalAttack"/>.
        /// </summary>
        public virtual int ChooseHasteNaturalAttackIndex(CharacterController self, CharacterController target)
        {
            return NaturalAttackChoice.ChooseBest(self, index => ScoreHasteNaturalAttack(self, target, index));
        }

        /// <summary>
        /// Score of one natural attack as Haste's extra attack (higher is better). The default
        /// (<see cref="NaturalAttackChoice.Score"/>) prefers a rider that matters against the target,
        /// then the highest attack bonus, then the higher average damage.
        /// </summary>
        public virtual float ScoreHasteNaturalAttack(CharacterController self, CharacterController target, int naturalAttackIndex)
        {
            return NaturalAttackChoice.Score(self, target, naturalAttackIndex);
        }

        /// <summary>
        /// The profile's own filter on overrun targets (<see cref="ShouldOverrun"/>); the rules (size, the path, one attempt a
        /// round) are GameManager's (TryPlanOverrunPathForAI).
        /// </summary>
        protected virtual bool IsValidOverrunTarget(CharacterController target, CharacterController self)
        {
            return target != null && self != null;
        }

        public virtual SpecialAttackType? GetPreferredManeuver(CharacterController self, CharacterController target)
        {
            if (self == null || target == null)
                return null;

            if (self.IsGrappling() && GrappleBehavior == GrappleBehavior.Maintain)
                return SpecialAttackType.Grapple;

            if (Maneuvers != null)
            {
                if (Maneuvers.AttemptTrip && self.HasMeleeWeaponEquipped() && IsValidTripTarget(target, self))
                    return SpecialAttackType.Trip;

                if (Maneuvers.AttemptDisarm && IsValidDisarmTarget(target, self))
                    return SpecialAttackType.Disarm;

                if (Maneuvers.AttemptSunder && IsValidSunderTarget(target, self))
                    return SpecialAttackType.Sunder;

                if (Maneuvers.AttemptBullRush && IsValidBullRushTarget(target, self))
                    return SpecialAttackType.BullRushAttack;

                // No overrun here: it is a move through the defender's space, never an attack step (PHB p.157; ShouldOverrun).
            }

            if (ShouldInitiateGrapple(self, target))
                return SpecialAttackType.Grapple;

            return null;
        }

        /// <summary>
        /// <paramref name="score"/> plus (or, for a penalty, minus) the weight of every <see cref="TagPriorities"/> entry
        /// whose fact <paramref name="self"/> knows <paramref name="target"/> to have (batch 13 step 7, tags v2): each
        /// string is parsed once into a typed query (Knowledge.FactQuery.Parse) and matched against the knowledge
        /// provider's view (Knowledge.KnowledgeService.Provider.GetView), never against the display tags. A string that
        /// names no fact never matches. The weights are added in list order.
        /// </summary>
        protected float AddFactPriorities(float score, CharacterController target, CharacterController self)
        {
            if (target == null || TagPriorities == null || TagPriorities.Count == 0)
                return score;

            Knowledge.ITargetView view = null;
            for (int i = 0; i < TagPriorities.Count; i++)
            {
                TagPriority priority = TagPriorities[i];
                if (priority == null || string.IsNullOrWhiteSpace(priority.TagName))
                    continue;

                Knowledge.FactQuery query = Knowledge.FactQuery.Parse(priority.TagName);
                if (query == null)
                    continue;

                if (view == null)
                    view = Knowledge.KnowledgeService.ViewOf(self, target);
                if (query.Matches(view))
                    score += priority.IsPenalty ? -priority.Priority : priority.Priority;
            }

            return score;
        }

        /// <summary>The allies of <paramref name="target"/> beside it, of those <paramref name="self"/> sees.</summary>
        private static int CountAdjacentAllies(CharacterController self, CharacterController target)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null)
                return 0;

            List<CharacterController> all = Knowledge.KnowledgeService.RulesRoster(self);
            Knowledge.Sighting targetAt = Knowledge.KnownPlace.Of(self, target);
            if (!targetAt.HasSquare)
                return 0;

            int count = 0;
            for (int i = 0; i < all.Count; i++)
            {
                CharacterController c = all[i];
                if (c == null || c == target || c.Stats == null || c.Stats.IsDead)
                    continue;

                if (gm.IsEnemyTeamForAI(c, target))
                    continue;

                int dist = SquareGridUtils.GetDistance(c.GridPosition, targetAt.Square);
                if (dist <= 1)
                    count++;
            }

            return count;
        }
    }

    /// <summary>An AI bardic music choice (AIProfile.ChooseBardicMusic): what to do, with which song and targets.</summary>
    public sealed class BardicMusicChoice
    {
        public enum ChoiceKind { Start, Concentrate, Suggest, Stop }

        public ChoiceKind Kind;
        public BardicAbility Ability;
        public List<CharacterController> Targets = new List<CharacterController>();
        public string Skill;

        public static BardicMusicChoice Start(BardicAbility ability, List<CharacterController> targets, string skill = null)
            => new BardicMusicChoice { Kind = ChoiceKind.Start, Ability = ability, Targets = targets ?? new List<CharacterController>(), Skill = skill };
        public static BardicMusicChoice Concentrate() => new BardicMusicChoice { Kind = ChoiceKind.Concentrate };
        public static BardicMusicChoice Suggest(CharacterController target)
            => new BardicMusicChoice { Kind = ChoiceKind.Suggest, Ability = BardicAbility.Suggestion, Targets = new List<CharacterController> { target } };
        public static BardicMusicChoice Stop() => new BardicMusicChoice { Kind = ChoiceKind.Stop };
    }
}
