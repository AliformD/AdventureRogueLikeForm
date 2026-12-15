using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Flameshock DoT tick listener:
    /// - 10% chance per tick to Echo the DoT damage
    /// - 25% chance per tick to reset Lava Burst cooldown
    /// - Grants Lava Surge buff (+15% to next Lava Burst) on cooldown reset
    /// </summary>
    public class ShamanFlameshockListener : ICombatListener
    {
        private readonly Random _rng = GameRandom.Create("Combat:ShamanFlameshock");

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.BeforeEffectTick)
                return;

            var fx = evt.Status;
            if (fx == null || !string.Equals(fx.Name, "Flameshock DoT", StringComparison.OrdinalIgnoreCase))
                return;

            var engine = evt.SourceEngine;
            if (engine == null) return;

            var log = evt.Context?.Log ?? new List<LogEntry>();

            // 10% chance to Echo the DoT tick
            if (_rng.NextDouble() < 0.10)
            {
                int tickDmg = fx.Magnitude;
                ShamanEchoHelper.TryEcho(engine, tickDmg, "Flameshock", log);
            }

            // 25% chance to reset Lava Burst cooldown
            if (_rng.NextDouble() < 0.25)
            {
                // Find Lava Burst in loadout and reset its cooldown
                for (int i = 0; i < engine.PlayerLoadout.Count; i++)
                {
                    if (string.Equals(engine.PlayerLoadout[i].SpellName, "Lava Burst",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        if (engine.SpellCooldowns[i] > 0)
                        {
                            engine.SpellCooldowns[i] = 0;
                            log.Add(new LogEntry(
                                "     → Flameshock: Lava Burst cooldown reset!", LogLevel.System));

                            // Grant Lava Surge buff
                            var lavaSurge = new ActiveEffect("Lava Surge", "buff", 15, 99, true)
                            {
                                SkipNextTick = true,
                                MaxStacks = 5,
                                Description = "+15% damage to next Lava Burst per stack"
                            };
                            engine.ApplyOrRefreshEffect(engine.PlayerEffects, lavaSurge, log);
                            log.Add(new LogEntry(
                                "     → Lava Surge! Next Lava Burst empowered (+15%).", LogLevel.System));
                        }
                        break;
                    }
                }
            }
        }
    }
}
