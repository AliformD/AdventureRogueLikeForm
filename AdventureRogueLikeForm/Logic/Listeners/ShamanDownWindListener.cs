using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Down Wind listener:
    /// Applies -25% haste debuff to the target for 10 turns.
    /// (The +20% haste self-buff is handled by the generic BuffApplicationListener.)
    /// </summary>
    public class ShamanDownWindListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Down Wind", StringComparison.OrdinalIgnoreCase))
                return;

            // Apply haste debuff to enemy
            var debuff = new ActiveEffect("Down Wind Slow", "debuff", 25, 10, false)
            {
                SkipNextTick = true,
                Description = "Down Wind — haste reduced by 25%."
            };
            ctx.Engine.ApplyOrRefreshEffect(ctx.Engine.EnemyEffects, debuff, ctx.Log);
            ctx.Log.Add(new LogEntry(
                $"     → {ctx.Target.Name} is slowed by Down Wind! (-25% haste, 10t)", LogLevel.CC));
        }
    }
}
