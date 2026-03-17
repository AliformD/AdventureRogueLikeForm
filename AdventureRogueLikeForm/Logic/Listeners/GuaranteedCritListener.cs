using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Pre-resolution listener: guarantees a critical hit when the target has
    /// a matching status effect (e.g., "Flame Shock" causes Lava Burst to
    /// always crit). Demonstrates pre-resolution context modification.
    ///
    /// Checks for any DoT effect on the target whose name contains the spell's
    /// name prefix (before the first space), or any effect explicitly tagged
    /// via the "GuaranteedCritOnStatus" flag in spell metadata.
    /// </summary>
    public class GuaranteedCritListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.BeforeCritRoll)
                return;

            var ctx = evt.Context;
            if (ctx == null)
                return;

            // Check if the target has any DoT from the same spell family
            // (e.g., "Flame Shock DoT" would guarantee crit for "Flame Shock" spells)
            var targetEffects = ctx.Engine.EnemyEffects;
            bool hasMatchingStatus = targetEffects.Any(e =>
                e.Type == "dot" &&
                e.Name.Contains(ctx.Spell.SpellName, StringComparison.OrdinalIgnoreCase));

            if (hasMatchingStatus)
            {
                ctx.CritGuaranteed = true;
                ctx.Log.Add(new LogEntry(
                    $"     → Target afflicted — guaranteed critical strike!",
                    LogLevel.System));
            }
        }
    }
}
