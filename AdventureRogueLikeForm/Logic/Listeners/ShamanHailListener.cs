using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Hail listener:
    /// On cast, if target has Frozen, refresh its duration.
    /// </summary>
    public class ShamanHailListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx?.Spell == null || !ctx.IsHit) return;
            if (!string.Equals(ctx.Spell.SpellName, "Hail", StringComparison.OrdinalIgnoreCase))
                return;

            var frozen = ctx.Engine.EnemyEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Frozen", StringComparison.OrdinalIgnoreCase) && e.Type == "cc");
            if (frozen != null)
            {
                frozen.TurnsLeft = Math.Max(frozen.TurnsLeft, 3);
                ctx.Log.Add(new LogEntry(
                    $"     → Hail refreshes Frozen! ({frozen.TurnsLeft} rounds remaining)", LogLevel.CC));
            }
        }
    }
}
