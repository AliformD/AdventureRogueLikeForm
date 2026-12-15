using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Combo Breaker listener:
    /// While the Combo Breaker buff is active, successful dodges create/increment
    /// a Combo effect that boosts the next spell's damage.
    /// - First dodge: +45% damage on next spell
    /// - Each additional dodge: +20% more per combo level
    /// The Combo buff is consumed on the next spell cast.
    /// </summary>
    public class ComboBreakerListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType == CombatEventType.Dodge)
            {
                HandleDodge(evt);
                return;
            }

            if (eventType == CombatEventType.BeforeDamageCalculated)
            {
                HandleDamageBoost(evt);
            }
        }

        private void HandleDodge(CombatEvent evt)
        {
            if (evt.SourceEngine == null) return;

            // Check if Combo Breaker buff is active on the player
            var comboBreakerBuff = evt.SourceEngine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Combo Breaker", StringComparison.OrdinalIgnoreCase) &&
                e.TurnsLeft > 0);

            if (comboBreakerBuff == null) return;

            var log = evt.Context?.Log ?? new System.Collections.Generic.List<LogEntry>();

            // Look for existing Combo effect
            var combo = evt.SourceEngine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Combo", StringComparison.OrdinalIgnoreCase));

            if (combo != null)
            {
                // Increment combo level (+20% per additional level)
                combo.StackCount++;
                combo.TurnsLeft = 10; // refresh window
                int damagePercent = 45 + (combo.StackCount - 1) * 20;
                combo.Magnitude = damagePercent;
                log.Add(new LogEntry(
                    $"     → Combo level {combo.StackCount}! Next attack deals +{damagePercent}% damage!",
                    LogLevel.DamageCrit));
            }
            else
            {
                // Create Combo at level 1 (+45%)
                var newCombo = new ActiveEffect("Combo", "buff", 45, 10, isBuff: true);
                newCombo.SkipNextTick = true;
                newCombo.ConsumeOnTrigger = true;
                newCombo.Description = "Next attack deals bonus damage. Consumed on attack.";
                evt.SourceEngine.PlayerEffects.Add(newCombo);
                log.Add(new LogEntry(
                    "     → Combo acquired! Next attack deals +45% damage!",
                    LogLevel.DamageCrit));
            }
        }

        private void HandleDamageBoost(CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx == null) return;

            var combo = ctx.Engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Combo", StringComparison.OrdinalIgnoreCase) &&
                e.TurnsLeft > 0);

            if (combo == null) return;

            // Apply the combo damage bonus
            double bonus = combo.Magnitude / 100.0;
            evt.DamageMultiplier *= (1.0 + bonus);

            // Consume the combo buff after boosting damage
            ctx.Engine.PlayerEffects.Remove(combo);
            ctx.Log.Add(new LogEntry(
                $"     → Combo consumed! +{combo.Magnitude}% damage applied!",
                LogLevel.DamageCrit));
        }
    }
}
