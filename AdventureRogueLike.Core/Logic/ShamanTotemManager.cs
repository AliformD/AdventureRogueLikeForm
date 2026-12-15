using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Manages active totems for the Shaman class.
    /// Enforces a maximum of 2 active totems; placing a 3rd destroys the oldest.
    /// Handles totem HP, damage, and lifecycle.
    /// </summary>
    public class ShamanTotemManager
    {
        public const int MaxTotems = 2;
        public const int DefaultTotemHp = 20;

        public List<Totem> ActiveTotems { get; } = new();

        /// <summary>
        /// Places a new totem. If at max capacity, destroys the oldest totem first.
        /// Returns the newly created Totem.
        /// </summary>
        public Totem PlaceTotem(string name, int duration, CombatEngine engine, List<LogEntry> log)
        {
            // If already at max, destroy oldest
            while (ActiveTotems.Count >= MaxTotems)
            {
                var oldest = ActiveTotems[0];
                DestroyTotem(oldest.Name, engine, log);
            }

            var effect = new ActiveEffect(name, "totem", 0, duration, true)
            {
                SkipNextTick = true,
                Description = $"Totem: {name}"
            };
            engine.PlayerEffects.Add(effect);

            var totem = new Totem(name, duration, effect, DefaultTotemHp);
            ActiveTotems.Add(totem);

            log.Add(new LogEntry($"     → {name} placed! (HP: {totem.Hp}, Duration: {duration} rounds)", LogLevel.System));
            return totem;
        }

        /// <summary>
        /// Destroys a totem by name, removing its associated effect.
        /// </summary>
        public void DestroyTotem(string name, CombatEngine engine, List<LogEntry> log)
        {
            var totem = ActiveTotems.FirstOrDefault(t =>
                string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
            if (totem == null) return;

            ActiveTotems.Remove(totem);
            engine.PlayerEffects.Remove(totem.AssociatedEffect);
            log.Add(new LogEntry($"  {name} is destroyed!", LogLevel.System));
        }

        /// <summary>
        /// Deals damage to a totem. If HP reaches 0, the totem is destroyed.
        /// Returns true if the totem was destroyed.
        /// </summary>
        public bool DamageTotem(string name, int damage, CombatEngine engine, List<LogEntry> log)
        {
            var totem = ActiveTotems.FirstOrDefault(t =>
                string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
            if (totem == null) return false;

            totem.Hp = Math.Max(0, totem.Hp - damage);
            log.Add(new LogEntry($"  {name} takes {damage} damage! ({totem.Hp}/{totem.MaxHp} HP)", LogLevel.EnemyAttack));

            if (totem.Hp <= 0)
            {
                DestroyTotem(name, engine, log);
                return true;
            }
            return false;
        }

        public Totem? GetTotem(string name)
            => ActiveTotems.FirstOrDefault(t =>
                string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

        public bool IsTotemActive(string name)
            => ActiveTotems.Any(t =>
                string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Decrements totem durations and removes expired totems.
        /// </summary>
        public void TickTotems(CombatEngine engine, List<LogEntry> log)
        {
            var expired = new List<Totem>();
            foreach (var totem in ActiveTotems)
            {
                totem.TurnsLeft--;
                if (totem.TurnsLeft <= 0)
                    expired.Add(totem);
            }

            foreach (var totem in expired)
            {
                DestroyTotem(totem.Name, engine, log);
                log.Add(new LogEntry($"  {totem.Name} has expired.", LogLevel.Dim));
            }
        }
    }
}
