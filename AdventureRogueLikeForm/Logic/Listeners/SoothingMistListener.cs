using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Soothing Mist HoT tick listener:
    /// When the Soothing Mist HoT ticks, 15% chance to add a Chi stack
    /// if Chi already exists on the Monk.
    /// </summary>
    public class SoothingMistListener : ICombatListener
    {
        private readonly Random _rng = GameRandom.Create("Combat:Soothing");

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.BeforeEffectTick)
                return;

            var fx = evt.Status;
            if (fx == null || !string.Equals(fx.Name, "Soothing Mist HoT",
                    StringComparison.OrdinalIgnoreCase))
                return;

            // Only generate Chi if Chi already exists on the Monk
            if (!ChiHelper.HasChi(evt.SourceEngine!, 1))
                return;

            if (_rng.NextDouble() < 0.15)
            {
                var log = evt.Context?.Log ?? new System.Collections.Generic.List<LogEntry>();
                ChiHelper.AddChi(evt.SourceEngine!, log);
            }
        }
    }
}
