using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// The inside of the Character window, laid out like WoW's character sheet:
    ///   • gear slots down both sides of a glowing class figure (hover a slot to see the item),
    ///   • health, resource and XP bars under the figure,
    ///   • the stats grouped into Attributes, Offense, Defense and Progress panels on the right.
    /// </summary>
    internal sealed class CharacterSheet : DesignControl
    {
        public const int DesignW = 1660, DesignH = 830;

        private static readonly Font NameFont   = UiFonts.Title(46f, GraphicsUnit.Pixel);
        private static readonly Font SubFont    = UiFonts.Ui(22f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font HeadFont   = UiFonts.Ui(24f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font RowFont    = new("Segoe UI", 17f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font ValueFont  = new("Segoe UI", 17f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font RatingFont = new("Segoe UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font SlotFont   = new("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font BarLabel   = new("Segoe UI", 14f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Color Cream     = Color.FromArgb(232, 220, 192);
        private static readonly Color Rating    = Color.FromArgb(110, 220, 110);

        // Gear slots: (slot name in the game data, label on screen, icon). Left column, then right.
        private static readonly (string slot, string label, string icon)[] LeftSlots =
            { ("Helm", "Head", "helm"), ("Chest", "Chest", "chest"), ("Pants", "Legs", "legs") };
        private static readonly (string slot, string label, string icon)[] RightSlots =
            { ("Gloves", "Hands", "hand"), ("Boots", "Feet", "boot"), ("Ring", "Ring", "ring"), ("Weapon", "Weapon", "sword") };

        private const int SlotSize = 100, SlotStep = 136, SlotTop = 150;
        private static readonly Rectangle Doll = new(150, 140, 460, 560);

        private readonly GearSlot[] _slots;
        private readonly GameTooltip _tooltip = new(8000);
        private readonly GameTooltip _statTip = new(30000);
        private readonly System.Collections.Generic.List<StatHotspot> _rows = new();
        private GameRun? _run;

        public CharacterSheet()
        {
            Size = new Size(DesignW, DesignH);
            _slots = LeftSlots.Select((s, i) => new GearSlot(s.slot, s.label, s.icon, new Point(20, SlotTop + i * SlotStep)))
                .Concat(RightSlots.Select((s, i) => new GearSlot(s.slot, s.label, s.icon, new Point(Doll.Right + 20, SlotTop + i * SlotStep))))
                .ToArray();
            foreach (var s in _slots) Controls.Add(s);

            // An invisible hover area over every stat row, for its hover box.
            foreach (var panel in Panels)
                for (int i = 0; i < panel.Rows.Length; i++)
                {
                    var spot = new StatHotspot(panel.Rows[i]) { Bounds = RowRect(panel.X, panel.Y, i) };
                    _rows.Add(spot);
                    Controls.Add(spot);
                }
        }

        public void SetRun(GameRun? run)
        {
            _run = run;
            foreach (var s in _slots)
            {
                var item = run?.Player.EquippedGear?.FirstOrDefault(g => string.Equals(g.Slot, s.SlotName, StringComparison.OrdinalIgnoreCase));
                s.Item = item;
                _tooltip.SetToolTip(s, item == null ? $"{s.Label}\nNothing equipped." : ScreenHelpers.BuildItemTooltipText(item));
                _tooltip.SetTitleColor(s, item == null ? UITheme.COL_TEXT_DIM : UITheme.RarityColor(item.Rarity));
            }
            foreach (var row in _rows)
                _statTip.SetToolTip(row, run == null ? "" : StatExplainer.Explain(row.Stat, run.Player));
            Invalidate(true);
        }

        protected override void PaintDesign(Graphics g, int w, int h)
        {
            g.Clear(UITheme.COL_BG);
            UiArt.FillStone(g, new Rectangle(0, 0, w, h));
            if (_run == null) return;
            var p = _run.Player;
            var cc = UiArt.ClassColor(p.ClassType);
            bool atCap = p.MaxLevel > 0 && p.Level >= p.MaxLevel;

            // Header: portrait, name, level and zone.
            UiArt.DrawClassPortrait(g, new Rectangle(24, 10, 110, 110), p.ClassType, p.Level);
            DrawShadowText(g, p.Name, NameFont, cc, new Rectangle(154, 18, 620, NameFont.Height + 6), TextFormatFlags.Left | TextFormatFlags.EndEllipsis, 2);
            DrawShadowText(g, $"Level {p.Level} {p.ClassType}  ·  {_run.CurrentBiome.Name}", SubFont, UiArt.WowYellow,
                new Rectangle(156, 76, 620, SubFont.Height + 4), TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            // Slot names under each gear slot. Use the slot's design spot, not s.Left/s.Top: those are
            // real screen pixels, so on a scaled screen (like 4K) the names landed on the stat list.
            foreach (var s in _slots)
                TextRenderer.DrawText(g, s.Label.ToUpperInvariant(), SlotFont, new Rectangle(s.DesignSpot.X - 10, s.DesignSpot.Y + SlotSize + 4, SlotSize + 20, 16),
                    UITheme.COL_TEXT_DIM, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);

            PaintFigure(g, p.ClassType, cc);

            // Bars under the figure.
            int barY = Doll.Bottom + 46, barW = 230, barGap = 20, bx = 20;
            BarBlock(g, bx, barY, barW, "HEALTH", $"{p.Hp} / {p.MaxHp}", Fraction(p.Hp, p.MaxHp), HeroBar.HpColor(p.Hp, p.MaxHp));
            BarBlock(g, bx + barW + barGap, barY, barW, p.ResourceName.ToUpperInvariant(), $"{p.Mana} / {p.MaxMana}",
                Fraction(p.Mana, p.MaxMana), HeroBar.ResourceColor(p.ResourceName));
            BarBlock(g, bx + 2 * (barW + barGap), barY, barW, "EXPERIENCE", atCap ? "MAX" : $"{p.XP} / {p.XPToNextLevel}",
                atCap ? 1 : Fraction(p.XP, p.XPToNextLevel), HeroBar.XpPurple);

            // Stat panels, two columns. Hover a row for what the stat does (see StatExplainer).
            foreach (var panel in Panels)
                StatPanel(g, panel.X, panel.Y, ColW, panel.Title, panel.Rows.Select(name => RowValues(name, p, _run, atCap)).ToArray());
        }

        // The four stat panels: where they sit and which stats they list (names match StatExplainer).
        private const int Col1 = 820, Col2 = 1250, ColW = 400, PanelTop = 10, RowStep = 40, RowH = 38, HeadH = 50;
        private const int LowerTop = PanelTop + HeadH + 5 * RowStep + 30;
        private static readonly (string Title, int X, int Y, string[] Rows)[] Panels =
        {
            ("Attributes", Col1, PanelTop, new[] { "Strength", "Intellect", "Dexterity", "Attack Power", "Spell Power" }),
            ("Offense",    Col2, PanelTop, new[] { "Crit Chance", "Crit Damage", "Haste", "Hit" }),
            ("Defense",    Col1, LowerTop, new[] { "Armor", "Block", "Dodge", "Parry", "Leech" }),
            ("Progress",   Col2, LowerTop, new[] { "Level", "Experience", "Gold", "Talent Points", "World bosses" }),
        };

        /// <summary>One row on a panel, in design units.</summary>
        private static Rectangle RowRect(int panelX, int panelY, int index) => new(panelX, panelY + HeadH + index * RowStep, ColW, RowH);

        /// <summary>The value (and rating, if any) shown for a stat.</summary>
        private static (string label, string value, string rating) RowValues(string name, Character p, GameRun run, bool atCap) => name switch
        {
            "Strength"      => (name, p.Strength.ToString(), ""),
            "Intellect"     => (name, p.Intellect.ToString(), ""),
            "Dexterity"     => (name, p.Dexterity.ToString(), ""),
            "Attack Power"  => (name, p.AttackPower.ToString(), ""),
            "Spell Power"   => (name, p.SpellPower.ToString(), ""),
            "Crit Chance"   => (name, $"{(int)Math.Round(p.CritChance * 100)}%", p.CritRating.ToString()),
            "Crit Damage"   => (name, $"{p.CritMultiplier:F2}x", ""),
            "Haste"         => (name, p.Haste.ToString(), ""),
            "Hit"           => (name, $"{p.HitChance * 100:F1}%", p.HitRating.ToString()),
            "Armor"         => (name, p.Armor.ToString(), ""),
            "Block"         => (name, p.Block.ToString(), ""),
            "Dodge"         => (name, $"{p.DodgeChance * 100:F1}%", p.DodgeRating.ToString()),
            "Parry"         => (name, $"{p.ParryChance * 100:F1}%", p.ParryRating.ToString()),
            "Leech"         => (name, $"{p.LeechPercent * 100:F1}%", p.Leech.ToString()),
            "Level"         => (name, p.Level.ToString(), ""),
            "Experience"    => (name, atCap ? "MAX (XP → Gold)" : $"{p.XP} / {p.XPToNextLevel}", ""),
            "Gold"          => (name, p.GoldCoins.ToString(), ""),
            "Talent Points" => (name, p.TalenPoints.ToString(), ""),
            "World bosses"  => (name, $"{run.WorldBossesDefeated} / 3", ""),
            _               => (name, "", ""),
        };

        /// <summary>The middle of the sheet: a dark alcove with the class emblem glowing over a pedestal.</summary>
        private static void PaintFigure(Graphics g, string? className, Color cc)
        {
            var r = Doll;
            using (var dark = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(14, 12, 10), Color.FromArgb(4, 3, 3), 90f))
                g.FillRectangle(dark, r);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var clip = g.Clip;
            g.SetClip(r);
            using (var path = new GraphicsPath())
            {
                var glowR = new Rectangle(r.X - 60, r.Y + 40, r.Width + 120, r.Height - 40);
                path.AddEllipse(glowR);
                using var glow = new PathGradientBrush(path) { CenterColor = Color.FromArgb(110, cc), SurroundColors = new[] { Color.FromArgb(0, cc) } };
                g.FillPath(glow, path);
            }
            // Pedestal: a glowing ring on the floor.
            var floor = new Rectangle(r.X + 70, r.Bottom - 110, r.Width - 140, 56);
            using (var ring = new Pen(Color.FromArgb(200, cc), 3)) g.DrawEllipse(ring, floor);
            using (var ring = new Pen(Color.FromArgb(60, cc), 12)) g.DrawEllipse(ring, floor);
            int icon = 250;
            var ir = new Rectangle(r.X + (r.Width - icon) / 2, r.Y + 110, icon, icon);
            UiArt.DrawGlowingIcon(g, UiArt.ClassIcon(className), ir, MmoSkin.Lighten(cc, .45f), cc);
            g.Clip = clip;
            g.SmoothingMode = SmoothingMode.None;
            MmoSkin.DrawFrame(g, r, Color.FromArgb(90, 80, 64), 2);
        }

        private static void BarBlock(Graphics g, int x, int y, int w, string label, string numbers, float fraction, Color color)
        {
            TextRenderer.DrawText(g, label, BarLabel, new Rectangle(x, y, w, 20), UITheme.COL_TEXT_DIM, TextFormatFlags.Left | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, numbers, BarLabel, new Rectangle(x, y, w, 20), Cream, TextFormatFlags.Right | TextFormatFlags.NoPadding);
            MmoSkin.DrawBar(g, new Rectangle(x, y + 24, w, 24), fraction, color);
        }

        /// <summary>A stat group: a gold-brown heading strip, then one row per stat. Returns the bottom.</summary>
        private static int StatPanel(Graphics g, int x, int y, int w, string title, (string label, string value, string rating)[] rows)
        {
            var head = new Rectangle(x, y, w, 44);
            using (var b = new LinearGradientBrush(head, Color.FromArgb(110, 82, 36), Color.FromArgb(0, 40, 30, 20), 0f)) g.FillRectangle(b, head);
            using (var line = new Pen(Color.FromArgb(120, MmoSkin.Gold), 1)) g.DrawLine(line, x, y, x + w, y);
            DrawShadowText(g, title, HeadFont, UiArt.WowYellow, new Rectangle(x + 14, y, w - 28, 44), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            int ry = y + 50;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = new Rectangle(x, ry, w, 38);
                if (i % 2 == 0) using (var stripe = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillRectangle(stripe, row);
                var (label, value, rating) = rows[i];
                TextRenderer.DrawText(g, label, RowFont, new Rectangle(x + 14, ry, w / 2, 38), Cream,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                int right = x + w - 14;
                if (rating.Length > 0)
                {
                    int rw = TextRenderer.MeasureText(g, rating, RatingFont, Size.Empty, TextFormatFlags.NoPadding).Width;
                    TextRenderer.DrawText(g, rating, RatingFont, new Rectangle(right - rw, ry + 4, rw + 2, 30), Rating,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    right -= rw + 8;
                }
                TextRenderer.DrawText(g, value, ValueFont, new Rectangle(x + w / 2, ry, right - x - w / 2, 38), Color.White,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                ry += 40;
            }
            return ry;
        }

        /// <summary>
        /// A see-through hover area over one stat row. It shows the sheet behind it (copied from the
        /// sheet's picture) and a faint gold glow while the mouse is on it.
        /// </summary>
        private sealed class StatHotspot : Control
        {
            private bool _hover;
            public string Stat { get; }

            public StatHotspot(string stat)
            {
                Stat = stat;
                Cursor = Cursors.Help;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if (Parent is DesignControl dc && dc.PaintChildBackground(e.Graphics, this)) return;
                e.Graphics.Clear(UITheme.COL_BG);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (!_hover) return;
                using var glow = new SolidBrush(Color.FromArgb(40, MmoSkin.GoldHi));
                e.Graphics.FillRectangle(glow, ClientRectangle);
                using var line = new Pen(Color.FromArgb(150, MmoSkin.Gold), 1);
                e.Graphics.DrawRectangle(line, 0, 0, Width - 1, Height - 1);
            }
        }

        /// <summary>One gear slot: a beveled square showing the item's icon in its rarity colour (or a dim outline if empty).</summary>
        private sealed class GearSlot : DesignControl
        {
            private readonly string _icon;
            private GearItem? _item;
            private bool _hover;

            public string SlotName { get; }
            public string Label { get; }

            /// <summary>Where the slot sits on the sheet in design units (Location is in real pixels once scaled).</summary>
            public Point DesignSpot { get; }

            [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
            public GearItem? Item { get => _item; set { _item = value; Invalidate(); } }

            public GearSlot(string slot, string label, string icon, Point designSpot)
            {
                SlotName = slot; Label = label; _icon = icon; DesignSpot = designSpot;
                Location = designSpot;
                Size = new Size(SlotSize, SlotSize);
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void PaintDesign(Graphics g, int w, int h)
            {
                g.Clear(UITheme.COL_BG);
                UiArt.FillStone(g, new Rectangle(0, 0, w, h));
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var o = new Rectangle(0, 0, w - 1, h - 1);
                var rarity = _item != null ? UITheme.RarityColor(_item.Rarity) : Color.FromArgb(80, 74, 64);
                using (var ink = new SolidBrush(MmoSkin.Ink)) { using var p = MmoSkin.Rounded(o, 6); g.FillPath(ink, p); }
                Color rimHi = _hover ? MmoSkin.GoldHi : _item != null ? MmoSkin.Lighten(rarity, .4f) : Color.FromArgb(150, 140, 116);
                Color rimLo = _hover ? MmoSkin.Gold : _item != null ? MmoSkin.Scale(rarity, .4f) : Color.FromArgb(50, 44, 34);
                using (var rim = new LinearGradientBrush(new Rectangle(0, -1, w, h + 2), rimHi, rimLo, 90f))
                { using var p = MmoSkin.Rounded(Rectangle.Inflate(o, -1, -1), 5); g.FillPath(rim, p); }
                var face = Rectangle.Inflate(o, -4, -4);
                using (var p = MmoSkin.Rounded(face, 4))
                using (var body = new PathGradientBrush(p)
                {
                    CenterPoint = new PointF(face.X + face.Width / 2f, face.Y + face.Height * .4f),
                    CenterColor = _item != null ? MmoSkin.Scale(rarity, .45f) : Color.FromArgb(30, 27, 24),
                    SurroundColors = new[] { Color.FromArgb(10, 8, 7) },
                    FocusScales = new PointF(.2f, .2f),
                })
                    g.FillPath(body, p);
                int icon = (int)(face.Width * .56f);
                var ir = new Rectangle(face.X + (face.Width - icon) / 2, face.Y + (face.Height - icon) / 2, icon, icon);
                if (_item != null) UiArt.DrawGlowingIcon(g, _icon, ir, MmoSkin.Lighten(rarity, .5f), rarity);
                else UiArt.DrawIcon(g, _icon, ir, Color.FromArgb(90, 84, 72));
                g.SmoothingMode = SmoothingMode.None;
            }
        }
    }
}
