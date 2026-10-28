using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>How fast the narration box types its text (Settings → Text speed).</summary>
    public enum TextSpeed { Slow, Normal, Fast, Instant }

    /// <summary>
    /// Picks the lines the Pokémon-style narration box reads out for one step of a round
    /// (Work Notes 4), and how fast to show them. The full detail stays in the combat log;
    /// the box only says what matters: who did what, how much it hurt, and what it caused.
    /// No UI code here, so it can be tested.
    /// </summary>
    public static class Narration
    {
        /// <summary>Most lines the box reads for one step, so a busy step doesn't drag on.</summary>
        public const int MaxLinesPerStep = 4;

        private static readonly HashSet<LogLevel> Spoken = new()
        {
            LogLevel.Damage, LogLevel.DamageCrit, LogLevel.Heal, LogLevel.DoT, LogLevel.CC,
            LogLevel.Miss, LogLevel.EnemyAttack, LogLevel.Parry, LogLevel.Dodge, LogLevel.Gold,
        };

        // Bookkeeping lines that are fine in the log but too fussy to read out.
        private static readonly string[] Skip =
        {
            "Self-cast", "Leech", "Passive regen", "[DBG]", "guaranteed to connect", "cooldowns reduced",
        };

        /// <summary>The lines to read out for these log entries, cleaned up for the box.</summary>
        public static List<string> LinesFor(IEnumerable<LogEntry> entries)
        {
            var lines = new List<string>();
            foreach (var e in entries)
            {
                bool spoken = Spoken.Contains(e.Level)
                    || (e.Level == LogLevel.Resource && (e.Text.Contains("fizzles") || e.Text.Contains("You wait")));
                if (!spoken || Skip.Any(s => e.Text.Contains(s, StringComparison.OrdinalIgnoreCase))) continue;
                string line = Clean(e.Text);
                if (line.Length > 0 && !lines.Contains(line)) lines.Add(line);
                if (lines.Count == MaxLinesPerStep) break;
            }
            return lines;
        }

        /// <summary>"  ⚡ You cast Frostbolt!  [-15 mana]" → "You cast Frostbolt!"</summary>
        public static string Clean(string text)
        {
            string s = Regex.Replace(text, @"\s*\[[^\]]*\]", "");          // costs like [-15 mana]
            s = s.Replace("★", "").Replace("  ", " ");
            int start = 0;
            while (start < s.Length && !char.IsLetterOrDigit(s[start])) start++;  // icons, arrows, spaces
            s = s[start..].Trim();
            return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;
        }

        /// <summary>Milliseconds per letter while typing.</summary>
        public static int LetterDelayMs(TextSpeed speed) => speed switch
        {
            TextSpeed.Slow    => 40,
            TextSpeed.Normal  => 22,
            TextSpeed.Fast    => 8,
            _                 => 0,
        };

        /// <summary>How long a finished line stays before the next one.</summary>
        public static int HoldMs(TextSpeed speed) => speed switch
        {
            TextSpeed.Slow    => 1100,
            TextSpeed.Normal  => 700,
            TextSpeed.Fast    => 400,
            _                 => 250,
        };
    }
}
