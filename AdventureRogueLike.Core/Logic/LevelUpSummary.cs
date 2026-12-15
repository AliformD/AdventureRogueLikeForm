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
    }
}
