namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Post-resolution listener: applies a buff effect to the caster when the
    /// spell has SpellIsBuff enabled (self-targeted buff spells like Sharpened Blades).
    /// SkipNextTick is set so the buff's first duration tick is deferred — giving
    /// the caster full effective turns before the duration starts counting down.
    /// </summary>
    public class BuffApplicationListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx == null)
                return;

            var spell = ctx.Spell;
            if (!spell.SpellIsBuff || !spell.BuffDuration.HasValue)
                return;

            int magnitude = spell.BuffDamPercent ?? 0;

            var effect = new ActiveEffect(
                spell.SpellName,
                "buff",
                magnitude,
                spell.BuffDuration.Value,
                isBuff: true);

            // Defer the first duration tick so the caster gets full effective turns
            effect.SkipNextTick = true;

            if (spell.IsBuffStackable && spell.BuffStackSizeMax.HasValue)
                effect.MaxStacks = spell.BuffStackSizeMax.Value;

            effect.Description = spell.Description ?? string.Empty;

            var active = ctx.Engine.ApplyOrRefreshEffect(
                ctx.Engine.PlayerEffects, effect, ctx.Log);

            if (active == effect)
            {
                ctx.Log.Add(new LogEntry(
                    $"     → {spell.SpellName} active! (+{magnitude}% physical damage for {spell.BuffDuration}t)",
                    LogLevel.Heal));
            }
        }
    }
}
