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

        // Every row is the same height with a gap, so rows never overlap.
        private const int RowHeight = 48;
        private const int RowStep = RowHeight + 6;
        private static readonly string[] SlotOrder = { "Helm", "Chest", "Gloves", "Pants", "Boots", "Weapon", "Ring" };
        private static readonly Color RowBack = Color.FromArgb(20, 20, 34);
        private static readonly Color RowHover = Color.FromArgb(34, 34, 56);

        private void Refresh(GameRun run)
        {
            DebugLogger.Log();
            _pnlList.SuspendLayout();
            _pnlList.Controls.Clear();
            if (run == null) { _pnlList.ResumeLayout(); return; }

            // Scrolling keeps its position offset, so build from the top.
            _pnlList.AutoScrollPosition = Point.Empty;
            int y = 0;
            int bagCount = run.Player.Bag.Count;
            int bagMax = run.Player.InventorySize;

            ScreenHelpers.Add(_pnlList, $"Bag: {bagCount} / {bagMax} slots   ·   hover an item to compare, click it for details", 0, y, 1000, 32,
                new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            y += 40;

            // Equipped: always show every slot, so empty slots are easy to spot.
            AddSectionHeader(_pnlList, ref y, "EQUIPPED");
            var worn = run.Player.EquippedGear ?? new System.Collections.Generic.List<GearItem>();
            foreach (var slotName in SlotOrder)
            {
                var inSlot = worn.Where(g => string.Equals(g.Slot, slotName, StringComparison.OrdinalIgnoreCase)).ToList();
                if (inSlot.Count == 0) AddEmptySlotRow(_pnlList, ref y, slotName);
                foreach (var g in inSlot) AddItemRow(_pnlList, ref y, run, g, equipped: true);
            }
            foreach (var g in worn.Where(g => Array.IndexOf(SlotOrder, g.Slot) < 0))
                AddItemRow(_pnlList, ref y, run, g, equipped: true);

            var gearInBag = run.Player.Bag.OfType<GearItem>()
                .OrderBy(g => g.LevelRequired).ThenBy(g => g.Slot)
                .ThenByDescending(g => g.RarityTier).ThenBy(g => g.ItemName)
                .ToList();
            AddSectionHeader(_pnlList, ref y, $"BAG GEAR ({gearInBag.Count})");
            if (gearInBag.Count == 0)
                AddNote(_pnlList, ref y, "No spare gear. Loot drops after fights.");
            foreach (var g in gearInBag)
                AddItemRow(_pnlList, ref y, run, g, equipped: false);

            var consumables = run.Player.Bag.OfType<ConsumableItem>().OrderBy(c => c.ItemName).ToList();
            AddSectionHeader(_pnlList, ref y, $"CONSUMABLES ({consumables.Count})");
            if (consumables.Count == 0)
                AddNote(_pnlList, ref y, "No potions.");
            foreach (var c in consumables)
                AddConsumableRow(_pnlList, ref y, run, c);

            // A little empty space at the bottom so the last row is not stuck to the edge.
            _pnlList.Controls.Add(new Panel { Location = new Point(0, y), Size = new Size(1, 20), BackColor = Color.Transparent });
            _pnlList.ResumeLayout();
        }

        private static void AddSectionHeader(Panel parent, ref int y, string text)
        {
            y += 10;
            ScreenHelpers.Add(parent, text, 0, y, 600, 30, new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_GOLD);
            y += 34;
        }

        private static void AddNote(Panel parent, ref int y, string text)
        {
            ScreenHelpers.Add(parent, text, 16, y, 800, 30, new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            y += 36;
        }

        private static int RowWidth(Panel parent) => (parent.Width > 0 ? parent.Width : 1100) - SystemInformation.VerticalScrollBarWidth - 4;

        /// <summary>A dark row with a coloured strip on the left (rarity colour for gear) that lights up on hover.</summary>
        private static Panel MakeRow(Panel parent, int y, Color stripColor)
        {
            var row = new Panel { Location = new Point(0, y), Size = new Size(RowWidth(parent), RowHeight), BackColor = RowBack };
            row.Controls.Add(new Panel { Location = new Point(0, 0), Size = new Size(5, RowHeight), BackColor = stripColor });
            return row;
        }

        /// <summary>Hovering anywhere on the row (or its labels) lights the row up.</summary>
        private static void HookRowHover(Panel row)
        {
            void On(object? s, EventArgs e) => row.BackColor = RowHover;
            void Off(object? s, EventArgs e)
            {
                if (!row.ClientRectangle.Contains(row.PointToClient(Cursor.Position))) row.BackColor = RowBack;
            }
            row.MouseEnter += On; row.MouseLeave += Off;
            foreach (Control c in row.Controls)
                if (c is Label) { c.MouseEnter += On; c.MouseLeave += Off; }
        }

        private static Label RowLabel(string text, int x, int w, Font font, Color color, bool clickable = false) => new Label
        {
            Text = text, Location = new Point(x, 0), Size = new Size(w, RowHeight),
            Font = font, ForeColor = color, BackColor = Color.Transparent, AutoSize = false,
            AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft,
            Cursor = clickable ? Cursors.Hand : Cursors.Default,
        };

        private void AddEmptySlotRow(Panel parent, ref int y, string slotName)
        {
            var row = MakeRow(parent, y, UITheme.COL_BORDER);
            int w = row.Width;
            row.Controls.Add(RowLabel("— empty —", 16, (int)(w * 0.45), new Font("Segoe UI", 14f, FontStyle.Italic), UITheme.COL_TEXT_DIM));
            row.Controls.Add(RowLabel(slotName, (int)(w * 0.47), (int)(w * 0.2), new Font("Segoe UI", 13f), UITheme.COL_TEXT_DIM));
            parent.Controls.Add(row);
            y += RowStep;
        }

        private void AddItemRow(Panel parent, ref int y, GameRun run, GearItem item, bool equipped)
        {
            DebugLogger.Log();
            var rarity = UITheme.RarityColor(item.Rarity);
            var row = MakeRow(parent, y, rarity);
            int w = row.Width;
            int btnW = (int)(w * 0.14);

            var name = RowLabel(item.ItemName, 16, (int)(w * 0.45), new Font("Segoe UI", 14f, FontStyle.Bold), rarity, clickable: true);
            var slot = RowLabel($"{item.Slot}  ·  Lv {item.LevelRequired}", (int)(w * 0.47), (int)(w * 0.2),
                new Font("Segoe UI", 13f), item.LevelRequired > run.Player.Level ? UITheme.COL_RED_LIGHT : UITheme.COL_TEXT_DIM);
            row.Controls.Add(name);
            row.Controls.Add(slot);

            // Click anywhere on the row for the detail panel; hover for the stats and comparison.
            string tipText = ScreenHelpers.BuildItemTooltipText(item, equipped ? null : run.Player);
            foreach (Control c in new Control[] { row, name, slot })
            {
                var target = c;
                target.Click += (s, e) => ShowItemDetail(run, item);
                target.MouseEnter += (s, e) => { UIAudioHelper.PlayTooltipSound(); _itemTooltip.ShowBelow(tipText, target); };
                target.MouseLeave += (s, e) => _itemTooltip.Hide(target);
                _itemTooltip.SetTitleColor(target, rarity);
            }

            bool canEquip = item.CanEquip(run.Player);
            string btnLabel = equipped ? "Unequip" : (canEquip ? "Equip" : $"Needs Lv {item.LevelRequired}");
            var btnAct = UITheme.MakeActionButton(btnLabel, w - btnW * 2 - 20, 4, btnW, RowHeight - 8,
                equipped ? UITheme.COL_TEXT_DIM : UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            btnAct.Enabled = canEquip || equipped;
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
                var btnDelete = UITheme.MakeActionButton("Delete", w - btnW - 10, 4, btnW, RowHeight - 8,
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

            HookRowHover(row);
            parent.Controls.Add(row);
            y += RowStep;
        }

        private void AddConsumableRow(Panel parent, ref int y, GameRun run, ConsumableItem item)
        {
            DebugLogger.Log();
            var potionColor = item.ItemType == ConsumableType.HealthPotion ? UITheme.COL_HP_GREEN : UITheme.COL_MANA_BLUE;
            var row = MakeRow(parent, y, potionColor);
            int w = row.Width;
            int btnW = (int)(w * 0.14);

            var name = RowLabel(item.DisplayName, 16, (int)(w * 0.45), new Font("Segoe UI", 14f, FontStyle.Bold), potionColor, clickable: true);
            string info = item.HealAmount > 0 ? $"+{item.HealAmount} HP" : $"+{item.ManaAmount} Mana";
            var infoLbl = RowLabel(info, (int)(w * 0.47), (int)(w * 0.2), new Font("Segoe UI", 13f), UITheme.COL_TEXT_DIM);
            row.Controls.Add(name);
            row.Controls.Add(infoLbl);
            foreach (Control c in new Control[] { row, name, infoLbl })
                c.Click += (s, e) => ShowConsumableDetail(item);

            var btnUse = UITheme.MakeActionButton("Use", w - btnW * 2 - 20, 4, btnW, RowHeight - 8,
                UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            btnUse.Click += (s, e) =>
            {
                _inventoryController.UseConsumable(run.Player, item);
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.UseConsumable);
                Refresh(run);
            };
            row.Controls.Add(btnUse);

            var btnDel = UITheme.MakeActionButton("Delete", w - btnW - 10, 4, btnW, RowHeight - 8,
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

            HookRowHover(row);
            parent.Controls.Add(row);
            y += RowStep;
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

            var equipped = run?.Player == null ? null : GearCompare.EquippedInSlot(run.Player, item);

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
                int newVal = GearCompare.StatValue(item, statName);
                int equippedVal = GearCompare.StatValue(equipped, statName);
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

        private void ResetDetailPanel()
        {
            _pnlDetail.Controls.Clear();
            var ph = UITheme.MakeLabel("Click an item\nto view details", 0, 20, _pnlDetail.Width, 120,
                new Font("Segoe UI", 14f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopCenter);
            _pnlDetail.Controls.Add(ph);
        }
    }
}
