using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 3B: enemies cast spells from their kit, chosen by a simple
/// priority list (heal, control, DoT, strongest damage).
/// </summary>
[Collection("Enemy spell library")]   // these tests swap the shared spell library, so never run them alongside 8D's
public class Phase3BEnemySpellTests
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

    private static Character MakePlayer() => new Character
    {
        Name = "Hero",
        ClassType = "Warrior",
        Level = 10,
        Hp = 100,
        MaxHp = 100,
        Mana = 50,
        MaxMana = 100,
        Speed = 100,
    };

    private static Enemy MakeEnemy(string enemyClass = "Warrior", params Spell[] spells)
    {
        var enemy = new Enemy("Test Enemy", enemyClass, "Beast", 200, 20, 10, 10, false);
        enemy.Spells.AddRange(spells);
        return enemy;
    }

    private static Spell Bolt(string name = "Frostbolt", float mod = 1.0f, int cd = 0, int cost = 10,
        SpellSchool school = SpellSchool.Frost, string range = "Ranged") => new()
    {
        SpellName = name,
        SpellType = "Damage",
        SpellRange = range,
        School = school,
        ManaCost = cost,
        Cooldown = cd,
        SpellPowerModifier = school == SpellSchool.Physical ? null : mod,
        AttackPowerModifier = school == SpellSchool.Physical ? mod : null,
    };

    private static CombatEngine StartFight(Character player, Enemy enemy, Random? rng = null)
    {
        var engine = rng == null ? new CombatEngine() : new CombatEngine(rng);
        engine.StartCombat(player, enemy, new List<Spell>());
        return engine;
    }

    private static bool LogHas(CombatActionResult result, string text)
        => result.Log.Any(e => e.Text.Contains(text));

    [Fact]
    public void EnemyWithoutSpells_StillUsesBasicAttack()
    {
        var player = MakePlayer();
        var engine = StartFight(player, MakeEnemy(), new FixedRandom(0.99));

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(player.Hp < 100);
        Assert.False(LogHas(result, "casts"));
    }

    [Fact]
    public void EnemyCastsItsSpell_AndPaysTheCost()
    {
        var player = MakePlayer();
        var engine = StartFight(player, MakeEnemy("Warrior", Bolt()), new FixedRandom(0.99));

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(LogHas(result, "Test Enemy casts Frostbolt"));
        Assert.True(player.Hp < 100);
        // 100 start - 10 cost + 20 regen, capped at 100.
        Assert.Equal(100, engine.EnemyCurrentResource);
    }

    [Fact]
    public void SpellOnCooldown_FallsBackToTheNextBestMove()
    {
        var big = Bolt("Big Bolt", mod: 2.0f, cd: 3);
        var small = Bolt("Small Bolt", mod: 0.5f);
        var engine = StartFight(MakePlayer(), MakeEnemy("Warrior", big, small), new FixedRandom(0.99));

        var first = engine.ExecuteRound(PlayerAction.Wait());
        var second = engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(LogHas(first, "casts Big Bolt"));
        Assert.True(LogHas(second, "casts Small Bolt"));
    }

    [Fact]
    public void SpellTooExpensive_IsSkipped()
    {
        var player = MakePlayer();
        var engine = StartFight(player, MakeEnemy("Warrior", Bolt(cost: 500)), new FixedRandom(0.99));

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.False(LogHas(result, "casts"));
        Assert.True(player.Hp < 100);   // plain attack instead
    }

    [Fact]
    public void LowHealthEnemy_HealsItself()
    {
        var heal = new Spell { SpellName = "Self Heal", SpellType = "Heal", SpellRange = "Ranged", School = SpellSchool.Holy, HealPercentMaxHp = 25, IsSelfCast = true };
        var engine = StartFight(MakePlayer(), MakeEnemy("Warrior", Bolt(), heal), new FixedRandom(0.99));
        engine.EnemyCurrentHP = 40;   // 20% of 200

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(LogHas(result, "casts Self Heal"));
        Assert.Equal(90, engine.EnemyCurrentHP);   // +25% of 200
    }

    [Fact]
    public void EnemyCrowdControl_LandsOnThePlayer()
    {
        var pounce = new Spell
        {
            SpellName = "Pounce", SpellType = "Crowd Control", SpellRange = "Melee", School = SpellSchool.Physical,
            AttackPowerModifier = 0.5f, CrowdControlEffect = "Stun", CrowdControlDuration = 2,
        };
        var engine = StartFight(MakePlayer(), MakeEnemy("Warrior", pounce), new FixedRandom(0.0));   // 0.0: the 50% control roll passes

        engine.ExecuteRound(PlayerAction.Wait());

        Assert.Contains(engine.PlayerEffects, e => e.Name == "Stun" && e.TurnsLeft > 0);
    }

    [Fact]
    public void ControlSpell_IsNotUsedWhilePlayerIsAlreadyControlled()
    {
        var net = new Spell
        {
            SpellName = "Net", SpellType = "Crowd Control", SpellRange = "Ranged", School = SpellSchool.Physical,
            AttackPowerModifier = 0.2f, CrowdControlEffect = "Root", CrowdControlDuration = 2,
        };
        var engine = StartFight(MakePlayer(), MakeEnemy("Warrior", net, Bolt()), new FixedRandom(0.0));
        engine.ApplyOrRefreshEffect(engine.PlayerEffects, new ActiveEffect("Stun", "cc", 0, 5, false), new List<LogEntry>());

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.False(LogHas(result, "casts Net"));
        Assert.True(LogHas(result, "casts Frostbolt"));
    }

    [Fact]
    public void EnemyDot_IsAppliedOnce_ThenIgnoredWhileActive()
    {
        var spit = new Spell
        {
            SpellName = "Poison Spit", SpellType = "Damage", SpellRange = "Ranged", School = SpellSchool.Nature,
            SpellPowerModifier = 0.4f, IsDamageOverTime = true, DotDamageDuration = 3, DotDamageSPModifier = 0.25f,
        };
        var engine = StartFight(MakePlayer(), MakeEnemy("Warrior", spit, Bolt()), new FixedRandom(0.99));

        var first = engine.ExecuteRound(PlayerAction.Wait());
        var second = engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(LogHas(first, "casts Poison Spit"));
        Assert.False(LogHas(second, "casts Poison Spit"));
        Assert.True(LogHas(second, "casts Frostbolt"));
        Assert.Contains(engine.PlayerEffects, e => e.Name == "Poison Spit DoT");
    }

    [Fact]
    public void RootedMeleeEnemy_CanStillCastRangedSpells()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy("Warrior", Bolt()), new FixedRandom(0.99));
        engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Root", "cc", 0, 3, false), new List<LogEntry>());

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(LogHas(result, "casts Frostbolt"));
    }

    [Fact]
    public void RootedMeleeEnemy_WithOnlyMeleeSpells_CannotReachYou()
    {
        var player = MakePlayer();
        var rend = Bolt("Rend", school: SpellSchool.Physical, range: "Melee");
        var engine = StartFight(player, MakeEnemy("Warrior", rend), new FixedRandom(0.99));
        engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Root", "cc", 0, 3, false), new List<LogEntry>());

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.Equal(100, player.Hp);
        Assert.True(LogHas(result, "can't reach you"));
    }

    [Fact]
    public void SilencedEnemy_CannotCastMagic()
    {
        var player = MakePlayer();
        var engine = StartFight(player, MakeEnemy("Mage", Bolt()), new FixedRandom(0.99));
        engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Silence", "cc", 0, 3, false), new List<LogEntry>());

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.Equal(100, player.Hp);
        Assert.True(LogHas(result, "silenced"));
    }

    [Fact]
    public void LockedOutEnemy_CannotCastThatSchool()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy("Warrior", Bolt(school: SpellSchool.Frost), Bolt("Fireball", school: SpellSchool.Fire)), new FixedRandom(0.99));
        engine.EnemyEffects.Add(new ActiveEffect("Counterspell", "cc", 0, 3, false) { LockedSchool = SpellSchool.Frost });

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.False(LogHas(result, "casts Frostbolt"));
        Assert.True(LogHas(result, "casts Fireball"));
    }

    [Fact]
    public void StunnedEnemy_DoesNotCast()
    {
        var player = MakePlayer();
        var engine = StartFight(player, MakeEnemy("Warrior", Bolt()), new FixedRandom(0.99));
        engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Stun", "cc", 0, 3, false), new List<LogEntry>());

        engine.ExecuteRound(PlayerAction.Wait());

        Assert.Equal(100, player.Hp);
    }

    // ── Kits ────────────────────────────────────────────────────────

    private static EnemySpellFile SmallFile() => new()
    {
        Spells = new List<Spell> { Bolt("A"), Bolt("B"), Bolt("C"), Bolt("D"), Bolt("E") },
        Types = new() { ["Naga"] = new() { "B", "C" } },
        Classes = new() { ["Mage"] = new() { "C", "D", "E" } },
        Modifiers = new() { ["Healing"] = new() { "A" } },
    };

    [Fact]
    public void Kit_PutsFirstClassSpell_ThenPrefix_ThenType_ThenRestOfClass_WithoutRepeats()
    {
        EnemySpellLibrary.Use(SmallFile());
        var enemy = new Enemy("Healing Naga Mage", "Mage", "Naga", 100, 20, 10, 10, false);

        EnemySpellLibrary.Apply(enemy, "Naga", "Healing", null);

        // Phase 8D: the first class spell always comes first, so the enemy's class always shows.
        Assert.Equal(new[] { "C", "A", "B", "D" }, enemy.Spells.Select(s => s.SpellName).ToArray());   // capped at 4, C only once
    }

    [Fact]
    public void Kit_UnknownTypeAndClass_GivesNoSpells()
    {
        EnemySpellLibrary.Use(SmallFile());
        var enemy = new Enemy("Plain Rock", "Warrior", "Golem", 100, 20, 10, 10, false);

        EnemySpellLibrary.Apply(enemy, "Golem");

        Assert.Empty(enemy.Spells);
    }

    [Fact]
    public void EnemySpellFile_EveryKitNameIsARealSpell()
    {
        var file = Newtonsoft.Json.JsonConvert.DeserializeObject<EnemySpellFile>(File.ReadAllText(FindDataFile("enemy_spells.json")))!;
        var known = file.Spells.Select(s => s.SpellName).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = file.Types.Values.Concat(file.Classes.Values).Concat(file.Modifiers.Values)
            .SelectMany(names => names).Where(n => !known.Contains(n)).Distinct().ToList();

        Assert.Empty(missing);
        Assert.All(file.Spells, s => Assert.True(EnemySpellPowerOrUtility(s)));
    }

    // A spell must do something: damage, a heal, a DoT or a CC.
    private static bool EnemySpellPowerOrUtility(Spell s)
        => (s.AttackPowerModifier ?? s.SpellPowerModifier ?? 0) > 0 || (s.Damage ?? 0) > 0 ||
           s.HealPercentMaxHp.HasValue || s.IsDamageOverTime || !string.IsNullOrEmpty(s.CrowdControlEffect);

    [Fact]
    public void RealKits_NagaCastsFrostSpells_AndHealingPrefixAddsAHeal()
    {
        EnemySpellLibrary.Load(FindDataFile("enemy_spells.json"));
        Assert.True(EnemySpellLibrary.IsLoaded);

        var naga = new Enemy("Naga Warrior", "Warrior", "Naga", 100, 20, 10, 10, false);
        EnemySpellLibrary.Apply(naga, "Naga");
        Assert.Contains(naga.Spells, s => s.SpellName == "Frostbolt");
        Assert.Contains(naga.Spells, s => s.SpellName == "Frost Nova");

        var healer = new Enemy("Healing Wolf Warrior", "Warrior", "Wolf", 100, 20, 10, 10, false);
        EnemySpellLibrary.Apply(healer, "Wolf", "Healing", null);
        Assert.Equal("Cleave", healer.Spells[0].SpellName);      // its Warrior move first (Phase 8D)
        Assert.Equal("Self Heal", healer.Spells[1].SpellName);   // then the Healing prefix
        Assert.Contains(healer.Spells, s => s.SpellName == "Rend");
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
