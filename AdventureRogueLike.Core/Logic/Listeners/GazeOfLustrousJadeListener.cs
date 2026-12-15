using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Gaze of Lustrous Jade listener:
    /// While buff is active, reduces energy costs by 20% on spell cast.
    /// The +20% damage buff is handled by the generic BuffApplicationListener/PhysicalDamageBuffListener.
    /// </summary>
    public class GazeOfLustrousJadeListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastStarted)
                return;

            var ctx = evt.Context;
            if (ctx == null) return;

            // Check if Gaze of Lustrous Jade buff is active
            var gaze = ctx.Engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Gaze of Lustrous Jade", StringComparison.OrdinalIgnoreCase) &&
                e.TurnsLeft > 0);

            if (gaze == null) return;

            // Reduce energy cost by 20% (applied as a refund since cost was already deducted)
            int originalCost = ctx.Spell.ManaCost;
            int reduction = (int)(originalCost * 0.20);
            if (reduction > 0)
            {
                ctx.Caster.Mana = Math.Min(ctx.Caster.MaxMana, ctx.Caster.Mana + reduction);
                ctx.Log.Add(new LogEntry(
                    $"     → Gaze of Lustrous Jade: {reduction} energy refunded! (20% reduction)",
                    LogLevel.Resource));
            }
        }
    }
}
