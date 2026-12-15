using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// How long each beat of a round stays on screen (Godot plan D3.1). The fight screen shows all of a
    /// beat's narration lines at once (up to 3) instead of one after another, so a round is quick to read.
    /// Target: an average round under about 2.5 seconds on Normal. No UI code here, so it can be tested.
    /// </summary>
    public static class BeatTiming
    {
        /// <summary>Most narration lines shown for one beat; the full detail is always in the combat log.</summary>
        public const int MaxLinesPerBeat = 3;

        /// <summary>Seconds a beat stays on screen at Normal speed, before the speed setting.</summary>
        public static double BaseSeconds(BeatKind kind, int lines)
        {
            if (lines <= 0) return kind is BeatKind.RoundStart or BeatKind.RoundEnd ? 0 : 0.1;
            int extra = Math.Min(lines, MaxLinesPerBeat) - 1;
            return kind switch
            {
                BeatKind.RoundStart => 0.15,                       // "Round 3": just a blink
                BeatKind.PlayerAction or BeatKind.EnemyAction => 0.6 + 0.2 * extra,
                BeatKind.PlayerEffectsTick or BeatKind.EnemyEffectsTick => 0.35 + 0.12 * extra,
                _ => 0.25,                                          // round end (regen etc.)
            };
        }

        /// <summary>How much longer (or shorter) everything takes at each text speed.</summary>
        public static double SpeedFactor(TextSpeed speed) => speed switch
        {
            TextSpeed.Slow => 1.6,
            TextSpeed.Normal => 1.0,
            TextSpeed.Fast => 0.55,
            _ => 0.15,   // Instant: just long enough to see the bars move
        };

        /// <summary>Seconds a beat stays on screen at this speed.</summary>
        public static double Seconds(BeatKind kind, int lines, TextSpeed speed) => BaseSeconds(kind, lines) * SpeedFactor(speed);

        /// <summary>How long a whole round plays back, given its beats' kinds and line counts.</summary>
        public static double RoundSeconds(IEnumerable<(BeatKind kind, int lines)> beats, TextSpeed speed)
            => beats.Sum(b => Seconds(b.kind, b.lines, speed));

        /// <summary>The narration lines to show for a beat (the first few; the log has the rest).</summary>
        public static List<string> LinesToShow(IEnumerable<LogEntry> entries)
            => Narration.LinesFor(entries).Take(MaxLinesPerBeat).ToList();

        /// <summary>The next speed when the player taps the speed button: Normal → Fast → Instant → Slow → Normal.</summary>
        public static TextSpeed Next(TextSpeed speed) => speed switch
        {
            TextSpeed.Slow => TextSpeed.Normal,
            TextSpeed.Normal => TextSpeed.Fast,
            TextSpeed.Fast => TextSpeed.Instant,
            _ => TextSpeed.Slow,
        };
    }
}
