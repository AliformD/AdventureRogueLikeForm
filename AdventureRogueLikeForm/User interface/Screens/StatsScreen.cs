using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The Character window, like WoW's character sheet: gear slots around a class figure,
    /// the bars, and every stat grouped into panels. Tabs at the bottom switch to the inventory.
    /// </summary>
    internal class StatsScreen
    {
        public event Action? OnBack;
        public event Action? OnInventory;

        private CharacterSheet _sheet = null!;

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();

            var win = new MmoWindow("Character") { Location = new Point(110, 30), Size = new Size(1700, 960) };
            pnl.Controls.Add(win);

            _sheet = new CharacterSheet { Location = new Point(20, win.ContentTop - 4) };
            win.Controls.Add(_sheet);

            var btnClose = new MmoButton
            {
                Text = "Close",
                Style = MmoButtonStyle.Red,
                Font = UiFonts.Ui(17f),
                Location = new Point(CharacterSheet.DesignW - 20 - 200, CharacterSheet.DesignH - 20 - 64),
                Size = new Size(200, 64),
            };
            btnClose.Click += (s, e) => OnBack?.Invoke();
            _sheet.Controls.Add(btnClose);

            // Tabs hang under the window, like WoW's Character / Reputation / Currency tabs.
            int tabX = 150, tabY = win.Bottom - 2;
            AddTab(pnl, "Character", tabX, tabY, true, null);
            AddTab(pnl, "Inventory", tabX + 220, tabY, false, () => OnInventory?.Invoke());

            return pnl;
        }

        private static void AddTab(Panel parent, string text, int x, int y, bool active, Action? click)
        {
            var tab = new MmoButton
            {
                Text = text,
                Style = active ? MmoButtonStyle.Card : MmoButtonStyle.Slate,
                Font = UiFonts.Ui(16f),
                ForeColor = active ? UiArt.WowYellow : Color.FromArgb(232, 220, 192),
                FrameColor = MmoSkin.GoldHi,
                Location = new Point(x, y),
                Size = new Size(210, 56),
                Cursor = active ? Cursors.Default : Cursors.Hand,
            };
            if (click != null) tab.Click += (s, e) => click();
            parent.Controls.Add(tab);
        }

        public void Show(GameRun run)
        {
            DebugLogger.Log();
            _sheet.SetRun(run);
        }
    }
}
