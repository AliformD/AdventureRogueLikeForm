using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Earthshock listener:
    /// If caster mana is above 85%, the spell deals +60% damage
    /// but costs 60% more mana (36 extra deducted after cast).
    /// </summary>
    public class ShamanEarthshockListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.BeforeDamageCalculated)
                return;

            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Earthshock", StringComparison.OrdinalIgnoreCase))
                return;

            double manaPct = (double)ctx.Engine.Player.Mana / ctx.Engine.Player.MaxMana * 100.0;
            if (manaPct >= 85.0)
            {
                ctx.FinalDamage = (int)(ctx.FinalDamage * 1.60);
                int extraCost = (int)(ctx.Spell.ManaCost * 0.60);
                ctx.Engine.Player.Mana = Math.Max(0, ctx.Engine.Player.Mana - extraCost);
                ctx.Log.Add(new LogEntry(
                    $"     → Earthshock empowered! +60% damage, -{extraCost} extra mana. ({ctx.Engine.Player.Mana}/{ctx.Engine.Player.MaxMana})",
                    LogLevel.Damage));
            }
        }
    }
}
