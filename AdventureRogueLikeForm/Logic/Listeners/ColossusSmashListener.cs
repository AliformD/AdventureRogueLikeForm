using System;
using System.Collections.Generic;
using System.Text;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    public class ColossusSmashListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellHit)
                return;

            var ctx = evt.Context;
            if (!string.Equals(ctx.Spell.SpellName, "Colossus Smash",
                StringComparison.OrdinalIgnoreCase))
                return;

            var fx = evt.Status;
            if (fx == null || !string.Equals(fx.Name, "Colossus Smash Debuff",
                    StringComparison.OrdinalIgnoreCase))
                return;

            if (fx.TurnsLeft > 0)
                evt.DamageMultiplier = 1.0 + (fx.StackCount - 1) * 0.05;
        }





    }
}

