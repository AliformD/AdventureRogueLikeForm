using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Post-resolution listener: applies a DoT effect to the target when the
    /// spell has IsDamageOverTime enabled and the cast was a hit.
    /// Supports refresh (duration reset) and stacking via ApplyOrRefreshEffect.
    /// </summary>
    public class DotApplicationListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx == null || !ctx.IsHit)
                return;

            var spell = ctx.Spell;
            if (!spell.IsDamageOverTime || !spell.DotDamageDuration.HasValue)
                return;

            int dotDmg;
            if (spell.DotDamage.HasValue)
            {
                dotDmg = spell.DotDamage.Value;
                if (spell.DotDamageAPModifier.HasValue)
                    dotDmg += (int)(spell.DotDamageAPModifier.Value * ctx.Engine.Player.AttackPower);
                if (spell.DotDamageSPModifier.HasValue)
                    dotDmg += (int)(spell.DotDamageSPModifier.Value * ctx.Engine.Player.SpellPower);
            }
            else
            {
                dotDmg = (spell.Damage ?? 10) / spell.DotDamageDuration.Value;
            }
            dotDmg += CombatEngine.ComboPointBonusDot(spell, ctx);   // Rip: more per combo point

            // Talents like Serrated Blades or Shadow Mastery (set on the fight's copy of the spell).
            if (spell.TalentDotDamagePct != 0)
                dotDmg = Math.Max(1, (int)Math.Round(dotDmg * (1.0 + spell.TalentDotDamagePct / 100.0)));

            var effect = new ActiveEffect(
                $"{spell.SpellName} DoT", "dot", dotDmg,
                spell.DotDamageDuration.Value, false);

            if (spell.DotRampsEachTick)
            {
                // Ramping DoT: starts at 1 stack and gains one each tick, up to the cap.
                // Re-casting refreshes the duration but keeps the stacks.
                effect.RampsEachTick = true;
                effect.MaxStacks = spell.MaxDotStackSize ?? spell.DotDamageDuration.Value;
            }
            else if (spell.IsDotStackable && spell.MaxDotStackSize.HasValue)
                effect.MaxStacks = spell.MaxDotStackSize.Value;

            effect.School = spell.School;
            effect.DotKind = spell.DotType;

            // Haunt: grows with every other DoT on the target.
            effect.BonusPerOtherDotPercent = spell.DotBonusPerOtherDotPercent ?? 0;

            // Doom: quiet countdown, then one big hit when it ends.
            if (spell.DotBurstsAtEnd)
                effect.BurstDamage = Math.Max(1, (int)(dotDmg * spell.DotDamageDuration.Value * spell.DotBurstMultiplier));

            effect.Description = spell.Description ?? string.Empty;

            var active = ctx.Engine.ApplyOrRefreshEffect(ctx.Engine.EnemyEffects, effect, ctx.Log);

            if (active == effect)
            {
                string detail = effect.BurstDamage > 0
                    ? $"{effect.BurstDamage} damage in {spell.DotDamageDuration} rounds"
                    : $"{dotDmg}/round × {spell.DotDamageDuration} rounds";
                ctx.Log.Add(new LogEntry(
                    $"     → {ctx.Target.Name} is afflicted with {spell.SpellName}! ({detail})",
                    LogLevel.CC));
            }
        }
    }
}
