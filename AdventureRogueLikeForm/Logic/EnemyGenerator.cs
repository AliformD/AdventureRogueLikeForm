using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AdventureRogueLikeForm.Logic
{
    public enum EnemyTier
    {
        Normal,
        Elite,
        Legendary,
    }

    public static class EnemyGenerator
    {
        private static Random random = new Random();

        public static Enemy GenerateEnemy(int worldLevel, Character player, Biome? biome = null, EnemyTier tier = EnemyTier.Normal)
        {
            DebugLogger.Log();
            // 1. Determine enemy class (e.g. Warrior, Shaman, etc.)
            string enemyClass = GetRandomFromList(EnemyPools.Classes);

            // 2. Determine enemy type — biome-weighted if a biome is provided
            string enemyType = biome != null
                ? GetWeightedType(biome, EnemyPools.Types)
                : GetRandomFromList(EnemyPools.Types);

            // 3. Optionally assign a prefix and suffix
            string? prefix = random.NextDouble() < 0.08 ? GetRandomFromList(EnemyPools.Prefixes) : null;
            string? suffix = random.NextDouble() < 0.08 ? GetRandomFromList(EnemyPools.Suffixes) : null;

            // 4. Construct full enemy name based on tier passed by the caller
            bool isElite = tier == EnemyTier.Elite || tier == EnemyTier.Legendary;
            string name = (tier == EnemyTier.Legendary ? "Legendary " : "")
                        + (tier == EnemyTier.Elite      ? "Elite "     : "")
                        + (prefix != null ? prefix + " " : "")
                        + (suffix != null ? suffix + " " : "")
                        + enemyType + " " + enemyClass;

            // 5. Base stats
            int baseHP = 50 + 10 * worldLevel;
            int baseAtk = 10 + 2 * worldLevel;
            int baseDef = 5 + worldLevel;
            int baseSpd = 5 + random.Next(worldLevel);

            // 6. Apply modifiers (if present)
            if (prefix != null) ApplyModifierStats(ref baseHP, ref baseAtk, ref baseDef, ref baseSpd, prefix);
            if (suffix != null) ApplyModifierStats(ref baseHP, ref baseAtk, ref baseDef, ref baseSpd, suffix);

            // 7. Apply tier stat multipliers
            if (tier == EnemyTier.Elite)
            {
                baseHP  = (int)(baseHP  * 1.5);
                baseAtk = (int)(baseAtk * 1.5);
                baseDef = (int)(baseDef * 1.5);
                baseSpd += 2;
            }
            else if (tier == EnemyTier.Legendary)
            {
                baseHP  *= 2;
                baseAtk *= 2;
                baseDef *= 2;
                baseSpd += 5;
            }

            // 8. Return the generated enemy object
            return new Enemy(name, enemyClass, enemyType, baseHP, baseAtk, baseDef, baseSpd, isElite);
        }

        private static string GetRandomFromList(List<string> list)
        {
            DebugLogger.Log();
            return list[random.Next(list.Count)];
        }

        /// <summary>
        /// Picks an enemy type using biome weights.
        /// Types in the biome's EnemyTypeWeights get their specified weight;
        /// all other types in the pool default to weight 1.
        /// </summary>
        private static string GetWeightedType(Biome biome, List<string> allTypes)
        {
            DebugLogger.Log();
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
            DebugLogger.Log();
            switch (modifier.ToLower())
            {
                // ── Offensive ────────────────────────────────────────
                case "savage":        atk += 12;                          break;
                case "bloodthirsty":  atk += 10; hp += 5;                break;
                case "reckless":      atk += 18; def -= 5;               break;
                case "frenzied":      atk += 15; spd += 3;               break;
                case "berserk":       atk += 20; def -= 8;               break;
                case "feral":         atk += 12; spd += 2;               break;
                case "rabid":         atk += 14;                          break;
                case "vengeful":      atk += 15;                          break;

                // ── Speed / Evasion ──────────────────────────────────
                case "fast":          spd += 5;                           break;
                case "swift":         spd += 7;                           break;
                case "agile":         spd += 5;  def += 3;               break;
                case "nimble":        spd += 4;  def += 5;               break;
                case "cunning":       spd += 3;  atk += 5;               break;
                case "ambushing":     spd += 6;  atk += 8;               break;
                case "charging":      spd += 4;  atk += 6;               break;

                // ── Tanky ────────────────────────────────────────────
                case "sturdy":        hp += 10;  def += 5;               break;
                case "resilient":     hp += 15;  def += 8;               break;
                case "durable":       hp += 20;  def += 3;               break;
                case "hardened":      hp += 5;   def += 10;              break;
                case "armored":       def += 12;                          break;
                case "ironclad":      hp += 8;   def += 15;              break;
                case "bulky":         hp += 25;                           break;
                case "rocklike":      hp += 15;  def += 12; spd -= 3;    break;

                // ── Mythic / Magic / Special ─────────────────────────
                case "mythic":        hp += 30;  atk += 10; def += 10; spd += 3; break;
                case "cursed":        atk += 8;  spd += 5;               break;
                case "phantom":       spd += 5;  hp -= 10;               break;
                case "enchanted":     atk += 10; def += 5;               break;
                case "elemental":     atk += 12; spd += 3;               break;
                case "fiery":         atk += 15;                          break;
                case "frozen":        def += 5;  atk += 3; spd -= 2;     break;
                case "toxic":         atk += 8;                           break;
                case "venomous":      atk += 10;                          break;
                case "shifting":      spd += 6;                           break;
                case "ethereal":      spd += 8;  hp -= 5;                break;
                case "healing":       hp += 20;                           break;
                case "shielding":     def += 15;                          break;
                case "empowering":    atk += 10; def += 5;               break;
                case "summoning":     hp += 15;  atk += 5;               break;
                case "channeling":    atk += 8;  def += 3;               break;
                case "buffing":       atk += 5;  def += 5; hp += 5;      break;
                case "infecting":     atk += 10;                          break;
                case "haunting":      atk += 5;  spd += 3;               break;
                case "sluggish":      hp += 20;  def += 8; spd -= 5;     break;

                // ── Suffixes (also match as prefixes when shared names) ──
                case "rotting":       atk += 6;                           break;
                case "flaming":       atk += 12;                          break;
                case "enraged":       atk += 18; def -= 3;               break;
                case "deceptive":     spd += 5;  atk += 5;               break;
                case "territorial":   def += 8;  hp += 5;                break;
                case "blazing":       atk += 14;                          break;
                case "shadowed":      spd += 5;  atk += 3;               break;
                case "twisting":      spd += 4;  atk += 4;               break;
                case "piercing":      atk += 10; def -= 3;               break;
                case "crushing":      atk += 15;                          break;
                case "shocking":      atk += 8;  spd += 3;               break;
                case "dazing":        atk += 5;                           break;
                case "lurking":       spd += 6;                           break;
                case "echoing":       atk += 5;  hp += 5;                break;
                case "howling":       atk += 10;                          break;
                case "burning":       atk += 12;                          break;
                case "chilling":      def += 5;  hp += 3;                break;
                case "stunning":      atk += 5;  def += 3;               break;
                case "infectious":    atk += 8;                           break;
                case "withering":     atk += 6;                           break;
                case "reaping":       atk += 14;                          break;

                default:
                    break;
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

        /// <summary>Melee, ranged or caster, based on the enemy's class.</summary>
        public AttackStyle Style => CrowdControl.GetAttackStyle(Class);

        /// <summary>The school of this enemy's attacks (Physical unless it is a caster).</summary>
        public SpellSchool AttackSchool => CrowdControl.GetAttackSchool(Class);

        public bool IsCaster => Style == AttackStyle.Caster;

        public Enemy(string name, string @class, string type, int hp, int atk, int def, int spd, bool isElite)
        {
            DebugLogger.Log();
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
            DebugLogger.Log();
            return $"{Name} [HP: {HP}, ATK: {Atk}, DEF: {Def}, SPD: {Spd}]" + (IsElite ? " [ELITE]" : "");
        }
    }
}
