using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AdventureRogueLikeForm.Logic
{
    // ═══════════════════════════════════════════════════════════════════
    //  TALENT TREES (design/talents.md)
    //  Each class has 3 trees. Each tree has 7 rows.
    //  Row N opens after 5 x (N - 1) points are spent in that same tree,
    //  so the bottom row (the capstone) needs 30 points in the tree.
    //  1 point per level from 2 to 50 = 49 points, so you can't have it all.
    //
    //  Saves keep only { talent id: rank }. Talent bonuses are worked out
    //  from the ranks (see TalentEffects), never stored inside the stats,
    //  so a respec or a balance change is always safe.
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>One file in Data/Talents: the three trees of one class.</summary>
    public class TalentClassData
    {
        [JsonProperty("class")] public string ClassType { get; set; } = string.Empty;
        public List<TalentTree> Trees { get; set; } = new();
    }

    /// <summary>One talent tree, e.g. Warrior "Arms".</summary>
    public class TalentTree
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>One line about the tree's play style, e.g. "Big hits, bleeds, Execute."</summary>
        public string Description { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public List<Talent> Talents { get; set; } = new();
    }

    /// <summary>One talent in a tree.</summary>
    public class Talent
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>Row 1 to 7. Row N needs 5 x (N - 1) points spent in the same tree.</summary>
        public int Row { get; set; } = 1;
        /// <summary>Column 0 to 3, so the screen can lay the tree out like Classic.</summary>
        public int Column { get; set; }
        public int MaxRank { get; set; } = 1;
        /// <summary>Id of a talent that must be at its max rank first ("needs X"), or null.</summary>
        public string? Requires { get; set; }
        /// <summary>Relic talents unlock after you beat a world boss (design section 3.7).</summary>
        public bool Relic { get; set; }
        /// <summary>Stat, Mod, Spell, Proc, Rule or QTE.</summary>
        public List<string> Tags { get; set; } = new();
        /// <summary>What it does at max rank. "(1% per rank)" notes show the step per rank.</summary>
        public string Description { get; set; } = string.Empty;
        public List<TalentEffect> Effects { get; set; } = new();

        /// <summary>The tree this talent sits in (filled in when the data is loaded).</summary>
        [JsonIgnore] public TalentTree Tree { get; internal set; } = null!;

        public string Tag => Tags.Count > 0 ? Tags[0] : "Stat";
    }

    /// <summary>
    /// One thing a talent does. Which fields matter depends on <see cref="Type"/>:
    /// Stat, Chance, Damage, Healing, CritDamage, Cost, SpellMod, Proc, Rule, QteBonus, GrantSpell or Custom.
    /// Value can be a number (same at every rank), "r*N" (N per rank) or a list (one value per rank).
    /// </summary>
    public class TalentEffect
    {
        public string Type { get; set; } = string.Empty;
        public JToken? Value { get; set; }
        /// <summary>The effect only counts from this rank on (e.g. "at 5 ranks the cooldown is 1 round shorter").</summary>
        public int MinRank { get; set; }

        public string? Stat { get; set; }
        public string? School { get; set; }
        public List<string>? Spells { get; set; }
        public string? Spell { get; set; }
        public string? Field { get; set; }
        public string? Weapon { get; set; }
        public List<string>? VsCreature { get; set; }
        public double? TargetBelowPct { get; set; }
        public double? TargetAbovePct { get; set; }
        public string? TargetHas { get; set; }
        public string? Dot { get; set; }
        public bool Heals { get; set; }
        public double? WhenResourceBelow { get; set; }
        public JToken? Cc { get; set; }

        public string? Trigger { get; set; }
        public string? Action { get; set; }
        public JToken? Chance { get; set; }
        public int? Rounds { get; set; }
        public int? Actions { get; set; }
        public int? Hits { get; set; }
        public bool MeleeOnly { get; set; }
        public bool Defense { get; set; }
        public JToken? Fallback { get; set; }
        public string? Rule { get; set; }
        public int? MaxStacks { get; set; }
        public double? BelowPct { get; set; }
        /// <summary>For Custom effects: what still needs code.</summary>
        public string? What { get; set; }

        /// <summary>The effect's number at this rank (0 before <see cref="MinRank"/>).</summary>
        public double ValueAt(int rank) => rank < Math.Max(1, MinRank) ? 0 : TalentEffect.Resolve(Value, rank);

        /// <summary>The chance (0-100) at this rank, for procs. No chance given = 100%.</summary>
        public double ChanceAt(int rank) => Chance == null ? 100 : Resolve(Chance, rank);

        /// <summary>QTE fallback chance (0-100) at this rank, used when quick-time events are off.</summary>
        public double FallbackAt(int rank) => Fallback == null ? 0 : Resolve(Fallback, rank);

        /// <summary>CC families named by <see cref="Cc"/> (one name or a list).</summary>
        public IEnumerable<string> CcNames()
        {
            if (Cc == null) yield break;
            if (Cc.Type == JTokenType.Array) foreach (var t in Cc) yield return t.ToString();
            else yield return Cc.ToString();
        }

        /// <summary>Turns a value token into a number at a rank: 5, "r*2" (2 per rank) or [3, 6, 10].</summary>
        public static double Resolve(JToken? token, int rank)
        {
            if (token == null || rank <= 0) return 0;
            switch (token.Type)
            {
                case JTokenType.Integer:
                case JTokenType.Float:
                    return token.Value<double>();
                case JTokenType.Array:
                    var arr = (JArray)token;
                    if (arr.Count == 0) return 0;
                    return arr[Math.Min(rank, arr.Count) - 1].Value<double>();
                case JTokenType.String:
                    string s = token.Value<string>()!.Replace(" ", "");
                    if (s.StartsWith("r*", StringComparison.OrdinalIgnoreCase)
                        && double.TryParse(s[2..], System.Globalization.NumberStyles.Float,
                                           System.Globalization.CultureInfo.InvariantCulture, out double per))
                        return per * rank;
                    return double.TryParse(s, System.Globalization.NumberStyles.Float,
                                           System.Globalization.CultureInfo.InvariantCulture, out double n) ? n : 0;
                default:
                    return 0;
            }
        }
    }

    /// <summary>
    /// Loads the talent trees and runs the rules: spending points, row locks, "needs" links,
    /// resetting talents (respec), and moving old saves over to the new trees.
    /// </summary>
    public static class TalentLibrary
    {
        /// <summary>Points in a tree needed per row: row N opens at 5 x (N - 1).</summary>
        public const int PointsPerRow = 5;
        public const int Rows = 7;

        private static Dictionary<string, TalentClassData> _classes = new(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, Talent> _byId = new(StringComparer.OrdinalIgnoreCase);

        public static bool IsLoaded { get; private set; }

        /// <summary>Loads every Data/Talents/*.json file (one per class).</summary>
        public static void LoadFolder(string folder)
        {
            var list = new List<TalentClassData>();
            try
            {
                if (Directory.Exists(folder))
                    foreach (var file in Directory.GetFiles(folder, "*.json").OrderBy(f => f))
                    {
                        try
                        {
                            var data = JsonConvert.DeserializeObject<TalentClassData>(File.ReadAllText(file));
                            if (data != null && !string.IsNullOrEmpty(data.ClassType)) list.Add(data);
                        }
                        catch (Exception ex) { Console.WriteLine($"[TalentLibrary] Failed to read {file}: {ex.Message}"); }
                    }
            }
            catch (Exception ex) { Console.WriteLine($"[TalentLibrary] Failed to load {folder}: {ex.Message}"); }
            Use(list);
            Console.WriteLine($"[TalentLibrary] Loaded talent trees for {_classes.Count} classes.");
        }

        /// <summary>Uses already-parsed data (handy for tests).</summary>
        public static void Use(IEnumerable<TalentClassData> classes)
        {
            _classes = new Dictionary<string, TalentClassData>(StringComparer.OrdinalIgnoreCase);
            _byId = new Dictionary<string, Talent>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in classes)
            {
                _classes[c.ClassType] = c;
                foreach (var tree in c.Trees)
                    foreach (var t in tree.Talents)
                    {
                        t.Tree = tree;
                        _byId[t.Id] = t;
                    }
            }
            IsLoaded = true;
        }

        public static IReadOnlyList<TalentTree> GetTrees(string? classType)
            => classType != null && _classes.TryGetValue(classType, out var c) ? c.Trees : new List<TalentTree>();

        /// <summary>Every talent of a class, all trees.</summary>
        public static IEnumerable<Talent> GetTalents(string? classType) => GetTrees(classType).SelectMany(t => t.Talents);

        public static Talent? Find(string talentId)
            => _byId.TryGetValue(talentId, out var t) ? t : null;

        public static Talent? Find(string? classType, string talentId)
        {
            var t = Find(talentId);
            return t != null && GetTrees(classType).Contains(t.Tree) ? t : null;
        }

        public static int GetRank(Character player, string talentId)
            => player.TalentRanks.TryGetValue(talentId, out var rank) ? rank : 0;

        /// <summary>All the points the player has put into talents.</summary>
        public static int PointsSpent(Character player) => player.TalentRanks.Values.Sum();

        /// <summary>Points spent in one tree.</summary>
        public static int PointsInTree(Character player, TalentTree tree)
            => tree.Talents.Sum(t => GetRank(player, t.Id));

        /// <summary>Points that must be in the tree before this row opens.</summary>
        public static int PointsNeededForRow(int row) => PointsPerRow * (Math.Max(1, row) - 1);

        /// <summary>The player's talents with at least one rank, with their ranks.</summary>
        public static IEnumerable<(Talent Talent, int Rank)> Owned(Character player)
        {
            foreach (var kv in player.TalentRanks)
                if (kv.Value > 0 && Find(kv.Key) is Talent t)
                    yield return (t, Math.Min(kv.Value, t.MaxRank));
        }

        /// <summary>
        /// Returns null if the player can buy the next rank, otherwise a short reason why not.
        /// <paramref name="relicsUnlocked"/>: true once the run has beaten a world boss.
        /// </summary>
        public static string? WhyCannotSpend(Character player, Talent talent, bool relicsUnlocked = false)
        {
            if (GetRank(player, talent.Id) >= talent.MaxRank) return "Already at max rank.";
            if (talent.Relic && !relicsUnlocked) return "Relic talent: beat a world boss to unlock it.";
            int needed = PointsNeededForRow(talent.Row);
            int inTree = PointsInTree(player, talent.Tree);
            if (inTree < needed) return $"Needs {needed} points in {talent.Tree.Name} ({inTree} now).";
            if (!string.IsNullOrEmpty(talent.Requires))
            {
                var req = Find(talent.Requires);
                if (req != null && GetRank(player, req.Id) < req.MaxRank)
                    return $"Needs {req.Name} at max rank ({req.MaxRank}) first.";
            }
            if (player.TalentPoints <= 0) return "No Talent Points left.";
            return null;
        }

        /// <summary>Buys one rank. Returns true if it worked.</summary>
        public static bool TrySpend(Character player, string talentId, bool relicsUnlocked = false)
        {
            var talent = Find(player.ClassType, talentId);
            if (talent == null || WhyCannotSpend(player, talent, relicsUnlocked) != null) return false;

            var spellsBefore = TalentSpells.Owned(player);
            player.TalentPoints--;
            player.TalentRanks[talent.Id] = GetRank(player, talent.Id) + 1;
            player.UpdateCombatStats();   // stat talents (max HP %, armor %...) show up at once
            TalentSpells.SyncLoadout(player, spellsBefore);   // a new talent spell goes into a free slot
            return true;
        }

        /// <summary>
        /// Takes one rank back (for undoing a click on the talent screen), only if every other
        /// talent still follows the rules without it. Returns true if it worked.
        /// </summary>
        public static bool TryRemoveRank(Character player, string talentId)
        {
            var talent = Find(player.ClassType, talentId);
            int rank = talent == null ? 0 : GetRank(player, talent.Id);
            if (talent == null || rank <= 0) return false;

            SetRank(player, talent.Id, rank - 1);
            if (!RanksFollowTheRules(player))
            {
                SetRank(player, talent.Id, rank);
                return false;
            }
            player.TalentPoints++;
            player.UpdateCombatStats();
            TalentSpells.SyncLoadout(player);   // lose the spell if this was its last rank
            return true;
        }

        private static void SetRank(Character player, string id, int rank)
        {
            if (rank <= 0) player.TalentRanks.Remove(id);
            else player.TalentRanks[id] = rank;
        }

        /// <summary>True when every rank the player has could have been bought in some order.</summary>
        public static bool RanksFollowTheRules(Character player)
        {
            foreach (var (t, rank) in Owned(player))
            {
                // Points in the tree from rows above this one must reach the row gate.
                int above = t.Tree.Talents.Where(o => o.Row < t.Row).Sum(o => GetRank(player, o.Id));
                if (above < PointsNeededForRow(t.Row)) return false;
                if (!string.IsNullOrEmpty(t.Requires) && Find(t.Requires) is Talent req
                    && GetRank(player, req.Id) < req.MaxRank) return false;
            }
            return true;
        }

        // ── Respec ────────────────────────────────────────────────────────
        // Design default (open question 1): the first reset each run is free,
        // then it costs 10 gold x your level, doubling every time.

        /// <summary>Gold the next talent reset costs (0 = free).</summary>
        public static int RespecCost(Character player)
            => player.TalentRespecs <= 0 ? 0 : 10 * Math.Max(1, player.Level) * (1 << Math.Min(20, player.TalentRespecs - 1));

        /// <summary>Returns null if the player can reset now, otherwise why not.</summary>
        public static string? WhyCannotRespec(Character player)
        {
            if (PointsSpent(player) <= 0) return "No talents to reset.";
            int cost = RespecCost(player);
            if (player.GoldCoins < cost) return $"Needs {cost} gold.";
            return null;
        }

        /// <summary>Gives every talent point back. Costs <see cref="RespecCost"/> gold.</summary>
        public static bool TryRespec(Character player)
        {
            if (WhyCannotRespec(player) != null) return false;
            player.GoldCoins -= RespecCost(player);
            player.TalentPoints += PointsSpent(player);
            player.TalentRanks.Clear();
            player.TalentRespecs++;
            player.UpdateCombatStats();
            TalentSpells.SyncLoadout(player);
            return true;
        }

        // ── Old saves ─────────────────────────────────────────────────────
        // Before the trees, each talent rank added a flat number straight into the saved stats
        // (Data/talents_legacy.json). Those bonuses are taken back out and the points refunded.

        private static Dictionary<string, LegacyTalent> _legacy = new(StringComparer.OrdinalIgnoreCase);

        public class LegacyTalent
        {
            public string Id { get; set; } = string.Empty;
            public string Stat { get; set; } = string.Empty;
            public int PerRank { get; set; }
        }

        private class LegacyFile { public Dictionary<string, List<LegacyTalent>> Classes { get; set; } = new(); }

        public static void LoadLegacy(string filePath)
        {
            try
            {
                if (!File.Exists(filePath)) return;
                var file = JsonConvert.DeserializeObject<LegacyFile>(File.ReadAllText(filePath)) ?? new LegacyFile();
                UseLegacy(file.Classes.Values.SelectMany(l => l));
            }
            catch (Exception ex) { Console.WriteLine($"[TalentLibrary] Failed to load {filePath}: {ex.Message}"); }
        }

        public static void UseLegacy(IEnumerable<LegacyTalent> talents)
            => _legacy = talents.ToDictionary(t => t.Id, t => t, StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Moves a loaded character to the new trees: ranks of talents that no longer exist are
        /// refunded as Talent Points, and old talents' stat bonuses are taken out of the saved stats.
        /// Ranks above a talent's max are trimmed and refunded too. Returns the points refunded.
        /// <paramref name="oldFormat"/>: the save is from before the trees, so every rank is an old one
        /// (some old ids, like "war_toughness", are reused by new talents).
        /// </summary>
        public static int MigrateOldRanks(Character c, bool oldFormat = false)
        {
            int refunded = 0;
            foreach (var kv in c.TalentRanks.ToList())
            {
                var t = oldFormat ? null : Find(kv.Key);
                if (t == null || !GetTrees(c.ClassType).Contains(t.Tree))
                {
                    if (_legacy.TryGetValue(kv.Key, out var old))
                        RemoveLegacyBonus(c, old.Stat, old.PerRank * kv.Value);
                    refunded += Math.Max(0, kv.Value);
                    c.TalentRanks.Remove(kv.Key);
                }
                else if (kv.Value > t.MaxRank)
                {
                    refunded += kv.Value - t.MaxRank;
                    c.TalentRanks[kv.Key] = t.MaxRank;
                }
            }
            // A tree that changed shape can leave ranks that break the row rules: refund all of them.
            if (!RanksFollowTheRules(c))
            {
                refunded += PointsSpent(c);
                c.TalentRanks.Clear();
            }
            c.TalentPoints += refunded;
            return refunded;
        }

        private static void RemoveLegacyBonus(Character c, string stat, int amount)
        {
            switch (stat.ToLowerInvariant())
            {
                case "maxhp": c.MaxHp -= amount; break;
                case "maxmana": c.MaxMana -= amount; break;
                case "armor": c.Armor -= amount; break;
                case "strength": c.Strength -= amount; break;
                case "intellect": c.Intellect -= amount; break;
                case "dexterity": c.Dexterity -= amount; break;
                case "spirit": c.Spirit -= amount; break;
                case "dodge": c.DodgeRating -= amount; break;
                case "crit": c.CritRating -= amount; break;
                case "hit": c.HitRating -= amount; break;
                case "parry": c.ParryRating -= amount; break;
                case "block": c.Block -= amount; break;
                case "manaregen": c.ManaRegen -= amount; break;
                case "hpregen": c.HpRegen -= amount; break;
            }
        }
    }
}
