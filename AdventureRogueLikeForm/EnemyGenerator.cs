using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AdventureRogueLike
{
    public static class EnemyGenerator
    {
        private static Random random = new Random();

        public static Enemy GenerateEnemy(int worldLevel, Character player, Biome biome = null)
        {
            // 1. Determine enemy class (e.g. Warrior, Shaman, etc.)
            string enemyClass = GetRandomFromList(EnemyPools.Classes);

            // 2. Determine enemy type — biome-weighted if a biome is provided
            string enemyType = biome != null
                ? GetWeightedType(biome, EnemyPools.Types)
                : GetRandomFromList(EnemyPools.Types);

            // 3. Optionally assign a prefix and suffix
            string prefix = random.NextDouble() < 0.5 ? GetRandomFromList(EnemyPools.Prefixes) : null;
            string suffix = random.NextDouble() < 0.5 ? GetRandomFromList(EnemyPools.Suffixes) : null;

            // 4. Possibly make the enemy elite (low chance, or increase with worldLevel)
            bool isElite = random.NextDouble() < (0.05 + 0.01 * worldLevel);

            // 5. Construct full enemy name
            string name = (isElite ? "Elite " : "") +
                          (prefix != null ? prefix + " " : "") +
                          (suffix != null ? suffix + " " : "") +
                          enemyType + " " + enemyClass;

            // 6. Base stats
            int baseHP = 50 + 10 * worldLevel;
            int baseAtk = 10 + 2 * worldLevel;
            int baseDef = 5 + worldLevel;
            int baseSpd = 5 + random.Next(worldLevel);

            // 7. Apply modifiers (if present)
            if (prefix != null) ApplyModifierStats(ref baseHP, ref baseAtk, ref baseDef, ref baseSpd, prefix);
            if (suffix != null) ApplyModifierStats(ref baseHP, ref baseAtk, ref baseDef, ref baseSpd, suffix);
            if (isElite)
            {
                baseHP = (int)(baseHP * 1.5);
                baseAtk = (int)(baseAtk * 1.5);
                baseDef = (int)(baseDef * 1.5);
                baseSpd += 2;
            }

            // 8. Return the generated enemy object
            return new Enemy(name, enemyClass, enemyType, baseHP, baseAtk, baseDef, baseSpd, isElite);
        }

        private static string GetRandomFromList(List<string> list)
        {
            return list[random.Next(list.Count)];
        }

        /// <summary>
        /// Picks an enemy type using biome weights.
        /// Types in the biome's EnemyTypeWeights get their specified weight;
        /// all other types in the pool default to weight 1.
        /// </summary>
        private static string GetWeightedType(Biome biome, List<string> allTypes)
        {
            var weighted = new List<string>();
            foreach (var type in allTypes)
            {
                int w = biome.EnemyTypeWeights.TryGetValue(type, out int bw) ? bw : 1;
                for (int i = 0; i < w; i++)
                    weighted.Add(type);
            }
            return weighted[random.Next(weighted.Count)];
        }

        private static void ApplyModifierStats(ref int hp, ref int atk, ref int def, ref int spd, string modifier)
        {
            // Placeholder logic: expand this later with your specific prefix/suffix rules
            switch (modifier.ToLower())
            {
                case "mythic":
                    hp += 30;
                    atk += 10;
                    def += 10;
                    spd += 3;
                    break;
                case "vengeful":
                    atk += 15;
                    break;
                case "fast":
                    spd += 5;
                    break;
                default:
                    break; // no change
            }
        }
    }

    public static class EnemyPools
    {
        public static List<string> Prefixes = new List<string>   {
            "Mythic", "Fast", "Cursed", "Savage", "Vengeful", "Bloodthirsty", "Reckless", "Frenzied",
            "Cunning", "Ambushing", "Berserk", "Feral", "Rabid", "Swift", "Sluggish", "Agile", "Nimble",
            "Phantom", "Charging", "Sturdy", "Resilient", "Durable", "Hardened", "Armored", "Ironclad",
            "Bulky", "Rocklike", "Enchanted", "Elemental", "Fiery", "Frozen", "Toxic", "Venomous",
            "Shifting", "Ethereal", "Healing", "Shielding", "Empowering", "Summoning", "Channeling",
            "Buffing", "Infecting", "Haunting"
        };
        public static List<string> Suffixes = new List<string> {
            "Vengeful", "Rotting", "Flaming", "Enraged", "Savage", "Cursed", "Deceptive", "Territorial",
            "Blazing", "Frozen", "Toxic", "Shadowed", "Twisting", "Piercing", "Crushing", "Shocking",
            "Dazing", "Lurking", "Echoing", "Howling", "Burning", "Chilling", "Stunning", "Infectious",
            "Withering", "Reaping"
        };
        public static List<string> Classes = new List<string> {
            "Warrior", "Shaman", "Mage", "Rogue", "Cleric", "Necromancer", "Berserker", "Archer",
            "Assassin", "Monk", "Druid", "Paladin", "Sorcerer", "Hunter"
        };
        public static List<string> Types = new List<string>  {
            // Fantasy Creatures
            "Goblin", "Troll", "Ogre", "Skeleton", "Zombie", "Wraith", "Ghost", "Vampire", "Werewolf",
            "Yeti", "Cyclops", "Harpy", "Minotaur", "Golem", "Dragon", "Wyvern", "Chimera", "Kraken",
            "Naga", "Lich", "Specter", "Imp", "Banshee", "Fairy", "Unicorn", "Basilisk", "Griffin",
            "Phoenix", "Demon", "Djinn", "Serpent", "Slime", "Shadowbeast", "Construct", "Puppet",
            "Scarecrow", "Shroomkin", "Frostfang", "Emberling", "Dustling",

            // Real-world Dangerous Animals
            "Wolf", "Bear", "Lion", "Tiger", "Leopard", "Hyena", "Crocodile", "Alligator", "Shark",
            "Orca", "Komodo Dragon", "Boar", "Wolverine", "Honey Badger", "Rattlesnake", "Cobra",
            "Scorpion", "Tarantula", "Eagle", "Falcon", "Hawk", "Jaguar", "Cougar", "Bull", "Ram",
            "Piranha", "Tasmanian Devil", "Moray Eel", "Baboon"
        }; // Pull from your type pool
    }

    public class Enemy
    {
        public string Name;
        public string Class;
        public string Type;
        public int HP;
        public int Atk;
        public int Def;
        public int Spd;
        public bool IsElite;

        public Enemy(string name, string @class, string type, int hp, int atk, int def, int spd, bool isElite)
        {
            Name = name;
            Class = @class;
            Type = type;
            HP = hp;
            Atk = atk;
            Def = def;
            Spd = spd;
            IsElite = isElite;
        }

        public override string ToString()
        {
            return $"{Name} [HP: {HP}, ATK: {Atk}, DEF: {Def}, SPD: {Spd}]" + (IsElite ? " [ELITE]" : "");
        }
    }
}
