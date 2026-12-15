using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Totem of Echoing Streams placement listener:
    /// Places the totem (9 turns) via the TotemManager.
    /// Passive echo behavior is handled by ShamanEchoListener detecting this totem's presence.
    /// </summary>
    public class ShamanEchoingStreamsTotemListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Totem of Echoing Streams", StringComparison.OrdinalIgnoreCase))
                return;
            if (ctx.Engine.TotemManager == null) return;

            ctx.Engine.TotemManager.PlaceTotem("Totem of Echoing Streams", 9, ctx.Engine, ctx.Log);
        }
    }
}
