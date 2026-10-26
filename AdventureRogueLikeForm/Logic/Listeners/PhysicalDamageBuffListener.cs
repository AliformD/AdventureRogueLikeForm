using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Amplifies damage dealt by the player when they have an active buff-type effect
    /// with a damage magnitude (e.g. Sharpened Blades). A buff raises physical damage
    /// unless it names a school (Arc Angel: Holy) or says all damage (Arcane Duplication).
    /// The amplification percentage is stored in the ActiveEffect's Magnitude field.
    /// </summary>
    public class PhysicalDamageBuffListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.BeforeDamageCalculated)
                return;

            var ctx = evt.Context;
            if (ctx == null || !evt.ActorIsPlayer)
                return;

            // Sum all player buff effects that carry a damage magnitude
            double totalBonus = 0.0;
            var activeBuffNames = new System.Collections.Generic.List<string>();
            foreach (var fx in ctx.Engine.PlayerEffects)
            {
                if (fx.Type == "buff" && fx.Magnitude > 0 && fx.TurnsLeft > 0 && Applies(fx, ctx))
                {
                    totalBonus += fx.Magnitude;
                    activeBuffNames.Add($"{fx.Name} (+{fx.Magnitude}%)");
                }
            }

            if (totalBonus <= 0.0)
                return;

            ctx.FinalDamage = (int)(ctx.FinalDamage * (1.0 + totalBonus / 100.0));
            string buffList = string.Join(", ", activeBuffNames);
            ctx.Log.Add(new LogEntry(
                $"     → Damage amplified by {totalBonus}%! [{buffList}]",
                LogLevel.Damage));
        }

        private static bool Applies(ActiveEffect fx, ActionContext ctx)
        {
            if (fx.BuffAllDamage) return true;
            if (fx.BuffSchool.HasValue) return ctx.Spell?.School == fx.BuffSchool.Value;
            return ctx.IsPhysical;   // no school named: physical only, as before
        }
    }
}