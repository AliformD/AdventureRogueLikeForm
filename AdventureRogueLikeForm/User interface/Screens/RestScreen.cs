using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The rest / camp screen. The player can access the Spellbook, Shop, or leave camp.
    /// Actual rest logic (HP/Mana recovery) is handled by RunFlowController and triggered via OnLeave.
    /// </summary>
    internal class RestScreen
    {
        /// <summary>Fired when the player opens the spellbook from camp.</summary>
        public event Action? OnOpenSpells;

        /// <summary>Fired when the player opens the talent tree from camp.</summary>
        public event Action? OnOpenTalents;

        /// <summary>Fired when the player opens crafting from camp.</summary>
        public event Action? OnOpenCraft;

        /// <summary>Fired when the player opens the shop from camp.</summary>
        public event Action? OnOpenShop;

        /// <summary>Fired when the player leaves camp (triggers rest recovery).</summary>
        public event Action? OnLeave;

        private Panel _panel = null!;

        public Panel Build()
        {
            DebugLogger.Log();
            _panel = ScreenHelpers.MakeScreenPanel();
            ScreenHelpers.AddTitle(_panel, "🏕  MAKE CAMP", 20);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(1920, 4) };
            _panel.Controls.Add(sep);

            int btnY = 300, btnW = 320, btnH = 100, gap = 20;
            int startX = (1920 - (btnW * 4 + gap * 3)) / 2;
            string[] labels = { "✨  Spells", "🌟  Talents", "🏪  Shop", "⚒  Craft" };
            Action[] handlers =
            {
                () => OnOpenSpells?.Invoke(),
                () => OnOpenTalents?.Invoke(),
                () => OnOpenShop?.Invoke(),
                () => OnOpenCraft?.Invoke(),
            };
            Color[] colors = { UITheme.COL_GOLD, UITheme.COL_GOLD, UITheme.COL_GOLD, UITheme.COL_GOLD };

            for (int i = 0; i < labels.Length; i++)
            {
                int ii = i;
                var btn = UITheme.MakeActionButton(labels[i],
                    startX + i * (btnW + gap), btnY, btnW, btnH, colors[i], UITheme.COL_PANEL2);
                btn.Click += (s, e) => handlers[ii]();
                _panel.Controls.Add(btn);
            }

            var lblMsg = new Label
            {
                Name = "lblRestMsg",
                Location = new Point(40, btnY + btnH + 16),
                Size = new Size(900, 28),
                Font = new Font("Segoe UI", 12f, FontStyle.Italic),
                ForeColor = UITheme.COL_TEXT_DIM,
                BackColor = Color.Transparent,
            };
            _panel.Controls.Add(lblMsg);

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 70,
                BackColor = Color.Transparent,
            };
            _panel.Controls.Add(footer);

            var btnLeave = UITheme.MakeActionButton("↩  Leave Rest", 40, 12, 200, 44,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnLeave.Click += (s, e) => OnLeave?.Invoke();
            footer.Controls.Add(btnLeave);

            return _panel;
        }

        public void ShowMessage(string msg)
        {
            DebugLogger.Log();
            var lbl = _panel.Controls.Find("lblRestMsg", false).FirstOrDefault() as Label;
            if (lbl != null) lbl.Text = msg;
        }
    }
}
