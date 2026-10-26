using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The main game hub screen. Shows player status and large action buttons
    /// for Adventure, Rest, Boss, Stats, Inventory, Save, etc.
    /// </summary>
    internal class MainMenuScreen
    {
        public event Action? OnAdventure;
        public event Action? OnRest;
        public event Action? OnBoss;
        public event Action? OnStats;
        public event Action? OnInventory;
        public event Action? OnSave;
        public event Action? OnReturnToStartup;
        public event Action? OnOpenSettings;
        public event Action? OnToggleDevMode;

        private HeroBar _heroBar = null!;
        private Button _btnRest = null!;
        private Button _btnDevMode = null!;
        private Panel _panel = null!;

        public Panel Build(int screenWidth, int screenHeight)
        {
            DebugLogger.Log();
            _panel = ScreenHelpers.MakeScreenPanel();
            var pnl = _panel;

            var bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 80, BackColor = Color.Transparent };
            pnl.Controls.Add(bottomPanel);

            ScreenHelpers.AddTitle(pnl, "⚔  ADVENTURE ROGUE-LIKE", 20);

            // Hero, bars, gold and run progress in one place (Phase 7C-5).
            _heroBar = new HeroBar(compact: false) { Location = new Point(40, 135), Width = screenWidth - 80 };
            pnl.Controls.Add(_heroBar);

            _btnDevMode = UITheme.MakeActionButton("Dev Mode: OFF", screenWidth - 420, 80, 180, 40,
                UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            _btnDevMode.Click += (s, e) => OnToggleDevMode?.Invoke();
            pnl.Controls.Add(_btnDevMode);

            var btnSettings = UITheme.MakeActionButton("⚙  Settings", screenWidth - 220, 80, 180, 40,
                UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            btnSettings.Click += (s, e) => OnOpenSettings?.Invoke();
            pnl.Controls.Add(btnSettings);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(screenWidth, 4) };
            pnl.Controls.Add(sep);

            // ── Big action buttons (row 1) ─────────────────────────────────
            int btnY = 250, gap = 25;
            int btnW = ((screenWidth - (gap * 4)) / 3);
            int btnH = 250;
            int startX = gap;

            var btnAdventure = ScreenHelpers.MakeBigButton("⚔  Adventure",
                "Venture forth — combat, loot, or surprises await.", startX, btnY, btnW, btnH,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnAdventure.Click += (s, e) => OnAdventure?.Invoke();
            pnl.Controls.Add(btnAdventure);

            _btnRest = ScreenHelpers.MakeBigButton("🏕  Rest",
                "Manage spells, inventory & gear.\nRequires 3 kills.", startX + btnW + gap, btnY, btnW, btnH,
                UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            _btnRest.Click += (s, e) => OnRest?.Invoke();
            pnl.Controls.Add(_btnRest);

            var btnBoss = ScreenHelpers.MakeBigButton("💀  Boss Battle",
                "Challenge the world boss.\nLevel requirement shown.", startX + 2 * (btnW + gap), btnY, btnW, btnH,
                UITheme.COL_RED_LIGHT, UITheme.COL_PANEL2);
            btnBoss.Click += (s, e) => OnBoss?.Invoke();
            pnl.Controls.Add(btnBoss);

            // ── Secondary buttons (row 2) ──────────────────────────────────
            int btn2Y = btnY + btnH + gap;
            int btn2H = 120;
            int startX2 = (screenWidth - 2 * btnW - gap) / 2;

            var btnStats = ScreenHelpers.MakeBigButton("📊  Stats",
                "View your character stats.", startX2, btn2Y, btnW, btn2H,
                UITheme.COL_MANA_BLUE, UITheme.COL_PANEL2);
            btnStats.Click += (s, e) => OnStats?.Invoke();
            pnl.Controls.Add(btnStats);

            var btnInventory = ScreenHelpers.MakeBigButton("🎒  Inventory",
                "Manage gear and equipment.", startX2 + btnW + gap, btn2Y, btnW, btn2H,
                UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            btnInventory.Click += (s, e) => OnInventory?.Invoke();
            pnl.Controls.Add(btnInventory);

            // ── Footer buttons ─────────────────────────────────────────────
            int bottomBtnW = 420;
            int bottomBtnX = ((screenWidth - (bottomBtnW * 2)) - 10) / 2;

            var btnSave = UITheme.MakeActionButton("💾 Save Run", bottomBtnX, 0, bottomBtnW, 80,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnSave.Click += (s, e) => OnSave?.Invoke();
            bottomPanel.Controls.Add(btnSave);

            var btnReturn = UITheme.MakeActionButton("↩ Return to Main Menu",
                bottomBtnX + 10 + bottomBtnW, 0, bottomBtnW, 80,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnReturn.Click += (s, e) => OnReturnToStartup?.Invoke();
            bottomPanel.Controls.Add(btnReturn);

            // ── Event message label ────────────────────────────────────────
            int eventY = btn2Y + btn2H + gap;
            int eventW = screenWidth - 200;
            int eventX = (screenWidth - eventW) / 2;
            var lblEvent = UITheme.MakeLabel("", eventX, eventY, eventW, 120,
                new Font("Segoe UI", 16f, FontStyle.Italic), UITheme.COL_TEXT, ContentAlignment.MiddleCenter);
            lblEvent.Name = "lblEvent";
            pnl.Controls.Add(lblEvent);

            return pnl;
        }

        public void Refresh(GameRun run, bool debugModeEnabled)
        {
            DebugLogger.Log();
            if (run == null) return;

            _heroBar.SetRun(run);

            _btnRest.Enabled = run.CanRest;
            _btnRest.ForeColor = run.CanRest ? UITheme.COL_HP_GREEN : UITheme.COL_TEXT_DIM;

            if (_btnDevMode != null)
            {
                _btnDevMode.Text = debugModeEnabled ? "Dev Mode: ON" : "Dev Mode: OFF";
                _btnDevMode.ForeColor = debugModeEnabled ? UITheme.COL_HP_GREEN : UITheme.COL_TEXT_DIM;
            }
        }

        public void ShowEventMessage(string msg)
        {
            DebugLogger.Log();
            var lbl = _panel?.Controls.Find("lblEvent", false).FirstOrDefault() as Label;
            if (lbl != null) lbl.Text = msg;
        }
    }
}
