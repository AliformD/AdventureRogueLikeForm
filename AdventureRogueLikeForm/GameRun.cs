using System;
using System.Collections.Generic;
using System.Linq;
using AdventureRogueLike.Spells;

namespace AdventureRogueLike
{
    /// <summary>
    /// Holds all state for a single run. A new instance is created at the start of each run
    /// and discarded when the player dies or completes the final boss.
    /// </summary>
    public class GameRun
    {
        // ── Class Registry ─────────────────────────────────────────────────
        /// <summary>Classes always available at the start of a fresh profile/session.</summary>
        public static readonly List<string> BaseUnlockedClasses = new List<string>
        {
            "Monk", "Warrior"
        };

        /// <summary>
        /// Locked class candidates released in deterministic order when the final boss is defeated.
        /// </summary>
        public static readonly List<string> LockedClassCandidates = new List<string>
        {
            "Mage", "Rogue"
        };

        /// <summary>Classes currently unlocked for selection. More are added by meta-progression.</summary>
        public static List<string> UnlockedClasses = new List<string>(BaseUnlockedClasses);

        /// <summary>
        /// Unlocks exactly one class from the locked candidate list in deterministic order.
        /// Returns the class name when a new class was added, otherwise null.
        /// </summary>
        public static string UnlockNextClassFromLockedPool()
        {
            foreach (var className in LockedClassCandidates)
            {
                if (!UnlockedClasses.Contains(className))
                {
                    UnlockedClasses.Add(className);
                    return className;
                }
            }

            return null;
        }

        // ── Run State ──────────────────────────────────────────────────────
        public Character Player { get; set; }

        /// <summary>The 3 biomes generated for this run (never duplicated).</summary>
        public Biome[] ActiveBiomes { get; private set; }

        /// <summary>Which biome the player is currently fighting through (0–2).</summary>
        public int CurrentBiomeIndex { get; set; }

        public Biome CurrentBiome => ActiveBiomes[CurrentBiomeIndex];

        /// <summary>Kills since the last Rest. Rest becomes available at >= 3.</summary>
        public int KillCounter { get; set; }

        /// <summary>Total combat victories across the whole run.</summary>
        public int TotalKills { get; set; }

        public bool CanRest => KillCounter >= 3;

        /// <summary>How many world bosses have been defeated (0–3). At 3 the final boss unlocks.</summary>
        public int WorldBossesDefeated { get; set; }

        public bool FinalBossDefeated { get; set; }

        public bool RunActive { get; set; }

        // ── Factory ────────────────────────────────────────────────────────
        /// <summary>
        /// Creates and returns a new run for the given class.
        /// Picks 3 distinct random biomes and initialises the player character.
        /// </summary>
        public static GameRun StartNewRun(string playerClass)
        {
            var rng    = new Random();
            var pool   = new List<Biome>(BiomeDefinitions.All);
            var biomes = new Biome[3];

            for (int i = 0; i < 3; i++)
            {
                int idx    = rng.Next(pool.Count);
                biomes[i]  = pool[idx];
                pool.RemoveAt(idx);
            }

            return new GameRun
            {
                Player             = CreatePlayerForClass(playerClass),
                ActiveBiomes       = biomes,
                CurrentBiomeIndex  = 0,
                KillCounter        = 0,
                TotalKills         = 0,
                WorldBossesDefeated= 0,
                FinalBossDefeated  = false,
                RunActive          = true,
            };
        }

        // ── Class Defaults ─────────────────────────────────────────────────
        public static Character CreatePlayerForClass(string className)
        {
            var c = new Character { Name = "Hero", ClassType = className, Level = 1, MaxLevel = 50, IsAlive = true };

            switch (className)
            {
                case "Warrior":
                    c.MaxHp   = 500; c.Hp   = 500;
                    c.MaxMana = 50;  c.Mana = 50;
                    c.Armor   = 60;  c.Speed = 58f; c.Crit = 0.12f;
                    break;
                case "Mage":
                    c.MaxHp   = 250; c.Hp   = 250;
                    c.MaxMana = 200; c.Mana = 200;
                    c.Armor   = 10;  c.Speed = 65f; c.Crit = 0.22f;
                    break;
                case "Rogue":
                    c.MaxHp   = 300; c.Hp   = 300;
                    c.MaxMana = 80;  c.Mana = 80;
                    c.Armor   = 20;  c.Speed = 90f; c.Crit = 0.28f;
                    break;
                default: // Monk (and fallback)
                    c.MaxHp   = 350; c.Hp   = 350;
                    c.MaxMana = 100; c.Mana = 100;
                    c.Armor   = 25;  c.Speed = 72f; c.Crit = 0.18f;
                    break;
            }

            return c;
        }

        // ── Helpers ────────────────────────────────────────────────────────
        /// <summary>
        /// Returns 2 randomly selected class names from the unlocked pool
        /// for the class selection screen.
        /// </summary>
        public static List<string> PickClassChoices(Random rng = null)
        {
            rng ??= new Random();
            var pool    = new List<string>(UnlockedClasses);
            var choices = new List<string>();
            int count   = Math.Min(2, pool.Count);
            for (int i = 0; i < count; i++)
            {
                int idx = rng.Next(pool.Count);
                choices.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            return choices;
        }

        public static string ClassDescription(string className) => className switch
        {
            "Monk"    => "A disciplined martial artist. Balanced offense and defense with healing abilities.",
            "Warrior" => "A heavily armored fighter. High health and armor, lower spell power.",
            "Mage"    => "A master of arcane arts. High burst damage and mana, but fragile.",
            "Rogue"   => "A swift assassin. High critical strike chance and speed, moderate health.",
            _         => "An unknown class.",
        };
    }
}
