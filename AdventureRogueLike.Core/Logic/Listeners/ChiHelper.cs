using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Shared helper for Chi buff management across all Monk listeners.
    /// Chi: max 4 stacks, 5 turn duration, refreshes on new stack.
    /// </summary>
    public static class ChiHelper
    {
        public const string ChiName = "Chi";
        public const int MaxStacks = 4;
        public const int Duration = 5;

        /// <summary>
        /// Add one stack of Chi to the player. Creates Chi if it doesn't exist.
        /// Returns the Chi effect (existing or new).
        /// </summary>
        public static ActiveEffect AddChi(CombatEngine engine, List<LogEntry> log, int stacks = 1)
        {
            var chi = engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, ChiName, StringComparison.OrdinalIgnoreCase));

            if (chi != null)
            {
                // Refresh duration
                chi.TurnsLeft = Math.Max(chi.TurnsLeft, Duration);

                int newCount = Math.Min(chi.StackCount + stacks, MaxStacks);
                if (newCount > chi.StackCount)
                {
                    chi.StackCount = newCount;
                    log.Add(new LogEntry(
                        $"  ↻ Chi stacks to {chi.StackCount}/{MaxStacks}.",
                        LogLevel.System));
                }
                else
                {
                    log.Add(new LogEntry(
                        $"  ↻ Chi duration refreshed to {chi.TurnsLeft} rounds. ({chi.StackCount}/{MaxStacks})",
                        LogLevel.System));
                }
                return chi;
            }

            // Create new Chi buff
            var newChi = new ActiveEffect(ChiName, "buff", 0, Duration, isBuff: true);
            newChi.MaxStacks = MaxStacks;
            newChi.StackCount = Math.Min(stacks, MaxStacks);
            newChi.SkipNextTick = true;
            newChi.Description = "Chi energy. Consumed by powerful Monk abilities.";
            engine.PlayerEffects.Add(newChi);
            log.Add(new LogEntry(
                $"     → Chi gained! ({newChi.StackCount}/{MaxStacks})",
                LogLevel.Heal));
            return newChi;
        }

        /// <summary>
        /// Remove a specific number of Chi stacks. Returns true if successful.
        /// </summary>
        public static bool ConsumeChi(CombatEngine engine, List<LogEntry> log, int stacks)
        {
            var chi = engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, ChiName, StringComparison.OrdinalIgnoreCase));

            if (chi == null || chi.StackCount < stacks)
                return false;

            chi.StackCount -= stacks;
            if (chi.StackCount <= 0)
            {
                engine.PlayerEffects.Remove(chi);
                log.Add(new LogEntry(
                    $"     → Chi consumed ({stacks}x). Chi removed.",
                    LogLevel.System));
            }
            else
            {
                log.Add(new LogEntry(
                    $"     → Chi consumed ({stacks}x). Remaining: {chi.StackCount}/{MaxStacks}.",
                    LogLevel.System));
            }
            return true;
        }

        /// <summary>
        /// Check if the player has at least N stacks of Chi.
        /// </summary>
        public static bool HasChi(CombatEngine engine, int minStacks = 1)
        {
            var chi = engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, ChiName, StringComparison.OrdinalIgnoreCase));
            return chi != null && chi.StackCount >= minStacks;
        }

        /// <summary>
        /// Get the current Chi stack count (0 if no Chi).
        /// </summary>
        public static int GetChiStacks(CombatEngine engine)
        {
            var chi = engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, ChiName, StringComparison.OrdinalIgnoreCase));
            return chi?.StackCount ?? 0;
        }
    }
}
