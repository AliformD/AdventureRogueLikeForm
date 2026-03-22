using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Vivify listener:
    /// 1. On cast, consume 1 stack of Chi (checked as condition).
    /// 2. Apply "Healing Received" buff (+20% healing received for 3 turns, stackable x2).
    /// The actual heal and buff application are handled by generic listeners;
    /// this handles the Chi consumption.
    /// </summary>
    public class VivifyListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx == null) return;

            if (!string.Equals(ctx.Spell.SpellName, "Vivify",
                StringComparison.OrdinalIgnoreCase))
                return;

            // Consume 1 Chi stack
            ChiHelper.ConsumeChi(ctx.Engine, ctx.Log, 1);

            // Apply Healing Received buff
            var healBuff = new ActiveEffect("Healing Received", "buff", 20, 3, isBuff: true);
            healBuff.MaxStacks = 2;
            healBuff.SkipNextTick = true;
            healBuff.Description = "Increases healing received by 20%";

            ctx.Engine.ApplyOrRefreshEffect(ctx.Engine.PlayerEffects, healBuff, ctx.Log);
            ctx.Log.Add(new LogEntry(
                "     → Vivify: +20% healing received for 3 turns!",
                LogLevel.Heal));
        }
    }
}
