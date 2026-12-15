using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Expel Harm listener:
    /// On cast, removes ALL debuffs and CC effects from the Monk (cleanse).
    /// </summary>
    public class ExpelHarmListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx == null) return;

            if (!string.Equals(ctx.Spell.SpellName, "Expel Harm",
                StringComparison.OrdinalIgnoreCase))
                return;

            // Remove all debuffs and CC from the player
            var toRemove = ctx.Engine.PlayerEffects
                .Where(e => e.Type == "debuff" || e.Type == "cc")
                .ToList();

            if (toRemove.Count == 0)
            {
                ctx.Log.Add(new LogEntry(
                    "     → Expel Harm: No debuffs to cleanse.",
                    LogLevel.System));
                return;
            }

            foreach (var effect in toRemove)
            {
                ctx.Engine.PlayerEffects.Remove(effect);
                ctx.Log.Add(new LogEntry(
                    $"     → Expel Harm cleanses: {effect.Name}!",
                    LogLevel.Heal));
            }

            // Clear character flags
            ctx.Caster.IsStunned = false;
            ctx.Caster.IsFeared = false;
            ctx.Caster.IsIncapacitated = false;
        }
    }
}
