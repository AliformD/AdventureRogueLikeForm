using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for the Phase 1 roadmap fixes: CC families + diminishing returns,
/// missing DoT data, failed flee, shield block, Dexterity, and saving potions.
/// </summary>
public class Phase1FixTests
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

    private static Character MakePlayer(int hp = 100) => new Character
    {
        Name = "Hero",
        ClassType = "Warrior",
        Level = 10,
        Hp = hp,
        MaxHp = 100,
    };

    private static Enemy MakeEnemy(int atk = 20, int spd = 10)
        => new Enemy("Test Wolf", "Warrior", "Beast", 200, atk, 10, spd, false) { Level = 10 };

    /// <summary>Returns the given rolls in order, then repeats the last one.</summary>
    private sealed class SequenceRandom : Random
    {
        private readonly Queue<double> _rolls;
        private double _last;
        public SequenceRandom(params double[] rolls) { _rolls = new Queue<double>(rolls); _last = rolls[^1]; }
        private double NextRoll() => _rolls.Count > 0 ? _rolls.Dequeue() : _last;
        protected override double Sample() => NextRoll();
        public override double NextDouble() => NextRoll();
        public override int Next() => 0;
        public override int Next(int maxValue) => 0;
        public override int Next(int minValue, int maxValue) => minValue;
    }

    private static CombatEngine StartFight(Character player, Enemy enemy, Random? rng = null)
    {
        var engine = rng == null ? new CombatEngine() : new CombatEngine(rng);
        engine.StartCombat(player, enemy, new List<Spell>());
        return engine;
    }

    // ── 1. Crowd control families ───────────────────────────────────

    [Theory]
    [InlineData("Fear")]
    [InlineData("Polymorph")]
    [InlineData("Sleep")]
    [InlineData("Freeze")]
    [InlineData("Frozen")]
    [InlineData("Hex")]
    [InlineData("Stun")]
    [InlineData("Incapacitate")]
    public void LossOfControlCC_StopsEnemyFromAttacking(string ccName)
    {
        var player = MakePlayer();
        var engine = StartFight(player, MakeEnemy());
        engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect(ccName, "cc", 0, 2, false), new List<LogEntry>());

        engine.ExecuteRound(PlayerAction.Wait());

        Assert.Equal(100, player.Hp);
    }

    [Fact]
    public void Snare_DoesNotSkipEnemyTurn()
    {
        var player = MakePlayer();
        var engine = StartFight(player, MakeEnemy(), new FixedRandom(0.99));   // 0.99: the enemy doesn't miss
        engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Snare", "cc", 0, 2, false), new List<LogEntry>());

        engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(player.Hp < 100);
    }

    [Theory]
    [InlineData("Polymorph", CcFamily.Incapacitate)]
    [InlineData("Hex", CcFamily.Incapacitate)]
    [InlineData("Sleep", CcFamily.Incapacitate)]
    [InlineData("Fear", CcFamily.Fear)]
    [InlineData("Freeze", CcFamily.Freeze)]
    [InlineData("Knockdown", CcFamily.Stun)]
    [InlineData("Snare", CcFamily.Slow)]
    [InlineData("Some New CC", CcFamily.Stun)]
    public void GetFamily_MapsNamesToFamilies(string name, CcFamily expected)
    {
        Assert.Equal(expected, CrowdControl.GetFamily(name));
    }

    [Fact]
    public void DiminishingReturns_SameFamily_HalvesThenImmune()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy());
        var log = new List<LogEntry>();

        // Polymorph, Hex and Sleep share the Incapacitate family, so they share DR.
        var first = engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Polymorph", "cc", 0, 3, false), log);
        Assert.Equal(3, first.TurnsLeft);
        engine.EnemyEffects.Clear();

        var second = engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Hex", "cc", 0, 3, false), log);
        Assert.Equal(1, second.TurnsLeft);
        engine.EnemyEffects.Clear();

        var third = engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Sleep", "cc", 0, 3, false), log);
        Assert.Equal(0, third.TurnsLeft);
        Assert.Empty(engine.EnemyEffects);
        Assert.Contains(log, l => l.Text.Contains("diminishing returns"));

        // Different families (Stun, Fear, Blind, Root) are not affected.
        foreach (var name in new[] { "Stun", "Fear", "Blind", "Root" })
        {
            var other = engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect(name, "cc", 0, 2, false), log);
            Assert.Equal(2, other.TurnsLeft);
        }
    }

    [Fact]
    public void DiminishingReturns_ResetsAfterEnoughRounds()
    {
        var dr = new CcDiminishingReturns();

        Assert.Equal(4, dr.Apply(CcFamily.Fear, 4, currentTurn: 0));
        Assert.Equal(2, dr.Apply(CcFamily.Fear, 4, currentTurn: 1));

        // Too soon: still immune.
        Assert.Equal(0, dr.Apply(CcFamily.Fear, 4, currentTurn: 4));

        // Last Fear lasted 2 rounds from round 1, plus the reset window.
        int resetTurn = 1 + 2 + CrowdControl.DrResetRounds;
        Assert.Equal(4, dr.Apply(CcFamily.Fear, 4, currentTurn: resetTurn));
    }

    [Fact]
    public void Snare_HasNoDiminishingReturns()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy());
        var log = new List<LogEntry>();

        for (int i = 0; i < 5; i++)
        {
            engine.EnemyEffects.Clear();
            var snare = engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Snare", "cc", 0, 2, false), log);
            Assert.Equal(2, snare.TurnsLeft);
        }
    }

    // ── 2. DoT spell data ───────────────────────────────────────────

    [Fact]
    public void EveryDotSpell_HasDurationAndDamage()
    {
        var spells = SpellLoader.LoadSpellsFromJsonFile(FindDataFile("spells.json"));
        Assert.NotEmpty(spells);

        var broken = spells
            .Where(s => s.IsDamageOverTime)
            .Where(s => !s.DotDamageDuration.HasValue || s.DotDamageDuration.Value <= 0)
            .Select(s => s.SpellName)
            .ToList();

        Assert.Empty(broken);
    }

    [Theory]
    [InlineData("Haunt")]
    [InlineData("Bane of Agony")]
    [InlineData("Immolate")]
    [InlineData("Doom")]
    [InlineData("Viper Shot")]
    [InlineData("Vampiric Touch")]
    [InlineData("Shadow Word Pain")]
    public void PreviouslyBrokenDots_HaveTickDamage(string spellName)
    {
        var spells = SpellLoader.LoadSpellsFromJsonFile(FindDataFile("spells.json"));
        var spell = spells.Single(s => s.SpellName == spellName);

        Assert.True(spell.DotDamageDuration > 0);
        Assert.True(spell.DotDamage > 0);
    }

    // ── 3. Failed flee ──────────────────────────────────────────────

    [Fact]
    public void FailedFlee_StillPlaysTheRound_TicksEffectsAndEndsRound()
    {
        var player = MakePlayer(hp: 50);
        player.Speed = 0;
        var engine = StartFight(player, MakeEnemy(spd: 10), new FixedRandom(0.99)); // 0.99 = flee always fails
        var hot = new ActiveEffect("Test HoT", "hot", 5, 3, true);
        engine.PlayerEffects.Add(hot);

        var result = engine.ExecuteRound(PlayerAction.Flee());

        Assert.False(result.Fled);
        Assert.Contains(result.Log, e => e.Text.Contains("failed to flee"));
        Assert.Contains(result.Log, e => e.Text.Contains("Test HoT") && e.Text.Contains("healed"));
        Assert.Equal(2, hot.TurnsLeft);       // HoT ticked once
        Assert.Equal(1, engine.TurnCount);    // round ended
    }

    // ── 4. Shield block ─────────────────────────────────────────────

    [Fact]
    public void Block_SubtractsBlockValueFromRawHit()
    {
        var player = MakePlayer();
        player.Block = 40;
        player.Strength = 20;
        // One attack-table roll (Classic): land it in the middle of the Block slice,
        // which comes right after the 5% miss slice (player has no dodge or parry). Then 0.0 rolls.
        double blockRoll = 0.05 + CombatEngine.GetBlockChance(player.Level, 40) / 2;
        var engine = StartFight(player, MakeEnemy(atk: 20), new SequenceRandom(blockRoll, 0.0));

        var round = engine.ExecuteRound(PlayerAction.Wait());

        int raw = 20 - 5;   // Atk + lowest variance roll
        int blockValue = CombatEngine.GetBlockValue(40, 20);
        double armorMit = CombatStatScaler.Default.GetArmorMitigation(player.Level, 0);
        int expected = Math.Max(1, (int)((raw - blockValue) * (1.0 - armorMit)));

        // Check the hit itself (Wait also heals a little, so HP alone can't tell us).
        Assert.Contains(round.Log, e => e.Text.Contains($"attacks for {expected} damage"));
    }

    [Fact]
    public void BlockValue_UsesBlockRatingAndStrength()
    {
        Assert.Equal(12, CombatEngine.GetBlockValue(blockRating: 40, strength: 20));
        Assert.Equal(0, CombatEngine.GetBlockValue(blockRating: 0, strength: 0));
    }

    [Fact]
    public void BlockChance_IsZeroWithoutBlock_AndNeverAbove30Percent()
    {
        Assert.Equal(0.0, CombatEngine.GetBlockChance(10, 0));
        Assert.InRange(CombatEngine.GetBlockChance(10, 100000), 0.0, 0.30);
    }

    // ── 5. Dexterity → Attack Power ─────────────────────────────────

    [Theory]
    [InlineData("Rogue", 30)]
    [InlineData("Hunter", 30)]
    [InlineData("Monk", 30)]
    [InlineData("Warrior", 5)]
    [InlineData("Paladin", 5)]
    public void AttackPower_UsesDexterityForAgilityClasses(string className, int expectedAp)
    {
        var c = new Character { ClassType = className, Strength = 5, Dexterity = 30 };

        c.UpdateCombatStats();

        Assert.Equal(expectedAp, c.AttackPower);
    }

    // ── 6. Saving potions ───────────────────────────────────────────

    [Fact]
    public void SaveAndLoad_KeepsPotionsAndStackCounts()
    {
        var player = MakePlayer();
        var hp = ConsumableDefinitions.CreateByName("Lesser Health Potion")!;
        hp.StackCount = 3;
        var mana = ConsumableDefinitions.CreateByName("Lesser Mana Potion")!;
        mana.StackCount = 1;
        player.Bag.Add(hp);
        player.Bag.Add(mana);

        var dto = SaveSystem.CaptureCharacter(player);
        var loaded = SaveSystem.HydrateCharacter(dto, new List<Spell>());

        var potions = loaded.Bag.OfType<ConsumableItem>().ToList();
        Assert.Equal(2, potions.Count);
        Assert.Equal("Lesser Health Potion", potions[0].ItemName);
        Assert.Equal(3, potions[0].StackCount);
        Assert.Equal(40, potions[0].HealAmount);
        Assert.Equal("Lesser Mana Potion", potions[1].ItemName);
        Assert.Equal(1, potions[1].StackCount);
    }

    // ── Helpers ─────────────────────────────────────────────────────

    /// <summary>Finds a file in the game's Data folder by walking up from the test folder.</summary>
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
