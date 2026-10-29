using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The shop screen — buy potions/gear or sell bag items.
    /// </summary>
    internal class ShopScreen
    {
        public event Action? OnBack;

        private readonly ShopController _shopController;
        private readonly Random _rng;
        private Panel _pnlItems = null!;
        private Panel _pnlDetail = null!;
        private Label _lblGold = null!;
        private bool _sellMode;
        private readonly GameTooltip _itemTooltip = new GameTooltip(8000);

        public ShopScreen(ShopController shopController, Random rng)
        {
            _shopController = shopController;
            _rng = rng;
        }

        public Panel Build(int screenWidth, int screenHeight)
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();
            ScreenHelpers.AddTitle(pnl, "🏪  SHOP", 20);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(screenWidth, 4) };
            pnl.Controls.Add(sep);

            _lblGold = UITheme.MakeLabel("Gold: 0", screenWidth - 300, 80, 260, 30,
                new Font("Segoe UI", 14f, FontStyle.Bold), UITheme.COL_GOLD, ContentAlignment.MiddleRight);
            pnl.Controls.Add(_lblGold);

            const int detailW = 500;
            const int margin = 20;
            int listW = screenWidth - detailW - margin * 3;

            _pnlItems = new Panel
            {
                Location = new Point(margin, 140),
                Size = new Size(listW, screenHeight - 270),
                BackColor = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlItems);

            _pnlDetail = new Panel
            {
                Location = new Point(screenWidth - detailW - margin, 140),
                Size = new Size(detailW, screenHeight - 240),
                BackColor = UITheme.COL_PANEL2,
            };
            _pnlDetail.Controls.Add(UITheme.MakeLabel("Click an item\nto view details", 0, 20, detailW, 120,
                new Font("Segoe UI", 14f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopCenter));
            pnl.Controls.Add(_pnlDetail);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Color.Transparent };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => OnBack?.Invoke();
            footer.Controls.Add(btnDone);

            return pnl;
        }

        public void Show(GameRun run, bool sellMode = false)
        {
            _sellMode = sellMode;
            Refresh(run);
        }

        private void Refresh(GameRun run)
        {
            DebugLogger.Log();
            UiFit.ClearAndDispose(_pnlItems);
            _pnlItems.AutoScrollPosition = Point.Empty;
            if (run == null) return;

            if (_shopController.ShopGear.Count == 0 && _shopController.ShopPotions.Count == 0)
                _shopController.GenerateInventory(run, _rng);

            _lblGold.Text = $"Gold: {run.Player.GoldCoins}";

            int y = 0;

            var btnToggle = UITheme.MakeActionButton(_sellMode ? "Buy Items" : "Sell Items", 0, y, 160, 36,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnToggle.Click += (s, e) => { _sellMode = !_sellMode; Refresh(run); };
            _pnlItems.Controls.Add(btnToggle);
            y += 44;

            if (_sellMode)
            {
                RefreshSellMode(run, y);
                return;
            }

            ListRows.AddHeader(_pnlItems, ref y, "POTIONS");

            foreach (var potion in _shopController.ShopPotions)
                AddPotionRow(_pnlItems, ref y, run, potion);
            ListRows.AddHeader(_pnlItems, ref y, "GEAR   ·   hover to compare with what you wear");

            foreach (var gear in _shopController.ShopGear)
                AddGearRow(_pnlItems, ref y, run, gear);

            ResetDetailPanel();
        }

        private void RefreshSellMode(GameRun run, int startY)
        {
            int y = startY;

            ListRows.AddHeader(_pnlItems, ref y, "YOUR BAG   ·   click Sell to sell");

            var gearInBag = run.Player.Bag.OfType<GearItem>()
                .OrderBy(g => g.LevelRequired).ThenBy(g => g.Slot)
                .ThenByDescending(g => g.RarityTier).ThenBy(g => g.ItemName).ToList();

            foreach (var gear in gearInBag)
            {
                gear.SellPrice = ShopPricing.GetGearSellPrice(gear, _rng);
                AddSellGearRow(_pnlItems, ref y, run, gear);
            }

            var consumables = InventoryHelper.GetConsumablesInBag(run.Player);
            foreach (var c in consumables)
            {
                if (!c.IsSellable) continue;
                AddSellConsumableRow(_pnlItems, ref y, run, c);
            }

            if (gearInBag.Count == 0 && consumables.Count == 0)
            {
                ListRows.AddNote(_pnlItems, ref y, "Nothing to sell.");
            }

            ResetDetailPanel();
        }

        private static Color PotionColor(ConsumableItem item)
            => item.ItemType == ConsumableType.HealthPotion ? UITheme.COL_HP_GREEN : UITheme.COL_MANA_BLUE;

        /// <summary>Hover a gear row to see its stats compared with what you wear; click it for details.</summary>
        private void HookGearRow(GameRun run, GearItem gear, params Control[] parts)
        {
            string tipText = ScreenHelpers.BuildItemTooltipText(gear, run.Player);
            foreach (var part in parts)
            {
                var target = part;
                target.Cursor = Cursors.Hand;
                target.Click += (s, e) => ShowGearDetail(run, gear);
                target.MouseEnter += (s, e) => UIAudioHelper.PlayTooltipSound();
                _itemTooltip.SetToolTip(target, tipText);
                _itemTooltip.SetTitleColor(target, UITheme.RarityColor(gear.Rarity));
            }
        }

        private void AddPotionRow(Panel parent, ref int y, GameRun run, ConsumableItem potion)
        {
            var row = ListRows.MakeRow(parent, y, PotionColor(potion));
            int w = UiFit.DesignWidthOf(row);
            var lblName = ListRows.Label(potion.ItemName, 16, (int)(w * 0.45), new Font("Segoe UI", 14f, FontStyle.Bold), PotionColor(potion), clickable: true);
            var lblPrice = ListRows.Label($"{potion.BuyPrice} gold", (int)(w * 0.47), (int)(w * 0.2), new Font("Segoe UI", 13f), UITheme.COL_GOLD);
            row.Controls.Add(lblName);
            row.Controls.Add(lblPrice);
            foreach (Control c in new Control[] { row, lblName, lblPrice })
                c.Click += (s, e) => ShowConsumableDetail(potion);

            var btnBuy = ListRows.Button(row, 1, "Buy", UITheme.COL_HP_GREEN);
            btnBuy.Click += (s, e) =>
            {
                var result = _shopController.TryBuyPotion(run, potion);
                ShowShopMsg(result.Message);
                if (result.Success)
                {
                    _lblGold.Text = $"Gold: {result.NewGoldBalance}";
                    if (AudioManager.IsInitialized)
                        AudioManager.Instance.PlaySound(SoundRole.PurchaseItem);
                }
            };
            row.Controls.Add(btnBuy);
            ListRows.Finish(parent, row, ref y);
        }

        private void AddGearRow(Panel parent, ref int y, GameRun run, GearItem gear)
        {
            var rarity = UITheme.RarityColor(gear.Rarity);
            var row = ListRows.MakeRow(parent, y, rarity);
            int w = UiFit.DesignWidthOf(row);
            var lblName = ListRows.Label(gear.ItemName, 16, (int)(w * 0.40), new Font("Segoe UI", 14f, FontStyle.Bold), rarity);
            var lblSlot = ListRows.Label($"{gear.Slot}  ·  Lv {gear.LevelRequired}", (int)(w * 0.42), (int)(w * 0.17),
                new Font("Segoe UI", 13f), gear.LevelRequired > run.Player.Level ? UITheme.COL_RED_LIGHT : UITheme.COL_TEXT_DIM);
            var lblPrice = ListRows.Label($"{gear.BuyPrice} gold", (int)(w * 0.60), (int)(w * 0.14), new Font("Segoe UI", 13f), UITheme.COL_GOLD);
            row.Controls.Add(lblName);
            row.Controls.Add(lblSlot);
            row.Controls.Add(lblPrice);
            HookGearRow(run, gear, row, lblName, lblSlot, lblPrice);

            var btnBuy = ListRows.Button(row, 1, "Buy", UITheme.COL_HP_GREEN);
            btnBuy.Click += (s, e) =>
            {
                var result = _shopController.TryBuyGear(run, gear);
                ShowShopMsg(result.Message);
                if (result.Success)
                {
                    _lblGold.Text = $"Gold: {result.NewGoldBalance}";
                    if (AudioManager.IsInitialized)
                        AudioManager.Instance.PlaySound(SoundRole.PurchaseItem);
                    btnBuy.Enabled = false;
                    btnBuy.Text = "Sold";
                }
            };
            row.Controls.Add(btnBuy);
            ListRows.Finish(parent, row, ref y);
        }

        private void AddSellGearRow(Panel parent, ref int y, GameRun run, GearItem gear)
        {
            var rarity = UITheme.RarityColor(gear.Rarity);
            var row = ListRows.MakeRow(parent, y, rarity);
            int w = UiFit.DesignWidthOf(row);
            var lblName = ListRows.Label(gear.ItemName, 16, (int)(w * 0.40), new Font("Segoe UI", 14f, FontStyle.Bold), rarity);
            var lblSlot = ListRows.Label($"{gear.Slot}  ·  Lv {gear.LevelRequired}", (int)(w * 0.42), (int)(w * 0.17),
                new Font("Segoe UI", 13f), UITheme.COL_TEXT_DIM);
            var lblPrice = ListRows.Label($"Sell: {gear.SellPrice} gold", (int)(w * 0.60), (int)(w * 0.14), new Font("Segoe UI", 13f), UITheme.COL_GOLD);
            row.Controls.Add(lblName);
            row.Controls.Add(lblSlot);
            row.Controls.Add(lblPrice);
            HookGearRow(run, gear, row, lblName, lblSlot, lblPrice);

            if (gear.IsSellable)
            {
                var btnSell = ListRows.Button(row, 1, "Sell", UITheme.COL_GOLD);
                btnSell.Click += (s, e) =>
                {
                    var result = _shopController.SellGear(run, gear);
                    if (result.Success) PlaySellSound();
                    _lblGold.Text = $"Gold: {result.NewGoldBalance}";
                    _sellMode = true;
                    Refresh(run);
                };
                row.Controls.Add(btnSell);
            }
            ListRows.Finish(parent, row, ref y);
        }

        private void AddSellConsumableRow(Panel parent, ref int y, GameRun run, ConsumableItem item)
        {
            var row = ListRows.MakeRow(parent, y, PotionColor(item));
            int w = UiFit.DesignWidthOf(row);
            int totalSellPrice = item.SellPrice * item.StackCount;
            row.Controls.Add(ListRows.Label(item.DisplayName, 16, (int)(w * 0.40), new Font("Segoe UI", 14f, FontStyle.Bold), PotionColor(item)));
            row.Controls.Add(ListRows.Label($"Sell: {item.SellPrice} gold each ({totalSellPrice} total)", (int)(w * 0.42), (int)(w * 0.40),
                new Font("Segoe UI", 13f), UITheme.COL_GOLD));

            var btnSell = ListRows.Button(row, 1, "Sell 1", UITheme.COL_GOLD);
            btnSell.Click += (s, e) =>
            {
                var result = _shopController.SellConsumable(run, item);
                if (result.Success) PlaySellSound();
                _lblGold.Text = $"Gold: {result.NewGoldBalance}";
                _sellMode = true;
                Refresh(run);
            };
            row.Controls.Add(btnSell);
            ListRows.Finish(parent, row, ref y);
        }

        private static void PlaySellSound()
        {
            if (AudioManager.IsInitialized)
                AudioManager.Instance.PlaySound(SoundRole.SellItem);
        }

        private void ShowConsumableDetail(ConsumableItem item)
        {
            UiFit.ClearAndDispose(_pnlDetail);
            int y = 12, w = _pnlDetail.Width > 0 ? UiFit.DesignWidthOf(_pnlDetail) : 500;

            var potionColor = item.ItemType == ConsumableType.HealthPotion ? UITheme.COL_HP_GREEN : UITheme.COL_MANA_BLUE;
            var lblName = new Label
            {
                Text = item.ItemName, Location = new Point(20, y), Size = new Size(w - 40, 28),
                Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = potionColor,
                BackColor = Color.Transparent, AutoSize = true, MaximumSize = new Size(w - 40, 0),
            };
            _pnlDetail.Controls.Add(lblName);
            y += UiFit.DesignHeightOf(lblName) + 8;

            _pnlDetail.Controls.Add(UITheme.MakeLabel(item.Description, 20, y, w - 40, 28,
                new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT, ContentAlignment.TopLeft));
            y += 30;

            _pnlDetail.Controls.Add(new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) });
            y += 12;

            if (item.HealAmount > 0)
            {
                _pnlDetail.Controls.Add(UITheme.MakeLabel($"Heals: {item.HealAmount} HP", 20, y, w - 40, 28,
                    new Font("Segoe UI", 12f, FontStyle.Bold), UITheme.COL_HP_GREEN, ContentAlignment.TopLeft));
                y += 30;
            }
            if (item.ManaAmount > 0)
            {
                _pnlDetail.Controls.Add(UITheme.MakeLabel($"Restores: {item.ManaAmount} Mana", 20, y, w - 40, 28,
                    new Font("Segoe UI", 12f, FontStyle.Bold), UITheme.COL_MANA_BLUE, ContentAlignment.TopLeft));
                y += 30;
            }

            y += 8;
            _pnlDetail.Controls.Add(UITheme.MakeLabel($"Buy Price: {item.BuyPrice} gold", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_GOLD, ContentAlignment.TopLeft));
            y += 26;
            _pnlDetail.Controls.Add(UITheme.MakeLabel($"Sell Price: {item.SellPrice} gold", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
            y += 26;
            _pnlDetail.Controls.Add(UITheme.MakeLabel($"Stacks up to: {item.MaxStack}", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
        }

        private void ShowGearDetail(GameRun run, GearItem item)
        {
            UiFit.ClearAndDispose(_pnlDetail);
            int y = 12, w = _pnlDetail.Width > 0 ? UiFit.DesignWidthOf(_pnlDetail) : 500;

            var lblName = new Label
            {
                Text = item.ItemName, Location = new Point(20, y), Size = new Size(w - 40, 28),
                Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = UITheme.RarityColor(item.Rarity),
                BackColor = Color.Transparent, AutoSize = true, MaximumSize = new Size(w - 40, 0),
            };
            _pnlDetail.Controls.Add(lblName);
            y += UiFit.DesignHeightOf(lblName) + 8;

            string materialSuffix = (!item.IsWeapon && !string.IsNullOrEmpty(item.Material)) ? $"  ·  {item.Material}" : "";
            _pnlDetail.Controls.Add(UITheme.MakeLabel($"{item.Rarity}  ·  {item.Slot}{materialSuffix}", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.RarityColor(item.Rarity), ContentAlignment.TopLeft));
            y += 26;

            _pnlDetail.Controls.Add(UITheme.MakeLabel($"Level Required: {item.LevelRequired}", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
            y += 30;

            _pnlDetail.Controls.Add(new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) });
            y += 10;

            if (item.Armor > 0)
            {
                _pnlDetail.Controls.Add(UITheme.MakeLabel($"Armor:  {item.Armor}", 20, y, w - 40, 30,
                    new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT, ContentAlignment.TopLeft));
                y += 34;
            }

            if (item.Stats?.Count > 0)
            {
                foreach (var s in item.Stats)
                {
                    if (string.IsNullOrWhiteSpace(s.Stat)) continue;
                    _pnlDetail.Controls.Add(UITheme.MakeLabel($"{s.Stat}:  {s.Value}", 20, y, w - 40, 30,
                        new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT, ContentAlignment.TopLeft));
                    y += 34;
                }
            }

            y += 8;
            _pnlDetail.Controls.Add(UITheme.MakeLabel($"Buy Price: {item.BuyPrice} gold", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_GOLD, ContentAlignment.TopLeft));
            y += 26;
            _pnlDetail.Controls.Add(UITheme.MakeLabel($"Sell Price: {item.SellPrice} gold", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
            y += 32;

            AppendGearComparison(run, _pnlDetail, item, ref y, w);
        }

        private void AppendGearComparison(GameRun run, Panel panel, GearItem item, ref int y, int w)
        {
            panel.Controls.Add(new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) });
            y += 10;

            panel.Controls.Add(UITheme.MakeLabel("EQUIPPED IN THIS SLOT", 20, y, w - 40, 24,
                new Font("Segoe UI", 12f, FontStyle.Bold), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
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
            y += UiFit.DesignHeightOf(lblEquipName) + 6;

            var allStatNames = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (item.Armor > 0 || equipped.Armor > 0) allStatNames.Add("Armor");
            foreach (var s in item.Stats ?? new List<StatEntry>())
                if (!string.IsNullOrWhiteSpace(s.Stat)) allStatNames.Add(s.Stat);
            foreach (var s in equipped.Stats ?? new List<StatEntry>())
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

        private void ShowShopMsg(string msg)
        {
            var existing = _pnlDetail.Controls.Find("lblShopMsg", false).FirstOrDefault() as Label;
            if (existing != null) { existing.Text = msg; return; }
            _pnlDetail.Controls.Add(new Label
            {
                Name = "lblShopMsg", Text = msg,
                Location = new Point(20, UiFit.DesignHeightOf(_pnlDetail) - 40),
                Size = new Size(UiFit.DesignWidthOf(_pnlDetail) - 40, 30),
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = UITheme.COL_GOLD_LIGHT, BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
            });
        }

        private void ResetDetailPanel()
        {
            UiFit.ClearAndDispose(_pnlDetail);
            _pnlDetail.Controls.Add(UITheme.MakeLabel("Click an item\nto view details", 0, 20, UiFit.DesignWidthOf(_pnlDetail), 120,
                new Font("Segoe UI", 14f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopCenter));
        }
    }
}
