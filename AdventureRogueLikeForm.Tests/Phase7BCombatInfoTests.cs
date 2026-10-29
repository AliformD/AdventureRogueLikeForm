using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Tests for Phase 7B: the plain-words combat info (enemy details, effect and spell hover text, turn order).</summary>
public class Phase7BCombatInfoTests
{
    private static Enemy MakeEnemy() => new("Toxic Murloc Shaman", "Shaman", "Murloc", 120, 15, 8, 12, false) { Level = 4 };

    [Theory]
    [InlineData(-6, "Trivial")]
    [InlineData(-1, "Easy")]
    [InlineData(0, "Even")]
    [InlineData(2, "Hard")]
    [InlineData(3, "Very hard ☠")]
    public void DifficultyWord_FollowsClassicColours(int gap, string word)
        => Assert.Equal(word, CombatInfo.DifficultyWord(gap));

    [Fact]
    public void DescribeEnemy_ShowsLevelStatsAndAbilities()
    {
        var enemy = MakeEnemy();
        enemy.Resistances[SpellSchool.Nature] = 25;
        enemy.CcImmunities.Add(CcFamily.Fear);
        enemy.RegenPercent = 5;
        enemy.OnHitEffects.Add(new EnemyOnHitEffect { Name = "Poison", Chance = 30, Turns = 3 });
        enemy.Spells.Add(new Spell { SpellName = "Frost Bolt", Description = "Chills you." });

        var text = string.Join("\n", CombatInfo.DescribeEnemy(enemy, 90, 120, playerLevel: 3));

        Assert.Contains("Level 4", text);
        Assert.Contains("Hard for you", text);
        Assert.Contains("HP 90 / 120", text);
        Assert.Contains("Attack 15", text);
        Assert.Contains("Nature 25%", text);
        Assert.Contains("feared", text);
        Assert.Contains("Regenerates 5%", text);
        Assert.Contains("Poison", text);
        Assert.Contains("Frost Bolt: Chills you.", text);
        Assert.Contains("1 level above you", text);
    }

    [Fact]
    public void DescribeEnemy_WithNoSpells_SaysBasicAttacks()
    {
        var text = string.Join("\n", CombatInfo.DescribeEnemy(MakeEnemy(), 120, 120, 4));
        Assert.Contains("basic attacks only", text);
        Assert.DoesNotContain("above you", text);
    }

    [Fact]
    public void ExplainEffect_ExplainsCcAndNumbers()
    {
        var stun = new ActiveEffect("Stun", "cc", 0, 2, false);
        Assert.Contains("can't act", CombatInfo.ExplainEffect(stun));
        Assert.Contains("2 rounds left", CombatInfo.ExplainEffect(stun));

        var dot = new ActiveEffect("Corruption DoT", "dot", 7, 3, false) { School = SpellSchool.Shadow };
        Assert.Contains("Deals 7 Shadow damage", CombatInfo.ExplainEffect(dot));

        var shield = new ActiveEffect("Barrier", "buff", 0, 3, true) { AbsorbRemaining = 40, CritModPercent = 10 };
        string s = CombatInfo.ExplainEffect(shield);
        Assert.Contains("Absorbs the next 40 damage", s);
        Assert.Contains("+10% crit chance", s);
    }

    [Fact]
    public void ExplainEffect_NeverEmpty()
    {
        var odd = new ActiveEffect("Mystery", "buff", 0, 1, true);
        Assert.Contains("helpful", CombatInfo.ExplainEffect(odd));
    }

    [Fact]
    public void InternalEffects_AreHidden()
    {
        Assert.True(CombatInfo.IsHidden(new ActiveEffect("__EchoDepth", "system", 0, 999, false)));
        Assert.False(CombatInfo.IsHidden(new ActiveEffect("Stun", "cc", 0, 1, false)));
    }

    [Fact]
    public void DescribeSpell_ShowsCostCooldownAndDescription()
    {
        var bolt = new Spell { SpellName = "Lightning Bolt", School = SpellSchool.Nature, SpellRange = "Ranged", ManaCost = 10, Damage = 30, Description = "Zap." };
        string text = CombatInfo.DescribeSpell(bolt, "Mana");
        Assert.Contains("Cost 10 Mana", text);
        Assert.Contains("No cooldown", text);
        Assert.Contains("Base damage 30", text);
        Assert.Contains("Zap.", text);
    }

    [Fact]
    public void TurnOrder_SaysWhoGoesFirst()
    {
        var player = new Character { Name = "Hero", ClassType = "Warrior", Level = 4, Hp = 100, MaxHp = 100, Speed = 20 };
        var engine = new CombatEngine(new Random(1));
        engine.StartCombat(player, MakeEnemy(), new List<Spell>());
        Assert.Contains("YOU ACT FIRST", CombatInfo.DescribeTurnOrder(engine));

        player.Speed = 1;
        Assert.Contains("TOXIC MURLOC SHAMAN ACTS FIRST", CombatInfo.DescribeTurnOrder(engine));
    }

    [Fact]
    public void EveryRound_EndsWithAnHpSummary()
    {
        var player = new Character { Name = "Hero", ClassType = "Warrior", Level = 4, Hp = 1000, MaxHp = 1000, Speed = 20 };
        var enemy = new Enemy("Wolf", "Warrior", "Beast", 1000, 10, 0, 5, false) { Level = 4 };
        var engine = new CombatEngine(new Random(2));
        engine.StartCombat(player, enemy, new List<Spell>());
        var round = engine.ExecuteRound(PlayerAction.Wait());
        Assert.Contains(round.Log, e => e.Text.Contains("Round 1:") && e.Text.Contains("You 1000 →"));
    }
}
