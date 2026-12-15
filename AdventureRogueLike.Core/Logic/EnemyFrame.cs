using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>The pattern drawn along the enemy card's border.</summary>
    public enum FrameMotif { Plain, Bones, Claws, Rivets, Flames, Scales, Spikes, Stars, Spores, Waves, Zigzag }

    /// <summary>
    /// A plain red/green/blue colour (0-255 each). Core can't use System.Drawing.Color because that is
    /// Windows-only, so each game turns this into its own colour type (WinForms: ToColor(), Godot: new Color(...)).
    /// </summary>
    public readonly record struct Rgb(byte R, byte G, byte B, bool IsEmpty = false)
    {
        public static Rgb FromArgb(int r, int g, int b) => new((byte)r, (byte)g, (byte)b);
        /// <summary>"No colour" (used for the tier colour of a normal enemy).</summary>
        public static readonly Rgb Empty = new(0, 0, 0, true);
    }

    /// <summary>How the enemy card's border looks: family colour and pattern, plus tier (elite, legendary, boss).</summary>
    public record EnemyFrameStyle(string Family, Rgb Color, FrameMotif Motif, string TierLabel, Rgb TierColor, int Thickness);

    /// <summary>
    /// Phase 7D-2: picks a border style for an enemy from its type and tier,
    /// like Classic's gold dragon frame around elite portraits. Drawn in code, no images.
    /// </summary>
    public static class EnemyFrame
    {
        private record Family(string Name, Rgb Color, FrameMotif Motif, string[] Types);

        private static readonly Family[] Families =
        {
            new("Undead",    Rgb.FromArgb(130, 210, 150), FrameMotif.Bones,
                new[] { "Skeleton", "Zombie", "Wraith", "Ghost", "Specter", "Banshee", "Lich", "Vampire" }),
            new("Dragonkin", Rgb.FromArgb(220, 60, 50),   FrameMotif.Scales,
                new[] { "Dragon", "Wyvern", "Komodo Dragon", "Basilisk", "Serpent" }),
            new("Demon",     Rgb.FromArgb(150, 220, 60),  FrameMotif.Spikes,
                new[] { "Demon", "Imp", "Shadowbeast" }),
            new("Construct", Rgb.FromArgb(160, 160, 170), FrameMotif.Rivets,
                new[] { "Golem", "Construct", "Puppet", "Scarecrow", "Cyclops" }),
            new("Elemental", Rgb.FromArgb(255, 140, 40),  FrameMotif.Flames,
                new[] { "Emberling", "Phoenix", "Dustling", "Frostfang" }),
            new("Arcane",    Rgb.FromArgb(170, 110, 255), FrameMotif.Stars,
                new[] { "Djinn", "Fairy", "Unicorn", "Griffin", "Chimera", "Harpy" }),
            new("Ooze",      Rgb.FromArgb(150, 210, 80),  FrameMotif.Spores,
                new[] { "Slime", "Shroomkin" }),
            new("Sea",       Rgb.FromArgb(60, 190, 210),  FrameMotif.Waves,
                new[] { "Naga", "Kraken", "Shark", "Piranha", "Orca", "Moray Eel", "Murloc" }),
            new("Vermin",    Rgb.FromArgb(210, 190, 70),  FrameMotif.Zigzag,
                new[] { "Scorpion", "Tarantula", "Cobra", "Rattlesnake" }),
            new("Beast",     Rgb.FromArgb(200, 130, 70),  FrameMotif.Claws,
                new[] { "Wolf", "Bear", "Lion", "Tiger", "Leopard", "Hyena", "Crocodile", "Alligator", "Boar",
                        "Wolverine", "Honey Badger", "Eagle", "Falcon", "Hawk", "Jaguar", "Cougar", "Bull", "Ram",
                        "Tasmanian Devil", "Baboon", "Werewolf", "Yeti", "Minotaur" }),
        };

        private static readonly Family Humanoid = new("Humanoid", Rgb.FromArgb(150, 160, 185), FrameMotif.Plain, Array.Empty<string>());

        /// <summary>The family name for an enemy type ("Undead", "Beast", ...). Unknown types are Humanoid.</summary>
        public static string FamilyOf(string? type) => Find(type).Name;

        public static EnemyFrameStyle For(Enemy enemy)
        {
            var family = Find(enemy.Type);
            bool legendary = enemy.Name?.StartsWith("Legendary ", StringComparison.OrdinalIgnoreCase) == true;

            if (enemy.UsesScript)
                return new(family.Name, family.Color, family.Motif, "BOSS", Rgb.FromArgb(240, 60, 50), 5);
            if (legendary)
                return new(family.Name, family.Color, family.Motif, "LEGENDARY", Rgb.FromArgb(255, 128, 0), 5);
            if (enemy.IsElite)
                return new(family.Name, family.Color, family.Motif, "ELITE", Rgb.FromArgb(230, 190, 70), 4);
            return new(family.Name, family.Color, family.Motif, "", Rgb.Empty, 2);
        }

        private static Family Find(string? type)
        {
            if (string.IsNullOrWhiteSpace(type)) return Humanoid;
            return Families.FirstOrDefault(f => f.Types.Any(t => string.Equals(t, type, StringComparison.OrdinalIgnoreCase)))
                ?? Humanoid;
        }
    }
}
