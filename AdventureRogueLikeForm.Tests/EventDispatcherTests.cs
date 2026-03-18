using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

public class EventDispatcherTests
{
    private class RecordingListener : ICombatListener
    {
        public List<CombatEventType> ReceivedEvents { get; } = new();

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            ReceivedEvents.Add(eventType);
        }
    }

    [Fact]
    public void Publish_DeliversEventToRegisteredListener()
    {
        var dispatcher = new CombatEventDispatcher();
        var listener = new RecordingListener();
        dispatcher.RegisterListener(listener);

        dispatcher.Publish(CombatEventType.SpellHit, new CombatEvent { Type = CombatEventType.SpellHit });

        Assert.Single(listener.ReceivedEvents);
        Assert.Equal(CombatEventType.SpellHit, listener.ReceivedEvents[0]);
    }

    [Fact]
    public void Publish_DeliversEventsInRegistrationOrder()
    {
        var dispatcher = new CombatEventDispatcher();
        var order = new List<string>();

        var listenerA = new OrderTrackingListener("A", order);
        var listenerB = new OrderTrackingListener("B", order);

        dispatcher.RegisterListener(listenerA);
        dispatcher.RegisterListener(listenerB);

        dispatcher.Publish(CombatEventType.TurnStart, new CombatEvent { Type = CombatEventType.TurnStart });

        Assert.Equal(new[] { "A", "B" }, order);
    }

    [Fact]
    public void UnregisterListener_StopsDelivery()
    {
        var dispatcher = new CombatEventDispatcher();
        var listener = new RecordingListener();
        dispatcher.RegisterListener(listener);
        dispatcher.UnregisterListener(listener);

        dispatcher.Publish(CombatEventType.TurnEnd, new CombatEvent { Type = CombatEventType.TurnEnd });

        Assert.Empty(listener.ReceivedEvents);
    }

    [Fact]
    public void ClearListeners_RemovesAll()
    {
        var dispatcher = new CombatEventDispatcher();
        var listener = new RecordingListener();
        dispatcher.RegisterListener(listener);
        dispatcher.ClearListeners();

        dispatcher.Publish(CombatEventType.SpellHit, new CombatEvent { Type = CombatEventType.SpellHit });

        Assert.Empty(listener.ReceivedEvents);
    }

    [Fact]
    public void RegisterListener_DoesNotDuplicateSameInstance()
    {
        var dispatcher = new CombatEventDispatcher();
        var listener = new RecordingListener();
        dispatcher.RegisterListener(listener);
        dispatcher.RegisterListener(listener);

        dispatcher.Publish(CombatEventType.SpellHit, new CombatEvent { Type = CombatEventType.SpellHit });

        Assert.Single(listener.ReceivedEvents);
    }

    [Fact]
    public void Publish_PassesContextToListeners()
    {
        var dispatcher = new CombatEventDispatcher();
        ActionContext? received = null;
        var listener = new ContextCapturingListener(ctx => received = ctx);
        dispatcher.RegisterListener(listener);

        var context = new ActionContext { BaseDamage = 42 };
        dispatcher.Publish(CombatEventType.BeforeCritRoll, new CombatEvent
        {
            Type = CombatEventType.BeforeCritRoll,
            Context = context
        });

        Assert.NotNull(received);
        Assert.Equal(42, received!.BaseDamage);
    }

    private class OrderTrackingListener : ICombatListener
    {
        private readonly string _name;
        private readonly List<string> _order;

        public OrderTrackingListener(string name, List<string> order)
        {
            _name = name;
            _order = order;
        }

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            _order.Add(_name);
        }
    }

    private class ContextCapturingListener : ICombatListener
    {
        private readonly Action<ActionContext?> _callback;

        public ContextCapturingListener(Action<ActionContext?> callback)
        {
            _callback = callback;
        }

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            _callback(evt.Context);
        }
    }
}
