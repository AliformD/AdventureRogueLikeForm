using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// Displays the end-of-run summary screen (victory or defeat).
    /// </summary>
    internal class RunEndScreen
    {
        /// <summary>Fired when the player wants to start a new run.</summary>
        public event Action? OnStartNewRun;

        private Label _lblRunEndSummary = null!;

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();

            _lblRunEndSummary = UITheme.MakeLabel("", 0, 80, 1100, 500,
                new Font("Segoe UI", 12f), UITheme.COL_TEXT, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(_lblRunEndSummary);

            var btnNewRun = UITheme.MakeActionButton("⚔  Start a New Run", 430, 620, 240, 52,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnNewRun.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            btnNewRun.Anchor = AnchorStyles.Bottom;
            btnNewRun.Click += (s, e) => OnStartNewRun?.Invoke();
            pnl.Controls.Add(btnNewRun);

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 70,
                BackColor = Color.Transparent,
            };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => OnStartNewRun?.Invoke();
            footer.Controls.Add(btnDone);
            footer.BringToFront();

            return pnl;
        }

        public void Show(GameRun run, bool victory, string? lastUnlockedClass)
        {
            DebugLogger.Log();
            if (run == null) return;
            var p = run.Player;

            string header = victory ? "🏆  RUN COMPLETE!" : "☠  YOU HAVE FALLEN";
            Color hdrColor = victory ? UITheme.COL_GOLD : UITheme.COL_RED_LIGHT;

            _lblRunEndSummary.Text =
                header + "\n\n" +
                $"Class:   {p.ClassType}\n" +
                $"Level:   {p.Level}\n" +
                $"Kills:   {run.TotalKills}\n" +
                $"Biomes cleared:  {run.WorldBossesDefeated} / 3\n" +
                $"Gold earned:   {p.GoldCoins}\n\n" +
                (victory
                    ? (lastUnlockedClass != null
                        ? $"The Void Sovereign has been defeated. New class unlocked: {lastUnlockedClass}!"
                        : "The Void Sovereign has been defeated. All available classes are already unlocked.")
                    : "Better luck next run.");
            _lblRunEndSummary.ForeColor = hdrColor;
        }
    }
}
