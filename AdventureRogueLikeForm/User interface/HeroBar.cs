using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// Your hero at a glance: name, class, level, HP, mana (or rage/energy), XP, gold and run progress.
    ///
    /// Two looks:
    ///   • Wide: across the main menu, every detail with proper bars.
    ///   • Compact: a small card in the top-left corner of the other run screens
    ///     (inventory, shop, camp, spells, talents, crafting, stats), so you never lose track.
    /// </summary>
    internal sealed class HeroBar : Control
    {
        public const int CompactWidth = 380, CompactHeight = 96;
        public const int WideHeight = 96;

        private static readonly Font NameFont  = new("Segoe UI", 17f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font TextFont  = new("Segoe UI", 15f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font SmallFont = new("Segoe UI", 13f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Color XpPurple = Color.FromArgb(150, 90, 220);

        private GameRun? _run;

        public bool Compact { get; }

        public HeroBar(bool compact)
        {
            Compact = compact;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = UITheme.COL_PANEL;
            Size = compact ? new Size(CompactWidth, CompactHeight) : new Size(1840, WideHeight);

            // Gold, HP and potions change while a screen is open (shop, inventory), so redraw now and then.
            var refresh = new System.Windows.Forms.Timer { Interval = 500 };
            refresh.Tick += (s, e) => { if (Visible && _run != null) Invalidate(); };
            refresh.Start();
            Disposed += (s, e) => refresh.Dispose();
        }

        /// <summary>Show this run's hero (call again whenever the numbers change).</summary>
        public void SetRun(GameRun? run)
        {
            _run = run;
            Visible = run != null;
            Invalidate();
        }

        /// <summary>The bar colour for a class resource (blue mana, red rage, yellow energy).</summary>
        public static Color ResourceColor(string resourceName) => resourceName.ToLowerInvariant() switch
        {
            "mana"                     => UITheme.COL_MANA_BLUE,
            "rage" or "anger"          => UITheme.COL_RAGE_RED,
            "energy" or "focus" or "chi" => UITheme.COL_ENERGY_YEL,
            _                          => UITheme.COL_MANA_BLUE,
        };

        protected override void OnPaint(PaintEventArgs e)
        {
            if (UiFit.Scale == 1f) { PaintDesign(e.Graphics, Width, Height); return; }
            int w = Math.Max(1, UiFit.D(Width)), h = Math.Max(1, UiFit.D(Height));
            using var picture = new Bitmap(w, h);
            using (var pg = Graphics.FromImage(picture)) PaintDesign(pg, w, h);
            e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(picture, new Rectangle(0, 0, Width, Height));
        }

        // Draws the bar at its design size (1920x1080 layout). When the game is scaled,
        // OnPaint draws this onto a picture and stretches it to the real size.
        private void PaintDesign(Graphics g, int width, int height)
        {
            g.Clear(BackColor);
            using (var pen = new Pen(UITheme.COL_BORDER, 2)) g.DrawRectangle(pen, 1, 1, width - 2, height - 2);
            using (var gold = new SolidBrush(UITheme.COL_GOLD)) g.FillRectangle(gold, 0, 0, 4, height);
            if (_run == null) return;

            var p = _run.Player;
            bool atCap = p.MaxLevel > 0 && p.Level >= p.MaxLevel;
            string who = $"{p.Name}  ·  {p.ClassType}  ·  Level {p.Level}";
            string xpText = atCap ? "MAX LEVEL" : $"XP {p.XP} / {p.XPToNextLevel}";
            string camp = _run.CanRest ? "Camp ready ✓" : $"Kills to camp {_run.KillCounter}/3";

            if (Compact)
            {
                int x = 14, w = width - 28;
                DrawLabel(g, who, NameFont, UITheme.COL_GOLD_LIGHT, x, 6, w);
                Bar(g, x, 32, w, 14, p.Hp, p.MaxHp, HpColor(p.Hp, p.MaxHp), $"HP {p.Hp} / {p.MaxHp}");
                Bar(g, x, 50, w, 14, p.Mana, p.MaxMana, ResourceColor(p.ResourceName), $"{p.ResourceName} {p.Mana} / {p.MaxMana}");
                Bar(g, x, 68, w / 2 - 4, 6, atCap ? 1 : p.XP, atCap ? 1 : p.XPToNextLevel, XpPurple, null);
                DrawLabel(g, $"Gold {p.GoldCoins}   ·   {camp}", SmallFont, UITheme.COL_TEXT, x + w / 2 + 4, 62, w / 2);
                DrawLabel(g, xpText, SmallFont, UITheme.COL_TEXT_DIM, x, 76, w / 2);
                return;
            }

            // Wide: name block | HP | resource | XP | gold + run progress
            int col = 16;
            DrawLabel(g, who, NameFont, UITheme.COL_GOLD_LIGHT, col, 12, 520);
            DrawLabel(g, $"{_run.CurrentBiome.Name}  ·  World Boss {_run.CurrentBiomeIndex + 1} of 3", TextFont, UITheme.COL_TEXT_DIM, col, 44, 520);
            DrawLabel(g, camp, TextFont, _run.CanRest ? UITheme.COL_HP_GREEN : UITheme.COL_TEXT, col, 66, 520);

            int barW = 330, barX = 560, gap = 30;
            BarBlock(g, barX, "HEALTH", p.Hp, p.MaxHp, HpColor(p.Hp, p.MaxHp), $"{p.Hp} / {p.MaxHp}", barW);
            BarBlock(g, barX + barW + gap, p.ResourceName.ToUpperInvariant(), p.Mana, p.MaxMana, ResourceColor(p.ResourceName), $"{p.Mana} / {p.MaxMana}", barW);
            BarBlock(g, barX + (barW + gap) * 2, "EXPERIENCE", atCap ? 1 : p.XP, atCap ? 1 : p.XPToNextLevel, XpPurple,
                atCap ? "MAX" : $"{p.XP} / {p.XPToNextLevel}", barW);

            DrawLabel(g, "GOLD", SmallFont, UITheme.COL_TEXT_DIM, width - 170, 18, 150);
            DrawLabel(g, $"{p.GoldCoins}", NameFont, UITheme.COL_GOLD, width - 170, 42, 150);
        }

        private static Color HpColor(int hp, int max)
        {
            float pct = max > 0 ? (float)hp / max : 0;
            return pct > 0.5f ? UITheme.COL_HP_GREEN : pct > 0.25f ? UITheme.COL_HP_ORANGE : UITheme.COL_HP_RED_BAR;
        }

        private static void DrawLabel(Graphics g, string text, Font font, Color color, int x, int y, int w)
            => TextRenderer.DrawText(g, text, font, new Rectangle(x, y, w, font.Height + 4), color,
                   TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        /// <summary>A label above a bar with the numbers on the right, for the wide bar.</summary>
        private static void BarBlock(Graphics g, int x, string label, int value, int max, Color color, string numbers, int w)
        {
            DrawLabel(g, label, SmallFont, UITheme.COL_TEXT_DIM, x, 18, w / 2);
            TextRenderer.DrawText(g, numbers, SmallFont, new Rectangle(x, 18, w, SmallFont.Height + 4), UITheme.COL_TEXT,
                TextFormatFlags.Right | TextFormatFlags.NoPadding);
            Bar(g, x, 42, w, 18, value, max, color, null);
        }

        /// <summary>A rounded bar: dark track, coloured fill, optional text drawn on top.</summary>
        private static void Bar(Graphics g, int x, int y, int w, int h, int value, int max, Color color, string? text)
        {
            float pct = max > 0 ? Math.Clamp((float)value / max, 0f, 1f) : 0f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var track = new SolidBrush(Color.FromArgb(30, 30, 46))) g.FillRectangle(track, x, y, w, h);
            if (pct > 0)
                using (var fill = new SolidBrush(color)) g.FillRectangle(fill, x, y, Math.Max(2, (int)(w * pct)), h);
            g.SmoothingMode = SmoothingMode.None;
            if (text != null)
                TextRenderer.DrawText(g, text, SmallFont, new Rectangle(x + 6, y, w - 12, h), Color.White,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
