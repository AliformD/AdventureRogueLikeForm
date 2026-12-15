using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Frost Shock listener:
    /// - 25% chance to strip one enemy buff
    /// - Applies Frosted debuff (-30% haste, 2 turns)
    /// - 20% chance to also apply Frozen (stun, random 2-5 turns)
    /// </summary>
    public class ShamanFrostShockListener : ICombatListener
    {
        private readonly Random _rng = GameRandom.Create("Combat:ShamanFrostShock");

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx?.Spell == null || !ctx.IsHit) return;
            if (!string.Equals(ctx.Spell.SpellName, "Frost Shock", StringComparison.OrdinalIgnoreCase))
                return;

            // 25% chance to strip one enemy buff
            if (_rng.NextDouble() < 0.25)
            {
                var enemyBuff = ctx.Engine.EnemyEffects.FirstOrDefault(e => e.IsBuff);
                if (enemyBuff != null)
                {
                    ctx.Engine.EnemyEffects.Remove(enemyBuff);
                    ctx.Log.Add(new LogEntry(
                        $"     → Frost Shock strips {enemyBuff.Name} from {ctx.Target.Name}!", LogLevel.System));
                }
            }

            // Apply Frosted debuff
            var frosted = new ActiveEffect("Frosted", "debuff", 30, 2, false)
            {
                SkipNextTick = true,
                Description = "Frosted — haste reduced by 30%."
            };
            ctx.Engine.ApplyOrRefreshEffect(ctx.Engine.EnemyEffects, frosted, ctx.Log);
            ctx.Log.Add(new LogEntry(
                $"     → {ctx.Target.Name} is Frosted! (-30% haste, 2t)", LogLevel.CC));

            // 20% chance for Frozen (a root: melee enemies can't reach you)
            if (_rng.NextDouble() < 0.20)
            {
                int freezeDuration = _rng.Next(2, 6); // 2-5 turns
                var frozen = new ActiveEffect("Frozen", "cc", 0, freezeDuration, false)
                {
                    Description = "Frozen solid!"
                };
                var applied = ctx.Engine.ApplyOrRefreshEffect(ctx.Engine.EnemyEffects, frozen, ctx.Log);
                if (applied.TurnsLeft > 0)
                    ctx.Log.Add(new LogEntry(
                        $"     → {ctx.Target.Name} is Frozen for {applied.TurnsLeft} rounds!", LogLevel.CC));
            }
        }
    }
}
