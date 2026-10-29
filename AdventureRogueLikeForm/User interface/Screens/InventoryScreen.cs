using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The Inventory window, the twin of the Character window: same frame, same tabs at the bottom
    /// (Character / Inventory), so you can flip between them. The inside is an <see cref="InventorySheet"/>:
    /// equipped slots, the backpack grid and the item detail panel.
    /// </summary>
    internal class InventoryScreen
    {
        public event Action? OnBack;
        public event Action? OnCharacter;

        private readonly InventoryController _inventoryController;
        private InventorySheet _sheet = null!;
        private GameRun? _currentRun;

        public InventoryScreen(InventoryController inventoryController)
        {
            _inventoryController = inventoryController;
        }

        public Panel Build(int screenWidth, int screenHeight)
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();

            var win = new MmoWindow("Inventory") { Location = new Point(110, 30), Size = new Size(1700, 960) };
            pnl.Controls.Add(win);

            _sheet = new InventorySheet { Location = new Point(20, win.ContentTop - 4) };
            _sheet.ItemAction += DoAction;
            win.Controls.Add(_sheet);

            var btnClose = new MmoButton
            {
                Text = "Close",
                Style = MmoButtonStyle.Red,
                Font = UiFonts.Ui(17f),
                Location = new Point(InventorySheet.DesignW - 20 - 200, InventorySheet.DesignH - 20 - 64),
                Size = new Size(200, 64),
            };
            btnClose.Click += (s, e) => OnBack?.Invoke();
            _sheet.Controls.Add(btnClose);

            // Tabs under the window, the same as on the Character window.
            int tabX = 150, tabY = win.Bottom - 2;
            AddTab(pnl, "Character", tabX, tabY, false, () => OnCharacter?.Invoke());
            AddTab(pnl, "Inventory", tabX + 220, tabY, true, null);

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
            _currentRun = run;
            _sheet.SetRun(run);
        }

        /// <summary>Equip, unequip, use or delete, as asked by the sheet (buttons or right-click).</summary>
        private void DoAction(object item, string action)
        {
            var run = _currentRun;
            if (run == null) return;
            var player = run.Player;

            switch (item, action)
            {
                case (GearItem g, "equip"):
                    if (!g.CanEquip(player)) return;
                    _inventoryController.EquipGear(player, g);
                    PlaySound(SoundRole.EquipGear);
                    break;
                case (GearItem g, "unequip"):
                    _inventoryController.UnequipGear(player, g);
                    PlaySound(SoundRole.EquipGear);
                    break;
                case (ConsumableItem c, "use"):
                    _inventoryController.UseConsumable(player, c);
                    PlaySound(SoundRole.UseConsumable);
                    break;
                case (GearItem g, "delete"):
                    if (Confirm(g.ItemName)) _inventoryController.DeleteGear(player, g);
                    break;
                case (ConsumableItem c, "delete"):
                    if (Confirm(c.DisplayName)) _inventoryController.DeleteConsumable(player, c);
                    break;
            }
            _sheet.SetRun(run);
        }

        private static bool Confirm(string name)
            => MessageBox.Show($"Delete \"{name}\"?\nThis cannot be undone.", "Confirm Delete",
                   MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;

        private static void PlaySound(SoundRole role)
        {
            if (AudioManager.IsInitialized) AudioManager.Instance.PlaySound(role);
        }
    }
}
