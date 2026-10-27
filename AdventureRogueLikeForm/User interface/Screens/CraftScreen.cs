using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The crafting screen. Shows the player's materials and the recipes they can make at camp.
    /// </summary>
    internal class CraftScreen
    {
        public event Action? OnBack;

        private Panel _pnlList = null!;
        private GameRun? _run;
        private string _message = string.Empty;

        private const int RowH = 60;
        private const int RowGap = 8;
        private const int RowW = 1500;

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();
            ScreenHelpers.AddTitle(pnl, "⚒  CRAFTING", 20);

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
            _message = string.Empty;
            Refresh();
        }

        private void Refresh()
        {
            DebugLogger.Log();
            UiFit.ClearAndDispose(_pnlList);
            if (_run == null) return;

            var player = _run.Player;
            int y = 0;

            string mats = $"Scrap: {CraftingLibrary.GetMaterial(player, CraftingLibrary.Scrap)}   " +
                          $"Essence: {CraftingLibrary.GetMaterial(player, CraftingLibrary.Essence)}";
            ScreenHelpers.Add(_pnlList, mats, 0, y, 900, 30,
                new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_GOLD);
            y += 34;

            ScreenHelpers.Add(_pnlList, _message, 0, y, 1200, 30,
                new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            y += 36;

            foreach (var recipe in CraftingLibrary.Recipes)
            {
                AddRecipeRow(player, recipe, y);
                y += RowH + RowGap;
            }
        }

        private void AddRecipeRow(Character player, Recipe recipe, int y)
        {
            var row = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(RowW, RowH),
                BackColor = UITheme.COL_PANEL2,
            };
            _pnlList.Controls.Add(row);

            string cost = string.Join(", ", recipe.Materials.Select(m => $"{m.Value} {m.Key}"));
            ScreenHelpers.Add(row, $"{recipe.Name}   ({cost})",
                12, 6, 800, 24, new Font("Segoe UI", 12f, FontStyle.Bold), UITheme.COL_GOLD);
            ScreenHelpers.Add(row, recipe.Description,
                12, 32, 800, 22, new Font("Segoe UI", 9.5f), UITheme.COL_TEXT_DIM);

            string? why = CraftingLibrary.WhyCannotCraft(player, recipe);
            if (why == null)
            {
                var btn = UITheme.MakeActionButton("Craft", RowW - 170, 8, 150, 44,
                    UITheme.COL_GOLD, UITheme.COL_PANEL2);
                btn.Click += (s, e) =>
                {
                    _message = CraftingLibrary.Craft(player, recipe, GameRandom.Create("Craft:" + recipe.Id)).Message;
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
