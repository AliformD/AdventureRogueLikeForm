using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// A WoW-style window: stone inside, a metal edge, and (if it has a title) a small
    /// framed name plate at the top with gold diamonds either side, like "◆ Game Menu ◆".
    /// Put buttons and labels in it like any Panel.
    /// </summary>
    internal sealed class MmoWindow : Panel
    {
        private Font? _titleFont;

        /// <summary>The name on the plate at the top (empty = no plate).</summary>
        public string Title { get; }

        /// <summary>The colour of the thin line inside the metal edge.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Color Band { get; set; } = MmoSkin.Gold;

        /// <summary>How far down (in design units) the first control should go, below the title plate.</summary>
        public int ContentTop => string.IsNullOrEmpty(Title) ? 20 : 84;

        public MmoWindow(string title = "")
        {
            Title = title;
            DoubleBuffered = true;
            BackColor = UITheme.COL_PANEL;
            if (UiArt.Stone is Image stone) { BackgroundImage = stone; BackgroundImageLayout = ImageLayout.Tile; }
            Disposed += (s, e) => _titleFont?.Dispose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            MmoSkin.DrawFrame(g, ClientRectangle, Band, Math.Max(2, UiFit.S(3)));
            if (string.IsNullOrEmpty(Title)) return;

            // The plate is sized in design units and scaled like the rest of the screen.
            _titleFont ??= UiFonts.Ui(24f * UiFit.Scale, FontStyle.Regular, GraphicsUnit.Pixel);
            int textW = TextRenderer.MeasureText(g, Title, _titleFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            int plateW = textW + UiFit.S(96), plateH = UiFit.S(50);
            var plate = new Rectangle((Width - plateW) / 2, UiFit.S(16), plateW, plateH);

            using (var fill = new LinearGradientBrush(plate, Color.FromArgb(40, 32, 24), Color.FromArgb(14, 11, 8), 90f))
                g.FillRectangle(fill, plate);
            MmoSkin.DrawFrame(g, plate, MmoSkin.Gold, Math.Max(2, UiFit.S(2)));

            int d = UiFit.S(8), mid = plate.Y + plate.Height / 2;
            Diamond(g, plate.X + UiFit.S(26), mid, d);
            Diamond(g, plate.Right - UiFit.S(26), mid, d);

            var textRect = new Rectangle(plate.X, plate.Y, plate.Width, plate.Height);
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            var shadow = textRect; shadow.Offset(1, 1);
            TextRenderer.DrawText(g, Title, _titleFont, shadow, Color.Black, flags);
            TextRenderer.DrawText(g, Title, _titleFont, textRect, UiArt.WowYellow, flags);
        }

        /// <summary>A small gold diamond centred on (x, y).</summary>
        internal static void Diamond(Graphics g, int x, int y, int size)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var pts = new[] { new Point(x, y - size), new Point(x + size, y), new Point(x, y + size), new Point(x - size, y) };
            using (var b = new LinearGradientBrush(new Rectangle(x - size, y - size, size * 2, size * 2), MmoSkin.GoldHi, MmoSkin.GoldLo, 60f))
                g.FillPolygon(b, pts);
            using (var p = new Pen(MmoSkin.Ink, 1)) g.DrawPolygon(p, pts);
            g.SmoothingMode = old;
        }
    }
}
