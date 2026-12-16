using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>What sort of thing an item is. The hero screen uses it to pick icons and filters.</summary>
    public enum ItemKind
    {
        Armor,
        Weapon,
        Jewelry,
        Potion,
        Material,
        Other
    }

    /// <summary>One entry of Data/items.json: a potion or a crafting material.</summary>
    public class ItemDefinition
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public ItemKind Kind { get; set; } = ItemKind.Other;
        public string Rarity { get; set; } = "Common";
        /// <summary>Picture name in godot/assets/Items/ (no ".png").</summary>
        public string Icon { get; set; } = ItemCatalog.UnknownIcon;
        public string Description { get; set; } = string.Empty;
        /// <summary>True = listed for later (crafting, boss drops), not in the game yet.</summary>
        public bool Planned { get; set; }

        // Potions only
        public int Heal { get; set; }
        public int Mana { get; set; }
        public int BuyPrice { get; set; }
        public int SellPrice { get; set; }
        public int MinLevel { get; set; }
        public int MaxStack { get; set; } = 20;
    }

    /// <summary>Shape of Data/items.json.</summary>
    public class ItemCatalogFile
    {
        /// <summary>"Slot|Material" or "Weapon|WeaponType" (or just "Slot") to an icon name.</summary>
        public Dictionary<string, string> GearIcons { get; set; } = new();
        public List<ItemDefinition> Items { get; set; } = new();
    }

    /// <summary>
    /// How an item looks in the bag: its icon, rarity, kind, armor type and stack count.
    /// Works for gear, potions and materials, so a screen can draw any of them the same way.
    /// </summary>
    public sealed record ItemLook(
        string Name,
        string Icon,
        ItemKind Kind,
        string Rarity,
        string? ArmorType,   // "Cloth", "Leather", "Mail" or "Plate"; null for weapons, rings, potions, materials
        int Count);

    /// <summary>
    /// Every item that is not random gear (potions, materials), loaded from Data/items.json,
    /// plus which icon each kind of gear uses. Add a new material or potion by adding an entry to that file.
    /// </summary>
    public static class ItemCatalog
    {
        public const string UnknownIcon = "unknown";

        private static ItemCatalogFile _file = new();
        private static Dictionary<string, ItemDefinition> _byName = new(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _gearIcons = new(StringComparer.OrdinalIgnoreCase);

        public static bool IsLoaded { get; private set; }
        public static IReadOnlyList<ItemDefinition> Items => _file.Items;
        public static IEnumerable<ItemDefinition> Potions => _file.Items.Where(i => i.Kind == ItemKind.Potion && !i.Planned);
        public static IEnumerable<ItemDefinition> Materials => _file.Items.Where(i => i.Kind == ItemKind.Material);
        public static IReadOnlyDictionary<string, string> GearIcons => _gearIcons;

        public static void Load(string filePath)
        {
            try
            {
                var file = JsonConvert.DeserializeObject<ItemCatalogFile>(File.ReadAllText(filePath)) ?? new ItemCatalogFile();
                Use(file);
                Console.WriteLine($"[ItemCatalog] Loaded {file.Items.Count} items.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ItemCatalog] Failed to load {filePath}: {ex.Message}");
            }
        }

        /// <summary>Uses already-parsed data (handy for tests).</summary>
        public static void Use(ItemCatalogFile file)
        {
            _file = file;
            _byName = new Dictionary<string, ItemDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in file.Items)
            {
                if (!string.IsNullOrWhiteSpace(item.Name)) _byName[item.Name] = item;
                if (!string.IsNullOrWhiteSpace(item.Id)) _byName[item.Id] = item;
            }
            _gearIcons = new Dictionary<string, string>(file.GearIcons, StringComparer.OrdinalIgnoreCase);
            IsLoaded = true;
        }

        /// <summary>The item with this name or id, or null.</summary>
        public static ItemDefinition? Find(string? nameOrId)
            => nameOrId != null && _byName.TryGetValue(nameOrId, out var d) ? d : null;

        /// <summary>Armor type for showing to the player: the game's "Chainmail" is shown as "Mail".</summary>
        public static string? ArmorTypeOf(GearItem gear)
        {
            if (gear.IsWeapon || IsJewelry(gear.Slot) || string.IsNullOrWhiteSpace(gear.Material)) return null;
            return string.Equals(gear.Material, "Chainmail", StringComparison.OrdinalIgnoreCase) ? "Mail" : gear.Material;
        }

        public static bool IsJewelry(string? slot)
            => string.Equals(slot, "Ring", StringComparison.OrdinalIgnoreCase)
            || string.Equals(slot, "Neck", StringComparison.OrdinalIgnoreCase);

        /// <summary>The icon for a piece of gear: by slot and armor type, or by weapon type.</summary>
        public static string GearIcon(GearItem gear)
        {
            string slot = gear.IsWeapon ? "Weapon" : gear.Slot ?? "";
            string detail = gear.IsWeapon ? gear.WeaponType ?? "" : gear.Material ?? "";
            if (_gearIcons.TryGetValue($"{slot}|{detail}", out var icon)) return icon;
            if (_gearIcons.TryGetValue(slot, out icon)) return icon;
            return UnknownIcon;
        }

        /// <summary>How a bag item looks. <paramref name="item"/> is a GearItem or ConsumableItem.</summary>
        public static ItemLook LookOf(object item) => item switch
        {
            GearItem g => new ItemLook(
                g.ItemName, GearIcon(g),
                g.IsWeapon ? ItemKind.Weapon : IsJewelry(g.Slot) ? ItemKind.Jewelry : ItemKind.Armor,
                string.IsNullOrWhiteSpace(g.Rarity) ? "Common" : g.Rarity, ArmorTypeOf(g), 1),
            ConsumableItem c => PotionLook(c),
            _ => new ItemLook(item?.ToString() ?? "", UnknownIcon, ItemKind.Other, "Common", null, 1),
        };

        /// <summary>How a crafting material looks (materials live in Character.Materials, not the bag).</summary>
        public static ItemLook MaterialLook(string name, int count)
        {
            var d = Find(name);
            return new ItemLook(d?.Name ?? name, d?.Icon ?? UnknownIcon, ItemKind.Material, d?.Rarity ?? "Common", null, count);
        }

        private static ItemLook PotionLook(ConsumableItem c)
        {
            var d = Find(c.ItemName);
            string icon = d?.Icon ?? (c.ItemType == ConsumableType.ManaPotion ? "potion-mana" : "potion-health");
            return new ItemLook(c.ItemName, icon, ItemKind.Potion, d?.Rarity ?? "Common", null, c.StackCount);
        }

        /// <summary>A fresh potion made from its catalog entry (null if the entry is not a potion).</summary>
        public static ConsumableItem? MakePotion(ItemDefinition d)
        {
            if (d.Kind != ItemKind.Potion) return null;
            return new ConsumableItem
            {
                ItemName = d.Name,
                Description = d.Description,
                ItemType = d.Mana > 0 && d.Heal == 0 ? ConsumableType.ManaPotion : ConsumableType.HealthPotion,
                HealAmount = d.Heal,
                ManaAmount = d.Mana,
                BuyPrice = d.BuyPrice,
                SellPrice = d.SellPrice,
                MaxStack = d.MaxStack,
                MinPlayerLevel = d.MinLevel,
            };
        }
    }
}
