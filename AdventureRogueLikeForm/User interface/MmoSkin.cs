using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// The "Classic MMO" look Angel picked (Work Notes 3): carved wood, bronze and gold trim,
    /// warm parchment text. Shared drawing helpers used by every screen.
    /// </summary>
    internal static class MmoSkin
    {
        public static readonly Color Bronze   = Color.FromArgb(138, 106, 50);
        public static readonly Color Gold     = Color.FromArgb(255, 215, 122);
        public static readonly Color Ink      = Color.FromArgb(8, 5, 3);

        /// <summary>Serif font for big titles (Palatino ships with Windows; falls back if missing).</summary>
        public static Font TitleFont(float points)
            => new Font(HasFont("Palatino Linotype") ? "Palatino Linotype" : "Georgia", points, FontStyle.Bold);

        private static bool HasFont(string name)
        {
            using var f = new Font(name, 10f);
            return string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase);
        }

        public static Color Lighten(Color c, float amount)
            => Color.FromArgb(c.A, Mix(c.R, 255, amount), Mix(c.G, 255, amount), Mix(c.B, 255, amount));

        /// <summary>Multiplies the colour (1.5 = 50% brighter, 0.5 = half as bright), keeping its hue.</summary>
        public static Color Scale(Color c, float factor)
            => Color.FromArgb(c.A, Math.Clamp((int)(c.R * factor), 0, 255), Math.Clamp((int)(c.G * factor), 0, 255), Math.Clamp((int)(c.B * factor), 0, 255));

        public static Color Darken(Color c, float amount)
            => Color.FromArgb(c.A, Mix(c.R, 0, amount), Mix(c.G, 0, amount), Mix(c.B, 0, amount));

        private static int Mix(int from, int to, float t) => (int)Math.Round(from + (to - from) * Math.Clamp(t, 0f, 1f));

        /// <summary>
        /// The carved frame used on cards and panels: a dark outline, a bronze band,
        /// a thin gold highlight on top and small gold studs in the corners.
        /// </summary>
        public static void DrawFrame(Graphics g, Rectangle r, Color band, int thickness = 3)
        {
            if (r.Width < 8 || r.Height < 8) return;
            using (var ink = new Pen(Ink, 1)) g.DrawRectangle(ink, r.X, r.Y, r.Width - 1, r.Height - 1);
            using (var pen = new Pen(band, thickness) { Alignment = PenAlignment.Inset })
                g.DrawRectangle(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
            using (var hi = new Pen(Color.FromArgb(70, Gold), 1))
                g.DrawLine(hi, r.X + thickness + 1, r.Y + thickness + 1, r.Right - thickness - 2, r.Y + thickness + 1);
            using (var ink = new Pen(Color.FromArgb(160, Ink), 1))
                g.DrawRectangle(ink, r.X + thickness + 1, r.Y + thickness + 1, r.Width - thickness * 2 - 3, r.Height - thickness * 2 - 3);

            int s = thickness + 3;
            using var stud = new SolidBrush(Lighten(band, 0.35f));
            foreach (var p in new[] { new Point(r.X, r.Y), new Point(r.Right - s, r.Y), new Point(r.X, r.Bottom - s), new Point(r.Right - s, r.Bottom - s) })
                g.FillRectangle(stud, p.X, p.Y, s, s);
        }

        /// <summary>Hooks a panel so it draws the carved frame around its edge.</summary>
        public static void AddFrame(Control c, Color? band = null, int thickness = 3)
            => c.Paint += (s, e) => DrawFrame(e.Graphics, c.ClientRectangle, band ?? Bronze, thickness);

        /// <summary>Makes a bar fill look glossy (lighter top half), like WoW unit frames.</summary>
        public static void AddGloss(Control fill)
            => fill.Paint += (s, e) =>
            {
                if (fill.Height < 2) return;
                using var gloss = new SolidBrush(Color.FromArgb(55, 255, 255, 255));
                e.Graphics.FillRectangle(gloss, 0, 0, fill.Width, fill.Height * 2 / 5);
                using var shade = new SolidBrush(Color.FromArgb(60, 0, 0, 0));
                e.Graphics.FillRectangle(shade, 0, fill.Height * 3 / 4, fill.Width, fill.Height - fill.Height * 3 / 4);
            };

        /// <summary>Gives a bar's track a dark inset with a black edge.</summary>
        public static void StyleTrack(Panel track)
        {
            track.BackColor = Color.FromArgb(26, 15, 11);
            track.Paint += (s, e) =>
            {
                using var pen = new Pen(Ink, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, track.Width - 1, track.Height - 1);
            };
        }
    }

    /// <summary>
    /// A button in the Classic MMO look: a wooden (or coloured) gradient, a bronze frame that
    /// glows gold when you hover, and a press-down effect. It plays the hover and click sounds
    /// itself, so every button in the game gets them.
    ///
    /// <see cref="Control.BackColor"/> is the base colour and <see cref="Control.ForeColor"/> the text,
    /// so code that changes them (cooldowns, disabled spells) still works.
    /// </summary>
    internal class MmoButton : Button
    {
        /// <summary>The frame colour when not hovered.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Color FrameColor { get; set; } = MmoSkin.Bronze;

        /// <summary>Small number badge in the top-left corner, like an action bar key (0 = none).</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int KeyNumber { get; set; }

        private bool _hover, _down;

        public MmoButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            BackColor = Color.FromArgb(58, 45, 31);
            ForeColor = MmoSkin.Gold;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            if (Enabled && AudioManager.IsInitialized) AudioManager.Instance.PlaySound(SoundRole.ButtonHover);
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hover = _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnClick(EventArgs e)
        {
            if (AudioManager.IsInitialized) AudioManager.Instance.PlaySound(SoundRole.MenuButtonClick);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = ClientRectangle;
            if (r.Width < 4 || r.Height < 4) return;

            bool lit = _hover && Enabled;
            var baseColor = BackColor.A == 0 ? Color.FromArgb(58, 45, 31) : BackColor;
            // Keep the colour's warmth: scale it brighter/darker instead of mixing in white.
            var top = MmoSkin.Scale(baseColor, lit ? 1.75f : 1.35f);
            var bottom = MmoSkin.Scale(baseColor, _down ? 0.45f : 0.6f);
            if (_down) (top, bottom) = (bottom, top);
            using (var brush = new LinearGradientBrush(r, top, bottom, 90f))
                g.FillRectangle(brush, r);

            // Gold glow inside the frame on hover.
            if (lit)
                using (var glow = new Pen(Color.FromArgb(70, MmoSkin.Gold), 6) { Alignment = PenAlignment.Inset })
                    g.DrawRectangle(glow, 2, 2, Width - 4, Height - 4);

            MmoSkin.DrawFrame(g, r, lit ? MmoSkin.Gold : FrameColor, Height >= 60 ? 3 : 2);

            var textRect = new Rectangle(r.X + Padding.Left + 8, r.Y + Padding.Top + 3,
                                         r.Width - Padding.Horizontal - 16, r.Height - Padding.Vertical - 6);
            if (_down) textRect.Offset(1, 1);
            var color = Enabled ? (lit ? MmoSkin.Lighten(ForeColor, 0.25f) : ForeColor) : Color.FromArgb(120, 110, 95);
            // Windows only centres single lines up and down, so centre wrapped text by hand.
            var flags = Flags(TextAlign);
            if ((flags & TextFormatFlags.VerticalCenter) != 0)
            {
                flags &= ~TextFormatFlags.VerticalCenter;
                int h = TextRenderer.MeasureText(g, Text, Font, new Size(textRect.Width, int.MaxValue), flags).Height;
                textRect = new Rectangle(textRect.X, textRect.Y + Math.Max(0, (textRect.Height - h) / 2), textRect.Width, Math.Min(h, textRect.Height));
            }
            TextRenderer.DrawText(g, Text, Font, textRect, color, flags);

            if (KeyNumber > 0)
            {
                var keyFont = new Font(Font.FontFamily, Math.Max(7f, Font.Size * 0.7f), FontStyle.Bold, Font.Unit);
                var size = TextRenderer.MeasureText(g, KeyNumber.ToString(), keyFont);
                var badge = new Rectangle(4, 4, size.Width + 2, size.Height);
                using (var b = new SolidBrush(Color.FromArgb(200, MmoSkin.Ink))) g.FillRectangle(b, badge);
                TextRenderer.DrawText(g, KeyNumber.ToString(), keyFont, badge, MmoSkin.Gold,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                keyFont.Dispose();
            }

            // Greyed out while it can't be used (cooldown, not enough resource).
            if (!Enabled)
                using (var veil = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillRectangle(veil, r);
        }

        private static TextFormatFlags Flags(ContentAlignment a)
        {
            var f = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
            f |= a switch
            {
                ContentAlignment.TopLeft or ContentAlignment.MiddleLeft or ContentAlignment.BottomLeft => TextFormatFlags.Left,
                ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => TextFormatFlags.Right,
                _ => TextFormatFlags.HorizontalCenter,
            };
            f |= a switch
            {
                ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight => TextFormatFlags.Top,
                ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => TextFormatFlags.Bottom,
                _ => TextFormatFlags.VerticalCenter,
            };
            return f;
        }
    }
}
