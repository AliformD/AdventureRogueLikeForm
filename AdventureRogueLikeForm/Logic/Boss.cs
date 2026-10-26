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
        /// <summary>
        /// Speed compared to a typical player at the boss's level.
        /// 0 = as fast as a typical class, positive = faster, negative = slower.
        /// </summary>
        public int SpeedBonus        { get; set; }
    }

    public static class BossRegistry
    {
        // ── Boss Definitions ──────────────────────────────────────────────
        public static readonly List<BossDefinition> All = new List<BossDefinition>
        {
            // ── Forest ─────────────────────────────────────────────────────
            new BossDefinition { BossName = "Ancient Oak Golem",   Biome = BiomeType.Forest, Tier = 1, LevelRequirement = 10, HP =  550, Atk =  30, Def = 22, SpeedBonus = -7 },
            new BossDefinition { BossName = "Ancient Oak Golem",   Biome = BiomeType.Forest, Tier = 2, LevelRequirement = 22, HP = 1100, Atk =  58, Def = 40, SpeedBonus = -6 },
            new BossDefinition { BossName = "Ancient Oak Golem",   Biome = BiomeType.Forest, Tier = 3, LevelRequirement = 36, HP = 1900, Atk =  95, Def = 62, SpeedBonus = -4 },
            new BossDefinition { BossName = "Forest Dryad",        Biome = BiomeType.Forest, Tier = 1, LevelRequirement = 10, HP =  520, Atk =  35, Def = 18, SpeedBonus =  0 },
            new BossDefinition { BossName = "Forest Dryad",        Biome = BiomeType.Forest, Tier = 2, LevelRequirement = 22, HP = 1050, Atk =  65, Def = 36, SpeedBonus =  2 },
            new BossDefinition { BossName = "Forest Dryad",        Biome = BiomeType.Forest, Tier = 3, LevelRequirement = 36, HP = 1800, Atk = 105, Def = 58, SpeedBonus =  3 },

            // ── Tundra ─────────────────────────────────────────────────────
            new BossDefinition { BossName = "Glacial Yeti",        Biome = BiomeType.Tundra, Tier = 1, LevelRequirement = 12, HP =  600, Atk =  32, Def = 25, SpeedBonus = -5 },
            new BossDefinition { BossName = "Glacial Yeti",        Biome = BiomeType.Tundra, Tier = 2, LevelRequirement = 24, HP = 1200, Atk =  62, Def = 48, SpeedBonus = -4 },
            new BossDefinition { BossName = "Glacial Yeti",        Biome = BiomeType.Tundra, Tier = 3, LevelRequirement = 38, HP = 2000, Atk = 100, Def = 72, SpeedBonus = -2 },
            new BossDefinition { BossName = "Ice Wyrm",            Biome = BiomeType.Tundra, Tier = 1, LevelRequirement = 12, HP =  580, Atk =  38, Def = 20, SpeedBonus =  1 },
            new BossDefinition { BossName = "Ice Wyrm",            Biome = BiomeType.Tundra, Tier = 2, LevelRequirement = 24, HP = 1160, Atk =  72, Def = 40, SpeedBonus =  2 },
            new BossDefinition { BossName = "Ice Wyrm",            Biome = BiomeType.Tundra, Tier = 3, LevelRequirement = 38, HP = 1950, Atk = 115, Def = 62, SpeedBonus =  4 },

            // ── Ocean ──────────────────────────────────────────────────────
            new BossDefinition { BossName = "Abyssal Kraken",      Biome = BiomeType.Ocean,  Tier = 1, LevelRequirement = 14, HP =  700, Atk =  35, Def = 20, SpeedBonus = -3 },
            new BossDefinition { BossName = "Abyssal Kraken",      Biome = BiomeType.Ocean,  Tier = 2, LevelRequirement = 26, HP = 1400, Atk =  68, Def = 40, SpeedBonus = -2 },
            new BossDefinition { BossName = "Abyssal Kraken",      Biome = BiomeType.Ocean,  Tier = 3, LevelRequirement = 40, HP = 2200, Atk = 110, Def = 62, SpeedBonus =  0 },
            new BossDefinition { BossName = "Sea Serpent",         Biome = BiomeType.Ocean,  Tier = 1, LevelRequirement = 14, HP =  650, Atk =  42, Def = 16, SpeedBonus =  3 },
            new BossDefinition { BossName = "Sea Serpent",         Biome = BiomeType.Ocean,  Tier = 2, LevelRequirement = 26, HP = 1300, Atk =  80, Def = 32, SpeedBonus =  5 },
            new BossDefinition { BossName = "Sea Serpent",         Biome = BiomeType.Ocean,  Tier = 3, LevelRequirement = 40, HP = 2100, Atk = 125, Def = 50, SpeedBonus =  7 },

            // ── Volcano ────────────────────────────────────────────────────
            new BossDefinition { BossName = "Cinderwing Dragon",   Biome = BiomeType.Volcano, Tier = 1, LevelRequirement = 16, HP =  750, Atk =  40, Def = 28, SpeedBonus = -2 },
            new BossDefinition { BossName = "Cinderwing Dragon",   Biome = BiomeType.Volcano, Tier = 2, LevelRequirement = 28, HP = 1500, Atk =  78, Def = 52, SpeedBonus =  0 },
            new BossDefinition { BossName = "Cinderwing Dragon",   Biome = BiomeType.Volcano, Tier = 3, LevelRequirement = 42, HP = 2500, Atk = 125, Def = 80, SpeedBonus =  2 },
            new BossDefinition { BossName = "Lava Titan",          Biome = BiomeType.Volcano, Tier = 1, LevelRequirement = 16, HP =  800, Atk =  36, Def = 35, SpeedBonus = -6 },
            new BossDefinition { BossName = "Lava Titan",          Biome = BiomeType.Volcano, Tier = 2, LevelRequirement = 28, HP = 1600, Atk =  70, Def = 65, SpeedBonus = -4 },
            new BossDefinition { BossName = "Lava Titan",          Biome = BiomeType.Volcano, Tier = 3, LevelRequirement = 42, HP = 2600, Atk = 112, Def = 95, SpeedBonus = -3 },

            // ── Desert ─────────────────────────────────────────────────────
            new BossDefinition { BossName = "Sand Djinn Overlord", Biome = BiomeType.Desert,  Tier = 1, LevelRequirement = 12, HP =  620, Atk =  38, Def = 18, SpeedBonus =  2 },
            new BossDefinition { BossName = "Sand Djinn Overlord", Biome = BiomeType.Desert,  Tier = 2, LevelRequirement = 24, HP = 1250, Atk =  74, Def = 36, SpeedBonus =  4 },
            new BossDefinition { BossName = "Sand Djinn Overlord", Biome = BiomeType.Desert,  Tier = 3, LevelRequirement = 38, HP = 2100, Atk = 118, Def = 55, SpeedBonus =  6 },
            new BossDefinition { BossName = "Desert Drake",        Biome = BiomeType.Desert,  Tier = 1, LevelRequirement = 12, HP =  680, Atk =  42, Def = 22, SpeedBonus =  0 },
            new BossDefinition { BossName = "Desert Drake",        Biome = BiomeType.Desert,  Tier = 2, LevelRequirement = 24, HP = 1350, Atk =  82, Def = 44, SpeedBonus =  2 },
            new BossDefinition { BossName = "Desert Drake",        Biome = BiomeType.Desert,  Tier = 3, LevelRequirement = 38, HP = 2250, Atk = 130, Def = 68, SpeedBonus =  4 },

            // ── Mountain ───────────────────────────────────────────────────
            new BossDefinition { BossName = "Stone Colossus",      Biome = BiomeType.Mountain, Tier = 1, LevelRequirement = 14, HP =  680, Atk =  34, Def = 32, SpeedBonus = -6 },
            new BossDefinition { BossName = "Stone Colossus",      Biome = BiomeType.Mountain, Tier = 2, LevelRequirement = 26, HP = 1350, Atk =  66, Def = 60, SpeedBonus = -5 },
            new BossDefinition { BossName = "Stone Colossus",      Biome = BiomeType.Mountain, Tier = 3, LevelRequirement = 40, HP = 2200, Atk = 105, Def = 90, SpeedBonus = -4 },
            new BossDefinition { BossName = "Mountain Wyvern",     Biome = BiomeType.Mountain, Tier = 1, LevelRequirement = 14, HP =  640, Atk =  44, Def = 22, SpeedBonus =  4 },
            new BossDefinition { BossName = "Mountain Wyvern",     Biome = BiomeType.Mountain, Tier = 2, LevelRequirement = 26, HP = 1280, Atk =  85, Def = 44, SpeedBonus =  6 },
            new BossDefinition { BossName = "Mountain Wyvern",     Biome = BiomeType.Mountain, Tier = 3, LevelRequirement = 40, HP = 2150, Atk = 135, Def = 66, SpeedBonus =  8 },

            // ── Underground Cave ───────────────────────────────────────────
            new BossDefinition { BossName = "The Undying Lich",    Biome = BiomeType.UndergroundCave, Tier = 1, LevelRequirement = 12, HP =  580, Atk =  36, Def = 16, SpeedBonus = -2 },
            new BossDefinition { BossName = "The Undying Lich",    Biome = BiomeType.UndergroundCave, Tier = 2, LevelRequirement = 24, HP = 1150, Atk =  70, Def = 32, SpeedBonus =  0 },
            new BossDefinition { BossName = "The Undying Lich",    Biome = BiomeType.UndergroundCave, Tier = 3, LevelRequirement = 38, HP = 1950, Atk = 112, Def = 50, SpeedBonus =  2 },
            new BossDefinition { BossName = "Cave Basilisk",       Biome = BiomeType.UndergroundCave, Tier = 1, LevelRequirement = 12, HP =  600, Atk =  40, Def = 20, SpeedBonus = -4 },
            new BossDefinition { BossName = "Cave Basilisk",       Biome = BiomeType.UndergroundCave, Tier = 2, LevelRequirement = 24, HP = 1200, Atk =  76, Def = 40, SpeedBonus = -2 },
            new BossDefinition { BossName = "Cave Basilisk",       Biome = BiomeType.UndergroundCave, Tier = 3, LevelRequirement = 38, HP = 2000, Atk = 120, Def = 62, SpeedBonus = -1 },

            // ── Final Boss (Tier 0, biome-independent) ─────────────────────
            new BossDefinition { BossName = "The Void Sovereign",  Biome = BiomeType.Forest,  Tier = 0, LevelRequirement = 48, HP = 3500, Atk = 150, Def = 80, SpeedBonus =  5 },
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
            return CreateBoss(def, "Boss");
        }

        /// <summary>Returns the final boss as an Enemy.</summary>
        public static Enemy GetFinalBoss()
        {
            DebugLogger.Log();
            var def = All.First(b => b.Tier == 0);
            return CreateBoss(def, "FinalBoss");
        }

        /// <summary>
        /// Turns a boss definition into an Enemy. Bosses are as high level as their
        /// level requirement, use the same speed scale as players, crit more,
        /// and can't be incapacitated (no sheeping a boss).
        /// </summary>
        internal static Enemy CreateBoss(BossDefinition def, string type)
        {
            int speed = Math.Max(1, EnemyScaling.SpeedForLevel(def.LevelRequirement) + def.SpeedBonus);
            var boss = new Enemy(def.BossName, "Boss", type, def.HP, def.Atk, def.Def, speed, isElite: true)
            {
                Level = def.LevelRequirement,
                CritChance = 0.15,
                DodgeChance = 0.05,
            };
            boss.CcImmunities.Add(CcFamily.Incapacitate);
            EnemySpellLibrary.ApplyBossScript(boss);
            return boss;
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
