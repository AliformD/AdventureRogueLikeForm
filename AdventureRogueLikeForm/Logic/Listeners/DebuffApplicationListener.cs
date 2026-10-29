using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Generic post-resolution listener: applies a debuff effect to the target
    /// when the spell has IsDebuff enabled and the cast was a hit.
    /// Supports refresh (duration reset) and stacking via ApplyOrRefreshEffect.
    /// SkipNextTick is set so the debuff's first duration tick is deferred — giving
    /// the caster full effective turns before the duration starts counting down.
    /// </summary>
    public class DebuffApplicationListener : ICombatListener
    {
        private readonly Random _rng = GameRandom.Create("Combat:Debuff");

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

            // Optional chance roll — only apply debuff if it passes
            if (spell.DebuffApplicationChance.HasValue)
            {
                if (_rng.NextDouble() * 100.0 >= spell.DebuffApplicationChance.Value)
                    return;
            }

            var effect = new ActiveEffect(
                spell.DebuffName,
                "debuff",
                (int)(spell.DebuffMagnitude ?? 0),
                spell.DebuffDuration.Value,
                isBuff: false);

            // Defer the first duration tick so the caster gets full effective turns
            effect.SkipNextTick = true;

            if (spell.IsDebuffStackable && spell.DebuffStackSizeMax.HasValue)
                effect.MaxStacks = spell.DebuffStackSizeMax.Value;

            effect.OnlySchool = spell.DebuffSchool;
            effect.DamageDealtModPercent = spell.DebuffDamageDealtPercent ?? 0;
            effect.Description = spell.DebuffEffects ?? string.Empty;

            var active = ctx.Engine.ApplyOrRefreshEffect(
                ctx.Engine.EnemyEffects, effect, ctx.Log);

            if (active == effect)
            {
                ctx.Log.Add(new LogEntry(
                    $"     → {ctx.Target.Name} is afflicted with {spell.DebuffName}! ({spell.DebuffDuration} rounds)",
                    LogLevel.CC));
            }
        }
    }
}
