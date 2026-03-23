using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Healing Rain listener:
    /// On cast, applies Astral Might buff (+10% max HP) for 8 turns.
    /// The HoT itself is handled by the generic HoT application code in CombatEngine.
    /// </summary>
    public class ShamanHealingRainListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Healing Rain", StringComparison.OrdinalIgnoreCase))
                return;

            // Apply Astral Might buff
            var astralMight = new ActiveEffect("Astral Might", "buff", 10, 8, true)
            {
                SkipNextTick = true,
                Description = "Astral Might — +10% max HP."
            };
            var active = ctx.Engine.ApplyOrRefreshEffect(ctx.Engine.PlayerEffects, astralMight, ctx.Log);

            if (active == astralMight)
            {
                // Actually increase max HP
                int bonus = (int)(ctx.Engine.Player.MaxHp * 0.10);
                ctx.Engine.Player.MaxHp += bonus;
                ctx.Engine.Player.Hp += bonus;
                ctx.Log.Add(new LogEntry(
                    $"     → Astral Might! +{bonus} max HP. ({ctx.Engine.Player.Hp}/{ctx.Engine.Player.MaxHp} HP)",
                    LogLevel.Heal));
            }
        }
    }
}
