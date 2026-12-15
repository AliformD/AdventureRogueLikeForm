using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Shape of Data/enemy_spells.json. Enemy spells use the same <see cref="Spell"/>
    /// format as player spells. The "kits" say which spells each creature type,
    /// enemy class and name prefix gets.
    /// </summary>
    public class EnemySpellFile
    {
        public List<Spell> Spells { get; set; } = new();
        /// <summary>Creature type (e.g. "Naga") to spell names.</summary>
        public Dictionary<string, List<string>> Types { get; set; } = new();
        /// <summary>Enemy class (e.g. "Mage") to spell names.</summary>
        public Dictionary<string, List<string>> Classes { get; set; } = new();
        /// <summary>Prefix or suffix (e.g. "Healing") to spell names.</summary>
        public Dictionary<string, List<string>> Modifiers { get; set; } = new();
        /// <summary>Boss name (e.g. "Ice Wyrm") to its move script, in the order it uses them (3-5 moves).</summary>
        public Dictionary<string, List<string>> Bosses { get; set; } = new();
    }

    /// <summary>
    /// Loads enemy_spells.json and gives enemies their spell kits.
    /// Enemy spells scale from the enemy's Atk: a spell's attack/spell power modifier
    /// is multiplied by Atk, so a 1.2 modifier hits for about 120% of a normal attack.
    /// </summary>
    public static class EnemySpellLibrary
    {
        /// <summary>An enemy never carries more than this many spells.</summary>
        public const int MaxKitSize = 4;

        private static Dictionary<string, Spell> _spells = new(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, List<string>> _types = new(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, List<string>> _classes = new(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, List<string>> _modifiers = new(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, List<string>> _bosses = new(StringComparer.OrdinalIgnoreCase);

        public static bool IsLoaded { get; private set; }

        public static void Load(string filePath, IEnumerable<Spell>? playerSpells = null)
        {
            try
            {
                var file = JsonConvert.DeserializeObject<EnemySpellFile>(File.ReadAllText(filePath))
                           ?? new EnemySpellFile();
                Use(file, playerSpells);
                Console.WriteLine($"[EnemySpellLibrary] Loaded {_spells.Count} enemy spells.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[EnemySpellLibrary] Failed to load {filePath}: {ex.Message}");
            }
        }

        /// <summary>Uses already-parsed data (handy for tests).</summary>
        public static void Use(EnemySpellFile file, IEnumerable<Spell>? playerSpells = null)
        {
            // Built aside and swapped in at the end, so nothing reading the library ever sees it half-filled.
            var spells = new Dictionary<string, Spell>(StringComparer.OrdinalIgnoreCase);

            // Enemies can also borrow a player spell by name. Their own spells win.
            if (playerSpells != null)
                foreach (var spell in playerSpells.Where(s => !string.IsNullOrWhiteSpace(s.SpellName)))
                    spells.TryAdd(spell.SpellName, spell);
            foreach (var spell in file.Spells.Where(s => !string.IsNullOrWhiteSpace(s.SpellName)))
                spells[spell.SpellName] = spell;
            _spells = spells;

            _types = new Dictionary<string, List<string>>(file.Types, StringComparer.OrdinalIgnoreCase);
            _classes = new Dictionary<string, List<string>>(file.Classes, StringComparer.OrdinalIgnoreCase);
            _modifiers = new Dictionary<string, List<string>>(file.Modifiers, StringComparer.OrdinalIgnoreCase);
            _bosses = new Dictionary<string, List<string>>(file.Bosses, StringComparer.OrdinalIgnoreCase);
            IsLoaded = true;
        }

        public static Spell? Find(string name)
            => _spells.TryGetValue(name, out var spell) ? spell : null;

        /// <summary>
        /// Gives the enemy its spells. Its first class spell always comes first, so a Shaman always
        /// has a Shaman move and the name on the map means something. Then prefix spells (the special
        /// ones), then creature-type spells, then the rest of its class spells, with no repeats.
        /// </summary>
        public static void Apply(Enemy enemy, string type, params string?[] modifiers)
        {
            var names = new List<string>();
            _classes.TryGetValue(enemy.Class, out var classSpells);
            classSpells ??= new List<string>();

            names.AddRange(classSpells.Take(1));
            foreach (var mod in modifiers)
                if (mod != null && _modifiers.TryGetValue(mod, out var modSpells))
                    names.AddRange(modSpells);
            if (_types.TryGetValue(type, out var typeSpells))
                names.AddRange(typeSpells);
            names.AddRange(classSpells.Skip(1));

            foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (enemy.Spells.Count >= MaxKitSize) break;
                var spell = Find(name);
                if (spell != null) enemy.Spells.Add(spell);
            }
        }

        /// <summary>The spell names an enemy class always draws from (empty if none).</summary>
        public static IReadOnlyList<string> ClassKit(string enemyClass)
            => _classes.TryGetValue(enemyClass, out var names) ? names : new List<string>();

        /// <summary>
        /// Gives a boss its move script. The boss uses the moves in order, round after round,
        /// so a fight has a pattern you can learn. A boss with no script just attacks.
        /// </summary>
        public static void ApplyBossScript(Enemy boss)
        {
            if (!_bosses.TryGetValue(boss.Name, out var names)) return;
            foreach (var name in names)
            {
                var spell = Find(name);
                if (spell != null) boss.Spells.Add(spell);
            }
            boss.UsesScript = boss.Spells.Count > 0;
        }

        /// <summary>How hard a spell hits before armor: flat damage plus power modifier × the enemy's Atk.</summary>
        public static int GetPower(Spell spell, Enemy enemy)
        {
            float mod = spell.AttackPowerModifier ?? spell.SpellPowerModifier ?? 0f;
            return (spell.Damage ?? 0) + (int)(mod * enemy.Atk);
        }

        /// <summary>Damage per turn of a spell's DoT, scaled from the enemy's Atk.</summary>
        public static int GetDotPerTurn(Spell spell, Enemy enemy)
        {
            float mod = spell.DotDamageSPModifier ?? spell.DotDamageAPModifier ?? 0f;
            return Math.Max(1, (spell.DotDamage ?? 0) + (int)(mod * enemy.Atk));
        }
    }
}
