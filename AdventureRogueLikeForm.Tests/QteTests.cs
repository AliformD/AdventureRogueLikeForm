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
        private readonly QteDeck _deck;
        public SkilledPlayer(double perfectShare, int seed) { _perfectShare = perfectShare; _rng = new Random(seed); _deck = new QteDeck(new Random(seed + 7)); }
        public ReactionResult React(ReactionRequest request)
        {
            // Sees the same mix of quick and big prompts as the game shows.
            request.Size = QteCatalog.Info(_deck.Next(request.Kind, QteMode.Normal)).Size;
            return _rng.NextDouble() < _perfectShare ? ReactionResult.Perfect : ReactionResult.Miss;
        }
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
    public void Hold_UsesTheSameWindowsAsTheRing()
    {
        double perfectFill = QteTiming.Windows(QteMode.Normal, false).perfect / QteTiming.HoldFillSeconds;
        Assert.Equal(ReactionResult.Perfect, QteTiming.JudgeHold(0.70 + perfectFill * 0.9, 0.70, QteMode.Normal, false));
        Assert.Equal(ReactionResult.Good, QteTiming.JudgeHold(0.70 - perfectFill * 1.5, 0.70, QteMode.Normal, false));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeHold(1.0, 0.70, QteMode.Normal, false));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeHold(null, 0.70, QteMode.Normal, false));
        Assert.Equal(ReactionResult.None, QteTiming.JudgeHold(0.70, 0.70, QteMode.Off, false));
    }

    [Fact]
    public void Combo_FastIsPerfect_SlowIsGood_WrongKeyIsMiss()
    {
        double limit = QteTiming.ComboSeconds(QteMode.Normal);
        Assert.Equal(ReactionResult.Perfect, QteTiming.JudgeCombo(true, limit * 0.5, QteMode.Normal));
        Assert.Equal(ReactionResult.Good, QteTiming.JudgeCombo(true, limit * 0.9, QteMode.Normal));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeCombo(true, limit * 1.1, QteMode.Normal));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeCombo(false, 0.2, QteMode.Normal));
        Assert.True(QteTiming.ComboLength(QteMode.Hard) > QteTiming.ComboLength(QteMode.Normal));
    }

    [Fact]
    public void Dodge_NeedsTheRightArrowFast()
    {
        Assert.Equal(ReactionResult.Perfect, QteTiming.JudgeDodge(0.3, true, QteMode.Normal, false));
        Assert.Equal(ReactionResult.Good, QteTiming.JudgeDodge(0.6, true, QteMode.Normal, false));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeDodge(0.3, false, QteMode.Normal, false));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeDodge(-0.1, true, QteMode.Normal, false));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeDodge(null, true, QteMode.Normal, false));
    }

    [Fact]
    public void PickPrompt_UsesEveryFittingType_AndAssistStaysOneButton()
    {
        var rng = new Random(1);
        foreach (var kind in new[] { ReactionKind.Attack, ReactionKind.Heal, ReactionKind.Defense })
        {
            var seen = Enumerable.Range(0, 2000).Select(_ => QteTiming.PickPrompt(kind, QteMode.Normal, rng)).ToHashSet();
            Assert.Equal(QteCatalog.All.Where(i => i.Fits(kind)).Select(i => i.Prompt).ToHashSet(), seen);
            var assist = Enumerable.Range(0, 2000).Select(_ => QteTiming.PickPrompt(kind, QteMode.Assist, rng)).ToHashSet();
            Assert.All(assist, p => Assert.True(QteCatalog.Info(p).OneButton, $"{p} is not one-button but showed in Assist"));
            Assert.True(assist.Count >= 3, "Assist still mixes a few kinds");
        }
    }

    [Fact]
    public void Catalog_HasEveryPromptOnce_AndEachReactionHasPlenty()
    {
        Assert.Equal(Enum.GetValues<QtePrompt>().Length, QteCatalog.All.Select(i => i.Prompt).Distinct().Count());
        Assert.Equal(QteCatalog.All.Count, QteCatalog.All.Select(i => i.Prompt).Distinct().Count());
        foreach (var kind in new[] { ReactionKind.Attack, ReactionKind.Heal, ReactionKind.Defense })
            Assert.True(QteCatalog.Choices(kind, QteMode.Normal).Count() >= 8, $"{kind} needs lots of variety");
        Assert.Contains(QteCatalog.All, i => i.Size == QteSize.Big);
    }

    [Fact]
    public void Deck_NeverRepeatsARecentPrompt()
    {
        var deck = new QteDeck(new Random(3), memory: 5);
        var shown = Enumerable.Range(0, 400).Select(_ => deck.Next(ReactionKind.Attack, QteMode.Normal)).ToList();
        for (int i = 1; i < shown.Count; i++)
            for (int back = 1; back <= 5 && i - back >= 0; back++)
                Assert.NotEqual(shown[i - back], shown[i]);
        // Assist has fewer choices than the memory: it still never shows the same one twice in a row.
        var assist = new QteDeck(new Random(4), memory: 5);
        var a = Enumerable.Range(0, 200).Select(_ => assist.Next(ReactionKind.Defense, QteMode.Assist)).ToList();
        for (int i = 1; i < a.Count; i++) Assert.NotEqual(a[i - 1], a[i]);
    }

    [Fact]
    public void Race_FastIsPerfect_SlowIsGood_UnfinishedIsMiss()
    {
        Assert.Equal(ReactionResult.Perfect, QteTiming.JudgeRace(true, 1.0, 2.0, QteMode.Normal));
        Assert.Equal(ReactionResult.Good, QteTiming.JudgeRace(true, 1.8, 2.0, QteMode.Normal));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeRace(false, 0.5, 2.0, QteMode.Normal));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeRace(true, 2.1, 2.0, QteMode.Normal));
        Assert.Equal(ReactionResult.None, QteTiming.JudgeRace(true, 1.0, 2.0, QteMode.Off));
    }

    [Theory]
    [InlineData(1.0, ReactionResult.Perfect)]
    [InlineData(0.85, ReactionResult.Perfect)]
    [InlineData(0.6, ReactionResult.Good)]
    [InlineData(0.5, ReactionResult.Miss)]
    public void Score_Thresholds(double score, ReactionResult expected) => Assert.Equal(expected, QteTiming.JudgeScore(score, QteMode.Normal));

    [Fact]
    public void Sweep_BouncesAndUsesRingWindows()
    {
        Assert.Equal(0.0, QteTiming.SweepPosition(0), 6);
        Assert.Equal(1.0, QteTiming.SweepPosition(QteTiming.SweepCrossSeconds), 6);
        Assert.Equal(0.5, QteTiming.SweepPosition(QteTiming.SweepCrossSeconds * 1.5), 6);
        Assert.Equal(ReactionResult.Perfect, QteTiming.JudgeSweep(0.52, 0.5, QteMode.Normal, false));
        Assert.Equal(ReactionResult.Good, QteTiming.JudgeSweep(0.65, 0.5, QteMode.Normal, false));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeSweep(0.9, 0.5, QteMode.Normal, false));
    }

    [Fact]
    public void Dial_MeasuresTheShortWayRound()
    {
        Assert.Equal(ReactionResult.Perfect, QteTiming.JudgeDial(0.98, 0.02, QteMode.Normal, false));
        Assert.Equal(ReactionResult.Good, QteTiming.JudgeDial(0.12, 0.0, QteMode.Normal, false));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeDial(0.5, 0.0, QteMode.Normal, false));
    }

    [Fact]
    public void Drop_Click_Slash_Rules()
    {
        Assert.Equal(ReactionResult.Perfect, QteTiming.JudgeDrop(10, 30, 60, 0.5, QteMode.Normal));
        Assert.Equal(ReactionResult.Good, QteTiming.JudgeDrop(45, 30, 60, 0.5, QteMode.Normal));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeDrop(80, 30, 60, 0.5, QteMode.Normal));
        Assert.Equal(ReactionResult.Perfect, QteTiming.JudgeClick(0.3, true, QteMode.Normal));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeClick(0.3, false, QteMode.Normal));
        Assert.Equal(ReactionResult.Perfect, QteTiming.JudgeSlash(10, 1.0, 0.2, QteMode.Normal));
        Assert.Equal(ReactionResult.Good, QteTiming.JudgeSlash(25, 0.8, 0.2, QteMode.Normal));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeSlash(60, 1.0, 0.2, QteMode.Normal));
        Assert.Equal(ReactionResult.Miss, QteTiming.JudgeSlash(10, 0.3, 0.2, QteMode.Normal));
    }

    [Fact]
    public void Words_FitTheModeAndTheReaction()
    {
        var rng = new Random(2);
        for (int i = 0; i < 50; i++)
        {
            Assert.Contains(QteTiming.PickWord(ReactionKind.Defense, QteMode.Normal, rng), QteTiming.DefenseWords);
            Assert.True(QteTiming.PickWord(ReactionKind.Attack, QteMode.Hard, rng).Length >= 5);
        }
        Assert.True(QteTiming.TypeSeconds("SLASH", QteMode.Assist) > QteTiming.TypeSeconds("SLASH", QteMode.Hard));
    }

    [Fact]
    public void BigPrompts_PayMoreThanQuickOnes()
    {
        foreach (var kind in new[] { ReactionKind.Attack, ReactionKind.Defense })
            foreach (var r in new[] { ReactionResult.Good, ReactionResult.Perfect })
                Assert.True(ReactionRules.Bonus(kind, r, QteSize.Big) > ReactionRules.Bonus(kind, r, QteSize.Quick));
    }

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
    /// Target (Angel, 2026-12-16: "heavily rewarded"): always-Perfect play is about 30-55% stronger,
    /// and missing every prompt is exactly as strong as playing with QTEs off (never required).
    /// "Strength" = how much faster you kill times how much slower you die (geometric mean of the two),
    /// over all classes at levels 1, 5 and 10, same enemies and rolls with and without QTEs.
    /// </summary>
    [Fact]
    public void PerfectPlay_IsHeavilyRewarded()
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
        Assert.InRange(perfectStrength, 1.30, 1.55);
    }

    // ── Pacing (Angel, 2026-12-17): prompts show 72% of the time, each one announced first ──

    [Fact]
    public void Pacing_Defaults_MatchAngelsAsk()
    {
        Assert.Equal(0.72, QtePacing.Chance);
        Assert.InRange(QtePacing.AnnounceSeconds, 0.4, 0.8);
    }

    [Fact]
    public void Pacing_Roll_ShowsAPromptAbout72PercentOfTheTime()
    {
        var rng = new Random(42);
        int shown = Enumerable.Range(0, 20000).Count(_ => QtePacing.Roll(rng));
        Assert.InRange(shown / 20000.0, 0.70, 0.74);
        Assert.True(QtePacing.Roll(rng, 1.0));    // --test-qte: always
        Assert.False(QtePacing.Roll(rng, 0.0));
    }

    [Fact]
    public void EveryPrompt_HasAShortAnnouncement()
    {
        foreach (var info in QteCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(info.Announce), $"{info.Prompt} has no announcement");
            // Readable at a glance: a few words, in capitals, with a verb first.
            Assert.True(info.Announce.Length <= 20, $"{info.Prompt}: \"{info.Announce}\" is too long to read in 0.8 s");
            Assert.True(info.Announce.Split(' ').Count(w => w.Any(char.IsLetter)) <= 4, $"{info.Prompt}: too many words");
            Assert.Equal(info.Announce.ToUpperInvariant(), info.Announce);
        }
    }
}
