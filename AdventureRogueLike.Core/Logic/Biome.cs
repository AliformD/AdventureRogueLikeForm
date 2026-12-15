using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    public enum BiomeType
    {
        Forest,
        Tundra,
        Ocean,
        Volcano,
        Desert,
        Mountain,
        UndergroundCave
    }

    public class Biome
    {
        public BiomeType Type { get; }
        public string Name { get; }
        public string Description { get; }

        /// <summary>
        /// Enemy type strings mapped to relative spawn weight.
        /// Types not listed default to weight 1.
        /// </summary>
        public Dictionary<string, int> EnemyTypeWeights { get; }

        /// <summary>2–4 possible world boss names; one is chosen at random per run.</summary>
        public List<string> BossPool { get; }

        public Biome(BiomeType type, string name, string description,
            Dictionary<string, int> weights, List<string> bossPool)
        {
            DebugLogger.Log();
            Type             = type;
            Name             = name;
            Description      = description;
            EnemyTypeWeights = weights;
            BossPool         = bossPool;
        }
    }

    public static class BiomeDefinitions
    {
        public static readonly List<Biome> All = new List<Biome>
        {
            new Biome(
                BiomeType.Forest,
                "Ancient Forest",
                "A dense woodland teeming with cunning predators and nature spirits.",
                new Dictionary<string, int>
                {
                    ["Wolf"]       = 8, ["Boar"]      = 7, ["Bear"]      = 6,
                    ["Goblin"]     = 8, ["Fairy"]      = 4, ["Griffin"]   = 5,
                    ["Shroomkin"]  = 6, ["Unicorn"]    = 3, ["Harpy"]     = 4,
                    ["Werewolf"]   = 5, ["Serpent"]    = 4,
                },
                new List<string> { "Ancient Oak Golem", "Forest Dryad" }
            ),

            new Biome(
                BiomeType.Tundra,
                "Frozen Tundra",
                "A vast frozen wasteland where only the strongest survive.",
                new Dictionary<string, int>
                {
                    ["Yeti"]       = 10, ["Frostfang"]  = 9, ["Wolf"]     = 7,
                    ["Bear"]       = 6,  ["Wolverine"]  = 5, ["Eagle"]    = 4,
                    ["Wraith"]     = 4,  ["Ghost"]      = 4,
                },
                new List<string> { "Glacial Yeti", "Ice Wyrm" }
            ),

            new Biome(
                BiomeType.Ocean,
                "Stormy Ocean",
                "Treacherous open seas patrolled by ancient maritime terrors.",
                new Dictionary<string, int>
                {
                    ["Shark"]      = 9, ["Orca"]       = 7, ["Kraken"]   = 6,
                    ["Naga"]       = 6, ["Piranha"]     = 6, ["Moray Eel"] = 5,
                    ["Serpent"]    = 5, ["Chimera"]     = 3,
                },
                new List<string> { "Abyssal Kraken", "Sea Serpent" }
            ),

            new Biome(
                BiomeType.Volcano,
                "Volcanic Wastes",
                "Rivers of lava and ash clouds shelter fire-born creatures.",
                new Dictionary<string, int>
                {
                    ["Emberling"]  = 10, ["Dragon"]    = 7, ["Wyvern"]   = 6,
                    ["Phoenix"]    = 6,  ["Demon"]     = 6, ["Chimera"]  = 5,
                    ["Imp"]        = 5,  ["Basilisk"]  = 4,
                },
                new List<string> { "Cinderwing Dragon", "Lava Titan" }
            ),

            new Biome(
                BiomeType.Desert,
                "Scorched Desert",
                "Endless dunes hiding venomous beasts and ancient djinn.",
                new Dictionary<string, int>
                {
                    ["Scorpion"]   = 9, ["Dustling"]  = 8, ["Cobra"]    = 7,
                    ["Djinn"]      = 6, ["Basilisk"]  = 6, ["Lion"]     = 5,
                    ["Hyena"]      = 5, ["Crocodile"] = 4, ["Vampire"]  = 3,
                },
                new List<string> { "Sand Djinn Overlord", "Desert Drake" }
            ),

            new Biome(
                BiomeType.Mountain,
                "Shattered Peaks",
                "Jagged mountain ranges home to giant predators and stone titans.",
                new Dictionary<string, int>
                {
                    ["Griffin"]    = 8, ["Golem"]     = 7, ["Eagle"]    = 6,
                    ["Cyclops"]    = 6, ["Ram"]       = 5, ["Bear"]     = 5,
                    ["Wyvern"]     = 4, ["Harpy"]     = 4, ["Lion"]     = 3,
                },
                new List<string> { "Stone Colossus", "Mountain Wyvern" }
            ),

            new Biome(
                BiomeType.UndergroundCave,
                "Underground Cave",
                "Pitch-dark caverns filled with undead and venomous horrors.",
                new Dictionary<string, int>
                {
                    ["Zombie"]     = 8, ["Skeleton"]  = 8, ["Lich"]     = 6,
                    ["Specter"]    = 6, ["Wraith"]    = 6, ["Ghost"]    = 5,
                    ["Vampire"]    = 5, ["Scorpion"]  = 4, ["Tarantula"] = 4,
                    ["Imp"]        = 4, ["Banshee"]   = 5,
                },
                new List<string> { "The Undying Lich", "Cave Basilisk" }
            ),
        };
    }
}
