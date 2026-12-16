using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Drag: grab the glowing rune (press and hold the mouse on it), drag it into the circle, let go.</summary>
public sealed class DragGame : QteGame
{
    public override bool NeedsRoom => true;
    private const float RuneRadius = 26, Inner = 22, Outer = 50;
    private Vector2 _rune, _goal;
    private bool _held;
    private double _limit;

    public override float PromptOffsetY => 160;

    public override string Start()
    {
        _limit = QteTiming.DragSeconds(Mode);
        // The goal is the target's portrait; the rune starts 170-230 px away in a random direction.
        _goal = Center;
        var dir = Vector2.Right.Rotated((float)(Rng.NextDouble() * Mathf.Tau));
        _rune = FitOnScreen(Center + dir * (170 + (float)Rng.NextDouble() * 60), new Vector2(RuneRadius + 10, RuneRadius + 10));
        if (_rune.DistanceTo(_goal) < 130) _rune = FitOnScreen(Center - dir * 200, new Vector2(RuneRadius + 10, RuneRadius + 10));
        return QteCatalog.Info(QtePrompt.Drag).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        if (ClickDown(e))
        {
            if (Mouse.DistanceTo(_rune) <= RuneRadius + 14) _held = true;
            return true;
        }
        if (e is InputEventMouseMotion && _held) { _rune = Mouse; return true; }
        if (ClickUp(e) && _held)
        {
            _held = false;
            _rune = Mouse;
            Finish(QteTiming.JudgeDrop(_rune.DistanceTo(_goal), Inner, Outer, T, Mode), "Missed the circle");
            return true;
        }
        return IsButton(e);
    }

    public override void Tick(double delta)
    {
        if (T > _limit) Finish(ReactionResult.Miss, "Too slow");
    }

    public override void Draw()
    {
        Host.DrawCircle(_goal, Outer, new Color(0, 0, 0, 0.5f));
        Ring(_goal, Outer, new Color(Tint, 0.9f), 4);
        Host.DrawCircle(_goal, Inner, new Color(Look.WowYellow, 0.35f));
        Ring(_goal, Inner, Look.WowYellow, 3);
        if (!_held)
        {
            // A dotted hint line from the rune to the circle.
            var d = _goal - _rune;
            for (float k = 0.1f; k < 0.9f; k += 0.08f) Host.DrawCircle(_rune + d * k, 3, new Color(Look.Text, 0.4f));
        }
        Host.DrawCircle(_rune, RuneRadius + (_held ? 4 : 0), new Color(Tint, 0.9f));
        Ring(_rune, RuneRadius + (_held ? 4 : 0), Colors.White, 3);
        // A diamond rune mark.
        Host.DrawColoredPolygon(new[] { _rune + new Vector2(0, -13), _rune + new Vector2(10, 0), _rune + new Vector2(0, 13), _rune + new Vector2(-10, 0) }, Colors.Black);
        TimeBar(_goal + new Vector2(-70, Outer + 14), 140, 1 - T / _limit);
    }
}
