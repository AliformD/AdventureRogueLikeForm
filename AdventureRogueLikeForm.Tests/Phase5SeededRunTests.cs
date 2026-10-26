using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 5: the same run seed gives the same random numbers.
/// These use their own RunRng / RunRandomSource objects, not the shared GameRandom,
/// so other tests running at the same time cannot disturb them.
/// </summary>
public class Phase5SeededRunTests
{
    [Fact]
    public void SameSeedAndKey_GiveTheSameRoll()
    {
        var a = new RunRng("run-one");
        var b = new RunRng("run-one");

        Assert.Equal(a.Roll01("Combat:T1:HitRoll"), b.Roll01("Combat:T1:HitRoll"));
    }

    [Fact]
    public void DifferentKeysOrSeeds_GiveDifferentRolls()
    {
        var run = new RunRng("run-one");

        Assert.NotEqual(run.Roll01("Combat:T1:HitRoll"), run.Roll01("Combat:T2:HitRoll"));
        Assert.NotEqual(run.Roll01("Combat:T1:HitRoll"), new RunRng("run-two").Roll01("Combat:T1:HitRoll"));
    }

    [Fact]
    public void Seeds_AreTrimmedAndLowerCased()
    {
        Assert.Equal(new RunRng("  ABC ").Roll01("k"), new RunRng("abc").Roll01("k"));
        Assert.Equal("abc", new RunRng(" ABC").Seed);
    }

    [Fact]
    public void Roll01_StaysBelowOne()
    {
        var run = new RunRng("range");
        for (int i = 0; i < 2000; i++)
            Assert.InRange(run.Roll01($"k{i}"), 0.0, 0.9999999999);
    }

    [Fact]
    public void RollInt_CoversTheWholeRangeIncludingBothEnds()
    {
        var run = new RunRng("ints");
        var seen = new HashSet<int>();
        for (int i = 0; i < 500; i++)
            seen.Add(run.RollInt($"k{i}", 3, 6));

        Assert.Equal(new[] { 3, 4, 5, 6 }, seen.OrderBy(x => x));
    }

    [Fact]
    public void RollPick_WithWeights_FavoursTheHeavyItem()
    {
        var run = new RunRng("weights");
        int heavy = 0;
        for (int i = 0; i < 1000; i++)
            if (run.RollPick($"k{i}", new[] { "light", "heavy" }, new[] { 1, 9 }) == "heavy") heavy++;

        Assert.InRange(heavy, 850, 950);
    }

    [Fact]
    public void RollShuffle_IsRepeatable_AndKeepsEveryItem()
    {
        var run = new RunRng("shuffle");
        var items = new[] { 1, 2, 3, 4, 5, 6 };

        var first = run.RollShuffle("Deck", items);
        var second = run.RollShuffle("Deck", items);

        Assert.Equal(first, second);
        Assert.Equal(items, first.OrderBy(x => x));
    }

    [Fact]
    public void Fork_GivesAStableButDifferentSeed()
    {
        var run = new RunRng("fork-me");

        Assert.Equal(run.Fork("Turn12|ChoiceB"), run.Fork("Turn12|ChoiceB"));
        Assert.NotEqual(run.Fork("Turn12|ChoiceB"), run.Fork("Turn12|ChoiceA"));
        Assert.NotEqual(run.Seed, run.Fork("Turn12|ChoiceB"));
    }

    [Fact]
    public void KeyedRandom_RepeatsItsSequence()
    {
        var run = new RunRng("stream");
        var a = new KeyedRandom(run, "Scope");
        var b = new KeyedRandom(run, "Scope");

        for (int i = 0; i < 20; i++)
            Assert.Equal(a.Next(100), b.Next(100));
    }

    [Fact]
    public void KeyedRandom_HonoursItsRanges()
    {
        var random = new KeyedRandom(new RunRng("ranges"), "Scope");

        for (int i = 0; i < 500; i++)
        {
            Assert.InRange(random.Next(10), 0, 9);
            Assert.InRange(random.Next(-3, 4), -3, 3);
            Assert.InRange(random.NextDouble(), 0.0, 0.9999999999);
        }
    }

    [Fact]
    public void RunRandomSource_SameSeedGivesSameStreams_AndRepeatedAsksDiffer()
    {
        var one = new RunRandomSource("abc");
        var two = new RunRandomSource("abc");

        int a1 = one.Create("Enemy").Next(1_000_000);
        int a2 = one.Create("Enemy").Next(1_000_000);

        Assert.Equal(a1, two.Create("Enemy").Next(1_000_000));
        Assert.Equal(a2, two.Create("Enemy").Next(1_000_000));
        Assert.NotEqual(a1, a2);
    }

    [Fact]
    public void RunRandomSource_StepsChangeTheStreams_AndASavedStepResumesThem()
    {
        var original = new RunRandomSource("abc");
        original.AdvanceStep();
        original.AdvanceStep();
        int expected = original.Create("Loot").Next(1_000_000);

        var resumed = new RunRandomSource("abc", stepIndex: 2);

        Assert.Equal(2, resumed.StepIndex);
        Assert.Equal(expected, resumed.Create("Loot").Next(1_000_000));
        Assert.NotEqual(expected, new RunRandomSource("abc", stepIndex: 3).Create("Loot").Next(1_000_000));
    }

    [Fact]
    public void ACombatDrivenByKeyedRandoms_PlaysOutTheSameTwice()
    {
        (int playerHp, int enemyHp) PlayOneFight()
        {
            var source = new RunRandomSource("replay-me");
            var player = new Character
            {
                Name = "Hero", ClassType = "Warrior", Level = 10,
                Hp = 300, MaxHp = 300, Mana = 100, MaxMana = 100, Speed = 100,
            };
            var enemy = new Enemy("Dummy", "Warrior", "Beast", 400, 25, 5, 10, false);
            var spell = new Spell { SpellName = "Hit", SpellType = "Damage", SpellRange = "Melee", Damage = 30 };

            var engine = new CombatEngine(source.Create("Combat"));
            engine.StartCombat(player, enemy, new List<Spell> { spell });
            for (int i = 0; i < 4; i++) engine.ExecuteRound(PlayerAction.Cast(0));
            return (player.Hp, engine.EnemyCurrentHP);
        }

        Assert.Equal(PlayOneFight(), PlayOneFight());
    }
}
