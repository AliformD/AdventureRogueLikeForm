using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// The "Ironforge" look Angel picked (reskin, Oct 2026): WoW-style windows with a layered metal
    /// edge and dark stone inside, red-and-gold buttons, beveled icon slots and glossy bars.
    /// Shared drawing helpers used by every screen.
    /// </summary>
    internal static class MmoSkin
    {
        public static readonly Color Bronze   = Color.FromArgb(138, 106, 50);
        public static readonly Color Gold     = Color.FromArgb(226, 174, 60);
        public static readonly Color GoldHi   = Color.FromArgb(255, 241, 184);
        public static readonly Color GoldLo   = Color.FromArgb(122, 79, 16);
        public static readonly Color Ink      = Color.FromArgb(5, 4, 3);

        // The metal edge of windows: light at the top-left, dark in the middle, light again at the bottom.
        public static readonly Color SteelHi  = Color.FromArgb(201, 194, 180);
        public static readonly Color Steel    = Color.FromArgb(110, 104, 95);
        public static readonly Color SteelLo  = Color.FromArgb(43, 39, 35);
        // The thin rim around buttons and slots.
        public static readonly Color Rim      = Color.FromArgb(138, 122, 90);
        public static readonly Color RimLit   = Color.FromArgb(226, 194, 122);

        /// <summary>Big title font (Cinzel Bold, shipped with the game).</summary>
        public static Font TitleFont(float points) => UiFonts.Title(points);

        public static Color Lighten(Color c, float amount)
            => Color.FromArgb(c.A, Mix(c.R, 255, amount), Mix(c.G, 255, amount), Mix(c.B, 255, amount));

        /// <summary>Multiplies the colour (1.5 = 50% brighter, 0.5 = half as bright), keeping its hue.</summary>
        public static Color Scale(Color c, float factor)
            => Color.FromArgb(c.A, Math.Clamp((int)(c.R * factor), 0, 255), Math.Clamp((int)(c.G * factor), 0, 255), Math.Clamp((int)(c.B * factor), 0, 255));

        public static Color Darken(Color c, float amount)
            => Color.FromArgb(c.A, Mix(c.R, 0, amount), Mix(c.G, 0, amount), Mix(c.B, 0, amount));

        private static int Mix(int from, int to, float t) => (int)Math.Round(from + (to - from) * Math.Clamp(t, 0f, 1f));

        /// <summary>A rectangle with rounded corners (radius in pixels).</summary>
        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d < 1) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void Fill(Graphics g, RectangleF r, float radius, Brush brush)
        {
            using var p = Rounded(r, radius);
            g.FillPath(brush, p);
        }

        private static void Fill(Graphics g, RectangleF r, float radius, Color color)
        {
            using var b = new SolidBrush(color);
            Fill(g, r, radius, b);
        }

        private static LinearGradientBrush Gradient(RectangleF r, Color[] colors, float[] stops, float angle = 90f)
        {
            var area = new RectangleF(r.X, r.Y - 1, Math.Max(1, r.Width), Math.Max(1, r.Height) + 2); // avoids a seam on the last row
            return new LinearGradientBrush(area, colors[0], colors[^1], angle)
            {
                InterpolationColors = new ColorBlend { Colors = colors, Positions = stops },
            };
        }

        /// <summary>
        /// The window edge used on panels and cards: a black outline, a band of brushed metal,
        /// another black line, and a faint line of <paramref name="band"/> (gold by default) inside it.
        /// </summary>
        public static void DrawFrame(Graphics g, Rectangle r, Color band, int thickness = 3)
        {
            if (r.Width < 8 || r.Height < 8) return;
            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float metal = Math.Max(3, thickness + 2), radius = 6;
            var outer = new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1);

            using (var path = new GraphicsPath { FillMode = FillMode.Alternate })
            using (var outerPath = Rounded(outer, radius))
            using (var innerPath = Rounded(RectangleF.Inflate(outer, -metal, -metal), Math.Max(1, radius - metal / 2)))
            {
                path.AddPath(outerPath, false);
                path.AddPath(innerPath, false);
                using var steel = Gradient(outer, new[] { SteelHi, Steel, SteelLo, Steel, Color.FromArgb(154, 147, 132) }, new[] { 0f, .22f, .5f, .78f, 1f }, 80f);
                g.FillPath(steel, path);
            }
            using (var ink = new Pen(Ink, 1.2f))
            {
                using var o = Rounded(outer, radius);
                g.DrawPath(ink, o);
                using var i = Rounded(RectangleF.Inflate(outer, -metal, -metal), Math.Max(1, radius - metal / 2));
                g.DrawPath(ink, i);
            }
            using (var hi = new Pen(Color.FromArgb(40, 255, 255, 255), 1f))
            {
                using var o = Rounded(RectangleF.Inflate(outer, -1.2f, -1.2f), radius - 1);
                g.DrawPath(hi, o);
            }
            using (var accent = new Pen(Color.FromArgb(70, band), 1f))
            {
                using var a = Rounded(RectangleF.Inflate(outer, -metal - 2.5f, -metal - 2.5f), Math.Max(1, radius - metal / 2 - 1));
                g.DrawPath(accent, a);
            }
            g.SmoothingMode = oldSmooth;
        }

        /// <summary>
        /// Hooks a panel so it has the stone fill and the metal window edge.
        /// Labels inside it should have a transparent back colour so the stone shows through.
        /// </summary>
        public static void AddFrame(Control c, Color? band = null, int thickness = 3)
        {
            if (c is Panel p && p.BackgroundImage == null && UiArt.Stone is Image stone)
            {
                p.BackgroundImage = stone;
                p.BackgroundImageLayout = ImageLayout.Tile;
            }
            c.Paint += (s, e) => DrawFrame(e.Graphics, c.ClientRectangle, band ?? Gold, thickness);
        }

        /// <summary>Makes a bar fill look glossy like WoW unit frames: a bright top edge, a shaded bottom and a dark end cap.</summary>
        public static void AddGloss(Control fill)
            => fill.Paint += (s, e) =>
            {
                int w = fill.Width, h = fill.Height;
                if (h < 2 || w < 1) return;
                var g = e.Graphics;
                using (var gloss = new LinearGradientBrush(new Rectangle(0, 0, w, h / 2 + 1), Color.FromArgb(95, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), 90f))
                    g.FillRectangle(gloss, 0, 0, w, h / 2);
                using (var shade = new LinearGradientBrush(new Rectangle(0, h / 2, w, h - h / 2 + 1), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(110, 0, 0, 0), 90f))
                    g.FillRectangle(shade, 0, h / 2, w, h - h / 2);
                using (var top = new Pen(Color.FromArgb(120, 255, 255, 255))) g.DrawLine(top, 0, 0, w, 0);
                using (var cap = new Pen(Color.FromArgb(200, Ink))) g.DrawLine(cap, w - 1, 0, w - 1, h);
            };

        /// <summary>
        /// Draws a whole bar in one go (for custom-drawn controls): black outline, bronze rim,
        /// a dark inset track and a glossy fill, with optional centred text.
        /// </summary>
        public static void DrawBar(Graphics g, Rectangle r, float fraction, Color color, string? text = null, Font? font = null)
        {
            if (r.Width < 6 || r.Height < 4) return;
            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var o = new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1);
            float radius = Math.Min(3, r.Height / 3f);
            Fill(g, RectangleF.Inflate(o, 2, 2), radius + 2, Ink);
            Fill(g, RectangleF.Inflate(o, 1, 1), radius + 1, Color.FromArgb(107, 92, 64));
            using (var track = new LinearGradientBrush(new RectangleF(o.X, o.Y - 1, o.Width, o.Height + 2), Color.FromArgb(4, 2, 1), Color.FromArgb(28, 18, 12), 90f))
                Fill(g, o, radius, track);

            float pct = Math.Clamp(fraction, 0f, 1f);
            if (pct > 0)
            {
                var f = new RectangleF(o.X + 1, o.Y + 1, Math.Max(2, (o.Width - 2) * pct), o.Height - 2);
                using (var fill = new LinearGradientBrush(new RectangleF(f.X, f.Y - 1, f.Width, f.Height + 2), Lighten(color, .35f), Scale(color, .62f), 90f)
                { InterpolationColors = new ColorBlend { Colors = new[] { Lighten(color, .35f), color, Scale(color, .75f), Scale(color, .55f) }, Positions = new[] { 0f, .45f, .55f, 1f } } })
                    Fill(g, f, Math.Max(1, radius - 1), fill);
                using var shine = new Pen(Color.FromArgb(110, 255, 255, 255), 1);
                g.DrawLine(shine, f.X + 1, f.Y + .8f, f.Right - 1, f.Y + .8f);
            }
            g.SmoothingMode = oldSmooth;
            if (text != null && font != null)
            {
                var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
                var sr = r; sr.Offset(1, 1);
                TextRenderer.DrawText(g, text, font, sr, Color.Black, flags);
                TextRenderer.DrawText(g, text, font, r, Color.White, flags);
            }
        }

        /// <summary>Gives a bar's track a dark inset with a black edge and a bronze rim.</summary>
        public static void StyleTrack(Panel track)
        {
            track.BackColor = Color.FromArgb(12, 8, 6);
            track.Paint += (s, e) =>
            {
                var g = e.Graphics;
                using (var inset = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, track.Width), Math.Max(1, track.Height)), Color.FromArgb(4, 2, 1), Color.FromArgb(28, 18, 12), 90f))
                    g.FillRectangle(inset, 0, 0, track.Width, track.Height);
                using var rim = new Pen(Color.FromArgb(107, 92, 64), 1);
                g.DrawRectangle(rim, 0, 0, track.Width - 1, track.Height - 1);
            };
            track.Padding = new Padding(0);
        }
    }

    /// <summary>How an <see cref="MmoButton"/> looks.</summary>
    internal enum MmoButtonStyle
    {
        /// <summary>The classic WoW red button with yellow text. The default.</summary>
        Red,
        /// <summary>A dark stone button for less important actions (Back, Wait).</summary>
        Slate,
        /// <summary>A big card with the stone fill and metal edge (main menu choices, class picks). Text uses ForeColor.</summary>
        Card,
        /// <summary>An action-bar slot: a beveled square tinted by BackColor, with the key number in the corner.</summary>
        Slot,
    }

    /// <summary>
    /// A button in the Ironforge look. It glows on hover, presses down when clicked and plays
    /// the hover and click sounds itself, so every button in the game gets them.
    ///
    /// For Card and Slot buttons <see cref="Control.BackColor"/> tints the face and <see cref="Control.ForeColor"/>
    /// is the text, so code that changes them (cooldowns, disabled spells) still works.
    /// </summary>
    internal class MmoButton : Button
    {
        /// <summary>The faint inner line colour on Card buttons.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Color FrameColor { get; set; } = MmoSkin.Gold;

        /// <summary>Small number badge in the top-left corner, like an action bar key (0 = none).</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int KeyNumber { get; set; }

        /// <summary>The look. If nobody sets it, buttons with a key number are action-bar slots and the rest are red.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public MmoButtonStyle Style
        {
            get => _style ?? (KeyNumber > 0 ? MmoButtonStyle.Slot : MmoButtonStyle.Red);
            set { _style = value; Invalidate(); }
        }

        /// <summary>A small line icon (a name from Assets/Icons) drawn before the text, in the text colour.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string? IconName { get; set; }

        private MmoButtonStyle? _style;
        private bool _hover, _down;

        public MmoButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            BackColor = Color.FromArgb(58, 45, 31);
            ForeColor = UiArt.WowYellow;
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

            // The corners are rounded, so let whatever is behind the button show through them.
            // The Windows way of doing that leaves specks and coloured lines under Wine (and on some PCs),
            // so plain windows are filled with their colour and stone windows with the same stone, lined up.
            if (Parent is Form plain && plain.BackgroundImage == null) g.Clear(plain.BackColor);
            else if (Parent is DesignControl dc && dc.PaintChildBackground(g, this)) { }
            else if (Parent?.BackgroundImage is Image tile && Parent.BackgroundImageLayout == ImageLayout.Tile)
            {
                using var stone = new TextureBrush(tile, WrapMode.Tile);
                stone.TranslateTransform(-Left, -Top);
                g.FillRectangle(stone, r);
            }
            else ButtonRenderer.DrawParentBackground(g, r, this);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool lit = _hover && Enabled;

            Color text = Style switch
            {
                MmoButtonStyle.Red => UiArt.WowYellow,
                MmoButtonStyle.Slate => Color.FromArgb(232, 220, 192),
                _ => ForeColor,
            };
            if (lit) text = MmoSkin.Lighten(text, .3f);
            if (!Enabled) text = Color.FromArgb(130, 120, 104);

            switch (Style)
            {
                case MmoButtonStyle.Card: PaintCard(g, r, lit); break;
                case MmoButtonStyle.Slot: PaintSlot(g, r, lit); break;
                default: PaintPlate(g, r, lit, Style == MmoButtonStyle.Red && Enabled); break;
            }

            g.SmoothingMode = SmoothingMode.None;
            // Red and slate buttons stand on a small shadow and sink into it when pressed, so the text
            // is centred on the raised face and moves down with it.
            bool plate = Style is MmoButtonStyle.Red or MmoButtonStyle.Slate;
            int lift = plate ? Lift(r) : 0;
            var textRect = new Rectangle(r.X + Padding.Left + 8, r.Y + Padding.Top + 3,
                                         r.Width - Padding.Horizontal - 16, r.Height - lift - Padding.Vertical - 6);
            if (_down) textRect.Offset(plate ? 0 : 1, plate ? lift : 1);
            // Windows only centres single lines up and down, so centre wrapped text by hand.
            var flags = Flags(TextAlign);
            if ((flags & TextFormatFlags.VerticalCenter) != 0)
            {
                flags &= ~TextFormatFlags.VerticalCenter;
                int h = TextRenderer.MeasureText(g, Text, Font, new Size(textRect.Width, int.MaxValue), flags).Height;
                textRect = new Rectangle(textRect.X, textRect.Y + Math.Max(0, (textRect.Height - h) / 2), textRect.Width, Math.Min(h, textRect.Height));
            }
            // An icon goes just left of the (centred) text, so the pair stays centred together.
            if (!string.IsNullOrEmpty(IconName) && !Text.Contains('\n'))
            {
                int icon = (int)(Font.Height * .9f), gap = icon / 2;
                int textW = TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
                int left = textRect.X + Math.Max(0, (textRect.Width - icon - gap - textW) / 2);
                UiArt.DrawIcon(g, IconName, new Rectangle(left, textRect.Y + (textRect.Height - icon) / 2, icon, icon), text);
                textRect = new Rectangle(left + icon + gap, textRect.Y, textRect.Right - left - icon - gap, textRect.Height);
                flags = (flags & ~TextFormatFlags.HorizontalCenter) | TextFormatFlags.Left;
            }
            // A one-pixel black shadow under the text, like WoW.
            var shadow = textRect; shadow.Offset(1, 1);
            TextRenderer.DrawText(g, Text, Font, shadow, Color.FromArgb(Enabled ? 200 : 90, 0, 0, 0), flags);
            TextRenderer.DrawText(g, Text, Font, textRect, text, flags);

            if (KeyNumber > 0)
            {
                using var keyFont = new Font("Segoe UI", Math.Max(7f, Font.Size * 0.72f), FontStyle.Bold, Font.Unit);
                var spot = new Rectangle(6, 4, 30, 20);
                var kf = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding;
                TextRenderer.DrawText(g, KeyNumber.ToString(), keyFont, new Rectangle(spot.X + 1, spot.Y + 1, spot.Width, spot.Height), Color.Black, kf);
                TextRenderer.DrawText(g, KeyNumber.ToString(), keyFont, spot, Color.White, kf);
            }
        }

        /// <summary>How far a red or slate button stands up from its shadow (and sinks when pressed), in real pixels.</summary>
        private static int Lift(Rectangle r) => Math.Clamp((int)Math.Round(r.Height / 16f), 2, (int)Math.Ceiling(4 * UiFit.Scale));

        /// <summary>
        /// Red or slate plate, like an old WoW push button: it stands on a dark shadow, has a gold metal
        /// border that is lit at the top and dark at the bottom, and a glossy face. When pressed it sinks
        /// into the shadow, the border's light flips to the bottom and the top of the face falls into shade.
        /// </summary>
        private void PaintPlate(Graphics g, Rectangle r, bool lit, bool red)
        {
            float s = Math.Max(1f, UiFit.Scale);
            int lift = Lift(r);
            float radius = Math.Min(5 * s, r.Height / 5f);
            float bevel = Math.Clamp(r.Height / 12f, 2.5f, 5f * s);

            // The shadow it stands on, then the button itself (lifted, or pushed down into the shadow).
            var shadowRect = new RectangleF(r.X + 1, r.Y + lift, r.Width - 2, r.Height - lift - 1);
            if (!_down)
                using (var shadow = new SolidBrush(Color.FromArgb(170, 0, 0, 0))) { using var p = MmoSkin.Rounded(shadowRect, radius); g.FillPath(shadow, p); }
            var o = new RectangleF(r.X, r.Y + (_down ? lift : 0), r.Width - 1, r.Height - 1 - lift);

            using (var ink = new SolidBrush(MmoSkin.Ink)) { using var p = MmoSkin.Rounded(o, radius); g.FillPath(ink, p); }

            // Gold metal border: bright on top, dark underneath. Pressed flips it, so it looks pushed in.
            var rimRect = RectangleF.Inflate(o, -1, -1);
            Color rimTop = !Enabled ? Color.FromArgb(120, 112, 96) : lit ? MmoSkin.GoldHi : Color.FromArgb(236, 204, 128);
            Color rimMid = !Enabled ? Color.FromArgb(82, 76, 66) : lit ? MmoSkin.Gold : Color.FromArgb(170, 128, 52);
            Color rimLow = !Enabled ? Color.FromArgb(40, 37, 33) : Color.FromArgb(74, 48, 14);
            var rimColors = _down ? new[] { rimLow, rimMid, rimTop } : new[] { rimTop, rimMid, rimLow };
            using (var rim = new LinearGradientBrush(new RectangleF(rimRect.X, rimRect.Y - 1, rimRect.Width, rimRect.Height + 2), rimColors[0], rimColors[2], 90f)
            { InterpolationColors = new ColorBlend { Colors = rimColors, Positions = new[] { 0f, .5f, 1f } } })
            using (var p = MmoSkin.Rounded(rimRect, radius - .5f))
                g.FillPath(rim, p);
            // A bright line along the top of the border (or the bottom when pressed) catches the light.
            using (var glint = new Pen(Color.FromArgb(Enabled ? 150 : 50, 255, 248, 214), 1))
            {
                float gy = _down ? rimRect.Bottom - 1.2f : rimRect.Y + .8f;
                g.DrawLine(glint, rimRect.X + radius, gy, rimRect.Right - radius, gy);
            }

            var faceOuter = RectangleF.Inflate(rimRect, -bevel, -bevel);
            using (var ink = new SolidBrush(MmoSkin.Ink)) { using var p = MmoSkin.Rounded(RectangleF.Inflate(faceOuter, 1, 1), Math.Max(1, radius - bevel / 2)); g.FillPath(ink, p); }

            var face = faceOuter;
            float faceRadius = Math.Max(1, radius - bevel / 2 - 1);
            Color[] colors = red
                ? new[] { Color.FromArgb(232, 66, 42), Color.FromArgb(164, 22, 13), Color.FromArgb(124, 14, 8), Color.FromArgb(84, 7, 4) }
                : new[] { Color.FromArgb(96, 89, 80), Color.FromArgb(62, 57, 51), Color.FromArgb(44, 40, 36), Color.FromArgb(24, 21, 18) };
            if (!Enabled) colors = new[] { Color.FromArgb(70, 66, 60), Color.FromArgb(48, 45, 41), Color.FromArgb(38, 35, 32), Color.FromArgb(24, 22, 20) };
            float boost = _down ? .72f : lit ? 1.2f : 1f;
            for (int i = 0; i < colors.Length; i++) colors[i] = MmoSkin.Scale(colors[i], boost);
            using (var body = new LinearGradientBrush(new RectangleF(face.X, face.Y - 1, face.Width, face.Height + 2), colors[0], colors[3], 90f)
            { InterpolationColors = new ColorBlend { Colors = colors, Positions = new[] { 0f, .46f, .54f, 1f } } })
            using (var p = MmoSkin.Rounded(face, faceRadius))
                g.FillPath(body, p);
            if (r.Height >= 40 * s && bevel >= 3.5f) DrawStuds(g, rimRect, bevel);

            if (_down)
            {
                // Pressed: the top of the face is in the border's shadow.
                var shade = new RectangleF(face.X, face.Y, face.Width, Math.Max(2, face.Height * .38f));
                using var inner = new LinearGradientBrush(new RectangleF(shade.X, shade.Y - 1, shade.Width, shade.Height + 2), Color.FromArgb(150, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90f);
                using var p = MmoSkin.Rounded(face, faceRadius);
                var clip = g.Clip;
                g.SetClip(p);
                g.FillRectangle(inner, shade);
                g.Clip = clip;
                return;
            }

            // Raised: gloss across the top half, a soft highlight line on top and a dark line at the bottom.
            var glossRect = new RectangleF(face.X + 2 * s, face.Y + 1.5f, face.Width - 4 * s, face.Height * .42f);
            if (glossRect.Height > 1 && glossRect.Width > 1)
                using (var gloss = new LinearGradientBrush(new RectangleF(glossRect.X, glossRect.Y - 1, glossRect.Width, glossRect.Height + 2), Color.FromArgb(red ? 80 : 45, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                using (var p = MmoSkin.Rounded(glossRect, Math.Max(1, faceRadius - 1)))
                    g.FillPath(gloss, p);
            using (var line = new Pen(Color.FromArgb(red ? 130 : 60, 255, 186, 150), 1))
                g.DrawLine(line, face.X + faceRadius, face.Y + .8f, face.Right - faceRadius, face.Y + .8f);
            using (var dark = new Pen(Color.FromArgb(120, 0, 0, 0), 1))
                g.DrawLine(dark, face.X + faceRadius, face.Bottom - 1.2f, face.Right - faceRadius, face.Bottom - 1.2f);
        }

        /// <summary>Small gold studs in the corners of the border on bigger buttons, so they read less like plain boxes.</summary>
        private void DrawStuds(Graphics g, RectangleF rim, float bevel)
        {
            float stud = bevel * .6f, inset = bevel / 2 + 1.5f;
            foreach (var (cx, cy) in new[] { (rim.X + inset, rim.Y + inset), (rim.Right - inset, rim.Y + inset),
                                             (rim.X + inset, rim.Bottom - inset), (rim.Right - inset, rim.Bottom - inset) })
            {
                var dot = new RectangleF(cx - stud, cy - stud, stud * 2, stud * 2);
                using (var b = new LinearGradientBrush(RectangleF.Inflate(dot, 1, 1), Enabled ? MmoSkin.GoldHi : Color.FromArgb(150, 140, 120), Enabled ? MmoSkin.GoldLo : Color.FromArgb(50, 46, 40), 60f))
                    g.FillEllipse(b, dot);
                using var edge = new Pen(Color.FromArgb(200, MmoSkin.Ink), 1);
                g.DrawEllipse(edge, dot);
            }
        }

        /// <summary>A big menu card: stone face, metal edge, and a warm glow inside when hovered.</summary>
        private void PaintCard(Graphics g, Rectangle r, bool lit)
        {
            using (var p = MmoSkin.Rounded(new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), 6))
            {
                var clip = g.Clip;
                g.SetClip(p);
                UiArt.FillStone(g, r);
                // BackColor tints the face, darker at the bottom.
                var tint = BackColor.A == 0 ? Color.FromArgb(52, 40, 27) : BackColor;
                using (var shade = new LinearGradientBrush(r, Color.FromArgb(lit ? 150 : 110, MmoSkin.Scale(tint, lit ? 1.5f : 1.2f)), Color.FromArgb(170, MmoSkin.Scale(tint, .35f)), 90f))
                    g.FillRectangle(shade, r);
                if (lit)
                    using (var glow = new PathGradientBrush(p) { CenterColor = Color.FromArgb(0, 255, 200, 90), SurroundColors = new[] { Color.FromArgb(60, 255, 190, 70) }, FocusScales = new PointF(.75f, .55f) })
                        g.FillRectangle(glow, r);
                if (_down)
                    using (var inner = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height / 3 + 2), Color.FromArgb(140, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90f))
                        g.FillRectangle(inner, r.X, r.Y, r.Width, r.Height / 3);
                if (!Enabled)
                    using (var veil = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillRectangle(veil, r);
                g.Clip = clip;
            }
            MmoSkin.DrawFrame(g, r, lit ? MmoSkin.GoldHi : FrameColor, Height >= 60 ? 3 : 2);
        }

        /// <summary>An action-bar slot: dark face tinted by BackColor, a beveled rim that turns gold on hover.</summary>
        private void PaintSlot(Graphics g, Rectangle r, bool lit)
        {
            float radius = 5;
            var o = new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1);
            using (var ink = new SolidBrush(MmoSkin.Ink)) { using var p = MmoSkin.Rounded(o, radius); g.FillPath(ink, p); }
            Color slotHi = lit ? MmoSkin.GoldHi : Color.FromArgb(232, 216, 168), slotLo = lit ? MmoSkin.Gold : Color.FromArgb(58, 46, 24);
            if (_down) (slotHi, slotLo) = (slotLo, slotHi);   // pressed: the light flips, so the slot looks pushed in
            using (var rim = new LinearGradientBrush(new RectangleF(o.X, o.Y - 1, o.Width, o.Height + 2), slotHi, slotLo, 90f))
            using (var p = MmoSkin.Rounded(RectangleF.Inflate(o, -1, -1), radius - .5f)) g.FillPath(rim, p);
            using (var ink = new SolidBrush(MmoSkin.Ink)) { using var p = MmoSkin.Rounded(RectangleF.Inflate(o, -3, -3), radius - 1.5f); g.FillPath(ink, p); }

            var face = RectangleF.Inflate(o, -4, -4);
            var tint = BackColor.A == 0 ? Color.FromArgb(52, 40, 27) : BackColor;
            float glow = lit ? 2.1f : _down ? 1.1f : 1.6f;
            using (var p = MmoSkin.Rounded(face, radius - 2))
            {
                // Square slots glow from the middle; wide ones (spell names) fade top to bottom instead,
                // because a round glow would stretch into a streak.
                if (face.Width <= face.Height * 1.6f)
                {
                    using var body = new PathGradientBrush(p)
                    {
                        CenterPoint = new PointF(face.X + face.Width / 2, face.Y + face.Height * .3f),
                        CenterColor = MmoSkin.Scale(tint, glow),
                        SurroundColors = new[] { MmoSkin.Scale(tint, .3f) },
                        FocusScales = new PointF(.3f, .2f),
                    };
                    g.FillPath(body, p);
                }
                else
                {
                    using var body = new LinearGradientBrush(new RectangleF(face.X, face.Y - 1, face.Width, face.Height + 2), MmoSkin.Scale(tint, glow), MmoSkin.Scale(tint, .3f), 90f);
                    g.FillPath(body, p);
                }
            }
            using (var line = new Pen(Color.FromArgb(50, 255, 255, 255), 1))
                g.DrawLine(line, face.X + radius, face.Y + .8f, face.Right - radius, face.Y + .8f);
            if (_down)
                using (var inner = new LinearGradientBrush(new RectangleF(face.X, face.Y - 1, face.Width, face.Height * .4f + 2), Color.FromArgb(150, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90f))
                using (var p = MmoSkin.Rounded(face, radius - 2))
                {
                    var clip = g.Clip;
                    g.SetClip(p);
                    g.FillRectangle(inner, face.X, face.Y, face.Width, face.Height * .4f);
                    g.Clip = clip;
                }
            if (!Enabled)
                using (var veil = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) { using var p = MmoSkin.Rounded(face, radius - 2); g.FillPath(veil, p); }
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
