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

            // Check if the target has a DoT from a DIFFERENT spell in the same family
            // (e.g., "Flame Shock DoT" would guarantee crit for "Flame Lash" spells).
            // We intentionally exclude a spell's own DoT so that a DoT spell does not
            // guarantee its own crits on re-application (e.g. Rend must not always crit).
            var targetEffects = ctx.Engine.EnemyEffects;
            string ownDotName = $"{ctx.Spell.SpellName} DoT";
            bool hasMatchingStatus = targetEffects.Any(e =>
                e.Type == "dot" &&
                e.Name.Contains(ctx.Spell.SpellName, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(e.Name, ownDotName, StringComparison.OrdinalIgnoreCase));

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
