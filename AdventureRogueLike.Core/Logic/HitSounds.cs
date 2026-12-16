using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>The kind of hit, so each one can have its own sound and number colour (Work Notes 6).</summary>
    public enum HitKind
    {
        Generic,
        // Magic schools (and a few flavours inside them)
        Fire, Frost, Water, Nature, Poison, Lightning, Shadow, Curse, Holy, Arcane,
        // Physical
        Sword, Dagger, Blunt, Axe, Arrow, Unarmed, Claw, Bleed,
    }

    /// <summary>
    /// Works out what kind of hit happened in one step of a round, from the combat log.
    /// No UI code here, so it can be tested.
    /// </summary>
    public static class HitSounds
    {
        /// <summary>The sound for each kind of hit.</summary>
        public static SoundRole SoundFor(HitKind kind) => kind switch
        {
            HitKind.Fire      => SoundRole.HitFire,
            HitKind.Frost     => SoundRole.HitFrost,
            HitKind.Water     => SoundRole.HitWater,
            HitKind.Nature    => SoundRole.HitNature,
            HitKind.Poison    => SoundRole.HitPoison,
            HitKind.Lightning => SoundRole.HitLightning,
            HitKind.Shadow    => SoundRole.HitShadow,
            HitKind.Curse     => SoundRole.HitCurse,
            HitKind.Holy      => SoundRole.HitHoly,
            HitKind.Arcane    => SoundRole.HitArcane,
            HitKind.Sword     => SoundRole.HitSword,
            HitKind.Dagger    => SoundRole.HitDagger,
            HitKind.Blunt     => SoundRole.HitBlunt,
            HitKind.Axe       => SoundRole.HitAxe,
            HitKind.Arrow     => SoundRole.HitArrow,
            HitKind.Unarmed   => SoundRole.HitUnarmed,
            HitKind.Claw      => SoundRole.HitClaw,
            HitKind.Bleed     => SoundRole.HitBleed,
            _                 => SoundRole.PlayerHit,
        };

        /// <summary>The kind of hit a spell or ability makes.</summary>
        public static HitKind ForSpell(Spell spell, string casterClass, string? weaponType)
        {
            string n = spell.SpellName.ToLowerInvariant();
            switch (spell.School)
            {
                case SpellSchool.Fire:   return HitKind.Fire;
                case SpellSchool.Arcane: return HitKind.Arcane;
                case SpellSchool.Holy:   return HitKind.Holy;
                case SpellSchool.Frost:
                    return Has(n, "water", "wave", "tide", "ocean", "splash") ? HitKind.Water : HitKind.Frost;
                case SpellSchool.Nature:
                    if (Has(n, "lightning", "shock", "thunder", "storm", "chain")) return HitKind.Lightning;
                    if (Has(n, "poison", "venom", "sting", "toxic", "spit")) return HitKind.Poison;
                    if (Has(n, "water", "wave", "tide")) return HitKind.Water;
                    return HitKind.Nature;
                case SpellSchool.Shadow:
                    return Has(n, "curse", "bane", "hex", "agony", "doom", "corruption") ? HitKind.Curse : HitKind.Shadow;
            }

            // Physical
            if (Has(n, "rend", "rupture", "garrote", "bleed", "lacerate")) return HitKind.Bleed;
            if (Has(n, "poison", "venom")) return HitKind.Poison;
            if (Has(n, "shot", "arrow")) return HitKind.Arrow;
            if (!spell.UsesWeapon) return HitKind.Unarmed;
            return ForWeapon(casterClass, weaponType);
        }

        /// <summary>A plain weapon swing, from the weapon (or the class when there is none).</summary>
        public static HitKind ForWeapon(string casterClass, string? weaponType)
        {
            string w = (weaponType ?? "").ToLowerInvariant();
            if (w.Contains("dagger")) return HitKind.Dagger;
            if (w.Contains("mace") || w.Contains("staff")) return HitKind.Blunt;
            if (w.Contains("axe") || w.Contains("polearm")) return HitKind.Axe;
            if (w.Contains("bow") || w.Contains("gun")) return HitKind.Arrow;
            if (w.Contains("sword")) return HitKind.Sword;
            return casterClass switch
            {
                "Rogue"            => HitKind.Dagger,
                "Monk" or "Druid"  => HitKind.Unarmed,
                "Hunter"           => HitKind.Arrow,
                "Warrior"          => HitKind.Sword,
                "Paladin" or "Shaman" or "Priest" or "Mage" or "Warlock" => HitKind.Blunt,
                _                  => HitKind.Generic,
            };
        }

        /// <summary>An enemy's basic attack: beasts claw, casters use their school, the rest by class.</summary>
        public static HitKind ForEnemyAttack(Enemy enemy)
        {
            if (enemy.IsCaster)
                return ForSpell(new Spell { SpellName = "", School = enemy.AttackSchool }, enemy.Class, null);
            if (string.Equals(enemy.Type, "Beast", StringComparison.OrdinalIgnoreCase)) return HitKind.Claw;
            return ForWeapon(enemy.Class, null);
        }

        /// <summary>
        /// Reads the log lines of one step and works out what hit, or null if nothing did.
        /// Looks for "You cast X!", "Enemy casts X!", "Enemy attacks for", and "X DoT:" ticks.
        /// </summary>
        public static HitKind? FromLog(IEnumerable<LogEntry> entries, Character player, IReadOnlyList<Spell> loadout, Enemy enemy)
        {
            string? weapon = player.EquippedGear?.FirstOrDefault(g => !string.IsNullOrEmpty(g.WeaponType))?.WeaponType;
            foreach (var e in entries)
            {
                string t = e.Text;
                int i = t.IndexOf("You cast ", StringComparison.Ordinal);
                if (i >= 0)
                {
                    var spell = FindByName(loadout, Between(t, i + 9, '!'));
                    if (spell != null) return ForSpell(spell, player.ClassType, weapon);
                }
                i = t.IndexOf($"{enemy.Name} casts ", StringComparison.Ordinal);
                if (i >= 0)
                {
                    var spell = FindByName(enemy.Spells, Between(t, i + enemy.Name.Length + 7, '!'));
                    if (spell != null) return ForSpell(spell, enemy.Class, null);
                }
                if (t.Contains($"{enemy.Name} attacks for", StringComparison.Ordinal))
                    return ForEnemyAttack(enemy);
                i = t.IndexOf(" DoT:", StringComparison.Ordinal);
                if (i > 0)
                {
                    string name = t[..i].Trim();   // may start with an icon; FindByName matches the end
                    var spell = FindByName(loadout, name) ?? FindByName(enemy.Spells, name);
                    if (spell != null) return ForSpell(spell, "", null);
                }
            }
            return null;
        }

        /// <summary>
        /// The name of the spell cast in this step ("You cast Fireball!" → "Fireball"), or null when nothing was cast
        /// (a plain attack or a DoT tick). The fight screen uses it to find a spell's own effect, if it has one.
        /// </summary>
        public static string? CastName(IEnumerable<LogEntry> entries, Enemy enemy)
        {
            foreach (var e in entries)
            {
                string t = e.Text;
                int i = t.IndexOf("You cast ", StringComparison.Ordinal);
                if (i >= 0) return Between(t, i + 9, '!');
                i = t.IndexOf($"{enemy.Name} casts ", StringComparison.Ordinal);
                if (i >= 0) return Between(t, i + enemy.Name.Length + 7, '!');
            }
            return null;
        }

        private static Spell? FindByName(IEnumerable<Spell>? spells, string name)
            => spells?.FirstOrDefault(s => !string.IsNullOrEmpty(name) &&
                                           (name.EndsWith(s.SpellName, StringComparison.OrdinalIgnoreCase)));

        private static string Between(string text, int start, char end)
        {
            int stop = text.IndexOf(end, start);
            return stop > start ? text[start..stop].Trim() : text[start..].Trim();
        }

        private static bool Has(string text, params string[] words) => words.Any(text.Contains);
    }
}
