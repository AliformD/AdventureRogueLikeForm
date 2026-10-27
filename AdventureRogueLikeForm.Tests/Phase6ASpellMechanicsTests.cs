using AdventureRogueLikeForm.Logic;
using Newtonsoft.Json;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for the spell pieces added in Phase 6A: shields, damage-taken buffs, percent heals,
/// resource restore, cooldown reset, dispel, and school-specific damage buffs.
/// </summary>
public class Phase6ASpellMechanicsTests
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
        Name = "Hero", ClassType = "Mage", Level = 10,
        Hp = 100, MaxHp = 200, Mana = 50, MaxMana = 100, Speed = 100,
    };

    private static Enemy MakeEnemy() => new("Dummy", "Warrior", "Beast", 1000, 30, 0, 10, false);

    private static CombatEngine StartFight(params Spell[] spells)
    {
        var engine = new CombatEngine(new FixedRandom(0.99));
        engine.StartCombat(MakePlayer(), MakeEnemy(), spells.ToList());
        return engine;
    }

    private static Spell SelfSpell(string name, Action<Spell> setup)
    {
        var spell = new Spell { SpellName = name, SpellType = "Buff", SpellRange = "Ranged", IsSelfCast = true };
        setup(spell);
        return spell;
    }

    private static Spell FromFile(string cls, string name)
    {
        var spells = JsonConvert.DeserializeObject<List<Spell>>(File.ReadAllText(FindDataFile("spells.json")))!;
        return spells.First(s => s.SpellClass == cls && s.SpellName == name);
    }

    [Fact]
    public void Shield_AbsorbsEnemyDamage_ThenBreaks()
    {
        var shield = SelfSpell("Barrier", s => { s.SpellIsBuff = true; s.BuffDuration = 5; s.AbsorbAmount = 10_000; });
        var engine = StartFight(shield);
        engine.ExecuteRound(PlayerAction.Cast(0));
        int hpBefore = engine.Player.Hp;

        engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(engine.Player.Hp >= hpBefore);  // everything soaked (Wait may heal a little)
        Assert.True(engine.PlayerEffects.Single(e => e.Name == "Barrier").AbsorbRemaining < 10_000);
    }

    [Fact]
    public void SmallShield_SoaksPartOfTheHit_AndIsRemoved()
    {
        var engine = StartFight();
        engine.PlayerEffects.Add(new ActiveEffect("Barrier", "buff", 0, 5, true) { AbsorbRemaining = 5 });
        var log = new List<LogEntry>();

        int through = engine.AbsorbPlayerDamage(12, log);

        Assert.Equal(7, through);
        Assert.DoesNotContain(engine.PlayerEffects, e => e.Name == "Barrier");
    }

    [Fact]
    public void ShieldSize_IsBasePlusPercentOfMaxHpAndMana()
    {
        var shield = SelfSpell("Barrier", s =>
        {
            s.SpellIsBuff = true; s.BuffDuration = 4;
            s.AbsorbAmount = 10; s.AbsorbPercentMaxHp = 50; s.AbsorbPercentMaxMana = 20;
        });
        var engine = StartFight(shield);

        engine.ExecuteRound(PlayerAction.Cast(0));

        // 10 + 50% of 200 HP + 20% of 100 mana, then the enemy's hit this round chipped some off.
        var fx = engine.PlayerEffects.SingleOrDefault(e => e.Name == "Barrier");
        Assert.NotNull(fx);
        Assert.InRange(fx!.AbsorbRemaining, 1, 130);
    }

    [Fact]
    public void DamageTakenBuff_Of100Percent_PreventsAllEnemyAttackDamage()
    {
        var protect = SelfSpell("Protection", s => { s.SpellIsBuff = true; s.BuffDuration = 5; s.BuffDamageTakenPercent = -100; });
        var engine = StartFight(protect);
        engine.ExecuteRound(PlayerAction.Cast(0));
        int hp = engine.Player.Hp;

        engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(engine.Player.Hp >= hp);  // no damage got through (Wait may heal a little)
    }

    [Fact]
    public void PercentHeal_RestoresPartOfMaxHp()
    {
        var heal = SelfSpell("Snack", s => { s.SpellType = "Heal"; s.HealPercentMaxHp = 30; });
        var engine = StartFight(heal);
        engine.Player.Hp = 20;

        engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(engine.Player.Hp > 20, "should heal 30% of 200 = 60, more than the enemy hit takes");
    }

    [Fact]
    public void RestoreResource_GivesBackManaWithoutPassingMax()
    {
        var restore = SelfSpell("Circle", s => s.RestoreResourcePercent = 30);
        var engine = StartFight(restore);
        engine.Player.Mana = 50;

        engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.InRange(engine.Player.Mana, 80, 100);   // +30, plus a little regen
    }

    [Fact]
    public void ResetsCooldowns_ClearsOtherSpells()
    {
        var reset = SelfSpell("Snap", s => { s.ResetsCooldowns = true; s.Cooldown = 10; });
        var bolt = new Spell { SpellName = "Bolt", SpellType = "Damage", SpellRange = "Ranged", Damage = 10, Cooldown = 5 };
        var engine = StartFight(bolt, reset);
        engine.ExecuteRound(PlayerAction.Cast(0));
        Assert.True(engine.SpellCooldowns[0] > 0);

        engine.ExecuteRound(PlayerAction.Cast(1));

        Assert.Equal(0, engine.SpellCooldowns[0]);
        Assert.True(engine.SpellCooldowns[1] > 0);
    }

    [Fact]
    public void Dispel_RemovesEnemyBuffs()
    {
        var dispel = new Spell { SpellName = "Steal", SpellType = "Utility", SpellRange = "Ranged", Damage = 1, DispelsEnemyBuffs = 1, CanSpellMiss = false };
        var engine = StartFight(dispel);
        engine.EnemyEffects.Add(new ActiveEffect("Warcry", "buff", 10, 5, true));
        engine.EnemyEffects.Add(new ActiveEffect("Rage", "buff", 10, 5, true));

        engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.Single(engine.EnemyEffects.Where(e => e.IsBuff));
    }

    [Fact]
    public void SchoolBuff_RaisesOnlyThatSchool()
    {
        int Dealt(SpellSchool buffSchool, SpellSchool spellSchool)
        {
            var bolt = new Spell { SpellName = "Bolt", SpellType = "Damage", SpellRange = "Ranged", School = spellSchool, Damage = 100, CanSpellMiss = false };
            var engine = StartFight(bolt);
            engine.PlayerEffects.Add(new ActiveEffect("Focus", "buff", 50, 5, true) { BuffSchool = buffSchool });
            engine.ExecuteRound(PlayerAction.Cast(0));
            return 1000 - engine.EnemyCurrentHP;
        }

        Assert.True(Dealt(SpellSchool.Fire, SpellSchool.Fire) > Dealt(SpellSchool.Frost, SpellSchool.Fire));
    }

    [Fact]
    public void AllDamageBuff_RaisesEverySchool()
    {
        int Dealt(bool buffed)
        {
            var bolt = new Spell { SpellName = "Bolt", SpellType = "Damage", SpellRange = "Ranged", School = SpellSchool.Arcane, Damage = 100, CanSpellMiss = false };
            var engine = StartFight(bolt);
            if (buffed) engine.PlayerEffects.Add(new ActiveEffect("Echo", "buff", 50, 5, true) { BuffAllDamage = true });
            engine.ExecuteRound(PlayerAction.Cast(0));
            return 1000 - engine.EnemyCurrentHP;
        }

        Assert.True(Dealt(true) > Dealt(false));
    }

    [Fact]
    public void ABuffWithNoSchool_StillRaisesPhysicalDamageOnly()
    {
        // Weapon attacks (melee, or Physical school shots) count as physical; magic does not.
        int Dealt(string range, SpellSchool school, bool buffed)
        {
            var hit = new Spell { SpellName = "Hit", SpellType = "Damage", SpellRange = range, School = school, Damage = 100, CanSpellMiss = false };
            var engine = StartFight(hit);
            if (buffed) engine.PlayerEffects.Add(new ActiveEffect("Blades", "buff", 50, 5, true));
            engine.ExecuteRound(PlayerAction.Cast(0));
            return 1000 - engine.EnemyCurrentHP;
        }

        Assert.True(Dealt("Melee", SpellSchool.Physical, buffed: true) > Dealt("Melee", SpellSchool.Physical, buffed: false));
        Assert.True(Dealt("Ranged", SpellSchool.Physical, buffed: true) > Dealt("Ranged", SpellSchool.Physical, buffed: false));
        Assert.Equal(Dealt("Ranged", SpellSchool.Fire, buffed: false), Dealt("Ranged", SpellSchool.Fire, buffed: true));
    }

    [Fact]
    public void CasterHasStatus_ConditionNeedsTheBuffOnTheCaster()
    {
        var engine = StartFight();
        var stomp = FromFile("Hunter", "Beast Stomp");
        Assert.False(engine.AreConditionsMet(stomp, true));

        engine.PlayerEffects.Add(new ActiveEffect("Summon Beast", "buff", 0, 5, true));

        Assert.True(engine.AreConditionsMet(stomp, true));
    }

    [Fact]
    public void RangedWeaponShots_CountAsPhysical_ForDisarm()
    {
        int Dealt(bool disarmed)
        {
            var shot = new Spell { SpellName = "Shot", SpellType = "Damage", SpellRange = "Ranged", School = SpellSchool.Physical, Damage = 100, CanSpellMiss = false };
            var engine = StartFight(shot);
            if (disarmed) engine.PlayerEffects.Add(new ActiveEffect("Disarm", "cc", 0, 3, false));
            engine.ExecuteRound(PlayerAction.Cast(0));
            return 1000 - engine.EnemyCurrentHP;
        }

        Assert.True(Dealt(true) < Dealt(false));
    }

    [Fact]
    public void SelfDamage_CostsHp_ButNeverKills()
    {
        var tap = SelfSpell("Tap", s => { s.SelfDamagePercentMaxHp = 25; s.RestoreResourcePercent = 35; });
        var engine = StartFight(tap);
        engine.Player.Hp = 100;
        engine.Player.Mana = 10;

        engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.InRange(engine.Player.Mana, 40, 60);   // +35 of 100
        Assert.True(engine.Player.Hp >= 1);
    }

    [Fact]
    public void SelfDamage_LeavesAtLeastOneHp()
    {
        var tap = SelfSpell("Tap", s => s.SelfDamagePercentMaxHp = 90);
        var engine = StartFight(tap);
        engine.Player.Hp = 5;
        // Stun the enemy so only the spell's own self-damage is tested.
        engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Stun", "cc", 0, 2, false), new List<LogEntry>());

        engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(engine.Player.Hp >= 1);
    }

    [Fact]
    public void ExtendsDots_AddsTurnsToDamageOverTime()
    {
        var drain = new Spell { SpellName = "Drain Soul", SpellType = "Damage", SpellRange = "Ranged", Damage = 5, ExtendsDotsByTurns = 2, CanSpellMiss = false };
        var engine = StartFight(drain);
        engine.EnemyEffects.Add(new ActiveEffect("Corruption DoT", "dot", 1, 3, false));

        engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(engine.EnemyEffects.Single(e => e.Name == "Corruption DoT").TurnsLeft >= 4);   // 3 + 2, minus one tick
    }

    [Fact]
    public void DrainEnemyResource_LowersTheEnemysPool()
    {
        var drain = new Spell { SpellName = "Drain Mana", SpellType = "Utility", SpellRange = "Ranged", Damage = 1, DrainsEnemyResource = 40, CanSpellMiss = false };
        var engine = StartFight(drain);

        engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(engine.EnemyCurrentResource <= 60 + 20);   // 100 - 40, plus one turn of regen
        Assert.True(engine.EnemyCurrentResource < 100);
    }

    [Fact]
    public void WeakeningCurse_MakesTheEnemyHitSofter()
    {
        int DamageTaken(bool cursed)
        {
            var engine = StartFight();
            if (cursed)
                engine.EnemyEffects.Add(new ActiveEffect("Weakness", "debuff", 0, 5, false) { DamageDealtModPercent = -50 });
            int before = engine.Player.Hp;
            engine.ExecuteRound(PlayerAction.Wait());
            return before - engine.Player.Hp;
        }

        Assert.True(DamageTaken(true) < DamageTaken(false));
    }

    // ── The finished Mage spells ────────────────────────────────────

    [Fact]
    public void ManaShield_IsARealShield()
    {
        var mana = FromFile("Mage", "Mana Shield");

        Assert.True(mana.SpellIsBuff);
        Assert.Equal(50, mana.AbsorbPercentMaxMana);
    }

    [Fact]
    public void ArcaneProtection_PreventsDamage()
    {
        Assert.Equal(-100, FromFile("Mage", "Arcane Protection").BuffDamageTakenPercent);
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
