using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Ring: a ring shrinks onto a circle. Press Space (or click) as it closes.</summary>
public sealed class RingGame : QteGame
{
    private const float StartRadius = 160f, TargetRadius = 58f;
    private double _closeAt, _lateLimit;

    public override string Start()
    {
        _closeAt = QteTiming.RingSeconds(Kind, BigHit);
        _lateLimit = QteTiming.LateLimit(Mode, BigHit);
        return QteCatalog.Info(QtePrompt.Ring).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        if (PressDown(e)) { Finish(QteTiming.Judge(T - _closeAt, Mode, BigHit), T < _closeAt ? "Too early" : "Too late"); return true; }
        return PressUp(e);
    }

    public override void Tick(double delta)
    {
        if (T > _closeAt + _lateLimit) Finish(ReactionResult.Miss, "No press");
    }

    public override void Draw()
    {
        // The fixed target circle, with a dark fill so it reads on any portrait.
        Host.DrawCircle(Center, TargetRadius, new Color(0, 0, 0, 0.35f));
        Ring(Center, TargetRadius, Tint, 6);
        // The closing ring: from big to the target size at the close moment, then a little past it.
        float k = (float)(T / _closeAt);
        float r = Mathf.Max(TargetRadius * 0.6f, Mathf.Lerp(StartRadius, TargetRadius, k));
        Ring(Center, r, k >= 0.85f ? Look.WowYellow : Colors.White, 5);
    }
}
