using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Godot plan D3.1: rounds play back quickly (average under ~2.5 s on Normal), slower or faster by setting.</summary>
[Collection("Enemy spell library")]
public class BeatTimingTests
{
    [Fact]
    public void AverageRound_OnNormal_IsUnderTwoAndAHalfSeconds()
    {
        var spells = FightSimulator.LoadGameData();
        double total = 0;
        int rounds = 0;
        foreach (var cls in FightSimulator.Classes)
        {
            var player = GameRun.CreatePlayerForClass(cls);
            var loadout = AdventureRogueLikeForm.Logic.Controllers.RunFlowController.StarterSpells(cls, spells);
            var enemy = EnemyGenerator.GenerateEnemy(player.Level, player, rng: new Random(cls.Length));
            var engine = new CombatEngine(new Random(7));
            engine.StartCombat(player, enemy, loadout);
            for (int i = 0; i < 12 && engine.CombatActive; i++)
            {
                var round = engine.ExecuteRound(FightSimulator.ChooseAction(engine, player, loadout));
                if (round.NotEnoughResource) round = engine.ExecuteRound(PlayerAction.Wait());
                total += BeatTiming.RoundSeconds(round.Beats.Select(b =>
                    (b.Kind, BeatTiming.LinesToShow(round.Log.GetRange(b.LogStart, b.LogCount)).Count)), TextSpeed.Normal);
                rounds++;
            }
        }
        double average = total / rounds;
        Assert.InRange(average, 1.0, 2.5);
    }

    [Fact]
    public void Speeds_AreOrdered()
    {
        double Of(TextSpeed s) => BeatTiming.Seconds(BeatKind.PlayerAction, 2, s);
        Assert.True(Of(TextSpeed.Slow) > Of(TextSpeed.Normal));
        Assert.True(Of(TextSpeed.Normal) > Of(TextSpeed.Fast));
        Assert.True(Of(TextSpeed.Fast) > Of(TextSpeed.Instant));
        Assert.True(Of(TextSpeed.Instant) > 0);
    }

    [Fact]
    public void EmptyRoundMarkers_TakeNoTime()
    {
        Assert.Equal(0, BeatTiming.Seconds(BeatKind.RoundStart, 0, TextSpeed.Normal));
        Assert.Equal(0, BeatTiming.Seconds(BeatKind.RoundEnd, 0, TextSpeed.Normal));
    }

    [Fact]
    public void SpeedButton_CyclesThroughAllSpeeds()
    {
        var seen = new HashSet<TextSpeed>();
        var s = TextSpeed.Normal;
        for (int i = 0; i < 4; i++) { seen.Add(s); s = BeatTiming.Next(s); }
        Assert.Equal(4, seen.Count);
        Assert.Equal(TextSpeed.Normal, s);
    }

    [Fact]
    public void TooManyLines_KeepsTheDamageLine()
    {
        var log = new List<LogEntry>
        {
            new("You cast Rend!", LogLevel.Damage),
            new("You are disarmed, half damage.", LogLevel.CC),
            new("Enemy debuffed! Damage amplified by 35%!", LogLevel.CC),
            new("9 damage dealt to the wolf.", LogLevel.Damage),
        };
        var lines = BeatTiming.LinesToShow(log);
        Assert.Equal(BeatTiming.MaxLinesPerBeat, lines.Count);
        Assert.Equal("You cast Rend!", lines[0]);
        Assert.Contains(lines, l => l.StartsWith("9 damage"));
    }
}
