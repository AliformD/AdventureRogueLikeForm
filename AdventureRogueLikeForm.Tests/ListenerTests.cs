using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Listeners;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

public class ListenerTests
{
    private static Character MakeCharacter(int leech = 0, int hp = 100, int maxHp = 100, int level = 10)
    {
        return new Character
        {
            Hp = hp,
            MaxHp = maxHp,
            Level = level,
            Leech = leech
        };
    }

    private static Enemy MakeEnemy(string name = "TestEnemy")
    {
        return new Enemy(name, "Warrior", "Beast", 200, 20, 10, 10, false);
    }

    private static Spell MakeSpell(
        string name = "TestSpell",
        int? damage = 50,
        bool isDot = false,
        int? dotDuration = null)
    {
        return new Spell
        {
            SpellName = name,
            Damage = damage,
            IsDamageOverTime = isDot,
            DotDamageDuration = dotDuration
        };
    }

    private static CombatEngine MakeEngine()
    {
        return new CombatEngine();
    }

    // ── LeechListener Tests ─────────────────────────────────────────

    [Fact]
    public void LeechListener_HealsOnDamageApplied()
    {
        var listener = new LeechListener();
        var caster = MakeCharacter(leech: 100, hp: 50, maxHp: 100, level: 10);
        var engine = MakeEngine();
        engine.StartCombat(caster, MakeEnemy(), new List<Spell> { MakeSpell() });

        var ctx = new ActionContext
        {
            Caster = caster,
            Target = MakeEnemy(),
            Spell = MakeSpell(),
            FinalDamage = 40,
            Engine = engine
        };

        var evt = new CombatEvent
        {
            Type = CombatEventType.DamageApplied,
            Context = ctx,
            Amount = 40
        };

        int hpBefore = caster.Hp;
        listener.OnEvent(CombatEventType.DamageApplied, evt);

        Assert.True(caster.Hp > hpBefore, "Leech should have healed the caster");
    }

    [Fact]
    public void LeechListener_DoesNothingWithZeroLeech()
    {
        var listener = new LeechListener();
        var caster = MakeCharacter(leech: 0, hp: 50, maxHp: 100);
        var engine = MakeEngine();
        engine.StartCombat(caster, MakeEnemy(), new List<Spell> { MakeSpell() });

        var ctx = new ActionContext
        {
            Caster = caster,
            Target = MakeEnemy(),
            Spell = MakeSpell(),
            FinalDamage = 40,
            Engine = engine
        };

        var evt = new CombatEvent
        {
            Type = CombatEventType.DamageApplied,
            Context = ctx,
            Amount = 40
        };

        listener.OnEvent(CombatEventType.DamageApplied, evt);

        Assert.Equal(50, caster.Hp);
    }

    [Fact]
    public void LeechListener_IgnoresNonDamageAppliedEvents()
    {
        var listener = new LeechListener();
        var caster = MakeCharacter(leech: 100, hp: 50, maxHp: 100);
        var engine = MakeEngine();
        engine.StartCombat(caster, MakeEnemy(), new List<Spell> { MakeSpell() });

        var ctx = new ActionContext
        {
            Caster = caster,
            Target = MakeEnemy(),
            Spell = MakeSpell(),
            FinalDamage = 40,
            Engine = engine
        };

        var evt = new CombatEvent
        {
            Type = CombatEventType.SpellHit,
            Context = ctx
        };

        listener.OnEvent(CombatEventType.SpellHit, evt);

        Assert.Equal(50, caster.Hp);
    }

    // ── DotApplicationListener Tests ────────────────────────────────

    [Fact]
    public void DotApplicationListener_AppliesDotOnSpellCastCompleted()
    {
        var listener = new DotApplicationListener();
        var engine = MakeEngine();
        var enemy = MakeEnemy();
        var caster = MakeCharacter();
        var dotSpell = MakeSpell(name: "Immolate", damage: 60, isDot: true, dotDuration: 3);

        engine.StartCombat(caster, enemy, new List<Spell> { dotSpell });

        var ctx = new ActionContext
        {
            Caster = caster,
            Target = enemy,
            Spell = dotSpell,
            IsHit = true,
            Engine = engine
        };

        var evt = new CombatEvent
        {
            Type = CombatEventType.SpellCastCompleted,
            Context = ctx,
            Spell = dotSpell
        };

        listener.OnEvent(CombatEventType.SpellCastCompleted, evt);

        Assert.Single(engine.EnemyEffects);
        Assert.Equal("dot", engine.EnemyEffects[0].Type);
        Assert.Contains("Immolate", engine.EnemyEffects[0].Name);
    }

    [Fact]
    public void DotApplicationListener_DoesNothingOnMiss()
    {
        var listener = new DotApplicationListener();
        var engine = MakeEngine();
        var caster = MakeCharacter();
        var enemy = MakeEnemy();
        var dotSpell = MakeSpell(isDot: true, dotDuration: 3);

        engine.StartCombat(caster, enemy, new List<Spell> { dotSpell });

        var ctx = new ActionContext
        {
            Caster = caster,
            Target = enemy,
            Spell = dotSpell,
            IsHit = false,
            Engine = engine
        };

        var evt = new CombatEvent
        {
            Type = CombatEventType.SpellCastCompleted,
            Context = ctx
        };

        listener.OnEvent(CombatEventType.SpellCastCompleted, evt);

        Assert.Empty(engine.EnemyEffects);
    }

    [Fact]
    public void DotApplicationListener_DoesNothingForNonDotSpell()
    {
        var listener = new DotApplicationListener();
        var engine = MakeEngine();
        var caster = MakeCharacter();
        var enemy = MakeEnemy();
        var normalSpell = MakeSpell(isDot: false);

        engine.StartCombat(caster, enemy, new List<Spell> { normalSpell });

        var ctx = new ActionContext
        {
            Caster = caster,
            Target = enemy,
            Spell = normalSpell,
            IsHit = true,
            Engine = engine
        };

        var evt = new CombatEvent
        {
            Type = CombatEventType.SpellCastCompleted,
            Context = ctx
        };

        listener.OnEvent(CombatEventType.SpellCastCompleted, evt);

        Assert.Empty(engine.EnemyEffects);
    }

    // ── GuaranteedCritListener Tests ────────────────────────────────

    [Fact]
    public void GuaranteedCritListener_SetsCritGuaranteedWhenTargetHasMatchingDot()
    {
        var listener = new GuaranteedCritListener();
        var engine = MakeEngine();
        var caster = MakeCharacter();
        var enemy = MakeEnemy();
        var spell = MakeSpell(name: "Flame Shock");

        engine.StartCombat(caster, enemy, new List<Spell> { spell });

        // Add a matching DoT to enemy
        engine.EnemyEffects.Add(new ActiveEffect("Flame Shock DoT", "dot", 10, 3, false));

        var ctx = new ActionContext
        {
            Caster = caster,
            Target = enemy,
            Spell = spell,
            Engine = engine
        };

        var evt = new CombatEvent
        {
            Type = CombatEventType.BeforeCritRoll,
            Context = ctx
        };

        listener.OnEvent(CombatEventType.BeforeCritRoll, evt);

        Assert.True(ctx.CritGuaranteed);
    }

    [Fact]
    public void GuaranteedCritListener_DoesNotSetCritWithoutMatchingDot()
    {
        var listener = new GuaranteedCritListener();
        var engine = MakeEngine();
        var caster = MakeCharacter();
        var enemy = MakeEnemy();
        var spell = MakeSpell(name: "Lava Burst");

        engine.StartCombat(caster, enemy, new List<Spell> { spell });

        // Add a non-matching DoT
        engine.EnemyEffects.Add(new ActiveEffect("Corruption DoT", "dot", 10, 3, false));

        var ctx = new ActionContext
        {
            Caster = caster,
            Target = enemy,
            Spell = spell,
            Engine = engine
        };

        var evt = new CombatEvent
        {
            Type = CombatEventType.BeforeCritRoll,
            Context = ctx
        };

        listener.OnEvent(CombatEventType.BeforeCritRoll, evt);

        Assert.False(ctx.CritGuaranteed);
    }

    // ── SelfCastListener Tests ───────────────────────────────────────

    [Fact]
    public void SelfCastListener_SetsCanMissFalseForSelfCastSpell()
    {
        var listener = new SelfCastListener();
        var engine = MakeEngine();
        var caster = MakeCharacter();
        var enemy = MakeEnemy();
        var selfSpell = new Spell { SpellName = "Second Wind", IsSelfCast = true };

        engine.StartCombat(caster, enemy, new List<Spell> { selfSpell });

        var ctx = new ActionContext
        {
            Caster = caster,
            Target = enemy,
            Spell = selfSpell,
            CanMiss = true,
            Engine = engine
        };

        var evt = new CombatEvent
        {
            Type = CombatEventType.BeforeHitRoll,
            Context = ctx
        };

        listener.OnEvent(CombatEventType.BeforeHitRoll, evt);

        Assert.False(ctx.CanMiss);
    }

    [Fact]
    public void SelfCastListener_DoesNotAffectNonSelfCastSpell()
    {
        var listener = new SelfCastListener();
        var engine = MakeEngine();
        var caster = MakeCharacter();
        var enemy = MakeEnemy();
        var normalSpell = new Spell { SpellName = "Fireball", IsSelfCast = false };

        engine.StartCombat(caster, enemy, new List<Spell> { normalSpell });

        var ctx = new ActionContext
        {
            Caster = caster,
            Target = enemy,
            Spell = normalSpell,
            CanMiss = true,
            Engine = engine
        };

        var evt = new CombatEvent
        {
            Type = CombatEventType.BeforeHitRoll,
            Context = ctx
        };

        listener.OnEvent(CombatEventType.BeforeHitRoll, evt);

        Assert.True(ctx.CanMiss);
    }

    [Fact]
    public void SelfCastListener_IgnoresNonBeforeHitRollEvents()
    {
        var listener = new SelfCastListener();
        var engine = MakeEngine();
        var caster = MakeCharacter();
        var enemy = MakeEnemy();
        var selfSpell = new Spell { SpellName = "Battle Shout", IsSelfCast = true };

        engine.StartCombat(caster, enemy, new List<Spell> { selfSpell });

        var ctx = new ActionContext
        {
            Caster = caster,
            Target = enemy,
            Spell = selfSpell,
            CanMiss = true,
            Engine = engine
        };

        var evt = new CombatEvent
        {
            Type = CombatEventType.SpellCastStarted,
            Context = ctx
        };

        listener.OnEvent(CombatEventType.SpellCastStarted, evt);

        // CanMiss should be unchanged — wrong event type
        Assert.True(ctx.CanMiss);
    }

    [Fact]
    public void GuaranteedCritListener_IgnoresNonBeforeCritRollEvents()
    {
        var listener = new GuaranteedCritListener();
        var engine = MakeEngine();
        var caster = MakeCharacter();
        var enemy = MakeEnemy();
        var spell = MakeSpell(name: "Flame Shock");

        engine.StartCombat(caster, enemy, new List<Spell> { spell });
        engine.EnemyEffects.Add(new ActiveEffect("Flame Shock DoT", "dot", 10, 3, false));

        var ctx = new ActionContext
        {
            Caster = caster,
            Target = enemy,
            Spell = spell,
            Engine = engine
        };

        var evt = new CombatEvent
        {
            Type = CombatEventType.SpellHit,
            Context = ctx
        };

        listener.OnEvent(CombatEventType.SpellHit, evt);

        Assert.False(ctx.CritGuaranteed);
    }
}
