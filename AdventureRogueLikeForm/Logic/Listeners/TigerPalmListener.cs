using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Post-resolution listener for Tiger Palm:
    /// 1. On hit, reduce ALL cooldowns by 1.
    /// 2. If caster has Chi buff at 3+ stacks, consume Chi
    ///    and apply Ayurveda buff (8 turns, +20% healing received).
    /// </summary>
    public class TigerPalmListener : ICombatListener
    {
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

            // Always reduce all cooldowns by 1 when Tiger Palm connects
            ctx.Engine.ReduceAllCooldowns(1);
            ctx.Log.Add(new LogEntry(
                "     → Tiger Palm: all cooldowns reduced by 1!",
                LogLevel.System));

            // Check if caster has Chi at 3+ stacks → consume and grant Ayurveda
            var chi = ctx.Engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Chi", StringComparison.OrdinalIgnoreCase));

            if (chi != null && chi.StackCount >= 3)
            {
                // Remove Chi buff entirely
                ctx.Engine.PlayerEffects.Remove(chi);
                ctx.Log.Add(new LogEntry(
                    $"     → Tiger Palm consumes Chi [{chi.StackCount}x]!",
                    LogLevel.System));

                // Apply Ayurveda buff: +20% healing received for 8 turns
                var ayurveda = new ActiveEffect("Ayurveda", "buff", 20, 8, isBuff: true);
                ayurveda.SkipNextTick = true;
                ayurveda.Description = "Increases healing received by 20%";

                ctx.Engine.ApplyOrRefreshEffect(ctx.Engine.PlayerEffects, ayurveda, ctx.Log);
                ctx.Log.Add(new LogEntry(
                    "     → Ayurveda applied! (+20% healing received for 8 turns)",
                    LogLevel.Heal));
            }
        }
    }
}
