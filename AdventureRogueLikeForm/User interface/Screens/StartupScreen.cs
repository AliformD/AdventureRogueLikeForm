using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The startup / title screen. Shown on launch and when returning from in-game.
    /// </summary>
    internal class StartupScreen
    {
        public event Action? OnContinueRun;
        public event Action? OnNewGame;
        public event Action? OnLoadGame;
        public event Action? OnOpenSettings;

        private Button _btnContinue = null!;
        private int _screenWidth;

        public Panel Build(int screenWidth)
        {
            DebugLogger.Log();
            _screenWidth = screenWidth;
            var pnl = ScreenHelpers.MakeScreenPanel();

            ScreenHelpers.AddTitle(pnl, "⚔  ADVENTURE ROGUE-LIKE", 20);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(screenWidth, 4) };
            pnl.Controls.Add(sep);

            var lblSub = UITheme.MakeLabel(
                "Start a new run, load a save, or continue your current in-memory run.",
                160, 160, screenWidth - 320, 45, new Font("Segoe UI", 14f, FontStyle.Italic),
                UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(lblSub);

            int bigBtnY = 280, bigBtnW = 700, bigBtnH = 220, bigBtnGap = 40;
            int totalBigW = bigBtnW * 2 + bigBtnGap;
            int bigBtnStartX = (screenWidth - totalBigW) / 2;

            _btnContinue = ScreenHelpers.MakeBigButton("▶  Continue Run",
                "Return to your active run.", bigBtnStartX, bigBtnY, bigBtnW, bigBtnH,
                UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            _btnContinue.Click += (s, e) => OnContinueRun?.Invoke();
            pnl.Controls.Add(_btnContinue);

            var btnNewGame = ScreenHelpers.MakeBigButton("✨  New Game",
                "Start a brand-new run — choose your save slot.",
                bigBtnStartX + bigBtnW + bigBtnGap, bigBtnY, bigBtnW, bigBtnH,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnNewGame.Click += (s, e) => OnNewGame?.Invoke();
            pnl.Controls.Add(btnNewGame);

            var btnSettings = UITheme.MakeActionButton("⚙  Settings", screenWidth - 220, 80, 180, 40,
                UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            btnSettings.Click += (s, e) => OnOpenSettings?.Invoke();
            pnl.Controls.Add(btnSettings);

            var bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 80, BackColor = Color.Transparent };
            pnl.Controls.Add(bottomPanel);

            int loadBtnW = 400;
            int loadBtnX = (screenWidth - loadBtnW) / 2;
            var btnLoad = UITheme.MakeActionButton("📂  Load Run — Choose a Save Slot", loadBtnX, 0, loadBtnW, 80,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnLoad.Click += (s, e) => OnLoadGame?.Invoke();
            bottomPanel.Controls.Add(btnLoad);

            var btnExit = UITheme.MakeActionButton("🚪  Exit Game", screenWidth - 230, 0, 200, 60,
                UITheme.COL_RED_LIGHT, UITheme.COL_PANEL2);
            btnExit.Click += (s, e) => Application.Exit();
            bottomPanel.Controls.Add(btnExit);

            return pnl;
        }

        /// <summary>Updates the Continue Run button based on whether an active run exists.</summary>
        public void Refresh(bool hasActiveRun)
        {
            DebugLogger.Log();
            if (_btnContinue == null) return;
            _btnContinue.Enabled = hasActiveRun;
            _btnContinue.ForeColor = hasActiveRun ? UITheme.COL_HP_GREEN : UITheme.COL_TEXT_DIM;
            _btnContinue.Text = hasActiveRun
                ? "▶  Continue Run\nReturn to your active run."
                : "▶  Continue Run\nNo active run loaded.";
        }
    }
}
