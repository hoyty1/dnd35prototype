/// <summary>
/// Start/Complete Full-Round Action (combat basics step 22, CMB-278, SPL-168; PHB p.142; <see cref="StartedFullRoundRules"/>):
/// the start entry's core and the started casting's Concentration on damage. The completion is the action itself
/// (ActionCore_Reload, the maneuver core's coup de grace, the cast core), paying a standard action.
/// </summary>
public partial class GameManager
{
    /// <summary>
    /// Starts <paramref name="template"/> for <paramref name="actor"/> (StartFullRoundActionExecutor, after its legality):
    /// pays the standard action (CharacterController.CommitStandardAction: a disabled creature's act is strenuous) and
    /// stores the started action on the creature. A started casting is a casting in progress, so its start runs the step
    /// every casting's start runs: a maintained concentration spell ends (decision D1, PHB p.176) and a held touch charge
    /// dissipates (PHB p.141, p.176). The start provokes nothing (delegated RAW reading 2026-12-20: the action provokes
    /// where it is completed; only a creature limited to a single action starts one, so it cannot move away between).
    /// False when the standard action could not be paid.
    /// </summary>
    internal bool ActionCore_StartFullRound(CharacterController actor, StartedFullRoundAction template)
    {
        if (actor == null || actor.Stats == null || template == null)
            return false;
        if (!actor.CommitStandardAction())
            return false;
        StartedFullRoundAction started = StartedFullRoundRules.Begin(actor, template, CurrentRoundNumber);
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("⏳", $"{PartyLog.Who(actor)} starts {PartyLog.Naming(started.Target, started.Describe())} (standard action) and completes it next round with another standard action (PHB p.142)."));
        if (started.Kind == StartedFullRoundKind.CastSpell && started.Spell != null)
        {
            CastSource source = started.Source;
            if (actor.Concentration != null && actor.Concentration.IsConcentrating)
                HandleConcentrationOnCasting(actor, started.Spell, source);
            DissipateHeldChargeForCasting(actor, started.Spell, source);
        }
        UpdateAllStatsUI();
        return true;
    }

    /// <summary>
    /// A creature holding a started full-round action takes damage (GameManager.CheckConcentrationOnDamage, every damage
    /// site): one killed or out of the fight loses any started action outright; a started casting calls for a
    /// Concentration check, DC 10 + the damage + the spell's level, the casting's own damage rule
    /// (ConcentrationService.GetDamageDC; PHB p.70, p.174), or the spell is lost with its slot (delegated RAW reading
    /// 2026-12-20).
    /// </summary>
    private void CheckStartedCastingOnDamage(CharacterController character, int damageTaken)
    {
        StartedFullRoundAction p = character != null ? character.StartedFullRound : null;
        if (p == null || damageTaken <= 0 || character.Stats == null)
            return;
        if (character.Stats.IsDead || CombatEndRules.IsOutOfFight(character))
        {
            StartedFullRoundRules.Lose(character, character.Stats.IsDead ? "killed" : "it is out of the fight");
            return;
        }
        if (p.Kind != StartedFullRoundKind.CastSpell || p.Spell == null)
            return;
        int dc = ConcentrationService.GetDamageDC(damageTaken, p.Spell.SpellLevel);
        ConcentrationCheckResult check = ConcentrationManager.MakeSpellcastingConcentrationCheck(character, dc, ConcentrationCheckType.DamagedWhileCasting,
            p.Spell, damageTaken, "Started casting Concentration");
        LogSpellcastingConcentrationCheck(character, p.Spell, check);
        if (!check.Success)
            StartedFullRoundRules.Lose(character, $"it failed the DC {dc} Concentration check after {damageTaken} damage");
    }
}
