using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The talent tree. Shows the player's class talents, row by row, and lets them
    /// spend Talent Points while resting.
    /// </summary>
    internal class TalentScreen
    {
        public event Action? OnBack;

        private Panel _pnlList = null!;
        private GameRun? _run;

        private const int RowH = 60;
        private const int RowGap = 8;
        private const int RowW = 1500;

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();
            ScreenHelpers.AddTitle(pnl, "🌟  TALENTS", 20);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(1920, 4) };
            pnl.Controls.Add(sep);

            _pnlList = new Panel
            {
                Location = new Point(40, 130),
                Size = new Size(1800, 800),
                BackColor = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlList);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Color.Transparent };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => OnBack?.Invoke();
            footer.Controls.Add(btnDone);

            return pnl;
        }

        public void Show(GameRun run)
        {
            _run = run;
            Refresh();
        }

        private void Refresh()
        {
            DebugLogger.Log();
            UiFit.ClearAndDispose(_pnlList);
            if (_run == null) return;

            var player = _run.Player;
            int y = 0;

            ScreenHelpers.Add(_pnlList,
                $"Talent Points: {player.TalenPoints}   (spent: {TalentLibrary.PointsSpent(player)})",
                0, y, 900, 30, new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_GOLD);
            y += 40;

            var talents = TalentLibrary.GetTalents(player.ClassType);
            if (talents.Count == 0)
            {
                ScreenHelpers.Add(_pnlList, "This class has no talents yet.", 0, y, 700, 28,
                    new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
                return;
            }

            foreach (var tier in talents.GroupBy(t => t.Tier).OrderBy(g => g.Key))
            {
                int needed = tier.Key * TalentLibrary.PointsPerTier;
                string header = needed == 0 ? "Row 1" : $"Row {tier.Key + 1}  (needs {needed} points spent)";
                ScreenHelpers.Add(_pnlList, header, 0, y, 900, 28,
                    new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
                y += 30;

                foreach (var talent in tier)
                {
                    AddTalentRow(player, talent, y);
                    y += RowH + RowGap;
                }
                y += 10;
            }
        }

        private void AddTalentRow(Character player, Talent talent, int y)
        {
            int rank = TalentLibrary.GetRank(player, talent.Id);
            var row = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(RowW, RowH),
                BackColor = UITheme.COL_PANEL2,
            };
            _pnlList.Controls.Add(row);

            ScreenHelpers.Add(row, $"{talent.Name}   {rank}/{talent.MaxRank}",
                12, 6, 500, 24, new Font("Segoe UI", 12f, FontStyle.Bold), UITheme.COL_GOLD);
            ScreenHelpers.Add(row, talent.Description,
                12, 32, 800, 22, new Font("Segoe UI", 9.5f), UITheme.COL_TEXT_DIM);

            string? why = TalentLibrary.WhyCannotSpend(player, talent);
            if (why == null)
            {
                var btn = UITheme.MakeActionButton("+ Rank", RowW - 170, 8, 150, 44,
                    UITheme.COL_GOLD, UITheme.COL_PANEL2);
                btn.Click += (s, e) =>
                {
                    TalentLibrary.TrySpend(player, talent.Id);
                    Refresh();
                };
                row.Controls.Add(btn);
            }
            else
            {
                ScreenHelpers.Add(row, why, RowW - 330, 18, 310, 24,
                    new Font("Segoe UI", 9.5f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            }
        }
    }
}
