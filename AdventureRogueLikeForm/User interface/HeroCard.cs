using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// The hero's unit frame on the hub: a big class portrait, the name in class colour,
    /// health, mana (or rage/energy) and XP bars, and the gold purse underneath.
    /// </summary>
    internal sealed class HeroCard : DesignControl
    {
        public const int DesignW = 500, DesignH = 250;

        private static readonly Font NameFont  = UiFonts.Ui(30f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font SubFont   = new("Segoe UI", 16f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font BarFont   = new("Segoe UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
        // Plain digits: in Marcellus a 0 looks like the letter O.
        private static readonly Font GoldFont  = new("Segoe UI", 21f, FontStyle.Bold, GraphicsUnit.Pixel);

        private GameRun? _run;

        public HeroCard() { Size = new Size(DesignW, DesignH); }

        public void SetRun(GameRun? run)
        {
            _run = run;
            Invalidate();
        }

        protected override void PaintDesign(Graphics g, int width, int height)
        {
            var all = new Rectangle(0, 0, width, height);
            g.Clear(UITheme.COL_BG);
            UiArt.FillStone(g, all);
            MmoSkin.DrawFrame(g, all, MmoSkin.Gold, 3);
            if (_run == null) return;

            var p = _run.Player;
            bool atCap = p.MaxLevel > 0 && p.Level >= p.MaxLevel;
            var classColor = UiArt.ClassColor(p.ClassType);

            UiArt.DrawClassPortrait(g, new Rectangle(28, 24, 130, 130), p.ClassType, p.Level);

            int x = 180, w = width - x - 24;
            DrawShadowText(g, p.Name, NameFont, classColor, new Rectangle(x, 22, w, NameFont.Height + 4),
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            DrawText(g, $"Level {p.Level} {p.ClassType}", SubFont, UITheme.COL_TEXT_DIM, x, 62, w);
            MmoSkin.DrawBar(g, new Rectangle(x, 92, w, 22), Fraction(p.Hp, p.MaxHp), HeroBar.HpColor(p.Hp, p.MaxHp),
                $"{p.Hp} / {p.MaxHp}", BarFont);
            MmoSkin.DrawBar(g, new Rectangle(x, 122, w, 22), Fraction(p.Mana, p.MaxMana), HeroBar.ResourceColor(p.ResourceName),
                $"{p.Mana} / {p.MaxMana} {p.ResourceName}", BarFont);
            MmoSkin.DrawBar(g, new Rectangle(x, 152, w, 10), atCap ? 1 : Fraction(p.XP, p.XPToNextLevel), HeroBar.XpPurple);

            using (var line = new Pen(Color.FromArgb(50, MmoSkin.Gold), 1))
                g.DrawLine(line, 24, 184, width - 24, 184);

            // The purse: a little gold coin, the amount, and XP on the right.
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var coin = new Rectangle(28, 202, 24, 24);
            using (var ink = new SolidBrush(MmoSkin.Ink)) g.FillEllipse(ink, Rectangle.Inflate(coin, 1, 1));
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(coin);
                using var shine = new PathGradientBrush(path)
                {
                    CenterPoint = new PointF(coin.X + coin.Width * .35f, coin.Y + coin.Height * .3f),
                    CenterColor = Color.FromArgb(255, 243, 176),
                    SurroundColors = new[] { Color.FromArgb(138, 90, 18) },
                };
                g.FillPath(shine, path);
            }
            g.SmoothingMode = SmoothingMode.None;

            string gold = p.GoldCoins.ToString();
            int goldW = TextRenderer.MeasureText(g, gold, GoldFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            DrawShadowText(g, gold, GoldFont, UiArt.WowYellow, new Rectangle(62, 198, goldW + 4, GoldFont.Height + 4), TextFormatFlags.Left);
            DrawText(g, "gold", SubFont, UITheme.COL_TEXT_DIM, 62 + goldW + 8, 206, 80);
            TextRenderer.DrawText(g, atCap ? "Max level" : $"XP {p.XP} / {p.XPToNextLevel}", SubFont,
                new Rectangle(width - 224, 206, 200, SubFont.Height + 4), UITheme.COL_TEXT_DIM,
                TextFormatFlags.Right | TextFormatFlags.NoPadding);
        }
    }
}
