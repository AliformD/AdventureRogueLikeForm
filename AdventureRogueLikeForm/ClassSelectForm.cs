using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AdventureRogueLikeForm
{
    public class ClassSelectForm : Form
    {
        // ── Colours (match combat form) ────────────────────────────
        static readonly Color COL_BG         = Color.FromArgb(10, 10, 18);
        static readonly Color COL_PANEL      = Color.FromArgb(18, 18, 30);
        static readonly Color COL_PANEL2     = Color.FromArgb(25, 25, 42);
        static readonly Color COL_BORDER     = Color.FromArgb(45, 45, 65);
        static readonly Color COL_GOLD       = Color.FromArgb(200, 169, 81);
        static readonly Color COL_GOLD_LIGHT = Color.FromArgb(240, 208, 120);
        static readonly Color COL_TEXT       = Color.FromArgb(212, 201, 168);
        static readonly Color COL_TEXT_DIM   = Color.FromArgb(110, 100, 85);
        static readonly Color COL_BLUE_PANEL = Color.FromArgb(12, 18, 30);
        static readonly Color COL_BORDER_SEL = Color.FromArgb(200, 169, 81); // gold when selected

        // ── DPI ────────────────────────────────────────────────────
        private float _dpiScale = 1f;
        private int Px(int v) => (int)(v * _dpiScale);

        // ── State ──────────────────────────────────────────────────
        private List<string> _offered = new();
        private string _selectedClass = "";
        private Panel[] _cards = new Panel[2];
        private int _selectedIndex = -1;
        private Button _btnConfirm;

        // ── Class descriptions ─────────────────────────────────────
        private static readonly Dictionary<string, (string subtitle, string desc)> ClassInfo = new()
        {
            ["Monk"]    = ("Agile Martial Artist", "Masters of hand-to-hand combat. Uses Tiger Palm to weave cooldowns and control the battlefield with stuns and sweeps."),
            ["Warrior"] = ("Armored Juggernaut",   "Heavy frontline fighter. Builds Rage through taking damage and spending it on devastating strikes and shouts."),
            ["Mage"]    = ("Arcane Spellcaster",   "Channels raw magical energy into powerful spells. High burst damage but fragile — positioning and timing everything."),
            ["Priest"]  = ("Holy Healer",          "Sustains through prolonged fights with powerful heals and shields. Can smite enemies while keeping themselves alive."),
        };

        // ── Output ─────────────────────────────────────────────────
        public string SelectedClass => _selectedClass;

        // ──────────────────────────────────────────────────────────
        public ClassSelectForm()
        {
            DebugLogger.Log();
            AutoScaleMode = AutoScaleMode.None;
            using var bmp = new System.Drawing.Bitmap(1, 1);
            using var g   = System.Drawing.Graphics.FromImage(bmp);
            _dpiScale = g.DpiX / 96f;

            BuildUI();
        }

        private void BuildUI()
        {
            DebugLogger.Log();
            Text          = "Adventure Rogue-Like — Choose Your Class";
            Size          = new Size(Px(700), Px(500));
            MinimumSize   = new Size(Px(600), Px(440));
            BackColor     = COL_BG;
            ForeColor     = COL_TEXT;
            Font          = new Font("Segoe UI", 9f);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox   = false;

            // Title
            Controls.Add(MakeLbl("⚔  ADVENTURE ROGUE-LIKE", 0, Px(20), Width, Px(30),
                new Font("Segoe UI", 16f, FontStyle.Bold), COL_GOLD, ContentAlignment.MiddleCenter));

            Controls.Add(MakeLbl("A new run begins. Choose your class.", 0, Px(56), Width, Px(20),
                new Font("Segoe UI", 10f, FontStyle.Italic), COL_TEXT_DIM, ContentAlignment.MiddleCenter));

            var sep = new Panel { BackColor = COL_BORDER,
                Location = new Point(0, Px(84)), Size = new Size(Width, 1) };
            Controls.Add(sep);

            // Pick 2 random classes from unlocked pool
            var rng = new Random();
            _offered = GameState.UnlockedClasses
                .OrderBy(_ => rng.Next())
                .Take(2)
                .ToList();

            // Class cards
            int cardW = Px(270);
            int cardH = Px(250);
            int totalW = cardW * 2 + Px(30);
            int startX = (Px(700) - totalW) / 2;
            int cardY  = Px(100);

            for (int i = 0; i < 2; i++)
            {
                string cls = _offered[i];
                var card = BuildClassCard(startX + i * (cardW + Px(30)), cardY, cardW, cardH, cls, i);
                Controls.Add(card);
                _cards[i] = card;
            }

            // Confirm button
            _btnConfirm = new Button
            {
                Text      = "Begin Adventure",
                Location  = new Point((Px(700) - Px(200)) / 2, Px(375)),
                Size      = new Size(Px(200), Px(42)),
                FlatStyle = FlatStyle.Flat,
                BackColor = COL_PANEL2,
                ForeColor = COL_TEXT_DIM,
                Font      = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor    = Cursors.Hand,
                Enabled   = false,
            };
            _btnConfirm.FlatAppearance.BorderColor = COL_BORDER;
            _btnConfirm.FlatAppearance.BorderSize  = 1;
            _btnConfirm.Click += (s, e) => ConfirmSelection();
            Controls.Add(_btnConfirm);
        }

        private Panel BuildClassCard(int x, int y, int w, int h, string className, int index)
        {
            DebugLogger.Log();
            var (subtitle, desc) = ClassInfo.ContainsKey(className)
                ? ClassInfo[className]
                : ("Unknown", "No description available.");

            var card = new Panel
            {
                Location  = new Point(x, y),
                Size      = new Size(w, h),
                BackColor = COL_BLUE_PANEL,
                Cursor    = Cursors.Hand,
            };

            card.Paint += (s, e) =>
            {
                var penColor = _selectedIndex == index ? COL_BORDER_SEL : COL_BORDER;
                using var pen = new Pen(penColor, _selectedIndex == index ? 2 : 1);
                e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            };

            // Class name
            var lblName = new Label
            {
                Text      = className,
                Location  = new Point(Px(15), Px(15)),
                Size      = new Size(w - Px(30), Px(28)),
                Font      = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = COL_GOLD_LIGHT,
                BackColor = Color.Transparent,
            };
            card.Controls.Add(lblName);

            // Subtitle
            var lblSub = new Label
            {
                Text      = subtitle,
                Location  = new Point(Px(15), Px(44)),
                Size      = new Size(w - Px(30), Px(18)),
                Font      = new Font("Segoe UI", 8f, FontStyle.Italic),
                ForeColor = COL_TEXT_DIM,
                BackColor = Color.Transparent,
            };
            card.Controls.Add(lblSub);

            // Divider
            var div = new Panel
            {
                BackColor = COL_BORDER,
                Location  = new Point(Px(15), Px(68)),
                Size      = new Size(w - Px(30), 1),
            };
            card.Controls.Add(div);

            // Description
            var lblDesc = new Label
            {
                Text      = desc,
                Location  = new Point(Px(15), Px(78)),
                Size      = new Size(w - Px(30), Px(140)),
                Font      = new Font("Segoe UI", 8.5f),
                ForeColor = COL_TEXT,
                BackColor = Color.Transparent,
                AutoSize  = false,
            };
            lblDesc.AutoSize = false;
            card.Controls.Add(lblDesc);

            // Click handler — attach to card and all children
            Action selectThis = () => SelectCard(index);
            card.Click    += (s, e) => selectThis();
            lblName.Click += (s, e) => selectThis();
            lblSub.Click  += (s, e) => selectThis();
            lblDesc.Click += (s, e) => selectThis();

            return card;
        }

        private void SelectCard(int index)
        {
            DebugLogger.Log();
            _selectedIndex = index;
            _selectedClass = _offered[index];

            // Refresh card borders
            foreach (var c in _cards) c.Invalidate();

            // Enable confirm button with gold styling
            _btnConfirm.Enabled   = true;
            _btnConfirm.ForeColor = COL_GOLD;
            _btnConfirm.FlatAppearance.BorderColor = COL_GOLD;
        }

        private void ConfirmSelection()
        {
            DebugLogger.Log();
            if (string.IsNullOrEmpty(_selectedClass)) return;
            DialogResult = DialogResult.OK;
            Close();
        }

        private Label MakeLbl(string text, int x, int y, int w, int h,
            Font font, Color color, ContentAlignment align)
        {
            DebugLogger.Log();
            return new Label { Text = text, Location = new Point(x, y), Size = new Size(w, h),
                        Font = font, ForeColor = color, BackColor = Color.Transparent, TextAlign = align };
        }
    }
}
