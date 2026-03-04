using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLike;
using AdventureRogueLike.Spells;

namespace AdventureRogueLikeForm
{
    public class AdventureForm : Form
    {
        // ── Colours ────────────────────────────────────────────────
        static readonly Color COL_BG         = Color.FromArgb(10, 10, 18);
        static readonly Color COL_PANEL      = Color.FromArgb(18, 18, 30);
        static readonly Color COL_PANEL2     = Color.FromArgb(25, 25, 42);
        static readonly Color COL_BORDER     = Color.FromArgb(45, 45, 65);
        static readonly Color COL_GOLD       = Color.FromArgb(200, 169, 81);
        static readonly Color COL_GOLD_LIGHT = Color.FromArgb(240, 208, 120);
        static readonly Color COL_TEXT       = Color.FromArgb(212, 201, 168);
        static readonly Color COL_TEXT_DIM   = Color.FromArgb(110, 100, 85);
        static readonly Color COL_RED_LIGHT  = Color.FromArgb(231, 76, 60);
        static readonly Color COL_BLUE_PANEL = Color.FromArgb(12, 18, 30);
        static readonly Color COL_HP_GREEN   = Color.FromArgb(39, 174, 96);
        static readonly Color COL_HP_ORANGE  = Color.FromArgb(230, 126, 34);
        static readonly Color COL_HP_RED_BAR = Color.FromArgb(192, 57, 43);
        static readonly Color COL_MANA_BLUE  = Color.FromArgb(52, 152, 219);

        // ── DPI ────────────────────────────────────────────────────
        private float _dpiScale = 1f;
        private int Px(int v) => (int)(v * _dpiScale);

        // ── State ──────────────────────────────────────────────────
        private readonly GameState _state;
        private readonly Random _rng = new();

        // ── UI refs ────────────────────────────────────────────────
        private Label lblPlayerName, lblClassLevel, lblHP, lblMana, lblKillCount, lblEventLog;
        private Panel pnlHPFill, pnlHPBar, pnlManaFill, pnlManaBar;
        private Button btnAdventure, btnRest, btnBoss;
        private RichTextBox rtbLog;

        // ──────────────────────────────────────────────────────────
        public AdventureForm(GameState state)
        {
            DebugLogger.Log();
            _state = state;

            AutoScaleMode = AutoScaleMode.None;
            using var bmp = new System.Drawing.Bitmap(1, 1);
            using var g   = System.Drawing.Graphics.FromImage(bmp);
            _dpiScale = g.DpiX / 96f;

            BuildUI();
            RefreshUI();
            LogEvent("Your adventure begins. Choose your path.", COL_GOLD);
        }

        // ══════════════════════════════════════════════════════════
        //  UI CONSTRUCTION
        // ══════════════════════════════════════════════════════════
        private void BuildUI()
        {
            DebugLogger.Log();
            Text          = "Adventure Rogue-Like";
            Size          = new Size(Px(800), Px(680));
            MinimumSize   = new Size(Px(700), Px(580));
            BackColor     = COL_BG;
            ForeColor     = COL_TEXT;
            Font          = new Font("Segoe UI", 9f);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;

            // ── Title ─────────────────────────────────────────────
            Controls.Add(MakeLbl("⚔  ADVENTURE ROGUE-LIKE", 0, Px(12), Px(800), Px(28),
                new Font("Segoe UI", 15f, FontStyle.Bold), COL_GOLD, ContentAlignment.MiddleCenter));

            var sep = new Panel { BackColor = Color.FromArgb(45, 45, 65),
                Location = new Point(0, Px(46)), Size = new Size(Px(800), 1) };
            Controls.Add(sep);

            // ── Player card ───────────────────────────────────────
            int gap   = Px(24);
            int cardW = Px(340);
            int cardH = Px(160);
            int cardY = Px(56);

            var pnlPlayer = new Panel
            {
                Location  = new Point(gap, cardY),
                Size      = new Size(cardW, cardH),
                BackColor = COL_BLUE_PANEL,
            };
            pnlPlayer.Paint += (s, e) => {
                using var pen = new Pen(COL_BORDER, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, pnlPlayer.Width-1, pnlPlayer.Height-1);
            };
            Controls.Add(pnlPlayer);

            lblPlayerName = MakeLbl("Hero", Px(12), Px(10), cardW - Px(24), Px(24),
                new Font("Segoe UI", 12f, FontStyle.Bold), COL_GOLD_LIGHT, ContentAlignment.MiddleLeft);
            pnlPlayer.Controls.Add(lblPlayerName);

            lblClassLevel = MakeLbl("Monk · Level 1", Px(12), Px(34), cardW - Px(24), Px(16),
                new Font("Segoe UI", 8f, FontStyle.Italic), COL_TEXT_DIM, ContentAlignment.MiddleLeft);
            pnlPlayer.Controls.Add(lblClassLevel);

            // HP bar
            BuildBarRow(pnlPlayer, "HP",   Px(12), Px(58), cardW - Px(24),
                out pnlHPBar,   out pnlHPFill,   out lblHP,   COL_HP_GREEN);
            BuildBarRow(pnlPlayer, "MANA", Px(12), Px(84), cardW - Px(24),
                out pnlManaBar, out pnlManaFill, out lblMana, COL_MANA_BLUE);

            // Kill counter
            lblKillCount = MakeLbl("Enemies defeated: 0/3  (Rest not yet available)",
                Px(12), Px(112), cardW - Px(24), Px(36),
                new Font("Segoe UI", 8f), COL_TEXT_DIM, ContentAlignment.MiddleLeft);
            pnlPlayer.Controls.Add(lblKillCount);

            // ── Action panel ──────────────────────────────────────
            int actionX = gap + cardW + gap;
            int actionW = Px(800) - actionX - gap;

            Controls.Add(MakeLbl("CHOOSE AN ACTION", actionX, cardY + Px(4), actionW, Px(20),
                new Font("Segoe UI", 8f, FontStyle.Bold), COL_TEXT_DIM, ContentAlignment.MiddleLeft));

            btnAdventure = MakeBtn("⚔  Adventure",
                "Explore the area. Fight enemies, find loot, or encounter strangers.",
                actionX, cardY + Px(28), actionW, Px(52), COL_GOLD);
            btnAdventure.Click += (s, e) => DoAdventure();
            Controls.Add(btnAdventure);

            btnRest = MakeBtn("🏕  Rest",
                "Requires 3 kills. Heal 10% HP, gain XP, reset kill counter.",
                actionX, cardY + Px(88), actionW, Px(52), COL_TEXT_DIM);
            btnRest.Click += (s, e) => DoRest();
            Controls.Add(btnRest);

            btnBoss = MakeBtn("💀  Boss Battle",
                "Challenge the biome boss. Significant risk — significant reward.",
                actionX, cardY + Px(148), actionW, Px(52), Color.FromArgb(180, 80, 80));
            btnBoss.Click += (s, e) => DoBoss();
            Controls.Add(btnBoss);

            // ── Event log ─────────────────────────────────────────
            int logY = cardY + cardH + Px(16);

            Controls.Add(MakeLbl("📜  ADVENTURE LOG", gap, logY, Px(200), Px(18),
                new Font("Segoe UI", 8f, FontStyle.Bold), COL_GOLD, ContentAlignment.MiddleLeft));

            rtbLog = new RichTextBox
            {
                Location    = new Point(gap, logY + Px(22)),
                Size        = new Size(Px(800) - gap * 2, Px(680) - logY - Px(60)),
                BackColor   = Color.FromArgb(8, 8, 14),
                ForeColor   = COL_TEXT,
                Font        = new Font("Consolas", 9f),
                ReadOnly    = true,
                BorderStyle = BorderStyle.None,
                ScrollBars  = RichTextBoxScrollBars.Vertical,
                Anchor      = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
            };
            Controls.Add(rtbLog);

            Resize += (s, e) => {
                int w = ClientSize.Width;
                sep.Width        = w;
                pnlPlayer.Width  = Math.Min(cardW, (w - gap * 3) / 2);
                int ax = pnlPlayer.Right + gap;
                int aw = w - ax - gap;
                btnAdventure.Left  = ax; btnAdventure.Width  = aw;
                btnRest.Left       = ax; btnRest.Width       = aw;
                btnBoss.Left       = ax; btnBoss.Width       = aw;
                rtbLog.Width = w - gap * 2;
            };
        }

        // ══════════════════════════════════════════════════════════
        //  ACTIONS
        // ══════════════════════════════════════════════════════════
        private void DoAdventure()
        {
            DebugLogger.Log();
            // Weighted random outcome: 85% combat, 15% non-combat (stub for now)
            int roll = _rng.Next(100);
            if (roll < 85)
            {
                LogEvent("You venture out and encounter an enemy!", COL_TEXT);
                StartCombat();
            }
            else
            {
                // Non-combat stub — will expand later
                int xp = _rng.Next(10, 30);
                _state.Player.Experience += xp;
                CheckLevelUp();
                LogEvent($"You explore the area and find nothing but gain {xp} XP from the experience.", COL_TEXT_DIM);
                RefreshUI();
            }
        }

        private void StartCombat()
        {
            DebugLogger.Log();
            SetActionsEnabled(false);

            var combatForm = new Form1(_state.Player);
            combatForm.ShowDialog(this);

            // Read result after dialog closes
            var outcome = combatForm.Outcome;

            if (outcome != null && outcome.Victory)
            {
                _state.KillCount++;
                _state.TotalKills++;
                LogEvent($"Victory! Enemies defeated this rest cycle: {_state.KillCount}/3", COL_HP_GREEN);

                // XP reward
                int xp = 1;
                _state.Player.Experience += xp;
                LogEvent($"You gain {xp} XP.  (Total: {_state.Player.Experience})", COL_TEXT_DIM);
                CheckLevelUp();
            }
            else if (outcome != null && !outcome.Victory)
            {
                LogEvent("You have been defeated. Your run ends here.", COL_RED_LIGHT);
                SetActionsEnabled(false);
                MessageBox.Show("Your adventure is over.\n\nThe run has ended.",
                    "Defeated", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Application.Exit();
                return;
            }
            else // Fled
            {
                LogEvent("You fled from battle and return to camp.", COL_TEXT_DIM);
            }

            RefreshUI();
            SetActionsEnabled(true);
        }

        private void DoRest()
        {
            DebugLogger.Log();
            if (!_state.CanRest)
            {
                LogEvent("You need to defeat at least 3 enemies before you can rest.", COL_TEXT_DIM);
                return;
            }

            int healAmount = (int)(_state.Player.MaxHp * 0.10f);
            _state.Player.Hp = Math.Min(_state.Player.MaxHp, _state.Player.Hp + healAmount);
            _state.KillCount = 0;

            LogEvent("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", Color.FromArgb(45, 45, 65));
            LogEvent($"🏕  You rest at camp.", COL_GOLD);
            LogEvent($"   Healed {healAmount} HP.  ({_state.Player.Hp}/{_state.Player.MaxHp})", COL_HP_GREEN);
            LogEvent("   Kill counter reset. Continue your adventure.", COL_TEXT_DIM);
            LogEvent("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", Color.FromArgb(45, 45, 65));

            RefreshUI();
        }

        private void DoBoss()
        {
            DebugLogger.Log();
            // Stub — boss system comes later
            LogEvent("Boss battles are not yet available. Keep adventuring!", COL_TEXT_DIM);
        }

        // ══════════════════════════════════════════════════════════
        //  LEVELING
        // ══════════════════════════════════════════════════════════
        private void CheckLevelUp()
        {
            DebugLogger.Log();
            int xpNeeded = (int)(1.1 * _state.Player.Level * _state.Player.Level + 1.5 * _state.Player.Level);
            if (_state.Player.Experience >= xpNeeded)
            {
                _state.Player.Experience -= xpNeeded;
                _state.Player.Level++;
                _state.Player.MaxHp += 20;
                _state.Player.Hp     = _state.Player.MaxHp; // full heal on level up
                _state.Player.MaxMana += 10; // we meed to make mana increased by Class not a static amount
                LogEvent($"★  LEVEL UP!  You are now Level {_state.Player.Level}!", COL_GOLD);
                LogEvent($"   Max HP increased to {_state.Player.MaxHp}. Fully healed!", COL_HP_GREEN);
            }
        }

        // ══════════════════════════════════════════════════════════
        //  UI REFRESH
        // ══════════════════════════════════════════════════════════
        private void RefreshUI()
        {
            DebugLogger.Log();
            var p = _state.Player;
            lblPlayerName.Text  = p.Name;
            lblClassLevel.Text = $"{p.ClassType}  ·  Level {p.Level}  ·  XP: {p.Experience}/{(int)(1.1 * p.Level * p.Level + 1.5 * p.Level)}";

            lblHP.Text   = $"{p.Hp} / {p.MaxHp}";
            lblMana.Text = $"{p.Mana} / {p.MaxMana}";
            UpdateBar(pnlHPFill,   pnlHPBar,   p.Hp,   p.MaxHp);
            UpdateBar(pnlManaFill, pnlManaBar, p.Mana, p.MaxMana);

            // HP bar colour
            float pct = p.MaxHp > 0 ? (float)p.Hp / p.MaxHp : 0;
            pnlHPFill.BackColor = pct > 0.5f ? COL_HP_GREEN : pct > 0.25f ? COL_HP_ORANGE : COL_HP_RED_BAR;

            // Kill counter
            if (_state.CanRest)
            {
                lblKillCount.Text      = $"Enemies defeated: {_state.KillCount}/3  ✓ Rest available!";
                lblKillCount.ForeColor = COL_HP_GREEN;
            }
            else
            {
                lblKillCount.Text      = $"Enemies defeated: {_state.KillCount}/3  (Need {3 - _state.KillCount} more to rest)";
                lblKillCount.ForeColor = COL_TEXT_DIM;
            }

            // Rest button state
            btnRest.ForeColor = _state.CanRest ? COL_GOLD : COL_TEXT_DIM;
            btnRest.FlatAppearance.BorderColor = _state.CanRest
                ? COL_GOLD : Color.FromArgb(45, 45, 65);
        }

        private void UpdateBar(Panel fill, Panel track, int current, int max)
        {
            DebugLogger.Log();
            if (max <= 0) return;
            fill.Width = Math.Max(0, (int)(track.Width * Math.Clamp((float)current / max, 0f, 1f)));
        }

        private void SetActionsEnabled(bool enabled)
        {
            DebugLogger.Log();
            btnAdventure.Enabled = enabled;
            btnRest.Enabled      = enabled;
            btnBoss.Enabled      = enabled;
        }

        private void LogEvent(string text, Color color)
        {
            DebugLogger.Log();
            rtbLog.SelectionStart  = rtbLog.TextLength;
            rtbLog.SelectionLength = 0;
            rtbLog.SelectionColor  = color;
            rtbLog.AppendText(text + "\n");
            rtbLog.SelectionColor  = rtbLog.ForeColor;
            rtbLog.ScrollToCaret();
        }

        // ══════════════════════════════════════════════════════════
        //  UI FACTORY HELPERS
        // ══════════════════════════════════════════════════════════
        private void BuildBarRow(Panel parent, string labelText, int x, int y, int w,
            out Panel track, out Panel fill, out Label valueLabel, Color fillColor)
        {
            DebugLogger.Log();
            int lblW = Px(50);
            int valW = Px(80);
            int barX = x + lblW + Px(4);
            int barW = w - lblW - Px(4) - valW - Px(4);

            parent.Controls.Add(new Label {
                Text = labelText, Location = new Point(x, y), Size = new Size(lblW, Px(14)),
                Font = new Font("Segoe UI", 7f, FontStyle.Bold),
                ForeColor = COL_TEXT_DIM, BackColor = Color.Transparent,
            });

            track = new Panel { Location = new Point(barX, y + 1), Size = new Size(barW, Px(12)),
                                BackColor = Color.FromArgb(20, 20, 30) };
            parent.Controls.Add(track);

            fill = new Panel { Location = new Point(0, 0), Size = new Size(barW, Px(12)),
                               BackColor = fillColor };
            track.Controls.Add(fill);

            valueLabel = new Label {
                Location = new Point(barX + barW + Px(4), y), Size = new Size(valW, Px(14)),
                Font = new Font("Segoe UI", 7.5f), ForeColor = COL_TEXT,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
            };
            parent.Controls.Add(valueLabel);
        }

        private Label MakeLbl(string text, int x, int y, int w, int h,
            Font font, Color color, ContentAlignment align)
        {
            DebugLogger.Log();
            return new Label { Text = text, Location = new Point(x, y), Size = new Size(w, h),
                        Font = font, ForeColor = color, BackColor = Color.Transparent, TextAlign = align };
        }

        private Button MakeBtn(string title, string subtitle, int x, int y, int w, int h, Color accentColor)
        {
            DebugLogger.Log();
            var btn = new Button
            {
                Location  = new Point(x, y),
                Size      = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = COL_PANEL,
                ForeColor = accentColor,
                Font      = new Font("Segoe UI", 10f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding   = new Padding(Px(12), 0, 0, 0),
                Text      = title,
                Cursor    = Cursors.Hand,
            };
            btn.FlatAppearance.BorderColor        = Color.FromArgb(45, 45, 65);
            btn.FlatAppearance.BorderSize         = 1;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(25, 25, 42);
            btn.Paint += (s, e) =>
            {
                // Gold left accent bar
                e.Graphics.FillRectangle(new SolidBrush(accentColor), 0, 0, Px(3), btn.Height);
                // Subtitle text
                var subFont  = new Font("Segoe UI", 7.5f);
                var subColor = new SolidBrush(COL_TEXT_DIM);
                var subRect  = new RectangleF(Px(16), btn.Height / 2 + Px(2), btn.Width - Px(20), Px(16));
                e.Graphics.DrawString(subtitle, subFont, subColor, subRect);
                subFont.Dispose(); subColor.Dispose();
            };
            return btn;
        }
    }
}
