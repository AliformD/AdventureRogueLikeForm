using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The camp screen, in the Ironforge window style: Spells, Talents, Inventory, Shop and Craft, and Leave Camp.
    /// Camp is always open. Leaving heals you (40% health and resource) when the screen was told it may
    /// (a campfire on the map, a new map, or 3 wins since your last rest); the heal itself is done by
    /// RunFlowController when OnLeave fires.
    /// </summary>
    internal class RestScreen
    {
        /// <summary>Fired when the player opens the spellbook from camp.</summary>
        public event Action? OnOpenSpells;

        /// <summary>Fired when the player opens the talent tree from camp.</summary>
        public event Action? OnOpenTalents;

        /// <summary>Fired when the player opens the inventory (bags and gear) from camp.</summary>
        public event Action? OnOpenInventory;

        /// <summary>Fired when the player opens crafting from camp.</summary>
        public event Action? OnOpenCraft;

        /// <summary>Fired when the player opens the shop from camp.</summary>
        public event Action? OnOpenShop;

        /// <summary>Fired when the player leaves camp.</summary>
        public event Action? OnLeave;

        private Label _lblMsg = null!;
        private Label _lblHeal = null!;
        private MmoButton _btnLeave = null!;

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();

            var win = new MmoWindow("Camp") { Location = new Point(360, 170), Size = new Size(1200, 760), Band = Color.FromArgb(90, 170, 90) };
            pnl.Controls.Add(win);

            var intro = UITheme.MakeLabel("Rest by the fire. Change your spells and gear, spend talent points, trade and craft.",
                40, win.ContentTop + 20, 1120, 40, new Font("Segoe UI", 14f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
            win.Controls.Add(intro);

            (string text, string icon, Action click)[] buttons =
            {
                ("Spells", "bolt", () => OnOpenSpells?.Invoke()),
                ("Talents", "chart", () => OnOpenTalents?.Invoke()),
                ("Inventory", "bag", () => OnOpenInventory?.Invoke()),
                ("Shop", "potion", () => OnOpenShop?.Invoke()),
                ("Craft", "gear", () => OnOpenCraft?.Invoke()),
            };
            // Three across; the last row is centered.
            const int perRow = 3;
            int bw = 340, bh = 96, gap = 30, by = win.ContentTop + 100;
            for (int i = 0; i < buttons.Length; i++)
            {
                var (text, icon, click) = buttons[i];
                int row = i / perRow, col = i % perRow;
                int inRow = Math.Min(perRow, buttons.Length - row * perRow);
                int bx = (1200 - inRow * bw - (inRow - 1) * gap) / 2;
                var btn = new MmoButton
                {
                    Text = text,
                    IconName = icon,
                    Style = MmoButtonStyle.Red,
                    Font = UiFonts.Ui(20f),
                    Location = new Point(bx + col * (bw + gap), by + row * (bh + 30)),
                    Size = new Size(bw, bh),
                };
                btn.Click += (s, e) => click();
                win.Controls.Add(btn);
            }

            int afterButtons = by + 2 * bh + 30 + 30;
            _lblMsg = UITheme.MakeLabel("", 40, afterButtons, 1120, 36,
                new Font("Segoe UI", 13f, FontStyle.Italic), UITheme.COL_TEXT, ContentAlignment.MiddleCenter);
            win.Controls.Add(_lblMsg);

            _lblHeal = UITheme.MakeLabel("", 40, win.Height - 64 - 50 - 56, 1120, 44,
                new Font("Segoe UI", 14f, FontStyle.Bold), UITheme.COL_TEXT, ContentAlignment.MiddleCenter);
            win.Controls.Add(_lblHeal);

            _btnLeave = new MmoButton
            {
                Text = "Leave Camp",
                IconName = "back",
                Style = MmoButtonStyle.Slate,
                Font = UiFonts.Ui(17f),
                Location = new Point((1200 - 340) / 2, win.Height - 64 - 50),
                Size = new Size(340, 64),
            };
            _btnLeave.Click += (s, e) => OnLeave?.Invoke();
            win.Controls.Add(_btnLeave);

            return pnl;
        }

        /// <summary>
        /// Shows camp. <paramref name="heals"/> = leaving will heal you. Otherwise <paramref name="winsToHeal"/>
        /// says how many more wins until resting here heals.
        /// </summary>
        public void Show(bool heals, int winsToHeal)
        {
            DebugLogger.Log();
            _lblMsg.Text = "";
            if (heals)
            {
                _lblHeal.Text = "Leaving camp heals 40% of your health and resource.";
                _lblHeal.ForeColor = Color.FromArgb(122, 230, 138);
            }
            else
            {
                _lblHeal.Text = $"Win {winsToHeal} more fight{(winsToHeal == 1 ? "" : "s")} to heal here, or rest at a campfire on the map.";
                _lblHeal.ForeColor = UITheme.COL_TEXT_DIM;
            }
        }

        public void ShowMessage(string msg)
        {
            DebugLogger.Log();
            _lblMsg.Text = msg;
        }
    }
}
