using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Procedurally generates a single piece of gear based on player level, class,
    /// and the full ruleset governing rarity, material, slot, stats, gems, and armor.
    /// </summary>
    public class LootGenerator
    {
        // ── Constants ────────────────────────────────────────────────────

        private static readonly string[] GearSlots =
            { "Helm", "Chest", "Pants", "Gloves", "Boots", "Weapon", "Ring" };

        private static readonly string[] Materials =
            { "Cloth", "Leather", "Chainmail", "Plate" };

        private static readonly string[] Rarities =
            { "Common", "Uncommon", "Rare", "Epic", "Legendary" };

        // Rarity weights out of 10000 (to handle the 0.05% legendary)
        private static readonly int[] RarityWeights =
            { 7500, 1500, 800, 195, 5 };

        // Stats that can appear on gear (excludes MaxHP, Mana, SpellPower, AttackPower, HitRating)
        private static readonly string[] GearStats =
            { "Intellect", "Strength", "Dexterity", "Dodge", "Crit", "Block",
              "Haste", "Versatility", "Mastery", "Stamina", "Spirit", "Armor", "Leech" };

        // Armor bonus per level by material: Cloth +1, Leather +2, Chainmail +4, Plate +6
        private static readonly Dictionary<string, int> ArmorPerLevel = new Dictionary<string, int>
        {
            { "Cloth",     1 },
            { "Leather",   2 },
            { "Chainmail", 4 },
            { "Plate",     6 }
        };

        // Preferred material per class (used for weighting, not locking)
        private static readonly Dictionary<string, string> ClassMaterial = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Mage",    "Cloth" },
            { "Priest",  "Cloth" },
            { "Warlock", "Cloth" },
            { "Rogue",   "Leather" },
            { "Monk",    "Leather" },
            { "Shaman",  "Chainmail" },
            { "Hunter",  "Chainmail" },
            { "Paladin", "Plate" },
            { "Warrior", "Plate" }
        };

        // Weapon types per class
        private static readonly Dictionary<string, string[]> ClassWeapons = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "Mage",    new[] { "Staff" } },
            { "Priest",  new[] { "Staff" } },
            { "Warlock", new[] { "Staff" } },
            { "Hunter",  new[] { "Bow", "Gun" } },
            { "Rogue",   new[] { "Dagger" } },
            { "Shaman",  new[] { "Mace" } },
            { "Warrior", new[] { "Two-Handed Axe", "Sword and Shield" } },
            { "Paladin", new[] { "Sword and Shield", "Two-Handed Sword" } },
            { "Monk",    new[] { "Polearm" } }
        };

        // ── Stat weight table per class ─────────────────────────────────
        // Order matches GearStats: Int, Str, Dex, Dodge, Crit, Block, Haste, Vers, Mastery, Stam, Spirit, Armor, Leech
        private static readonly Dictionary<string, int[]> ClassStatWeights = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase)
        {
            //                               Int Str Dex Ddg Crt Blk Hst Vrs Mst Stm Spr Arm Lee
            { "Warrior", new[] {               0,  4,  1,  2,  1,  4,  1,  3,  1, 10,  2,  4,  2 } },
            { "Mage",    new[] {               5,  1,  1,  1,  3,  5,  1,  1,  1,  2,  1,  1,  1 } },
            { "Rogue",   new[] {               1,  1,  5,  5,  5,  1,  4,  2,  1,  5,  1,  2,  3 } },
            { "Monk",    new[] {               1,  1,  4,  1,  2,  2,  5,  3,  2,  6,  4,  2,  3 } },
            { "Priest",  new[] {               4,  1,  1,  1,  2,  2,  2,  3,  1,  5,  5,  2,  1 } },
            { "Shaman",  new[] {               3,  3,  3,  1,  3,  2,  2,  5,  3,  6,  2,  3,  2 } },
            { "Hunter",  new[] {               1,  2,  5,  1,  3,  2,  3,  3,  5,  5,  2,  3,  2 } },
            { "Warlock", new[] {               4,  1,  1,  1,  1,  3,  2,  1,  4,  4,  1,  2,  3 } },
            { "Paladin", new[] {               3,  5,  1,  1,  1,  3,  1,  1,  2, 12,  3,  3,  2 } }
        };

        // Material-to-class mapping for stat weight blending
        private static readonly Dictionary<string, string[]> MaterialClasses = new Dictionary<string, string[]>
        {
            { "Cloth",     new[] { "Mage", "Priest", "Warlock" } },
            { "Leather",   new[] { "Rogue", "Monk" } },
            { "Chainmail", new[] { "Shaman", "Hunter" } },
            { "Plate",     new[] { "Paladin", "Warrior" } }
        };

        private readonly Random _rng;
        private int _idCounter;

        public LootGenerator(Random rng = null)
        {
            DebugLogger.Log();
            _rng = rng ?? new Random();
        }

        // ── Public API ──────────────────────────────────────────────────

        /// <summary>
        /// Generates a single piece of random gear for the given player.
        /// </summary>
        /// <param name="player">The character receiving the loot (used for level and class).</param>
        /// <returns>A fully populated GearItem.</returns>
        public GearItem Generate(Character player)
        {
            DebugLogger.Log();

            // Step 1 — Determine gear level tier
            int gearLevel = DetermineGearLevel(player.Level);

            // Step 2 — Roll rarity
            string rarity = RollRarity();
            int rarityTier = Array.IndexOf(Rarities, rarity) + 1;

            // Step 3 — Roll material
            string material = RollMaterial(player.ClassType);

            // Step 4 — Roll gear slot
            string slot = GearSlots[_rng.Next(GearSlots.Length)];

            // Step 5 — Weapon handling
            bool isWeapon = slot == "Weapon";
            string weaponType = null;
            List<string> allowedClasses = null;

            if (isWeapon)
            {
                var weapons = GetClassWeapons(player.ClassType);
                weaponType = weapons[_rng.Next(weapons.Length)];
                allowedClasses = new List<string> { player.ClassType };
            }

            // Step 6 — Base armor
            int armor = CalculateBaseArmor(gearLevel, material);

            // Step 7 — Roll stats based on rarity
            var stats = RollStats(rarity, gearLevel, material, player.ClassType);

            // Step 8 — Gem slots (chained 12% rolls, max 4)
            int gemSlots = RollGemSlots();

            // Step 9 — Build the item name
            string itemName = BuildItemName(rarity, gearLevel, material, slot, weaponType);

            // Step 10 — Assemble GearItem
            _idCounter++;
            var gear = new GearItem
            {
                ItemId         = $"GEN-{_idCounter:D5}",
                ItemName       = itemName,
                Slot           = isWeapon ? "Weapon" : slot,
                LevelRequired  = gearLevel,
                LevelBracket   = $"{TierFloor(gearLevel)}–{gearLevel}",
                Rarity         = rarity,
                RarityTier     = rarityTier,
                Armor          = armor,
                Stats          = stats,
                Archetype      = player.ClassType,
                Source          = "Drop",
                IsWeapon       = isWeapon,
                WeaponType     = weaponType,
                AllowedClasses = allowedClasses,
                Material       = material,
                GemSlots       = gemSlots
            };

            return gear;
        }

        // ── Step implementations ────────────────────────────────────────

        /// <summary>
        /// Determines the gear level tier.
        /// 90% chance for the tier at or below the player, 10% for the tier above.
        /// </summary>
        private int DetermineGearLevel(int playerLevel)
        {
            DebugLogger.Log();
            int lowerTier = (playerLevel / 5) * 5;
            if (lowerTier < 5) lowerTier = 5;

            int upperTier = lowerTier + 5;
            if (upperTier > 50) upperTier = 50;

            // 10% chance for upper tier
            if (_rng.Next(100) < 10 && upperTier <= 50)
                return upperTier;

            return lowerTier;
        }

        /// <summary>
        /// Rolls rarity using the defined weights (out of 10000).
        /// </summary>
        private string RollRarity()
        {
            DebugLogger.Log();
            return WeightedPick(Rarities, RarityWeights);
        }

        /// <summary>
        /// Rolls material type. 60% chance for the class-preferred material,
        /// remaining 40% split evenly among the other three.
        /// </summary>
        private string RollMaterial(string classType)
        {
            DebugLogger.Log();
            string preferred = "Cloth";
            if (classType != null && ClassMaterial.ContainsKey(classType))
                preferred = ClassMaterial[classType];

            // 60% chance for preferred material
            if (_rng.Next(100) < 60)
                return preferred;

            // 40% split among other materials
            var others = Materials.Where(m => m != preferred).ToArray();
            return others[_rng.Next(others.Length)];
        }

        /// <summary>
        /// Calculates base armor value: level * material multiplier.
        /// Cloth = level+1/level, Leather = level+2/level, etc.
        /// Formula: level + (armorBonus * level) simplified to level * (1 + bonus) / ...
        /// Actually per the spec: Cloth = +1 per level, so level 35 cloth = 35 armor.
        /// Leather = +2 per level, so level 20 leather = 20 + 2 = 22.
        /// The formula is: gearLevel + (armorBonus - 1) * ... no.
        /// Re-reading spec: "cloth +1 of the level" means level * 1 = 35.
        /// "leather +2 of the level" means level 20 = 20+2 = 22. So it's gearLevel + armorBonus.
        /// Wait: level 15 plate = 21 = 15 + 6. Yes, gearLevel + armorBonus.
        /// </summary>
        private int CalculateBaseArmor(int gearLevel, string material)
        {
            DebugLogger.Log();
            int bonus = ArmorPerLevel.ContainsKey(material) ? ArmorPerLevel[material] : 1;
            return gearLevel + bonus;
        }

        /// <summary>
        /// Rolls stats for the gear based on rarity, level, material, and class weights.
        /// </summary>
        private List<StatEntry> RollStats(string rarity, int gearLevel, string material, string classType)
        {
            DebugLogger.Log();
            int statCount = GetStatCount(rarity);

            if (statCount == 0)
                return new List<StatEntry>();

            // Get combined weights for this material's typical classes
            int[] weights = GetMaterialStatWeights(material, classType);

            // Pick unique stats weighted by the class/material profile
            var chosenStats = new List<string>();
            var availableIndices = Enumerable.Range(0, GearStats.Length).ToList();

            for (int i = 0; i < statCount && availableIndices.Count > 0; i++)
            {
                int[] currentWeights = availableIndices.Select(idx => weights[idx]).ToArray();
                string[] currentStats = availableIndices.Select(idx => GearStats[idx]).ToArray();

                string picked = WeightedPick(currentStats, currentWeights);
                chosenStats.Add(picked);
                availableIndices.RemoveAt(Array.IndexOf(currentStats, picked));
            }

            // Roll values for each stat
            bool isLegendary = rarity == "Legendary";
            var stats = new List<StatEntry>();

            foreach (string stat in chosenStats)
            {
                int baseValue = RollStatValue(gearLevel);
                if (isLegendary)
                    baseValue += _rng.Next(3, 10); // +3 to +9 legendary bonus

                stats.Add(new StatEntry { Stat = stat, Value = baseValue });
            }

            return stats;
        }

        /// <summary>
        /// Determines how many stats appear based on rarity, including bonus rolls.
        /// Common: 0 (armor only). Uncommon: 50% chance for 0, else 1 + 30% for 2nd.
        /// Rare: 2 + 20% for 3rd. Epic: 3 + 20% for 4th. Legendary: 4 + 10% for 5th.
        /// </summary>
        private int GetStatCount(string rarity)
        {
            DebugLogger.Log();
            switch (rarity)
            {
                case "Common":
                    return 0;

                case "Uncommon":
                    // 50% chance to have nothing but armor
                    if (_rng.Next(100) < 50)
                        return 0;
                    // 1 guaranteed, 30% for a 2nd
                    return 1 + (_rng.Next(100) < 30 ? 1 : 0);

                case "Rare":
                    return 2 + (_rng.Next(100) < 20 ? 1 : 0);

                case "Epic":
                    return 3 + (_rng.Next(100) < 20 ? 1 : 0);

                case "Legendary":
                    return 4 + (_rng.Next(100) < 10 ? 1 : 0);

                default:
                    return 0;
            }
        }

        /// <summary>
        /// Rolls a stat value in the range [gearLevel - 2, gearLevel + 2].
        /// </summary>
        private int RollStatValue(int gearLevel)
        {
            DebugLogger.Log();
            int min = Math.Max(1, gearLevel - 2);
            int max = gearLevel + 2;
            return _rng.Next(min, max + 1);
        }

        /// <summary>
        /// Rolls gem slots with chained 12% probability. Max 4.
        /// </summary>
        private int RollGemSlots()
        {
            DebugLogger.Log();
            int gems = 0;
            for (int i = 0; i < 4; i++)
            {
                if (_rng.Next(100) < 12)
                    gems++;
                else
                    break; // chain breaks on first failure
            }
            return gems;
        }

        /// <summary>
        /// Builds a descriptive item name.
        /// Example: "Epic Plate Helm" or "Legendary Chainmail Boots"
        /// </summary>
        private string BuildItemName(string rarity, int gearLevel, string material, string slot, string weaponType)
        {
            DebugLogger.Log();
            if (slot == "Weapon" && weaponType != null)
                return $"{rarity} {weaponType}";

            if (slot == "Ring")
                return $"{rarity} Ring";

            return $"{rarity} {material} {slot}";
        }

        // ── Helpers ─────────────────────────────────────────────────────

        /// <summary>
        /// Returns the class weapon types, falling back to a generic sword.
        /// </summary>
        private string[] GetClassWeapons(string classType)
        {
            DebugLogger.Log();
            if (classType != null && ClassWeapons.ContainsKey(classType))
                return ClassWeapons[classType];
            return new[] { "Sword" };
        }

        /// <summary>
        /// Returns blended stat weights for a material type.
        /// If the player's class matches this material, uses that class's weights.
        /// Otherwise averages the weights of all classes that use this material.
        /// </summary>
        private int[] GetMaterialStatWeights(string material, string classType)
        {
            DebugLogger.Log();
            // If the player's class has weights, use them directly
            if (classType != null && ClassStatWeights.ContainsKey(classType))
                return ClassStatWeights[classType];

            // Fallback: average across classes that use this material
            if (MaterialClasses.ContainsKey(material))
            {
                var classes = MaterialClasses[material];
                int[] blended = new int[GearStats.Length];
                foreach (var cls in classes)
                {
                    if (ClassStatWeights.ContainsKey(cls))
                    {
                        int[] w = ClassStatWeights[cls];
                        for (int i = 0; i < blended.Length; i++)
                            blended[i] += w[i];
                    }
                }
                // Ensure no zero weights (minimum 1 for every stat)
                for (int i = 0; i < blended.Length; i++)
                    blended[i] = Math.Max(1, blended[i]);

                return blended;
            }

            // Ultimate fallback: uniform weights
            return Enumerable.Repeat(1, GearStats.Length).ToArray();
        }

        /// <summary>
        /// Weighted random selection from parallel arrays.
        /// </summary>
        private string WeightedPick(string[] options, int[] weights)
        {
            DebugLogger.Log();
            int total = 0;
            foreach (int w in weights) total += w;
            if (total <= 0) return options[0];

            int roll = _rng.Next(total);
            int acc = 0;
            for (int i = 0; i < options.Length; i++)
            {
                acc += weights[i];
                if (roll < acc) return options[i];
            }
            return options[options.Length - 1];
        }

        /// <summary>
        /// Returns the floor of the 5-level tier bracket.
        /// </summary>
        private int TierFloor(int gearLevel)
        {
            int floor = ((gearLevel - 1) / 5) * 5 + 1;
            return Math.Max(1, floor);
        }
    }
}
