using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Earthquake listener:
    /// On each Earthquake DoT tick, 30% chance to apply Knockdown (1-turn stun).
    /// </summary>
    public class ShamanEarthquakeListener : ICombatListener
    {
        private readonly Random _rng = GameRandom.Create("Combat:ShamanEarthquake");

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.BeforeEffectTick)
                return;

            var fx = evt.Status;
            if (fx == null || !string.Equals(fx.Name, "Earthquake DoT", StringComparison.OrdinalIgnoreCase))
                return;

            var engine = evt.SourceEngine;
            if (engine == null) return;

            if (_rng.NextDouble() < 0.30)
            {
                var log = evt.Context?.Log ?? new List<LogEntry>();
                var knockdown = new ActiveEffect("Knockdown", "cc", 0, 1, false)
                {
                    Description = "Knocked down by Earthquake!"
                };
                var applied = engine.ApplyOrRefreshEffect(engine.EnemyEffects, knockdown, log);
                if (applied.TurnsLeft > 0)
                    log.Add(new LogEntry(
                        $"     → Earthquake: {engine.Enemy.Name} is knocked down!", LogLevel.CC));
            }
        }
    }
}
