using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Earthbind Totem placement listener:
    /// Places an Earthbind Totem (4 turns) via the TotemManager.
    /// Per-turn snare is handled by ShamanTotemTickListener.
    /// </summary>
    public class ShamanEarthbindTotemListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Earthbind Totem", StringComparison.OrdinalIgnoreCase))
                return;
            if (ctx.Engine.TotemManager == null) return;

            ctx.Engine.TotemManager.PlaceTotem("Earthbind Totem", 4, ctx.Engine, ctx.Log);
        }
    }
}
