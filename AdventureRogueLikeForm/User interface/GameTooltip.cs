using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// A dark, game-style hover box (like WoW's tooltips) instead of the plain white Windows one.
    /// It is our own small window, so it looks and behaves the same on every PC
    /// (the built-in Windows tooltip could show up blank or not at all on some setups).
    ///
    /// Use it like a normal ToolTip: <c>tip.SetToolTip(control, "text")</c>.
    ///
    /// Text rules:
    ///   • the first line is the title, drawn in gold (or the colour from SetTitleColor)
    ///   • a line made of "─" is drawn as a thin divider
    ///   • a line like "+5 Armor" is green and "-2 Crit" is red
    ///   • every other line is normal text
    /// </summary>
    internal sealed class GameTooltip
    {
        private static readonly Font TitleFont = new("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font BodyFont  = new("Segoe UI", 15f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Color Back     = Color.FromArgb(26, 19, 13);
        private static readonly Color Border   = Color.FromArgb(160, 124, 60);
        private static readonly Color Divider  = Color.FromArgb(90, 72, 44);
        private static readonly Color Gain     = Color.FromArgb(80, 220, 100);
        private static readonly Color Loss     = Color.FromArgb(235, 90, 75);

        private const int Pad = 10;
        private const int MaxTextWidth = 460;
        private const int DividerHeight = 9;
        private const int ShowDelayMs = 300;

        private sealed class Entry
        {
            public string Text = "";
            public Color? TitleColor;
        }

        private readonly ConditionalWeakTable<Control, Entry> _entries = new();
        private readonly System.Windows.Forms.Timer _showTimer = new() { Interval = ShowDelayMs };
        private readonly System.Windows.Forms.Timer _hideTimer = new();
        private Control? _pending;   // waiting for the delay
        private Control? _showing;   // tooltip currently on screen for this control

        // One shared window: only one tooltip is ever on screen.
        private static TipWindow? _window;

        public GameTooltip(int showMs = 30000)
        {
            _hideTimer.Interval = showMs;
            _showTimer.Tick += (s, e) =>
            {
                _showTimer.Stop();
                if (_pending != null && IsMouseOver(_pending)) ShowFor(_pending);
            };
            _hideTimer.Tick += (s, e) => HideNow();
        }

        /// <summary>Sets (or changes) the hover text for a control. Empty text means no tooltip.</summary>
        public void SetToolTip(Control control, string? text)
        {
            if (!_entries.TryGetValue(control, out var entry))
            {
                entry = new Entry();
                _entries.Add(control, entry);
                control.MouseEnter += (s, e) => { _pending = control; _showTimer.Stop(); _showTimer.Start(); };
                control.MouseLeave += (s, e) =>
                {
                    // Moving onto a child control still counts as "over" this one.
                    if (IsMouseOver(control)) return;
                    if (_pending == control) { _pending = null; _showTimer.Stop(); }
                    if (_showing == control) HideNow();
                };
                control.MouseDown += (s, e) =>
                {
                    // A click hides the box, and stops one that was about to show (the click may open a window).
                    if (_showing == control) HideNow();
                    if (_pending == control) { _pending = null; _showTimer.Stop(); }
                };
                control.VisibleChanged += (s, e) => { if (!control.Visible && _showing == control) HideNow(); };
                control.Disposed += (s, e) => { if (_showing == control) HideNow(); if (_pending == control) _pending = null; };
            }
            entry.Text = text ?? "";
            if (_showing == control) ShowFor(control); // refresh text that changed while visible
        }

        public string GetToolTip(Control control) => _entries.TryGetValue(control, out var e) ? e.Text : "";

        /// <summary>Draw this control's tooltip title in a different colour (for example an item's rarity).</summary>
        public void SetTitleColor(Control control, Color color)
        {
            SetToolTip(control, GetToolTip(control));
            if (_entries.TryGetValue(control, out var e)) e.TitleColor = color;
        }

        private static bool IsMouseOver(Control c)
            => c.IsHandleCreated && c.Visible && c.RectangleToScreen(c.ClientRectangle).Contains(Cursor.Position);

        private void ShowFor(Control control)
        {
            if (!_entries.TryGetValue(control, out var entry) || string.IsNullOrWhiteSpace(entry.Text)) { HideNow(); return; }

            _window ??= new TipWindow();
            _window.SetContent(entry.Text, entry.TitleColor ?? UITheme.COL_GOLD_LIGHT);

            // Under the control, kept on screen; above it if there is no room below.
            var area = Screen.FromControl(control).WorkingArea;
            var ctl = control.RectangleToScreen(control.ClientRectangle);
            var size = _window.Size;
            int x = Math.Max(area.Left, Math.Min(Cursor.Position.X, area.Right - size.Width));
            int y = ctl.Bottom + 4;
            if (y + size.Height > area.Bottom) y = Math.Max(area.Top, ctl.Top - size.Height - 4);
            _window.Location = new Point(x, y);

            if (!_window.Visible) _window.Show();
            _window.BringToFront();
            _window.Invalidate();
            _showing = control;
            _hideTimer.Stop();
            _hideTimer.Start();
        }

        private void HideNow()
        {
            _hideTimer.Stop();
            _showing = null;
            _window?.Hide();
        }

        // ── Text layout and drawing ─────────────────────────────────────

        private static bool IsDivider(string line) => line.Length > 0 && line.Trim().Trim('─').Length == 0;

        private static Font FontFor(int index) => index == 0 ? TitleFont : BodyFont;

        private static Size Measure(string line, Font font)
            => TextRenderer.MeasureText(line.Length == 0 ? " " : line, font, new Size(MaxTextWidth, 0),
                   TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);

        private static string[] Lines(string text) => text.Replace("\r", "").Split('\n');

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

        /// <summary>The borderless window the tooltip is drawn in. It never takes focus.</summary>
        private sealed class TipWindow : Form
        {
            private string _text = "";
            private Color _titleColor;

            public TipWindow()
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
                BackColor = Back;
                DoubleBuffered = true;
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOPMOST = 0x8;
                    var cp = base.CreateParams;
                    cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                    return cp;
                }
            }

            public void SetContent(string text, Color titleColor)
            {
                _text = text;
                _titleColor = titleColor;
                int width = 0, height = 0;
                var lines = Lines(text);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (IsDivider(lines[i])) { height += DividerHeight; continue; }
                    var size = Measure(lines[i], FontFor(i));
                    width = Math.Max(width, size.Width);
                    height += size.Height + (i == 0 ? 4 : 1);
                }
                Size = new Size(width + Pad * 2, height + Pad * 2);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(Back);
                using (var pen = new Pen(Border, 2)) g.DrawRectangle(pen, 1, 1, Width - 2, Height - 2);

                int y = Pad;
                var lines = Lines(_text);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (IsDivider(lines[i]))
                    {
                        using var pen = new Pen(Divider);
                        g.DrawLine(pen, Pad, y + DividerHeight / 2, Width - Pad, y + DividerHeight / 2);
                        y += DividerHeight;
                        continue;
                    }
                    var font = FontFor(i);
                    var size = Measure(lines[i], font);
                    TextRenderer.DrawText(g, lines[i], font, new Rectangle(Pad, y, MaxTextWidth, size.Height),
                        LineColor(lines[i], i, _titleColor), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    y += size.Height + (i == 0 ? 4 : 1);
                }
            }
        }
    }
}
