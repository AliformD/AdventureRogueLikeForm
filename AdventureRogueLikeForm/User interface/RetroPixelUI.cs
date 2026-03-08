using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Pixel-retro themed visual constants and UI factory helpers.
    /// Drop-in companion / replacement for UITheme with a crunchy 8-bit aesthetic.
    /// All factory methods mirror UITheme signatures so screens can swap with minimal changes.
    /// </summary>
    public static class PixelRetroUI
    {
        // ── Colour Palette ─────────────────────────────────────────────────
        // Deep indigo-black background reminiscent of NES / SNES-era palettes
        public static readonly Color COL_BG = Color.FromArgb(12, 5, 24);
        public static readonly Color COL_PANEL = Color.FromArgb(20, 12, 38);
        public static readonly Color COL_PANEL2 = Color.FromArgb(32, 20, 56);
        public static readonly Color COL_BORDER = Color.FromArgb(72, 48, 120);
        public static readonly Color COL_GOLD = Color.FromArgb(252, 200, 56);
        public static readonly Color COL_GOLD_LIGHT = Color.FromArgb(255, 232, 120);
        public static readonly Color COL_TEXT = Color.FromArgb(228, 228, 216);
        public static readonly Color COL_TEXT_DIM = Color.FromArgb(100, 88, 128);
        public static readonly Color COL_RED = Color.FromArgb(208, 32, 48);
        public static readonly Color COL_RED_LIGHT = Color.FromArgb(248, 72, 72);
        public static readonly Color COL_RED_PANEL = Color.FromArgb(36, 8, 16);
        public static readonly Color COL_BLUE_PANEL = Color.FromArgb(8, 12, 40);
        public static readonly Color COL_HP_GREEN = Color.FromArgb(56, 216, 96);
        public static readonly Color COL_HP_ORANGE = Color.FromArgb(248, 152, 32);
        public static readonly Color COL_HP_RED_BAR = Color.FromArgb(216, 48, 48);
        public static readonly Color COL_MANA_BLUE = Color.FromArgb(64, 128, 248);
        public static readonly Color COL_ENERGY_YEL = Color.FromArgb(248, 208, 48);
        public static readonly Color COL_RAGE_RED = Color.FromArgb(200, 40, 40);

        // ── Extra Retro Accent Colours ─────────────────────────────────────
        public static readonly Color COL_CYAN_ACCENT = Color.FromArgb(80, 232, 248);
        public static readonly Color COL_PIXEL_SHADOW = Color.FromArgb(6, 2, 14);
        public static readonly Color COL_HIGHLIGHT = Color.FromArgb(255, 255, 200);
        public static readonly Color COL_XP_PURPLE = Color.FromArgb(168, 80, 248);

        // ── Rarity Colours (classic loot tiers – punchier saturation) ──────
        public static readonly Color COL_RARITY_COMMON = Color.FromArgb(224, 224, 224);
        public static readonly Color COL_RARITY_UNCOMMON = Color.FromArgb(48, 255, 48);
        public static readonly Color COL_RARITY_RARE = Color.FromArgb(64, 128, 248);
        public static readonly Color COL_RARITY_EPIC = Color.FromArgb(184, 64, 255);
        public static readonly Color COL_RARITY_LEGENDARY = Color.FromArgb(255, 160, 16);

        // ── Pixel-Style Font Preference ────────────────────────────────────
        // Prefer a bitmap / pixel font if installed; fall back to Consolas then Courier New.
        private static readonly string[] _pixelFontCandidates =
            { "Press Start 2P", "PixelMplus10", "Silkscreen", "Consolas", "Courier New" };

        private static string? _resolvedFont;

        /// <summary>The best available pixel-style font family name on this machine.</summary>
        public static string PixelFontFamily
        {
            get
            {
                if (_resolvedFont != null) return _resolvedFont;
                using var installed = new InstalledFontCollection();
                var families = installed.Families;
                foreach (var candidate in _pixelFontCandidates)
                {
                    foreach (var f in families)
                    {
                        if (f.Name.Equals(candidate, System.StringComparison.OrdinalIgnoreCase))
                        {
                            _resolvedFont = candidate;
                            return _resolvedFont;
                        }
                    }
                }
                _resolvedFont = "Courier New";  // ultimate fallback
                return _resolvedFont;
            }
        }

        /// <summary>Shorthand to build a Font with the resolved pixel family.</summary>
        public static Font PixelFont(float size, FontStyle style = FontStyle.Regular)
            => new Font(PixelFontFamily, size, style);

        // ── Rarity Lookup ──────────────────────────────────────────────────
        public static Color RarityColor(string rarity)
        {
            DebugLogger.Log();
            return rarity?.ToLower() switch
            {
                "uncommon" => COL_RARITY_UNCOMMON,
                "rare" => COL_RARITY_RARE,
                "epic" => COL_RARITY_EPIC,
                "legendary" => COL_RARITY_LEGENDARY,
                _ => COL_RARITY_COMMON,
            };
        }

        // ── Rendering Hint Helper ──────────────────────────────────────────
        /// <summary>
        /// Applies pixel-perfect rendering: nearest-neighbour interpolation,
        /// no anti-aliasing, so everything looks crisp and chunky.
        /// Call at the top of any Paint handler for the authentic retro look.
        /// </summary>
        public static void ApplyPixelRendering(Graphics g)
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
        }

        // ── UI Factory Helpers ─────────────────────────────────────────────
        public static Label MakeLabel(string text, int x, int y, int w, int h,
            Font font, Color color, ContentAlignment align)
        {
            DebugLogger.Log();
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                Font = font,
                ForeColor = color,
                BackColor = Color.Transparent,
                TextAlign = align,
            };
        }

        /// <summary>Convenience overload – uses the pixel font automatically.</summary>
        public static Label MakePixelLabel(string text, int x, int y, int w, int h,
            float fontSize, Color color, ContentAlignment align = ContentAlignment.MiddleLeft)
        {
            DebugLogger.Log();
            return MakeLabel(text, x, y, w, h, PixelFont(fontSize), color, align);
        }

        public static Button MakeActionButton(string text, int x, int y, int w, int h,
            Color borderColor, Color backColor)
        {
            DebugLogger.Log();
            var btn = new Button
            {
                Text = text.ToUpperInvariant(),
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = COL_GOLD,
                Font = PixelFont(8f, FontStyle.Bold),
                Cursor = Cursors.Hand,
            };
            btn.FlatAppearance.BorderColor = borderColor;
            btn.FlatAppearance.BorderSize = 2;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(48, 32, 72);
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(64, 48, 24);

            // Retro double-border: outer border drawn by FlatAppearance,
            // inner 1 px highlight along top-left edges (pixel bevel effect).
            btn.Paint += (s, e) =>
            {
                ApplyPixelRendering(e.Graphics);
                using var hi = new Pen(Color.FromArgb(60, 255, 255, 255));
                e.Graphics.DrawLine(hi, 2, 2, btn.Width - 4, 2);       // top highlight
                e.Graphics.DrawLine(hi, 2, 2, 2, btn.Height - 4);      // left highlight
                using var sh = new Pen(COL_PIXEL_SHADOW);
                e.Graphics.DrawLine(sh, 3, btn.Height - 3, btn.Width - 3, btn.Height - 3);  // bottom shadow
                e.Graphics.DrawLine(sh, btn.Width - 3, 3, btn.Width - 3, btn.Height - 3);   // right shadow
            };
            return btn;
        }

        public static void DrawBorder(Panel p)
        {
            DebugLogger.Log();
            p.Paint += (s, e) =>
            {
                ApplyPixelRendering(e.Graphics);
                // Outer border in the main border colour
                using var pen = new Pen(COL_BORDER, 2);
                e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
                // Inner 1 px pixel-bevel highlights
                using var hi = new Pen(Color.FromArgb(40, 255, 255, 255));
                e.Graphics.DrawLine(hi, 2, 2, p.Width - 4, 2);
                e.Graphics.DrawLine(hi, 2, 2, 2, p.Height - 4);
            };
        }

        /// <summary>
        /// Draws a chunky retro dotted / dashed scanline overlay inside a panel
        /// for that CRT-monitor feel.  Add to any panel's Paint event.
        /// </summary>
        public static void DrawScanlines(Panel p, int lineSpacing = 3, int alpha = 14)
        {
            p.Paint += (s, e) =>
            {
                using var brush = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0));
                for (int y = 0; y < p.Height; y += lineSpacing)
                    e.Graphics.FillRectangle(brush, 0, y, p.Width, 1);
            };
        }

        public static Panel MakeCombatantPanel(int x, int y, int w, int h, bool isEnemy)
        {
            DebugLogger.Log();
            var borderCol = isEnemy ? COL_RED : COL_BORDER;
            var p = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = isEnemy ? COL_RED_PANEL : COL_BLUE_PANEL,
                Padding = new Padding(8),
            };
            p.Paint += (s, e) =>
            {
                ApplyPixelRendering(e.Graphics);
                // Thick 2 px retro border
                using var pen = new Pen(borderCol, 2);
                e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
                // Corner accent dots (4 px squares in each corner)
                using var dot = new SolidBrush(COL_GOLD);
                int d = 4;
                e.Graphics.FillRectangle(dot, 2, 2, d, d);
                e.Graphics.FillRectangle(dot, p.Width - d - 3, 2, d, d);
                e.Graphics.FillRectangle(dot, 2, p.Height - d - 3, d, d);
                e.Graphics.FillRectangle(dot, p.Width - d - 3, p.Height - d - 3, d, d);
            };
            return p;
        }

        public static void MakeBarRow(Panel parent, string labelText, int x, int y, int w,
            out Panel track, out Panel fill, out Label valueLabel, Color fillColor)
        {
            DebugLogger.Log();

            var lbl = new Label
            {
                Text = labelText.ToUpperInvariant(),
                Location = new Point(x, y),
                Size = new Size(55, 14),
                Font = PixelFont(6.5f, FontStyle.Bold),
                ForeColor = COL_TEXT_DIM,
                BackColor = Color.Transparent,
            };
            parent.Controls.Add(lbl);

            int barX = x + 58;
            int barW = w - 58 - 70;

            var _track = new Panel
            {
                Location = new Point(barX, y + 1),
                Size = new Size(barW, 12),
                BackColor = Color.FromArgb(14, 8, 26),
            };
            // Chunky 1 px inset border on the track
            _track.Paint += (s, e) =>
            {
                ApplyPixelRendering(e.Graphics);
                using var pen = new Pen(Color.FromArgb(40, 28, 68));
                e.Graphics.DrawRectangle(pen, 0, 0, _track.Width - 1, _track.Height - 1);
            };
            parent.Controls.Add(_track);
            track = _track;

            var _fill = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(barW, 12),
                BackColor = fillColor,
            };
            // Pixel shimmer: a lighter 2 px stripe near the top of the fill bar
            _fill.Paint += (s, e) =>
            {
                ApplyPixelRendering(e.Graphics);
                using var shine = new SolidBrush(Color.FromArgb(60, 255, 255, 255));
                e.Graphics.FillRectangle(shine, 0, 1, _fill.Width, 2);
            };
            _track.Controls.Add(_fill);
            fill = _fill;

            valueLabel = new Label
            {
                Location = new Point(barX + barW + 6, y),
                Size = new Size(62, 14),
                Font = PixelFont(6.5f),
                ForeColor = COL_TEXT,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
            };
            parent.Controls.Add(valueLabel);
        }

        public static Button MakeSpellButton(int x, int y, int w, int h, int index,
            System.EventHandler clickHandler)
        {
            DebugLogger.Log();
            var btn = new Button
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = COL_PANEL2,
                ForeColor = COL_TEXT,
                Font = PixelFont(7f),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 0, 0),
                Tag = index,
                Text = $"\u25B6 SLOT {index + 1}",   // ▶ prefix
                Cursor = Cursors.Hand,
            };
            btn.FlatAppearance.BorderColor = COL_BORDER;
            btn.FlatAppearance.BorderSize = 2;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(48, 32, 72);
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(64, 48, 24);
            if (clickHandler != null) btn.Click += clickHandler;

            btn.Paint += (s, e) =>
            {
                ApplyPixelRendering(e.Graphics);
                // Left accent bar in gold (wider, blockier than original)
                using var brush = new SolidBrush(COL_GOLD);
                e.Graphics.FillRectangle(brush, 0, 0, 4, btn.Height);
                // Tiny slot-index badge in top-right corner
                string badge = (index + 1).ToString();
                using var badgeBrush = new SolidBrush(COL_XP_PURPLE);
                e.Graphics.FillRectangle(badgeBrush, btn.Width - 18, 2, 16, 12);
                using var numBrush = new SolidBrush(COL_HIGHLIGHT);
                using var numFont = PixelFont(5.5f, FontStyle.Bold);
                e.Graphics.DrawString(badge, numFont, numBrush, btn.Width - 16, 3);
            };
            return btn;
        }

        // ── Additional Retro Helpers ───────────────────────────────────────

        /// <summary>
        /// Creates a retro-styled title label with a drop-shadow effect.
        /// Great for screen headers, game-over text, etc.
        /// </summary>
        public static Label MakeTitleLabel(string text, int x, int y, int w, int h,
            float fontSize)
        {
            DebugLogger.Log();
            var lbl = new Label
            {
                Text = text.ToUpperInvariant(),
                Location = new Point(x, y),
                Size = new Size(w, h),
                Font = PixelFont(fontSize, FontStyle.Bold),
                ForeColor = COL_GOLD,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
            };
            lbl.Paint += (s, e) =>
            {
                ApplyPixelRendering(e.Graphics);
                e.Graphics.Clear(Color.Transparent);
                // Shadow layer (offset 2 px down-right)
                using var shadow = new SolidBrush(COL_PIXEL_SHADOW);
                e.Graphics.DrawString(lbl.Text, lbl.Font, shadow,
                    new RectangleF(2, 2, lbl.Width, lbl.Height),
                    new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
                // Main gold text
                using var main = new SolidBrush(COL_GOLD);
                e.Graphics.DrawString(lbl.Text, lbl.Font, main,
                    new RectangleF(0, 0, lbl.Width, lbl.Height),
                    new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
            };
            return lbl;
        }

        /// <summary>
        /// Creates a retro inventory / info panel with corner decorations,
        /// scanlines, and a pixel border.
        /// </summary>
        public static Panel MakeRetroPanel(int x, int y, int w, int h)
        {
            DebugLogger.Log();
            var p = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = COL_PANEL,
                Padding = new Padding(10),
            };
            DrawBorder(p);
            DrawScanlines(p);
            return p;
        }

        /// <summary>
        /// Small pixel-art-style separator line (dashed pattern).
        /// </summary>
        public static Panel MakePixelDivider(int x, int y, int w)
        {
            DebugLogger.Log();
            var div = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, 3),
                BackColor = Color.Transparent,
            };
            div.Paint += (s, e) =>
            {
                ApplyPixelRendering(e.Graphics);
                using var brush = new SolidBrush(COL_BORDER);
                for (int px = 0; px < w; px += 6)
                    e.Graphics.FillRectangle(brush, px, 1, 4, 1);
            };
            return div;
        }
    }
}