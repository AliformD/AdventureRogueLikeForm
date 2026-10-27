using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// WoW-style buff and debuff bar (Work Notes 7).
    ///
    /// Each effect is a square icon: its colour shows what it is (green buff, red debuff,
    /// school colour for damage over time, a thick orange frame for crowd control),
    /// the number in the corner is turns left, and hovering shows its name and what it does.
    /// While someone is crowd controlled a bold banner ("STUNNED · 2 turns") sits in front.
    ///
    /// The icons are made once and reused every update (only shown or hidden), so a long
    /// fight never piles up new controls or fonts.
    /// </summary>
    internal static class AuraBar
    {
        public const int IconSize = 46;

        /// <summary>Shows <paramref name="effects"/> in <paramref name="container"/>, reusing its icons.</summary>
        public static void Update(FlowLayoutPanel container, IReadOnlyList<ActiveEffect> effects, GameTooltip tooltip)
        {
            container.SuspendLayout();

            // First child is always the CC banner.
            if (container.Controls.Count == 0 || container.Controls[0] is not CcBanner)
            {
                container.Controls.Clear();
                container.Controls.Add(new CcBanner());
            }
            var banner = (CcBanner)container.Controls[0];
            string? bannerText = AuraInfo.CcBanner(effects);
            banner.Visible = bannerText != null;
            if (bannerText != null) banner.Set(bannerText, AuraInfo.CcStopsTurn(effects));

            var shown = AuraInfo.Order(effects);
            for (int i = 0; i < shown.Count; i++)
            {
                AuraIcon icon;
                if (i + 1 < container.Controls.Count) icon = (AuraIcon)container.Controls[i + 1];
                else { icon = new AuraIcon(); container.Controls.Add(icon); }
                icon.Set(shown[i]);
                icon.Visible = true;
                tooltip.SetToolTip(icon, CombatInfo.ExplainEffect(shown[i]));
            }
            for (int i = shown.Count + 1; i < container.Controls.Count; i++)
            {
                container.Controls[i].Visible = false;
                tooltip.SetToolTip(container.Controls[i], null);
            }
            container.ResumeLayout();
        }

        // Shared fonts by pixel size, made once and never freed (a handful at most).
        private static readonly Dictionary<(int px, FontStyle style), Font> Fonts = new();
        internal static Font FontPx(int px, FontStyle style)
        {
            px = Math.Max(6, px);
            if (!Fonts.TryGetValue((px, style), out var f))
                Fonts[(px, style)] = f = new Font("Segoe UI", px, style, GraphicsUnit.Pixel);
            return f;
        }

        /// <summary>The icon colour: school for damage over time, family for crowd control.</summary>
        internal static Color IconColor(ActiveEffect fx)
        {
            if (AuraInfo.IsCc(fx))
                return CrowdControl.GetFamily(fx.Name) switch
                {
                    CcFamily.Stun or CcFamily.Incapacitate => Color.FromArgb(150, 110, 20),
                    CcFamily.Fear or CcFamily.Charm        => Color.FromArgb(90, 40, 120),
                    CcFamily.Freeze or CcFamily.Slow       => Color.FromArgb(40, 100, 150),
                    CcFamily.Root                          => Color.FromArgb(60, 100, 40),
                    CcFamily.Silence or CcFamily.Interrupt => Color.FromArgb(110, 50, 140),
                    _                                      => Color.FromArgb(100, 90, 80),
                };
            if (fx.Type is "dot" or "hot")
                return fx.Type == "hot" ? Color.FromArgb(40, 120, 60) : fx.School switch
                {
                    SpellSchool.Fire    => Color.FromArgb(170, 70, 20),
                    SpellSchool.Frost   => Color.FromArgb(40, 110, 170),
                    SpellSchool.Nature  => Color.FromArgb(60, 120, 30),
                    SpellSchool.Shadow  => Color.FromArgb(80, 40, 110),
                    SpellSchool.Arcane  => Color.FromArgb(140, 60, 150),
                    SpellSchool.Holy    => Color.FromArgb(160, 140, 50),
                    _                   => Color.FromArgb(130, 30, 30),   // physical = bleed
                };
            return fx.IsBuff ? Color.FromArgb(30, 90, 45) : Color.FromArgb(100, 30, 30);
        }

        /// <summary>One square aura icon.</summary>
        private sealed class AuraIcon : Control
        {
            private string _initials = "", _turns = "", _stacks = "";
            private Color _fill, _frame;
            private int _frameWidth;

            public AuraIcon()
            {
                Size = new Size(IconSize, IconSize);
                Margin = new Padding(3);
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                Cursor = Cursors.Help;
            }

            public void Set(ActiveEffect fx)
            {
                _initials = AuraInfo.Initials(fx.Name);
                _turns = fx.TurnsLeft > 0 ? fx.TurnsLeft.ToString() : "";
                _stacks = fx.MaxStacks > 1 && fx.StackCount > 1 ? $"x{fx.StackCount}" : "";
                _fill = IconColor(fx);
                bool cc = AuraInfo.IsCc(fx);
                _frame = cc ? Color.FromArgb(255, 170, 40) : fx.IsBuff ? Color.FromArgb(90, 220, 110) : Color.FromArgb(230, 70, 60);
                _frameWidth = cc ? 3 : 2;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = ClientRectangle;

                using (var brush = new LinearGradientBrush(r, ControlPaint.Light(_fill, 0.3f), ControlPaint.Dark(_fill, 0.1f), 90f))
                    g.FillRectangle(brush, r);

                int px = Height;
                TextRenderer.DrawText(g, _initials, FontPx(px * 2 / 5, FontStyle.Bold), r, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                var small = FontPx(px * 3 / 10, FontStyle.Bold);
                if (_turns.Length > 0) DrawCorner(g, _turns, small, ContentAlignment.BottomRight);
                if (_stacks.Length > 0) DrawCorner(g, _stacks, small, ContentAlignment.TopRight);

                using var pen = new Pen(_frame, _frameWidth) { Alignment = PenAlignment.Inset };
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }

            // Text in a corner with a dark outline so it reads on any icon colour.
            private void DrawCorner(Graphics g, string text, Font font, ContentAlignment corner)
            {
                var size = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding);
                int x = Width - size.Width - 3;
                int y = corner == ContentAlignment.TopRight ? 2 : Height - size.Height - 1;
                var flags = TextFormatFlags.NoPadding;
                foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                    TextRenderer.DrawText(g, text, font, new Point(x + dx, y + dy), Color.Black, flags);
                TextRenderer.DrawText(g, text, font, new Point(x, y), Color.White, flags);
            }
        }

        /// <summary>The bold "STUNNED · 2 turns" strip shown while crowd controlled.</summary>
        private sealed class CcBanner : Label
        {
            public CcBanner()
            {
                AutoSize = true;
                Margin = new Padding(3, 3, 6, 3);
                Padding = new Padding(8, 0, 8, 0);
                MinimumSize = new Size(0, IconSize);
                TextAlign = ContentAlignment.MiddleCenter;
                Font = new Font("Segoe UI", 13f, FontStyle.Bold);
                ForeColor = Color.White;
                Visible = false;
            }

            public void Set(string text, bool losesTurn)
            {
                Text = text;
                BackColor = losesTurn ? Color.FromArgb(190, 70, 20) : Color.FromArgb(120, 90, 20);
            }
        }
    }
}
