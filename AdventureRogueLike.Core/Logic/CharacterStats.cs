using System;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// The rows of the character sheet: which stats it shows, grouped in four panels, and the text for each.
    /// Names match <see cref="StatExplainer"/> (hover text). Shared by the WinForms and Godot games.
    /// </summary>
    public static class CharacterStats
    {
        public static readonly (string Title, string[] Rows)[] Panels =
        {
            ("Attributes", new[] { "Strength", "Intellect", "Dexterity", "Attack Power", "Spell Power" }),
            ("Offense",    new[] { "Crit Chance", "Crit Damage", "Haste", "Hit" }),
            ("Defense",    new[] { "Armor", "Block", "Dodge", "Parry", "Leech" }),
            ("Progress",   new[] { "Level", "Experience", "Gold", "Talent Points", "World bosses" }),
        };

        /// <summary>The value (and rating, if any) shown for a stat. atCap = max level (XP turns into gold).</summary>
        public static (string label, string value, string rating) Row(string name, Character p, GameRun run, bool atCap) => name switch
        {
            "Strength"      => (name, p.Strength.ToString(), ""),
            "Intellect"     => (name, p.Intellect.ToString(), ""),
            "Dexterity"     => (name, p.Dexterity.ToString(), ""),
            "Attack Power"  => (name, p.AttackPower.ToString(), ""),
            "Spell Power"   => (name, p.SpellPower.ToString(), ""),
            "Crit Chance"   => (name, $"{(int)Math.Round(p.CritChance * 100)}%", p.CritRating.ToString()),
            "Crit Damage"   => (name, $"{p.CritMultiplier:F2}x", ""),
            "Haste"         => (name, p.Haste.ToString(), ""),
            "Hit"           => (name, $"{p.HitChance * 100:F1}%", p.HitRating.ToString()),
            "Armor"         => (name, p.Armor.ToString(), ""),
            "Block"         => (name, p.Block.ToString(), ""),
            "Dodge"         => (name, $"{p.DodgeChance * 100:F1}%", p.DodgeRating.ToString()),
            "Parry"         => (name, $"{p.ParryChance * 100:F1}%", p.ParryRating.ToString()),
            "Leech"         => (name, $"{p.LeechPercent * 100:F1}%", p.Leech.ToString()),
            "Level"         => (name, p.Level.ToString(), ""),
            "Experience"    => (name, atCap ? "MAX (XP → Gold)" : $"{p.XP} / {p.XPToNextLevel}", ""),
            "Gold"          => (name, p.GoldCoins.ToString(), ""),
            "Talent Points" => (name, p.TalentPoints.ToString(), ""),
            "World bosses"  => (name, $"{run.WorldBossesDefeated} / 3", ""),
            _               => (name, "", ""),
        };
    }
}
