namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Generic post-resolution listener: applies a debuff effect to the target
    /// when the spell has IsDebuff enabled and the cast was a hit.
    /// Supports refresh (duration reset) and stacking via ApplyOrRefreshEffect.
    /// </summary>
    public class DebuffApplicationListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx == null || !ctx.IsHit)
                return;

            var spell = ctx.Spell;
            if (!spell.IsDebuff
                || string.IsNullOrWhiteSpace(spell.DebuffName)
                || !spell.DebuffDuration.HasValue)
                return;

            var effect = new ActiveEffect(
                spell.DebuffName,
                "debuff",
                (int)(spell.DebuffMagnitude ?? 0),
                spell.DebuffDuration.Value,
                isBuff: false);

            if (spell.IsDebuffStackable && spell.DebuffStackSizeMax.HasValue)
                effect.MaxStacks = spell.DebuffStackSizeMax.Value;

            effect.Description = spell.DebuffEffects ?? string.Empty;

            var active = ctx.Engine.ApplyOrRefreshEffect(
                ctx.Engine.EnemyEffects, effect, ctx.Log);

            if (active == effect)
            {
                ctx.Log.Add(new LogEntry(
                    $"     → {ctx.Target.Name} is afflicted with {spell.DebuffName}! ({spell.DebuffDuration}t)",
                    LogLevel.CC));
            }
        }
    }
}
