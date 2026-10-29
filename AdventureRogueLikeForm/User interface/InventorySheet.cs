using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// The inside of the Inventory window, in the same Ironforge look as the Character sheet:
    ///   • top left: a strip of your 7 equipped slots,
    ///   • below it: your backpack as a grid of item squares, like WoW's bags (potions show their stack),
    ///   • right: the item you picked, with its stats, how it compares, and Equip / Use / Delete.
    ///     With nothing picked it shows a summary of your bags, so it is never blank.
    ///
    /// Click an item to pick it. Right-click to equip, unequip or use it straight away.
    /// </summary>
    internal sealed class InventorySheet : DesignControl
    {
        public const int DesignW = 1660, DesignH = 830;

        /// <summary>Asks the screen to do something with an item: "equip", "unequip", "use" or "delete".</summary>
        public event Action<object, string>? ItemAction;

        private static readonly Font HeadFont  = UiFonts.Ui(24f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font NameFont  = UiFonts.Ui(30f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font SubFont   = new("Segoe UI", 17f, FontStyle.Italic, GraphicsUnit.Pixel);
        private static readonly Font RowFont   = new("Segoe UI", 18f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font BoldFont  = new("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font SmallFont = new("Segoe UI", 15f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font SlotFont  = new("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Color Cream    = Color.FromArgb(232, 220, 192);
        private static readonly Color Gain     = Color.FromArgb(80, 220, 100);
        private static readonly Color Loss     = Color.FromArgb(235, 90, 75);

        // Equipped strip: (slot name in the game data, label on screen).
        internal static readonly (string slot, string label)[] EquipSlots =
        {
            ("Helm", "Head"), ("Chest", "Chest"), ("Gloves", "Hands"), ("Pants", "Legs"),
            ("Boots", "Feet"), ("Ring", "Ring"), ("Weapon", "Weapon"),
        };

        private const int Left = 20, EquipTop = 54, EquipSize = 96, EquipStep = 116;
        private const int BagTop = 252, BagCols = 9, BagRows = 6, BagSize = 84, BagStep = 92;
        private static readonly Rectangle Detail = new(900, 10, 740, 716);
        private static int ButtonTop => Detail.Bottom - 84;

        private readonly ItemSlot[] _equipped;
        private readonly ItemSlot[] _bag;
        private readonly MmoButton _btnAction, _btnDelete;
        private readonly GameTooltip _tip = new(8000);
        private GameRun? _run;
        private object? _selected;

        public InventorySheet()
        {
            Size = new Size(DesignW, DesignH);

            _equipped = EquipSlots.Select((s, i) => new ItemSlot(this, new Point(Left + i * EquipStep, EquipTop), EquipSize, s.slot)).ToArray();
            _bag = Enumerable.Range(0, BagCols * BagRows)
                .Select(i => new ItemSlot(this, new Point(Left + (i % BagCols) * BagStep, BagTop + (i / BagCols) * BagStep), BagSize, null))
                .ToArray();
            foreach (var s in _equipped.Concat(_bag)) Controls.Add(s);

            _btnAction = MakeButton("Equip", Detail.X + 30, MmoButtonStyle.Red);
            _btnAction.Click += (s, e) => { if (_selected != null) ItemAction?.Invoke(_selected, ActionFor(_selected)); };
            _btnDelete = MakeButton("Delete", Detail.X + 30 + 250, MmoButtonStyle.Slate);
            _btnDelete.Click += (s, e) => { if (_selected != null) ItemAction?.Invoke(_selected, "delete"); };
            Controls.Add(_btnAction);
            Controls.Add(_btnDelete);
        }

        private static MmoButton MakeButton(string text, int x, MmoButtonStyle style) => new()
        {
            Text = text,
            Style = style,
            Font = UiFonts.Ui(17f),
            Location = new Point(x, ButtonTop),
            Size = new Size(230, 60),
            Visible = false,
        };

        /// <summary>Show this run's bags. The picked item stays picked if it is still there.</summary>
        public void SetRun(GameRun? run)
        {
            _run = run;
            var p = run?.Player;
            var worn = p?.EquippedGear ?? new List<GearItem>();

            foreach (var s in _equipped)
            {
                s.Item = worn.FirstOrDefault(g => string.Equals(g.Slot, s.SlotName, StringComparison.OrdinalIgnoreCase));
                SetTip(s, p);
            }

            var items = p == null ? new List<object>() : BagOrder(p);
            for (int i = 0; i < _bag.Length; i++)
            {
                _bag[i].Item = i < items.Count ? items[i] : null;
                SetTip(_bag[i], p);
            }

            bool stillThere = _selected != null && (worn.Contains(_selected as GearItem) || (p?.Bag.Contains(_selected) ?? false));
            if (!stillThere) _selected = null;
            UpdateButtons();
            Invalidate(true);
        }

        /// <summary>Gear first (by level, slot, rarity), then potions: the same order the old list used.</summary>
        internal static List<object> BagOrder(Character p)
            => p.Bag.OfType<GearItem>()
                .OrderBy(g => g.LevelRequired).ThenBy(g => g.Slot).ThenByDescending(g => g.RarityTier).ThenBy(g => g.ItemName)
                .Cast<object>()
                .Concat(p.Bag.OfType<ConsumableItem>().OrderBy(c => c.ItemName))
                .ToList();

        private void SetTip(ItemSlot s, Character? p)
        {
            string text = s.Item switch
            {
                GearItem g => ScreenHelpers.BuildItemTooltipText(g, g.IsEquipped ? null : p) + "\n────────\nClick to see it. Right-click to " + (g.IsEquipped ? "take it off." : "equip it."),
                ConsumableItem c => $"{c.DisplayName}\n{c.Description}\n────────\nClick to see it. Right-click to use it.",
                _ => s.SlotName != null ? $"{EquipSlots.First(e => e.slot == s.SlotName).label}\nNothing equipped." : "",
            };
            _tip.SetToolTip(s, text);
            _tip.SetTitleColor(s, ItemColor(s.Item));
        }

        internal void Pick(object? item)
        {
            if (item == null) return;
            _selected = ReferenceEquals(_selected, item) ? null : item;   // click again to put it back
            UpdateButtons();
            Invalidate(true);
        }

        internal void QuickAction(object? item)
        {
            if (item == null) return;
            _selected = item;
            ItemAction?.Invoke(item, ActionFor(item));
        }

        internal bool IsPicked(object? item) => item != null && ReferenceEquals(item, _selected);

        private string ActionFor(object item) => item switch
        {
            GearItem g when g.IsEquipped => "unequip",
            GearItem => "equip",
            _ => "use",
        };

        private void UpdateButtons()
        {
            var p = _run?.Player;
            _btnAction.Visible = _btnDelete.Visible = _selected != null && p != null;
            if (_selected == null || p == null) return;

            switch (_selected)
            {
                case GearItem g when g.IsEquipped:
                    _btnAction.Text = "Unequip"; _btnAction.Enabled = true;
                    _btnDelete.Visible = false;   // take it off first, so nothing you wear is deleted by accident
                    break;
                case GearItem g:
                    string? why = g.CannotEquipReason(p);
                    _btnAction.Text = why ?? "Equip";
                    _btnAction.Enabled = why == null;
                    break;
                default:
                    _btnAction.Text = "Use"; _btnAction.Enabled = true;
                    break;
            }
        }

        internal static Color ItemColor(object? item) => item switch
        {
            GearItem g => UITheme.RarityColor(g.Rarity),
            ConsumableItem c => c.ItemType == ConsumableType.HealthPotion ? UITheme.COL_HP_GREEN : UITheme.COL_MANA_BLUE,
            _ => UITheme.COL_TEXT_DIM,
        };

        internal static string IconFor(string? slot) => (slot ?? "").ToLowerInvariant() switch
        {
            "helm" => "helm",
            "chest" => "chest",
            "gloves" => "hand",
            "pants" => "legs",
            "boots" => "boot",
            "ring" => "ring",
            "weapon" => "sword",
            _ => "bag",
        };

        // ── Painting ────────────────────────────────────────────────────

        protected override void PaintDesign(Graphics g, int w, int h)
        {
            g.Clear(UITheme.COL_BG);
            UiArt.FillStone(g, new Rectangle(0, 0, w, h));
            var p = _run?.Player;
            if (p == null) return;

            Heading(g, "Equipped", Left, 0, EquipSlots.Length * EquipStep - (EquipStep - EquipSize), "");
            for (int i = 0; i < EquipSlots.Length; i++)
                TextRenderer.DrawText(g, EquipSlots[i].label.ToUpperInvariant(), SlotFont,
                    new Rectangle(Left + i * EquipStep - 10, EquipTop + EquipSize + 4, EquipSize + 20, 16),
                    UITheme.COL_TEXT_DIM, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);

            int bagW = BagCols * BagStep - (BagStep - BagSize);
            Heading(g, "Backpack", Left, BagTop - 54, bagW, $"{p.Bag.Count} / {p.InventorySize} slots");

            PaintDetail(g, p);
        }

        /// <summary>A gold-brown heading strip like the Character sheet's panels, with optional text on the right.</summary>
        private static void Heading(Graphics g, string title, int x, int y, int w, string right)
        {
            var head = new Rectangle(x, y, w, 44);
            using (var b = new LinearGradientBrush(head, Color.FromArgb(110, 82, 36), Color.FromArgb(0, 40, 30, 20), 0f)) g.FillRectangle(b, head);
            using (var line = new Pen(Color.FromArgb(120, MmoSkin.Gold), 1)) g.DrawLine(line, x, y, x + w, y);
            DrawShadowText(g, title, HeadFont, UiArt.WowYellow, new Rectangle(x + 14, y, w - 28, 44), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (right.Length > 0)
                TextRenderer.DrawText(g, right, SmallFont, new Rectangle(x, y, w - 14, 44), Cream,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void PaintDetail(Graphics g, Character p)
        {
            var r = Detail;
            using (var dark = new LinearGradientBrush(r, Color.FromArgb(16, 13, 10), Color.FromArgb(6, 5, 4), 90f)) g.FillRectangle(dark, r);
            MmoSkin.DrawFrame(g, r, Color.FromArgb(120, 100, 70), 2);

            var lines = _selected switch
            {
                GearItem gear => GearLines(gear, p),
                ConsumableItem c => PotionLines(c),
                _ => SummaryLines(p),
            };

            int x = r.X + 30, y = r.Y + 26, tw = r.Width - 60;
            foreach (var (text, font, color) in lines)
            {
                if (text == "─")
                {
                    using var pen = new Pen(Color.FromArgb(90, 72, 44));
                    g.DrawLine(pen, x, y + 8, x + tw, y + 8);
                    y += 18;
                    continue;
                }
                var size = TextRenderer.MeasureText(g, text, font, new Size(tw, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                if (font == NameFont) DrawShadowText(g, text, font, color, new Rectangle(x, y, tw, size.Height + 4), TextFormatFlags.Left | TextFormatFlags.WordBreak, 2);
                else TextRenderer.DrawText(g, text, font, new Rectangle(x, y, tw, size.Height + 2), color, TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                y += size.Height + (font == NameFont ? 10 : 6);
                if (y > ButtonTop - 20 && _selected != null) break;   // never draw under the buttons
            }
        }

        private static List<(string, Font, Color)> GearLines(GearItem item, Character p)
        {
            var color = UITheme.RarityColor(item.Rarity);
            string material = !item.IsWeapon && !string.IsNullOrEmpty(item.Material) ? $"  ·  {item.Material}" : "";
            var l = new List<(string, Font, Color)>
            {
                (item.ItemName, NameFont, color),
                ($"{item.Rarity}  ·  {item.Slot}{material}", SubFont, color),
                ($"Requires level {item.LevelRequired}", RowFont, item.LevelRequired > p.Level ? UITheme.COL_RED_LIGHT : UITheme.COL_TEXT_DIM),
            };
            string? why = item.CannotEquipReason(p);
            if (why != null && !why.StartsWith("Needs level")) l.Add((why, BoldFont, UITheme.COL_RED_LIGHT));
            l.Add(("─", RowFont, Cream));
            if (item.Armor > 0) l.Add(($"{item.Armor} Armor", BoldFont, Color.White));
            foreach (var s in item.Stats ?? new List<StatEntry>())
                if (!string.IsNullOrWhiteSpace(s.Stat)) l.Add(($"+{s.Value} {s.Stat}", BoldFont, Color.White));
            if (item.Armor == 0 && (item.Stats == null || item.Stats.Count == 0)) l.Add(("No stats", SubFont, UITheme.COL_TEXT_DIM));

            string extra = string.Join("  ·  ", new[] { item.Archetype, item.Source }.Where(x => !string.IsNullOrWhiteSpace(x)));
            if (extra.Length > 0) l.Add((extra, SubFont, UITheme.COL_TEXT_DIM));

            if (item.IsEquipped)
            {
                l.Add(("─", RowFont, Cream));
                l.Add(("You are wearing this.", SubFont, UITheme.COL_TEXT_DIM));
                return l;
            }

            var worn = GearCompare.EquippedInSlot(p, item);
            l.Add(("─", RowFont, Cream));
            l.Add((worn == null ? $"Your {item.Slot} slot is empty, so all of this is a gain." : $"Compared to your {worn.ItemName}:", RowFont, Cream));
            var changes = GearCompare.Changes(item, worn);
            if (changes.Count == 0) l.Add(("No change", RowFont, UITheme.COL_TEXT_DIM));
            foreach (var (stat, change) in changes)
                l.Add(($"{(change > 0 ? "+" : "")}{change} {stat}", BoldFont, change > 0 ? Gain : Loss));
            return l;
        }

        private static List<(string, Font, Color)> PotionLines(ConsumableItem c)
        {
            var color = ItemColor(c);
            var l = new List<(string, Font, Color)>
            {
                (c.ItemName, NameFont, color),
                (c.Description, SubFont, Cream),
                ("─", RowFont, Cream),
            };
            if (c.HealAmount > 0) l.Add(($"Heals {c.HealAmount} HP", BoldFont, UITheme.COL_HP_GREEN));
            if (c.ManaAmount > 0) l.Add(($"Restores {c.ManaAmount} mana", BoldFont, UITheme.COL_MANA_BLUE));
            l.Add(($"Stack: {c.StackCount} / {c.MaxStack}", RowFont, UITheme.COL_TEXT_DIM));
            l.Add(("You can also drink it during a fight.", SubFont, UITheme.COL_TEXT_DIM));
            return l;
        }

        private static List<(string, Font, Color)> SummaryLines(Character p)
        {
            int gear = p.Bag.OfType<GearItem>().Count();
            int potions = p.Bag.OfType<ConsumableItem>().Sum(c => c.StackCount);
            int upgrades = p.Bag.OfType<GearItem>().Count(g => g.CanEquip(p) && GearCompare.Changes(g, GearCompare.EquippedInSlot(p, g)).Sum(c => c.Change) > 0);
            var l = new List<(string, Font, Color)>
            {
                ("Your Bags", NameFont, UiArt.WowYellow),
                ("Click an item to see it here. Right-click to equip or use it.", SubFont, UITheme.COL_TEXT_DIM),
                ("─", RowFont, Cream),
                ($"Gold: {p.GoldCoins}", BoldFont, UiArt.WowYellow),
                ($"Backpack: {p.Bag.Count} of {p.InventorySize} slots used", RowFont, Cream),
                ($"Spare gear: {gear}", RowFont, Cream),
                ($"Potions: {potions}", RowFont, Cream),
            };
            if (upgrades > 0) l.Add(($"{upgrades} piece{(upgrades == 1 ? "" : "s")} of spare gear would add more stats than what you wear.", RowFont, Gain));

            var mats = (p.Materials ?? new Dictionary<string, int>()).Where(m => m.Value > 0).OrderBy(m => m.Key).ToList();
            l.Add(("─", RowFont, Cream));
            l.Add(("Crafting materials", BoldFont, Cream));
            if (mats.Count == 0) l.Add(("None yet. Enemies drop them.", SubFont, UITheme.COL_TEXT_DIM));
            foreach (var m in mats.Take(8)) l.Add(($"{m.Key} x{m.Value}", RowFont, Cream));
            if (mats.Count > 8) l.Add(($"and {mats.Count - 8} more", SubFont, UITheme.COL_TEXT_DIM));
            return l;
        }

        /// <summary>
        /// One item square: a beveled frame in the item's rarity colour with its icon, the stack size for potions,
        /// and a gold rim while hovered or picked. Empty squares are dim.
        /// </summary>
        private sealed class ItemSlot : DesignControl
        {
            private static readonly Font StackFont = new("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel);
            private readonly InventorySheet _sheet;
            private object? _item;
            private bool _hover;

            /// <summary>The equip slot this square shows (e.g. "Helm"), or null for a backpack square.</summary>
            public string? SlotName { get; }

            [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
            public object? Item
            {
                get => _item;
                set { _item = value; Cursor = value != null ? Cursors.Hand : Cursors.Default; Invalidate(); }
            }

            public ItemSlot(InventorySheet sheet, Point designSpot, int size, string? slotName)
            {
                _sheet = sheet;
                SlotName = slotName;
                Location = designSpot;
                Size = new Size(size, size);
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (_item == null) return;
                if (e.Button == MouseButtons.Right) _sheet.QuickAction(_item);
                else if (e.Button == MouseButtons.Left) { UIAudioHelper.PlayTooltipSound(); _sheet.Pick(_item); }
            }

            protected override void PaintDesign(Graphics g, int w, int h)
            {
                g.Clear(UITheme.COL_BG);
                UiArt.FillStone(g, new Rectangle(0, 0, w, h));
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var o = new Rectangle(0, 0, w - 1, h - 1);
                bool picked = _sheet.IsPicked(_item);
                var color = _item != null ? ItemColor(_item) : Color.FromArgb(80, 74, 64);

                using (var ink = new SolidBrush(MmoSkin.Ink)) { using var p = MmoSkin.Rounded(o, 6); g.FillPath(ink, p); }
                Color rimHi = picked || _hover ? MmoSkin.GoldHi : _item != null ? MmoSkin.Lighten(color, .4f) : Color.FromArgb(110, 102, 86);
                Color rimLo = picked || _hover ? MmoSkin.Gold : _item != null ? MmoSkin.Scale(color, .4f) : Color.FromArgb(40, 36, 28);
                using (var rim = new LinearGradientBrush(new Rectangle(0, -1, w, h + 2), rimHi, rimLo, 90f))
                { using var p = MmoSkin.Rounded(Rectangle.Inflate(o, -1, -1), 5); g.FillPath(rim, p); }

                var face = Rectangle.Inflate(o, picked ? -5 : -4, picked ? -5 : -4);
                using (var p = MmoSkin.Rounded(face, 4))
                using (var body = new PathGradientBrush(p)
                {
                    CenterPoint = new PointF(face.X + face.Width / 2f, face.Y + face.Height * .4f),
                    CenterColor = _item != null ? MmoSkin.Scale(color, .45f) : Color.FromArgb(26, 23, 20),
                    SurroundColors = new[] { Color.FromArgb(10, 8, 7) },
                    FocusScales = new PointF(.2f, .2f),
                })
                    g.FillPath(body, p);

                int icon = (int)(face.Width * .56f);
                var ir = new Rectangle(face.X + (face.Width - icon) / 2, face.Y + (face.Height - icon) / 2, icon, icon);
                switch (_item)
                {
                    case GearItem gear:
                        UiArt.DrawGlowingIcon(g, IconFor(gear.Slot), ir, MmoSkin.Lighten(color, .5f), color);
                        break;
                    case ConsumableItem c:
                        UiArt.DrawGlowingIcon(g, "potion", ir, MmoSkin.Lighten(color, .5f), color);
                        if (c.StackCount > 1)
                        {
                            var sr = new Rectangle(0, h - 26, w - 8, 22);
                            var shadow = sr; shadow.Offset(1, 1);
                            var flags = TextFormatFlags.Right | TextFormatFlags.NoPadding;
                            TextRenderer.DrawText(g, c.StackCount.ToString(), StackFont, shadow, Color.Black, flags);
                            TextRenderer.DrawText(g, c.StackCount.ToString(), StackFont, sr, Color.White, flags);
                        }
                        break;
                    default:
                        if (SlotName != null) UiArt.DrawIcon(g, IconFor(SlotName), ir, Color.FromArgb(90, 84, 72));
                        break;
                }
                g.SmoothingMode = SmoothingMode.None;
            }
        }
    }
}
