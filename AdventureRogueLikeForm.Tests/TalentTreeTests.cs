using AdventureRogueLikeForm.Logic;
using Newtonsoft.Json;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// The talent trees (design/talents.md): 3 trees per class, 7 rows, row N opens at 5 x (N - 1)
/// points in that tree, respec, and saves that keep only the ranks.
/// </summary>
[Collection("Enemy spell library")]   // TalentLibrary is shared (static), like the enemy spell library
public class TalentTreeTests
{
    private static readonly string[] Classes =
        { "Warrior", "Mage", "Rogue", "Monk", "Priest", "Shaman", "Hunter", "Warlock", "Paladin", "Druid" };

    private static void LoadRealTalents()
    {
        string data = Path.GetDirectoryName(FightSimulator.FindDataFile("spells.json"))!;
        TalentLibrary.LoadFolder(Path.Combine(data, "Talents"));
        TalentLibrary.LoadLegacy(Path.Combine(data, "talents_legacy.json"));
    }

    private static Character NewHero(string cls, int points, int level = 20) => new()
    {
        ClassType = cls, Level = level, TalentPoints = points, MaxHp = 200, Hp = 200, MaxMana = 100, Mana = 100,
        Armor = 50, Spirit = 10,
    };

    private static void Spend(Character c, string id, int ranks, bool relics = false)
    {
        for (int i = 0; i < ranks; i++)
            Assert.True(TalentLibrary.TrySpend(c, id, relics), $"could not buy {id}: {TalentLibrary.WhyCannotSpend(c, TalentLibrary.Find(id)!, relics)}");
    }

    [Fact]
    public void EveryClass_HasThreeTreesOfSevenRows_AndAReachableCapstone()
    {
        LoadRealTalents();
        var allIds = new HashSet<string>();
        foreach (var cls in Classes)
        {
            var trees = TalentLibrary.GetTrees(cls);
            Assert.True(trees.Count == 3, $"{cls} has {trees.Count} trees");
            foreach (var tree in trees)
            {
                Assert.Equal(Enumerable.Range(1, 7), tree.Talents.Select(t => t.Row).Distinct().OrderBy(r => r));
                Assert.Single(tree.Talents.Where(t => t.Row == 7));
                foreach (var t in tree.Talents)
                {
                    Assert.True(allIds.Add(t.Id), $"duplicate id {t.Id}");
                    Assert.InRange(t.Column, 0, 3);
                    Assert.True(t.MaxRank is >= 1 and <= 5, $"{t.Id} rank {t.MaxRank}");
                    Assert.NotEmpty(t.Effects);
                    Assert.False(string.IsNullOrWhiteSpace(t.Description), $"{t.Id} has no description");
                    if (t.Requires != null)
                    {
                        var req = TalentLibrary.Find(t.Requires);
                        Assert.True(req != null && req.Tree == tree && req.Row < t.Row, $"{t.Id} needs a bad talent");
                    }
                }
                // Without relic talents, rows 1 to 6 still hold the 30 points the capstone needs.
                int open = tree.Talents.Where(t => t.Row < 7 && !t.Relic).Sum(t => t.MaxRank);
                Assert.True(open >= 30, $"{cls} {tree.Name}: only {open} points before the capstone");
            }
        }
    }

    [Fact]
    public void Capstone_CanBeBoughtWith30PointsInTheTree()
    {
        LoadRealTalents();
        foreach (var cls in Classes)
            foreach (var tree in TalentLibrary.GetTrees(cls))
            {
                var c = NewHero(cls, 49, level: 50);
                // Fill the tree top-down, like a player would, until the capstone opens.
                for (int row = 1; row <= 6 && TalentLibrary.PointsInTree(c, tree) < 30; row++)
                    foreach (var t in tree.Talents.Where(t => t.Row == row).OrderBy(t => t.Requires == null ? 0 : 1))
                        while (TalentLibrary.PointsInTree(c, tree) < 30 && TalentLibrary.TrySpend(c, t.Id)) { }
                var cap = tree.Talents.Single(t => t.Row == 7);
                Assert.True(TalentLibrary.TrySpend(c, cap.Id), $"{cls} {tree.Name}: {TalentLibrary.WhyCannotSpend(c, cap)}");
                Assert.Equal(31, TalentLibrary.PointsSpent(c));
            }
    }

    [Fact]
    public void RowsOpen_OnlyFromPointsInTheSameTree()
    {
        LoadRealTalents();
        var c = NewHero("Warrior", 20);
        // Row 2 of Arms needs 5 points in Arms. Points in Fury don't count.
        Spend(c, "war_cruelty", 5);                       // Fury row 1
        Assert.False(TalentLibrary.TrySpend(c, "war_improved_rend"));
        Assert.Contains("Needs 5 points in Arms", TalentLibrary.WhyCannotSpend(c, TalentLibrary.Find("war_improved_rend")!));
        Spend(c, "war_deflection", 5);                    // Arms row 1
        Spend(c, "war_improved_rend", 1);
    }

    [Fact]
    public void ANeededTalent_MustBeAtMaxRankFirst()
    {
        LoadRealTalents();
        var c = NewHero("Warrior", 30);
        Spend(c, "war_deflection", 5);
        Spend(c, "war_improved_rend", 3);
        Spend(c, "war_tactical_mastery", 2);              // 10 in Arms: row 3 open
        Spend(c, "war_improved_overpower", 2);
        Spend(c, "war_anger_management", 1);
        Spend(c, "war_deep_wounds", 2);                   // 15 in Arms: row 4 open
        Assert.Contains("Deep Wounds", TalentLibrary.WhyCannotSpend(c, TalentLibrary.Find("war_impale")!));
        Spend(c, "war_deep_wounds", 1);
        Spend(c, "war_impale", 1);
    }

    [Fact]
    public void RelicTalents_StayLocked_UntilAWorldBossIsBeaten()
    {
        LoadRealTalents();
        var relic = TalentLibrary.GetTalents("Mage").First(t => t.Relic);
        var c = NewHero("Mage", 49, 50);
        c.TalentRanks[relic.Id] = 0;
        // Fill the relic's tree enough to open its row.
        foreach (var t in relic.Tree.Talents.Where(t => t.Row < relic.Row && t.Requires == null))
            while (TalentLibrary.TrySpend(c, t.Id)) { }
        Assert.Contains("Relic", TalentLibrary.WhyCannotSpend(c, relic, relicsUnlocked: false));
        Assert.True(TalentLibrary.TrySpend(c, relic.Id, relicsUnlocked: true));
    }

    [Fact]
    public void FortyNinePoints_CannotBuyEverything()
    {
        LoadRealTalents();
        foreach (var cls in Classes)
            Assert.True(TalentLibrary.GetTalents(cls).Sum(t => t.MaxRank) > 49 * 2, $"{cls} trees are too small");
    }

    [Fact]
    public void Respec_FirstIsFree_ThenGoldDoubles()
    {
        LoadRealTalents();
        var c = NewHero("Warrior", 5, level: 12);
        c.GoldCoins = 1000;
        Spend(c, "war_deflection", 3);
        Assert.Equal(0, TalentLibrary.RespecCost(c));
        Assert.True(TalentLibrary.TryRespec(c));
        Assert.Equal(5, c.TalentPoints);
        Assert.Equal(0, TalentLibrary.PointsSpent(c));
        Assert.Equal(1000, c.GoldCoins);

        Spend(c, "war_deflection", 1);
        Assert.Equal(120, TalentLibrary.RespecCost(c));   // 10 x level 12
        Assert.True(TalentLibrary.TryRespec(c));
        Assert.Equal(880, c.GoldCoins);
        Spend(c, "war_deflection", 1);
        Assert.Equal(240, TalentLibrary.RespecCost(c));   // doubles

        c.GoldCoins = 10;
        Assert.False(TalentLibrary.TryRespec(c));
        Assert.Contains("240 gold", TalentLibrary.WhyCannotRespec(c));
    }

    [Fact]
    public void RemovingARank_IsRefused_WhenItWouldBreakARowLock()
    {
        LoadRealTalents();
        var c = NewHero("Warrior", 10);
        Spend(c, "war_deflection", 5);
        Spend(c, "war_improved_rend", 1);
        Assert.False(TalentLibrary.TryRemoveRank(c, "war_deflection"));   // row 2 would lose its 5 points
        Assert.True(TalentLibrary.TryRemoveRank(c, "war_improved_rend"));
        Assert.True(TalentLibrary.TryRemoveRank(c, "war_deflection"));
        Assert.Equal(4, TalentLibrary.GetRank(c, "war_deflection"));
        Assert.Equal(6, c.TalentPoints);
    }

    [Fact]
    public void StatTalents_AreWorkedOutFromRanks_AndNeverSavedInsideTheStats()
    {
        LoadRealTalents();
        var c = NewHero("Monk", 5);
        Spend(c, "mon_iron_body", 5);                     // +10% max HP
        Assert.Equal(220, c.MaxHp);
        Assert.Equal(220, c.Hp);                          // buying it raises current HP too

        var dto = SaveSystem.CaptureCharacter(c);
        Assert.Equal(200, dto.MaxHp);                     // the save keeps the stat without the talent
        Assert.Equal(5, dto.TalentRanks["mon_iron_body"]);

        var back = SaveSystem.HydrateCharacter(dto, new List<Spell>());
        Assert.Equal(220, back.MaxHp);                    // worked out again from the ranks, not doubled
        Assert.Equal(220, back.Hp);

        // A reset takes the bonus off again.
        Assert.True(TalentLibrary.TryRespec(back));
        Assert.Equal(200, back.MaxHp);
        Assert.Equal(200, back.Hp);
    }

    [Fact]
    public void PercentStatTalents_FollowLevelUps()
    {
        LoadRealTalents();
        var c = NewHero("Monk", 5);
        c.GrowthTemplate = new ClassLevelUpGrowth { Hp = 100 };
        Spend(c, "mon_iron_body", 5);
        c.LevelUp();                                      // base 200 -> 300, +10% = 330
        Assert.Equal(330, c.MaxHp);
        Assert.Equal(330, c.Hp);
    }

    [Fact]
    public void OldSaves_GetTheirOldTalentBonusesTakenOut_AndPointsRefunded()
    {
        LoadRealTalents();
        // A save from before the trees: 3 ranks of the old Toughness (+10 max HP each) were inside MaxHp.
        string json = @"{ ""Level"": 10, ""ClassType"": ""Warrior"", ""TalenPoints"": 2,
                          ""TalentRanks"": { ""war_toughness"": 3, ""war_brute_force"": 1 },
                          ""Hp"": 230, ""MaxHp"": 230, ""Strength"": 12, ""MaxMana"": 100 }";
        var dto = JsonConvert.DeserializeObject<CharacterStateDto>(json)!;
        Assert.Equal(2, dto.TalentPoints);                // the old misspelled field still loads

        var c = SaveSystem.HydrateCharacter(dto, new List<Spell>());
        Assert.Equal(200, c.MaxHp);                       // 230 - 3 x 10
        Assert.Equal(10, c.Strength);                     // 12 - 1 x 2
        Assert.Equal(6, c.TalentPoints);                  // 2 + 4 refunded
        Assert.Empty(c.TalentRanks);

        // Saving again writes the new spelling, and loading it again changes nothing.
        string again = JsonConvert.SerializeObject(SaveSystem.CaptureCharacter(c));
        Assert.DoesNotContain("TalenPoints", again);
        var c2 = SaveSystem.HydrateCharacter(JsonConvert.DeserializeObject<CharacterStateDto>(again)!, new List<Spell>());
        Assert.Equal(200, c2.MaxHp);
        Assert.Equal(6, c2.TalentPoints);
    }

    [Fact]
    public void ValuesResolve_PerRank()
    {
        var perRank = new TalentEffect { Value = "r*2" };
        Assert.Equal(6, perRank.ValueAt(3));
        var list = new TalentEffect { Value = new Newtonsoft.Json.Linq.JArray(3, 6, 10) };
        Assert.Equal(10, list.ValueAt(3));
        var gated = new TalentEffect { Value = -1, MinRank = 5 };
        Assert.Equal(0, gated.ValueAt(4));
        Assert.Equal(-1, gated.ValueAt(5));
    }

    [Fact]
    public void HoverText_WorksForEveryTalentAtEveryRank()
    {
        LoadRealTalents();
        foreach (var cls in Classes)
            foreach (var t in TalentLibrary.GetTalents(cls))
            {
                var c = NewHero(cls, 0);
                for (int r = 0; r <= t.MaxRank; r++)
                {
                    c.TalentRanks[t.Id] = r;
                    var lines = TalentText.Describe(c, t, relicsUnlocked: true);
                    Assert.StartsWith(t.Name, lines[0]);
                    Assert.Contains($"Rank {r}/{t.MaxRank}", lines[1]);
                }
            }
    }

    [Fact]
    public void HoverText_ShowsNowAndNextRank()
    {
        LoadRealTalents();
        var c = NewHero("Warrior", 5);
        Spend(c, "war_deflection", 2);
        var lines = TalentText.Describe(c, TalentLibrary.Find("war_deflection")!, false);
        Assert.Contains(lines, l => l.Contains("Now: Parry +2%") && l.Contains("Next rank: Parry +3%"));
    }

    [Fact]
    public void NeededTalents_SitInTheSameColumn_SoTheLineIsStraight()
    {
        LoadRealTalents();
        foreach (var cls in Classes)
            foreach (var t in TalentLibrary.GetTalents(cls).Where(t => t.Requires != null))
                Assert.Equal(TalentLibrary.Find(t.Requires!)!.Column, t.Column);
    }
}
