using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Found while moving the rules into AdventureRogueLike.Core: a spell listener that adds an effect
/// while a DoT is ticking (Earthquake's knockdown, Soothing Mist's Chi) crashed the round with
/// "Collection was modified". Ticks now loop over a copy of the effect list.
/// </summary>
public class TickListChangeTests
{
    /// <summary>Adds a knockdown to the enemy every time a DoT ticks, like Earthquake does 30% of the time.</summary>
    private sealed class AddsEffectOnTick : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.BeforeEffectTick || evt.SourceEngine == null) return;
            var engine = evt.SourceEngine;
            engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Knockdown", "cc", 0, 1, false), new List<LogEntry>());
        }
    }

    [Fact]
    public void ListenerAddingAnEffectDuringATick_DoesNotCrash()
    {
        var player = new Character { Name = "Hero", ClassType = "Shaman", Level = 10, Hp = 5000, MaxHp = 5000, Mana = 100, MaxMana = 100, Speed = 20 };
        var engine = new CombatEngine(new Random(3));
        engine.StartCombat(player, new Enemy("Test Wolf", "Warrior", "Beast", 100000, 1, 0, 10, false), new List<Spell>());
        engine.RegisterListener(new AddsEffectOnTick());
        engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Earthquake DoT", "dot", 20, 3, false), new List<LogEntry>());

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.Contains(result.Log, l => l.Text.Contains("Earthquake DoT"));
        Assert.Contains(engine.EnemyEffects, e => e.Name == "Knockdown");
    }
}
