using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// Draws the enemy card's border art (Phase 7D-2): a coloured frame with a small
    /// pattern for the enemy's family (bones for undead, waves for sea creatures, ...),
    /// and gold or orange corner wings plus a tag for elites, legendaries and bosses.
    /// Everything is drawn with simple shapes, so real images can replace it later.
    /// </summary>
    internal static class EnemyFrameArt
    {
        private const int Step = 30;  // space between pattern shapes
        private const int Inset = 7;  // pattern distance from the edge

        public static void Draw(Graphics g, Size size, EnemyFrameStyle style)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = size.Width, h = size.Height;
            var dim = Color.FromArgb(150, style.Color);

            // Main border (thicker for higher tiers); legendaries and bosses get a second outer line.
            using (var pen = new Pen(style.Color, style.Thickness))
                g.DrawRectangle(pen, style.Thickness / 2f, style.Thickness / 2f, w - style.Thickness, h - style.Thickness);
            if (style.Thickness >= 5)
                using (var outer = new Pen(style.TierColor, 1))
                    g.DrawRectangle(outer, style.Thickness + 2, style.Thickness + 2, w - 2 * style.Thickness - 5, h - 2 * style.Thickness - 5);

            // Family pattern along the top and bottom edges, skipping the corners.
            using (var pen = new Pen(dim, 2))
            using (var brush = new SolidBrush(dim))
            {
                for (int x = 40; x < w - 40; x += Step)
                {
                    DrawMotif(g, pen, brush, style.Motif, x, Inset + style.Thickness, up: true);
                    DrawMotif(g, pen, brush, style.Motif, x, h - Inset - style.Thickness, up: false);
                }
            }

            // Elite / legendary / boss: corner wings and a tag in the bottom-right corner.
            if (!string.IsNullOrEmpty(style.TierLabel))
            {
                using var wing = new SolidBrush(style.TierColor);
                int s = style.TierLabel == "ELITE" ? 22 : 30;
                g.FillPolygon(wing, new[] { new Point(0, 0), new Point(s, 0), new Point(0, s) });
                g.FillPolygon(wing, new[] { new Point(w, 0), new Point(w - s, 0), new Point(w, s) });
                g.FillPolygon(wing, new[] { new Point(0, h), new Point(s, h), new Point(0, h - s) });
                g.FillPolygon(wing, new[] { new Point(w, h), new Point(w - s, h), new Point(w, h - s) });

                using var font = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel);
                var text = $"★ {style.TierLabel} ★";
                var ts = g.MeasureString(text, font);
                var tag = new RectangleF(w - ts.Width - 34, h - ts.Height - 14, ts.Width + 12, ts.Height + 2);
                using (var back = new SolidBrush(Color.FromArgb(200, 20, 14, 10))) g.FillRectangle(back, tag);
                using (var tagPen = new Pen(style.TierColor, 1)) g.DrawRectangle(tagPen, tag.X, tag.Y, tag.Width, tag.Height);
                using var tb = new SolidBrush(style.TierColor);
                g.DrawString(text, font, tb, tag.X + 6, tag.Y + 1);
            }

            // Family name in the bottom-left corner, so players learn what the patterns mean.
            using (var font = new Font("Segoe UI", 13f, FontStyle.Italic, GraphicsUnit.Pixel))
            using (var fb = new SolidBrush(style.Color))
                g.DrawString(style.Family, font, fb, 30, h - 34);

            g.SmoothingMode = SmoothingMode.None;
        }

        /// <summary>One small pattern shape centred at (x, y). "up" means it is on the top edge.</summary>
        private static void DrawMotif(Graphics g, Pen pen, Brush brush, FrameMotif motif, int x, int y, bool up)
        {
            int d = up ? -1 : 1; // points away from the middle of the card
            switch (motif)
            {
                case FrameMotif.Bones:
                    g.DrawLine(pen, x - 6, y, x + 6, y);
                    g.FillEllipse(brush, x - 9, y - 3, 5, 5); g.FillEllipse(brush, x - 9, y - 1, 5, 5);
                    g.FillEllipse(brush, x + 5, y - 3, 5, 5); g.FillEllipse(brush, x + 5, y - 1, 5, 5);
                    break;
                case FrameMotif.Claws:
                    for (int i = -1; i <= 1; i++) g.DrawLine(pen, x + i * 5 - 3, y - 4, x + i * 5 + 3, y + 4);
                    break;
                case FrameMotif.Rivets:
                    g.FillEllipse(brush, x - 3, y - 3, 6, 6);
                    break;
                case FrameMotif.Flames:
                    g.FillPolygon(brush, new[] { new Point(x - 5, y), new Point(x + 5, y), new Point(x + 1, y + 9 * d), new Point(x - 1, y + 5 * d) });
                    break;
                case FrameMotif.Scales:
                    g.DrawArc(pen, x - 7, y - 5, 14, 10, up ? 0 : 180, 180);
                    break;
                case FrameMotif.Spikes:
                    g.FillPolygon(brush, new[] { new Point(x - 4, y), new Point(x + 4, y), new Point(x, y + 11 * d) });
                    break;
                case FrameMotif.Stars:
                    g.DrawLine(pen, x - 5, y, x + 5, y); g.DrawLine(pen, x, y - 5, x, y + 5);
                    g.FillEllipse(brush, x - 2, y - 2, 4, 4);
                    break;
                case FrameMotif.Spores:
                    int r = (x / Step) % 2 == 0 ? 6 : 4;
                    g.FillEllipse(brush, x - r / 2, y - r / 2, r, r);
                    break;
                case FrameMotif.Waves:
                    g.DrawBezier(pen, x - 15, y, x - 8, y - 6, x - 2, y + 6, x + 15, y);
                    break;
                case FrameMotif.Zigzag:
                    g.DrawLines(pen, new[] { new Point(x - 15, y), new Point(x - 7, y - 4), new Point(x, y + 4), new Point(x + 7, y - 4), new Point(x + 15, y) });
                    break;
            }
        }
    }
}
