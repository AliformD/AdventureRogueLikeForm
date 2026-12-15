using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Healing Surge listener:
    /// Scales healing based on HP deficit: +8% per 10% of missing HP.
    /// At 50% HP → +40% healing. At 80% missing → +64% healing.
    /// </summary>
    public class ShamanHealingSurgeListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Healing Surge", StringComparison.OrdinalIgnoreCase))
                return;

            var player = ctx.Engine.Player;
            int baseHeal = ctx.Spell.HealAmount ?? 25;

            // Calculate deficit percentage
            double deficitPct = (double)(player.MaxHp - player.Hp) / player.MaxHp * 100.0;
            int deficitTens = (int)(deficitPct / 10.0);
            double bonusPct = deficitTens * 0.08;

            int finalHeal = (int)(baseHeal * (1.0 + bonusPct));
            int prevHp = player.Hp;
            player.Hp = Math.Min(player.MaxHp, player.Hp + finalHeal);
            int actualHeal = player.Hp - prevHp;

            if (bonusPct > 0)
            {
                ctx.Log.Add(new LogEntry(
                    $"     → Healing Surge: deficit bonus +{bonusPct:P0}! Heals for {actualHeal} HP. ({player.Hp}/{player.MaxHp} HP)",
                    LogLevel.Heal));
            }
            else
            {
                ctx.Log.Add(new LogEntry(
                    $"     → Healing Surge: +{actualHeal} HP. ({player.Hp}/{player.MaxHp} HP)",
                    LogLevel.Heal));
            }
        }
    }
}
