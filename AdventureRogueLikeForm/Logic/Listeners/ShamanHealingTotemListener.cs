using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Healing Totem placement listener:
    /// Places a Healing Totem (15 turns) via the TotemManager.
    /// Per-turn healing is handled by ShamanTotemTickListener.
    /// </summary>
    public class ShamanHealingTotemListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Healing Totem", StringComparison.OrdinalIgnoreCase))
                return;
            if (ctx.Engine.TotemManager == null) return;

            ctx.Engine.TotemManager.PlaceTotem("Healing Totem", 15, ctx.Engine, ctx.Log);
        }
    }
}
