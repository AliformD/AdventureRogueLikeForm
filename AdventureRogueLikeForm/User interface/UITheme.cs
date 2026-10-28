using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Shared visual constants and UI factory helpers used by MainForm and all screen panels.
    /// </summary>
    public static class UITheme
    {
        // ── Colour Palette ─────────────────────────────────────────────────
        // Classic MMO look (Work Notes 3): dark carved wood, bronze trim, gold and parchment text.
        public static readonly Color COL_BG          = Color.FromArgb(24, 18, 13);
        public static readonly Color COL_PANEL       = Color.FromArgb(42, 32, 22);
        public static readonly Color COL_PANEL2      = Color.FromArgb(52, 40, 27);
        public static readonly Color COL_BORDER      = Color.FromArgb(138, 106, 50);
        public static readonly Color COL_GOLD        = Color.FromArgb(214, 170, 80);
        public static readonly Color COL_GOLD_LIGHT  = Color.FromArgb(255, 215, 122);
        public static readonly Color COL_TEXT        = Color.FromArgb(241, 227, 194);
        public static readonly Color COL_TEXT_DIM    = Color.FromArgb(155, 141, 112);
        public static readonly Color COL_RED         = Color.FromArgb(180, 40, 40);
        public static readonly Color COL_RED_LIGHT   = Color.FromArgb(231, 76, 60);
        public static readonly Color COL_RED_PANEL   = Color.FromArgb(44, 22, 14);
        public static readonly Color COL_BLUE_PANEL  = Color.FromArgb(36, 28, 20);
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
            // MmoButton draws the wood-and-gold look, glows on hover and plays the hover/click sounds.
            return new MmoButton
            {
                Text      = text,
                Location  = new Point(x, y),
                Size      = new Size(w, h),
                BackColor = backColor,
                ForeColor = borderColor,
                Font      = new Font("Segoe UI", 12f, FontStyle.Bold),
            };
        }

        public static void DrawBorder(Panel p)
        {
            DebugLogger.Log();
            MmoSkin.AddFrame(p, COL_BORDER, 2);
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
            MmoSkin.AddFrame(p, isEnemy ? Color.FromArgb(150, 70, 40) : COL_BORDER);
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
            };
            MmoSkin.StyleTrack(track);
            parent.Controls.Add(track);

            fill = new Panel
            {
                Location  = new Point(0, 0),
                Size      = new Size(barW, 12),
                BackColor = fillColor,
            };
            MmoSkin.AddGloss(fill);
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
            // A square action-bar slot with its key number in the corner.
            var btn = new MmoButton
            {
                Location   = new Point(x, y),
                Size       = new Size(w, h),
                BackColor  = COL_PANEL2,
                ForeColor  = COL_TEXT,
                Font       = new Font("Segoe UI", 8f),
                TextAlign  = ContentAlignment.MiddleLeft,
                Padding    = new Padding(18, 0, 0, 0),
                Tag        = index,
                Text       = $"— Slot {index + 1} —",
                KeyNumber  = index + 1,
            };
            if (clickHandler != null) btn.Click += clickHandler;
            return btn;
        }
    }
}
