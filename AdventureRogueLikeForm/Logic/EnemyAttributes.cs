using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Something an enemy's hit can do besides damage, like a poison DoT.
    /// Example: Toxic enemies have a 30% chance to poison you for 3 turns.
    /// </summary>
    public class EnemyOnHitEffect
    {
        public string Name { get; set; } = "Poison";
        /// <summary>Chance per hit, 0-100.</summary>
        public int Chance { get; set; } = 100;
        /// <summary>Damage per tick as a % of the enemy's Atk.</summary>
        public int DamagePercentOfAtk { get; set; } = 20;
        public int Turns { get; set; } = 3;
    }

    /// <summary>
    /// What a creature type (e.g. Troll) or a name prefix (e.g. Toxic) adds to an enemy.
    /// Read from Data/enemy_attributes.json. Every field is optional.
    /// </summary>
    public class EnemyAttributeData
    {
        public int HpPercent { get; set; }
        public int AtkPercent { get; set; }
        public int DefPercent { get; set; }
        /// <summary>Flat speed change.</summary>
        public int Speed { get; set; }
        /// <summary>Extra dodge chance in % points.</summary>
        public int Dodge { get; set; }
        /// <summary>Resistance by school in %. 100 = immune, negative = weak to it.</summary>
        public Dictionary<SpellSchool, int> Resist { get; set; } = new();
        /// <summary>CC families it ignores, e.g. ["Fear", "Charm"].</summary>
        public List<CcFamily> CcImmune { get; set; } = new();
        /// <summary>% of max HP healed at the end of each round.</summary>
        public int RegenPercent { get; set; }
        public List<EnemyOnHitEffect> OnHit { get; set; } = new();
        /// <summary>Plain-English note for whoever edits the file. Not used by the game.</summary>
        public string Note { get; set; } = "";
    }

    public class EnemyAttributeFile
    {
        /// <summary>Keyed by creature type, e.g. "Troll".</summary>
        public Dictionary<string, EnemyAttributeData> Types { get; set; } = new();
        /// <summary>Keyed by prefix or suffix, e.g. "Toxic".</summary>
        public Dictionary<string, EnemyAttributeData> Modifiers { get; set; } = new();
    }

    /// <summary>
    /// Loads enemy_attributes.json and applies it to enemies:
    /// resistances, CC immunities, regen, dodge and on-hit effects.
    /// </summary>
    public static class EnemyAttributes
    {
        private static Dictionary<string, EnemyAttributeData> _types = new(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, EnemyAttributeData> _modifiers = new(StringComparer.OrdinalIgnoreCase);

        public static bool IsLoaded { get; private set; }

        public static void Load(string filePath)
        {
            try
            {
                var file = JsonConvert.DeserializeObject<EnemyAttributeFile>(File.ReadAllText(filePath))
                           ?? new EnemyAttributeFile();
                Use(file);
                Console.WriteLine($"[EnemyAttributes] Loaded {_types.Count} types and {_modifiers.Count} modifiers.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[EnemyAttributes] Failed to load {filePath}: {ex.Message}");
            }
        }

        /// <summary>Uses already-parsed data (handy for tests).</summary>
        public static void Use(EnemyAttributeFile file)
        {
            _types = new Dictionary<string, EnemyAttributeData>(file.Types, StringComparer.OrdinalIgnoreCase);
            _modifiers = new Dictionary<string, EnemyAttributeData>(file.Modifiers, StringComparer.OrdinalIgnoreCase);
            IsLoaded = true;
        }

        /// <summary>Applies the creature type and any prefixes/suffixes to an enemy.</summary>
        public static void Apply(Enemy enemy, string type, params string?[] modifiers)
        {
            if (_types.TryGetValue(type, out var typeData))
                ApplyOne(enemy, typeData);

            foreach (var mod in modifiers)
            {
                if (mod != null && _modifiers.TryGetValue(mod, out var modData))
                    ApplyOne(enemy, modData);
            }
        }

        private static void ApplyOne(Enemy enemy, EnemyAttributeData data)
        {
            enemy.HP  = Math.Max(1, enemy.HP  + enemy.HP  * data.HpPercent  / 100);
            enemy.Atk = Math.Max(1, enemy.Atk + enemy.Atk * data.AtkPercent / 100);
            enemy.Def = Math.Max(0, enemy.Def + enemy.Def * data.DefPercent / 100);
            enemy.Spd = Math.Max(1, enemy.Spd + data.Speed);
            enemy.DodgeChance = Math.Clamp(enemy.DodgeChance + data.Dodge / 100.0, 0.0, 0.5);

            foreach (var (school, amount) in data.Resist)
                enemy.Resistances[school] = enemy.GetResistance(school) + amount;
            foreach (var family in data.CcImmune)
                enemy.CcImmunities.Add(family);

            enemy.RegenPercent += data.RegenPercent;
            enemy.OnHitEffects.AddRange(data.OnHit);
        }
    }

    /// <summary>Level-based numbers shared by normal enemies and bosses.</summary>
    public static class EnemyScaling
    {
        /// <summary>
        /// A typical player's speed at this level (the middle of the 9 classes:
        /// about 13 at level 1, plus about 2 Haste per level).
        /// Enemies and bosses use this so their speed is on the same scale as yours.
        /// </summary>
        public static int SpeedForLevel(int level) => 11 + 2 * Math.Max(1, level);

        // Phase 7E-4: a same-level normal enemy should take about 4 to 7 of your
        // filler attacks to kill and take roughly half your HP if you trade blows.
        //
        // Phase 8E: Classic WoW pacing. In Classic a level 1 mob has a bit less health than you
        // and hits softly, so the first levels are easy; by about level 10 fights reach the
        // game's normal pace, and from there health and damage climb steadily, so you can
        // roughly tell a mob's level from its health. Here: levels 1 to 10 climb in a straight
        // line from an easy start (84 HP, 9 attack) up to the normal curve, which takes over at 10.

        /// <summary>From this level on, enemies use the normal curve.</summary>
        public const int RampEndLevel = 10;

        /// <summary>A normal enemy's max HP at this level, before type, prefix and tier changes.</summary>
        public static int HpForLevel(int level)
        {
            int hp = Ramp(level, HP_START, l => HP_BASE + HP_PER_LEVEL * l);
            if (level <= EarlyLevelEnd)
                hp = (int)Math.Round(hp * EarlyLevelHpFactor);
            return hp;
        }

        // Dec 2026 playtest: levels 1 to 3 felt slow, because the hero has the fewest spells
        // there. Enemies at these levels get 35% less health. From level 4 on the curve is unchanged.

        /// <summary>Enemies up to and including this level get <see cref="EarlyLevelHpFactor"/>.</summary>
        public const int EarlyLevelEnd = 3;

        /// <summary>Health multiplier for enemies at levels 1 to <see cref="EarlyLevelEnd"/> (35% less).</summary>
        public const double EarlyLevelHpFactor = 0.65;

        /// <summary>A normal enemy's attack at this level.</summary>
        public static int AttackForLevel(int level) => Ramp(level, ATK_START, l => ATK_BASE + ATK_PER_LEVEL * l);

        /// <summary>A normal enemy's defense at this level.</summary>
        public static int DefenseForLevel(int level) => 5 + Math.Max(1, level);

        private const int HP_START = 84, HP_BASE = 120, HP_PER_LEVEL = 18;
        private const int ATK_START = 9, ATK_BASE = 11, ATK_PER_LEVEL = 2;

        /// <summary>
        /// Below <see cref="RampEndLevel"/>: a straight line from <paramref name="start"/> at level 1 up to
        /// the normal curve's value at the ramp end. From the ramp end on: the normal curve.
        /// </summary>
        private static int Ramp(int level, int start, Func<int, int> curve)
        {
            level = Math.Max(1, level);
            if (level >= RampEndLevel) return curve(level);
            int end = curve(RampEndLevel);
            return start + (int)Math.Round((end - start) * (level - 1) / (double)(RampEndLevel - 1));
        }

        /// <summary>
        /// Enemy level, near your level: -1 (25%), same (45%), +1 (20%), +2 (10%).
        /// Elites and legendaries get +1 more.
        /// </summary>
        public static int RollLevel(int playerLevel, EnemyTier tier, Random rng)
        {
            int roll = rng.Next(100);
            int offset = roll < 25 ? -1 : roll < 70 ? 0 : roll < 90 ? 1 : 2;
            int level = playerLevel + offset;
            if (tier != EnemyTier.Normal) level += 1;
            return Math.Clamp(level, 1, 50);
        }
    }
}
