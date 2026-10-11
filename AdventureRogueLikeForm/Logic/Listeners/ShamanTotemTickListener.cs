using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Per-turn listener that ticks active totems and fires their per-turn effects:
    /// - Healing Totem: heals 4% of current MaxHp
    /// - Earthbind Totem: applies Snare to enemy
    /// - Capacitor Totem: stuns enemy if lightning crit this turn
    /// - Bulwark Totem: grants +1 Bulwark Shield stack
    /// Also decrements totem durations and removes expired totems.
    /// </summary>
    public class ShamanTotemTickListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.TurnEnd || !evt.ActorIsPlayer)
                return;

            var engine = evt.SourceEngine;
            if (engine?.TotemManager == null)
                return;

            var log = evt.Context?.Log ?? new List<LogEntry>();

            // Fire per-totem effects
            foreach (var totem in engine.TotemManager.ActiveTotems.ToList())
            {
                switch (totem.Name)
                {
                    case "Healing Totem":
                        TickHealingTotem(engine, log);
                        break;
                    case "Earthbind Totem":
                        TickEarthbindTotem(engine, log);
                        break;
                    case "Capacitor Totem":
                        TickCapacitorTotem(engine, evt, log);
                        break;
                    case "Bulwark Totem":
                        TickBulwarkTotem(engine, log);
                        break;
                }
            }

            // Tick durations — must happen after effects fire
            engine.TotemManager.TickTotems(engine, log);
        }

        private void TickHealingTotem(CombatEngine engine, List<LogEntry> log)
        {
            int heal = Math.Max(1, (int)(engine.Player.MaxHp * 0.04));
            engine.Player.Hp = Math.Min(engine.Player.MaxHp, engine.Player.Hp + heal);
            log.Add(new LogEntry(
                $"  💚 Healing Totem: +{heal} HP. ({engine.Player.Hp}/{engine.Player.MaxHp} HP)",
                LogLevel.Heal));
        }

        private void TickEarthbindTotem(CombatEngine engine, List<LogEntry> log)
        {
            var snare = new ActiveEffect("Snare", "cc", 0, 1, false)
            {
                Description = "Snared — cannot use consumables or channel spells."
            };
            engine.ApplyOrRefreshEffect(engine.EnemyEffects, snare, log);
            log.Add(new LogEntry("  Earthbind Totem: enemy is snared!", LogLevel.CC));
        }

        private void TickCapacitorTotem(CombatEngine engine, CombatEvent evt, List<LogEntry> log)
        {
            // Check if a lightning spell critted this turn via flags
            bool lightningCrit = evt.Context?.Flags.ContainsKey("LightningCritThisTurn") == true;
            if (!lightningCrit) return;

            var stun = new ActiveEffect("Stun", "cc", 0, 1, false)
            {
                Description = "Stunned by Capacitor Totem!"
            };
            var applied = engine.ApplyOrRefreshEffect(engine.EnemyEffects, stun, log);
            if (applied.TurnsLeft > 0)
                log.Add(new LogEntry("  ⚡ Capacitor Totem discharges — enemy stunned!", LogLevel.CC));
        }

        private void TickBulwarkTotem(CombatEngine engine, List<LogEntry> log)
        {
            var existing = engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Bulwark Shield", StringComparison.OrdinalIgnoreCase));

            if (existing != null && existing.StackCount < 5)
            {
                existing.StackCount++;
                existing.TurnsLeft = Math.Max(existing.TurnsLeft, 6);
                log.Add(new LogEntry(
                    $"  Bulwark Totem: Shield stacks to {existing.StackCount}/5. (+{existing.StackCount * 5}% max HP)",
                    LogLevel.System));
            }
            else if (existing == null)
            {
                var shield = new ActiveEffect("Bulwark Shield", "buff", 0, 6, true)
                {
                    SkipNextTick = true,
                    MaxStacks = 5,
                    StackCount = 1,
                    Description = "Prevents enemy crits. +5% max HP per stack."
                };
                engine.PlayerEffects.Add(shield);
                log.Add(new LogEntry(
                    "  Bulwark Totem: Bulwark Shield (1/5) applied. (+5% max HP, crit immune)",
                    LogLevel.System));
            }
        }
    }
}
