using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Whirling Dragon Kick listener:
    /// Consumes all 4 Chi stacks on successful cast.
    /// (The Chi requirement is enforced via structured conditions in the spell data.)
    /// </summary>
    public class WhirlingDragonKickListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx == null) return;

            if (!string.Equals(ctx.Spell.SpellName, "Whirling Dragon Kick",
                StringComparison.OrdinalIgnoreCase))
                return;

            // Consume all 4 Chi stacks
            ChiHelper.ConsumeChi(ctx.Engine, ctx.Log, 4);
        }
    }
}
