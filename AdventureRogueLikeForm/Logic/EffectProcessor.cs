using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    public sealed class CombatContext
    {
        public CombatEngine Engine { get; }
        public Character Caster { get; }
        public Enemy Target { get; }

        public float CasterHpPercent => Caster.MaxHp <= 0 ? 0 : (Caster.Hp * 100f) / Caster.MaxHp;
        public float CasterManaPercent => Caster.MaxMana <= 0 ? 0 : (Caster.Mana * 100f) / Caster.MaxMana;
        public float TargetHpPercent => Engine.EnemyMaxHP <= 0 ? 0 : (Engine.EnemyCurrentHP * 100f) / Engine.EnemyMaxHP;

        public CombatContext(CombatEngine engine, Character caster, Enemy target)
        {
            Engine = engine;
            Caster = caster;
            Target = target;
        }
    }

    public sealed class EffectResolutionContext
    {
        public CombatEngine Engine { get; }
        public Spell Spell { get; }
        public Character Source { get; }
        public Enemy Target { get; }
        public bool HitSucceeded { get; }
        public Random Rng { get; }
        public CombatStatScaler Scaler { get; }
        public List<LogEntry> Log { get; }

        public EffectResolutionContext(
            CombatEngine engine,
            Spell spell,
            Character source,
            Enemy target,
            bool hitSucceeded,
            Random rng,
            CombatStatScaler scaler,
            List<LogEntry> log)
        {
            Engine = engine;
            Spell = spell;
            Source = source;
            Target = target;
            HitSucceeded = hitSucceeded;
            Rng = rng;
            Scaler = scaler;
            Log = log;
        }
    }

    public static class EffectProcessor
    {
        public static void ApplyEffect(SpellEffectData effect, EffectResolutionContext ctx)
        {
            if (effect == null) return;

            bool targetIsEnemy = effect.Target.Equals("Target", StringComparison.OrdinalIgnoreCase);
            bool hostile = targetIsEnemy && IsHostile(effect.EffectType);
            if (hostile && !ctx.HitSucceeded)
                return;

            switch (effect.EffectType.ToLowerInvariant())
            {
                case "damage":
                    ApplyDamage(effect, ctx);
                    break;
                case "heal":
                    ApplyHeal(effect, ctx);
                    break;
                case "dot":
                    ApplyDot(effect, ctx);
                    break;
                case "hot":
                    ApplyHot(effect, ctx);
                    break;
                case "buff":
                case "statbuff":
                    ApplyBuffDebuff(effect, ctx, isBuff: true);
                    break;
                case "debuff":
                case "statdebuff":
                    ApplyBuffDebuff(effect, ctx, isBuff: false);
                    break;
                case "cc":
                    ApplyCc(effect, ctx);
                    break;
                case "resourcechange":
                case "resourcerestore":
                    ApplyResourceChange(effect, ctx);
                    break;
            }
        }

        private static void ApplyDamage(SpellEffectData effect, EffectResolutionContext ctx)
        {
            int amount = GetAmount(effect, ctx);
            if (amount <= 0) return;

            ctx.Engine.EnemyCurrentHP = Math.Max(0, ctx.Engine.EnemyCurrentHP - amount);
            ctx.Log.Add(new LogEntry($"     → {amount} damage dealt to {ctx.Target.Name}.", LogLevel.Damage));
        }

        private static void ApplyHeal(SpellEffectData effect, EffectResolutionContext ctx)
        {
            int amount = GetAmount(effect, ctx);
            if (amount <= 0) return;

            ctx.Source.Hp = Math.Min(ctx.Source.MaxHp, ctx.Source.Hp + amount);
            ctx.Log.Add(new LogEntry($"     → You restore {amount} HP.", LogLevel.Heal));
        }

        private static void ApplyDot(SpellEffectData effect, EffectResolutionContext ctx)
        {
            int amount = Math.Max(1, GetAmount(effect, ctx));
            int duration = Math.Max(1, effect.DurationTurns);
            ctx.Engine.EnemyEffects.Add(new ActiveEffect($"{ctx.Spell.SpellName} DoT", "dot", amount, duration, false));
            ctx.Log.Add(new LogEntry($"     → {ctx.Target.Name} is afflicted ({amount}/turn × {duration}t).", LogLevel.CC));
        }

        private static void ApplyHot(SpellEffectData effect, EffectResolutionContext ctx)
        {
            int amount = Math.Max(1, GetAmount(effect, ctx));
            int duration = Math.Max(1, effect.DurationTurns);
            ctx.Engine.PlayerEffects.Add(new ActiveEffect($"{ctx.Spell.SpellName} HoT", "hot", amount, duration, true));
            ctx.Log.Add(new LogEntry($"     → Healing over time: +{amount}/turn × {duration}t", LogLevel.Heal));
        }

        private static void ApplyBuffDebuff(SpellEffectData effect, EffectResolutionContext ctx, bool isBuff)
        {
            int amount = GetAmount(effect, ctx);
            if (amount == 0 || string.IsNullOrWhiteSpace(effect.Stat)) return;

            bool applyToTarget = effect.Target.Equals("Target", StringComparison.OrdinalIgnoreCase);
            string type = isBuff ? "buff" : "debuff";
            var list = applyToTarget ? ctx.Engine.EnemyEffects : ctx.Engine.PlayerEffects;
            int duration = Math.Max(1, effect.DurationTurns);

            var existing = list.Find(e => e.Type == type && e.Stat.Equals(effect.Stat, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                if (effect.StackingRule.Equals("Refresh", StringComparison.OrdinalIgnoreCase))
                {
                    existing.TurnsLeft = duration;
                    return;
                }
                if (effect.StackingRule.Equals("NonStacking", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            int signedAmount = isBuff ? amount : -amount;
            ApplyStatDelta(ctx, applyToTarget, effect.Stat, signedAmount);
            list.Add(new ActiveEffect($"{ctx.Spell.SpellName} {type}", type, signedAmount, duration, isBuff, effect.Stat));
            string deltaVerb = signedAmount > 0 ? "+" : "";
            ctx.Log.Add(new LogEntry($"     → {effect.Stat} {deltaVerb}{signedAmount} for {duration} turns.", LogLevel.System));
        }

        private static void ApplyCc(SpellEffectData effect, EffectResolutionContext ctx)
        {
            int duration = Math.Max(1, effect.DurationTurns);
            string ccName = string.IsNullOrWhiteSpace(effect.Stat) ? "Stun" : effect.Stat;
            ctx.Engine.EnemyEffects.Add(new ActiveEffect(ccName, "cc", 0, duration, false));
            ctx.Log.Add(new LogEntry($"     → {ctx.Target.Name} is {ccName} for {duration}t!", LogLevel.CC));
        }

        private static void ApplyResourceChange(SpellEffectData effect, EffectResolutionContext ctx)
        {
            int amount = GetAmount(effect, ctx);
            if (amount == 0) return;

            ctx.Source.Mana = Math.Clamp(ctx.Source.Mana + amount, 0, ctx.Source.MaxMana);
            string sign = amount > 0 ? "+" : "";
            ctx.Log.Add(new LogEntry($"     → Mana {sign}{amount}. ({ctx.Source.Mana}/{ctx.Source.MaxMana})", LogLevel.Mana));
        }

        private static int GetAmount(SpellEffectData effect, EffectResolutionContext ctx)
        {
            int amount = (int)Math.Round(effect.Magnitude);
            if (effect.MagnitudeType.Equals("Percent", StringComparison.OrdinalIgnoreCase))
            {
                amount = (int)Math.Round(amount / 100f * (ctx.Spell.Damage ?? ctx.Spell.HealAmount ?? 100));
            }

            if ((effect.EffectType.Equals("damage", StringComparison.OrdinalIgnoreCase)
                || effect.EffectType.Equals("dot", StringComparison.OrdinalIgnoreCase))
                && amount > 0)
            {
                int scalingStat = ctx.Spell.SpellRange == "Melee" ? ctx.Source.AttackPower : ctx.Source.SpellPower;
                amount += (int)(ctx.Spell.ScalingModifier * scalingStat);
            }

            return amount;
        }

        private static void ApplyStatDelta(EffectResolutionContext ctx, bool toEnemy, string stat, int delta)
        {
            if (toEnemy)
            {
                if (stat.Equals("Atk", StringComparison.OrdinalIgnoreCase) || stat.Equals("Attack", StringComparison.OrdinalIgnoreCase))
                    ctx.Target.Atk += delta;
                else if (stat.Equals("Def", StringComparison.OrdinalIgnoreCase) || stat.Equals("Armor", StringComparison.OrdinalIgnoreCase))
                    ctx.Target.Def += delta;
                else if (stat.Equals("Spd", StringComparison.OrdinalIgnoreCase) || stat.Equals("Speed", StringComparison.OrdinalIgnoreCase))
                    ctx.Target.Spd += delta;
                return;
            }

            if (stat.Equals("AttackPower", StringComparison.OrdinalIgnoreCase)) ctx.Source.AttackPower += delta;
            else if (stat.Equals("SpellPower", StringComparison.OrdinalIgnoreCase)) ctx.Source.SpellPower += delta;
            else if (stat.Equals("Armor", StringComparison.OrdinalIgnoreCase)) ctx.Source.Armor += delta;
            else if (stat.Equals("Haste", StringComparison.OrdinalIgnoreCase) || stat.Equals("Speed", StringComparison.OrdinalIgnoreCase)) ctx.Source.Haste += delta;
            else if (stat.Equals("CritRating", StringComparison.OrdinalIgnoreCase) || stat.Equals("Crit", StringComparison.OrdinalIgnoreCase)) ctx.Source.CritRating += delta;
            else if (stat.Equals("Block", StringComparison.OrdinalIgnoreCase)) ctx.Source.Block += delta;
            else if (stat.Equals("DodgeRating", StringComparison.OrdinalIgnoreCase) || stat.Equals("Dodge", StringComparison.OrdinalIgnoreCase)) ctx.Source.DodgeRating += delta;
            else if (stat.Equals("ParryRating", StringComparison.OrdinalIgnoreCase) || stat.Equals("Parry", StringComparison.OrdinalIgnoreCase)) ctx.Source.ParryRating += delta;
        }

        private static bool IsHostile(string effectType)
            => effectType.Equals("Damage", StringComparison.OrdinalIgnoreCase)
               || effectType.Equals("DoT", StringComparison.OrdinalIgnoreCase)
               || effectType.Equals("Debuff", StringComparison.OrdinalIgnoreCase)
               || effectType.Equals("CC", StringComparison.OrdinalIgnoreCase);
    }
}
