using System.Drawing;
using System.Windows.Forms;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Shared visual constants and UI factory helpers used by MainForm and all screen panels.
    /// </summary>
    public static class UITheme
    {
        // ── Colour Palette ─────────────────────────────────────────────────
        public static readonly Color COL_BG          = Color.FromArgb(10, 10, 18);
        public static readonly Color COL_PANEL       = Color.FromArgb(18, 18, 30);
        public static readonly Color COL_PANEL2      = Color.FromArgb(25, 25, 42);
        public static readonly Color COL_BORDER      = Color.FromArgb(45, 45, 65);
        public static readonly Color COL_GOLD        = Color.FromArgb(200, 169, 81);
        public static readonly Color COL_GOLD_LIGHT  = Color.FromArgb(240, 208, 120);
        public static readonly Color COL_TEXT        = Color.FromArgb(212, 201, 168);
        public static readonly Color COL_TEXT_DIM    = Color.FromArgb(110, 100, 85);
        public static readonly Color COL_RED         = Color.FromArgb(180, 40, 40);
        public static readonly Color COL_RED_LIGHT   = Color.FromArgb(231, 76, 60);
        public static readonly Color COL_RED_PANEL   = Color.FromArgb(30, 12, 12);
        public static readonly Color COL_BLUE_PANEL  = Color.FromArgb(12, 18, 30);
        public static readonly Color COL_HP_GREEN    = Color.FromArgb(39, 174, 96);
        public static readonly Color COL_HP_ORANGE   = Color.FromArgb(230, 126, 34);
        public static readonly Color COL_HP_RED_BAR  = Color.FromArgb(192, 57, 43);
        public static readonly Color COL_MANA_BLUE   = Color.FromArgb(52, 152, 219);
        public static readonly Color COL_ENERGY_YEL  = Color.FromArgb(243, 156, 18);
        public static readonly Color COL_RAGE_RED    = Color.FromArgb(192, 57, 43);

        // ── Rarity Colours (matches loot colour convention) ────────────────
        public static readonly Color COL_RARITY_COMMON    = Color.White;
        public static readonly Color COL_RARITY_UNCOMMON  = Color.FromArgb(30, 255, 0);
        public static readonly Color COL_RARITY_RARE      = Color.FromArgb(0, 112, 221);
        public static readonly Color COL_RARITY_EPIC      = Color.FromArgb(163, 53, 238);
        public static readonly Color COL_RARITY_LEGENDARY = Color.FromArgb(255, 128, 0);

        public static Color RarityColor(string rarity)
        {
            DebugLogger.Log();
            return rarity?.ToLower() switch
            {
                "uncommon"  => COL_RARITY_UNCOMMON,
                "rare"      => COL_RARITY_RARE,
                "epic"      => COL_RARITY_EPIC,
                "legendary" => COL_RARITY_LEGENDARY,
                _           => COL_RARITY_COMMON,
            };
        }

        // ── UI Factory Helpers ─────────────────────────────────────────────
        public static Label MakeLabel(string text, int x, int y, int w, int h,
            Font font, Color color, ContentAlignment align)
        {
            DebugLogger.Log();
            return new Label
            {
                Text      = text,
                Location  = new Point(x, y),
                Size      = new Size(w, h),
                Font      = font,
                ForeColor = color,
                BackColor = Color.Transparent,
                TextAlign = align,
            };
        }

        public static Button MakeActionButton(string text, int x, int y, int w, int h,
            Color borderColor, Color backColor)
        {
            DebugLogger.Log();
            var btn = new Button
            {
                Text      = text,
                Location  = new Point(x, y),
                Size      = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = borderColor,
                Font      = new Font("Segoe UI", 12f, FontStyle.Bold),
                Cursor    = Cursors.Hand,
            };
            btn.FlatAppearance.BorderColor            = borderColor;
            btn.FlatAppearance.BorderSize             = 1;
            btn.FlatAppearance.MouseOverBackColor     = Color.FromArgb(35, 35, 50);

            // Wire general audio feedback on all action buttons
            btn.MouseEnter += (s, e) =>
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.ButtonHover);
            };
            btn.Click += (s, e) =>
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.MenuButtonClick);
            };

            return btn;
        }

        public static void DrawBorder(Panel p)
        {
            DebugLogger.Log();
            p.Paint += (s, e) =>
            {
                using var pen = new Pen(COL_BORDER, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
            };
        }

        public static Panel MakeCombatantPanel(int x, int y, int w, int h, bool isEnemy)
        {
            DebugLogger.Log();
            var p = new Panel
            {
                Location  = new Point(x, y),
                Size      = new Size(w, h),
                BackColor = isEnemy ? COL_RED_PANEL : COL_BLUE_PANEL,
                Padding   = new Padding(8),
            };
            p.Paint += (s, e) =>
            {
                var pen = new Pen(isEnemy ? COL_RED : COL_BORDER, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
                pen.Dispose();
            };
            return p;
        }

        public static void MakeBarRow(Panel parent, string labelText, int x, int y, int w,
            out Panel track, out Panel fill, out Label valueLabel, Color fillColor)
        {
            DebugLogger.Log();
            var lbl = new Label
            {
                Text      = labelText,
                Location  = new Point(x, y),
                Size      = new Size(55, 14),
                Font      = new Font("Segoe UI", 7f, FontStyle.Bold),
                ForeColor = COL_TEXT_DIM,
                BackColor = Color.Transparent,
            };
            parent.Controls.Add(lbl);

            int barX = x + 58;
            int barW = w - 58 - 70;

            track = new Panel
            {
                Location  = new Point(barX, y + 1),
                Size      = new Size(barW, 12),
                BackColor = Color.FromArgb(20, 20, 30),
            };
            parent.Controls.Add(track);

            fill = new Panel
            {
                Location  = new Point(0, 0),
                Size      = new Size(barW, 12),
                BackColor = fillColor,
            };
            track.Controls.Add(fill);

            valueLabel = new Label
            {
                Location  = new Point(barX + barW + 6, y),
                Size      = new Size(62, 14),
                Font      = new Font("Segoe UI", 7f),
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
                Location  = new Point(x, y),
                Size      = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = COL_PANEL2,
                ForeColor = COL_TEXT,
                Font      = new Font("Segoe UI", 8f),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding   = new Padding(6, 0, 0, 0),
                Tag       = index,
                Text      = $"— Slot {index + 1} —",
                Cursor    = Cursors.Hand,
            };
            btn.FlatAppearance.BorderColor           = COL_BORDER;
            btn.FlatAppearance.BorderSize            = 1;
            btn.FlatAppearance.MouseOverBackColor    = Color.FromArgb(35, 35, 55);
            btn.FlatAppearance.MouseDownBackColor    = Color.FromArgb(45, 40, 20);
            if (clickHandler != null) btn.Click += clickHandler;

            btn.Paint += (s, e) =>
            {
                using var brush = new SolidBrush(COL_GOLD);
                e.Graphics.FillRectangle(brush, 0, 0, 3, btn.Height);
            };
            return btn;
        }
    }
}
