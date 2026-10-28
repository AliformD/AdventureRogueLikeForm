using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// Pictures for the Ironforge skin: line icons, class portraits and the stone window texture.
    ///
    /// The icons are white PNGs in Assets/Icons (made by tools/make_ui_art.js), so one picture can be
    /// drawn in any colour: a Shaman emblem in Shaman blue, a Goblin icon in Warlock purple, and so on.
    /// </summary>
    internal static class UiArt
    {
        private static readonly Dictionary<string, Bitmap?> Icons = new(StringComparer.OrdinalIgnoreCase);
        private static Bitmap? _stone;
        private static bool _stoneLoaded;

        /// <summary>WoW-style text yellow, used for button labels and headings.</summary>
        public static readonly Color WowYellow = Color.FromArgb(255, 209, 0);

        /// <summary>The dark veined stone that fills windows. Tile it (it repeats without seams). Null if the file is missing.</summary>
        public static Image? Stone
        {
            get
            {
                if (!_stoneLoaded)
                {
                    _stoneLoaded = true;
                    _stone = LoadBitmap(Path.Combine("Textures", "stone.png"));
                }
                return _stone;
            }
        }

        /// <summary>Fills a rectangle with tiled stone (or the plain window colour if the texture is missing).</summary>
        public static void FillStone(Graphics g, Rectangle r)
        {
            if (Stone is Image img)
            {
                using var brush = new TextureBrush(img, WrapMode.Tile);
                g.FillRectangle(brush, r);
            }
            else
            {
                using var b = new SolidBrush(Color.FromArgb(22, 18, 15));
                g.FillRectangle(b, r);
            }
        }

        /// <summary>The icon picture, or null if there is no file with that name.</summary>
        public static Bitmap? Icon(string name)
        {
            if (!Icons.TryGetValue(name, out var bmp))
                Icons[name] = bmp = LoadBitmap(Path.Combine("Icons", name + ".png"));
            return bmp;
        }

        /// <summary>Draws a white icon tinted to <paramref name="color"/>. Missing icons draw nothing.</summary>
        public static void DrawIcon(Graphics g, string name, Rectangle r, Color color)
        {
            var bmp = Icon(name);
            if (bmp == null || r.Width < 2 || r.Height < 2) return;
            // White × colour = colour, so this matrix paints the icon in any colour (and keeps its soft edges).
            var m = new ColorMatrix(new[]
            {
                new[] { color.R / 255f, 0, 0, 0, 0 },
                new[] { 0, color.G / 255f, 0, 0, 0 },
                new[] { 0, 0, color.B / 255f, 0, 0 },
                new[] { 0, 0, 0, color.A / 255f, 0 },
                new[] { 0f, 0, 0, 0, 1 },
            });
            using var attrs = new ImageAttributes();
            attrs.SetColorMatrix(m);
            var oldMode = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(bmp, r, 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, attrs);
            g.InterpolationMode = oldMode;
        }

        /// <summary>Draws an icon with a soft glow of the same colour behind it.</summary>
        public static void DrawGlowingIcon(Graphics g, string name, Rectangle r, Color color, Color glow)
        {
            int grow = Math.Max(2, r.Width / 10);
            var halo = Color.FromArgb(60, glow);
            DrawIcon(g, name, Rectangle.Inflate(r, grow, grow), halo);
            DrawIcon(g, name, Rectangle.Inflate(r, grow / 2, grow / 2), halo);
            DrawIcon(g, name, r, color);
        }

        /// <summary>Class colours, like WoW's (also used for enemy classes).</summary>
        public static Color ClassColor(string? className) => (className ?? "").Trim().ToLowerInvariant() switch
        {
            "warrior"     => Color.FromArgb(198, 155, 109),
            "mage"        => Color.FromArgb(63, 199, 235),
            "rogue"       => Color.FromArgb(255, 244, 104),
            "monk"        => Color.FromArgb(0, 255, 152),
            "priest"      => Color.FromArgb(244, 244, 244),
            "shaman"      => Color.FromArgb(42, 140, 255),
            "hunter"      => Color.FromArgb(170, 211, 114),
            "warlock"     => Color.FromArgb(135, 136, 238),
            "paladin"     => Color.FromArgb(244, 140, 186),
            "druid"       => Color.FromArgb(255, 124, 10),
            "necromancer" => Color.FromArgb(95, 211, 138),
            "berserker"   => Color.FromArgb(224, 48, 60),
            "sorcerer"    => Color.FromArgb(192, 96, 255),
            "cleric"      => Color.FromArgb(255, 232, 160),
            "assassin"    => Color.FromArgb(154, 138, 168),
            "archer"      => Color.FromArgb(154, 184, 74),
            _             => Color.FromArgb(226, 174, 60),
        };

        /// <summary>The emblem icon for a class (falls back to crossed swords).</summary>
        public static string ClassIcon(string? className)
        {
            var name = (className ?? "").Trim().ToLowerInvariant();
            return Icon(name) != null ? name : "swords";
        }

        /// <summary>
        /// A round class portrait: a glow in the class colour, the class emblem and a gold ring,
        /// with an optional level badge in the bottom-left corner (like a WoW unit frame).
        /// </summary>
        public static void DrawClassPortrait(Graphics g, Rectangle r, string? className, int level = 0, string? iconOverride = null)
        {
            if (r.Width < 8) return;
            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var cc = ClassColor(className);
            int ring = Math.Max(3, r.Width / 15);

            using (var ink = new SolidBrush(MmoSkin.Ink)) g.FillEllipse(ink, r);
            var ringRect = Rectangle.Inflate(r, -1, -1);
            using (var gold = new LinearGradientBrush(ringRect, MmoSkin.GoldHi, MmoSkin.GoldLo, 60f))
            {
                gold.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { MmoSkin.GoldHi, MmoSkin.Gold, MmoSkin.GoldLo, MmoSkin.Gold },
                    Positions = new[] { 0f, .35f, .7f, 1f },
                };
                g.FillEllipse(gold, ringRect);
            }
            var inner = Rectangle.Inflate(r, -ring - 1, -ring - 1);
            using (var ink = new SolidBrush(MmoSkin.Ink)) g.FillEllipse(ink, Rectangle.Inflate(inner, 1, 1));
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(inner);
                using var glow = new PathGradientBrush(path)
                {
                    CenterPoint = new PointF(inner.X + inner.Width / 2f, inner.Y + inner.Height * .38f),
                    CenterColor = MmoSkin.Scale(cc, .55f),
                    SurroundColors = new[] { Color.FromArgb(8, 6, 5) },
                };
                glow.FocusScales = new PointF(.15f, .15f);
                g.FillPath(glow, path);
            }

            int icon = (int)(inner.Width * .58f);
            var iconRect = new Rectangle(inner.X + (inner.Width - icon) / 2, inner.Y + (inner.Height - icon) / 2, icon, icon);
            DrawGlowingIcon(g, iconOverride ?? ClassIcon(className), iconRect, MmoSkin.Lighten(cc, .5f), cc);

            if (level > 0)
            {
                int b = Math.Max(16, r.Width / 3);
                var badge = new Rectangle(r.X - b / 6, r.Bottom - b + b / 8, b, b);
                using (var ink = new SolidBrush(MmoSkin.Ink)) g.FillEllipse(ink, badge);
                using (var gold = new LinearGradientBrush(badge, MmoSkin.GoldHi, MmoSkin.GoldLo, 60f)) g.FillEllipse(gold, Rectangle.Inflate(badge, -1, -1));
                using (var dark = new SolidBrush(Color.FromArgb(30, 22, 14))) g.FillEllipse(dark, Rectangle.Inflate(badge, -3, -3));
                using var font = UiFonts.Ui(Math.Max(7f, b * .32f));
                TextRendererCenter(g, level.ToString(), font, badge, WowYellow);
            }
            g.SmoothingMode = oldSmooth;
        }

        private static void TextRendererCenter(Graphics g, string text, Font font, Rectangle r, Color color)
            => System.Windows.Forms.TextRenderer.DrawText(g, text, font, r, color,
                System.Windows.Forms.TextFormatFlags.HorizontalCenter | System.Windows.Forms.TextFormatFlags.VerticalCenter |
                System.Windows.Forms.TextFormatFlags.NoPadding | System.Windows.Forms.TextFormatFlags.SingleLine);

        private static Bitmap? LoadBitmap(string relative)
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", relative);
            if (!File.Exists(path)) return null;
            try
            {
                // Read the bytes first so the file isn't kept locked while the game runs.
                var bytes = File.ReadAllBytes(path);
                if (PngReader.Read(bytes) is Bitmap ours) return ours;
                using var stream = new MemoryStream(bytes);
                using var img = Image.FromStream(stream);
                var bmp = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp)) g.DrawImage(img, 0, 0, img.Width, img.Height);
                return bmp;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Could not load {relative}: {ex.Message}");
                return null;
            }
        }
    }
}
