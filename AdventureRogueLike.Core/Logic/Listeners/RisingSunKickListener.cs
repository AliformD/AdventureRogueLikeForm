using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Rising Sun Kick listener:
    /// Consumes 2 Chi stacks on successful cast.
    /// (The Chi requirement is enforced via structured conditions in the spell data.)
    /// </summary>
    public class RisingSunKickListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx == null) return;

            if (!string.Equals(ctx.Spell.SpellName, "Rising Sun Kick",
                StringComparison.OrdinalIgnoreCase))
                return;

            // Consume 2 Chi stacks
            ChiHelper.ConsumeChi(ctx.Engine, ctx.Log, 2);
        }
    }
}
