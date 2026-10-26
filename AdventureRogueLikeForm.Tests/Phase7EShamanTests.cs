using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Tests for Phase 7E-1: the Shaman pass (Lightning Bolt filler and Lightning Overload).</summary>
public class Phase7EShamanTests
{
    private static Spell Bolt(List<Spell> spells) => spells.First(s => s.SpellName == "Lightning Bolt");

    [Fact]
    public void LightningBolt_HasNoCooldown_AndIsCheap()
    {
        var bolt = Bolt(FightSimulator.LoadGameData());
        Assert.Equal(0, bolt.Cooldown);
        Assert.Equal(1, bolt.UnlockLevel);
        Assert.True(bolt.ResourceCost <= 15);
    }

    [Fact]
    public void LightningBolt_CanBeCastEveryRound()
    {
        var spells = FightSimulator.LoadGameData();
        var player = GameRun.CreatePlayerForClass("Shaman");
        var enemy = new Enemy("Dummy", "Warrior", "Beast", 100_000, 0, 0, 1, false) { Level = 1 };
        var engine = new CombatEngine(new Random(1));
        engine.StartCombat(player, enemy, new List<Spell> { Bolt(spells) });

        for (int i = 0; i < 5; i++)
        {
            player.Mana = player.MaxMana;
            var round = engine.ExecuteRound(PlayerAction.Cast(0));
            Assert.False(round.NotEnoughResource, $"round {i + 1}: bolt was not castable");
        }
    }

    [Fact]
    public void LightningOverload_FiresOnAboutOneBoltInFive()
    {
        var spells = FightSimulator.LoadGameData();
        int casts = 0, overloads = 0;
        var seeds = new Random(5);
        for (int fight = 0; fight < 40; fight++)
        {
            var player = GameRun.CreatePlayerForClass("Shaman");
            player.HitRating = 10_000;   // never miss, so every cast can overload
            var enemy = new Enemy("Dummy", "Warrior", "Beast", 100_000, 0, 0, 1, false) { Level = 1 };
            var engine = new CombatEngine(new Random(seeds.Next()));
            engine.StartCombat(player, enemy, new List<Spell> { Bolt(spells) });

            for (int i = 0; i < 25; i++)
            {
                player.Mana = player.MaxMana;
                var round = engine.ExecuteRound(PlayerAction.Cast(0));
                casts++;
                if (round.Log.Any(e => e.Text.Contains("Lightning Overload"))) overloads++;
            }
        }
        Assert.InRange(overloads * 100.0 / casts, 14.0, 32.0);
    }

    [Fact]
    public void ShamanSpells_UnlockAsYouLevel_LikeClassic()
    {
        var shaman = FightSimulator.LoadGameData().Where(s => s.SpellClass == "Shaman").ToList();
        Assert.True(shaman.Count(s => s.UnlockLevel <= 1) <= 3, "most Shaman spells should be learned later");
        Assert.True(shaman.First(s => s.SpellName == "Flameshock").UnlockLevel
                  < shaman.First(s => s.SpellName == "Lava Burst").UnlockLevel, "Lava Burst needs Flame Shock first");
        Assert.True(shaman.First(s => s.SpellName == "Frost Shock").UnlockLevel
                  < shaman.First(s => s.SpellName == "Icefury").UnlockLevel, "Icefury needs Frosted from Frost Shock");
    }
}
