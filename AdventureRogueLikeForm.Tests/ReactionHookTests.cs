using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Godot plan E1.3: every round is split into labelled beats, and a "reaction hook" lets a
/// quick-time event change a hit or a heal. With no hook (the default) nothing changes.
/// </summary>
public class ReactionHookTests
{
    private sealed class FixedRandom : Random
    {
        protected override double Sample() => 0.5;
        public override double NextDouble() => 0.5;
        public override int Next() => 0;
        public override int Next(int maxValue) => maxValue / 2;
        public override int Next(int minValue, int maxValue) => (minValue + maxValue) / 2;
    }

    private sealed class Always : ICombatReactions
    {
        private readonly ReactionResult _result;
        public readonly List<ReactionRequest> Asked = new();
        public Always(ReactionResult result) => _result = result;
        public ReactionResult React(ReactionRequest request) { Asked.Add(request); return _result; }
    }

    private static Character MakePlayer() => new Character
    {
        Name = "Hero", ClassType = "Warrior", Level = 10,
        Hp = 1000, MaxHp = 1000, Mana = 50, MaxMana = 100, Speed = 20,
    };

    private static Enemy MakeEnemy() => new Enemy("Test Wolf", "Warrior", "Beast", 5000, 40, 0, 10, false);

    private static Spell Strike() => new Spell { SpellName = "Strike", Damage = 100, CanSpellMiss = false };

    private static (CombatEngine engine, Character player) Start(ICombatReactions? reactions)
    {
        var player = MakePlayer();
        var engine = new CombatEngine(new FixedRandom());
        engine.StartCombat(player, MakeEnemy(), new List<Spell> { Strike() });
        engine.Reactions = reactions;
        return (engine, player);
    }

    private static (int enemyLost, int playerLost) PlayRound(ICombatReactions? reactions)
    {
        var (engine, player) = Start(reactions);
        int enemyBefore = engine.EnemyCurrentHP, playerBefore = player.Hp;
        engine.ExecuteRound(PlayerAction.Cast(0));
        return (enemyBefore - engine.EnemyCurrentHP, playerBefore - player.Hp);
    }

    [Fact]
    public void NoHook_And_MissedPresses_ChangeNothing()
    {
        var none = PlayRound(null);
        var missed = PlayRound(new Always(ReactionResult.Miss));
        var off = PlayRound(new Always(ReactionResult.None));

        Assert.True(none.enemyLost > 0 && none.playerLost > 0);
        Assert.Equal(none, missed);   // missing a QTE never hurts
        Assert.Equal(none, off);
    }

    [Fact]
    public void PerfectPresses_HitHarder_AndTakeLess()
    {
        var none = PlayRound(null);
        var perfect = PlayRound(new Always(ReactionResult.Perfect));

        Assert.True(perfect.enemyLost > none.enemyLost, $"{perfect.enemyLost} vs {none.enemyLost}");
        Assert.True(perfect.playerLost < none.playerLost, $"{perfect.playerLost} vs {none.playerLost}");
    }

    [Fact]
    public void Hook_IsAskedOncePerHit_WithTheRightKind()
    {
        var hook = new Always(ReactionResult.Good);
        var (engine, _) = Start(hook);

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.Contains(hook.Asked, r => r.Kind == ReactionKind.Attack && r.Spell?.SpellName == "Strike" && r.SourceName == "Hero");
        Assert.Contains(hook.Asked, r => r.Kind == ReactionKind.Defense && r.SourceName == "Test Wolf");
        Assert.Equal(hook.Asked.Count, result.Beats.Sum(b => b.Reactions.Count));
    }

    [Fact]
    public void Beats_AreLabelled()
    {
        var (engine, _) = Start(null);

        var result = engine.ExecuteRound(PlayerAction.Cast(0));
        var kinds = result.Beats.Select(b => b.Kind).ToList();

        Assert.Equal(BeatKind.RoundStart, kinds.First());
        Assert.Equal(BeatKind.RoundEnd, kinds.Last());
        Assert.True(kinds.IndexOf(BeatKind.PlayerAction) < kinds.IndexOf(BeatKind.EnemyAction), "player is faster, so acts first");
        Assert.All(result.Beats, b => Assert.Empty(b.Reactions));
    }

    [Theory]
    [InlineData(ReactionKind.Attack, ReactionResult.Perfect, QteSize.Quick, 100, 120)]
    [InlineData(ReactionKind.Attack, ReactionResult.Good, QteSize.Quick, 100, 108)]
    [InlineData(ReactionKind.Heal, ReactionResult.Perfect, QteSize.Quick, 100, 120)]
    [InlineData(ReactionKind.Defense, ReactionResult.Perfect, QteSize.Quick, 100, 70)]
    [InlineData(ReactionKind.Defense, ReactionResult.Good, QteSize.Quick, 100, 88)]
    [InlineData(ReactionKind.Attack, ReactionResult.Perfect, QteSize.Big, 100, 135)]
    [InlineData(ReactionKind.Attack, ReactionResult.Good, QteSize.Big, 100, 114)]
    [InlineData(ReactionKind.Defense, ReactionResult.Perfect, QteSize.Big, 100, 50)]
    [InlineData(ReactionKind.Defense, ReactionResult.Good, QteSize.Big, 100, 80)]
    [InlineData(ReactionKind.Defense, ReactionResult.Miss, QteSize.Big, 100, 100)]
    [InlineData(ReactionKind.Attack, ReactionResult.Miss, QteSize.Quick, 100, 100)]
    public void Rules_MatchThePlan(ReactionKind kind, ReactionResult result, QteSize size, int before, int after)
        => Assert.Equal(after, ReactionRules.Apply(kind, result, before, size));
}
