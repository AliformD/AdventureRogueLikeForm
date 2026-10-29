using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 8F: the adventure map rules. 2 to 4 starts, 8 to 12 stops on every path,
/// every path reaches the boss, the same seed gives the same map, and paths are roughly fair.
/// </summary>
[Collection("Enemy spell library")]
public class Phase8FMapTests
{
    private static IEnumerable<AdventureMap> ManyMaps(int count = 300, int level = 5)
        => Enumerable.Range(0, count).Select(i => MapGenerator.Generate(1000 + i * 7919, i % 3, 1, level));

    [Fact]
    public void Map_HasTwoToFourStarts_AndEightToTwelveSteps()
    {
        foreach (var map in ManyMaps())
        {
            int starts = map.Starts.Count();
            Assert.InRange(starts, MapGenerator.MinStarts, MapGenerator.MaxStarts);
            Assert.InRange(map.Steps, MapGenerator.MinSteps, MapGenerator.MaxSteps);
            Assert.Equal(map.Steps, map.Boss.Column);
            Assert.Single(map.Nodes, n => n.Type == MapNodeType.Boss);
        }
    }

    [Fact]
    public void EveryStop_LeadsToTheBoss_AndLinksOnlyOneColumnForward()
    {
        foreach (var map in ManyMaps())
        {
            foreach (var n in map.Nodes.Where(n => n.Type != MapNodeType.Boss))
            {
                Assert.NotEmpty(n.Next);
                foreach (var next in n.Next.Select(map.Find))
                    Assert.Equal(n.Column + 1, next!.Column);
            }
            // Every non-start stop has a way in.
            var hasParent = map.Nodes.SelectMany(n => n.Next).ToHashSet();
            Assert.All(map.Nodes.Where(n => n.Column > 0), n => Assert.Contains(n.Id, hasParent));
        }
    }

    [Fact]
    public void SomeMaps_HaveCrossingsAndSplits()
    {
        var maps = ManyMaps().ToList();
        // A split: a stop with two ways on. A merge: a stop two paths lead into.
        Assert.Contains(maps, m => m.Nodes.Any(n => n.Type != MapNodeType.Boss && n.Next.Count >= 2));
        Assert.Contains(maps, m => m.Nodes.Any(n => n.Column > 0 && n.Column < m.Steps
            && m.Nodes.Count(p => p.Next.Contains(n.Id)) >= 2));
    }

    [Fact]
    public void SameSeed_GivesTheSameMap()
    {
        var a = MapGenerator.Generate(42, 1, 2, 6);
        var b = MapGenerator.Generate(42, 1, 2, 6);
        Assert.Equal(Describe(a), Describe(b));
        Assert.NotEqual(Describe(a), Describe(MapGenerator.Generate(43, 1, 2, 6)));
    }

    [Fact]
    public void RunSeed_GivesTheSameMapSeed()
    {
        Assert.Equal(MapGenerator.SeedFor("abc", 0, 1), MapGenerator.SeedFor("abc", 0, 1));
        Assert.NotEqual(MapGenerator.SeedFor("abc", 0, 1), MapGenerator.SeedFor("abc", 0, 2));
    }

    [Fact]
    public void Paths_AreRoughlyFair()
    {
        var maps = ManyMaps().ToList();
        int fair = maps.Count(m => MapGenerator.DangerSpread(m) <= MapGenerator.MaxDangerSpread);
        Assert.True(fair >= maps.Count * 0.9, $"only {fair}/{maps.Count} maps were roughly fair");
        // ...but not perfectly fair: some maps have paths that differ.
        Assert.Contains(maps, m => MapGenerator.DangerSpread(m) > 0);
    }

    [Fact]
    public void StopTypes_FollowTheRules()
    {
        foreach (var map in ManyMaps(level: 1))
        {
            Assert.All(map.Starts, n => Assert.Equal(MapNodeType.Fight, n.Type));
            Assert.DoesNotContain(map.Nodes, n => n.Type == MapNodeType.Elite);   // no elites below level 3
            Assert.DoesNotContain(map.Nodes, n => n.Column <= 2 && n.Type == MapNodeType.Campfire);
        }
        var later = ManyMaps(level: 8).ToList();
        foreach (var t in new[] { MapNodeType.Elite, MapNodeType.Mystery, MapNodeType.Treasure, MapNodeType.Campfire })
            Assert.Contains(later, m => m.Nodes.Any(n => n.Type == t));
    }

    [Fact]
    public void Walking_OnlyGoesForward_AndReachesTheBossGate()
    {
        var map = MapGenerator.Generate(7, 0, 1, 5);
        Assert.Null(map.Current);
        Assert.Equal(map.Starts.Select(n => n.Id), map.Reachable().Select(n => n.Id));

        var notAStart = map.Nodes.First(n => n.Column == 1);
        Assert.Throws<InvalidOperationException>(() => map.MoveTo(notAStart));

        map.MoveTo(map.Starts.First());
        while (!map.AtBossGate)
        {
            Assert.False(map.CanReach(map.Boss));
            map.MoveTo(map.Reachable().First());
        }
        Assert.Equal(map.Steps, map.Visited.Count);
        Assert.True(map.CanReach(map.Boss));
        Assert.All(map.Visited, id => Assert.True(map.Find(id)!.Cleared));
    }

    [Fact]
    public void FightStop_ShowsTheSameEnemyEveryTime_FromTheZone()
    {
        FightSimulator.LoadGameData();
        var player = GameRun.CreatePlayerForClass("Warrior");
        var biome = BiomeDefinitions.All[0];
        var map = MapGenerator.Generate(99, 0, 1, player.Level);
        var node = map.Starts.First();
        var a = AdventureMap.EnemyAt(node, player, biome);
        var b = AdventureMap.EnemyAt(node, player, biome);
        Assert.Equal(a.Name, b.Name);
        Assert.Equal(a.HP, b.HP);

        // Fighting the stop gives the enemy that was shown.
        var result = AdventureResolver.ResolveNode(node, player, biome);
        Assert.Equal(AdventureOutcomeType.StandardCombat, result.OutcomeType);
        Assert.Equal(a.Name, result.Enemy.Name);
    }

    [Fact]
    public void StartingStops_AreNeverAboveYourLevel()
    {
        FightSimulator.LoadGameData();
        var player = GameRun.CreatePlayerForClass("Rogue");
        foreach (var map in ManyMaps(100, player.Level))
            foreach (var start in map.Starts)
                Assert.True(AdventureMap.EnemyAt(start, player, BiomeDefinitions.All[map.BiomeIndex]).Level <= player.Level);
    }

    [Fact]
    public void TreasureAndMystery_GiveSomething()
    {
        FightSimulator.LoadGameData();
        var player = GameRun.CreatePlayerForClass("Mage");
        var biome = BiomeDefinitions.All[1];
        var chest = new MapNode { Type = MapNodeType.Treasure, Seed = 5 };
        var loot = AdventureResolver.ResolveNode(chest, player, biome);
        Assert.Single(loot.FoundItems);
        Assert.True(loot.Gold > 0);

        var seen = new HashSet<AdventureOutcomeType>();
        for (int s = 0; s < 200; s++)
            seen.Add(AdventureResolver.ResolveNode(new MapNode { Type = MapNodeType.Mystery, Seed = s }, player, biome).OutcomeType);
        Assert.Contains(AdventureOutcomeType.StandardCombat, seen);
        Assert.Contains(AdventureOutcomeType.LootFind, seen);
        Assert.Contains(AdventureOutcomeType.GoldFind, seen);
        Assert.Contains(AdventureOutcomeType.NPC, seen);
    }

    [Fact]
    public void Threat_UsesConColours()
    {
        var e = new Enemy("Test", "Warrior", "Wolf", 100, 10, 5, 10, false) { Level = 10 };
        Assert.Equal(Threat.Even, ThreatRating.Of(e, 10));
        Assert.Equal(Threat.Trivial, ThreatRating.Of(e, 14));
        Assert.Equal(Threat.Hard, ThreatRating.Of(e, 9));
        Assert.Equal(Threat.Deadly, ThreatRating.Of(e, 5));
    }

    [Fact]
    public void GameRun_MakesNewMapsPerZone_AndSavesTheMap()
    {
        FightSimulator.LoadGameData();
        var run = GameRun.StartNewRun("Warrior", "map-test");
        var first = run.EnsureMap();
        Assert.Same(first, run.EnsureMap());
        Assert.Equal(1, first.Number);

        first.MoveTo(first.Starts.First());
        var loop = run.NewMap();
        Assert.Equal(2, loop.Number);

        string path = Path.Combine(Path.GetTempPath(), $"arl-map-{Guid.NewGuid():N}.json");
        try
        {
            SaveSystem.SaveToFile(path, run, new List<Spell>());
            var back = SaveSystem.LoadFromFile(path, new List<Spell>()).Run!;
            Assert.NotNull(back.Map);
            Assert.Equal(Describe(run.Map!), Describe(back.Map!));
            Assert.Same(back.Map, back.EnsureMap());
        }
        finally { File.Delete(path); }

        run.CurrentBiomeIndex = 1;
        var nextZone = run.EnsureMap();
        Assert.Equal(1, nextZone.BiomeIndex);
        Assert.Equal(1, nextZone.Number);
    }

    private static string Describe(AdventureMap m)
        => $"{m.Steps}|{m.CurrentNodeId}|" + string.Join(";", m.Nodes.Select(n =>
            $"{n.Id}:{n.Column},{n.Lane},{n.Type},{n.Seed},{n.Cleared}>{string.Join(",", n.Next)}"));
}

/// <summary>Tests for Phase 8H: camp is always open; resting from town heals after 3 wins.</summary>
public class Phase8HCampTests
{
    [Fact]
    public void Camp_IsAlwaysOpen_AndHealsAfterThreeWins()
    {
        var run = GameRun.StartNewRun("Warrior", "camp-test");
        Assert.True(run.CanRest);
        Assert.False(run.CampHealReady);
        run.KillCounter = GameRun.FightsPerCampHeal;
        Assert.True(run.CampHealReady);

        new AdventureRogueLikeForm.Logic.Controllers.RunFlowController().ExecuteRest(run);
        Assert.False(run.CampHealReady);
        Assert.True(run.CanRest);
    }
}
