using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 2B: every WoW crowd control type (root, silence, disarm,
/// disorient, charm, interrupt), CC that breaks on damage, and spell schools.
/// </summary>
public class Phase2BCrowdControlTests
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

    private static Character MakePlayer(float speed = 100) => new Character
    {
        Name = "Hero",
        ClassType = "Warrior",
        Level = 10,
        Hp = 100,
        MaxHp = 100,
        Mana = 50,
        MaxMana = 100,
        Speed = speed,
    };

    private static Enemy MakeEnemy(string enemyClass = "Warrior", int spd = 10)
        => new Enemy("Test " + enemyClass, enemyClass, "Beast", 200, 20, 10, spd, false);

    private static Spell MakeSpell(string name = "Strike", int? damage = 50, string range = "Ranged",
        SpellSchool school = SpellSchool.Physical, string? cc = null, int? ccDuration = null) => new Spell
    {
        SpellName = name,
        SpellType = "Damage",
        SpellRange = range,
        School = school,
        Damage = damage,
        CrowdControlEffect = cc!,
        CrowdControlDuration = ccDuration,
        CanSpellMiss = false,
    };

    private static CombatEngine StartFight(Character player, Enemy enemy, List<Spell>? spells = null, Random? rng = null)
    {
        var engine = rng == null ? new CombatEngine() : new CombatEngine(rng);
        engine.StartCombat(player, enemy, spells ?? new List<Spell> { MakeSpell() });
        return engine;
    }

    private static ActiveEffect ApplyToEnemy(CombatEngine engine, string cc, int turns = 3)
        => engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect(cc, "cc", 0, turns, false), new List<LogEntry>());

    private static ActiveEffect ApplyToPlayer(CombatEngine engine, string cc, int turns = 3)
        => engine.ApplyOrRefreshEffect(engine.PlayerEffects, new ActiveEffect(cc, "cc", 0, turns, false), new List<LogEntry>());

    private static bool LogHas(CombatActionResult result, string text)
        => result.Log.Any(e => e.Text.Contains(text));

    // ── Families ────────────────────────────────────────────────────

    [Theory]
    [InlineData("Root", CcFamily.Root)]
    [InlineData("Entangling Roots", CcFamily.Root)]
    [InlineData("Frozen", CcFamily.Freeze)]
    [InlineData("Freezing Trap", CcFamily.Incapacitate)]
    [InlineData("Silence", CcFamily.Silence)]
    [InlineData("Disarm", CcFamily.Disarm)]
    [InlineData("Blind", CcFamily.Disorient)]
    [InlineData("Charm", CcFamily.Charm)]
    [InlineData("Counterspell", CcFamily.Interrupt)]
    public void GetFamily_MapsNewCcNames(string name, CcFamily expected)
    {
        Assert.Equal(expected, CrowdControl.GetFamily(name));
    }

    [Theory]
    [InlineData("Shaman", AttackStyle.Caster)]
    [InlineData("Mage", AttackStyle.Caster)]
    [InlineData("Archer", AttackStyle.Ranged)]
    [InlineData("Warrior", AttackStyle.Melee)]
    [InlineData("Rogue", AttackStyle.Melee)]
    public void EnemyClass_DecidesAttackStyle(string enemyClass, AttackStyle expected)
    {
        Assert.Equal(expected, MakeEnemy(enemyClass).Style);
    }

    [Fact]
    public void RootAndFreeze_ShareDiminishingReturns()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy());

        ApplyToEnemy(engine, "Frozen", 4);
        engine.EnemyEffects.Clear();
        var root = ApplyToEnemy(engine, "Root", 4);

        Assert.Equal(2, root.TurnsLeft);
    }

    // ── Root ────────────────────────────────────────────────────────

    [Fact]
    public void Root_StopsMeleeEnemy()
    {
        var player = MakePlayer();
        var engine = StartFight(player, MakeEnemy("Warrior"));
        ApplyToEnemy(engine, "Root");

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.Equal(100, player.Hp);
        Assert.True(LogHas(result, "can't reach you"));
    }

    [Fact]
    public void Root_DoesNotStopCasterEnemy()
    {
        var player = MakePlayer();
        var engine = StartFight(player, MakeEnemy("Mage"), rng: new FixedRandom(0.99));
        ApplyToEnemy(engine, "Frozen");

        engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(player.Hp < 100);
    }

    [Fact]
    public void RootedPlayer_CannotUseMeleeAttack_ButCanUseRanged()
    {
        var melee = MakeSpell("Slam", range: "Melee");
        var ranged = MakeSpell("Shoot", range: "Ranged");
        var engine = StartFight(MakePlayer(), MakeEnemy(), new List<Spell> { melee, ranged });
        ApplyToPlayer(engine, "Root");

        var meleeTry = engine.ExecuteRound(PlayerAction.Cast(0));
        Assert.True(meleeTry.NotEnoughResource);   // choice rejected, round not used
        Assert.Equal(0, engine.TurnCount);

        var rangedTry = engine.ExecuteRound(PlayerAction.Cast(1));
        Assert.False(rangedTry.NotEnoughResource);
        Assert.True(engine.EnemyCurrentHP < 200);
    }

    // ── Silence and interrupt ───────────────────────────────────────

    [Fact]
    public void Silence_StopsCasterEnemy_ButNotMeleeEnemy()
    {
        var player = MakePlayer();
        var engine = StartFight(player, MakeEnemy("Shaman"));
        ApplyToEnemy(engine, "Silence");
        var result = engine.ExecuteRound(PlayerAction.Wait());
        Assert.Equal(100, player.Hp);
        Assert.True(LogHas(result, "silenced"));

        var player2 = MakePlayer();
        var engine2 = StartFight(player2, MakeEnemy("Warrior"), rng: new FixedRandom(0.99));
        ApplyToEnemy(engine2, "Silence");
        engine2.ExecuteRound(PlayerAction.Wait());
        Assert.True(player2.Hp < 100);
    }

    [Fact]
    public void SilencedPlayer_CannotCastMagic_ButCanUsePhysical()
    {
        var fire = MakeSpell("Fireball", school: SpellSchool.Fire);
        var punch = MakeSpell("Punch", school: SpellSchool.Physical);
        var engine = StartFight(MakePlayer(), MakeEnemy(), new List<Spell> { fire, punch });
        ApplyToPlayer(engine, "Silence");

        Assert.True(engine.ExecuteRound(PlayerAction.Cast(0)).NotEnoughResource);
        Assert.False(engine.ExecuteRound(PlayerAction.Cast(1)).NotEnoughResource);
    }

    [Fact]
    public void Counterspell_LocksCasterOutOfItsSchool()
    {
        var player = MakePlayer();
        var counter = MakeSpell("Counter Spell", damage: null, cc: "Counterspell", ccDuration: 3);
        var engine = StartFight(player, MakeEnemy("Mage"), new List<Spell> { counter });

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(LogHas(result, "locked out of Frost"));
        Assert.Equal(100, player.Hp);
        Assert.Equal(SpellSchool.Frost, engine.EnemyEffects.Single(e => e.Type == "cc").LockedSchool);
    }

    [Fact]
    public void Counterspell_OnMeleeEnemy_DoesNothing()
    {
        var counter = MakeSpell("Counter Spell", damage: null, cc: "Counterspell", ccDuration: 3);
        var engine = StartFight(MakePlayer(), MakeEnemy("Warrior"), new List<Spell> { counter });

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(LogHas(result, "nothing to interrupt"));
        Assert.DoesNotContain(engine.EnemyEffects, e => e.Type == "cc");
    }

    // ── Break on damage ─────────────────────────────────────────────

    [Fact]
    public void Incapacitate_BreaksOnAnyDamage()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy());
        var poly = ApplyToEnemy(engine, "Polymorph");

        engine.ApplyDamageToEnemy(1);

        Assert.True(poly.Broken);
        Assert.Equal(0, poly.TurnsLeft);
    }

    [Fact]
    public void Polymorph_BrokenByPlayerHit_EnemyActsThatRound()
    {
        var player = MakePlayer();
        var engine = StartFight(player, MakeEnemy(), rng: new FixedRandom(0.99));
        ApplyToEnemy(engine, "Polymorph");

        var result = engine.ExecuteRound(PlayerAction.Cast(0));   // player is faster, hits first

        Assert.True(LogHas(result, "breaks"));
        Assert.DoesNotContain(engine.EnemyEffects, e => e.Name == "Polymorph");
        Assert.True(player.Hp < 100);
    }

    [Fact]
    public void Fear_BreaksOnlyAfterEnoughDamage()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy());   // enemy max HP 200 → breaks at 40
        var fear = ApplyToEnemy(engine, "Fear");

        engine.ApplyDamageToEnemy(30);
        Assert.False(fear.Broken);

        engine.ApplyDamageToEnemy(15);
        Assert.True(fear.Broken);
    }

    [Fact]
    public void UnbreakableFear_IgnoresDamage()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy());
        var fear = engine.ApplyOrRefreshEffect(engine.EnemyEffects,
            new ActiveEffect("Fear", "cc", 0, 3, false) { UnbreakableByDamage = true }, new List<LogEntry>());

        engine.ApplyDamageToEnemy(150);

        Assert.False(fear.Broken);
        Assert.Equal(3, fear.TurnsLeft);
    }

    [Fact]
    public void Stun_DoesNotBreakOnDamage()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy());
        var stun = ApplyToEnemy(engine, "Stun");

        engine.ApplyDamageToEnemy(150);

        Assert.False(stun.Broken);
    }

    [Fact]
    public void IncapacitatedEnemy_Heals10PercentAtEndOfRound()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy());
        engine.EnemyCurrentHP = 100;
        ApplyToEnemy(engine, "Sleep");

        engine.ExecuteRound(PlayerAction.Wait());

        Assert.Equal(120, engine.EnemyCurrentHP);   // +10% of 200
    }

    [Fact]
    public void BrokenHex_RemovesHexVulnerability()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy(), rng: new FixedRandom(0.99));
        ApplyToEnemy(engine, "Hex");
        engine.EnemyEffects.Add(new ActiveEffect("Hex Vulnerability", "debuff", 10, 3, false));

        engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.DoesNotContain(engine.EnemyEffects, e => e.Name == "Hex" || e.Name == "Hex Vulnerability");
    }

    // ── Charm, disorient, disarm ────────────────────────────────────

    [Fact]
    public void CharmedEnemy_HitsItself()
    {
        var player = MakePlayer();
        var engine = StartFight(player, MakeEnemy());
        ApplyToEnemy(engine, "Charm");

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.Equal(100, player.Hp);
        Assert.True(engine.EnemyCurrentHP < 200);
        Assert.True(LogHas(result, "attacks itself"));
    }

    [Fact]
    public void CharmedPlayer_HitsThemselves()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy());
        ApplyToEnemy(engine, "Stun");          // keep the enemy out of it
        ApplyToPlayer(engine, "Mind Control");

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(LogHas(result, "attack yourself for 10 damage"));
        Assert.Equal(200, engine.EnemyCurrentHP);
    }

    [Fact]
    public void BlindedPlayer_MakesARandomMove()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy(), rng: new FixedRandom(0.99));
        ApplyToPlayer(engine, "Blind");

        var result = engine.ExecuteRound(PlayerAction.Wait());   // picked Wait…

        Assert.True(LogHas(result, "by mistake"));                // …but a random spell went off
        Assert.True(engine.EnemyCurrentHP < 200);
    }

    [Fact]
    public void DisarmedMeleeEnemy_DealsLessDamage()
    {
        var normalPlayer = MakePlayer();
        StartFight(normalPlayer, MakeEnemy(), rng: new FixedRandom(0.99)).ExecuteRound(PlayerAction.Wait());

        var disarmedPlayer = MakePlayer();
        var engine = StartFight(disarmedPlayer, MakeEnemy(), rng: new FixedRandom(0.99));
        ApplyToEnemy(engine, "Disarm");
        engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(100 - disarmedPlayer.Hp < 100 - normalPlayer.Hp);
    }

    // ── Spell data ──────────────────────────────────────────────────

    [Theory]
    [InlineData("Pyroblast", SpellSchool.Fire)]
    [InlineData("Frostbolt", SpellSchool.Frost)]
    [InlineData("Arcane Missiles", SpellSchool.Arcane)]
    [InlineData("Shadow Word Pain", SpellSchool.Shadow)]
    [InlineData("Smite", SpellSchool.Holy)]
    [InlineData("Lightning Bolt", SpellSchool.Nature)]
    [InlineData("Slam", SpellSchool.Physical)]
    public void Spells_LoadTheirSchool(string spellName, SpellSchool expected)
    {
        var spell = LoadSpells().Single(s => s.SpellName == spellName);
        Assert.Equal(expected, spell.School);
    }

    [Fact]
    public void FrostNova_IsARoot_FreezingTrap_IsAnIncapacitate_CounterSpell_Interrupts()
    {
        var spells = LoadSpells();

        Assert.Equal(CcFamily.Freeze, CrowdControl.GetFamily(spells.Single(s => s.SpellName == "Frost Nova").CrowdControlEffect));
        Assert.Equal(CcFamily.Incapacitate, CrowdControl.GetFamily(spells.Single(s => s.SpellName == "Freezing Trap").CrowdControlEffect));
        Assert.Equal(CcFamily.Interrupt, CrowdControl.GetFamily(spells.Single(s => s.SpellName == "Counter Spell").CrowdControlEffect));
    }

    // ── Helpers ─────────────────────────────────────────────────────

    private static List<Spell> LoadSpells()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            foreach (var path in new[]
            {
                Path.Combine(dir.FullName, "Data", "spells.json"),
                Path.Combine(dir.FullName, "AdventureRogueLikeForm", "Data", "spells.json")
            })
            {
                if (File.Exists(path)) return SpellLoader.LoadSpellsFromJsonFile(path);
            }
            dir = dir.Parent;
        }
        throw new FileNotFoundException("Could not find Data/spells.json");
    }
}
