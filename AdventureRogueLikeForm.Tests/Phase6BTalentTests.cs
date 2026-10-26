using AdventureRogueLikeForm.Logic;
using Newtonsoft.Json;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

public class Phase6BTalentTests
{
    private static TalentFile SmallTree() => new()
    {
        Classes = new Dictionary<string, List<Talent>>
        {
            ["Warrior"] = new List<Talent>
            {
                new() { Id = "w_hp", Name = "Toughness", Tier = 0, MaxRank = 2, Stat = "MaxHp", PerRank = 10 },
                new() { Id = "w_str", Name = "Brute", Tier = 0, MaxRank = 3, Stat = "Strength", PerRank = 2 },
                new() { Id = "w_crit", Name = "Deadly", Tier = 1, MaxRank = 3, Stat = "Crit", PerRank = 3 },
            }
        }
    };

    private static Character NewWarrior(int points)
    {
        TalentLibrary.Use(SmallTree());
        return new Character { ClassType = "Warrior", TalenPoints = points, MaxHp = 100, Hp = 100 };
    }

    [Fact]
    public void Spending_UsesAPoint_AndAddsTheBonus()
    {
        var c = NewWarrior(2);
        Assert.True(TalentLibrary.TrySpend(c, "w_hp"));
        Assert.Equal(1, c.TalenPoints);
        Assert.Equal(1, TalentLibrary.GetRank(c, "w_hp"));
        Assert.Equal(110, c.MaxHp);
        Assert.Equal(110, c.Hp);
    }

    [Fact]
    public void Spending_Strength_UpdatesAttackPower()
    {
        var c = NewWarrior(1);
        TalentLibrary.TrySpend(c, "w_str");
        Assert.Equal(2, c.Strength);
        Assert.Equal(2, c.AttackPower);
    }

    [Fact]
    public void CannotSpend_WithNoPoints()
    {
        var c = NewWarrior(0);
        Assert.False(TalentLibrary.TrySpend(c, "w_hp"));
        Assert.Equal(100, c.MaxHp);
    }

    [Fact]
    public void CannotSpend_PastMaxRank()
    {
        var c = NewWarrior(5);
        Assert.True(TalentLibrary.TrySpend(c, "w_hp"));
        Assert.True(TalentLibrary.TrySpend(c, "w_hp"));
        Assert.False(TalentLibrary.TrySpend(c, "w_hp"));
        Assert.Equal(120, c.MaxHp);
        Assert.Equal(3, c.TalenPoints);
    }

    [Fact]
    public void SecondRow_StaysLocked_UntilEnoughPointsAreSpent()
    {
        var c = NewWarrior(10);
        Assert.False(TalentLibrary.TrySpend(c, "w_crit"));
        TalentLibrary.TrySpend(c, "w_hp");
        TalentLibrary.TrySpend(c, "w_str");
        Assert.False(TalentLibrary.TrySpend(c, "w_crit"));
        TalentLibrary.TrySpend(c, "w_str");
        Assert.True(TalentLibrary.TrySpend(c, "w_crit"));
        Assert.Equal(3, c.CritRating);
    }

    [Fact]
    public void UnknownTalent_IsRefused()
    {
        var c = NewWarrior(3);
        Assert.False(TalentLibrary.TrySpend(c, "nope"));
        Assert.Equal(3, c.TalenPoints);
    }

    [Fact]
    public void SaveAndLoad_KeepsRanksAndPoints()
    {
        var c = NewWarrior(3);
        TalentLibrary.TrySpend(c, "w_hp");
        TalentLibrary.TrySpend(c, "w_str");

        var dto = SaveSystem.CaptureCharacter(c);
        var back = SaveSystem.HydrateCharacter(dto, new List<Spell>());

        Assert.Equal(1, back.TalenPoints);
        Assert.Equal(1, TalentLibrary.GetRank(back, "w_hp"));
        Assert.Equal(1, TalentLibrary.GetRank(back, "w_str"));
        Assert.Equal(c.MaxHp, back.MaxHp); // bonus is not added twice
        Assert.Equal(c.Strength, back.Strength);
    }

    [Fact]
    public void TalentsJson_EveryClassHasUsableTalents()
    {
        var file = JsonConvert.DeserializeObject<TalentFile>(File.ReadAllText(FindDataFile("talents.json")))!;
        string[] classes = { "Warrior", "Monk", "Mage", "Rogue", "Priest", "Hunter", "Warlock", "Paladin", "Shaman" };
        string[] stats = { "maxhp", "maxmana", "armor", "strength", "intellect", "dexterity", "spirit", "dodge",
                           "crit", "hit", "parry", "block", "manaregen", "hpregen" };

        foreach (var cls in classes)
        {
            Assert.True(file.Classes.TryGetValue(cls, out var list), $"{cls} has no talents");
            Assert.True(list!.Count >= 4, $"{cls} has too few talents");
            Assert.Equal(list.Count, list.Select(t => t.Id).Distinct().Count());
            Assert.Contains(list, t => t.Tier == 0);
            foreach (var t in list)
            {
                Assert.Contains(t.Stat.ToLowerInvariant(), stats);
                Assert.True(t.MaxRank > 0 && t.PerRank > 0, $"{t.Id} has no effect");
                Assert.False(string.IsNullOrWhiteSpace(t.Description), $"{t.Id} has no description");
            }
        }
    }

    private static string FindDataFile(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            foreach (var path in new[]
            {
                Path.Combine(dir.FullName, "Data", fileName),
                Path.Combine(dir.FullName, "AdventureRogueLikeForm", "Data", fileName)
            })
                if (File.Exists(path)) return path;
            dir = dir.Parent;
        }
        throw new FileNotFoundException(fileName);
    }
}
