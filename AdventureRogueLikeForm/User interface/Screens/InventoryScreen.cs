using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// Displays the player's equipped gear, bag items, and consumables.
    /// Allows equip/unequip, use, and delete actions.
    /// </summary>
    internal class InventoryScreen
    {
        public event Action? OnBack;

        private readonly InventoryController _inventoryController;
        private Panel _pnlList = null!;
        private Panel _pnlDetail = null!;
        private Panel _sepInventory = null!;
        private readonly GameTooltip _itemTooltip = new GameTooltip(8000);

        // Stored so AppendGearComparison can access current run
        private GameRun? _currentRun;

        public InventoryScreen(InventoryController inventoryController)
        {
            _inventoryController = inventoryController;
        }

        public Panel Build(int screenWidth, int screenHeight)
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();
            ScreenHelpers.AddTitle(pnl, "🎒  INVENTORY", 20);

            _sepInventory = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(screenWidth, 4) };
            pnl.Controls.Add(_sepInventory);

            const int detailW = 700;
            const int margin = 20;
            int listW = screenWidth - detailW - margin;

            _pnlList = new Panel
            {
                Location = new Point(margin, 150),
                Size = new Size(listW, screenHeight - 270),
                BackColor = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlList);

            _pnlDetail = new Panel
            {
                Location = new Point(screenWidth - detailW - margin, 150),
                Size = new Size(detailW, screenHeight - 240),
                BackColor = UITheme.COL_PANEL2,
            };
            var placeholder = UITheme.MakeLabel("Click an item\nto view details", 0, 20, detailW, 120,
                new Font("Segoe UI", 14f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopCenter);
            _pnlDetail.Controls.Add(placeholder);
            pnl.Controls.Add(_pnlDetail);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Color.Transparent };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => OnBack?.Invoke();
            footer.Controls.Add(btnDone);

            pnl.Resize += (s, e) =>
            {
                _pnlList.Width = pnl.Width - detailW - margin * 3;
                _pnlList.Height = pnl.Height - 240;
                _pnlDetail.Left = pnl.Width - detailW - margin;
                _pnlDetail.Height = pnl.Height - 240;
                _sepInventory.Width = pnl.Width;
                if (_currentRun != null) Refresh(_currentRun);
            };

            return pnl;
        }

        public void Show(GameRun run)
        {
            _currentRun = run;
            Refresh(run);
        }

        private void Refresh(GameRun run)
        {
            DebugLogger.Log();
            _pnlList.Controls.Clear();
            if (run == null) return;

            int y = 0;
            int bagCount = run.Player.Bag.Count;
            int bagMax = run.Player.InventorySize;

            ScreenHelpers.Add(_pnlList, $"Bag: {bagCount} / {bagMax} slots", 0, y, 400, 40,
                new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            y += 55;

            if (run.Player.EquippedGear?.Count > 0)
            {
                ScreenHelpers.Add(_pnlList, "EQUIPPED", 0, y, 400, 30,
                    new Font("Segoe UI", 10f, FontStyle.Bold), UITheme.COL_TEXT_DIM);
                y += 28;
                var slotOrder = new[] { "Helm", "Chest", "Gloves", "Pants", "Boots", "Weapon", "Ring" };
                foreach (var g in run.Player.EquippedGear
                    .OrderBy(g => { int i = System.Array.IndexOf(slotOrder, g.Slot); return i < 0 ? 99 : i; })
                    .ThenBy(g => g.ItemName))
                {
                    AddItemRow(_pnlList, ref y, run, g, equipped: true);
                }
                y += 28;
            }

            var gearInBag = run.Player.Bag.OfType<GearItem>()
                .OrderBy(g => g.LevelRequired).ThenBy(g => g.Slot)
                .ThenByDescending(g => g.RarityTier).ThenBy(g => g.ItemName)
                .ToList();
            if (gearInBag.Count > 0)
            {
                ScreenHelpers.Add(_pnlList, "BAG", 0, y, 400, 24,
                    new Font("Segoe UI", 10f, FontStyle.Bold), UITheme.COL_TEXT_DIM);
                y += 28;
                foreach (var g in gearInBag)
                    AddItemRow(_pnlList, ref y, run, g, equipped: false);
            }

            var consumables = run.Player.Bag.OfType<ConsumableItem>().OrderBy(c => c.ItemName).ToList();
            if (consumables.Count > 0)
            {
                ScreenHelpers.Add(_pnlList, "CONSUMABLES", 0, y + 13, 400, 24,
                    new Font("Segoe UI", 10f, FontStyle.Bold), UITheme.COL_TEXT_DIM);
                y += 28;
                foreach (var c in consumables)
                    AddConsumableRow(_pnlList, ref y, run, c);
                y += 12;
            }

            if (bagCount == 0 && (run.Player.EquippedGear == null || run.Player.EquippedGear.Count == 0))
            {
                ScreenHelpers.Add(_pnlList, "No items in inventory.", 0, y, 600, 30,
                    new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            }
        }

        private void AddItemRow(Panel parent, ref int y, GameRun run, GearItem item, bool equipped)
        {
            DebugLogger.Log();
            int rowWidth = parent.Width > 0 ? parent.Width - 4 : 700;

            var row = new Panel { Location = new Point(0, y), Size = new Size(rowWidth, 50), BackColor = Color.Transparent };

            int nameWidth = (int)(rowWidth * 0.40);
            int slotWidth = (int)(rowWidth * 0.26);
            int btnWidth  = (int)(rowWidth * 0.15);
            int btnEquipX = (int)(rowWidth * 0.68);
            int btnDelX   = (int)(rowWidth * 0.84);

            var name = new Label
            {
                Text = (equipped ? "[E] " : "     ") + item.ItemName,
                Location = new Point(0, 6), Size = new Size(nameWidth, 40),
                Font = new Font("Segoe UI", 14f), ForeColor = UITheme.RarityColor(item.Rarity),
                BackColor = Color.Transparent, Cursor = Cursors.Hand, AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
            };
            name.Click += (s, e) => ShowItemDetail(run, item);
            row.Controls.Add(name);

            var slot = new Label
            {
                Text = $"{item.Slot} · Lv{item.LevelRequired}",
                Location = new Point(nameWidth + 5, 8), Size = new Size(slotWidth, 40),
                Font = new Font("Segoe UI", 14f), ForeColor = UITheme.COL_TEXT_DIM,
                BackColor = Color.Transparent, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
            };
            row.Controls.Add(slot);

            string tipText = ScreenHelpers.BuildItemTooltipText(item);
            name.MouseEnter += (s, e) => { UIAudioHelper.PlayTooltipSound(); _itemTooltip.ShowBelow(tipText, name); };
            _itemTooltip.SetTitleColor(name, UITheme.RarityColor(item.Rarity));
            name.MouseLeave += (s, e) => _itemTooltip.Hide(name);
            slot.MouseEnter += (s, e) => { UIAudioHelper.PlayTooltipSound(); _itemTooltip.ShowBelow(tipText, slot); };
            _itemTooltip.SetTitleColor(slot, UITheme.RarityColor(item.Rarity));
            slot.MouseLeave += (s, e) => _itemTooltip.Hide(slot);

            string btnLabel = equipped ? "Unequip" : (item.CanEquip(run.Player) ? "Equip" : "Can't equip");
            var btnAct = UITheme.MakeActionButton(btnLabel, btnEquipX, 4, btnWidth, 40,
                equipped ? UITheme.COL_TEXT_DIM : UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            btnAct.Enabled = item.CanEquip(run.Player) || equipped;
            btnAct.Click += (s, e) =>
            {
                if (equipped) _inventoryController.UnequipGear(run.Player, item);
                else _inventoryController.EquipGear(run.Player, item);
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.EquipGear);
                Refresh(run);
            };
            row.Controls.Add(btnAct);

            if (!equipped)
            {
                var btnDelete = UITheme.MakeActionButton("Delete", btnDelX, 4, btnWidth, 40,
                    Color.FromArgb(180, 60, 60), UITheme.COL_PANEL2);
                btnDelete.Click += (s, e) =>
                {
                    var confirm = MessageBox.Show($"Delete \"{item.ItemName}\"?\nThis cannot be undone.",
                        "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (confirm == DialogResult.Yes)
                    {
                        _inventoryController.DeleteGear(run.Player, item);
                        ResetDetailPanel();
                        Refresh(run);
                    }
                };
                row.Controls.Add(btnDelete);
            }

            parent.Controls.Add(row);
            y += 36;
        }

        private void AddConsumableRow(Panel parent, ref int y, GameRun run, ConsumableItem item)
        {
            DebugLogger.Log();
            int rowWidth = parent.Width > 0 ? parent.Width - 4 : 700;
            var row = new Panel { Location = new Point(0, y), Size = new Size(rowWidth, 50), BackColor = Color.Transparent };

            int nameWidth = (int)(rowWidth * 0.45);
            int infoWidth = (int)(rowWidth * 0.20);
            int btnWidth  = (int)(rowWidth * 0.15);
            int btnUseX   = (int)(rowWidth * 0.68);
            int btnDelX   = (int)(rowWidth * 0.84);

            var potionColor = item.ItemType == ConsumableType.HealthPotion ? UITheme.COL_HP_GREEN : UITheme.COL_MANA_BLUE;

            var name = new Label
            {
                Text = item.DisplayName, Location = new Point(0, 6), Size = new Size(nameWidth, 40),
                Font = new Font("Segoe UI", 14f), ForeColor = potionColor,
                BackColor = Color.Transparent, Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleLeft,
            };
            name.Click += (s, e) => ShowConsumableDetail(item);
            row.Controls.Add(name);

            string info = item.HealAmount > 0 ? $"+{item.HealAmount} HP" : $"+{item.ManaAmount} Mana";
            row.Controls.Add(new Label
            {
                Text = info, Location = new Point(nameWidth + 5, 8), Size = new Size(infoWidth, 40),
                Font = new Font("Segoe UI", 12f), ForeColor = UITheme.COL_TEXT_DIM,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
            });

            var btnUse = UITheme.MakeActionButton("Use", btnUseX, 4, btnWidth, 40,
                UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            btnUse.Click += (s, e) =>
            {
                _inventoryController.UseConsumable(run.Player, item);
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.UseConsumable);
                Refresh(run);
            };
            row.Controls.Add(btnUse);

            var btnDel = UITheme.MakeActionButton("Delete", btnDelX, 4, btnWidth, 40,
                Color.FromArgb(180, 60, 60), UITheme.COL_PANEL2);
            btnDel.Click += (s, e) =>
            {
                var confirm = MessageBox.Show($"Delete \"{item.DisplayName}\"?\nThis cannot be undone.",
                    "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (confirm == DialogResult.Yes)
                {
                    _inventoryController.DeleteConsumable(run.Player, item);
                    Refresh(run);
                }
            };
            row.Controls.Add(btnDel);

            parent.Controls.Add(row);
            y += 36;
        }

        private void ShowConsumableDetail(ConsumableItem item)
        {
            _pnlDetail.Controls.Clear();
            int y = 12;
            int w = _pnlDetail.Width > 0 ? _pnlDetail.Width : 340;

            var potionColor = item.ItemType == ConsumableType.HealthPotion ? UITheme.COL_HP_GREEN : UITheme.COL_MANA_BLUE;

            var lblName = new Label
            {
                Text = item.DisplayName, Location = new Point(20, y), Size = new Size(w - 40, 28),
                Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = potionColor,
                BackColor = Color.Transparent, AutoSize = true, MaximumSize = new Size(w - 40, 0),
            };
            _pnlDetail.Controls.Add(lblName);
            y += lblName.Height + 8;

            _pnlDetail.Controls.Add(UITheme.MakeLabel(item.Description, 20, y, w - 40, 28,
                new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT, ContentAlignment.TopLeft));
            y += 30;

            _pnlDetail.Controls.Add(new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) });
            y += 12;

            if (item.HealAmount > 0)
            {
                _pnlDetail.Controls.Add(UITheme.MakeLabel($"Heals: {item.HealAmount} HP", 20, y, w - 40, 30,
                    new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_HP_GREEN, ContentAlignment.TopLeft));
                y += 34;
            }
            if (item.ManaAmount > 0)
            {
                _pnlDetail.Controls.Add(UITheme.MakeLabel($"Restores: {item.ManaAmount} Mana", 20, y, w - 40, 30,
                    new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_MANA_BLUE, ContentAlignment.TopLeft));
                y += 34;
            }

            _pnlDetail.Controls.Add(UITheme.MakeLabel($"Stack: {item.StackCount} / {item.MaxStack}", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
        }

        private void ShowItemDetail(GameRun run, GearItem item)
        {
            _pnlDetail.Controls.Clear();
            int y = 12;
            int w = _pnlDetail.Width > 0 ? _pnlDetail.Width : 340;

            var lblName = new Label
            {
                Text = item.ItemName, Location = new Point(20, y), Size = new Size(w - 20, 28),
                Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = UITheme.RarityColor(item.Rarity),
                BackColor = Color.Transparent, AutoSize = true, TextAlign = ContentAlignment.TopLeft,
                MaximumSize = new Size(w - 20, 0),
            };
            _pnlDetail.Controls.Add(lblName);
            y += lblName.Height + 8;

            string materialSuffix = (!item.IsWeapon && !string.IsNullOrEmpty(item.Material)) ? $"  ·  {item.Material}" : "";
            _pnlDetail.Controls.Add(UITheme.MakeLabel($"{item.Rarity}  ·  {item.Slot}{materialSuffix}", 20, y, w - 20, 28,
                new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.RarityColor(item.Rarity), ContentAlignment.TopLeft));
            y += 26;

            _pnlDetail.Controls.Add(UITheme.MakeLabel($"Level Required: {item.LevelRequired}", 20, y, w - 20, 28,
                new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
            y += 30;

            _pnlDetail.Controls.Add(new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) });
            y += 10;

            if (item.Armor > 0)
            {
                _pnlDetail.Controls.Add(UITheme.MakeLabel($"Armor:  {item.Armor}", 20, y, w - 20, 30,
                    new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT, ContentAlignment.TopLeft));
                y += 34;
            }

            if (item.Stats?.Count > 0)
            {
                foreach (var s in item.Stats)
                {
                    if (string.IsNullOrWhiteSpace(s.Stat)) continue;
                    _pnlDetail.Controls.Add(UITheme.MakeLabel($"{s.Stat}:  {s.Value}", 20, y, w - 20, 30,
                        new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT, ContentAlignment.TopLeft));
                    y += 34;
                }
            }

            if (item.Armor == 0 && (item.Stats == null || item.Stats.Count == 0))
            {
                _pnlDetail.Controls.Add(UITheme.MakeLabel("No stats", 20, y, w - 20, 30,
                    new Font("Segoe UI", 13f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
                y += 34;
            }

            if (!string.IsNullOrWhiteSpace(item.Source) || !string.IsNullOrWhiteSpace(item.Archetype))
            {
                y += 4;
                _pnlDetail.Controls.Add(new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) });
                y += 8;
                string extra = string.Join("  |  ", new[] { item.Archetype, item.Source }.Where(x => !string.IsNullOrWhiteSpace(x)));
                _pnlDetail.Controls.Add(UITheme.MakeLabel(extra, 22, y, w - 20, 30,
                    new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
                y += 34;
            }

            if (!item.IsEquipped)
                AppendGearComparison(run, _pnlDetail, item, ref y, w);
        }

        private void AppendGearComparison(GameRun run, Panel panel, GearItem item, ref int y, int w)
        {
            panel.Controls.Add(new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) });
            y += 10;

            panel.Controls.Add(UITheme.MakeLabel("EQUIPPED IN THIS SLOT", 20, y, w - 40, 24,
                new Font("Segoe UI", 10f, FontStyle.Bold), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
            y += 28;

            var equipped = run?.Player?.EquippedGear?.FirstOrDefault(e =>
                string.Equals(e.Slot, item.Slot, StringComparison.OrdinalIgnoreCase));

            if (equipped == null)
            {
                panel.Controls.Add(UITheme.MakeLabel("Nothing equipped in this slot", 20, y, w - 40, 28,
                    new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
                return;
            }

            var lblEquipName = new Label
            {
                Text = equipped.ItemName, Location = new Point(20, y), Size = new Size(w - 40, 28),
                Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = UITheme.RarityColor(equipped.Rarity),
                BackColor = Color.Transparent, AutoSize = true, MaximumSize = new Size(w - 40, 0),
            };
            panel.Controls.Add(lblEquipName);
            y += lblEquipName.Height + 6;

            var allStatNames = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (item.Armor > 0 || equipped.Armor > 0) allStatNames.Add("Armor");
            foreach (var s in item.Stats ?? new System.Collections.Generic.List<StatEntry>())
                if (!string.IsNullOrWhiteSpace(s.Stat)) allStatNames.Add(s.Stat);
            foreach (var s in equipped.Stats ?? new System.Collections.Generic.List<StatEntry>())
                if (!string.IsNullOrWhiteSpace(s.Stat)) allStatNames.Add(s.Stat);

            foreach (var statName in allStatNames)
            {
                int newVal = GetGearStatValue(item, statName);
                int equippedVal = GetGearStatValue(equipped, statName);
                int delta = newVal - equippedVal;

                string deltaText = delta == 0 ? "" : (delta > 0 ? $"  (+{delta})" : $"  ({delta})");
                Color deltaColor = delta > 0 ? Color.LimeGreen : (delta < 0 ? Color.Tomato : UITheme.COL_TEXT);

                var row = new Panel { Location = new Point(20, y), Size = new Size(w - 40, 28), BackColor = Color.Transparent };
                row.Controls.Add(new Label
                {
                    Text = $"{statName}:  {newVal}", Location = new Point(0, 0), Size = new Size((int)((w - 40) * 0.65), 28),
                    Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = UITheme.COL_TEXT,
                    BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
                });
                row.Controls.Add(new Label
                {
                    Text = deltaText, Location = new Point((int)((w - 40) * 0.65), 0), Size = new Size((int)((w - 40) * 0.35), 28),
                    Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = deltaColor,
                    BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
                });
                panel.Controls.Add(row);
                y += 30;
            }
        }

        private static int GetGearStatValue(GearItem item, string statName)
        {
            if (string.Equals(statName, "Armor", StringComparison.OrdinalIgnoreCase)) return item.Armor;
            var match = item.Stats?.FirstOrDefault(s => string.Equals(s.Stat, statName, StringComparison.OrdinalIgnoreCase));
            return match?.Value ?? 0;
        }

        private void ResetDetailPanel()
        {
            _pnlDetail.Controls.Clear();
            var ph = UITheme.MakeLabel("Click an item\nto view details", 0, 20, _pnlDetail.Width, 60,
                new Font("Segoe UI", 10f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopCenter);
            _pnlDetail.Controls.Add(ph);
        }
    }
}
