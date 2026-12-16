using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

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

        // Stats that can appear on gear (excludes MaxHP, Mana, SpellPower, AttackPower)
        private static readonly string[] GearStats =
            { "Intellect", "Strength", "Dexterity", "Dodge", "Crit", "Block",
              "Haste", "Versatility", "Mastery", "Stamina", "Spirit", "Armor", "Leech", "HitRating" };

        // Modern WoW stats we dropped for a Classic-style stat list. Old gear that has them
        // still loads, but they no longer do anything and no new gear rolls them.
        // Leech is also kept off new gear: it now comes only from classes, talents and
        // abilities that are built around it (Warlock), not from random loot.
        private static readonly HashSet<string> RetiredStats = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Versatility", "Mastery", "Leech" };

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
            { "Druid",   "Leather" },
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
            { "Monk",    new[] { "Polearm" } },
            { "Druid",   new[] { "Staff", "Mace" } }
        };

        // ── Stat weight table per class ─────────────────────────────────
        // Order matches GearStats: Int, Str, Dex, Dodge, Crit, Block, Haste, Vers, Mastery, Stam, Spirit, Armor, Leech, HitRat
        private static readonly Dictionary<string, int[]> ClassStatWeights = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase)
        {
            //                               Int Str Dex Ddg Crt Blk Hst Vrs Mst Stm Spr Arm Lee Hit
            { "Warrior", new[] {               0,  4,  1,  2,  1,  4,  1,  3,  1, 10,  2,  4,  2,  3 } },
            { "Mage",    new[] {               5,  1,  1,  1,  3,  5,  1,  1,  1,  2,  1,  1,  1,  1 } },
            { "Rogue",   new[] {               1,  1,  5,  5,  5,  1,  4,  2,  1,  5,  1,  2,  3,  4 } },
            { "Monk",    new[] {               1,  1,  4,  1,  2,  2,  5,  3,  2,  6,  4,  2,  3,  3 } },
            { "Druid",   new[] {               4,  1,  3,  2,  3,  1,  2,  2,  2,  6,  3,  3,  2,  2 } },
            { "Priest",  new[] {               4,  1,  1,  1,  2,  2,  2,  3,  1,  5,  5,  2,  1,  1 } },
            { "Shaman",  new[] {               3,  3,  3,  1,  3,  2,  2,  5,  3,  6,  2,  3,  2,  2 } },
            { "Hunter",  new[] {               1,  2,  5,  1,  3,  2,  3,  3,  5,  5,  2,  3,  2,  4 } },
            { "Warlock", new[] {               4,  1,  1,  1,  1,  3,  2,  1,  4,  4,  1,  2,  3,  1 } },
            { "Paladin", new[] {               3,  5,  1,  1,  1,  3,  1,  1,  2, 12,  3,  3,  2,  3 } }
        };

        // Material-to-class mapping for stat weight blending
        private static readonly Dictionary<string, string[]> MaterialClasses = new Dictionary<string, string[]>
        {
            { "Cloth",     new[] { "Mage", "Priest", "Warlock" } },
            { "Leather",   new[] { "Rogue", "Monk", "Druid" } },
            { "Chainmail", new[] { "Shaman", "Hunter" } },
            { "Plate",     new[] { "Paladin", "Warrior" } }
        };

        // ── ID encoding lookup arrays ─────────────────────────────────────
        // Index 0 = "None"/"Any" sentinel; real values start at 1.
        private static readonly string[] WeaponTypes =
            { "None", "Staff", "Bow", "Gun", "Dagger", "Mace",
              "Two-Handed Axe", "Sword and Shield", "Two-Handed Sword", "Polearm", "Sword" };

        private static readonly string[] ClassNames =
            { "Any", "Mage", "Priest", "Warlock", "Hunter", "Rogue",
              "Shaman", "Warrior", "Paladin", "Monk", "Druid" };   // one hex digit each in item ids (Druid = A)

        // ── Naming word lists ────────────────────────────────────────────

        private const uint PrefixSalt = 0xDEADBEEFu;
        private const uint BaseSalt   = 0xCAFEBABEu;
        private const uint SuffixSalt = 0x12345678u;

        private static readonly Dictionary<string, string[]> StatPrefixes = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "Intellect",   new[] { "Arcane", "Mystic", "Ethereal", "Spellbound", "Runic", "Astral" } },
            { "Strength",    new[] { "Iron", "Brutal", "Titan", "Warborn", "Forged", "Unyielding" } },
            { "Dexterity",   new[] { "Swift", "Nimble", "Keen", "Shadowdeft", "Fleet", "Viper" } },
            { "Dodge",       new[] { "Evasive", "Phantom", "Ghostly", "Windworn", "Fleeting", "Wraith" } },
            { "Crit",        new[] { "Razor", "Savage", "Deadly", "Lethal", "Keen-Edged", "Bloodthirst" } },
            { "Block",       new[] { "Stalwart", "Bulwark", "Rampart", "Immovable", "Bastion", "Fortified" } },
            { "Haste",       new[] { "Quickened", "Rushing", "Tempest", "Frenetic", "Accelerant", "Windchaser" } },
            { "Versatility", new[] { "Balanced", "Fluid", "Adaptive", "Resilient", "Tempered", "Composed" } },
            { "Mastery",     new[] { "Masterwork", "Artisan", "Refined", "Peerless", "Skilled", "Honed" } },
            { "Stamina",     new[] { "Enduring", "Ironhide", "Tenacious", "Resolute", "Steadfast", "Vitalborn" } },
            { "Spirit",      new[] { "Blessed", "Hallowed", "Serene", "Soulbound", "Sacred", "Radiant" } },
            { "Armor",       new[] { "Plated", "Reinforced", "Hardened", "Shielded", "Tempered", "Encased" } },
            { "Leech",       new[] { "Blooddrawn", "Siphoning", "Hungering", "Draining", "Vampiric", "Consuming" } },
        };

        private static readonly string[] FallbackPrefixes = { "Masterwork", "Artisan", "Refined", "Peerless", "Skilled", "Honed" };

        private static readonly Dictionary<string, string> MaterialAdjectives = new Dictionary<string, string>
        {
            { "Cloth",     "Tattered" },
            { "Leather",   "Worn" },
            { "Chainmail", "Rusted" },
            { "Plate",     "Dented" },
        };

        private static readonly Dictionary<string, string[]> ArmorBaseNames = new Dictionary<string, string[]>
        {
            { "Cloth|Helm",       new[] { "Silken Cowl", "Mage's Hood", "Gossamer Cap", "Spellweave Helm" } },
            { "Cloth|Chest",      new[] { "Robes of Power", "Spellweave Vestments", "Arcane Shroud", "Sorcerer's Robe" } },
            { "Cloth|Pants",      new[] { "Silk Leggings", "Arcane Breeches", "Spellthread Pants", "Mystic Trousers" } },
            { "Cloth|Gloves",     new[] { "Silken Handwraps", "Arcane Gloves", "Spellweave Mitts", "Gossamer Grips" } },
            { "Cloth|Boots",      new[] { "Silk Slippers", "Arcane Treads", "Spellthread Boots", "Gossamer Walkers" } },
            { "Leather|Helm",     new[] { "Shadowcap", "Tracker's Hood", "Supple Helm", "Stalker's Cowl" } },
            { "Leather|Chest",    new[] { "Rugged Jerkin", "Shadowweave Vest", "Rogue's Tunic", "Supple Hauberk" } },
            { "Leather|Pants",    new[] { "Supple Leggings", "Shadow Trousers", "Tracker's Breeches", "Rogue's Legguards" } },
            { "Leather|Gloves",   new[] { "Supple Grips", "Shadow Handwraps", "Tracker's Gloves", "Rogue's Gauntlets" } },
            { "Leather|Boots",    new[] { "Supple Treads", "Shadowstep Boots", "Tracker's Walkers", "Rogue's Boots" } },
            { "Chainmail|Helm",   new[] { "Linked Coif", "Chainweave Helm", "Ringmail Hood", "Hunter's Coif" } },
            { "Chainmail|Chest",  new[] { "Linked Hauberk", "Chainweave Vest", "Ringmail Coat", "Hunter's Mail" } },
            { "Chainmail|Pants",  new[] { "Linked Leggings", "Chainweave Breeches", "Ringmail Legguards", "Hunter's Chain Pants" } },
            { "Chainmail|Gloves", new[] { "Linked Gauntlets", "Chainweave Gloves", "Ringmail Grips", "Hunter's Handguards" } },
            { "Chainmail|Boots",  new[] { "Linked Sabatons", "Chainweave Treads", "Ringmail Boots", "Hunter's Stompers" } },
            { "Plate|Helm",       new[] { "Great Helm", "Visored Helm", "Warplate Visor", "Bulwark's Greathelm" } },
            { "Plate|Chest",      new[] { "Breastplate", "Warplate Chestguard", "Bulwark's Cuirass", "Sentinel's Chestplate" } },
            { "Plate|Pants",      new[] { "Greaves", "Warplate Legguards", "Bulwark's Cuisses", "Sentinel's Legplates" } },
            { "Plate|Gloves",     new[] { "Gauntlets", "Warplate Fists", "Bulwark's Grips", "Sentinel's Gauntlets" } },
            { "Plate|Boots",      new[] { "Warplate Sabatons", "Bulwark's Stompers", "Sentinel's Treads", "Ironshod Boots" } },
        };

        private static readonly Dictionary<string, string[]> WeaponBaseNames = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "Staff",            new[] { "Spellstaff", "Ancient Staff", "Runestaff", "Arcane Stave", "Sorcerer's Rod" } },
            { "Bow",              new[] { "Recurve Bow", "Longbow", "Huntsman's Bow", "Shadow Bow", "Greatbow" } },
            { "Gun",              new[] { "Flintlock Rifle", "Iron Musket", "Blunderbuss", "Hunter's Carbine", "Steam Pistol" } },
            { "Dagger",           new[] { "Shadow Fang", "Venomstrike", "Gutripper", "Twin Shiv", "Stiletto" } },
            { "Mace",             new[] { "Warmaul", "Smasher", "Thundermaul", "Runed Mace", "Stonecrusher" } },
            { "Two-Handed Axe",   new[] { "Cleaver", "Greataxe", "Warborn Axe", "Skullsplitter", "Iron Reaver" } },
            { "Sword and Shield", new[] { "Defender's Blade", "Sentinel's Sword", "Warshield Combo", "Knight's Longsword", "Guardian's Edge" } },
            { "Two-Handed Sword", new[] { "Greatsword", "Colossus Blade", "Warborn Claymore", "Titan's Edge", "Ironbreaker" } },
            { "Polearm",          new[] { "War Spear", "Halberd", "Monk's Longstaff", "Iron Glaive", "Phalanx Pike" } },
            { "Sword",            new[] { "Longsword", "Broadsword", "Iron Blade", "Soldier's Sword", "Combat Blade" } },
        };

        private static readonly string[] RingBaseNames = { "Band", "Signet", "Loop", "Seal", "Circle" };

        private static readonly Dictionary<string, string[]> RaritySuffixes = new Dictionary<string, string[]>
        {
            { "Uncommon",  new[] { "of the Wilds", "of the Earth", "of the Wind", "of the Path", "of the Wanderer" } },
            { "Rare",      new[] { "of Power", "of the Hunt", "of the Storm", "of the Depths", "of the Flame" } },
            { "Epic",      new[] { "of the Sorcerer", "of the Titan", "of the Ranger", "of the Shadow", "of the Sentinel" } },
            { "Legendary", new[] { "of the Ancients", "of the Eternal Flame", "of Endless Night", "of the Worldbreaker", "of Legend" } },
        };

        private readonly Random _rng;

        public LootGenerator(Random? rng = null)
        {
            DebugLogger.Log();
            _rng = rng ?? GameRandom.Create("Loot:Generator");
        }

        // ── Public API ──────────────────────────────────────────────────

        /// <summary>
        /// Generates a single piece of random gear for the given player.
        /// </summary>
        /// <param name="player">The character receiving the loot (used for level and class).</param>
        /// <param name="minimumRarity">If given (e.g. "Epic"), a lower roll is raised to this rarity.</param>
        /// <returns>A fully populated GearItem.</returns>
        public GearItem Generate(Character player, string? minimumRarity = null)
        {
            DebugLogger.Log();

            // Step 1 — Determine gear level tier
            int gearLevel = DetermineGearLevel(player.Level);

            // Step 2 — Roll rarity
            string rarity = RollRarity();

            // Early-game cap: levels 1–4 drop Common or Uncommon only
            if (gearLevel < 5)
                rarity = CapRarityToUncommon(rarity);

            if (minimumRarity != null && Array.IndexOf(Rarities, minimumRarity) > Array.IndexOf(Rarities, rarity))
                rarity = minimumRarity;

            int rarityTier = Array.IndexOf(Rarities, rarity) + 1;

            // Step 3 — Roll material
            string material = RollMaterial(player.ClassType);

            // Step 4 — Roll gear slot
            string slot = GearSlots[_rng.Next(GearSlots.Length)];

            // Step 5 — Weapon handling
            bool isWeapon = slot == "Weapon";
            string? weaponType = null;
            List<string>? allowedClasses = null;

            if (isWeapon)
            {
                if (_rng.Next(100) < 75)
                {
                    var weapons = GetClassWeapons(player.ClassType);
                    weaponType = weapons[_rng.Next(weapons.Length)];
                    allowedClasses = new List<string> { player.ClassType };
                }
                else
                {
                    var allWeapons = ClassWeapons.Values.SelectMany(w => w).Distinct().ToArray();
                    weaponType = allWeapons[_rng.Next(allWeapons.Length)];
                    allowedClasses = null;
                }
            }

            // Step 6 — Base armor (weapons and rings get no armor)
            bool isRing = slot == "Ring";
            int armor = (isWeapon || isRing) ? 0 : CalculateBaseArmor(gearLevel, material);

            // Step 7 — Roll stats based on rarity (weapons and rings get better stat chances)
            var stats = RollStats(rarity, gearLevel, material, player.ClassType, isWeapon || isRing, isRing);

            // Step 8 — Gem slots (chained 12% rolls, max 4)
            int gemSlots = RollGemSlots();

            // Step 9 — Build the item name
            string itemName = BuildItemName(rarity, gearLevel, material, slot, weaponType, stats, gemSlots);

            // Step 10 — Assemble GearItem
            string itemId = BuildItemId(gearLevel, rarity, material, slot, weaponType, allowedClasses, gemSlots, stats);
            var gear = new GearItem
            {
                ItemId         = itemId,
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
            if (playerLevel < 5) return Math.Max(1, playerLevel);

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
        /// Clamps rarity to Uncommon for early-game gear (gear levels 1–4).
        /// Rare, Epic, and Legendary rolls are demoted to Uncommon.
        /// </summary>
        private string CapRarityToUncommon(string rarity)
        {
            int tier = Array.IndexOf(Rarities, rarity);
            // Index: 0=Common, 1=Uncommon, 2=Rare, 3=Epic, 4=Legendary
            return tier > 1 ? "Uncommon" : rarity;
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
            return (gearLevel + bonus) * 2;
        }

        /// <summary>
        /// Rolls stats for the gear based on rarity, level, material, and class weights.
        /// Rings use weapon-style stat counts and never receive the "Armor" stat.
        /// </summary>
        private List<StatEntry> RollStats(string rarity, int gearLevel, string material, string classType, bool isWeapon = false, bool isRing = false)
        {
            DebugLogger.Log();
            int statCount = GetStatCount(rarity, isWeapon);

            if (statCount == 0)
                return new List<StatEntry>();

            // Get combined weights for this material's typical classes
            int[] weights = GetMaterialStatWeights(material, classType);

            // Pick unique stats weighted by the class/material profile.
            // Rings exclude "Armor" (index 11 in GearStats) since they carry no armor value.
            var chosenStats = new List<string>();
            int armorStatIndex = Array.IndexOf(GearStats, "Armor");
            var availableIndices = Enumerable.Range(0, GearStats.Length)
                .Where(i => !isRing || i != armorStatIndex)
                .ToList();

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
                    baseValue += _rng.Next(6, 19); // +6 to +18 legendary bonus (doubled)

                stats.Add(new StatEntry { Stat = stat, Value = baseValue });
            }

            return stats;
        }

        /// <summary>
        /// Determines how many stats appear based on rarity, including bonus rolls.
        /// Weapons get better stat chances than armor pieces.
        ///
        /// Armor: Common: 0. Uncommon: 50% for 0, else 1 + 30% for 2nd.
        /// Weapons: Common: 75% for 1. Uncommon: 1 guaranteed + 20% for 2nd.
        /// Both: Rare: 2 + 20% for 3rd. Epic: 3 + 20% for 4th. Legendary: 4 + 10% for 5th.
        /// </summary>
        private int GetStatCount(string rarity, bool isWeapon = false)
        {
            DebugLogger.Log();
            switch (rarity)
            {
                case "Common":
                    if (isWeapon)
                        return _rng.Next(100) < 75 ? 1 : 0;
                    return 0;

                case "Uncommon":
                    if (isWeapon)
                        return 1 + (_rng.Next(100) < 20 ? 1 : 0);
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
        /// Rolls a stat value in the range [gearLevel*2 - 4, gearLevel*2 + 4].
        /// Base values and variance are doubled for greater item variety.
        /// </summary>
        private int RollStatValue(int gearLevel)
        {
            DebugLogger.Log();
            int min = Math.Max(1, gearLevel * 2 - 4);
            int max = gearLevel * 2 + 4;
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
        /// Builds a unique, thematic item name deterministically from gear properties.
        /// Identical gear always produces the same name; any property difference yields a different name.
        /// </summary>
        private string BuildItemName(string rarity, int gearLevel, string material, string slot,
                                     string? weaponType, List<StatEntry> stats, int gemSlots)
        {
            return BuildItemNameStatic(rarity, gearLevel, material, slot, weaponType, stats, gemSlots);
        }

        /// <summary>
        /// Static version of BuildItemName for use by DecodeItemId.
        /// </summary>
        private static string BuildItemNameStatic(string rarity, int gearLevel, string material, string slot,
                                                  string? weaponType, List<StatEntry> stats, int gemSlots)
        {
            DebugLogger.Log();
            string fingerprint = BuildFingerprint(rarity, gearLevel, material, slot, weaponType, stats, gemSlots);
            string? dominantStat = GetDominantStat(stats);
            bool hasStats = dominantStat != null;

            // ── Weapon ──────────────────────────────────────────────────────
            if (slot == "Weapon" && weaponType != null)
            {
                string[] weaponList = WeaponBaseNames.ContainsKey(weaponType)
                    ? WeaponBaseNames[weaponType]
                    : WeaponBaseNames["Sword"];
                string weaponName = PickFromList(weaponList, fingerprint, BaseSalt);
                if (!hasStats)
                    return $"Crude {weaponName}";
                string prefix = PickPrefix(fingerprint, dominantStat);
                string suffix = PickSuffix(fingerprint, rarity);
                return string.IsNullOrEmpty(suffix) ? $"{prefix} {weaponName}" : $"{prefix} {weaponName} {suffix}";
            }

            // ── Ring ────────────────────────────────────────────────────────
            if (slot == "Ring")
            {
                string ringName = PickFromList(RingBaseNames, fingerprint, BaseSalt);
                if (!hasStats)
                {
                    string adj = rarity == "Common" ? "Tarnished" : rarity == "Uncommon" ? "Crude" : "Plain";
                    return $"{adj} {ringName}";
                }
                string prefix = PickPrefix(fingerprint, dominantStat);
                string suffix = PickSuffix(fingerprint, rarity);
                return string.IsNullOrEmpty(suffix) ? $"{prefix} {ringName}" : $"{prefix} {ringName} {suffix}";
            }

            // ── Armor ────────────────────────────────────────────────────────
            string key = $"{material}|{slot}";
            string[] baseList = ArmorBaseNames.ContainsKey(key)
                ? ArmorBaseNames[key]
                : new[] { $"{material} {slot}" };
            string baseName = PickFromList(baseList, fingerprint, BaseSalt);
            if (!hasStats)
            {
                string matAdj = MaterialAdjectives.ContainsKey(material) ? MaterialAdjectives[material] : "Worn";
                return $"{matAdj} {baseName}";
            }
            {
                string prefix = PickPrefix(fingerprint, dominantStat);
                string suffix = PickSuffix(fingerprint, rarity);
                return string.IsNullOrEmpty(suffix) ? $"{prefix} {baseName}" : $"{prefix} {baseName} {suffix}";
            }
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
            // Copy, then zero the retired stats so new gear never rolls them.
            // (They stay in GearStats so old saved item IDs still decode.)
            int[] weights = (int[])GetRawMaterialStatWeights(material, classType).Clone();
            for (int i = 0; i < GearStats.Length; i++)
                if (RetiredStats.Contains(GearStats[i]))
                    weights[i] = 0;
            return weights;
        }

        private int[] GetRawMaterialStatWeights(string material, string classType)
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
        private string? WeightedPick(string[] options, int[] weights)
        {
            DebugLogger.Log();
            if (options.Length == 0) return null;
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

        // ── Item ID encoding / decoding ─────────────────────────────────

        /// <summary>
        /// Builds a deterministic item ID that encodes all item properties.
        /// Identical items always produce the same ID.
        /// Format: G{LL}{R}{M}{S}{WW}{C}{G}{StatBlock}
        /// where StatBlock = for each stat: 1 hex digit (stat index) + 2 hex digits (value).
        /// </summary>
        private static string BuildItemId(int gearLevel, string rarity, string material, string slot,
                                          string? weaponType, List<string>? allowedClasses, int gemSlots,
                                          List<StatEntry> stats)
        {
            var sb = new StringBuilder(32);
            sb.Append('G');
            sb.Append(gearLevel.ToString("D2"));
            sb.Append(Array.IndexOf(Rarities, rarity));
            sb.Append(Array.IndexOf(Materials, material));
            sb.Append(Array.IndexOf(GearSlots, slot));

            int wtIndex = 0;
            if (weaponType != null)
                wtIndex = Array.IndexOf(WeaponTypes, weaponType);
            if (wtIndex < 0) wtIndex = 0;
            sb.Append(wtIndex.ToString("X2"));

            int classIndex = 0;
            if (allowedClasses != null && allowedClasses.Count == 1)
                classIndex = Array.IndexOf(ClassNames, allowedClasses[0]);
            if (classIndex < 0) classIndex = 0;
            sb.Append(classIndex.ToString("X1"));   // hex: 0-9 as before, Druid = A

            sb.Append(gemSlots);

            // Stats sorted alphabetically by name for determinism
            if (stats != null && stats.Count > 0)
            {
                var sorted = stats
                    .Where(s => s.Value.HasValue)
                    .OrderBy(s => s.Stat, StringComparer.Ordinal)
                    .ToList();
                foreach (var entry in sorted)
                {
                    int statIdx = Array.IndexOf(GearStats, entry.Stat);
                    if (statIdx < 0) continue;
                    sb.Append(statIdx.ToString("X1"));
                    sb.Append(entry.Value!.Value.ToString("X2"));
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Decodes an item ID (produced by BuildItemId) back into a fully populated GearItem.
        /// Returns null if the ID format is invalid or doesn't start with 'G'.
        /// </summary>
        public static GearItem? DecodeItemId(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || itemId[0] != 'G' || itemId.Length < 10)
                return null;

            try
            {
                int pos = 1;
                int gearLevel = int.Parse(itemId.Substring(pos, 2)); pos += 2;
                int rarityIdx = int.Parse(itemId.Substring(pos, 1)); pos += 1;
                int materialIdx = int.Parse(itemId.Substring(pos, 1)); pos += 1;
                int slotIdx = int.Parse(itemId.Substring(pos, 1)); pos += 1;
                int weaponIdx = int.Parse(itemId.Substring(pos, 2), NumberStyles.HexNumber); pos += 2;
                int classIdx = Convert.ToInt32(itemId.Substring(pos, 1), 16); pos += 1;
                int gemSlots = int.Parse(itemId.Substring(pos, 1)); pos += 1;

                // Validate indices
                if (rarityIdx < 0 || rarityIdx >= Rarities.Length) return null;
                if (materialIdx < 0 || materialIdx >= Materials.Length) return null;
                if (slotIdx < 0 || slotIdx >= GearSlots.Length) return null;

                string rarity = Rarities[rarityIdx];
                string material = Materials[materialIdx];
                string slot = GearSlots[slotIdx];
                string? weaponType = weaponIdx > 0 && weaponIdx < WeaponTypes.Length ? WeaponTypes[weaponIdx] : null;
                List<string>? allowedClasses = classIdx > 0 && classIdx < ClassNames.Length
                    ? new List<string> { ClassNames[classIdx] }
                    : null;

                // Parse stats (3 chars each: 1 hex stat index + 2 hex value)
                var stats = new List<StatEntry>();
                while (pos + 3 <= itemId.Length)
                {
                    int statIdx = int.Parse(itemId.Substring(pos, 1), NumberStyles.HexNumber); pos += 1;
                    int statVal = int.Parse(itemId.Substring(pos, 2), NumberStyles.HexNumber); pos += 2;
                    if (statIdx >= 0 && statIdx < GearStats.Length)
                    {
                        stats.Add(new StatEntry { Stat = GearStats[statIdx], Value = statVal });
                    }
                }

                // Reject IDs with trailing unconsumed characters
                if (pos != itemId.Length) return null;

                bool isWeapon = slot == "Weapon";
                int rarityTier = rarityIdx + 1;

                // Recalculate armor using the same formula as generation
                int armor = 0;
                if (!isWeapon)
                {
                    int bonus = ArmorPerLevel.ContainsKey(material) ? ArmorPerLevel[material] : 1;
                    armor = (gearLevel + bonus) * 2;
                }

                // Rebuild item name deterministically
                string itemName = BuildItemNameStatic(rarity, gearLevel, material, slot, weaponType, stats, gemSlots);

                int tierFloor = Math.Max(1, ((gearLevel - 1) / 5) * 5 + 1);

                return new GearItem
                {
                    ItemId = itemId,
                    ItemName = itemName,
                    Slot = isWeapon ? "Weapon" : slot,
                    LevelRequired = gearLevel,
                    LevelBracket = $"{tierFloor}–{gearLevel}",
                    Rarity = rarity,
                    RarityTier = rarityTier,
                    Armor = armor,
                    Stats = stats,
                    Source = "Drop",
                    IsWeapon = isWeapon,
                    WeaponType = weaponType ?? "",
                    AllowedClasses = allowedClasses ?? new List<string>(),
                    Material = material,
                    GemSlots = gemSlots
                };
            }
            catch
            {
                return null;
            }
        }

        // ── Naming helpers ───────────────────────────────────────────────

        /// <summary>
        /// Builds a canonical fingerprint string from all gear properties.
        /// Stats are sorted alphabetically so roll order doesn't affect the name.
        /// </summary>
        private static string BuildFingerprint(string rarity, int gearLevel, string material, string slot,
                                               string? weaponType, List<StatEntry> stats, int gemSlots)
        {
            DebugLogger.Log();
            var sortedStats = (stats ?? new List<StatEntry>())
                .Where(s => s.Value.HasValue)
                .OrderBy(s => s.Stat, StringComparer.Ordinal)
                .Select(s => $"{s.Stat.ToLower()}:{s.Value!.Value}");
            string statPart = string.Join("|", sortedStats);
            return string.Join("|",
                rarity?.ToLower() ?? "",
                gearLevel,
                material?.ToLower() ?? "",
                slot?.ToLower() ?? "",
                weaponType?.ToLower() ?? "",
                gemSlots,
                statPart);
        }

        /// <summary>
        /// FNV-1a 32-bit hash — stable across .NET runs (unlike string.GetHashCode).
        /// </summary>
        private static uint Fnv1a(string s)
        {
            uint hash = 2166136261u;
            foreach (char c in s)
            {
                hash ^= (byte)c;
                hash *= 16777619u;
            }
            return hash;
        }

        /// <summary>
        /// Mixes a salt into the FNV-1a hash so each word-list slot draws a distinct index.
        /// </summary>
        private static uint Fnv1aMixed(string s, uint salt)
        {
            return (Fnv1a(s) ^ salt) * 16777619u;
        }

        /// <summary>
        /// Returns the stat with the highest value; alphabetical tiebreak. Null if no stats.
        /// </summary>
        private static string? GetDominantStat(List<StatEntry> stats)
        {
            DebugLogger.Log();
            if (stats == null || stats.Count == 0) return null;
            var withValues = stats.Where(s => s.Value.HasValue).ToList();
            if (withValues.Count == 0) return null;
            int maxVal = withValues.Max(s => s.Value!.Value);
            return withValues
                .Where(s => s.Value!.Value == maxVal)
                .OrderBy(s => s.Stat, StringComparer.Ordinal)
                .First().Stat;
        }

        private static string PickFromList(string[] list, string fingerprint, uint salt)
        {
            if (list == null || list.Length == 0) return "";
            int index = (int)(Fnv1aMixed(fingerprint, salt) % (uint)list.Length);
            return list[index];
        }

        private static string PickPrefix(string fingerprint, string? dominantStat)
        {
            string[] prefixes = (dominantStat != null && StatPrefixes.ContainsKey(dominantStat))
                ? StatPrefixes[dominantStat]
                : FallbackPrefixes;
            return PickFromList(prefixes, fingerprint, PrefixSalt);
        }

        private static string PickSuffix(string fingerprint, string rarity)
        {
            if (!RaritySuffixes.ContainsKey(rarity)) return "";
            return PickFromList(RaritySuffixes[rarity], fingerprint, SuffixSalt);
        }
    }
}
