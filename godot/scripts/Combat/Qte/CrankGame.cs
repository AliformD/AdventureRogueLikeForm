using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Crank: circle the mouse around the target, round and round, either way. Full turns fill the meter.</summary>
public sealed class CrankGame : QteGame
{
    public override bool NeedsRoom => true;
    private double _turns, _net, _limit, _need;
    private float _lastAngle;
    private bool _started;

    public override float PromptOffsetY => 150;

    public override string Start()
    {
        _limit = QteTiming.CrankSeconds(Mode);
        _need = QteTiming.CrankTurns(Mode);
        return QteCatalog.Info(QtePrompt.Crank).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        if (e is InputEventMouseMotion)
        {
            var off = Mouse - Center;
            if (off.Length() < 25) return true;   // too close to the middle to tell the angle
            float a = off.Angle();
            if (_started)
            {
                float step = Mathf.Wrap(a - _lastAngle, -Mathf.Pi, Mathf.Pi);
                _net += step / Mathf.Tau;              // either direction counts, but wiggling back and forth cancels out
                _turns = System.Math.Abs(_net);
                if (_turns >= _need) Finish(QteTiming.JudgeRace(true, T, _limit, Mode, 0.65), "Too slow");
            }
            _lastAngle = a;
            _started = true;
            return true;
        }
        return IsButton(e);
    }

    public override void Tick(double delta)
    {
        if (T > _limit) Finish(ReactionResult.Miss, $"Too slow ({_turns:0.0}/{_need:0} turns)");
    }

    public override void Draw()
    {
        Host.DrawCircle(Center, 120, new Color(0, 0, 0, 0.45f));
        Ring(Center, 100, new Color(Tint, 0.5f), 3);
        float k = Mathf.Clamp((float)(_turns / _need), 0, 1);
        Host.DrawArc(Center, 100, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * k, 64, k > 0.8f ? Look.WowYellow : Tint, 14, true);
        // Arrows chasing each other round the ring, to show the motion.
        for (int i = 0; i < 3; i++)
        {
            float a = (float)(T * 5) + i * Mathf.Tau / 3;
            var p = Center + Vector2.Right.Rotated(a) * 126;
            Arrow(p, Vector2.Down.Rotated(a), 12, new Color(Look.WowYellow, 0.8f));
        }
        Text(Center + new Vector2(0, -2), $"{System.Math.Min(_turns, _need):0.0} / {_need:0}", 24, Look.WowYellow);
        TimeBar(Center + new Vector2(-80, 142), 160, 1 - T / _limit);
    }
}
