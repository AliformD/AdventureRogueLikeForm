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
        private static Random DefaultRandom => GameRandom.Create("Enemy:Generator");

        /// <param name="rng">Optional random source (the fight simulator passes its own). Null = the run's.</param>
        public static Enemy GenerateEnemy(int worldLevel, Character player, Biome? biome = null, EnemyTier tier = EnemyTier.Normal, Random? rng = null)
        {
            DebugLogger.Log();
            var random = rng ?? DefaultRandom;
            // 1. Determine enemy class (e.g. Warrior, Shaman, etc.)
            string enemyClass = GetRandomFromList(EnemyPools.Classes, random);

            // 2. Determine enemy type — biome-weighted if a biome is provided
            string enemyType = biome != null
                ? GetWeightedType(biome, EnemyPools.Types, random)
                : GetRandomFromList(EnemyPools.Types, random);

            // 3. Optionally assign a prefix and suffix
            string? prefix = random.NextDouble() < 0.08 ? GetRandomFromList(EnemyPools.Prefixes, random) : null;
            string? suffix = random.NextDouble() < 0.08 ? GetRandomFromList(EnemyPools.Suffixes, random) : null;

            // 4. Construct full enemy name based on tier passed by the caller
            bool isElite = tier == EnemyTier.Elite || tier == EnemyTier.Legendary;
            string name = (tier == EnemyTier.Legendary ? "Legendary " : "")
                        + (tier == EnemyTier.Elite      ? "Elite "     : "")
                        + (prefix != null ? prefix + " " : "")
                        + (suffix != null ? suffix + " " : "")
                        + enemyType + " " + enemyClass;

            // 5. Base stats, from the enemy's own level (your level -1 to +2, elites +1 more).
            //    Speed is on the same scale as the player's: around a typical class at
            //    that level, rolled between 85% and 105% of it.
            int level = EnemyScaling.RollLevel(worldLevel, tier, random);
            int baseHP = EnemyScaling.HpForLevel(level);
            int baseAtk = EnemyScaling.AttackForLevel(level);
            int baseDef = EnemyScaling.DefenseForLevel(level);
            int baseSpd = (int)(EnemyScaling.SpeedForLevel(level) * (0.85 + random.NextDouble() * 0.20));

            // 6. Apply modifiers (if present)
            if (prefix != null) ApplyModifierStats(ref baseHP, ref baseAtk, ref baseDef, ref baseSpd, prefix);
            if (suffix != null) ApplyModifierStats(ref baseHP, ref baseAtk, ref baseDef, ref baseSpd, suffix);

            // 7. Apply tier stat multipliers. Elites are tougher, but still a fair solo fight:
            //    mostly more HP (a longer fight), a bit more damage.
            if (tier == EnemyTier.Elite)
            {
                baseHP  = (int)(baseHP  * 1.5);
                baseAtk = (int)(baseAtk * 1.25);
                baseDef = (int)(baseDef * 1.25);
                baseSpd += 1;
            }
            else if (tier == EnemyTier.Legendary)
            {
                baseHP  *= 2;
                baseAtk = (int)(baseAtk * 1.5);
                baseDef = (int)(baseDef * 1.5);
                baseSpd += 2;
            }

            // 8. Build the enemy, then add crit, dodge, and its type/prefix abilities
            var enemy = new Enemy(name, enemyClass, enemyType, baseHP, baseAtk, baseDef, Math.Max(1, baseSpd), isElite)
            {
                Level = level,
                CritChance = tier switch { EnemyTier.Legendary => 0.15, EnemyTier.Elite => 0.12, _ => 0.10 },
                DodgeChance = enemyClass is "Rogue" or "Assassin" or "Monk" ? 0.10 : 0.05,
            };
            EnemyAttributes.Apply(enemy, enemyType, prefix, suffix);
            EnemySpellLibrary.Apply(enemy, enemyType, prefix, suffix);
            return enemy;
        }

        private static string GetRandomFromList(List<string> list, Random random)
        {
            DebugLogger.Log();
            return list[random.Next(list.Count)];
        }

        /// <summary>
        /// Picks an enemy type using biome weights.
        /// Types in the biome's EnemyTypeWeights get their specified weight;
        /// all other types in the pool default to weight 1.
        /// </summary>
        private static string GetWeightedType(Biome biome, List<string> allTypes, Random random)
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

        /// <summary>Enemy level. Used for its stats and speed.</summary>
        public int Level = 1;

        /// <summary>Chance (0-1) for the enemy's attacks to crit.</summary>
        public double CritChance = 0.12;

        /// <summary>Chance (0-1) to dodge your melee and dodgeable attacks.</summary>
        public double DodgeChance;

        /// <summary>Damage resistance by school, in % (100 = immune, negative = takes extra).</summary>
        public Dictionary<SpellSchool, int> Resistances = new();

        /// <summary>CC families this enemy ignores (e.g. undead ignore Fear).</summary>
        public HashSet<CcFamily> CcImmunities = new();

        /// <summary>% of max HP healed at the end of each round (e.g. trolls).</summary>
        public int RegenPercent;

        /// <summary>Extra effects the enemy's hits can apply (e.g. Toxic = poison).</summary>
        public List<EnemyOnHitEffect> OnHitEffects = new();

        /// <summary>Spells this enemy can cast (see enemy_spells.json). Empty = basic attacks only.</summary>
        public List<Spell> Spells = new();

        /// <summary>True for bosses: <see cref="Spells"/> is a move script used in order, not a kit to choose from.</summary>
        public bool UsesScript;

        /// <summary>Resistance to a school in %, 0 if none.</summary>
        public int GetResistance(SpellSchool school)
            => Resistances.TryGetValue(school, out int r) ? r : 0;

        /// <summary>Melee, ranged or caster, based on the enemy's class.</summary>
        public AttackStyle Style => CrowdControl.GetAttackStyle(Class);

        /// <summary>The school of this enemy's attacks (Physical unless it is a caster).</summary>
        public SpellSchool AttackSchool => CrowdControl.GetAttackSchool(Class);

        public bool IsCaster => Style == AttackStyle.Caster;

        /// <summary>Chance to parry your melee attacks: 5% for melee fighters, like Classic mobs.</summary>
        public double ParryChance => Style == AttackStyle.Melee ? 0.05 : 0;

        /// <summary>
        /// What the enemy's 100-point resource bar is, from its class: casters use mana,
        /// Warriors and Berserkers anger, Rogues, Assassins and Monks energy, Hunters and Archers focus.
        /// </summary>
        public ResourceType ResourceType => ResourceFor(Class);

        /// <summary>The resource's name for the fight screen and log, e.g. "Mana".</summary>
        public string ResourceName => ResourceType.ToString();

        public static ResourceType ResourceFor(string? enemyClass) => enemyClass switch
        {
            "Warrior" or "Berserker"           => ResourceType.Anger,
            "Rogue" or "Assassin" or "Monk"    => ResourceType.Energy,
            "Hunter" or "Archer"               => ResourceType.Focus,
            _                                  => ResourceType.Mana,
        };

        /// <summary>Chance to block with a shield: 5% for Warriors and Paladins.</summary>
        public double BlockChance => Class is "Warrior" or "Paladin" ? 0.05 : 0;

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
            return $"{Name} [Lv {Level}, HP: {HP}, ATK: {Atk}, DEF: {Def}, SPD: {Spd}]" + (IsElite ? " [ELITE]" : "");
        }
    }
}
