using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// One class choice on the Create Your Hero screen: a big class portrait, the class name in its
    /// colour, what it uses, a short description and a few starting numbers. Click to choose it.
    /// </summary>
    internal sealed class ClassCard : DesignControl
    {
        private static readonly Font NameFont = UiFonts.Title(60f, GraphicsUnit.Pixel);
        private static readonly Font RoleFont = UiFonts.Ui(24f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font DescFont = new("Segoe UI", 19f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font ChipFont = new("Segoe UI", 15f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font ChosenFont = UiFonts.Ui(20f, FontStyle.Regular, GraphicsUnit.Pixel);

        private string _className = "";
        private string _description = "";
        private string _resource = "";
        private string[] _chips = Array.Empty<string>();
        private bool _selected, _hover;

        public ClassCard()
        {
            Cursor = Cursors.Hand;
        }

        public string ClassName => _className;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Selected { get => _selected; set { _selected = value; Invalidate(); } }

        /// <summary>Shows a class. The numbers come from a fresh level 1 hero of that class.</summary>
        public void SetClass(string className)
        {
            _className = className;
            _description = GameRun.ClassDescription(className);
            var hero = GameRun.CreatePlayerForClass(className);
            _resource = hero.ResourceName;
            // The hero's best main stat, so each card shows what the class is good at.
            var (stat, value) = hero.Strength >= hero.Intellect && hero.Strength >= hero.Dexterity ? ("Strength", hero.Strength)
                : hero.Intellect >= hero.Dexterity ? ("Intellect", hero.Intellect) : ("Dexterity", hero.Dexterity);
            _chips = new[] { $"{hero.MaxHp} Health", $"{hero.Armor} Armor", $"{value} {stat}" };
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true; Invalidate();
            if (AudioManager.IsInitialized) AudioManager.Instance.PlaySound(SoundRole.ButtonHover);
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnClick(EventArgs e)
        {
            if (AudioManager.IsInitialized) AudioManager.Instance.PlaySound(SoundRole.MenuButtonClick);
            base.OnClick(e);
        }

        protected override void PaintDesign(Graphics g, int w, int h)
        {
            var all = new Rectangle(0, 0, w, h);
            g.Clear(UITheme.COL_BG);
            UiArt.FillStone(g, all);
            var cc = UiArt.ClassColor(_className);

            // A wash of the class colour from the left, stronger when chosen or hovered.
            int alpha = _selected ? 120 : _hover ? 90 : 55;
            using (var wash = new LinearGradientBrush(new Rectangle(-1, 0, w + 2, h), Color.FromArgb(alpha, MmoSkin.Scale(cc, .45f)), Color.FromArgb(150, 8, 6, 5), 0f))
                g.FillRectangle(wash, all);
            MmoSkin.DrawFrame(g, all, _selected ? MmoSkin.GoldHi : _hover ? MmoSkin.Gold : Color.FromArgb(90, 80, 64), 3);
            if (_className.Length == 0) return;

            if (_selected)
            {
                UiArt.DrawIcon(g, "check", new Rectangle(w - 150, 26, 24, 24), UiArt.WowYellow);
                DrawShadowText(g, "Chosen", ChosenFont, UiArt.WowYellow, new Rectangle(w - 120, 24, 100, 30), TextFormatFlags.Left);
            }

            UiArt.DrawClassPortrait(g, new Rectangle(50, (h - 270) / 2 - 20, 270, 270), _className);

            int x = 360, tw = w - x - 40, y = 150;
            DrawShadowText(g, _className, NameFont, cc, new Rectangle(x, y, tw, NameFont.Height + 6), TextFormatFlags.Left | TextFormatFlags.EndEllipsis, 2);
            y += NameFont.Height + 4;
            DrawShadowText(g, $"Uses {_resource}", RoleFont, UiArt.WowYellow, new Rectangle(x, y, tw, RoleFont.Height + 4), TextFormatFlags.Left);
            y += RoleFont.Height + 18;
            var descRect = new Rectangle(x, y, tw, DescFont.Height * 5 + 4);
            TextRenderer.DrawText(g, _description, DescFont, descRect, Color.FromArgb(225, 214, 190),
                TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            y += TextRenderer.MeasureText(g, _description, DescFont, new Size(tw, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height + 26;

            // Little framed chips with the starting numbers.
            int cx = x;
            foreach (var chip in _chips)
            {
                int cw = TextRenderer.MeasureText(g, chip, ChipFont, Size.Empty, TextFormatFlags.NoPadding).Width + 28;
                var r = new Rectangle(cx, y, cw, 36);
                using (var fill = new SolidBrush(Color.FromArgb(170, 10, 8, 6))) g.FillRectangle(fill, r);
                using (var rim = new Pen(Color.FromArgb(150, MmoSkin.Rim), 1)) g.DrawRectangle(rim, r);
                TextRenderer.DrawText(g, chip, ChipFont, r, Color.FromArgb(232, 220, 192),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                cx += cw + 12;
            }
        }
    }
}
