using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Dodge: wait for the arrow to flash, then press that arrow (or WASD), fast.</summary>
public sealed class DodgeGame : QteGame
{
    private double _flashAt;
    private int _dir;
    private bool _shown;

    public override string Start()
    {
        var (min, max) = QteTiming.DodgeDelay(BigHit);
        _flashAt = min + Rng.NextDouble() * (max - min);
        _dir = Rng.Next(4);
        return QteCatalog.Info(QtePrompt.Dodge).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        int arrow = ArrowOf(e);
        if (arrow < 0) return IsButton(e);
        if (T < _flashAt) { Finish(ReactionResult.Miss, "Too early"); return true; }
        Finish(QteTiming.JudgeDodge(T - _flashAt, arrow == _dir, Mode, BigHit), arrow == _dir ? "Too slow" : "Wrong way");
        return true;
    }

    public override void Tick(double delta)
    {
        if (T > _flashAt + QteTiming.DodgeReaction(Mode, BigHit).good) Finish(ReactionResult.Miss, "Too slow");
        else if (T >= _flashAt && !_shown) { _shown = true; SetHowTo("NOW!  Press that arrow"); }
    }

    public override void Draw()
    {
        Host.DrawCircle(Center, 68, new Color(0, 0, 0, 0.55f));
        if (T < _flashAt)
        {
            // Wind-up: a red ring that pulses faster and faster.
            float pulse = 0.5f + 0.5f * Mathf.Sin((float)(T * (8 + T * 10)));
            Ring(Center, 62 + pulse * 10, new Color(Look.RedLight, 0.5f + pulse * 0.5f), 5);
            return;
        }
        Ring(Center, 64, Look.WowYellow, 5);
        Arrow(Center, Dirs[_dir], 46, Look.WowYellow);
    }
}
