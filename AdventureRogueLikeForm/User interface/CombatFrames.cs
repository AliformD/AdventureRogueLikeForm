using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;
using WinTimer = System.Windows.Forms.Timer;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// A WoW-style unit frame for the fight: a round portrait (class emblem, or the enemy's type icon),
    /// the name, a class and level line, health and resource bars that slide when they change,
    /// and a small stats line. The enemy's frame is mirrored, with the portrait on the right,
    /// and elites get a gold wing around the portrait like WoW's elite dragon.
    /// </summary>
    internal sealed class UnitFrame : DesignControl
    {
        public const int DesignW = 600, DesignH = 180;

        /// <summary>The resting background colour. Hit flashes tint away from it and back.</summary>
        public static readonly Color RestColor = Color.FromArgb(10, 8, 6);

        private static readonly Font NameFont = UiFonts.Ui(30f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font SubFont  = UiFonts.Ui(19f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font BarFont  = new("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font StatFont = new("Segoe UI", 13f, FontStyle.Regular, GraphicsUnit.Pixel);

        private readonly bool _mirrored;
        private readonly WinTimer _slide;
        private string _name = "", _className = "", _icon = "", _level = "", _footer = "", _resourceName = "";
        private Color _nameColor = Color.White, _levelColor = Color.White, _resourceColor = Color.Blue;
        private string _tier = "";
        private Color _tierColor;
        private int _levelNumber;
        private int _hp, _maxHp, _res, _maxRes;
        private float _hpShown, _resShown;
        private bool _active;

        public UnitFrame(bool mirrored)
        {
            _mirrored = mirrored;
            Size = new Size(DesignW, DesignH);
            BackColor = RestColor;
            // The bars glide to their new value instead of jumping.
            _slide = new WinTimer { Interval = 16 };
            _slide.Tick += (s, e) =>
            {
                float hpTarget = Fraction(_hp, _maxHp), resTarget = Fraction(_res, _maxRes);
                _hpShown = Approach(_hpShown, hpTarget);
                _resShown = Approach(_resShown, resTarget);
                if (_hpShown == hpTarget && _resShown == resTarget) _slide.Stop();
                Invalidate();
            };
            Disposed += (s, e) => _slide.Dispose();
        }

        private static float Approach(float shown, float target)
        {
            float next = shown + (target - shown) * .18f;
            return Math.Abs(target - next) < .002f ? target : next;
        }

        /// <summary>Gold edge while it's this side's turn to act.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Active { get => _active; set { if (_active == value) return; _active = value; Invalidate(); } }

        /// <summary>Who this is. <paramref name="icon"/> replaces the class emblem (the enemy's type icon).</summary>
        public void SetIdentity(string name, Color nameColor, string className, int level, string levelText, Color levelColor,
            string? icon = null, string tier = "", Color tierColor = default)
        {
            _name = name; _nameColor = nameColor; _className = className; _levelNumber = level;
            _level = levelText; _levelColor = levelColor; _icon = icon ?? UiArt.ClassIcon(className);
            _tier = tier; _tierColor = tierColor;
            Invalidate();
        }

        /// <summary>New bar values. They slide there unless <paramref name="instant"/>.</summary>
        public void SetBars(int hp, int maxHp, int res, int maxRes, string resourceName, Color resourceColor, bool instant = false)
        {
            _hp = hp; _maxHp = maxHp; _res = res; _maxRes = maxRes;
            _resourceName = resourceName; _resourceColor = resourceColor;
            if (instant) { _hpShown = Fraction(hp, maxHp); _resShown = Fraction(res, maxRes); Invalidate(); }
            else _slide.Start();
        }

        /// <summary>The small stats line at the bottom.</summary>
        public void SetFooter(string text)
        {
            if (_footer == text) return;
            _footer = text;
            Invalidate();
        }

        protected override void PaintDesign(Graphics g, int w, int h)
        {
            var all = new Rectangle(0, 0, w, h);
            g.Clear(UITheme.COL_BG);
            UiArt.FillStone(g, all);
            using (var shade = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillRectangle(shade, all);
            FlashTint(g, all, BackColor);
            MmoSkin.DrawFrame(g, all, _active ? MmoSkin.GoldHi : MmoSkin.Gold, 3);
            if (_name.Length == 0) return;

            // Elites get a smaller portrait with room on the outer side for the wing.
            bool winged = _tier.Length > 0;
            int port = winged ? 124 : 146, edge = winged ? 44 : 18;
            var pr = _mirrored ? new Rectangle(w - port - edge, (h - port) / 2, port, port) : new Rectangle(edge, (h - port) / 2, port, port);
            if (_tier.Length > 0) DrawWing(g, pr, _tierColor, _mirrored);
            UiArt.DrawClassPortrait(g, pr, _className, _levelNumber, _icon);

            int x = _mirrored ? 24 : pr.Right + 20;
            int bw = _mirrored ? pr.X - 20 - x : w - x - 24;
            var align = TextFormatFlags.Left | TextFormatFlags.EndEllipsis;

            // Name on the left, class and level on the right of the same line.
            // Enemy names usually say the class already ("Goblin Shaman"), so only add it when they don't.
            string sub = _tier.Length > 0 ? $"{_level} {Title(_tier)}" : _level;
            string cls = _name.Contains(_className, StringComparison.OrdinalIgnoreCase) ? "" : _className;
            int subW = TextRenderer.MeasureText(g, sub, SubFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            int classW = cls.Length == 0 ? 0 : TextRenderer.MeasureText(g, cls + "  ", SubFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            DrawShadowText(g, _name, NameFont, _nameColor, new Rectangle(x, 14, bw - subW - classW - 10, NameFont.Height + 4), align);
            DrawShadowText(g, sub, SubFont, _levelColor, new Rectangle(x + bw - subW, 22, subW + 2, SubFont.Height + 4), TextFormatFlags.Left);
            if (cls.Length > 0)
                DrawShadowText(g, cls, SubFont, UiArt.ClassColor(_className), new Rectangle(x + bw - subW - classW, 22, classW, SubFont.Height + 4), TextFormatFlags.Left);

            MmoSkin.DrawBar(g, new Rectangle(x, 58, bw, 30), _hpShown, HeroBar.HpColor(_hp, _maxHp), $"{_hp} / {_maxHp}", BarFont);
            MmoSkin.DrawBar(g, new Rectangle(x, 96, bw, 26), _resShown, _resourceColor, $"{_res} / {_maxRes} {_resourceName}", BarFont);
            TextRenderer.DrawText(g, _footer, StatFont, new Rectangle(x, 134, bw, 34), Color.FromArgb(200, 190, 168),
                TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        private static string Title(string tier) => tier.Length == 0 ? tier : tier[0] + tier[1..].ToLowerInvariant();

        /// <summary>Tints the frame while a hit or heal flash is playing (CombatFx.Flash changes BackColor).</summary>
        internal static void FlashTint(Graphics g, Rectangle r, Color back)
        {
            int diff = Math.Abs(back.R - RestColor.R) + Math.Abs(back.G - RestColor.G) + Math.Abs(back.B - RestColor.B);
            if (diff < 6) return;
            using var tint = new SolidBrush(Color.FromArgb(Math.Min(150, diff), back));
            g.FillRectangle(tint, r);
        }

        /// <summary>A gold (or orange, or red) wing curling round the portrait, like WoW's elite frame.</summary>
        private static void DrawWing(Graphics g, Rectangle pr, Color color, bool mirrored)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = pr.X + pr.Width / 2f, cy = pr.Y + pr.Height / 2f, r = pr.Width / 2f;
            float dir = mirrored ? 1 : -1;   // the wing points away from the bars
            using var fill = new LinearGradientBrush(new RectangleF(cx - r - 30, cy - r - 30, 2 * r + 60, 2 * r + 60),
                MmoSkin.Lighten(color, .4f), MmoSkin.Scale(color, .5f), 90f);
            using var ink = new Pen(MmoSkin.Ink, 2);
            // A spiky crescent behind the outer half of the ring: long and short points, like feathers.
            var pts = new System.Collections.Generic.List<PointF>();
            const int spikes = 9;
            for (int i = 0; i <= spikes * 2; i++)
            {
                double a = (-80 + 160.0 * i / (spikes * 2)) * Math.PI / 180;
                float reach = i % 2 == 0 ? r + 6 : r + 20 + 6 * (float)Math.Cos(a);
                pts.Add(new PointF(cx + dir * (float)Math.Cos(a) * reach, cy + (float)Math.Sin(a) * reach));
            }
            for (int i = spikes * 2; i >= 0; i--)
            {
                double a = (-80 + 160.0 * i / (spikes * 2)) * Math.PI / 180;
                pts.Add(new PointF(cx + dir * (float)Math.Cos(a) * (r - 6), cy + (float)Math.Sin(a) * (r - 6)));
            }
            g.FillPolygon(fill, pts.ToArray());
            g.DrawPolygon(ink, pts.ToArray());
            g.SmoothingMode = old;
        }
    }

    /// <summary>
    /// The battlefield in the middle of the fight: the enemy's type icon, big and glowing in its
    /// class colour over a pedestal, with sparks in that colour and the class emblem on a badge.
    /// So a Goblin Warlock is a purple goblin and a Goblin Shaman a blue one.
    /// </summary>
    internal sealed class EnemyStage : DesignControl
    {
        private static readonly Font TagFont = UiFonts.Ui(20f, FontStyle.Regular, GraphicsUnit.Pixel);

        private string _icon = "", _className = "", _family = "", _type = "", _tier = "";
        private Color _tierColor;

        public EnemyStage()
        {
            BackColor = UnitFrame.RestColor;
        }

        public void SetEnemy(Enemy enemy, EnemyFrameStyle frame)
        {
            _icon = TypeIcon(enemy);
            _className = enemy.Class ?? "";
            _family = frame.Family;
            _type = enemy.Type ?? "";
            _tier = frame.TierLabel;
            _tierColor = frame.TierColor.ToColor();
            Invalidate();
        }

        /// <summary>
        /// The icon for an enemy type. Types without their own picture borrow one from their family
        /// (any undead → skeleton, any beast → wolf), and humanoids show their class emblem.
        /// </summary>
        public static string TypeIcon(Enemy enemy)
        {
            var type = (enemy.Type ?? "").Trim().ToLowerInvariant();
            if (UiArt.Icon(type) != null) return type;
            return EnemyFrame.FamilyOf(enemy.Type) switch
            {
                "Undead" => "skeleton",
                "Dragonkin" => "dragon",
                "Demon" => "imp",
                "Construct" => "golem",
                "Elemental" => "flame",
                "Arcane" => "bolt",
                "Ooze" => "slime",
                "Sea" => "shark",
                "Vermin" => "scorpion",
                "Beast" => "wolf",
                _ => UiArt.ClassIcon(enemy.Class),
            };
        }

        protected override void PaintDesign(Graphics g, int w, int h)
        {
            var all = new Rectangle(0, 0, w, h);
            g.Clear(Color.FromArgb(6, 5, 4));
            var cc = UiArt.ClassColor(_className);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // A soft pool of the class colour behind the enemy, and a darker edge all round.
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(new RectangleF(w * .18f, -h * .2f, w * .64f, h * 1.4f));
                using var glow = new PathGradientBrush(path) { CenterColor = Color.FromArgb(90, cc), SurroundColors = new[] { Color.FromArgb(0, cc) } };
                g.FillPath(glow, path);
            }
            UnitFrame.FlashTint(g, all, BackColor);
            if (_icon.Length == 0) { g.SmoothingMode = SmoothingMode.None; MmoSkin.DrawFrame(g, all, Color.FromArgb(90, 80, 64), 2); return; }

            float cx = w / 2f;
            var floor = new RectangleF(cx - 190, h - 76, 380, 50);
            using (var ring = new Pen(Color.FromArgb(70, cc), 12)) g.DrawEllipse(ring, floor);
            using (var ring = new Pen(Color.FromArgb(200, cc), 2.5f) { DashPattern = new[] { 6f, 4f } }) g.DrawEllipse(ring, floor);

            // Sparks in the class colour, always in the same places.
            using (var spark = new SolidBrush(Color.FromArgb(200, MmoSkin.Lighten(cc, .4f))))
                for (int i = 0; i < 22; i++)
                {
                    double a = i * 2.39996;   // golden angle, spreads them evenly
                    float d = 140 + (i * 37) % 90;
                    float sx = cx + (float)Math.Cos(a) * d * 1.3f, sy = h * .46f + (float)Math.Sin(a) * d * .55f;
                    float s = 2 + i % 3;
                    g.FillEllipse(spark, sx - s, sy - s, s * 2, s * 2);
                }

            int icon = 210;
            var ir = new Rectangle((int)cx - icon / 2, h - 76 - icon + 6, icon, icon);
            UiArt.DrawGlowingIcon(g, _icon, ir, MmoSkin.Lighten(cc, .55f), cc);

            // Class badge at the enemy's feet, to the right.
            var badge = new Rectangle((int)cx + 120, h - 120, 64, 64);
            UiArt.DrawClassPortrait(g, badge, _className);

            g.SmoothingMode = SmoothingMode.None;
            DrawShadowText(g, string.Equals(_family, _type, StringComparison.OrdinalIgnoreCase) ? _type : $"{_family}  ·  {_type}", TagFont, Color.FromArgb(205, 196, 172), new Rectangle(26, h - 46, 500, 30), TextFormatFlags.Left);
            if (_tier.Length > 0)
            {
                var tag = $"◆ {_tier} ◆";
                int tw = TextRenderer.MeasureText(g, tag, TagFont, Size.Empty, TextFormatFlags.NoPadding).Width;
                DrawShadowText(g, tag, TagFont, _tierColor, new Rectangle(w - tw - 26, h - 46, tw + 4, 30), TextFormatFlags.Left);
            }
            MmoSkin.DrawFrame(g, all, Color.FromArgb(90, 80, 64), 2);
        }
    }
}
