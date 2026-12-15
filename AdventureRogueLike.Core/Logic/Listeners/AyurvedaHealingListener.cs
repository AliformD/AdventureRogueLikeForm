using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Healing amplification listener for Monk buffs:
    /// - Ayurveda: +20% healing received
    /// - Healing Received (from Vivify): +20% per stack
    /// Applies to all healing sources (HoTs, direct heals, potions).
    /// </summary>
    public class AyurvedaHealingListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.HealApplied)
                return;

            var ctx = evt.Context;
            if (ctx == null) return;

            double totalBonus = 0.0;

            // Check for Ayurveda buff (+20%)
            var ayurveda = ctx.Engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Ayurveda", StringComparison.OrdinalIgnoreCase) &&
                e.TurnsLeft > 0);

            if (ayurveda != null)
                totalBonus += 0.20;

            // Check for Healing Received buff from Vivify (+20% per stack)
            var healReceived = ctx.Engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Healing Received", StringComparison.OrdinalIgnoreCase) &&
                e.TurnsLeft > 0);

            if (healReceived != null)
                totalBonus += 0.20 * healReceived.StackCount;

            if (totalBonus > 0)
            {
                int bonusHeal = (int)(ctx.HealAmount * totalBonus);
                ctx.HealAmount += bonusHeal;
                ctx.Log.Add(new LogEntry(
                    $"     → Healing amplified by {(int)(totalBonus * 100)}%! (+{bonusHeal} HP)",
                    LogLevel.Heal));
            }
        }
    }
}
