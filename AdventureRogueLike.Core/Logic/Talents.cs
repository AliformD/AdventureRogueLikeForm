using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>One talent. Each rank you buy adds <see cref="PerRank"/> to <see cref="Stat"/>.</summary>
    public class Talent
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        /// <summary>Row in the tree, starting at 0. Row N needs <see cref="TalentLibrary.PointsPerTier"/> x N points already spent in the class.</summary>
        public int Tier { get; set; }
        public int MaxRank { get; set; } = 1;
        /// <summary>Which stat it raises: MaxHp, MaxMana, Armor, Strength, Intellect, Dexterity, Spirit, Dodge, Crit, Hit, Parry, Block, ManaRegen, HpRegen.</summary>
        public string Stat { get; set; } = string.Empty;
        public int PerRank { get; set; }
    }

    /// <summary>Shape of Data/talents.json.</summary>
    public class TalentFile
    {
        public Dictionary<string, List<Talent>> Classes { get; set; } = new();
    }

    /// <summary>
    /// Loads talents and lets a character spend Talent Points on them.
    /// The bonus is added to the character's stats the moment a point is spent.
    /// Saves already hold the final stats, so only the ranks need saving.
    /// </summary>
    public static class TalentLibrary
    {
        /// <summary>Points that must be spent in the class before the next row opens.</summary>
        public const int PointsPerTier = 3;

        private static Dictionary<string, List<Talent>> _classes = new(StringComparer.OrdinalIgnoreCase);

        public static bool IsLoaded { get; private set; }

        public static void Load(string filePath)
        {
            try
            {
                var file = JsonConvert.DeserializeObject<TalentFile>(File.ReadAllText(filePath)) ?? new TalentFile();
                Use(file);
                Console.WriteLine($"[TalentLibrary] Loaded talents for {_classes.Count} classes.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TalentLibrary] Failed to load {filePath}: {ex.Message}");
            }
        }

        /// <summary>Uses already-parsed data (handy for tests).</summary>
        public static void Use(TalentFile file)
        {
            _classes = new Dictionary<string, List<Talent>>(file.Classes, StringComparer.OrdinalIgnoreCase);
            IsLoaded = true;
        }

        public static IReadOnlyList<Talent> GetTalents(string? classType)
            => classType != null && _classes.TryGetValue(classType, out var list) ? list : new List<Talent>();

        public static Talent? Find(string? classType, string talentId)
            => GetTalents(classType).FirstOrDefault(t => string.Equals(t.Id, talentId, StringComparison.OrdinalIgnoreCase));

        public static int GetRank(Character player, string talentId)
            => player.TalentRanks.TryGetValue(talentId, out var rank) ? rank : 0;

        /// <summary>All the points the player has put into talents.</summary>
        public static int PointsSpent(Character player) => player.TalentRanks.Values.Sum();

        /// <summary>Returns null if the player can buy a rank, otherwise a short reason why not.</summary>
        public static string? WhyCannotSpend(Character player, Talent talent)
        {
            if (player.TalenPoints <= 0) return "No Talent Points left.";
            if (GetRank(player, talent.Id) >= talent.MaxRank) return "Already at max rank.";
            int needed = talent.Tier * PointsPerTier;
            if (PointsSpent(player) < needed) return $"Spend {needed} points first.";
            return null;
        }

        /// <summary>Buys one rank. Returns true if it worked.</summary>
        public static bool TrySpend(Character player, string talentId)
        {
            var talent = Find(player.ClassType, talentId);
            if (talent == null || WhyCannotSpend(player, talent) != null) return false;

            player.TalenPoints--;
            player.TalentRanks[talent.Id] = GetRank(player, talent.Id) + 1;
            ApplyBonus(player, talent.Stat, talent.PerRank);
            return true;
        }

        private static void ApplyBonus(Character c, string stat, int amount)
        {
            switch (stat.ToLowerInvariant())
            {
                case "maxhp": c.MaxHp += amount; c.Hp += amount; break;
                case "maxmana": c.MaxMana += amount; c.Mana += amount; break;
                case "armor": c.Armor += amount; break;
                case "strength": c.Strength += amount; break;
                case "intellect": c.Intellect += amount; break;
                case "dexterity": c.Dexterity += amount; break;
                case "spirit": c.Spirit += amount; break;
                case "dodge": c.DodgeRating += amount; break;
                case "crit": c.CritRating += amount; break;
                case "hit": c.HitRating += amount; break;
                case "parry": c.ParryRating += amount; break;
                case "block": c.Block += amount; break;
                case "manaregen": c.ManaRegen += amount; break;
                case "hpregen": c.HpRegen += amount; break;
            }
            c.UpdateCombatStats();
        }
    }
}
