using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Weak Spot: after a moment a glowing spot appears somewhere on the target. Click it, fast.</summary>
public sealed class WeakSpotGame : QteGame
{
    private const float SpotRadius = 30;
    private double _showAt;
    private Vector2 _spot;
    private bool _shown;

    public override float PromptOffsetY => 150;

    public override string Start()
    {
        var (min, max) = QteTiming.DodgeDelay(BigHit);
        _showAt = min + Rng.NextDouble() * (max - min);
        float angle = (float)(Rng.NextDouble() * Mathf.Tau), dist = 40 + (float)Rng.NextDouble() * 70;
        _spot = FitOnScreen(Center + Vector2.Right.Rotated(angle) * dist, new Vector2(SpotRadius, SpotRadius));
        return QteCatalog.Info(QtePrompt.WeakSpot).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        if (!ClickDown(e)) return IsButton(e);
        if (T < _showAt) { Finish(ReactionResult.Miss, "Too early"); return true; }
        bool hit = Mouse.DistanceTo(_spot) <= SpotRadius + 8;   // a little extra so the edge counts
        Finish(QteTiming.JudgeClick(T - _showAt, hit, Mode), hit ? "Too slow" : "Missed the spot");
        return true;
    }

    public override void Tick(double delta)
    {
        var (_, good) = QteTiming.DodgeReaction(Mode, false);
        if (T > _showAt + good * 1.3) Finish(ReactionResult.Miss, "Too slow");
        else if (T >= _showAt && !_shown) { _shown = true; SetHowTo("CLICK IT!"); }
    }

    public override void Draw()
    {
        Ring(Center, 130, new Color(Tint, 0.35f), 3);
        if (T < _showAt)
        {
            // A searching crosshair sweeping round the target.
            var p = Center + Vector2.Right.Rotated((float)(T * 7)) * 80;
            Ring(p, 18, new Color(Look.Text, 0.5f), 2);
            return;
        }
        float pulse = 0.5f + 0.5f * Mathf.Sin((float)(T * 20));
        Host.DrawCircle(_spot, SpotRadius + 10 + pulse * 6, new Color(Look.RedLight, 0.35f));
        Host.DrawCircle(_spot, SpotRadius, Look.RedLight);
        Ring(_spot, SpotRadius, Look.WowYellow, 4);
        Host.DrawLine(_spot - new Vector2(14, 0), _spot + new Vector2(14, 0), Colors.White, 3);
        Host.DrawLine(_spot - new Vector2(0, 14), _spot + new Vector2(0, 14), Colors.White, 3);
    }
}
