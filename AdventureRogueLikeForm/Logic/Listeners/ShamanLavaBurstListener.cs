using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Lava Burst listener:
    /// - BeforeDamageCalculated: consumes Lava Surge stacks for +15% damage per stack
    /// - SpellCastCompleted: tracks consecutive casts; 2nd consecutive guarantees Echo
    /// </summary>
    public class ShamanLavaBurstListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Lava Burst", StringComparison.OrdinalIgnoreCase))
                return;

            if (eventType == CombatEventType.BeforeDamageCalculated)
                HandleDamageBonus(ctx);
            else if (eventType == CombatEventType.SpellCastCompleted)
                HandleConsecutiveEcho(ctx);
        }

        private void HandleDamageBonus(ActionContext ctx)
        {
            var lavaSurge = ctx.Engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Lava Surge", StringComparison.OrdinalIgnoreCase));

            if (lavaSurge == null) return;

            double bonus = 0.15 * lavaSurge.StackCount;
            ctx.FinalDamage = (int)(ctx.FinalDamage * (1.0 + bonus));
            ctx.Log.Add(new LogEntry(
                $"     → Lava Surge consumed ({lavaSurge.StackCount}x): +{bonus:P0} damage!",
                LogLevel.Damage));
            ctx.Engine.PlayerEffects.Remove(lavaSurge);
        }

        private void HandleConsecutiveEcho(ActionContext ctx)
        {
            if (!ctx.IsHit || ctx.FinalDamage <= 0) return;

            int streak = ctx.Engine.PlayerMemory.GetSpellStreak(ctx.Spell.GetStableKey());
            if (streak >= 2)
            {
                ctx.Log.Add(new LogEntry(
                    "     → Consecutive Lava Burst — guaranteed Echo!", LogLevel.System));
                ShamanEchoHelper.TryEcho(ctx.Engine, ctx.FinalDamage, "Lava Burst", ctx.Log, guaranteed: true);
            }
        }
    }
}
