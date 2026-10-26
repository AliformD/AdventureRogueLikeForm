using System;
using System.Runtime.CompilerServices;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// A dark, game-style hover box (like WoW's tooltips) instead of the plain white Windows one.
    ///
    /// Text rules:
    ///   • the first line is the title, drawn bigger in gold (or the colour from SetTitleColor)
    ///   • a line made of "─" is drawn as a thin divider
    ///   • a line like "+5 Armor" is green and "-2 Crit" is red
    ///   • every other line is normal text
    /// </summary>
    internal sealed class GameTooltip : ToolTip
    {
        private static readonly Font TitleFont = new("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font BodyFont  = new("Segoe UI", 15f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Color Back     = Color.FromArgb(240, 12, 12, 22);
        private static readonly Color Border   = Color.FromArgb(120, 110, 80);

        private const int Pad = 10;
        private const int MaxTextWidth = 460;
        private const int DividerHeight = 9;

        // Optional title colour per control (for example an item's rarity colour).
        private readonly ConditionalWeakTable<Control, object> _titleColors = new();

        public GameTooltip(int showMs = 30000)
        {
            OwnerDraw = true;
            ShowAlways = true;
            AutoPopDelay = showMs;
            InitialDelay = 250;
            ReshowDelay = 100;
            UseFading = false;
            UseAnimation = false;
            Popup += OnPopup;
            Draw += OnDraw;
        }

        /// <summary>Draw this control's tooltip title in a different colour.</summary>
        public void SetTitleColor(Control control, Color color) => _titleColors.AddOrUpdate(control, color);

        private static bool IsDivider(string line) => line.Length > 0 && line.Trim().Trim('─').Length == 0;

        private static Font FontFor(int index) => index == 0 ? TitleFont : BodyFont;

        private static Size Measure(string line, Font font)
            => TextRenderer.MeasureText(line.Length == 0 ? " " : line, font, new Size(MaxTextWidth, 0),
                   TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);

        private static string[] Lines(string? text) => (text ?? "").Replace("\r", "").Split('\n');

        private void OnPopup(object? sender, PopupEventArgs e)
        {
            string text = e.AssociatedControl == null ? "" : GetToolTip(e.AssociatedControl);
            // Show(text, control) does not register text with GetToolTip, so fall back to the last shown text.
            if (string.IsNullOrEmpty(text)) text = _lastShown ?? "";

            int width = 0, height = 0;
            var lines = Lines(text);
            for (int i = 0; i < lines.Length; i++)
            {
                if (IsDivider(lines[i])) { height += DividerHeight; continue; }
                var size = Measure(lines[i], FontFor(i));
                width = Math.Max(width, size.Width);
                height += size.Height + (i == 0 ? 4 : 1);
            }
            e.ToolTipSize = new Size(width + Pad * 2, height + Pad * 2);
        }

        private void OnDraw(object? sender, DrawToolTipEventArgs e)
        {
            var g = e.Graphics;
            using (var back = new SolidBrush(Back)) g.FillRectangle(back, e.Bounds);
            using (var pen = new Pen(Border, 2)) g.DrawRectangle(pen, 1, 1, e.Bounds.Width - 2, e.Bounds.Height - 2);

            Color titleColor = e.AssociatedControl != null && _titleColors.TryGetValue(e.AssociatedControl, out var c)
                ? (Color)c : UITheme.COL_GOLD_LIGHT;

            int y = Pad;
            var lines = Lines(e.ToolTipText);
            for (int i = 0; i < lines.Length; i++)
            {
                if (IsDivider(lines[i]))
                {
                    using var pen = new Pen(Color.FromArgb(70, 70, 90));
                    g.DrawLine(pen, Pad, y + DividerHeight / 2, e.Bounds.Width - Pad, y + DividerHeight / 2);
                    y += DividerHeight;
                    continue;
                }
                var font = FontFor(i);
                var size = Measure(lines[i], font);
                TextRenderer.DrawText(g, lines[i], font, new Rectangle(Pad, y, MaxTextWidth, size.Height),
                    LineColor(lines[i], i, titleColor), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                y += size.Height + (i == 0 ? 4 : 1);
            }
        }

        private static readonly Color Gain = Color.FromArgb(80, 220, 100);
        private static readonly Color Loss = Color.FromArgb(235, 90, 75);

        // Title line, then "+5 Armor" in green and "-2 Crit" in red (item comparisons).
        private static Color LineColor(string line, int index, Color titleColor)
        {
            if (index == 0) return titleColor;
            if (line.Length > 1 && char.IsDigit(line[1]))
            {
                if (line[0] == '+') return Gain;
                if (line[0] == '-') return Loss;
            }
            return UITheme.COL_TEXT;
        }

        private string? _lastShown;

        /// <summary>Shows the tooltip right under a control (used for hover-on-enter style tooltips).</summary>
        public void ShowBelow(string text, Control control)
        {
            _lastShown = text;
            Show(text, control, 0, control.Height);
        }
    }
}
