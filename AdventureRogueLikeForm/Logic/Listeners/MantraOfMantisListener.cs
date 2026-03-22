using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Mantra of the Mantis listener:
    /// Applies [MotM] buff with max 8 stacks, 1 turn duration.
    /// Each cast refreshes and increases stack. MotM increases damage dealt
    /// by 6% per stack via BeforeDamageCalculated.
    /// </summary>
    public class MantraOfMantisListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType == CombatEventType.BeforeDamageCalculated)
            {
                HandleDamageAmplification(evt);
            }
        }

        private void HandleDamageAmplification(CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx == null) return;

            var motm = ctx.Engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Mantra of the Mantis", StringComparison.OrdinalIgnoreCase) &&
                e.TurnsLeft > 0);

            if (motm == null || motm.StackCount < 1)
                return;

            // +6% damage per stack of MotM
            double bonus = motm.StackCount * 0.06;
            evt.DamageMultiplier *= (1.0 + bonus);
        }
    }
}
