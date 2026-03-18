using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Post-resolution listener for Tiger Palm:
    /// 1. On hit, 85% chance to reduce ALL cooldowns by 1.
    /// 2. If Blackout Kick DoT is at max stacks on the target,
    ///    consume it and deal bonus damage = AP * 4.5.
    /// </summary>
    public class TigerPalmListener : ICombatListener
    {
        private readonly Random _rng = new Random();

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx == null || !ctx.IsHit)
                return;

            if (!string.Equals(ctx.Spell.SpellName, "Tiger Palm",
                StringComparison.OrdinalIgnoreCase))
                return;

            // 85% chance to reduce all cooldowns by 1
            if (_rng.NextDouble() < 0.85)
            {
                ctx.Engine.ReduceAllCooldowns(1);
                ctx.Log.Add(new LogEntry(
                    "     → Tiger Palm: all cooldowns reduced by 1!",
                    LogLevel.System));
            }

            // Check for max-stack Blackout Kick DoT consumption
            var bokDot = ctx.Engine.EnemyEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Blackout Kick DoT",
                    StringComparison.OrdinalIgnoreCase) &&
                e.MaxStacks > 1 &&
                e.StackCount >= e.MaxStacks);

            if (bokDot != null)
            {
                ctx.Engine.EnemyEffects.Remove(bokDot);
                int bonusDamage = (int)(ctx.Caster.AttackPower * 4.5);
                ctx.Engine.ApplyDamageToEnemy(bonusDamage);
                ctx.Log.Add(new LogEntry(
                    $"     → Tiger Palm consumes Blackout Kick [{bokDot.StackCount}x]! " +
                    $"Bonus damage: {bonusDamage}!",
                    LogLevel.DamageCrit));
            }
        }
    }
}
