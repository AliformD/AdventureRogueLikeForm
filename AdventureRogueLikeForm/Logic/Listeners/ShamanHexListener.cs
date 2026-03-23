using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Hex listener:
    /// - StatusApplied: when Hex is applied, also apply +10% damage taken debuff
    /// - BeforeEffectTick: if a DoT ticks on a Hexed target, break the Hex
    /// </summary>
    public class ShamanHexListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType == CombatEventType.StatusApplied)
                HandleHexApplied(evt);
            else if (eventType == CombatEventType.BeforeEffectTick)
                HandleDotBreaksHex(evt);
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
                $"     → Hex: target takes 10% more damage and cannot regenerate!", LogLevel.CC));
        }

        private void HandleDotBreaksHex(CombatEvent evt)
        {
            var fx = evt.Status;
            if (fx == null || fx.Type != "dot") return;

            // Check if this DoT is on the enemy (ActorIsPlayer == true means player applied it)
            if (!evt.ActorIsPlayer) return;

            var engine = evt.SourceEngine;
            if (engine == null) return;

            var hex = engine.EnemyEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Hex", StringComparison.OrdinalIgnoreCase) && e.Type == "cc");
            if (hex == null) return;

            var log = evt.Context?.Log ?? new System.Collections.Generic.List<LogEntry>();

            engine.EnemyEffects.Remove(hex);
            log.Add(new LogEntry(
                "     → DoT damage breaks Hex!", LogLevel.CC));

            // Also remove Hex Vulnerability
            var vuln = engine.EnemyEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Hex Vulnerability", StringComparison.OrdinalIgnoreCase));
            if (vuln != null)
                engine.EnemyEffects.Remove(vuln);
        }
    }
}
