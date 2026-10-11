using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Hex listener:
    /// - StatusApplied: when Hex is applied, also apply +10% damage taken debuff
    /// - StatusConsumed: when Hex ends, remove the vulnerability debuff.
    /// Damage breaking Hex is handled by the engine for every Incapacitate.
    /// </summary>
    public class ShamanHexListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType == CombatEventType.StatusApplied)
                HandleHexApplied(evt);
            else if (eventType == CombatEventType.StatusConsumed)
                HandleHexEnded(evt);
        }

        private void HandleHexApplied(CombatEvent evt)
        {
            var fx = evt.Status;
            if (fx == null || !string.Equals(fx.Name, "Hex", StringComparison.OrdinalIgnoreCase))
                return;

            var engine = evt.SourceEngine ?? evt.Context?.Engine;
            if (engine == null) return;

            var log = evt.Context?.Log ?? new System.Collections.Generic.List<LogEntry>();

            // Apply vulnerability debuff
            var vuln = new ActiveEffect("Hex Vulnerability", "debuff", 10, fx.TurnsLeft, false)
            {
                DamageTakenModPercent = 10,
                SkipNextTick = true,
                Description = "Hexed — takes 10% more damage."
            };
            engine.ApplyOrRefreshEffect(engine.EnemyEffects, vuln, log);
            log.Add(new LogEntry(
                $"     → Hex: target takes 10% more damage!", LogLevel.CC));
        }

        private void HandleHexEnded(CombatEvent evt)
        {
            var fx = evt.Status;
            if (fx == null || fx.Type != "cc" ||
                !string.Equals(fx.Name, "Hex", StringComparison.OrdinalIgnoreCase))
                return;

            var engine = evt.SourceEngine;
            if (engine == null) return;

            // Hex is gone (faded or broken by damage), so the vulnerability goes too.
            engine.EnemyEffects.RemoveAll(e =>
                string.Equals(e.Name, "Hex Vulnerability", StringComparison.OrdinalIgnoreCase));
        }
    }
}
