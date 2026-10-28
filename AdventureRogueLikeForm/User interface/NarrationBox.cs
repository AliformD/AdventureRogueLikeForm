using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// Pokémon-style message box for fights (Work Notes 4). It types one line at a time
    /// ("You cast Frostbolt!", "41 damage dealt to Goblin."), keeping the line before it
    /// above so you can follow along. Click it to finish the line straight away.
    /// </summary>
    internal sealed class NarrationBox : Control
    {
        private static readonly Color Paper  = Color.FromArgb(248, 244, 232);
        private static readonly Color Ink    = Color.FromArgb(40, 40, 52);
        private static readonly Color Faded  = Color.FromArgb(130, 128, 140);
        private static readonly Color Frame  = Color.FromArgb(60, 70, 100);
        private static readonly Color Accent = Color.FromArgb(200, 70, 60);

        private string _previous = "", _current = "";
        private bool _skip, _waiting;

        public NarrationBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Click += (s, e) => _skip = true;
        }

        /// <summary>Clears the box and shows <paramref name="text"/> at once (e.g. "What will Hero do?").</summary>
        public void ShowNow(string text, bool waitingForPlayer)
        {
            _previous = "";
            _current = text;
            _waiting = waitingForPlayer;
            Invalidate();
        }

        /// <summary>Types a line letter by letter at <paramref name="speed"/>. The old line moves up.</summary>
        public async Task SayAsync(string line, TextSpeed speed)
        {
            _previous = _current;
            _current = "";
            _waiting = false;
            _skip = false;

            int delay = Narration.LetterDelayMs(speed);
            // Windows timers can't tick much faster than ~15 ms, so type more letters per tick instead.
            int perTick = delay <= 0 ? line.Length : Math.Max(1, (int)Math.Ceiling(15.0 / delay));
            for (int shown = 0; shown < line.Length && !_skip && !IsDisposed;)
            {
                shown = Math.Min(line.Length, shown + perTick);
                _current = line[..shown];
                Invalidate();
                if (shown < line.Length) await Task.Delay(Math.Max(delay * perTick, 15));
            }
            _current = line;
            if (!IsDisposed) Invalidate();
        }

        /// <summary>Waits so the line can be read. A click cuts the wait short.</summary>
        public async Task HoldAsync(int ms)
        {
            _skip = false;
            for (int waited = 0; waited < ms && !_skip && !IsDisposed; waited += 30)
                await Task.Delay(30);
        }

        // Fonts by pixel size, made once and shared (sized from the box height so they scale with it).
        private static readonly Dictionary<int, Font> Fonts = new();
        private static Font FontPx(int px)
        {
            if (!Fonts.TryGetValue(px, out var f))
                Fonts[px] = f = new Font("Segoe UI", Math.Max(8, px), FontStyle.Bold, GraphicsUnit.Pixel);
            return f;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? Color.Black);

            // Rounded paper box with a double frame, like the classic games.
            var outer = new Rectangle(2, 2, Width - 5, Height - 5);
            using (var path = Rounded(outer, 14))
            {
                using (var paper = new SolidBrush(Paper)) g.FillPath(paper, path);
                using (var pen = new Pen(Frame, 4)) g.DrawPath(pen, path);
            }
            var inner = Rectangle.Inflate(outer, -7, -7);
            using (var path = Rounded(inner, 9))
            using (var pen = new Pen(Accent, 2)) g.DrawPath(pen, path);

            int pad = Math.Max(12, Height / 9);
            var font = FontPx(Height / 7);
            var textArea = Rectangle.Inflate(inner, -pad + 6, -pad + 6);
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left;

            int lineH = TextRenderer.MeasureText(g, "Ag", font, textArea.Size, flags).Height;
            if (_previous.Length > 0)
            {
                var prevSize = TextRenderer.MeasureText(g, _previous, font, textArea.Size, flags);
                TextRenderer.DrawText(g, _previous, font, new Rectangle(textArea.X, textArea.Y, textArea.Width, prevSize.Height), Faded, flags);
                textArea = new Rectangle(textArea.X, textArea.Y + prevSize.Height + lineH / 4, textArea.Width, textArea.Height - prevSize.Height - lineH / 4);
            }
            TextRenderer.DrawText(g, _current, font, textArea, Ink, flags);

            // The little arrow that says "your move".
            if (_waiting)
            {
                int s = Math.Max(8, Height / 12);
                int x = inner.Right - s * 2, y = inner.Bottom - s * 2;
                using var brush = new SolidBrush(Accent);
                g.FillPolygon(brush, new[] { new Point(x, y), new Point(x + s, y), new Point(x + s / 2, y + s * 2 / 3) });
            }
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
