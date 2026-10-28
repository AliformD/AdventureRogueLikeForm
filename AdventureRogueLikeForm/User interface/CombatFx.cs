using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using WinTimer = System.Windows.Forms.Timer;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// Small combat animations, all drawn with normal controls and timers:
    /// a card shakes when hit, a quick colour flash, numbers that float up and fade,
    /// and HP bars that slide instead of jumping.
    /// </summary>
    internal static class CombatFx
    {
        private const int FrameMs = 16; // about 60 frames a second

        // Each control has at most one running animation of each type.
        private static readonly Dictionary<Control, WinTimer> Shakes = new();
        private static readonly Dictionary<Control, WinTimer> Slides = new();
        private static readonly Dictionary<Control, WinTimer> Flashes = new();
        private static readonly Dictionary<Control, Point> HomeLocations = new();
        private static readonly Dictionary<Control, Color> HomeColors = new();

        /// <summary>Shake a control left and right, harder for a crit.</summary>
        public static void Shake(Control c, int strength = 8, int durationMs = 320)
        {
            Stop(Shakes, c);
            if (!HomeLocations.ContainsKey(c)) HomeLocations[c] = c.Location;
            var home = HomeLocations[c];
            var started = DateTime.Now;
            var t = new WinTimer { Interval = FrameMs };
            t.Tick += (s, e) =>
            {
                double p = (DateTime.Now - started).TotalMilliseconds / durationMs;
                if (p >= 1 || c.IsDisposed)
                {
                    Stop(Shakes, c);
                    if (!c.IsDisposed) c.Location = home;
                    HomeLocations.Remove(c);
                    return;
                }
                int dx = (int)(Math.Sin(p * Math.PI * 8) * strength * (1 - p));
                c.Location = new Point(home.X + dx, home.Y);
            };
            Shakes[c] = t;
            t.Start();
        }

        /// <summary>Briefly tint a control's background (red when hit, green when healed), then fade back.</summary>
        public static void Flash(Control c, Color tint, int durationMs = 380)
        {
            Stop(Flashes, c);
            if (!HomeColors.ContainsKey(c)) HomeColors[c] = c.BackColor;
            var home = HomeColors[c];
            var started = DateTime.Now;
            var t = new WinTimer { Interval = FrameMs };
            t.Tick += (s, e) =>
            {
                double p = (DateTime.Now - started).TotalMilliseconds / durationMs;
                if (p >= 1 || c.IsDisposed)
                {
                    Stop(Flashes, c);
                    if (!c.IsDisposed) c.BackColor = home;
                    HomeColors.Remove(c);
                    return;
                }
                c.BackColor = Mix(tint, home, p);
            };
            Flashes[c] = t;
            t.Start();
        }

        /// <summary>Slide a bar's fill to a new width instead of jumping there.</summary>
        public static void SlideWidth(Control fill, int targetWidth, int durationMs = 420)
        {
            Stop(Slides, fill);
            int from = fill.Width;
            if (from == targetWidth) return;
            var started = DateTime.Now;
            var t = new WinTimer { Interval = FrameMs };
            t.Tick += (s, e) =>
            {
                double p = Math.Min(1, (DateTime.Now - started).TotalMilliseconds / durationMs);
                double eased = 1 - Math.Pow(1 - p, 3); // fast at first, then settles
                if (!fill.IsDisposed) fill.Width = (int)Math.Round(from + (targetWidth - from) * eased);
                if (p >= 1 || fill.IsDisposed) Stop(Slides, fill);
            };
            Slides[fill] = t;
            t.Start();
        }

        /// <summary>
        /// A number (or word like "Miss") that pops up over a card, floats upward and fades out.
        /// </summary>
        public static void FloatText(Control card, string text, Color color, bool big, int offsetX = 0)
        {
            if (card.IsDisposed) return;
            // Shared scaled font (UiFit keeps it), so it is not disposed here.
            var font = UiFit.ScaledFont("Segoe UI", big ? 34f : 24f, FontStyle.Bold);
            var size = TextRenderer.MeasureText(text, font);
            // Painted controls (unit frames, the battlefield) show through the number; plain panels get its colour.
            bool painted = card is DesignControl;
            Color fadeTo = painted ? Color.FromArgb(24, 20, 16) : card.BackColor;
            var lbl = new Label
            {
                Text = text,
                Font = font,
                ForeColor = color,
                BackColor = painted ? Color.Transparent : card.BackColor,
                AutoSize = false,
                Size = new Size(size.Width + 8, size.Height + 4),
                TextAlign = ContentAlignment.MiddleCenter,
            };
            int startX = card.Width / 2 - lbl.Width / 2 + UiFit.S(offsetX);
            // Start in the empty lower part of the card so the number doesn't cover the HP bars.
            int startY = (int)(card.Height * (painted && card.Height > UiFit.S(250) ? 0.40 : 0.70)) - lbl.Height / 2;
            lbl.Location = new Point(startX, startY);
            UiFit.MarkScaled(lbl);   // placed in real pixels already
            card.Controls.Add(lbl);
            lbl.BringToFront();

            const int durationMs = 1000;
            var started = DateTime.Now;
            var t = new WinTimer { Interval = FrameMs };
            t.Tick += (s, e) =>
            {
                double p = (DateTime.Now - started).TotalMilliseconds / durationMs;
                if (p >= 1 || lbl.IsDisposed || card.IsDisposed)
                {
                    t.Stop(); t.Dispose();
                    if (!lbl.IsDisposed) { card.Controls.Remove(lbl); lbl.Dispose(); }
                    return;
                }
                lbl.Top = startY - (int)(UiFit.S(60) * p);
                // Hold full colour for the first half, then fade into the card colour.
                lbl.ForeColor = p < 0.5 ? color : Mix(color, fadeTo, (p - 0.5) * 2);
                if (!painted) lbl.BackColor = card.BackColor;
            };
            t.Start();
        }

        private static void Stop(Dictionary<Control, WinTimer> running, Control c)
        {
            if (running.TryGetValue(c, out var t)) { t.Stop(); t.Dispose(); running.Remove(c); }
        }

        /// <summary>Blend from colour a (p = 0) to colour b (p = 1).</summary>
        private static Color Mix(Color a, Color b, double p)
        {
            p = Math.Clamp(p, 0, 1);
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * p),
                (int)(a.G + (b.G - a.G) * p),
                (int)(a.B + (b.B - a.B) * p));
        }
    }
}
