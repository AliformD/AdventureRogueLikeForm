using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Amplifies Physical damage dealt to a target afflicted with the
    /// "Vulnerable" debuff. The amplification percentage is stored in
    /// the ActiveEffect's Magnitude field (e.g. 50 = +50% damage).
    /// </summary>
    public class VulnerableAmplifierListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.BeforeDamageCalculated)
                return;

            var ctx = evt.Context;
            if (ctx == null || !ctx.IsPhysical)
                return;

            var vulnerable = ctx.Engine.EnemyEffects
                .FirstOrDefault(fx =>
                    string.Equals(fx.Name, "Vulnerable", StringComparison.OrdinalIgnoreCase)
                    && fx.TurnsLeft > 0);

            if (vulnerable == null)
                return;

            ctx.FinalDamage = (int)(ctx.FinalDamage * (1.0 + vulnerable.Magnitude / 100.0));
            ctx.Log.Add(new LogEntry(
                $"     → Vulnerable! Physical damage amplified by {vulnerable.Magnitude}%.",
                LogLevel.Damage));
        }
    }
}
