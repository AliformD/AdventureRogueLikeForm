using System;
using System.Collections.Generic;
using System.Linq;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Logic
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
            "Monk", "Warrior", "Mage","Shaman","Warlock", "Druid"

        };

        /// <summary>
        /// Locked class candidates released in deterministic order when the final boss is defeated.
        /// </summary>
        public static readonly List<string> LockedClassCandidates = new List<string>
        {
            "Hunter", "Priest", "Rogue", "Paladin"
        };

        /// <summary>Classes currently unlocked for selection. More are added by meta-progression.</summary>
        public static List<string> UnlockedClasses = new List<string>(BaseUnlockedClasses);

        /// <summary>
        /// Unlocks exactly one class from the locked candidate list in deterministic order.
        /// Returns the class name when a new class was added, otherwise null.
        /// </summary>
        public static string? UnlockNextClassFromLockedPool()
        {
            DebugLogger.Log();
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
        public Character Player { get; set; } = null!;

        /// <summary>The 3 biomes generated for this run (never duplicated).</summary>
        public Biome[] ActiveBiomes { get; private set; } = null!;

        /// <summary>Which biome the player is currently fighting through (0–2).</summary>
        public int CurrentBiomeIndex { get; set; }

        public Biome CurrentBiome => ActiveBiomes[CurrentBiomeIndex];

        /// <summary>Wins since the last rest. Resting at camp from town heals you once this reaches 3.</summary>
        public int KillCounter { get; set; }

        /// <summary>Total combat victories across the whole run.</summary>
        public int TotalKills { get; set; }

        /// <summary>Camp is always open (spells, talents, shop, crafting).</summary>
        public bool CanRest => true;

        /// <summary>How many wins between heals when you rest at camp from town.</summary>
        public const int FightsPerCampHeal = 3;

        /// <summary>
        /// True when leaving camp from town will heal you (3 wins since your last rest).
        /// Campfires on the map and starting a new map always heal.
        /// </summary>
        public bool CampHealReady => KillCounter >= FightsPerCampHeal;

        /// <summary>How many world bosses have been defeated (0–3). At 3 the final boss unlocks.</summary>
        public int WorldBossesDefeated { get; set; }

        public bool FinalBossDefeated { get; set; }

        public bool RunActive { get; set; }

        /// <summary>
        /// The run's seed. Same seed plus same choices gives the same run. Share it so
        /// two players can try the same run. Saved with the run.
        /// </summary>
        public string RunSeed { get; private set; } = string.Empty;

        /// <summary>The zone's adventure map you are walking. Null until you first open it. Saved with the run.</summary>
        public AdventureMap? Map { get; set; }

        /// <summary>The map for the zone you are in, made the first time you need it (or when you reach a new zone).</summary>
        public AdventureMap EnsureMap()
        {
            if (Map == null || Map.BiomeIndex != CurrentBiomeIndex) NewMap();
            return Map!;
        }

        /// <summary>
        /// Makes a fresh map for this zone (looping back from the boss, or a new zone).
        /// The seed comes from the run seed, so a shared seed gives the same maps.
        /// </summary>
        public AdventureMap NewMap()
        {
            int number = Map != null && Map.BiomeIndex == CurrentBiomeIndex ? Map.Number + 1 : 1;
            int seed = MapGenerator.SeedFor(RunSeed, CurrentBiomeIndex, number);
            Map = MapGenerator.Generate(seed, CurrentBiomeIndex, number, Player?.Level ?? 1);
            return Map;
        }

        private int _savedStepIndex;

        /// <summary>How many adventure steps the run has taken. Saved with the run.</summary>
        public int AdventureStepIndex
            => string.Equals(GameRandom.Seed, RunSeed, StringComparison.Ordinal) ? GameRandom.StepIndex : _savedStepIndex;


        // ── Factory ────────────────────────────────────────────────────────
        /// <summary>
        /// Creates and returns a new run for the given class.
        /// Picks 3 distinct random biomes and initialises the player character.
        /// </summary>
        public static GameRun StartNewRun(string playerClass, string? seed = null)
        {
            DebugLogger.Log();
            string runSeed = string.IsNullOrWhiteSpace(seed) ? RunRng.NewSeedText() : RunRng.Normalize(seed);
            GameRandom.Begin(runSeed);
            var rng    = GameRandom.Create("World:BiomePick");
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
                RunSeed            = runSeed,
            };
        }

        /// <summary>
        /// Creates a run instance from already-deserialized save data.
        /// Keeps construction centralized so save loaders don't need private setters.
        /// </summary>
        public static GameRun HydrateFromSave(
            Character player,
            Biome[] activeBiomes,
            int currentBiomeIndex,
            int killCounter,
            int totalKills,
            int worldBossesDefeated,
            bool finalBossDefeated,
            bool runActive,
            string? runSeed = null,
            int adventureStepIndex = 0)
        {
            DebugLogger.Log();
            // Saves from before seeded runs have no seed, so they get a fresh one.
            string seed = string.IsNullOrWhiteSpace(runSeed) ? RunRng.NewSeedText() : RunRng.Normalize(runSeed);
            GameRandom.Begin(seed, adventureStepIndex);
            return new GameRun
            {
                Player = player,
                ActiveBiomes = activeBiomes,
                CurrentBiomeIndex = currentBiomeIndex,
                KillCounter = killCounter,
                TotalKills = totalKills,
                WorldBossesDefeated = worldBossesDefeated,
                FinalBossDefeated = finalBossDefeated,
                RunActive = runActive,
                RunSeed = seed,
                _savedStepIndex = adventureStepIndex,
            };
        }

        // ── Class Defaults ─────────────────────────────────────────────────
        public static Character CreatePlayerForClass(string className)
        {
            DebugLogger.Log();
            var c = new Character { Name = "Hero", ClassType = className, Level = 1, MaxLevel = 50, IsAlive = true };

            var def = ClassDefinitionLoader.GetDefinition(className);
            if (def?.BaseStats != null)
            {
                var b = def.BaseStats;
                c.ResourceType    = def.ResourceType;
                c.MaxHp           = b.MaxHp;      c.Hp      = b.MaxHp;
                // Warriors (Anger) start at 0 anger — they generate it by being hit in combat.
                c.MaxMana = b.MaxMana;
                c.Mana = def.ResourceType == ResourceType.Anger ? 0 : b.MaxMana;
                c.Armor           = b.Armor;
                c.Speed           = b.Speed;
                c.CritRating      = b.Crit;
                c.CritEffectRating= b.CritEffect;
                c.DodgeRating     = b.Dodge;
                c.ParryRating     = b.Parry;
                c.Block           = b.Block;
                c.MasteryRating   = b.Mastery;
                c.Haste           = b.Haste;
                c.Versatility     = b.Versatility;
                c.Leech           = b.Leech;
                c.ManaRegen       = b.ManaRegen;
                c.HpRegen         = b.HpRegen;
                c.Spirit          = b.Spirit;
                c.Intellect       = b.Intellect;
                c.Strength        = b.Strength;
                c.Dexterity       = b.Dexterity;
                c.HitRating       = b.HitRating;
                c.GrowthTemplate  = def.LevelUpGrowth;
                c.UpdateCombatStats();
                Console.WriteLine($"[GameRun] {className} stats loaded from ClassDefinitions.json");
                
            }
            else
            {
                // Fallback hardcoded stats used when JSON has not been loaded yet
                Console.WriteLine($"[GameRun] WARNING: No JSON definition found for '{className}'. Using hardcoded fallback.");
                switch (className)
                {
                    // Fallback uses 0 for all rating stats — scaler floors handle the baseline.
                    case "Warrior":
                        c.ResourceType = ResourceType.Anger;
                        c.MaxHp = 100; c.Hp = 100; c.MaxMana = 40;  c.Mana = 40;
                        c.Armor = 8;   c.Speed = 8f;
                        break;
                    case "Mage":
                        c.ResourceType = ResourceType.Mana;
                        c.MaxHp = 110; c.Hp = 110; c.MaxMana = 200; c.Mana = 200;
                        c.Armor = 1;   c.Speed = 9f;
                        break;
                    case "Rogue":
                        c.ResourceType = ResourceType.Energy;
                        c.MaxHp = 135; c.Hp = 135; c.MaxMana = 100; c.Mana = 100;
                        c.Armor = 3;   c.Speed = 14f;
                        break;
                    case "Shaman":
                        c.ResourceType = ResourceType.Mana;
                        c.MaxHp = 160; c.Hp = 160; c.MaxMana = 140; c.Mana = 140;
                        c.Armor = 6;   c.Speed = 14f;
                        break;
                    case "Hunter":
                        c.ResourceType = ResourceType.Focus;
                        c.MaxHp = 140; c.Hp = 140; c.MaxMana = 100; c.Mana = 100;
                        c.Armor = 5;   c.Speed = 14f;
                        break;
                    case "Warlock":
                        c.ResourceType = ResourceType.Mana;
                        c.MaxHp = 120; c.Hp = 120; c.MaxMana = 100; c.Mana = 100;
                        c.Armor = 4;   c.Speed = 14f;
                        break;
                    case "Priest":
                        c.ResourceType = ResourceType.Mana;
                        c.MaxHp = 150; c.Hp = 150; c.MaxMana = 150; c.Mana = 150;
                        c.Armor = 7;   c.Speed = 14f;
                        break;
                    case "Paladin":
                        c.ResourceType = ResourceType.Mana;
                        c.MaxHp = 160; c.Hp = 160; c.MaxMana = 100; c.Mana = 100;
                        c.Armor = 10;  c.Speed = 14f;
                        break;
                    case "Druid":
                        c.ResourceType = ResourceType.Mana;
                        c.MaxHp = 96;  c.Hp = 96;  c.MaxMana = 140; c.Mana = 140;
                        c.Armor = 5;   c.Speed = 12f;
                        break;
                    default: // Monk
                        c.ResourceType = ResourceType.Energy;
                        c.MaxHp = 140; c.Hp = 140; c.MaxMana = 115; c.Mana = 115;
                        c.Armor = 5;   c.Speed = 10f;
                        break;
                }
            }

            return c;
        }

        // ── Helpers ────────────────────────────────────────────────────────
        /// <summary>
        /// Returns 2 randomly selected class names from the unlocked pool
        /// for the class selection screen.
        /// </summary>
        public static List<string> PickClassChoices(Random? rng = null)
        {
            DebugLogger.Log();
            rng ??= GameRandom.Create("Menu:ClassChoices");
            var pool    = new List<string>(UnlockedClasses);
            DebugLogger.Log("Unlocked pool: " + string.Join(", ", UnlockedClasses));
           
            var choices = new List<string>();
            
            int count   = Math.Min(2, pool.Count);
            for (int i = 0; i < count; i++)
            {
                int idx = rng.Next(pool.Count);
                choices.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            DebugLogger.Log("Class choices selected: " + string.Join(", ", choices));
            return choices;
        }

        public static string ClassDescription(string className)
        {
            DebugLogger.Log();
            var def = ClassDefinitionLoader.GetDefinition(className);
            if (def != null && !string.IsNullOrEmpty(def.Description))
                return def.Description;

            // Fallback for any class not yet in the JSON
            return className switch
            {
                "Monk"    => "A disciplined martial artist. Balanced offense and defense with healing abilities.",
                "Warrior" => "A heavily armored fighter. High health and armor, lower spell power.",
                "Mage"    => "A master of arcane arts. High burst damage and mana, but fragile.",
                "Rogue"   => "A swift assassin. High critical strike chance and speed, moderate health.",
                "Druid"   => "A shapeshifter of the wild. Casts nature magic, then turns into a bear to take hits or a cat to shred.",
                _         => "An unknown class.",
            };
        }
    }
}
