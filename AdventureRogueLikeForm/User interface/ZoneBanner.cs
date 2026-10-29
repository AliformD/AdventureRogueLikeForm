using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// The painted picture at the top of the hub: a little landscape for the current zone
    /// (forest, tundra, ocean, volcano, desert, peaks or cave), the zone's name in big gold letters,
    /// and pips on the right for kills towards camp and world bosses beaten.
    /// Everything is drawn with shapes, so there are no picture files to look after.
    /// </summary>
    internal sealed class ZoneBanner : DesignControl
    {
        private static readonly Font NameFont  = UiFonts.Title(60f, GraphicsUnit.Pixel);
        private static readonly Font ZoneFont  = UiFonts.Ui(24f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font DescFont  = new("Segoe UI", 17f, FontStyle.Italic, GraphicsUnit.Pixel);
        private static readonly Font PipFont   = UiFonts.Ui(19f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Color Cream    = Color.FromArgb(240, 230, 204);

        private GameRun? _run;

        public void SetRun(GameRun? run)
        {
            _run = run;
            Invalidate();
        }

        /// <summary>The colours of one zone's picture.</summary>
        private readonly record struct Look(Color Top, Color Mid, Color Horizon, Color Bottom, Color Glow, Color Far, Color Near, Color Front);

        private static Look LookFor(BiomeType type) => type switch
        {
            BiomeType.Tundra => new(C(0x1c2a44), C(0x46628a), C(0xa8c0d8), C(0x2a3448), C(0xdff0ff), C(0x6a80a0), C(0xc8d8e8), C(0x1a2430)),
            BiomeType.Ocean => new(C(0x0e1a2e), C(0x2a4a70), C(0xc89868), C(0x0a1a2c), C(0xffc88a), C(0x22384e), C(0x163452), C(0x0a2238)),
            BiomeType.Volcano => new(C(0x140604), C(0x3a1008), C(0xa8381a), C(0x0a0402), C(0xff6a1a), C(0x2a0e08), C(0x1a0806), C(0x0a0504)),
            BiomeType.Desert => new(C(0x2e2240), C(0xa45a38), C(0xf0c070), C(0x5a3418), C(0xffe0a0), C(0xb87848), C(0x9a5c30), C(0x5a3418)),
            BiomeType.Mountain => new(C(0x161e30), C(0x44546e), C(0x9ca4b4), C(0x1a1e28), C(0xe8eeff), C(0x3a4458), C(0x262c3a), C(0x12151c)),
            BiomeType.UndergroundCave => new(C(0x050404), C(0x120c0a), C(0x241a12), C(0x050403), C(0x8a7aff), C(0x1a140e), C(0x120e0a), C(0x000000)),
            _ => new(C(0x1d3a3a), C(0x3a5a4a), C(0x6a6a3a), C(0x2a1a10), C(0xffd88a), C(0x2a4038), C(0x1a2a20), C(0x0c140e)),
        };

        private static Color C(int rgb) => Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

        protected override void PaintDesign(Graphics g, int w, int h)
        {
            var type = _run?.CurrentBiome.Type ?? BiomeType.Forest;
            var look = LookFor(type);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Sky, then a soft light low in the sky.
            using (var sky = new LinearGradientBrush(new Rectangle(0, -1, w, h + 2), look.Top, look.Bottom, 90f)
            { InterpolationColors = new ColorBlend { Colors = new[] { look.Top, look.Mid, look.Horizon, look.Bottom }, Positions = new[] { 0f, .35f, .62f, 1f } } })
                g.FillRectangle(sky, 0, 0, w, h);
            Glow(g, new RectangleF(w * .45f, h * .2f, w * .5f, h * .7f), Color.FromArgb(110, look.Glow));

            // Far ridge (the same outline for every zone, scaled to the picture).
            int[] ridge = { 0, 120, 80, 70, 150, 105, 240, 50, 330, 100, 420, 60, 520, 110, 610, 55, 700, 95, 800, 65 };
            var far = new PointF[ridge.Length / 2 + 2];
            for (int i = 0; i < ridge.Length / 2; i++) far[i] = new PointF(ridge[i * 2] * w / 800f, ridge[i * 2 + 1] * h / 200f);
            far[^2] = new PointF(w, h); far[^1] = new PointF(0, h);
            using (var b = new SolidBrush(Color.FromArgb(200, look.Far))) g.FillPolygon(b, far);

            switch (type)
            {
                case BiomeType.Tundra: Tundra(g, w, h, look); break;
                case BiomeType.Ocean: Ocean(g, w, h, look); break;
                case BiomeType.Volcano: Volcano(g, w, h, look); break;
                case BiomeType.Desert: Desert(g, w, h, look); break;
                case BiomeType.Mountain: Peaks(g, w, h, look); break;
                case BiomeType.UndergroundCave: Cave(g, w, h, look); break;
                default: Forest(g, w, h, look); break;
            }

            // Darken the bottom so the gold name is easy to read on any zone.
            using (var shade = new LinearGradientBrush(new Rectangle(0, h / 2 - 1, w, h / 2 + 2), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(170, 0, 0, 0), 90f))
                g.FillRectangle(shade, 0, h / 2, w, h - h / 2);

            // The gold strip along the bottom edge.
            var strip = new Rectangle(0, h - 8, w, 8);
            using (var gold = new LinearGradientBrush(strip, MmoSkin.GoldLo, MmoSkin.GoldLo, 0f)
            { InterpolationColors = new ColorBlend { Colors = new[] { MmoSkin.GoldLo, MmoSkin.GoldHi, MmoSkin.GoldLo }, Positions = new[] { 0f, .5f, 1f } } })
                g.FillRectangle(gold, strip);
            using (var ink = new Pen(MmoSkin.Ink, 1)) { g.DrawLine(ink, 0, h - 9, w, h - 9); g.DrawLine(ink, 0, h - 1, w, h - 1); }
            g.SmoothingMode = SmoothingMode.None;

            if (_run == null) return;
            var biome = _run.CurrentBiome;
            DrawShadowText(g, biome.Name, NameFont, UiArt.WowYellow, new Rectangle(46, h - 180, w - 460, NameFont.Height + 8),
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis, 3);
            DrawShadowText(g, $"Zone {_run.CurrentBiomeIndex + 1} of 3", ZoneFont, Cream, new Rectangle(50, h - 100, 400, ZoneFont.Height + 4), TextFormatFlags.Left);
            DrawShadowText(g, biome.Description, DescFont, Color.FromArgb(205, 196, 172), new Rectangle(50, h - 64, w - 460, DescFont.Height + 4),
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            // Tracker: how far along the map you are, then world bosses beaten.
            int right = w - 40;
            var map = _run.Map;
            string progress = map == null || map.BiomeIndex != _run.CurrentBiomeIndex ? "Not started"
                            : map.AtBossGate ? "At the boss"
                            : $"Stop {map.Visited.Count} of {map.Steps}";
            DrawShadowText(g, $"Map:  {progress}", PipFont, Cream, new Rectangle(right - 360, h - 118, 360, 30),
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            PipRow(g, "World bosses", Math.Min(3, _run.WorldBossesDefeated), right, h - 70, 36, "skull");
        }

        /// <summary>A label and three pips, right-aligned to <paramref name="right"/>. The first <paramref name="lit"/> pips glow.</summary>
        private static void PipRow(Graphics g, string label, int lit, int right, int y, int size, string? icon)
        {
            int gap = 10, x = right - 3 * size - 2 * gap;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < 3; i++)
            {
                var r = new Rectangle(x + i * (size + gap), y, size, size);
                bool on = i < lit;
                using (var ink = new SolidBrush(MmoSkin.Ink)) g.FillEllipse(ink, Rectangle.Inflate(r, 3, 3));
                using (var rim = new SolidBrush(on ? MmoSkin.Gold : Color.FromArgb(138, 122, 90))) g.FillEllipse(rim, Rectangle.Inflate(r, 2, 2));
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(r);
                    Color inner = on ? (icon != null ? Color.FromArgb(255, 138, 106) : Color.FromArgb(255, 224, 128)) : Color.FromArgb(40, 34, 28);
                    Color outer = on ? (icon != null ? Color.FromArgb(138, 26, 10) : Color.FromArgb(192, 138, 30)) : Color.FromArgb(14, 12, 10);
                    using var fill = new PathGradientBrush(path)
                    {
                        CenterPoint = new PointF(r.X + r.Width * .4f, r.Y + r.Height * .3f),
                        CenterColor = inner,
                        SurroundColors = new[] { outer },
                    };
                    g.FillPath(fill, path);
                }
                if (icon != null)
                    UiArt.DrawIcon(g, icon, Rectangle.Inflate(r, -size / 6, -size / 6), on ? Color.White : Color.FromArgb(110, 100, 84));
            }
            g.SmoothingMode = SmoothingMode.None;
            int labelW = 220;
            var lr = new Rectangle(x - labelW - 12, y, labelW, size);
            DrawShadowText(g, label, PipFont, Cream, lr, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        private static void Glow(Graphics g, RectangleF r, Color color)
        {
            using var path = new GraphicsPath();
            path.AddEllipse(r);
            using var b = new PathGradientBrush(path) { CenterColor = color, SurroundColors = new[] { Color.FromArgb(0, color) } };
            g.FillPath(b, path);
        }

        /// <summary>A wavy hill line across the picture at height <paramref name="y"/>, filled down to the bottom.</summary>
        private static void Hills(Graphics g, int w, int h, float y, float wave, float waves, Color color, float phase = 0)
        {
            var pts = new PointF[42];
            for (int i = 0; i <= 39; i++)
            {
                float x = w * i / 39f;
                pts[i] = new PointF(x, y + wave * (float)Math.Sin(phase + i / 39f * Math.PI * 2 * waves));
            }
            pts[40] = new PointF(w, h); pts[41] = new PointF(0, h);
            using var b = new SolidBrush(color);
            g.FillPolygon(b, pts);
        }

        /// <summary>A row of pointy trees along the bottom (heights vary, but the same every time).</summary>
        private static void Pines(Graphics g, int w, int h, int count, int minH, int extraH, Color color, Color? snow = null)
        {
            float step = w / (float)count;
            using var b = new SolidBrush(color);
            using var s = snow is Color sc ? new SolidBrush(sc) : null;
            for (int i = 0; i < count; i++)
            {
                float x = i * step + (i % 3) * step * .2f, tw = step * 1.1f;
                float th = minH + (i * 37) % extraH;
                g.FillPolygon(b, new[] { new PointF(x, h), new PointF(x + tw / 2, h - th), new PointF(x + tw, h) });
                if (s != null)
                    g.FillPolygon(s, new[] { new PointF(x + tw * .38f, h - th * .78f), new PointF(x + tw / 2, h - th), new PointF(x + tw * .62f, h - th * .78f) });
            }
        }

        private static void Forest(Graphics g, int w, int h, Look l)
        {
            Hills(g, w, h, h * .74f, 10, 2, l.Near);
            Pines(g, w, h, 54, 60, 70, l.Front);
        }

        private static void Tundra(Graphics g, int w, int h, Look l)
        {
            // Snowfields, dark pines with snowy tips, and falling snow.
            Hills(g, w, h, h * .72f, 12, 1.5f, l.Near);
            Pines(g, w, h, 40, 40, 60, l.Front, Color.FromArgb(220, 235, 245, 255));
            using var flake = new SolidBrush(Color.FromArgb(150, 255, 255, 255));
            for (int i = 0; i < 70; i++) g.FillEllipse(flake, (i * 173) % w, (i * 61) % (h - 40), 3, 3);
        }

        private static void Ocean(Graphics g, int w, int h, Look l)
        {
            float sea = h * .6f;
            using (var water = new LinearGradientBrush(new RectangleF(0, sea - 1, w, h - sea + 2), l.Near, l.Front, 90f))
                g.FillRectangle(water, 0, sea, w, h - sea);
            // The light's reflection, and rows of little waves.
            Glow(g, new RectangleF(w * .58f, sea - 6, w * .24f, h * .26f), Color.FromArgb(90, l.Glow));
            using var crest = new Pen(Color.FromArgb(90, 200, 225, 255), 2);
            for (int row = 0; row < 6; row++)
            {
                float y = sea + 14 + row * row * 6 + row * 10;
                float size = 14 + row * 6;
                for (float x = (row % 2) * size; x < w; x += size * 2.6f)
                    g.DrawArc(crest, x, y, size, size * .5f, 200, 140);
            }
        }

        private static void Volcano(Graphics g, int w, int h, Look l)
        {
            // A big cone with a glowing crater and lava running down it.
            float cx = w * .66f, top = h * .2f;
            using (var cone = new SolidBrush(l.Near))
                g.FillPolygon(cone, new[] { new PointF(cx - w * .3f, h), new PointF(cx - 46, top), new PointF(cx + 46, top), new PointF(cx + w * .3f, h) });
            Glow(g, new RectangleF(cx - 120, top - 80, 240, 150), Color.FromArgb(200, l.Glow));
            using (var lava = new Pen(Color.FromArgb(220, 255, 110, 30), 4))
            {
                g.DrawBezier(lava, cx - 20, top + 2, cx - 40, top + 60, cx - 90, top + 120, cx - 130, h);
                g.DrawBezier(lava, cx + 18, top + 2, cx + 30, top + 80, cx + 70, top + 150, cx + 110, h);
            }
            Hills(g, w, h, h * .82f, 8, 3, l.Front);
            using var ember = new SolidBrush(Color.FromArgb(200, 255, 150, 60));
            for (int i = 0; i < 40; i++) g.FillEllipse(ember, (i * 211) % w, (i * 47) % (int)(h * .8f), 3, 3);
        }

        private static void Desert(Graphics g, int w, int h, Look l)
        {
            using (var sun = new SolidBrush(Color.FromArgb(230, 255, 236, 180))) g.FillEllipse(sun, w * .7f, h * .22f, 70, 70);
            Hills(g, w, h, h * .66f, 18, 1.2f, l.Far, 1f);
            Hills(g, w, h, h * .76f, 16, 1.6f, l.Near, 2.5f);
            Hills(g, w, h, h * .88f, 10, 2.2f, l.Front, .5f);
        }

        private static void Peaks(Graphics g, int w, int h, Look l)
        {
            // Tall jagged peaks with snowy tops in front of the far ridge.
            float[] xs = { .05f, .2f, .34f, .5f, .63f, .8f, .95f };
            float[] ys = { .45f, .18f, .4f, .1f, .36f, .14f, .42f };
            using var rock = new SolidBrush(l.Near);
            using var snow = new SolidBrush(Color.FromArgb(230, 236, 240, 248));
            for (int i = 0; i < xs.Length; i++)
            {
                float px = xs[i] * w, py = ys[i] * h, half = w * .11f;
                g.FillPolygon(rock, new[] { new PointF(px - half, h), new PointF(px, py), new PointF(px + half, h) });
                float cap = (h - py) * .2f;
                g.FillPolygon(snow, new[] { new PointF(px - half * cap / (h - py), py + cap), new PointF(px, py), new PointF(px + half * cap / (h - py), py + cap) });
            }
            Hills(g, w, h, h * .86f, 8, 4, l.Front);
        }

        private static void Cave(Graphics g, int w, int h, Look l)
        {
            // Stalactites hang from the top, stalagmites rise from the floor, and crystals glow.
            using var rock = new SolidBrush(l.Front);
            for (int i = 0; i < 30; i++)
            {
                float x = i * w / 30f + (i % 2) * 8, len = 30 + (i * 53) % 90, half = 14 + (i * 7) % 16;
                g.FillPolygon(rock, new[] { new PointF(x - half, 0), new PointF(x + 2, len), new PointF(x + half, 0) });
            }
            for (int i = 0; i < 6; i++)
                Glow(g, new RectangleF((i * 0.17f + .05f) * w, h * (.45f + (i % 3) * .1f), 90, 70), Color.FromArgb(150, l.Glow));
            using (var crystal = new SolidBrush(Color.FromArgb(220, 170, 160, 255)))
                for (int i = 0; i < 6; i++)
                {
                    float cx = (i * 0.17f + .05f) * w + 45, cy = h * (.45f + (i % 3) * .1f) + 35;
                    g.FillPolygon(crystal, new[] { new PointF(cx, cy - 18), new PointF(cx + 7, cy), new PointF(cx, cy + 10), new PointF(cx - 7, cy) });
                }
            Hills(g, w, h, h * .84f, 6, 5, l.Near);
            for (int i = 0; i < 18; i++)
            {
                float x = i * w / 18f + 20, len = 30 + (i * 41) % 60, half = 12 + (i * 5) % 12;
                g.FillPolygon(rock, new[] { new PointF(x - half, h), new PointF(x, h - len), new PointF(x + half, h) });
            }
        }
    }
}
