using System;
using System.Collections.Generic;
using Newtonsoft.Json;
// Character lives in the parent namespace; bring it in explicitly

namespace AdventureRogueLikeForm.Logic
{
    // All gear is made by LootGenerator. (The old hand-made Gear.json was removed in Phase 6D.)
    // Distinct from the legacy Gear class (Item.cs) which handles CSV-loaded items.
    public class StatEntry
    {
        [JsonProperty("stat")]
        public string Stat { get; set; } = default!;

        [JsonProperty("value")]
        public int? Value { get; set; }
    }

    public class GearItem
    {
        [JsonProperty("itemId")]
        public string ItemId { get; set; } = default!;

        [JsonProperty("itemName")]
        public string ItemName { get; set; } = default!;

        [JsonProperty("slot")]
        public string Slot { get; set; } = default!;

        [JsonProperty("levelRequired")]
        public int LevelRequired { get; set; }

        [JsonProperty("levelBracket")]
        public string LevelBracket { get; set; } = default!;

        [JsonProperty("rarity")]
        public string Rarity { get; set; } = default!;

        [JsonProperty("rarityTier")]
        public int RarityTier { get; set; }

        [JsonProperty("armor")]
        public int Armor { get; set; }

        [JsonProperty("stats")]
        public List<StatEntry> Stats { get; set; } = new List<StatEntry>();

        [JsonProperty("archetype")]
        public string Archetype { get; set; } = default!;

        [JsonProperty("source")]
        public string Source { get; set; } = default!;

        [JsonProperty("isWeapon")]
        public bool IsWeapon { get; set; }

        [JsonProperty("weaponType")]
        public string WeaponType { get; set; } = default!;

        [JsonProperty("allowedClasses")]
        public List<string> AllowedClasses { get; set; } = new List<string>();

        [JsonProperty("material")]
        public string Material { get; set; } = default!;

        [JsonProperty("gemSlots")]
        public int GemSlots { get; set; }

        // Runtime state — not in JSON
        public bool IsEquipped { get; set; }

        [JsonIgnore]
        public int BuyPrice { get; set; }

        [JsonIgnore]
        public int SellPrice { get; set; }

        [JsonIgnore]
        public bool IsSellable { get; set; } = true;

        // ── Material-tier restriction lookup ───────────────────────────────
        // Defines the highest material tier each class is permitted to equip.
        // Cloth=0, Leather=1, Chainmail=2, Plate=3.
        // Note: Druid (Leather tier) can be added here when the class is introduced.
        private static readonly Dictionary<string, int> ClassMaxMaterialTier =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { "Mage",    0 }, { "Priest",  0 }, { "Warlock", 0 },
                { "Rogue",   1 }, { "Monk",    1 },
                { "Hunter",  2 }, { "Shaman",  2 },
                { "Warrior", 3 }, { "Paladin", 3 }
            };

        private static readonly string[] MaterialTierOrder =
            { "Cloth", "Leather", "Chainmail", "Plate" };

        // ── Equip / Unequip ────────────────────────────────────────────────
        public bool CanEquip(Character player) => CannotEquipReason(player) == null;

        /// <summary>
        /// Why this player can't equip the item, in short plain words ("Can't wear Plate",
        /// "Needs level 5"), or null when they can. The class / armor type reason comes first,
        /// because leveling up won't fix it.
        /// </summary>
        public string? CannotEquipReason(Character player)
        {
            DebugLogger.Log();
            if (IsWeapon && AllowedClasses != null && AllowedClasses.Count > 0
                && !AllowedClasses.Contains(player.ClassType))
                return $"{player.ClassType ?? "Your class"} can't use this";

            // Material-tier restriction for non-weapon, non-ring armor pieces.
            // Rings and weapons bypass this check; all other slots are subject to it.
            if (!IsWeapon
                && !string.Equals(Slot, "Ring", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrEmpty(Material)
                && ClassMaxMaterialTier.TryGetValue(player.ClassType ?? "", out int maxTier))
            {
                int itemTier = Array.IndexOf(MaterialTierOrder, Material);
                if (itemTier > maxTier) return $"Can't wear {Material}";
            }

            if (LevelRequired > player.Level) return $"Needs level {LevelRequired}";
            return null;
        }

        public void Equip(Character player)
        {
            DebugLogger.Log();
            if (!CanEquip(player)) return;
            ApplyStats(player, +1);
            player.Armor += Armor;
            IsEquipped = true;
            player.UpdateCombatStats();
        }

        public void Unequip(Character player)
        {
            DebugLogger.Log();
            if (!IsEquipped) return;
            ApplyStats(player, -1);
            player.Armor -= Armor;
            IsEquipped = false;
            player.UpdateCombatStats();
        }

        private void ApplyStats(Character player, int sign)
        {
            DebugLogger.Log();
            if (Stats == null) return;
            foreach (var entry in Stats)
            {
                if (entry.Value == null) continue;
                int v = entry.Value.Value * sign;
                switch (entry.Stat?.ToLower())
                {
                    // ── Linear / resource stats (unchanged application) ───────────────
                    case "haste":         player.Haste            += v;  break;
                    case "speed":         player.Speed            += v;  break;
                    case "block":         player.Block            += v;  break;
                    case "stamina":
                    case "maxhp":         player.MaxHp            += v;  break;
                    case "mana":
                    case "maxmana":       player.MaxMana          += v;  break;
                    case "strength":      player.Strength         += v;  break;
                    case "intellect":     player.Intellect        += v;
                                          player.MaxMana          += v * 5; break;
                    case "agility":
                    case "dexterity":     player.Dexterity        += v;  break;
                    case "attack power":  player.BonusAttackPower += v;  break;
                    case "spell power":   player.BonusSpellPower  += v;  break;
                    case "spirit":        player.Spirit           += v;  break;
                    case "armor":
                    case "defense":       player.Armor            += v;  break;

                    // ── Conversion-based rating stats (raw rating, no multiplier) ─────
                    // Values for these stats are raw rating contributions.
                    // CombatStatScaler converts them to final percentages during combat.
                    case "crit":
                    case "crit chance":   player.CritRating       += v;  break;
                    case "crit power":    player.CritEffectRating += v;  break;
                    case "versatility":   player.Versatility      += v;  break;
                    case "mastery":       player.MasteryRating    += v;  break;
                    case "leech":         player.Leech            += v;  break;
                    case "dodge":         player.DodgeRating      += v;  break;
                    case "parry":         player.ParryRating      += v;  break;
                    case "hit":
                    case "hit rating":
                    case "hitrating":     player.HitRating        += v;  break;
                }
            }
        }

        public override string ToString()
        {
            DebugLogger.Log();
            return $"{ItemName} [{Rarity}] ({Slot}) LvReq {LevelRequired}";
        }
    }
}
