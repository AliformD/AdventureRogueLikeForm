using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Sweep (golf swing): a marker swings back and forth along a bar. Press Space (or click) in the gold zone.</summary>
public sealed class SweepGame : QteGame
{
    public override bool NeedsRoom => true;
    private const float Width = 420, Height = 34;
    private double _target;

    public override float PromptOffsetY => 112;

    public override string Start()
    {
        _target = 0.25 + Rng.NextDouble() * 0.6;
        return QteCatalog.Info(QtePrompt.Sweep).HowTo;
    }

    private double Pos => QteTiming.SweepPosition(T);

    public override bool Input(InputEvent e)
    {
        if (!PressDown(e)) return PressUp(e);
        Finish(QteTiming.JudgeSweep(Pos, _target, Mode, BigHit), "Missed the zone");
        return true;
    }

    public override void Tick(double delta)
    {
        if (T > QteTiming.SweepCrossSeconds * 4) Finish(ReactionResult.Miss, "No press");
    }

    public override void Draw()
    {
        var c = FitOnScreen(Center, new Vector2(Width / 2 + 10, 0));
        var bar = new Rect2(c.X - Width / 2, Center.Y + 52, Width, Height);
        Host.DrawRect(bar.Grow(5), new Color(0, 0, 0, 0.8f));
        Host.DrawRect(bar, new Color(0.12f, 0.1f, 0.08f));
        var (perfect, good) = QteTiming.Windows(Mode, BigHit);
        float gw = (float)(good / QteTiming.SweepCrossSeconds) * Width, pw = (float)(perfect / QteTiming.SweepCrossSeconds) * Width;
        float mid = bar.Position.X + (float)_target * Width;
        Host.DrawRect(new Rect2(mid - gw, bar.Position.Y, gw * 2, Height), new Color(Tint, 0.35f));
        Host.DrawRect(new Rect2(mid - pw, bar.Position.Y, pw * 2, Height), new Color(Look.WowYellow, 0.8f));
        Host.DrawRect(bar, Tint, false, 2);
        // The marker: a tall white needle.
        float x = bar.Position.X + (float)Pos * Width;
        Host.DrawRect(new Rect2(x - 4, bar.Position.Y - 12, 8, Height + 24), Colors.White);
        Host.DrawRect(new Rect2(x - 4, bar.Position.Y - 12, 8, Height + 24), Colors.Black, false, 2);
    }
}
