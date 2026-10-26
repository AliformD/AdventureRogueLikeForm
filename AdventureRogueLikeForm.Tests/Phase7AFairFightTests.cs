using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 7A: fair early fights (Classic hit chance, enemy misses,
/// a starting loadout you can always cast, no elites for new characters).
/// </summary>
public class Phase7AFairFightTests
{
    private sealed class FixedIntRandom : Random
    {
        private readonly int _value;
        public FixedIntRandom(int value) { _value = value; }
        public override int Next(int maxValue) => Math.Min(_value, maxValue - 1);
        public override int Next(int minValue, int maxValue) => minValue;
        public override double NextDouble() => 0.5;
        protected override double Sample() => 0.5;
    }

    // ── Hit chance ──────────────────────────────────────────────────

    [Fact]
    public void SameLevel_NoHitRating_Is95Percent()
    {
        Assert.Equal(0.95, CombatStatScaler.Default.GetHitChance(5, 0, 5), 3);
    }

    [Fact]
    public void HitRating_CanReach100Percent()
    {
        Assert.Equal(1.0, CombatStatScaler.Default.GetHitChance(5, 10_000, 5), 3);
    }

    [Theory]
    [InlineData(-3, 0.00)]
    [InlineData(0, 0.00)]
    [InlineData(1, 0.01)]
    [InlineData(2, 0.02)]
    [InlineData(3, 0.07)]
    [InlineData(4, 0.12)]
    public void HigherLevelTargets_AreHarderToHit(int levelsAbove, double penalty)
    {
        Assert.Equal(penalty, CombatStatScaler.LevelGapMissPenalty(levelsAbove), 3);
    }

    // ── Starting spells ─────────────────────────────────────────────

    [Theory]
    [InlineData("Shaman")]
    [InlineData("Mage")]
    [InlineData("Warrior")]
    [InlineData("Priest")]
    [InlineData("Hunter")]
    [InlineData("Rogue")]
    [InlineData("Warlock")]
    [InlineData("Paladin")]
    [InlineData("Monk")]
    public void NewCharacter_StartsWithAllItsLevelOneSpells(string className)
    {
        var spells = FightSimulator.LoadGameData();
        var starters = RunFlowController.StarterSpells(className, spells);
        int levelOne = spells.Count(s => s.SpellClass == className && s.UnlockLevel <= 1);

        Assert.Equal(Math.Min(6, levelOne), starters.Count);
        Assert.All(starters, s => Assert.True(s.UnlockLevel <= 1));
    }

    [Fact]
    public void Shaman_StartsWithLightningBolt_AsANoCooldownFiller()
    {
        var spells = FightSimulator.LoadGameData();
        var starters = RunFlowController.StarterSpells("Shaman", spells);

        Assert.Equal("Lightning Bolt", starters[0].SpellName);
        Assert.Equal(0, starters[0].Cooldown);
    }

    // ── Elites ──────────────────────────────────────────────────────

    private static Biome TestBiome() => new(BiomeType.Forest, "Forest", "", new Dictionary<string, int>(), new List<string>());

    [Fact]
    public void NewCharacters_NeverMeetElitesOrLegendaries()
    {
        FightSimulator.LoadGameData();
        var player = GameRun.CreatePlayerForClass("Shaman");

        // Rolls 75-77 are the elite and legendary slots.
        foreach (int roll in new[] { 75, 76, 77 })
        {
            var result = AdventureResolver.Resolve(1, TestBiome(), player, new FixedIntRandom(roll));
            Assert.Equal(AdventureOutcomeType.StandardCombat, result.OutcomeType);
        }
    }

    [Fact]
    public void FromLevelThree_ElitesCanShowUp()
    {
        FightSimulator.LoadGameData();
        var player = GameRun.CreatePlayerForClass("Shaman");

        var result = AdventureResolver.Resolve(AdventureResolver.MinEliteLevel, TestBiome(), player, new FixedIntRandom(75));
        Assert.Equal(AdventureOutcomeType.EliteCombat, result.OutcomeType);
    }

    // ── Enemies miss sometimes ──────────────────────────────────────

    [Fact]
    public void Enemies_MissAboutFivePercentOfAttacks_AtTheSameLevel()
    {
        int misses = 0, swings = 2000;
        var rng = new Random(3);
        for (int i = 0; i < swings; i++)
        {
            var player = new Character { Name = "Hero", ClassType = "Warrior", Level = 5, Hp = 10_000, MaxHp = 10_000, Speed = 1 };
            var enemy = new Enemy("Wolf", "Warrior", "Beast", 10_000, 10, 0, 50, false) { Level = 5, DodgeChance = 0 };
            var engine = new CombatEngine(new Random(rng.Next()));
            engine.StartCombat(player, enemy, new List<Spell>());
            var round = engine.ExecuteRound(PlayerAction.Wait());
            if (round.Log.Any(e => e.Text.Contains("misses you"))) misses++;
        }
        Assert.InRange(misses * 100.0 / swings, 3.0, 7.5);
    }
}
