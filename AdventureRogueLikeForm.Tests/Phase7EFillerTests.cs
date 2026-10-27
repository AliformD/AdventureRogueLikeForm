using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;
using AdventureRogueLikeForm.Logic.Listeners;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 7E-2: every class starts with a cheap, no-cooldown "filler" attack
/// (like Classic's Frostbolt, Shadow Bolt, Sinister Strike), so no fight leaves you with nothing to cast.
/// </summary>
public class Phase7EFillerTests
{
    public static IEnumerable<object[]> AllClasses()
        => new[] { "Warrior", "Mage", "Rogue", "Monk", "Priest", "Shaman", "Hunter", "Warlock", "Paladin" }
            .Select(c => new object[] { c });

    // Energy fillers cost 20 since Work Notes 12 (energy comes back 10 per turn, so they drain it).
    private static bool IsFiller(Spell s)
        => s.Cooldown == 0 && (s.Damage ?? 0) > 0 && s.ResourceCost <= 20;

    [Theory]
    [MemberData(nameof(AllClasses))]
    public void EveryClass_StartsWithAFillerEquipped(string className)
    {
        var spells = FightSimulator.LoadGameData();
        var starters = RunFlowController.StarterSpells(className, spells);

        var filler = starters.FirstOrDefault(IsFiller);
        Assert.True(filler != null, $"{className} has no cheap no-cooldown attack at level 1");
        Assert.Same(filler, starters[0]); // fillers are put in slot 1
    }

    [Theory]
    [MemberData(nameof(AllClasses))]
    public void EveryClass_CanAffordItsFillerOnTurnOne(string className)
    {
        var spells = FightSimulator.LoadGameData();
        var player = GameRun.CreatePlayerForClass(className);
        var filler = RunFlowController.StarterSpells(className, spells).First(IsFiller);

        Assert.True(player.Mana >= filler.ResourceCost,
            $"{className} starts with {player.Mana} {player.ResourceName} but {filler.SpellName} costs {filler.ResourceCost}");
    }

    [Fact]
    public void Warrior_StrikeIsFree_AndBuildsAnger()
    {
        var spells = FightSimulator.LoadGameData();
        var strike = spells.First(s => s.SpellName == "Strike" && s.SpellClass == "Warrior");
        Assert.Equal(0, strike.ResourceCost);

        var player = GameRun.CreatePlayerForClass("Warrior");
        player.HitRating = 10_000;  // never miss
        Assert.Equal(0, player.Mana);
        var enemy = new Enemy("Dummy", "Warrior", "Beast", 100_000, 0, 0, 1, false) { Level = 1, DodgeChance = 0 };
        var engine = new CombatEngine(new Random(3));
        engine.StartCombat(player, enemy, new List<Spell> { strike });

        var round = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.Contains(round.Log, e => e.Text.Contains("from your hit"));
        Assert.True(player.Mana >= WarriorAngerListener.AngerPerAttackHit);
    }
}
