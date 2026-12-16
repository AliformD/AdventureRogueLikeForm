using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// What changed when the hero levelled up, as "before → after" rows for the victory screen
    /// (for example Health 120 → 135). Worked out from the class's level-up growth, the same
    /// numbers <see cref="Character.LevelUp"/> adds, so call it after the level up happened.
    /// </summary>
    public static class LevelUpSummary
    {
        /// <summary>One row: the stat's name on screen, its value before the level up and now.</summary>
        public readonly record struct Row(string Stat, int Before, int After)
        {
            public int Gain => After - Before;
        }

        /// <summary>
        /// The stats that went up over the last <paramref name="levelsGained"/> levels, in the order the
        /// Character page shows them. Stats that did not change are left out. Empty if no levels were gained.
        /// </summary>
        public static List<Row> Rows(Character player, int levelsGained)
        {
            var rows = new List<Row>();
            if (player == null || levelsGained <= 0) return rows;

            var gt = player.GrowthTemplate;
            void Add(string stat, int now, int perLevel)
            {
                if (perLevel != 0) rows.Add(new Row(stat, now - perLevel * levelsGained, now));
            }

            if (gt == null)
            {
                Add("Health", player.MaxHp, 20);   // LevelUp's fallback when the class has no growth data
                return rows;
            }

            Add("Health", player.MaxHp, gt.Hp);
            Add(player.ResourceName, player.MaxMana, gt.Mana);
            Add("Strength", player.Strength, gt.Strength);
            Add("Dexterity", player.Dexterity, gt.Dexterity);
            Add("Intellect", player.Intellect, gt.Intellect);
            // Attack Power and Spell Power come from the main stats, so they rise with them.
            Add("Attack Power", player.AttackPower, player.UsesDexterityForAttackPower ? gt.Dexterity : gt.Strength);
            Add("Spell Power", player.SpellPower, gt.Intellect);
            Add("Armor", player.Armor, gt.Armor);
            Add("Block", player.Block, gt.Block);
            Add("Dodge Rating", player.DodgeRating, gt.Dodge);
            Add("Parry Rating", player.ParryRating, gt.Parry);
            Add("Crit Rating", player.CritRating, gt.Crit);
            Add("Crit Damage Rating", player.CritEffectRating, gt.CritEffect);
            Add("Haste", player.Haste, gt.Haste);
            Add("Hit Rating", player.HitRating, gt.HitRating);
            Add("Mastery Rating", player.MasteryRating, gt.Mastery);
            return rows;
        }

        /// <summary>
        /// The 4 stats shown for a class on the level-up card (Art/UI spec design/victory-screen.md):
        /// Health, the class's main stat, its power, then one signature stat. Null = unknown class.
        /// </summary>
        public static string[]? KeyStats(string? className) => className switch
        {
            "Warrior" => new[] { "Health", "Strength", "Attack Power", "Armor" },
            "Paladin" => new[] { "Health", "Strength", "Spell Power", "Armor" },
            "Rogue" or "Hunter" => new[] { "Health", "Dexterity", "Attack Power", "Crit Rating" },
            "Monk" => new[] { "Health", "Dexterity", "Attack Power", "Dodge Rating" },
            "Druid" => new[] { "Health", "Intellect", "Spell Power", "Dexterity" },
            "Mage" or "Warlock" or "Priest" or "Shaman" => new[] { "Health", "Intellect", "Spell Power", "Mana" },
            _ => null,
        };

        /// <summary>
        /// The 4 rows for the short view: the class's key stats that went up, topped up with the next biggest
        /// gains so there are always 4 (fewer only if fewer stats changed). Unknown class: Health, then the
        /// 3 biggest gains. Everything else stays behind "Show all stats".
        /// </summary>
        public static List<Row> MainRows(List<Row> all, string? className)
        {
            var main = new List<Row>();
            foreach (var stat in KeyStats(className) ?? new[] { "Health" })
                foreach (var r in all)
                    if (r.Stat == stat && !main.Contains(r)) { main.Add(r); break; }
            // Biggest gains next; ties keep the Character page order (OrderByDescending is stable).
            foreach (var r in System.Linq.Enumerable.OrderByDescending(all.FindAll(r => !main.Contains(r)), r => r.Gain))
            {
                if (main.Count >= 4) break;
                main.Add(r);
            }
            return main;
        }
    }
}
