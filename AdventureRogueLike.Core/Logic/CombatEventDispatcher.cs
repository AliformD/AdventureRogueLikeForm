using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    public class CombatEventDispatcher
    {
        private readonly List<ICombatListener> _listeners = new();

        public void RegisterListener(ICombatListener listener)
        {
            if (!_listeners.Contains(listener))
                _listeners.Add(listener);
        }

        public void UnregisterListener(ICombatListener listener)
        {
            _listeners.Remove(listener);
        }

        public void ClearListeners()
        {
            _listeners.Clear();
        }

        public void Publish(CombatEventType eventType, CombatEvent evt)
        {
            foreach (var listener in _listeners)
            {
                listener.OnEvent(eventType, evt);
            }
        }
    }
}
