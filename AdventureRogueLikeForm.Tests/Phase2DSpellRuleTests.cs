using AdventureRogueLikeForm.Logic;
using Newtonsoft.Json;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 2D: spell rules that used to be text only
/// (Conflagrate, Deep Freeze, Thrill of the Hunt, Charge, Ice Nova's Brittle).
/// </summary>
public class Phase2DSpellRuleTests
{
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
        ClassType = "Mage",
        Level = 10,
        Hp = 100,
        MaxHp = 100,
        Mana = 100,
        MaxMana = 100,
        Speed = 100,
    };

    private static Enemy MakeEnemy() => new("Test Warrior", "Warrior", "Beast", 500, 20, 10, 10, false);

    private static CombatEngine StartFight(params Spell[] spells)
    {
        var engine = new CombatEngine(new FixedRandom(0.99));
        engine.StartCombat(MakePlayer(), MakeEnemy(), spells.ToList());
        return engine;
    }

    private static Spell WithCondition(string type, string description = "", float value = 0) => new()
    {
        SpellName = "Test",
        Conditions = new List<SpellConditionData>
        {
            new() { ConditionType = type, Description = description, Value = value }
        }
    };

    private static Spell FromFile(string name)
    {
        var spells = JsonConvert.DeserializeObject<List<Spell>>(File.ReadAllText(FindDataFile("spells.json")))!;
        return spells.First(s => s.SpellName == name);
    }

    // ── Conditions ──────────────────────────────────────────────────

    [Fact]
    public void Conflagrate_NeedsImmolateOnTheTarget()
    {
        var engine = StartFight();
        var conflagrate = FromFile("Conflagrate");

        Assert.False(engine.AreConditionsMet(conflagrate, true));

        engine.EnemyEffects.Add(new ActiveEffect("Immolate DoT", "dot", 6, 3, false));
        Assert.True(engine.AreConditionsMet(conflagrate, true));
    }

    [Fact]
    public void DeepFreeze_NeedsASlowOrBrittle()
    {
        var engine = StartFight();
        var deepFreeze = FromFile("Deep Freeze");
        Assert.False(engine.AreConditionsMet(deepFreeze, true));

        engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Snare", "cc", 0, 2, false), new List<LogEntry>());
        Assert.True(engine.AreConditionsMet(deepFreeze, true));
    }

    [Fact]
    public void DeepFreeze_WorksOnBrittleToo()
    {
        var engine = StartFight();
        engine.EnemyEffects.Add(new ActiveEffect("Brittle", "debuff", 25, 3, false));

        Assert.True(engine.AreConditionsMet(FromFile("Deep Freeze"), true));
    }

    [Fact]
    public void ThrillOfTheHunt_NeedsACritLastTurn()
    {
        var engine = StartFight();
        var thrill = FromFile("Thrill of the Hunt");
        Assert.False(engine.AreConditionsMet(thrill, true));

        engine.PlayerMemory.CritThisTurn = true;
        engine.PlayerMemory.StartTurn();   // end of the round: "this turn" becomes "last turn"
        Assert.True(engine.AreConditionsMet(thrill, true));

        engine.PlayerMemory.StartTurn();   // a round with no crit
        Assert.False(engine.AreConditionsMet(thrill, true));
    }

    [Fact]
    public void Charge_NeedsAChannelingEnemyOrAControlledCaster()
    {
        var engine = StartFight();
        var charge = FromFile("Charge");
        Assert.False(engine.AreConditionsMet(charge, true));

        engine.PlayerEffects.Add(new ActiveEffect("Stun", "cc", 0, 2, false));
        Assert.True(engine.AreConditionsMet(charge, true));
    }

    [Fact]
    public void ManaAbovePercent_ComparesAgainstMaxMana()
    {
        var engine = StartFight();
        var spell = WithCondition("CasterManaAbovePercent", value: 85);
        Assert.True(engine.AreConditionsMet(spell, true));

        engine.Player.Mana = 80;
        Assert.False(engine.AreConditionsMet(spell, true));
    }

    // ── Brittle ─────────────────────────────────────────────────────

    private static int DamageDealt(SpellSchool school, bool brittle)
    {
        var bolt = new Spell
        {
            SpellName = "Bolt", SpellType = "Damage", SpellRange = "Ranged",
            School = school, Damage = 40, CanSpellMiss = false,
        };
        var engine = StartFight(bolt);
        if (brittle)
            engine.EnemyEffects.Add(new ActiveEffect("Brittle", "debuff", 25, 3, false) { OnlySchool = SpellSchool.Frost });
        engine.ExecuteRound(PlayerAction.Cast(0));
        return 500 - engine.EnemyCurrentHP;
    }

    [Fact]
    public void Brittle_RaisesFrostDamage_ButNotFire()
    {
        Assert.True(DamageDealt(SpellSchool.Frost, brittle: true) > DamageDealt(SpellSchool.Frost, brittle: false));
        Assert.Equal(DamageDealt(SpellSchool.Fire, brittle: false), DamageDealt(SpellSchool.Fire, brittle: true));
    }

    [Fact]
    public void IceNova_HasARealSlowAndBrittle()
    {
        var iceNova = FromFile("Ice Nova");

        Assert.Equal("Slow", iceNova.CrowdControlEffect);
        Assert.Equal(80, iceNova.CrowdControlChance);
        Assert.Equal(SpellSchool.Frost, iceNova.DebuffSchool);
        Assert.Equal(25, iceNova.DebuffMagnitude);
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
