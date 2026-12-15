using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Amplifies physical damage dealt to a target that has any active debuff-type effects
    /// with a positive damage Magnitude (e.g. Vulnerable, Deep Wounds, any future debuffs).
    /// All qualifying debuffs are summed so multiple debuffs stack correctly.
    /// Fires on BeforeDamageCalculated, player attacks only.
    /// </summary>
    public class EnemyDebuffAmplifierListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.BeforeDamageCalculated)
                return;

            var ctx = evt.Context;
            if (ctx == null || !evt.ActorIsPlayer)
                return;

            double totalBonus = 0.0;
            var activeDebuffNames = new List<string>();

            foreach (var fx in ctx.Engine.EnemyEffects)
            {
                if (fx.Type == "debuff" && fx.Magnitude > 0 && fx.TurnsLeft > 0)
                {
                    if (fx.OnlySchool.HasValue && ctx.Spell?.School != fx.OnlySchool.Value) continue;
                    totalBonus += fx.Magnitude;
                    activeDebuffNames.Add($"{fx.Name} (+{fx.Magnitude}%)");
                }
            }

            if (totalBonus <= 0.0)
                return;

            ctx.FinalDamage = (int)(ctx.FinalDamage * (1.0 + totalBonus / 100.0));
            string debuffList = string.Join(", ", activeDebuffNames);
            ctx.Log.Add(new LogEntry(
                $"     → Enemy debuffed! Damage amplified by {totalBonus}%! [{debuffList}]",
                LogLevel.Damage));
        }
    }
}
