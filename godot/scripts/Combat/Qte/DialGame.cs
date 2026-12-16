using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Dial (lock pick): a needle spins around the portrait. Press Space (or click) as it passes the gold notch.</summary>
public sealed class DialGame : QteGame
{
    private const float Radius = 92;
    private double _notch, _start;

    public override float PromptOffsetY => 112;

    public override string Start()
    {
        _start = Rng.NextDouble();
        // At least half a turn away, so there is time to see it coming.
        _notch = (_start + 0.5 + Rng.NextDouble() * 0.4) % 1.0;
        return QteCatalog.Info(QtePrompt.Dial).HowTo;
    }

    private double Needle => (_start + T / QteTiming.DialTurnSeconds) % 1.0;

    public override bool Input(InputEvent e)
    {
        if (!PressDown(e)) return PressUp(e);
        Finish(QteTiming.JudgeDial(Needle, _notch, Mode, BigHit), "Missed the notch");
        return true;
    }

    public override void Tick(double delta)
    {
        if (T > QteTiming.DialTurnSeconds * 2.2) Finish(ReactionResult.Miss, "No press");
    }

    private Vector2 At(double turns, float r) => Center + Vector2.Up.Rotated((float)(turns * Mathf.Tau)) * r;

    public override void Draw()
    {
        Host.DrawCircle(Center, Radius + 12, new Color(0, 0, 0, 0.55f));
        Ring(Center, Radius, new Color(Tint, 0.8f), 4);
        var (perfect, good) = QteTiming.Windows(Mode, BigHit);
        float g = (float)(good / QteTiming.DialTurnSeconds * Mathf.Tau), p = (float)(perfect / QteTiming.DialTurnSeconds * Mathf.Tau);
        float a = (float)(_notch * Mathf.Tau) - Mathf.Pi / 2;
        Host.DrawArc(Center, Radius, a - g, a + g, 24, new Color(Tint, 0.9f), 14, true);
        Host.DrawArc(Center, Radius, a - p, a + p, 16, Look.WowYellow, 18, true);
        // Ticks around the dial.
        for (int i = 0; i < 12; i++) Host.DrawLine(At(i / 12.0, Radius - 10), At(i / 12.0, Radius - 2), new Color(Look.Text, 0.5f), 2);
        Host.DrawLine(Center, At(Needle, Radius + 8), Colors.White, 5, true);
        Host.DrawCircle(Center, 8, Colors.White);
    }
}
