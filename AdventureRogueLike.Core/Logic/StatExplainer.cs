using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// The text for the hover boxes on the Character page: what a stat does, the formula,
    /// and the numbers for this hero (their class, level, gear and spells).
    ///
    /// Every number comes from the same code the fights use (CombatStatScaler, the damage
    /// formula in CombatEngine), so the boxes stay right when the rules change.
    ///
    /// Text rules are GameTooltip's: line 1 is the title, a "─" line is a divider,
    /// and a line starting with "+5" is drawn green.
    /// </summary>
    public static class StatExplainer
    {
        private const string Divider = "────────";
        private static CombatStatScaler Scaler => CombatStatScaler.Default;

        /// <summary>The hover text for one stat row, by the name shown on the Character page. Empty if unknown.</summary>
        public static string Explain(string stat, Character p) => stat switch
        {
            "Strength"     => Strength(p),
            "Dexterity"    => Dexterity(p),
            "Intellect"    => Intellect(p),
            "Attack Power" => AttackPower(p),
            "Spell Power"  => SpellPower(p),
            "Crit Chance"  => CritChance(p),
            "Crit Damage"  => CritDamage(p),
            "Haste"        => Haste(p),
            "Hit"          => Hit(p),
            "Armor"        => Armor(p),
            "Block"        => Block(p),
            "Dodge"        => Dodge(p),
            "Parry"        => Parry(p),
            "Leech"        => Leech(p),
            "Level"        => Lines("Level", "Each level gives more health, more of your class's stats and 1 talent point.",
                                    "Enemies are picked near your level, so they grow with you."),
            "Experience"   => Lines("Experience", "Win fights to earn experience. Fill the bar to reach the next level.",
                                    p.MaxLevel > 0 && p.Level >= p.MaxLevel ? "You are at the level cap, so experience turns into gold." : $"{Math.Max(0, p.XPToNextLevel - p.XP)} more to level {p.Level + 1}."),
            "Gold"         => Lines("Gold", "Spend it at camp in the shop, on spells and on crafting."),
            "Talent Points"=> Lines("Talent Points", "You get 1 each level. Spend them at camp on the Talents page."),
            "World bosses" => Lines("World bosses", "Each zone ends in a world boss. Beat all three to face the final boss."),
            _ => "",
        };

        // ── Primary stats ───────────────────────────────────────────────

        private static string Strength(Character p)
        {
            var l = new List<string> { "Strength", "Raw physical might." };
            l.Add(Divider);
            if (!p.UsesDexterityForAttackPower)
            {
                l.Add($"For a {p.ClassType}: 1 Strength = 1 Attack Power.");
                l.Add($"Your {p.Strength} Strength gives {p.Strength} of your {p.AttackPower} Attack Power.");
            }
            else
            {
                l.Add($"A {p.ClassType} gets Attack Power from Dexterity, not Strength,");
                l.Add("so Strength does not raise your damage.");
            }
            if (p.Block > 0)
                l.Add($"It also makes blocks bigger: every 10 Strength soaks 1 more damage (now {p.Strength / 10}).");
            return Join(l);
        }

        private static string Dexterity(Character p)
        {
            var l = new List<string> { "Dexterity", "Speed of hand and foot." };
            l.Add(Divider);
            if (p.UsesDexterityForAttackPower)
            {
                l.Add($"For a {p.ClassType}: 1 Dexterity = 1 Attack Power.");
                l.Add($"Your {p.Dexterity} Dexterity gives {p.Dexterity} of your {p.AttackPower} Attack Power.");
            }
            else
            {
                l.Add($"A {p.ClassType} gets Attack Power from Strength, not Dexterity,");
                l.Add("so Dexterity does not raise your damage.");
                l.Add("Rogues, Hunters, Monks and Druids use it instead.");
            }
            return Join(l);
        }

        private static string Intellect(Character p)
        {
            var l = new List<string> { "Intellect", "Magical power." };
            l.Add(Divider);
            l.Add("1 Intellect = 1 Spell Power, for every class.");
            l.Add($"Your {p.Intellect} Intellect gives {p.Intellect} of your {p.SpellPower} Spell Power.");
            l.Add(HasSpell(p, magic: true)
                ? "Spell Power makes your spells and heals stronger."
                : "None of your equipped spells use Spell Power yet.");
            return Join(l);
        }

        // ── Power ───────────────────────────────────────────────────────

        private static string AttackPower(Character p)
        {
            string from = p.UsesDexterityForAttackPower ? "Dexterity" : "Strength";
            int fromStat = p.UsesDexterityForAttackPower ? p.Dexterity : p.Strength;
            var l = new List<string>
            {
                "Attack Power",
                "Makes physical attacks hit harder.",
                Divider,
                $"Attack Power = {from} + bonus from gear and talents",
                $"= {fromStat} + {p.AttackPower - fromStat} = {p.AttackPower}",
                Divider,
                "Physical damage = spell damage + Attack Power × spell's AP number",
                "then ±25% random, minus the enemy's armor. Crits do double.",
            };
            l.AddRange(Examples(p, magic: false));
            return Join(l);
        }

        private static string SpellPower(Character p)
        {
            var l = new List<string>
            {
                "Spell Power",
                "Makes spells and heals stronger.",
                Divider,
                "Spell Power = Intellect + bonus from gear and talents",
                $"= {p.Intellect} + {p.SpellPower - p.Intellect} = {p.SpellPower}",
                Divider,
                "Spell damage = spell damage + Spell Power × spell's SP number",
                "then ±25% random, minus the enemy's resistance. Crits do double.",
            };
            l.AddRange(Examples(p, magic: true));
            return Join(l);
        }

        /// <summary>Up to 3 of the hero's equipped spells, worked through with real numbers.</summary>
        private static IEnumerable<string> Examples(Character p, bool magic)
        {
            var rows = new List<string>();
            foreach (var s in p.EquippedSpells ?? new List<Spell>())
            {
                if (s == null || (s.Damage ?? 0) <= 0) continue;
                bool physical = IsPhysical(s);
                float? mod = magic
                    ? s.SpellPowerModifier ?? (!physical ? s.ScalingModifier : null)
                    : s.AttackPowerModifier ?? (physical ? s.ScalingModifier : null);
                if (mod == null || mod <= 0) continue;
                int power = magic ? p.SpellPower : p.AttackPower;
                int total = s.Damage!.Value + (int)(mod.Value * power);
                rows.Add($"{s.SpellName}: {s.Damage} + {power} × {mod.Value:0.##} = {total}");
                if (rows.Count == 3) break;
            }
            if (rows.Count == 0) return new[] { Divider, $"None of your equipped spells use {(magic ? "Spell" : "Attack")} Power." };
            return new[] { Divider, "Your spells (before armor and random):" }.Concat(rows);
        }

        private static bool HasSpell(Character p, bool magic)
            => (p.EquippedSpells ?? new List<Spell>()).Any(s => s != null && (s.Damage ?? 0) + (s.HealAmount ?? 0) > 0 && IsPhysical(s) != magic);

        private static bool IsPhysical(Spell s) => s.SpellRange == "Melee" || s.School == SpellSchool.Physical;

        // ── Offense ─────────────────────────────────────────────────────

        private static string CritChance(Character p)
        {
            double now = p.CritChance;
            return Join(new List<string>
            {
                "Crit Chance",
                "The chance an attack, spell or heal is a critical hit for double.",
                Divider,
                $"{p.CritRating} crit rating = {now * 100:0.#}% at level {p.Level} (most is 40%).",
                $"Next point of rating: +{NextPoint(r => Scaler.GetCritChance(p.Level, r), p.CritRating) * 100:0.##}%.",
                "Each point gives a bit less than the one before.",
                Divider,
                $"Average damage boost from crits: {now * 100:0.#}% (crits do ×{CombatStatScaler.CritDamageMultiplier:0}).",
            });
        }

        private static string CritDamage(Character p) => Lines("Crit Damage",
            $"A critical hit does ×{CombatStatScaler.CritDamageMultiplier:0} damage, like in Classic WoW.",
            "This is the same for every class. Raise Crit Chance to crit more often.");

        private static string Haste(Character p) => Join(new List<string>
        {
            "Haste",
            "Makes you quicker, so you act before the enemy more often.",
            Divider,
            $"Speed = class speed + Haste = {p.Speed:0} + {p.Haste} = {p.EffectiveSpeed:0}",
            "Each round, the faster side acts first (ties go to you).",
            "Being slowed halves your speed for that round.",
            $"A typical enemy of your level has about {EnemyScaling.SpeedForLevel(p.Level)} speed.",
        });

        private static string Hit(Character p) => Join(new List<string>
        {
            "Hit",
            "Your chance not to miss.",
            Divider,
            $"Hit chance = 95% + bonus from rating (up to +5%)",
            $"= 95% + {(p.HitChance - CombatStatScaler.BaseHitChance) * 100:0.#}% = {p.HitChance * 100:0.#}%  ({p.HitRating} rating)",
            "Enemies above your level are harder to hit:",
            "1 level higher: -1%, 2 higher: -2%, 3 higher: -7%.",
        });

        // ── Defense ─────────────────────────────────────────────────────

        private static string Armor(Character p)
        {
            double cut = Scaler.GetArmorMitigation(p.Level, p.Armor);
            int hit = EnemyScaling.AttackForLevel(p.Level);
            return Join(new List<string>
            {
                "Armor",
                "Cuts the damage you take from physical hits.",
                Divider,
                $"{p.Armor} armor = {cut * 100:0.#}% less physical damage at level {p.Level} (most is 60%).",
                $"Next point: +{NextPoint(r => Scaler.GetArmorMitigation(p.Level, r), p.Armor) * 100:0.##}%.",
                $"A typical level {p.Level} hit of {hit} becomes {Math.Max(1, (int)(hit * (1 - cut)))}.",
                "As you level up, the same armor protects a bit less.",
            });
        }

        private static string Block(Character p)
        {
            double magicCut = Scaler.GetBlockMitigation(p.Level, p.Block);
            double chance = CombatEngine.GetBlockChance(p.Level, p.Block);
            int value = CombatEngine.GetBlockValue(p.Block, p.Strength);
            return Join(new List<string>
            {
                "Block",
                "Two jobs: block physical hits, and resist spells.",
                Divider,
                $"Block chance: {chance * 100:0.#}% (most is 30%).",
                $"A block soaks Block ÷ 4 + Strength ÷ 10 = {p.Block / 4} + {p.Strength / 10} = {value} damage.",
                $"Spell damage taken: {magicCut * 100:0.#}% less (most is 60%).",
            });
        }

        private static string Dodge(Character p) => Join(new List<string>
        {
            "Dodge",
            "The chance to dodge an enemy attack and take no damage.",
            Divider,
            $"{p.DodgeRating} dodge rating = {p.DodgeChance * 100:0.#}% at level {p.Level} (most is 35%).",
            $"Next point: +{NextPoint(r => Scaler.GetDodgeChance(p.Level, r), p.DodgeRating) * 100:0.##}%.",
        });

        private static string Parry(Character p) => Join(new List<string>
        {
            "Parry",
            "The chance to parry a physical attack and take no damage.",
            "Spells cannot be parried.",
            Divider,
            $"{p.ParryRating} parry rating = {p.ParryChance * 100:0.#}% at level {p.Level} (most is 35%).",
            $"Next point: +{NextPoint(r => Scaler.GetParryChance(p.Level, r), p.ParryRating) * 100:0.##}%.",
        });

        private static string Leech(Character p) => Join(new List<string>
        {
            "Leech",
            "Heals you for part of the damage you deal.",
            Divider,
            $"{p.Leech} leech rating = {p.LeechPercent * 100:0.#}% at level {p.Level} (most is 50%).",
            $"Hit for 100 and you heal {(int)(100 * p.LeechPercent)}.",
        });

        // ── Helpers ─────────────────────────────────────────────────────

        /// <summary>How much one more point of rating adds (the stat curves flatten as rating grows).</summary>
        private static double NextPoint(Func<int, double> curve, int rating) => Math.Max(0, curve(rating + 1) - curve(rating));

        private static string Lines(params string[] lines) => Join(lines);
        private static string Join(IEnumerable<string> lines) => string.Join("\n", lines);
    }
}
