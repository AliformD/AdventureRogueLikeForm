using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// One choice on the hub, drawn like a line in WoW's quest log: an icon in a beveled slot,
    /// a gold title, a short description, and on the right a button (plus a level shield or a
    /// "locked" progress bar when the choice needs one).
    /// </summary>
    internal sealed class QuestRow : DesignControl
    {
        private static readonly Font TitleFont = UiFonts.Ui(34f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font DescFont  = new("Segoe UI", 18f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font SmallFont = new("Segoe UI", 15f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font ShieldFont = UiFonts.Ui(32f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font ShieldLabel = new("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Pixel);

        private readonly string _title, _icon;
        private readonly Color _tint, _glow;
        private readonly int _buttonW;
        private string _description;
        private bool _highlight, _locked, _levelMet = true;
        private float _progress;
        private string _progressText = "";
        private int _level;

        /// <summary>The button on the right (Venture Forth, Make Camp, Challenge).</summary>
        public MmoButton Button { get; }

        /// <param name="tint">The icon slot's colour.</param>
        /// <param name="glow">The icon's colour.</param>
        public QuestRow(string title, string description, string icon, Color tint, Color glow,
            string buttonText, MmoButtonStyle buttonStyle, Size size, int buttonW = 280)
        {
            _title = title; _description = description; _icon = icon; _tint = tint; _glow = glow; _buttonW = buttonW;
            Size = size;
            Button = new MmoButton
            {
                Text = buttonText,
                Style = buttonStyle,
                Font = UiFonts.Ui(buttonStyle == MmoButtonStyle.Red ? 19f : 16f),
                Size = new Size(buttonW, 70),
                Location = new Point(size.Width - 28 - buttonW, (size.Height - 70) / 2),
            };
            Controls.Add(Button);
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string Description { get => _description; set { _description = value; Invalidate(); } }

        /// <summary>Gold edge and a warm glow: the choice you'll want most right now.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Highlight { get => _highlight; set { _highlight = value; Invalidate(); } }

        /// <summary>Greyed out, with the button hidden and the progress bar shown instead.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Locked
        {
            get => _locked;
            set { _locked = value; Button.Visible = !value; Invalidate(); }
        }

        /// <summary>The "locked" progress bar (0 to 1) and the words above it.</summary>
        public void SetProgress(float fraction, string text)
        {
            _progress = Math.Clamp(fraction, 0f, 1f);
            _progressText = text;
            Invalidate();
        }

        /// <summary>A level shield left of the button (0 = none). Red if your level is too low.</summary>
        public void SetLevel(int level, bool met)
        {
            _level = level;
            _levelMet = met;
            Invalidate();
        }

        protected override void PaintDesign(Graphics g, int w, int h)
        {
            var all = new Rectangle(0, 0, w, h);
            g.Clear(UITheme.COL_BG);
            UiArt.FillStone(g, all);
            Color top = _highlight ? Color.FromArgb(200, 64, 46, 22) : Color.FromArgb(150, 20, 17, 14);
            Color bottom = _highlight ? Color.FromArgb(200, 30, 22, 12) : Color.FromArgb(170, 10, 8, 7);
            using (var shade = new LinearGradientBrush(new Rectangle(0, -1, w, h + 2), top, bottom, 90f)) g.FillRectangle(shade, all);
            MmoSkin.DrawFrame(g, all, _highlight ? MmoSkin.GoldHi : Color.FromArgb(90, 80, 64), 2);

            // The icon slot.
            int slot = Math.Min(108, h - 36);
            var sr = new Rectangle(26, (h - slot) / 2, slot, slot);
            Color tint = _locked ? Color.FromArgb(60, 64, 60) : _tint;
            Color glow = _locked ? Color.FromArgb(150, 160, 150) : _glow;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var ink = new SolidBrush(MmoSkin.Ink)) { using var p = MmoSkin.Rounded(sr, 6); g.FillPath(ink, p); }
            using (var rim = new LinearGradientBrush(new Rectangle(sr.X, sr.Y - 1, sr.Width, sr.Height + 2), Color.FromArgb(232, 216, 168), Color.FromArgb(58, 46, 24), 90f))
            { using var p = MmoSkin.Rounded(Rectangle.Inflate(sr, -1, -1), 5); g.FillPath(rim, p); }
            var face = Rectangle.Inflate(sr, -4, -4);
            using (var p = MmoSkin.Rounded(face, 4))
            using (var body = new PathGradientBrush(p)
            {
                CenterPoint = new PointF(face.X + face.Width / 2f, face.Y + face.Height * .4f),
                CenterColor = MmoSkin.Scale(tint, 1.3f),
                SurroundColors = new[] { MmoSkin.Scale(tint, .25f) },
                FocusScales = new PointF(.2f, .2f),
            })
                g.FillPath(body, p);
            int icon = (int)(face.Width * .62f);
            UiArt.DrawGlowingIcon(g, _icon, new Rectangle(face.X + (face.Width - icon) / 2, face.Y + (face.Height - icon) / 2, icon, icon),
                MmoSkin.Lighten(glow, .35f), glow);
            g.SmoothingMode = SmoothingMode.None;

            // Title and description. Leave room on the right for the button, shield or progress bar.
            int x = sr.Right + 30;
            int reserve = _locked ? 420 : 28 + _buttonW + (_level > 0 ? 130 : 0) + 30;
            int textW = w - x - reserve;
            DrawShadowText(g, _title, TitleFont, _locked ? Color.FromArgb(160, 150, 128) : UiArt.WowYellow,
                new Rectangle(x, h / 2 - TitleFont.Height - 2, textW, TitleFont.Height + 4), TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, _description, DescFont, new Rectangle(x, h / 2 + 8, textW, DescFont.Height * 2 + 4),
                _locked ? Color.FromArgb(150, 142, 126) : Color.FromArgb(210, 200, 178),
                TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            if (_locked)
            {
                int bw = 360, bx = w - 28 - bw;
                UiArt.DrawIcon(g, "lock", new Rectangle(bx, h / 2 - 32, 20, 20), Color.FromArgb(170, 160, 140));
                DrawText(g, _progressText, SmallFont, Color.FromArgb(190, 180, 160), bx + 28, h / 2 - 32, bw - 28);
                MmoSkin.DrawBar(g, new Rectangle(bx, h / 2 - 2, bw, 20), _progress, MmoSkin.Gold);
            }
            else if (_level > 0)
                DrawShield(g, new Rectangle(w - 28 - _buttonW - 120, h / 2 - 48, 84, 96));
        }

        /// <summary>A heraldic shield with the level number on it, like WoW's achievement points.</summary>
        private void DrawShield(Graphics g, Rectangle r)
        {
            using var path = new GraphicsPath();
            path.AddLine(r.X, r.Y + r.Height * .12f, r.X + r.Width / 2f, r.Y);
            path.AddLine(r.X + r.Width / 2f, r.Y, r.Right, r.Y + r.Height * .12f);
            path.AddLine(r.Right, r.Y + r.Height * .12f, r.Right, r.Y + r.Height * .5f);
            path.AddBezier(r.Right, r.Y + r.Height * .5f, r.Right, r.Y + r.Height * .78f, r.X + r.Width * .7f, r.Bottom - r.Height * .08f, r.X + r.Width / 2f, r.Bottom);
            path.AddBezier(r.X + r.Width / 2f, r.Bottom, r.X + r.Width * .3f, r.Bottom - r.Height * .08f, r.X, r.Y + r.Height * .78f, r.X, r.Y + r.Height * .5f);
            path.CloseFigure();

            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color hi = _levelMet ? MmoSkin.GoldHi : Color.FromArgb(255, 150, 130);
            Color lo = _levelMet ? MmoSkin.GoldLo : Color.FromArgb(110, 16, 10);
            using (var ink = new Pen(MmoSkin.Ink, 6)) g.DrawPath(ink, path);
            using (var rim = new LinearGradientBrush(r, hi, lo, 60f)) g.FillPath(rim, path);
            using (var inner = (GraphicsPath)path.Clone())
            {
                using var m = new Matrix();
                m.Translate(r.X + r.Width / 2f, r.Y + r.Height / 2f);
                m.Scale(.8f, .82f);
                m.Translate(-(r.X + r.Width / 2f), -(r.Y + r.Height / 2f));
                inner.Transform(m);
                using var dark = new LinearGradientBrush(r, Color.FromArgb(52, 40, 26), Color.FromArgb(18, 13, 8), 90f);
                g.FillPath(dark, inner);
            }
            g.SmoothingMode = SmoothingMode.None;

            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.SingleLine;
            DrawShadowText(g, _level.ToString(), ShieldFont, _levelMet ? UiArt.WowYellow : Color.FromArgb(255, 120, 100),
                new Rectangle(r.X, r.Y + 16, r.Width, ShieldFont.Height + 4), flags);
            TextRenderer.DrawText(g, "LEVEL", ShieldLabel, new Rectangle(r.X, r.Y + 60, r.Width, 14), Color.FromArgb(200, 186, 150),
                flags | TextFormatFlags.NoPadding);
        }
    }
}
