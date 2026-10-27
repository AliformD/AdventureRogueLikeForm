using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 3A: enemy level and speed on the player's scale, boss speed,
/// resistances, CC immunities, regen, on-hit effects, and enemy dodge.
/// </summary>
public class Phase3AEnemyTests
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

    private static Character MakePlayer(int level = 10) => new Character
    {
        Name = "Hero",
        ClassType = "Mage",
        Level = level,
        Hp = 100,
        MaxHp = 100,
        Mana = 50,
        MaxMana = 100,
        Speed = 100,
    };

    private static Enemy MakeEnemy() => new("Test Warrior", "Warrior", "Beast", 200, 20, 10, 10, false);

    private static Spell MakeSpell(SpellSchool school = SpellSchool.Physical, string range = "Ranged", bool canMiss = false) => new()
    {
        SpellName = "Bolt",
        SpellType = "Damage",
        SpellRange = range,
        School = school,
        Damage = 40,
        CanSpellMiss = canMiss,
    };

    private static CombatEngine StartFight(Enemy enemy, List<Spell>? spells = null, Random? rng = null)
    {
        var engine = rng == null ? new CombatEngine() : new CombatEngine(rng);
        engine.StartCombat(MakePlayer(), enemy, spells ?? new List<Spell> { MakeSpell() });
        return engine;
    }

    private static void Stun(CombatEngine engine)
        => engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Stun", "cc", 0, 5, false), new List<LogEntry>());

    private static bool LogHas(CombatActionResult result, string text)
        => result.Log.Any(e => e.Text.Contains(text));

    // ── Level and speed ─────────────────────────────────────────────

    [Fact]
    public void SpeedForLevel_FollowsTheTypicalPlayerCurve()
    {
        Assert.Equal(13, EnemyScaling.SpeedForLevel(1));
        Assert.Equal(31, EnemyScaling.SpeedForLevel(10));
        Assert.Equal(91, EnemyScaling.SpeedForLevel(40));
    }

    [Theory]
    [InlineData(EnemyTier.Normal, 9, 12)]
    [InlineData(EnemyTier.Elite, 10, 13)]
    public void RollLevel_StaysInRange(EnemyTier tier, int min, int max)
    {
        var rng = new Random(1);
        for (int i = 0; i < 200; i++)
            Assert.InRange(EnemyScaling.RollLevel(10, tier, rng), min, max);
    }

    [Fact]
    public void GeneratedEnemies_HaveALevelAndPlayerScaleSpeed()
    {
        var player = MakePlayer(level: 20);
        for (int i = 0; i < 200; i++)
        {
            var enemy = EnemyGenerator.GenerateEnemy(20, player);
            Assert.InRange(enemy.Level, 19, 22);

            // 85%-105% of the curve, with room for prefix and type speed changes.
            int curve = EnemyScaling.SpeedForLevel(enemy.Level);
            Assert.InRange(enemy.Spd, (int)(curve * 0.85) - 10, (int)(curve * 1.05) + 20);
        }
    }

    [Fact]
    public void EveryBoss_IsCloseToATypicalPlayersSpeedAtItsLevel()
    {
        foreach (var def in BossRegistry.All)
        {
            var boss = BossRegistry.CreateBoss(def, "Boss");
            int curve = EnemyScaling.SpeedForLevel(def.LevelRequirement);
            Assert.InRange(boss.Spd, curve - 10, curve + 10);
            Assert.Equal(def.LevelRequirement, boss.Level);
        }
    }

    // ── CC immunities ───────────────────────────────────────────────

    [Fact]
    public void Boss_CannotBeIncapacitated_ButCanBeStunned()
    {
        var boss = BossRegistry.CreateBoss(BossRegistry.All[0], "Boss");
        var engine = StartFight(boss);
        var log = new List<LogEntry>();

        var poly = engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Polymorph", "cc", 0, 3, false), log);
        var stun = engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Stun", "cc", 0, 2, false), log);

        Assert.Equal(0, poly.TurnsLeft);
        Assert.DoesNotContain(engine.EnemyEffects, e => e.Name == "Polymorph");
        Assert.Equal(2, stun.TurnsLeft);
        Assert.Contains(log, e => e.Text.Contains("immune to Polymorph"));
    }

    [Fact]
    public void RootImmunity_AlsoBlocksFrozen()
    {
        var enemy = MakeEnemy();
        enemy.CcImmunities.Add(CcFamily.Root);
        var engine = StartFight(enemy);

        var frozen = engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Frozen", "cc", 0, 3, false), new List<LogEntry>());

        Assert.Equal(0, frozen.TurnsLeft);
    }

    // ── Resistances ─────────────────────────────────────────────────

    [Fact]
    public void ImmuneEnemy_TakesNoDamageFromThatSchool()
    {
        var enemy = MakeEnemy();
        enemy.Resistances[SpellSchool.Fire] = 100;
        var engine = StartFight(enemy, new List<Spell> { MakeSpell(SpellSchool.Fire) });

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.Equal(200, engine.EnemyCurrentHP);
        Assert.True(LogHas(result, "immune to Fire"));
    }

    [Fact]
    public void Resistance_LowersDamage_AndWeakness_RaisesIt()
    {
        int DamageWithResist(int resist)
        {
            var enemy = MakeEnemy();
            enemy.Resistances[SpellSchool.Frost] = resist;
            var engine = StartFight(enemy, new List<Spell> { MakeSpell(SpellSchool.Frost) }, new FixedRandom(0.99));
            Stun(engine);
            engine.ExecuteRound(PlayerAction.Cast(0));
            return 200 - engine.EnemyCurrentHP;
        }

        int normal = DamageWithResist(0);
        Assert.True(DamageWithResist(50) < normal);
        Assert.True(DamageWithResist(-50) > normal);
    }

    [Fact]
    public void DotTicks_RespectResistance()
    {
        var enemy = MakeEnemy();
        enemy.Resistances[SpellSchool.Fire] = 100;
        var engine = StartFight(enemy, rng: new FixedRandom(0.99));
        Stun(engine);
        engine.EnemyEffects.Add(new ActiveEffect("Immolate DoT", "dot", 20, 3, false) { School = SpellSchool.Fire });

        engine.ExecuteRound(PlayerAction.Wait());

        Assert.Equal(200, engine.EnemyCurrentHP);
    }

    // ── Regen, on-hit, dodge, crit ──────────────────────────────────

    [Fact]
    public void RegeneratingEnemy_HealsAtEndOfRound()
    {
        var enemy = MakeEnemy();
        enemy.RegenPercent = 5;
        var engine = StartFight(enemy);
        Stun(engine);
        engine.EnemyCurrentHP = 100;

        engine.ExecuteRound(PlayerAction.Wait());

        Assert.Equal(110, engine.EnemyCurrentHP);   // +5% of 200
    }

    [Fact]
    public void OnHitEffect_PoisonsThePlayer()
    {
        var enemy = MakeEnemy();
        enemy.OnHitEffects.Add(new EnemyOnHitEffect { Name = "Poison", Chance = 100, DamagePercentOfAtk = 25, Turns = 3 });
        var engine = StartFight(enemy, rng: new FixedRandom(0.99));   // 0.99: the enemy's attack lands

        var result = engine.ExecuteRound(PlayerAction.Wait());

        var poison = engine.PlayerEffects.Single(e => e.Name == "Poison");
        Assert.Equal(5, poison.Magnitude);   // 25% of 20 Atk
        Assert.True(LogHas(result, "gives you Poison"));
    }

    [Fact]
    public void Enemy_CanDodgeMeleeAttacks()
    {
        var enemy = MakeEnemy();
        enemy.DodgeChance = 0.5;
        // One attack-table roll: 0.0-0.05 is a miss, then the 50% dodge slice.
        var engine = StartFight(enemy, new List<Spell> { MakeSpell(range: "Melee", canMiss: true) }, new FixedRandom(0.2));
        Stun(engine);

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(LogHas(result, "dodges!"));
        Assert.Equal(200, engine.EnemyCurrentHP);
    }

    [Fact]
    public void Enemy_DefaultCritChance_IsUnchanged()
    {
        Assert.Equal(0.12, MakeEnemy().CritChance);
    }

    // ── enemy_attributes.json ───────────────────────────────────────

    [Fact]
    public void AttributeFile_GivesTypesAndPrefixesAbilities()
    {
        EnemyAttributes.Load(FindDataFile("enemy_attributes.json"));
        Assert.True(EnemyAttributes.IsLoaded);

        var dragon = new Enemy("Toxic Dragon Mage", "Mage", "Dragon", 100, 20, 10, 10, false);
        EnemyAttributes.Apply(dragon, "Dragon", "Toxic", null);

        Assert.Equal(100, dragon.GetResistance(SpellSchool.Fire));
        Assert.Contains(CcFamily.Stun, dragon.CcImmunities);
        Assert.Equal(140, dragon.HP);   // +40%
        Assert.Contains(dragon.OnHitEffects, e => e.Name == "Poison");

        var troll = new Enemy("Troll Warrior", "Warrior", "Troll", 100, 20, 10, 10, false);
        EnemyAttributes.Apply(troll, "Troll");
        Assert.Equal(5, troll.RegenPercent);
    }

    private static string FindDataFile(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            foreach (var path in new[]
            {
                Path.Combine(dir.FullName, "Data", fileName),
                Path.Combine(dir.FullName, "AdventureRogueLikeForm", "Data", fileName)
            })
            {
                if (File.Exists(path)) return path;
            }
            dir = dir.Parent;
        }
        throw new FileNotFoundException($"Could not find Data/{fileName}");
    }
}
