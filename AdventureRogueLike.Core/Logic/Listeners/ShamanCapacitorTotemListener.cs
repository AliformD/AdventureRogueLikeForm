using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Capacitor Totem placement listener:
    /// Places a Capacitor Totem (8 turns) via the TotemManager.
    /// Per-turn stun check is handled by ShamanTotemTickListener.
    /// </summary>
    public class ShamanCapacitorTotemListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Capacitor Totem", StringComparison.OrdinalIgnoreCase))
                return;
            if (ctx.Engine.TotemManager == null) return;

            ctx.Engine.TotemManager.PlaceTotem("Capacitor Totem", 8, ctx.Engine, ctx.Log);
        }
    }
}
