using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// A WoW-style tick box: a small dark square with a bronze rim and a gold tick when it's on.
    /// Clicking it raises Click. The screen decides what that means and sets <see cref="Checked"/>.
    /// </summary>
    internal sealed class MmoCheckBox : Control
    {
        private bool _checked, _hover;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Checked
        {
            get => _checked;
            set { _checked = value; Invalidate(); }
        }

        public MmoCheckBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            ForeColor = UiArt.WowYellow;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnClick(EventArgs e)
        {
            if (AudioManager.IsInitialized) AudioManager.Instance.PlaySound(SoundRole.MenuButtonClick);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int size = Math.Min(Height - 2, UiFit.S(30));
            var box = new Rectangle(1, (Height - size) / 2, size, size);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var ink = new SolidBrush(MmoSkin.Ink)) { using var p = MmoSkin.Rounded(box, 3); g.FillPath(ink, p); }
            using (var rim = new Pen(_hover ? MmoSkin.RimLit : MmoSkin.Rim, Math.Max(1, UiFit.S(2))))
            { using var p = MmoSkin.Rounded(RectangleF.Inflate(box, -2, -2), 2); g.DrawPath(rim, p); }
            if (_checked)
                UiArt.DrawGlowingIcon(g, "check", Rectangle.Inflate(box, -size / 6, -size / 6), UiArt.WowYellow, MmoSkin.Gold);
            g.SmoothingMode = SmoothingMode.None;

            var text = new Rectangle(box.Right + UiFit.S(10), 0, Width - box.Right - UiFit.S(10), Height);
            var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            var shadow = text; shadow.Offset(1, 1);
            TextRenderer.DrawText(g, Text, Font, shadow, Color.Black, flags);
            TextRenderer.DrawText(g, Text, Font, text, _hover ? MmoSkin.Lighten(ForeColor, .3f) : ForeColor, flags);
        }
    }
}
