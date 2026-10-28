using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// A control that is drawn in design units (the 1920x1080 layout), like the hero card or the zone picture.
    ///
    /// Drawing code can then use plain numbers ("the portrait is 120 wide") and never think about scaling.
    /// When the game is scaled, the picture is drawn at design size and stretched to the real size.
    /// </summary>
    internal abstract class DesignControl : Control
    {
        protected DesignControl()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = UITheme.COL_PANEL;
        }

        // When the game is scaled, the stretched picture is kept until something changes, so buttons
        // on top of it can copy their background from it (see PaintChildBackground).
        private Bitmap? _picture;
        private bool _stale = true;

        protected override void OnInvalidated(InvalidateEventArgs e)
        {
            _stale = true;
            base.OnInvalidated(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (UiFit.Scale == 1f) { PaintDesign(e.Graphics, Width, Height); return; }
            if (Picture() is Bitmap picture) e.Graphics.DrawImageUnscaled(picture, 0, 0);
        }

        /// <summary>
        /// Draws the part of this control that is behind <paramref name="child"/>, so a button with
        /// rounded corners shows the right thing through them (the normal Windows way leaves specks
        /// on these controls). False = use the normal Windows way.
        /// </summary>
        internal bool PaintChildBackground(Graphics g, Control child)
        {
            if (Picture() is not Bitmap picture) return false;
            g.DrawImageUnscaled(picture, -child.Left, -child.Top);
            return true;
        }

        private Bitmap? Picture()
        {
            if (Width < 1 || Height < 1) return null;
            if (!_stale && _picture != null && _picture.Size == Size) return _picture;
            int w = Math.Max(1, UiFit.D(Width)), h = Math.Max(1, UiFit.D(Height));
            using var design = new Bitmap(w, h);
            using (var dg = Graphics.FromImage(design)) PaintDesign(dg, w, h);
            _picture?.Dispose();
            _picture = new Bitmap(Width, Height);
            using (var pg = Graphics.FromImage(_picture))
            {
                pg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                pg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                pg.DrawImage(design, new Rectangle(0, 0, Width, Height));
            }
            _stale = false;
            return _picture;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _picture?.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>Draw everything here, at design size (<paramref name="width"/> x <paramref name="height"/>).</summary>
        protected abstract void PaintDesign(Graphics g, int width, int height);

        /// <summary>Left-aligned text on one line, cut off with "…" if it is too long.</summary>
        protected static void DrawText(Graphics g, string text, Font font, Color color, int x, int y, int w)
            => TextRenderer.DrawText(g, text, font, new Rectangle(x, y, w, font.Height + 4), color,
                   TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        /// <summary>Text with a one-pixel black shadow, like WoW headings.</summary>
        protected static void DrawShadowText(Graphics g, string text, Font font, Color color, Rectangle r, TextFormatFlags flags, int shadow = 1)
        {
            flags |= TextFormatFlags.NoPadding;
            var s = r; s.Offset(shadow, shadow);
            TextRenderer.DrawText(g, text, font, s, Color.Black, flags);
            TextRenderer.DrawText(g, text, font, r, color, flags);
        }

        protected static float Fraction(int value, int max) => max > 0 ? Math.Clamp((float)value / max, 0f, 1f) : 0f;
    }
}
