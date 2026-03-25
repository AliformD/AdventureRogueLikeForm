using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// Displays the player's full character stat sheet.
    /// </summary>
    internal class StatsScreen
    {
        public event Action? OnBack;

        private Panel _pnlStatsList = null!;
        private Panel _sepStats = null!;

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();
            ScreenHelpers.AddTitle(pnl, "📊  CHARACTER STATS", 20);

            _sepStats = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(1920, 4) };
            pnl.Controls.Add(_sepStats);

            _pnlStatsList = new Panel
            {
                Location = new Point(60, 130),
                Size = new Size(1300, 800),
                BackColor = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlStatsList);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Color.Transparent };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => OnBack?.Invoke();
            footer.Controls.Add(btnDone);

            pnl.Resize += (s, e) =>
            {
                _pnlStatsList.Width = pnl.Width - 120;
                _pnlStatsList.Height = pnl.Height - 180;
                _sepStats.Width = pnl.Width;
            };

            return pnl;
        }

        public void Show(GameRun run)
        {
            Refresh(run);
        }

        private void Refresh(GameRun run)
        {
            DebugLogger.Log();
            _pnlStatsList.Controls.Clear();
            if (run?.Player == null) return;
            var p = run.Player;
            int y = 0;

            (string label, string value)[] rows =
            {
                ("Class",         p.ClassType),
                ("Level",         p.Level.ToString()),
                ("XP",            (p.MaxLevel > 0 && p.Level >= p.MaxLevel) ? "MAX LEVEL (XP → Gold)" : $"{p.XP} / {p.XPToNextLevel}"),
                ("HP",            $"{p.Hp} / {p.MaxHp}"),
                (p.ResourceName,  $"{p.Mana} / {p.MaxMana}"),
                ("Armor",         p.Armor.ToString()),
                ("Block",         p.Block.ToString()),
                ("Crit Chance",   $"{(int)Math.Round(p.CritChance * 100)}%  [{p.CritRating} rating]"),
                ("Crit Effect",   $"{p.CritMultiplier:F2}x  [{p.CritEffectRating} rating]"),
                ("Haste",         p.Haste.ToString()),
                ("Versatility",   $"{p.Versatility}  (linear stat)"),
                ("Dodge",         $"{p.DodgeChance * 100:F1}%  [{p.DodgeRating} rating]"),
                ("Parry",         $"{p.ParryChance * 100:F1}%  [{p.ParryRating} rating]"),
                ("Mastery",       $"{p.MasteryRating} rating"),
                ("Hit",           $"{p.HitChance * 100:F1}%  [{p.HitRating} rating]"),
                ("Leech",         $"{p.LeechPercent * 100:F1}%  [{p.Leech} rating]"),
                ("Strength",      p.Strength.ToString()),
                ("Intellect",     p.Intellect.ToString()),
                ("Dexterity",     p.Dexterity.ToString()),
                ("Attack Power",  p.AttackPower.ToString()),
                ("Spell Power",   p.SpellPower.ToString()),
                ("Gold",          p.GoldCoins.ToString()),
                ("Talent Points", p.TalenPoints.ToString()),
            };

            foreach (var (label, value) in rows)
                AddStatRow(_pnlStatsList, ref y, label, value);
        }

        private static void AddStatRow(Panel parent, ref int y, string label, string value)
        {
            DebugLogger.Log();
            parent.Controls.Add(new Label
            {
                Text = label,
                Location = new Point(0, y),
                Size = new Size(240, 36),
                Font = new Font("Segoe UI", 14f),
                ForeColor = UITheme.COL_TEXT_DIM,
                BackColor = Color.Transparent,
            });
            parent.Controls.Add(new Label
            {
                Text = value,
                Location = new Point(400, y),
                Size = new Size(320, 36),
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = UITheme.COL_TEXT,
                BackColor = Color.Transparent,
            });
            y += 40;
        }
    }
}
