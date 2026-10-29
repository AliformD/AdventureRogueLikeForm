using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 2C: spell bonuses that depend on the target (Shatter),
/// chance-based CC, Haunt growing with other DoTs, and Doom's big hit.
/// </summary>
public class Phase2CSpellTrickTests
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
        ClassType = "Mage",
        Level = 10,
        Hp = 100,
        MaxHp = 100,
        Mana = 50,
        MaxMana = 100,
        Speed = 100,
    };

    private static Enemy MakeEnemy()
        => new Enemy("Test Warrior", "Warrior", "Beast", 200, 20, 10, 10, false);

    private static Spell MakeIceLance(float bonusCritDamage = 50, int? freezeChance = null) => new Spell
    {
        SpellName = "Ice Lance",
        SpellType = "Damage",
        SpellRange = "Ranged",
        School = SpellSchool.Frost,
        Damage = 40,
        CanSpellMiss = false,
        CrowdControlEffect = freezeChance.HasValue ? "Frozen" : null!,
        CrowdControlDuration = freezeChance.HasValue ? 2 : null,
        CrowdControlChance = freezeChance,
        Bonuses = new List<SpellBonusData>
        {
            new() { BonusType = "CritIfTargetHas", TargetStatus = "Freeze", Value = bonusCritDamage, Description = "Shatter" }
        }
    };

    private static CombatEngine StartFight(Character player, Enemy enemy, List<Spell> spells, Random? rng = null)
    {
        var engine = rng == null ? new CombatEngine() : new CombatEngine(rng);
        engine.StartCombat(player, enemy, spells);
        return engine;
    }

    private static void Freeze(CombatEngine engine)
        => engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Frozen", "cc", 0, 3, false), new List<LogEntry>());

    private static void Stun(CombatEngine engine)
        => engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Stun", "cc", 0, 5, false), new List<LogEntry>());

    private static bool LogHas(CombatActionResult result, string text)
        => result.Log.Any(e => e.Text.Contains(text));

    // ── Target status matching ──────────────────────────────────────

    [Fact]
    public void TargetHasStatus_MatchesCcFamilyAndEffectName()
    {
        var effects = new List<ActiveEffect>
        {
            new("Frozen", "cc", 0, 2, false),
            new("Flameshock DoT", "dot", 5, 3, false),
        };

        Assert.True(CombatEngine.TargetHasStatus(effects, "Freeze"));       // CC family
        Assert.True(CombatEngine.TargetHasStatus(effects, "Flameshock"));   // part of a name
        Assert.False(CombatEngine.TargetHasStatus(effects, "Immolate"));
    }

    // ── Shatter ─────────────────────────────────────────────────────

    [Fact]
    public void IceLance_OnFrozenTarget_AlwaysCrits()
    {
        // 0.99 means a normal crit roll would fail.
        var engine = StartFight(MakePlayer(), MakeEnemy(), new List<Spell> { MakeIceLance() }, new FixedRandom(0.99));
        Freeze(engine);

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(LogHas(result, "Shatter: guaranteed critical strike"));
        Assert.True(LogHas(result, "CRITICAL"));
    }

    [Fact]
    public void IceLance_OnNormalTarget_DoesNotShatter()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy(), new List<Spell> { MakeIceLance() }, new FixedRandom(0.99));
        Stun(engine);   // a stun is not a freeze; it also stops the enemy's own crit showing up in the log

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.False(LogHas(result, "Shatter"));
        Assert.False(LogHas(result, "CRITICAL"));
    }

    [Fact]
    public void Shatter_BonusCritDamage_HitsHarder()
    {
        var plain = StartFight(MakePlayer(), MakeEnemy(), new List<Spell> { MakeIceLance(bonusCritDamage: 0) }, new FixedRandom(0.99));
        Freeze(plain);
        plain.ExecuteRound(PlayerAction.Cast(0));

        var shatter = StartFight(MakePlayer(), MakeEnemy(), new List<Spell> { MakeIceLance(bonusCritDamage: 50) }, new FixedRandom(0.99));
        Freeze(shatter);
        shatter.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(shatter.EnemyCurrentHP < plain.EnemyCurrentHP);
    }

    // ── Chance-based CC ─────────────────────────────────────────────

    [Fact]
    public void ChanceCc_LandsOnlyWhenTheRollSucceeds()
    {
        var miss = StartFight(MakePlayer(), MakeEnemy(), new List<Spell> { MakeIceLance(freezeChance: 20) }, new FixedRandom(0.99));
        miss.ExecuteRound(PlayerAction.Cast(0));
        Assert.DoesNotContain(miss.EnemyEffects, e => e.Name == "Frozen");

        var hit = StartFight(MakePlayer(), MakeEnemy(), new List<Spell> { MakeIceLance(freezeChance: 20) }, new FixedRandom(0.0));
        hit.ExecuteRound(PlayerAction.Cast(0));
        Assert.Contains(hit.EnemyEffects, e => e.Name == "Frozen");
    }

    // ── Haunt ───────────────────────────────────────────────────────

    [Fact]
    public void Haunt_DealsMoreForEachOtherDot()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy(), new List<Spell>(), new FixedRandom(0.99));
        Stun(engine);
        engine.EnemyEffects.Add(new ActiveEffect("Haunt DoT", "dot", 10, 3, false) { BonusPerOtherDotPercent = 50 });
        engine.EnemyEffects.Add(new ActiveEffect("Test DoT A", "dot", 1, 3, false));
        engine.EnemyEffects.Add(new ActiveEffect("Test DoT B", "dot", 1, 3, false));

        var result = engine.ExecuteRound(PlayerAction.Wait());

        // DoT variance rolls its lowest (-2): Haunt 10-2 = 8, ×2 (two other DoTs) = 16. The others deal 1 each.
        Assert.Equal(200 - 16 - 1 - 1, engine.EnemyCurrentHP);
        Assert.True(LogHas(result, "+100% from 2 other DoTs"));
    }

    // ── Doom ────────────────────────────────────────────────────────

    [Fact]
    public void Doom_DoesNothingUntilItsLastTick_ThenHitsHard()
    {
        var engine = StartFight(MakePlayer(), MakeEnemy(), new List<Spell>());
        Stun(engine);
        engine.EnemyEffects.Add(new ActiveEffect("Doom DoT", "dot", 10, 3, false) { BurstDamage = 60 });

        var first = engine.ExecuteRound(PlayerAction.Wait());
        Assert.Equal(200, engine.EnemyCurrentHP);
        Assert.True(LogHas(first, "strikes Test Warrior in 2 rounds"));

        engine.ExecuteRound(PlayerAction.Wait());
        Assert.Equal(200, engine.EnemyCurrentHP);

        engine.ExecuteRound(PlayerAction.Wait());
        Assert.Equal(140, engine.EnemyCurrentHP);
        Assert.DoesNotContain(engine.EnemyEffects, e => e.Name == "Doom DoT");
    }

    [Fact]
    public void DoomSpell_SetsBurstFromTickDamageAndDuration()
    {
        var doom = new Spell
        {
            SpellName = "Doom",
            SpellType = "Damage",
            SpellRange = "Ranged",
            School = SpellSchool.Shadow,
            CanSpellMiss = false,
            IsDamageOverTime = true,
            DotDamage = 10,
            DotDamageDuration = 4,
            DotBurstsAtEnd = true,
            DotBurstMultiplier = 1.5f,
        };
        var engine = StartFight(MakePlayer(), MakeEnemy(), new List<Spell> { doom });

        engine.ExecuteRound(PlayerAction.Cast(0));

        var dot = engine.EnemyEffects.Single(e => e.Name == "Doom DoT");
        Assert.Equal(60, dot.BurstDamage);   // 10 × 4 turns × 1.5
    }

    // ── Spell data ──────────────────────────────────────────────────

    [Fact]
    public void SpellData_HasTheNewTricks()
    {
        var spells = LoadSpells();

        var iceLance = spells.Single(s => s.SpellName == "Ice Lance");
        Assert.Contains(iceLance.Bonuses, b => b.BonusType == "CritIfTargetHas" && b.TargetStatus == "Freeze");
        Assert.Equal(20, iceLance.CrowdControlChance);

        var lavaBurst = spells.Single(s => s.SpellName == "Lava Burst");
        Assert.Contains(lavaBurst.Bonuses, b => b.TargetStatus == "Flameshock");

        Assert.Equal(50, spells.Single(s => s.SpellName == "Haunt").DotBonusPerOtherDotPercent);
        Assert.True(spells.Single(s => s.SpellName == "Doom").DotBurstsAtEnd);
    }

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
