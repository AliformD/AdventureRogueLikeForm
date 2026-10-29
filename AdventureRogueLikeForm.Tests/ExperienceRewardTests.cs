using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>XP depends on the enemy's level, rank (elite, legendary) and on bosses.</summary>
public class ExperienceRewardTests
{
    private static Enemy Foe(int level, string name = "Wolf", bool elite = false)
        => new Enemy(name, "Warrior", "Beast", 100, 10, 5, 10, elite) { Level = level };

    [Fact]
    public void HigherLevelEnemies_GiveMoreXp()
    {
        Assert.True(ExperienceRewards.ForEnemy(Foe(10), 10, false) > ExperienceRewards.ForEnemy(Foe(5), 5, false));
        Assert.True(ExperienceRewards.ForEnemy(Foe(12), 10, false) > ExperienceRewards.ForEnemy(Foe(10), 10, false));
        Assert.True(ExperienceRewards.ForEnemy(Foe(8), 10, false) < ExperienceRewards.ForEnemy(Foe(10), 10, false));
    }

    [Fact]
    public void ElitesLegendariesAndBosses_GiveMore()
    {
        int normal = ExperienceRewards.ForEnemy(Foe(10), 10, false);
        int elite = ExperienceRewards.ForEnemy(Foe(10, elite: true), 10, true);
        int legendary = ExperienceRewards.ForEnemy(Foe(10, "Legendary Wolf", true), 10, true);
        int boss = ExperienceRewards.ForBoss(10, 10, isFinal: false);
        int final = ExperienceRewards.ForBoss(10, 10, isFinal: true);

        Assert.Equal(2 * normal, elite);
        Assert.Equal(3 * normal, legendary);
        Assert.Equal(10 * normal, boss);
        Assert.True(final > boss);
    }

    [Fact]
    public void FarBelowYourLevel_StillGivesSomething()
    {
        Assert.True(ExperienceRewards.ForEnemy(Foe(1), 30, false) >= 1);
    }

    [Fact]
    public void LevelOne_TakesAboutThreeFights()
    {
        var hero = new Character();
        int xp = ExperienceRewards.ForEnemy(Foe(1), 1, false);
        Assert.Equal(30, hero.XPToNextLevel);
        Assert.Equal(3, (int)Math.Ceiling(hero.XPToNextLevel / (double)xp));
    }

    [Fact]
    public void OldSave_XpIsScaledUp()
    {
        var dto = new CharacterStateDto { Level = 10, XP = 5, XPToNextLevel = 12, ClassType = "Warrior", Name = "Old" };
        var c = SaveSystem.HydrateCharacter(dto, new List<Spell>());
        Assert.Equal(50, c.XP);
        Assert.Equal(Character.XpNeededForLevel(10), c.XPToNextLevel);
    }
}
