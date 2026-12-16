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
            string effectName = !string.IsNullOrEmpty(spell.BuffEffectName) ? spell.BuffEffectName : spell.SpellName;

            var effect = new ActiveEffect(
                effectName,
                "buff",
                magnitude,
                spell.BuffDuration.Value,
                isBuff: true);

            // Carry armor/block/damage-taken modifiers from the spell into the active effect
            effect.ArmorModPercent = spell.BuffPercentArmor ?? 0;
            effect.BlockModPercent = spell.BuffPercentBlock ?? 0;
            effect.CritModPercent = spell.BuffPercentCrit ?? 0;
            effect.DodgeModPercent = spell.BuffPercentDodge ?? 0;
            // Recklessness: negative armor/block means the warrior takes more damage (DamageTakenModPercent is the inverse)
            // If armor is reduced by X%, damage taken increases by roughly X%; use the same magnitude.
            effect.DamageTakenModPercent = spell.BuffPercentArmor.HasValue && spell.BuffPercentArmor < 0
                ? -spell.BuffPercentArmor.Value   // e.g. -30 armor → +30 damage taken
                : 0;

            effect.BuffSchool = spell.BuffSchool;
            effect.BuffAllDamage = spell.BuffAllDamage;

            // Less (or more) damage taken, e.g. Arcane Protection (-100) or Pain Suppression (-8)
            effect.DamageTakenModPercent += spell.BuffDamageTakenPercent ?? 0;

            // Shield: soaks damage before HP does
            var caster = ctx.Engine.Player;
            effect.AbsorbRemaining = (spell.AbsorbAmount ?? 0)
                + caster.MaxHp * (spell.AbsorbPercentMaxHp ?? 0) / 100
                + caster.MaxMana * (spell.AbsorbPercentMaxMana ?? 0) / 100;

            // Thorns: hurt the enemy when it hits you in melee
            effect.ThornsDamage = (spell.ThornsDamage ?? 0) + (int)((spell.ThornsSpellPowerModifier ?? 0f) * caster.SpellPower);

            // Defer the first duration tick so the caster gets full effective turns
            effect.SkipNextTick = true;

            if (spell.IsBuffStackable && spell.BuffStackSizeMax.HasValue)
                effect.MaxStacks = spell.BuffStackSizeMax.Value;

            effect.Description = spell.Description ?? string.Empty;

            var active = ctx.Engine.ApplyOrRefreshEffect(
                ctx.Engine.PlayerEffects, effect, ctx.Log);

            if (active == effect)
            {
                // Build a human-readable summary of what this buff does
                var parts = new System.Collections.Generic.List<string>();
                if (magnitude != 0) parts.Add($"+{magnitude}% {(spell.BuffAllDamage ? "" : (spell.BuffSchool?.ToString() ?? "physical") + " ")}damage");
                if (effect.ArmorModPercent > 0) parts.Add($"+{effect.ArmorModPercent}% armor");
                if (effect.ArmorModPercent < 0) parts.Add($"{effect.ArmorModPercent}% armor");
                if (effect.BlockModPercent > 0) parts.Add($"+{effect.BlockModPercent}% block");
                if (effect.BlockModPercent < 0) parts.Add($"{effect.BlockModPercent}% block");
                if (effect.CritModPercent != 0) parts.Add($"{effect.CritModPercent:+#;-#}% crit chance");
                if (effect.DodgeModPercent != 0) parts.Add($"{effect.DodgeModPercent:+#;-#}% dodge");
                if (effect.AbsorbRemaining > 0) parts.Add($"absorbs {effect.AbsorbRemaining} damage");
                if (effect.ThornsDamage > 0) parts.Add($"melee attackers take {effect.ThornsDamage} Nature damage");
                if (effect.DamageTakenModPercent < 0) parts.Add($"{effect.DamageTakenModPercent}% damage taken");
                if (effect.DamageTakenModPercent > 0) parts.Add($"+{effect.DamageTakenModPercent}% damage taken");
                string summary = parts.Count > 0 ? string.Join(", ", parts) : "effect";

                ctx.Log.Add(new LogEntry(
                    $"     → {spell.SpellName} active! ({summary}) for {spell.BuffDuration} rounds",
                    LogLevel.Heal));
            }
        }
    }
}