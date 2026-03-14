using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Defines a world boss: biome, difficulty tier, and combat stats.
    /// Difficulty tier 1 = first world boss, 2 = second, 3 = third.
    /// A separate entry with Tier 0 represents the final run-ending boss.
    /// </summary>
    public class BossDefinition
    {
        public string BossName       { get; set; } = default!;
        public BiomeType Biome       { get; set; }
        /// <summary>1–3 = biome world boss tiers; 0 = final boss (biome-independent).</summary>
        public int Tier              { get; set; }
        public int LevelRequirement  { get; set; }
        public int HP                { get; set; }
        public int Atk               { get; set; }
        public int Def               { get; set; }
        public int Spd               { get; set; }
    }

    public static class BossRegistry
    {
        // ── Boss Definitions ──────────────────────────────────────────────
        public static readonly List<BossDefinition> All = new List<BossDefinition>
        {
            // ── Forest ─────────────────────────────────────────────────────
            new BossDefinition { BossName = "Ancient Oak Golem",   Biome = BiomeType.Forest, Tier = 1, LevelRequirement = 10, HP =  550, Atk =  30, Def = 22, Spd = 35 },
            new BossDefinition { BossName = "Ancient Oak Golem",   Biome = BiomeType.Forest, Tier = 2, LevelRequirement = 22, HP = 1100, Atk =  58, Def = 40, Spd = 38 },
            new BossDefinition { BossName = "Ancient Oak Golem",   Biome = BiomeType.Forest, Tier = 3, LevelRequirement = 36, HP = 1900, Atk =  95, Def = 62, Spd = 42 },
            new BossDefinition { BossName = "Forest Dryad",        Biome = BiomeType.Forest, Tier = 1, LevelRequirement = 10, HP =  520, Atk =  35, Def = 18, Spd = 55 },
            new BossDefinition { BossName = "Forest Dryad",        Biome = BiomeType.Forest, Tier = 2, LevelRequirement = 22, HP = 1050, Atk =  65, Def = 36, Spd = 60 },
            new BossDefinition { BossName = "Forest Dryad",        Biome = BiomeType.Forest, Tier = 3, LevelRequirement = 36, HP = 1800, Atk = 105, Def = 58, Spd = 65 },

            // ── Tundra ─────────────────────────────────────────────────────
            new BossDefinition { BossName = "Glacial Yeti",        Biome = BiomeType.Tundra, Tier = 1, LevelRequirement = 12, HP =  600, Atk =  32, Def = 25, Spd = 40 },
            new BossDefinition { BossName = "Glacial Yeti",        Biome = BiomeType.Tundra, Tier = 2, LevelRequirement = 24, HP = 1200, Atk =  62, Def = 48, Spd = 44 },
            new BossDefinition { BossName = "Glacial Yeti",        Biome = BiomeType.Tundra, Tier = 3, LevelRequirement = 38, HP = 2000, Atk = 100, Def = 72, Spd = 48 },
            new BossDefinition { BossName = "Ice Wyrm",            Biome = BiomeType.Tundra, Tier = 1, LevelRequirement = 12, HP =  580, Atk =  38, Def = 20, Spd = 58 },
            new BossDefinition { BossName = "Ice Wyrm",            Biome = BiomeType.Tundra, Tier = 2, LevelRequirement = 24, HP = 1160, Atk =  72, Def = 40, Spd = 62 },
            new BossDefinition { BossName = "Ice Wyrm",            Biome = BiomeType.Tundra, Tier = 3, LevelRequirement = 38, HP = 1950, Atk = 115, Def = 62, Spd = 68 },

            // ── Ocean ──────────────────────────────────────────────────────
            new BossDefinition { BossName = "Abyssal Kraken",      Biome = BiomeType.Ocean,  Tier = 1, LevelRequirement = 14, HP =  700, Atk =  35, Def = 20, Spd = 45 },
            new BossDefinition { BossName = "Abyssal Kraken",      Biome = BiomeType.Ocean,  Tier = 2, LevelRequirement = 26, HP = 1400, Atk =  68, Def = 40, Spd = 50 },
            new BossDefinition { BossName = "Abyssal Kraken",      Biome = BiomeType.Ocean,  Tier = 3, LevelRequirement = 40, HP = 2200, Atk = 110, Def = 62, Spd = 55 },
            new BossDefinition { BossName = "Sea Serpent",         Biome = BiomeType.Ocean,  Tier = 1, LevelRequirement = 14, HP =  650, Atk =  42, Def = 16, Spd = 65 },
            new BossDefinition { BossName = "Sea Serpent",         Biome = BiomeType.Ocean,  Tier = 2, LevelRequirement = 26, HP = 1300, Atk =  80, Def = 32, Spd = 70 },
            new BossDefinition { BossName = "Sea Serpent",         Biome = BiomeType.Ocean,  Tier = 3, LevelRequirement = 40, HP = 2100, Atk = 125, Def = 50, Spd = 76 },

            // ── Volcano ────────────────────────────────────────────────────
            new BossDefinition { BossName = "Cinderwing Dragon",   Biome = BiomeType.Volcano, Tier = 1, LevelRequirement = 16, HP =  750, Atk =  40, Def = 28, Spd = 50 },
            new BossDefinition { BossName = "Cinderwing Dragon",   Biome = BiomeType.Volcano, Tier = 2, LevelRequirement = 28, HP = 1500, Atk =  78, Def = 52, Spd = 55 },
            new BossDefinition { BossName = "Cinderwing Dragon",   Biome = BiomeType.Volcano, Tier = 3, LevelRequirement = 42, HP = 2500, Atk = 125, Def = 80, Spd = 60 },
            new BossDefinition { BossName = "Lava Titan",          Biome = BiomeType.Volcano, Tier = 1, LevelRequirement = 16, HP =  800, Atk =  36, Def = 35, Spd = 38 },
            new BossDefinition { BossName = "Lava Titan",          Biome = BiomeType.Volcano, Tier = 2, LevelRequirement = 28, HP = 1600, Atk =  70, Def = 65, Spd = 42 },
            new BossDefinition { BossName = "Lava Titan",          Biome = BiomeType.Volcano, Tier = 3, LevelRequirement = 42, HP = 2600, Atk = 112, Def = 95, Spd = 46 },

            // ── Desert ─────────────────────────────────────────────────────
            new BossDefinition { BossName = "Sand Djinn Overlord", Biome = BiomeType.Desert,  Tier = 1, LevelRequirement = 12, HP =  620, Atk =  38, Def = 18, Spd = 62 },
            new BossDefinition { BossName = "Sand Djinn Overlord", Biome = BiomeType.Desert,  Tier = 2, LevelRequirement = 24, HP = 1250, Atk =  74, Def = 36, Spd = 68 },
            new BossDefinition { BossName = "Sand Djinn Overlord", Biome = BiomeType.Desert,  Tier = 3, LevelRequirement = 38, HP = 2100, Atk = 118, Def = 55, Spd = 74 },
            new BossDefinition { BossName = "Desert Drake",        Biome = BiomeType.Desert,  Tier = 1, LevelRequirement = 12, HP =  680, Atk =  42, Def = 22, Spd = 55 },
            new BossDefinition { BossName = "Desert Drake",        Biome = BiomeType.Desert,  Tier = 2, LevelRequirement = 24, HP = 1350, Atk =  82, Def = 44, Spd = 60 },
            new BossDefinition { BossName = "Desert Drake",        Biome = BiomeType.Desert,  Tier = 3, LevelRequirement = 38, HP = 2250, Atk = 130, Def = 68, Spd = 66 },

            // ── Mountain ───────────────────────────────────────────────────
            new BossDefinition { BossName = "Stone Colossus",      Biome = BiomeType.Mountain, Tier = 1, LevelRequirement = 14, HP =  680, Atk =  34, Def = 32, Spd = 36 },
            new BossDefinition { BossName = "Stone Colossus",      Biome = BiomeType.Mountain, Tier = 2, LevelRequirement = 26, HP = 1350, Atk =  66, Def = 60, Spd = 40 },
            new BossDefinition { BossName = "Stone Colossus",      Biome = BiomeType.Mountain, Tier = 3, LevelRequirement = 40, HP = 2200, Atk = 105, Def = 90, Spd = 44 },
            new BossDefinition { BossName = "Mountain Wyvern",     Biome = BiomeType.Mountain, Tier = 1, LevelRequirement = 14, HP =  640, Atk =  44, Def = 22, Spd = 68 },
            new BossDefinition { BossName = "Mountain Wyvern",     Biome = BiomeType.Mountain, Tier = 2, LevelRequirement = 26, HP = 1280, Atk =  85, Def = 44, Spd = 74 },
            new BossDefinition { BossName = "Mountain Wyvern",     Biome = BiomeType.Mountain, Tier = 3, LevelRequirement = 40, HP = 2150, Atk = 135, Def = 66, Spd = 80 },

            // ── Underground Cave ───────────────────────────────────────────
            new BossDefinition { BossName = "The Undying Lich",    Biome = BiomeType.UndergroundCave, Tier = 1, LevelRequirement = 12, HP =  580, Atk =  36, Def = 16, Spd = 50 },
            new BossDefinition { BossName = "The Undying Lich",    Biome = BiomeType.UndergroundCave, Tier = 2, LevelRequirement = 24, HP = 1150, Atk =  70, Def = 32, Spd = 55 },
            new BossDefinition { BossName = "The Undying Lich",    Biome = BiomeType.UndergroundCave, Tier = 3, LevelRequirement = 38, HP = 1950, Atk = 112, Def = 50, Spd = 60 },
            new BossDefinition { BossName = "Cave Basilisk",       Biome = BiomeType.UndergroundCave, Tier = 1, LevelRequirement = 12, HP =  600, Atk =  40, Def = 20, Spd = 44 },
            new BossDefinition { BossName = "Cave Basilisk",       Biome = BiomeType.UndergroundCave, Tier = 2, LevelRequirement = 24, HP = 1200, Atk =  76, Def = 40, Spd = 48 },
            new BossDefinition { BossName = "Cave Basilisk",       Biome = BiomeType.UndergroundCave, Tier = 3, LevelRequirement = 38, HP = 2000, Atk = 120, Def = 62, Spd = 52 },

            // ── Final Boss (Tier 0, biome-independent) ─────────────────────
            new BossDefinition { BossName = "The Void Sovereign",  Biome = BiomeType.Forest,  Tier = 0, LevelRequirement = 48, HP = 3500, Atk = 150, Def = 80, Spd = 70 },
        };

        private static readonly Random _rng = new Random();

        /// <summary>
        /// Picks one boss at random from those matching the given biome and tier,
        /// then returns it as an <see cref="Enemy"/> ready for the combat engine.
        /// </summary>
        public static Enemy GetBoss(BiomeType biome, int tier)
        {
            DebugLogger.Log();
            var candidates = All
                .Where(b => b.Biome == biome && b.Tier == tier)
                .ToList();

            if (candidates.Count == 0)
                candidates = All.Where(b => b.Tier == tier).ToList();

            var def = candidates[_rng.Next(candidates.Count)];
            return new Enemy(def.BossName, "Boss", "Boss", def.HP, def.Atk, def.Def, def.Spd, isElite: true);
        }

        /// <summary>Returns the final boss as an Enemy.</summary>
        public static Enemy GetFinalBoss()
        {
            DebugLogger.Log();
            var def = All.First(b => b.Tier == 0);
            return new Enemy(def.BossName, "Boss", "FinalBoss", def.HP, def.Atk, def.Def, def.Spd, isElite: true);
        }

        /// <summary>Returns the level requirement for the boss matching biome + tier.</summary>
        public static int GetLevelRequirement(BiomeType biome, int tier)
        {
            DebugLogger.Log();
            if (tier == 0) return All.First(b => b.Tier == 0).LevelRequirement;
            var match = All.FirstOrDefault(b => b.Biome == biome && b.Tier == tier);
            return match?.LevelRequirement ?? 1;
        }
    }
}
