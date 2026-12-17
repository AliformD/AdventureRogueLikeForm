using System;
using System.Threading;
using System.Threading.Tasks;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeGodot.Combat;

/// <summary>
/// Connects the rules code to the QTE ring on screen.
///
/// The rules code works out a whole round in one go, and asks "how did the player react?" in the middle
/// (ICombatReactions). The screen needs time to show a ring and wait for a key press. So, when QTEs are on,
/// the round runs on a helper thread: at each question the helper thread stops here and waits, the screen
/// (main thread) picks the question up, plays what already happened, shows the ring, and sends the answer back.
/// Only one side runs at a time, so they never touch the fight at the same moment.
/// </summary>
public sealed class QteBridge : ICombatReactions
{
    /// <summary>One question waiting for the screen.</summary>
    public sealed class Pending
    {
        public ReactionRequest Request { get; }
        internal readonly TaskCompletionSource<ReactionResult> Answered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal Pending(ReactionRequest request) => Request = request;
        public void Answer(ReactionResult result) => Answered.TrySetResult(result);
    }

    private readonly object _lock = new();
    private readonly int _mainThread = Environment.CurrentManagedThreadId;
    private Pending? _pending;
    private volatile bool _closed;
    private readonly Random _rng = new();   // its own dice, so the fight's seeded dice are not shifted

    /// <summary>
    /// The chance a hit shows a prompt (QtePacing.Chance, 72%). The rest of the time the hit just lands,
    /// with no bonus and no penalty. The --test-qte option sets this to 1 so every hit shows one.
    /// </summary>
    public double Chance { get; set; } = QtePacing.Chance;

    /// <summary>Called by the rules code (on the helper thread). Waits for the screen's answer.</summary>
    public ReactionResult React(ReactionRequest request)
    {
        // Safety: never wait on the main thread (it would freeze the game), and never after the screen closed.
        if (_closed || Environment.CurrentManagedThreadId == _mainThread) return ReactionResult.None;
        // Not every hit gets a prompt: keeps you alert instead of on autopilot.
        if (!QtePacing.Roll(_rng, Chance)) return ReactionResult.None;
        var pending = new Pending(request);
        lock (_lock) _pending = pending;
        // A ring lasts about 1-2 seconds; 30 s is only a guard against a stuck screen.
        return pending.Answered.Task.Wait(TimeSpan.FromSeconds(30)) ? pending.Answered.Task.Result : ReactionResult.Miss;
    }

    /// <summary>Called by the screen every frame while a round is being worked out.</summary>
    public bool TryTake(out Pending pending)
    {
        lock (_lock)
        {
            pending = _pending!;
            _pending = null;
            return pending != null;
        }
    }

    /// <summary>The screen is going away: answer anything still waiting so the helper thread can finish.</summary>
    public void Close()
    {
        _closed = true;
        lock (_lock) { _pending?.Answer(ReactionResult.None); _pending = null; }
    }
}
