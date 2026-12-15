using System.Text;
using AdventureRogueLikeForm.Logic;
using Xunit;
using Xunit.Abstractions;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Godot plan Phase 4: QTE timing rules and how much stronger good timing makes you.</summary>
[Collection("Enemy spell library")]
public class QteTests
{
    private readonly ITestOutputHelper _out;
    public QteTests(ITestOutputHelper output) => _out = output;

    /// <summary>A simulated player who hits Perfect a set share of the time and Misses the rest.</summary>
    private sealed class SkilledPlayer : ICombatReactions
    {
        private readonly double _perfectShare;
        private readonly Random _rng;
        public SkilledPlayer(double perfectShare, int seed) { _perfectShare = perfectShare; _rng = new Random(seed); }
        public ReactionResult React(ReactionRequest request)
            => _rng.NextDouble() < _perfectShare ? ReactionResult.Perfect : ReactionResult.Miss;
    }

    [Theory]
    [InlineData(QteMode.Normal, 0.0, ReactionResult.Perfect)]
    [InlineData(QteMode.Normal, 0.06, ReactionResult.Perfect)]
    [InlineData(QteMode.Normal, -0.12, ReactionResult.Good)]
    [InlineData(QteMode.Normal, 0.3, ReactionResult.Miss)]
    [InlineData(QteMode.Hard, 0.06, ReactionResult.Good)]
    [InlineData(QteMode.Assist, 0.1, ReactionResult.Perfect)]
    [InlineData(QteMode.Off, 0.0, ReactionResult.None)]
    public void Judge_UsesTheWindowsOfEachMode(QteMode mode, double offset, ReactionResult expected)
        => Assert.Equal(expected, QteTiming.Judge(offset, mode, bigHit: false));

    [Fact]
    public void NoPress_IsAMiss_AndMissNeverHurts()
    {
        Assert.Equal(ReactionResult.Miss, QteTiming.Judge(null, QteMode.Normal, false));
        Assert.Equal(100, ReactionRules.Apply(ReactionKind.Attack, ReactionResult.Miss, 100));
        Assert.Equal(100, ReactionRules.Apply(ReactionKind.Defense, ReactionResult.Miss, 100));
    }

    [Fact]
    public void GoodPress_AlwaysChangesASmallHit()
    {
        Assert.Equal(2, ReactionRules.Apply(ReactionKind.Defense, ReactionResult.Good, 3));
        Assert.Equal(4, ReactionRules.Apply(ReactionKind.Attack, ReactionResult.Good, 3));
    }

    [Fact]
    public void BigHits_GiveMoreTime()
    {
        Assert.True(QteTiming.RingSeconds(ReactionKind.Defense, true) > QteTiming.RingSeconds(ReactionKind.Defense, false));
        Assert.True(QteTiming.Windows(QteMode.Normal, true).perfect > QteTiming.Windows(QteMode.Normal, false).perfect);
    }

    [Theory]
    [InlineData("Warrior", "Parry")]
    [InlineData("Rogue", "Dodge")]
    [InlineData("Mage", "Ward")]
    public void DefenseName_DependsOnClass(string cls, string name) => Assert.Equal(name, ReactionRules.DefenseName(cls));

    [Fact]
    public void QteButton_CyclesThroughAllModes()
    {
        var seen = new HashSet<QteMode>();
        var m = QteMode.Normal;
        for (int i = 0; i < 4; i++) { seen.Add(m); m = QteTiming.Next(m); }
        Assert.Equal(4, seen.Count);
        Assert.Equal(QteMode.Normal, m);
    }

    /// <summary>
    /// Plan target: perfect play is about 10-15% stronger and never required.
    /// "Strength" = how much faster you kill times how much slower you die (geometric mean of the two),
    /// over all classes at levels 1, 5 and 10, same enemies and rolls with and without QTEs.
    /// </summary>
    [Fact]
    public void PerfectPlay_IsAboutTenToFifteenPercentStronger()
    {
        var spells = FightSimulator.LoadGameData();
        var sb = new StringBuilder("| Skill | Win % | Avg rounds | Dmg dealt/round | Dmg taken/round | Strength |\n|---|---|---|---|---|---|\n");
        double baseDealt = 0, baseTaken = 0, perfectStrength = 0;
        foreach (double skill in new[] { 0.0, 0.5, 1.0 })
        {
            long wins = 0, fights = 0, rounds = 0, dealt = 0, taken = 0;
            foreach (var cls in FightSimulator.Classes)
                foreach (int level in new[] { 1, 5, 10 })
                {
                    var r = FightSimulator.Simulate(cls, level, 40, spells, seed: cls.Length * 100 + level,
                        reactions: skill == 0 ? null : i => new SkilledPlayer(skill, i));
                    wins += r.Wins; fights += r.Fights; rounds += r.RoundsTotal; dealt += r.DamageDealt; taken += r.DamageTaken;
                }
            double dpr = (double)dealt / rounds, tpr = (double)taken / rounds;
            if (skill == 0) { baseDealt = dpr; baseTaken = tpr; }
            double strength = Math.Sqrt(dpr / baseDealt * (baseTaken / Math.Max(0.01, tpr)));
            if (skill == 1.0) perfectStrength = strength;
            sb.AppendLine($"| {skill:P0} perfect | {100.0 * wins / fights:F1} | {(double)rounds / fights:F1} | {dpr:F1} | {tpr:F1} | {strength:F3} |");
        }
        _out.WriteLine(sb.ToString());
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "qte-balance.md"), sb.ToString());
        Assert.InRange(perfectStrength, 1.08, 1.20);
    }
}
