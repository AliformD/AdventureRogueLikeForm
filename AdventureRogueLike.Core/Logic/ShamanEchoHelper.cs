using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Static helper for the Shaman Echo system.
    /// An Echo re-fires a spell's damage at a reduced percentage.
    /// Echoes can trigger more echoes (recursive), capped at depth 3.
    /// </summary>
    public static class ShamanEchoHelper
    {
        public const int MaxEchoDepth = 3;
        public const double BaseEchoDamagePercent = 0.25;
        public const double EchoingStreamsEchoDamagePercent = 0.75;
        public const double RollingThunderBonusDamage = 0.40;

        /// <summary>
        /// Attempts to fire an Echo of the original spell's damage.
        /// </summary>
        /// <param name="engine">The combat engine.</param>
        /// <param name="originalDamage">The damage of the original spell hit.</param>
        /// <param name="spellName">Name of the spell being echoed.</param>
        /// <param name="log">Log entries list to append messages.</param>
        /// <param name="guaranteed">If true, skips the proc chance roll.</param>
        /// <param name="minDamagePercent">Lowest echo damage as a fraction (e.g. 0.5 for Lightning Overload).
        /// The normal echo percent is used if it is higher.</param>
        /// <param name="echoName">Name shown in the log.</param>
        /// <returns>The echo damage dealt, or 0 if no echo fired.</returns>
        public static int TryEcho(CombatEngine engine, int originalDamage, string spellName,
            List<LogEntry> log, bool guaranteed = false, double minDamagePercent = 0, string echoName = "Echo")
        {
            // Check recursion depth
            int currentDepth = GetEchoDepth(engine);
            if (currentDepth >= MaxEchoDepth)
                return 0;

            double echoPct = Math.Max(minDamagePercent, GetEchoDamagePercent(engine));

            // Apply Rolling Thunder bonus if active
            var rollingThunder = engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Rolling Thunder", StringComparison.OrdinalIgnoreCase) &&
                e.TurnsLeft > 0);
            if (rollingThunder != null)
            {
                echoPct += RollingThunderBonusDamage;
                guaranteed = true;
                rollingThunder.StackCount--;
                if (rollingThunder.StackCount <= 0)
                {
                    engine.PlayerEffects.Remove(rollingThunder);
                    log.Add(new LogEntry("  Rolling Thunder fades.", LogLevel.Dim));
                }
                else
                {
                    log.Add(new LogEntry(
                        $"  Rolling Thunder: {rollingThunder.StackCount} stack(s) remaining.",
                        LogLevel.System));
                }
            }

            int echoDamage = Math.Max(1, (int)(originalDamage * echoPct));

            // Apply echo damage
            engine.EnemyCurrentHP = Math.Max(0, engine.EnemyCurrentHP - echoDamage);
            string depthMarker = currentDepth > 0 ? $" (×{currentDepth + 1})" : "";
            log.Add(new LogEntry(
                $"     ↻ {echoName}{depthMarker}: {spellName} reverberates for {echoDamage} damage! ({engine.EnemyCurrentHP}/{engine.EnemyMaxHP} HP)",
                LogLevel.Damage));

            // Increment depth, allow recursive echoes, then decrement
            SetEchoDepth(engine, currentDepth + 1);

            // Check for further echo from Echoing Streams totem
            if (engine.TotemManager != null &&
                engine.TotemManager.IsTotemActive("Totem of Echoing Streams") &&
                currentDepth + 1 < MaxEchoDepth)
            {
                var rng = GameRandom.Create("Combat:ShamanEcho");
                if (rng.NextDouble() < 0.60)
                {
                    TryEcho(engine, echoDamage, spellName, log, guaranteed: false);
                }
            }

            SetEchoDepth(engine, currentDepth);
            return echoDamage;
        }

        /// <summary>
        /// Returns the base echo damage percent — 75% if Echoing Streams is active, 25% otherwise.
        /// </summary>
        public static double GetEchoDamagePercent(CombatEngine engine)
        {
            if (engine.TotemManager != null &&
                engine.TotemManager.IsTotemActive("Totem of Echoing Streams"))
                return EchoingStreamsEchoDamagePercent;
            return BaseEchoDamagePercent;
        }

        private static int GetEchoDepth(CombatEngine engine)
        {
            // Store echo depth on the first player effect with type "echo_depth_tracker"
            // or use a simple field approach via PlayerMemory flags
            var tracker = engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "__EchoDepth", StringComparison.Ordinal));
            return tracker?.StackCount ?? 0;
        }

        private static void SetEchoDepth(CombatEngine engine, int depth)
        {
            var tracker = engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "__EchoDepth", StringComparison.Ordinal));

            if (depth <= 0)
            {
                if (tracker != null)
                    engine.PlayerEffects.Remove(tracker);
                return;
            }

            if (tracker == null)
            {
                tracker = new ActiveEffect("__EchoDepth", "system", 0, 999, false)
                {
                    StackCount = depth
                };
                engine.PlayerEffects.Add(tracker);
            }
            else
            {
                tracker.StackCount = depth;
            }
        }
    }
}
