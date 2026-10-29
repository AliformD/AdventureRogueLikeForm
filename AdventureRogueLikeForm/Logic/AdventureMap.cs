using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>What waits at a stop on the adventure map.</summary>
    public enum MapNodeType
    {
        /// <summary>A normal fight against a zone enemy.</summary>
        Fight,
        /// <summary>A tougher elite fight (from level 3) with better loot.</summary>
        Elite,
        /// <summary>A "?" stop: maybe a fight, maybe loot, gold or a stranger. Like the old Adventure button.</summary>
        Mystery,
        /// <summary>A chest: gear and gold, no fight.</summary>
        Treasure,
        /// <summary>A safe camp: rest to heal 40% of your health and resource.</summary>
        Campfire,
        /// <summary>The zone's world boss, at the end of every path.</summary>
        Boss,
    }

    /// <summary>One stop on the adventure map.</summary>
    public class MapNode
    {
        public int Id { get; set; }

        /// <summary>How far along the map: 0 is a starting point, the boss is the last column.</summary>
        public int Column { get; set; }

        /// <summary>Its row, from 0 (top) to <see cref="AdventureMap.LaneCount"/> - 1 (bottom).</summary>
        public int Lane { get; set; }

        public MapNodeType Type { get; set; }

        /// <summary>The stops you can go to from here (always in the next column).</summary>
        public List<int> Next { get; set; } = new();

        /// <summary>Fixed seed for this stop, so its enemy or loot is the same every time you look.</summary>
        public int Seed { get; set; }

        /// <summary>True once you have been here.</summary>
        public bool Cleared { get; set; }
    }

    /// <summary>
    /// A zone's adventure map, like a roguelike's: 2 to 4 starting points, 8 to 12 stops on every
    /// path, and the world boss at the end. Paths branch, cross and merge, and every path reaches the boss.
    ///
    /// You walk one stop at a time, always forward, and must walk a whole path to reach the boss.
    /// At the boss you can fight, or loop back and start a fresh map to farm more.
    /// Saved with the run.
    /// </summary>
    public class AdventureMap
    {
        /// <summary>How many rows the map has.</summary>
        public const int LaneCount = 7;

        /// <summary>Which map of this run this is (1, 2, ...). Part of the seed.</summary>
        public int Number { get; set; }

        /// <summary>The zone this map belongs to (the run's CurrentBiomeIndex when it was made).</summary>
        public int BiomeIndex { get; set; }

        /// <summary>Stops on every path before the boss (8 to 12). The boss is in this column.</summary>
        public int Steps { get; set; }

        public List<MapNode> Nodes { get; set; } = new();

        /// <summary>Where you are. Null = you have not picked a starting point yet.</summary>
        public int? CurrentNodeId { get; set; }

        /// <summary>The stops you have walked through, in order.</summary>
        public List<int> Visited { get; set; } = new();

        [JsonIgnore] public MapNode Boss => Nodes.First(n => n.Type == MapNodeType.Boss);
        [JsonIgnore] public MapNode? Current => CurrentNodeId is int id ? Find(id) : null;
        [JsonIgnore] public IEnumerable<MapNode> Starts => Nodes.Where(n => n.Column == 0);

        public MapNode? Find(int id) => Nodes.FirstOrDefault(n => n.Id == id);

        /// <summary>The stops you can go to now: a starting point, or the next stops from where you are.</summary>
        public IEnumerable<MapNode> Reachable()
            => Current is MapNode here ? here.Next.Select(Find).OfType<MapNode>() : Starts;

        public bool CanReach(MapNode node) => Reachable().Any(n => n.Id == node.Id);

        /// <summary>True when the next step is the boss: you have walked a whole path.</summary>
        [JsonIgnore] public bool AtBossGate => Current?.Next.Contains(Boss.Id) == true;

        /// <summary>Move onto a stop and mark it done (call when its event is over).</summary>
        public void MoveTo(MapNode node)
        {
            if (!CanReach(node)) throw new InvalidOperationException($"Stop {node.Id} can't be reached from here.");
            node.Cleared = true;
            CurrentNodeId = node.Id;
            Visited.Add(node.Id);
        }

        /// <summary>
        /// The enemy at a fight stop, made from the stop's own seed so it is the same each time you look.
        /// It is built for your level now, so it keeps up if you level up on the way.
        /// The starting stops are an easy start: never above your level.
        /// </summary>
        public static Enemy EnemyAt(MapNode node, Character player, Biome biome)
        {
            var tier = node.Type == MapNodeType.Elite ? EnemyTier.Elite : EnemyTier.Normal;
            var enemy = EnemyGenerator.GenerateEnemy(player.Level, player, biome, tier, new Random(node.Seed));
            for (int k = 1; node.Column == 0 && enemy.Level > player.Level && k <= 30; k++)
                enemy = EnemyGenerator.GenerateEnemy(player.Level, player, biome, tier, new Random(node.Seed + k));
            return enemy;
        }
    }

    /// <summary>How dangerous a fight looks, like WoW's coloured level numbers ("con" colours).</summary>
    public enum Threat { Trivial, Easy, Even, Hard, Deadly }

    public static class ThreatRating
    {
        /// <summary>
        /// Grey below you, green a little below, yellow your level, orange 1-2 above, red 3+ above.
        /// Elites count one step harder.
        /// </summary>
        public static Threat Of(Enemy enemy, int playerLevel)
        {
            int gap = enemy.Level - playerLevel;
            int step = gap <= -3 ? 0 : gap < 0 ? 1 : gap == 0 ? 2 : gap <= 2 ? 3 : 4;
            if (enemy.IsElite) step++;
            return (Threat)Math.Min(step, (int)Threat.Deadly);
        }
    }

    /// <summary>Makes adventure maps. Same seed, same map.</summary>
    public static class MapGenerator
    {
        public const int MinSteps = 8, MaxSteps = 12, MinStarts = 2, MaxStarts = 4;

        /// <summary>The most two full paths may differ in danger (see <see cref="Danger"/>); "roughly fair".</summary>
        public const double MaxDangerSpread = 5.0;

        /// <summary>The seed for a run's Nth map in a zone: from the run seed, so a shared seed gives the same maps.</summary>
        public static int SeedFor(string runSeed, int biomeIndex, int number)
            => new RunRng(runSeed).RollInt($"Map:{biomeIndex}:{number}", 0, int.MaxValue - 1);

        public static AdventureMap Generate(int seed, int biomeIndex, int number, int playerLevel)
        {
            var rng = new Random(seed);
            var map = new AdventureMap { Number = number, BiomeIndex = biomeIndex, Steps = rng.Next(MinSteps, MaxSteps + 1) };

            BuildPaths(map, rng);

            // Pick stop types until the paths are roughly as dangerous as each other (not perfectly).
            Dictionary<int, MapNodeType>? best = null;
            double bestSpread = double.MaxValue;
            for (int attempt = 0; attempt < 40 && bestSpread > MaxDangerSpread; attempt++)
            {
                var types = RollTypes(map, rng, playerLevel);
                double spread = DangerSpread(map, types);
                if (spread < bestSpread) { bestSpread = spread; best = types; }
            }
            Even(map, best!, playerLevel);
            foreach (var n in map.Nodes) n.Type = best![n.Id];
            foreach (var n in map.Nodes) n.Seed = rng.Next();
            return map;
        }

        /// <summary>
        /// Lays out the paths: one walker per starting point plus a few that split off, each stepping
        /// forward a column at a time and drifting up or down a row. Walkers on the same spot share
        /// the stop, which is how paths cross and merge. Walkers starting on the top or bottom edge
        /// mostly keep straight, giving the long, lonely outside paths.
        /// </summary>
        private static void BuildPaths(AdventureMap map, Random rng)
        {
            int starts = rng.Next(MinStarts, MaxStarts + 1);
            var startLanes = Enumerable.Range(0, AdventureMap.LaneCount).OrderBy(_ => rng.Next()).Take(starts).OrderBy(l => l).ToList();
            var walks = new List<int>(startLanes);
            int extra = rng.Next(1, 4);
            for (int i = 0; i < extra; i++) walks.Add(startLanes[rng.Next(startLanes.Count)]);

            var at = new Dictionary<(int col, int lane), MapNode>();
            MapNode NodeAt(int col, int lane)
            {
                if (!at.TryGetValue((col, lane), out var node))
                {
                    node = new MapNode { Id = map.Nodes.Count, Column = col, Lane = lane };
                    map.Nodes.Add(node);
                    at[(col, lane)] = node;
                }
                return node;
            }

            foreach (int startLane in walks)
            {
                int lane = startLane;
                bool edge = startLane == 0 || startLane == AdventureMap.LaneCount - 1;
                MapNode? previous = null;
                for (int col = 0; col < map.Steps; col++)
                {
                    var node = NodeAt(col, lane);
                    if (previous != null && !previous.Next.Contains(node.Id)) previous.Next.Add(node.Id);
                    previous = node;

                    int roll = rng.Next(100);
                    int stay = edge ? 75 : 50;
                    int drift = roll < stay ? 0 : roll < stay + (100 - stay) / 2 ? -1 : 1;
                    lane = Math.Clamp(lane + drift, 0, AdventureMap.LaneCount - 1);
                }
            }

            var boss = new MapNode { Id = map.Nodes.Count, Column = map.Steps, Lane = AdventureMap.LaneCount / 2, Type = MapNodeType.Boss };
            map.Nodes.Add(boss);
            foreach (var last in map.Nodes.Where(n => n.Column == map.Steps - 1)) last.Next.Add(boss.Id);
        }

        /// <summary>
        /// Stop types: the first column is always a fight (an easy start); the next two have no camps or
        /// elites; the stop before the boss is often a camp; the rest are mostly fights, with "?" stops,
        /// elites (from level 3), chests and camps mixed in.
        /// </summary>
        private static Dictionary<int, MapNodeType> RollTypes(AdventureMap map, Random rng, int playerLevel)
        {
            var types = new Dictionary<int, MapNodeType>();
            foreach (var n in map.Nodes)
            {
                if (n.Type == MapNodeType.Boss) { types[n.Id] = MapNodeType.Boss; continue; }
                if (n.Column == 0) { types[n.Id] = MapNodeType.Fight; continue; }
                if (n.Column == map.Steps - 1) { types[n.Id] = rng.Next(100) < 40 ? MapNodeType.Campfire : MapNodeType.Fight; continue; }

                bool early = n.Column <= 2;
                int roll = rng.Next(100);
                var type = roll < 45 ? MapNodeType.Fight
                         : roll < 67 ? MapNodeType.Mystery
                         : roll < 79 ? MapNodeType.Elite
                         : roll < 88 ? MapNodeType.Treasure
                         : MapNodeType.Campfire;
                if (type == MapNodeType.Elite && (early || playerLevel < AdventureResolver.MinEliteLevel)) type = MapNodeType.Fight;
                if (type == MapNodeType.Campfire && early) type = MapNodeType.Mystery;
                types[n.Id] = type;
            }
            return types;
        }

        /// <summary>
        /// Evens out the paths a little: while the hardest path is much harder than the easiest, make
        /// one stop on the hardest path (that the easiest path does not share) a step easier, or one
        /// stop on the easiest path a step harder. Stops early on the map are left alone.
        /// </summary>
        private static void Even(AdventureMap map, Dictionary<int, MapNodeType> types, int playerLevel)
        {
            for (int guard = 0; guard < 30 && DangerSpread(map, types) > MaxDangerSpread; guard++)
            {
                var hard = Path(map, types, hardest: true);
                var easy = Path(map, types, hardest: false);
                var easier = hard.Except(easy).Select(map.Find).OfType<MapNode>()
                    .Where(n => n.Column > 0 && n.Type != MapNodeType.Boss && Easier(types[n.Id]) != null)
                    .OrderByDescending(n => Danger(types[n.Id])).FirstOrDefault();
                if (easier != null) { types[easier.Id] = Easier(types[easier.Id])!.Value; continue; }

                var harder = easy.Except(hard).Select(map.Find).OfType<MapNode>()
                    .Where(n => n.Column > 2 && n.Type != MapNodeType.Boss && Harder(types[n.Id], playerLevel) != null)
                    .OrderBy(n => Danger(types[n.Id])).FirstOrDefault();
                if (harder == null) break;
                types[harder.Id] = Harder(types[harder.Id], playerLevel)!.Value;
            }
        }

        private static MapNodeType? Easier(MapNodeType t) => t switch
        {
            MapNodeType.Elite => MapNodeType.Fight,
            MapNodeType.Fight => MapNodeType.Mystery,
            MapNodeType.Mystery => MapNodeType.Treasure,
            _ => null,
        };

        private static MapNodeType? Harder(MapNodeType t, int playerLevel) => t switch
        {
            MapNodeType.Campfire => MapNodeType.Mystery,
            MapNodeType.Treasure => MapNodeType.Mystery,
            MapNodeType.Mystery => MapNodeType.Fight,
            MapNodeType.Fight when playerLevel >= AdventureResolver.MinEliteLevel => MapNodeType.Elite,
            _ => null,
        };

        /// <summary>The stops on the hardest (or easiest) full path, start to boss.</summary>
        private static List<int> Path(AdventureMap map, IReadOnlyDictionary<int, MapNodeType> types, bool hardest)
        {
            var best = new Dictionary<int, double>();
            var pick = new Dictionary<int, int>();
            foreach (var n in map.Nodes.OrderByDescending(n => n.Column))
            {
                double own = Danger(types[n.Id]);
                if (n.Next.Count == 0) { best[n.Id] = own; continue; }
                int chosen = hardest ? n.Next.OrderByDescending(x => best[x]).First() : n.Next.OrderBy(x => best[x]).First();
                pick[n.Id] = chosen;
                best[n.Id] = own + best[chosen];
            }
            var starts = map.Starts.Select(n => n.Id);
            int at = hardest ? starts.OrderByDescending(x => best[x]).First() : starts.OrderBy(x => best[x]).First();
            var path = new List<int> { at };
            while (pick.TryGetValue(at, out int next)) { path.Add(next); at = next; }
            return path;
        }

        /// <summary>How much a stop adds to a path's danger: fights and elites add, chests and camps take away.</summary>
        public static double Danger(MapNodeType type) => type switch
        {
            MapNodeType.Fight => 2,
            MapNodeType.Elite => 4,
            MapNodeType.Mystery => 1,
            MapNodeType.Treasure => -1,
            MapNodeType.Campfire => -2,
            _ => 0,
        };

        /// <summary>The difference between the most and least dangerous full path to the boss.</summary>
        public static double DangerSpread(AdventureMap map, IReadOnlyDictionary<int, MapNodeType>? types = null)
        {
            var (lo, hi) = DangerRange(map, types);
            return hi - lo;
        }

        /// <summary>The least and most dangerous full path (start to boss).</summary>
        public static (double min, double max) DangerRange(AdventureMap map, IReadOnlyDictionary<int, MapNodeType>? types = null)
        {
            MapNodeType TypeOf(MapNode n) => types != null && types.TryGetValue(n.Id, out var t) ? t : n.Type;
            var min = new Dictionary<int, double>();
            var max = new Dictionary<int, double>();
            foreach (var n in map.Nodes.OrderByDescending(n => n.Column))
            {
                double own = Danger(TypeOf(n));
                var next = n.Next.Select(map.Find).OfType<MapNode>().ToList();
                min[n.Id] = own + (next.Count == 0 ? 0 : next.Min(x => min[x.Id]));
                max[n.Id] = own + (next.Count == 0 ? 0 : next.Max(x => max[x.Id]));
            }
            var starts = map.Starts.ToList();
            return (starts.Min(s => min[s.Id]), starts.Max(s => max[s.Id]));
        }
    }
}
