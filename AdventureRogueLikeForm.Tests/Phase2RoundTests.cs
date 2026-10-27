using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 2A: Pokémon-style rounds. The player picks, priority and speed
/// decide who acts first, and effects tick at end of round in speed order.
/// </summary>
public class Phase2RoundTests
{
    /// <summary>A Random that always rolls the same value, so tests are predictable.</summary>
    private sealed class FixedRandom : Random
    {
        private readonly double _value;
        public FixedRandom(double value) { _value = value; }
        protected override double Sample() => _value;
        public override double NextDouble() => _value;
        public override int Next() => 0;
        public override int Next(int maxValue) => 0;
        public override int Next(int minValue, int maxValue) => minValue;
    }

    private const string EnemyName = "Test Wolf";

    private static Character MakePlayer(float speed, int hp = 100) => new Character
    {
        Name = "Hero",
        ClassType = "Warrior",
        Level = 10,
        Hp = hp,
        MaxHp = 100,
        Mana = 50,
        MaxMana = 100,
        Speed = speed,
    };

    private static Enemy MakeEnemy(int spd = 10, int hp = 200)
        => new Enemy(EnemyName, "Warrior", "Beast", hp, 20, 10, spd, false);

    private static Spell MakeSpell(string name = "Strike", int? damage = 50, bool strikesFirst = false,
        string? cc = null, int? ccDuration = null, int cost = 0) => new Spell
    {
        SpellName = name,
        Damage = damage,
        StrikesFirst = strikesFirst,
        CrowdControlEffect = cc!,
        CrowdControlDuration = ccDuration,
        ManaCost = cost,
        CanSpellMiss = false,
    };

    private static CombatEngine StartFight(Character player, Enemy enemy, List<Spell>? spells = null, Random? rng = null)
    {
        var engine = rng == null ? new CombatEngine() : new CombatEngine(rng);
        engine.StartCombat(player, enemy, spells ?? new List<Spell> { MakeSpell() });
        return engine;
    }

    private static int IndexOf(CombatActionResult result, string text)
        => result.Log.FindIndex(e => e.Text.Contains(text));

    private static void StunEnemy(CombatEngine engine, int turns = 5)
        => engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Stun", "cc", 0, turns, false), new List<LogEntry>());

    // ── Turn order ──────────────────────────────────────────────────

    [Fact]
    public void FasterEnemy_ActsBeforePlayer()
    {
        var engine = StartFight(MakePlayer(speed: 1), MakeEnemy(spd: 10));

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(IndexOf(result, $"{EnemyName}'s turn") < IndexOf(result, "Your turn"));
    }

    [Fact]
    public void FasterPlayer_ActsBeforeEnemy()
    {
        var engine = StartFight(MakePlayer(speed: 20), MakeEnemy(spd: 10));

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(IndexOf(result, "Your turn") < IndexOf(result, $"{EnemyName}'s turn"));
    }

    [Fact]
    public void PriorityMove_GoesFirst_EvenWhenSlower()
    {
        var spells = new List<Spell> { MakeSpell("Raging Blow", damage: 1, strikesFirst: true) };
        var engine = StartFight(MakePlayer(speed: 1), MakeEnemy(spd: 50), spells);

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(IndexOf(result, "Your turn") < IndexOf(result, $"{EnemyName}'s turn"));
        Assert.True(IndexOf(result, "priority move") >= 0);
    }

    [Fact]
    public void SlowedEnemy_ActsSecond()
    {
        // Player 8 vs enemy 10, but a slowed enemy counts as 5.
        var engine = StartFight(MakePlayer(speed: 8), MakeEnemy(spd: 10));
        engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Snare", "cc", 0, 3, false), new List<LogEntry>());

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(IndexOf(result, "Your turn") < IndexOf(result, $"{EnemyName}'s turn"));
    }

    [Fact]
    public void SlowedPlayer_ActsSecond()
    {
        // Player 15 vs enemy 10, but a slowed player counts as 7.5.
        var engine = StartFight(MakePlayer(speed: 15), MakeEnemy(spd: 10));
        engine.ApplyOrRefreshEffect(engine.PlayerEffects, new ActiveEffect("Daze", "cc", 0, 3, false), new List<LogEntry>());

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(IndexOf(result, $"{EnemyName}'s turn") < IndexOf(result, "Your turn"));
    }

    // ── Death checks ────────────────────────────────────────────────

    [Fact]
    public void EnemyKilledByYourHit_DoesNotAttackBack()
    {
        var player = MakePlayer(speed: 20);
        var engine = StartFight(player, MakeEnemy(spd: 10), rng: new FixedRandom(0.0));
        engine.EnemyCurrentHP = 1;

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(result.CombatEnded);
        Assert.True(result.Victory);
        Assert.Equal(100, player.Hp);
        Assert.Equal(-1, IndexOf(result, $"{EnemyName}'s turn"));
    }

    [Fact]
    public void DotKillsEnemy_AtEndOfRound_StopsTheRound()
    {
        var engine = StartFight(MakePlayer(speed: 20), MakeEnemy(spd: 10));
        StunEnemy(engine);
        engine.EnemyCurrentHP = 3;
        engine.EnemyEffects.Add(new ActiveEffect("Test DoT", "dot", 50, 3, false));

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(result.CombatEnded);
        Assert.True(result.Victory);
        Assert.Equal(0, engine.TurnCount);   // end-of-round regen/cooldowns never ran
    }

    // ── End of round ────────────────────────────────────────────────

    [Theory]
    [InlineData(20, true)]   // player faster: player's effects tick first
    [InlineData(1, false)]   // enemy faster: enemy's effects tick first
    public void EndOfRound_FasterSideTicksFirst(float playerSpeed, bool playerTicksFirst)
    {
        var engine = StartFight(MakePlayer(speed: playerSpeed, hp: 50), MakeEnemy(spd: 10));
        StunEnemy(engine);
        engine.PlayerEffects.Add(new ActiveEffect("Test HoT", "hot", 5, 3, true));
        engine.EnemyEffects.Add(new ActiveEffect("Test DoT", "dot", 5, 3, false));

        var result = engine.ExecuteRound(PlayerAction.Wait());

        int hot = IndexOf(result, "Test HoT");
        int dot = IndexOf(result, "Test DoT");
        Assert.True(hot >= 0 && dot >= 0);
        Assert.Equal(playerTicksFirst, hot < dot);
        Assert.True(IndexOf(result, "End of round") < Math.Min(hot, dot));
    }

    [Fact]
    public void Leech_HealsFromYourDots()
    {
        var player = MakePlayer(speed: 20, hp: 50);
        player.Leech = 200;
        var engine = StartFight(player, MakeEnemy(spd: 10));
        StunEnemy(engine);
        engine.EnemyEffects.Add(new ActiveEffect("Test DoT", "dot", 20, 3, false));

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(player.Hp > 50);
        Assert.True(IndexOf(result, "Leech") >= 0);
    }

    [Fact]
    public void RampingDot_GainsAStackEachTick()
    {
        // FixedRandom: DoT variance rolls -2, so each stack deals 10 - 2 = 8.
        var engine = StartFight(MakePlayer(speed: 20), MakeEnemy(spd: 10), rng: new FixedRandom(0.0));
        StunEnemy(engine, turns: 5);
        engine.EnemyEffects.Add(new ActiveEffect("Bane DoT", "dot", 10, 6, false) { RampsEachTick = true, MaxStacks = 3 });

        engine.ExecuteRound(PlayerAction.Wait());   // 1 stack:  8
        Assert.Equal(200 - 8, engine.EnemyCurrentHP);
        engine.ExecuteRound(PlayerAction.Wait());   // 2 stacks: 16
        Assert.Equal(200 - 24, engine.EnemyCurrentHP);
        engine.ExecuteRound(PlayerAction.Wait());   // 3 stacks: 24
        engine.ExecuteRound(PlayerAction.Wait());   // capped at 3 stacks: 24
        Assert.Equal(200 - 72, engine.EnemyCurrentHP);
    }

    [Fact]
    public void BaneOfAgony_IsARampingDot()
    {
        var spells = SpellLoader.LoadSpellsFromJsonFile(FindDataFile("spells.json"));
        Assert.True(spells.Single(s => s.SpellName == "Bane of Agony").DotRampsEachTick);
    }

    // ── Crowd control on the player ─────────────────────────────────

    [Fact]
    public void StunnedPlayer_LosesTurn_AndSpendsNothing()
    {
        var spells = new List<Spell> { MakeSpell(cost: 10) };
        var player = MakePlayer(speed: 20);
        var engine = StartFight(player, MakeEnemy(spd: 10), spells);
        StunEnemy(engine);
        engine.ApplyOrRefreshEffect(engine.PlayerEffects, new ActiveEffect("Stun", "cc", 0, 2, false), new List<LogEntry>());

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.Equal(200, engine.EnemyCurrentHP);
        // Nothing spent; only the end-of-round passive regen came in.
        Assert.Equal(50 + CombatEngine.GetPassiveResourceRegen(player, 0), player.Mana);
        Assert.True(IndexOf(result, "lose your turn") >= 0);
    }

    [Fact]
    public void Stun_OnEnemyThatAlreadyActed_StillCostsFullDuration()
    {
        // Enemy is faster, so it acts before the player's 2-turn stun lands.
        var spells = new List<Spell> { MakeSpell(damage: null, cc: "Stun", ccDuration: 2) };
        var engine = StartFight(MakePlayer(speed: 1), MakeEnemy(spd: 10), spells, new FixedRandom(0.0));

        engine.ExecuteRound(PlayerAction.Cast(0));

        var stun = engine.EnemyEffects.Single(e => e.Name == "Stun");
        Assert.Equal(2, stun.TurnsLeft);
    }

    // ── Round bookkeeping ───────────────────────────────────────────

    [Fact]
    public void InvalidChoice_DoesNotUseTheRound()
    {
        var spells = new List<Spell> { MakeSpell(cost: 999) };
        var player = MakePlayer(speed: 1);
        var engine = StartFight(player, MakeEnemy(spd: 10), spells);

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(result.NotEnoughResource);
        Assert.Equal(0, engine.TurnCount);
        Assert.Equal(100, player.Hp);
    }

    [Fact]
    public void Potion_IsUsedDuringTheRound()
    {
        var player = MakePlayer(speed: 1, hp: 20);
        var potion = ConsumableDefinitions.CreateByName("Lesser Health Potion")!;
        potion.StackCount = 2;
        player.Bag.Add(potion);
        var engine = StartFight(player, MakeEnemy(spd: 10));
        StunEnemy(engine);

        engine.ExecuteRound(PlayerAction.UseItem(potion));

        Assert.Equal(60, player.Hp);
        Assert.Equal(1, potion.StackCount);
    }

    [Fact]
    public void Beats_CoverTheWholeLog_InOrder()
    {
        var engine = StartFight(MakePlayer(speed: 20), MakeEnemy(spd: 10));

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.NotEmpty(result.Beats);
        int next = 0;
        foreach (var beat in result.Beats)
        {
            Assert.Equal(next, beat.LogStart);
            next += beat.LogCount;
        }
        Assert.Equal(result.Log.Count, next);
    }

    // ── Helpers ─────────────────────────────────────────────────────

    private static string FindDataFile(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string inOutput = Path.Combine(dir.FullName, "Data", fileName);
            if (File.Exists(inOutput)) return inOutput;

            string inSource = Path.Combine(dir.FullName, "AdventureRogueLikeForm", "Data", fileName);
            if (File.Exists(inSource)) return inSource;

            dir = dir.Parent;
        }
        throw new FileNotFoundException($"Could not find Data/{fileName}");
    }
}
