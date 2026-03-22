using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Green Chi Tea listener:
    /// 1. On cast: if Chi doesn't exist, add Chi. Also grants initial Chi stack.
    /// 2. On TurnStart while buff active: grant 1 Chi stack per turn and
    ///    boost energy regen by 10%.
    /// </summary>
    public class GreenChiTeaListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType == CombatEventType.SpellCastCompleted)
            {
                HandleCast(evt);
                return;
            }

            if (eventType == CombatEventType.TurnStart && evt.ActorIsPlayer)
            {
                HandleTurnStart(evt);
            }
        }

        private void HandleCast(CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx == null) return;

            if (!string.Equals(ctx.Spell.SpellName, "Green Chi Tea",
                StringComparison.OrdinalIgnoreCase))
                return;

            // Add Chi if not present, or add a stack
            ChiHelper.AddChi(ctx.Engine, ctx.Log);
        }

        private void HandleTurnStart(CombatEvent evt)
        {
            if (evt.SourceEngine == null) return;

            var teaBuff = evt.SourceEngine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Green Chi Tea", StringComparison.OrdinalIgnoreCase) &&
                e.TurnsLeft > 0);

            if (teaBuff == null) return;

            // Grant 1 Chi stack per turn while buff is active
            var log = evt.Context?.Log ?? new System.Collections.Generic.List<LogEntry>();
            ChiHelper.AddChi(evt.SourceEngine, log);

            // Energy regen bonus is handled via the energy regen system
            // The buff's presence is checked during regen calculation
            int bonusEnergy = (int)(evt.SourceEngine.Player.MaxMana * 0.10);
            evt.SourceEngine.Player.Mana = Math.Min(
                evt.SourceEngine.Player.MaxMana,
                evt.SourceEngine.Player.Mana + bonusEnergy);
            log.Add(new LogEntry(
                $"     → Green Chi Tea: +{bonusEnergy} bonus energy from 10% regen.",
                LogLevel.Resource));
        }
    }
}
