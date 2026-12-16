using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>
/// Balance (like reeling in a fish): a needle drifts and gets shoved around. Hold A / D (or Left / Right)
/// to keep it inside the zone. The share of time spent inside decides the result.
/// </summary>
public sealed class BalanceGame : QteGame
{
    public override bool NeedsRoom => true;
    private const float Width = 440;
    private double _pos = 0.5, _vel, _push, _inside, _gust;
    private bool _left, _right;

    public override float PromptOffsetY => 100;

    public override string Start()
    {
        _vel = Rng.NextDouble() < 0.5 ? -0.35 : 0.35;
        return QteCatalog.Info(QtePrompt.Balance).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        if (e is InputEventKey k && !k.Echo)
        {
            if (k.Keycode is Key.A or Key.Left) { _left = k.Pressed; return true; }
            if (k.Keycode is Key.D or Key.Right) { _right = k.Pressed; return true; }
        }
        return IsButton(e);
    }

    public override void Tick(double delta)
    {
        // Random shoves every so often, stronger on Hard.
        _gust -= delta;
        if (_gust <= 0)
        {
            _gust = 0.35 + Rng.NextDouble() * 0.4;
            _vel += (Rng.NextDouble() - 0.5) * (Mode == QteMode.Hard ? 1.6 : 1.2);
        }
        _push = (_right ? 1 : 0) - (_left ? 1 : 0);
        _vel += _push * 2.4 * delta;
        _vel *= System.Math.Pow(0.6, delta);   // a little drag so it can be steadied
        _pos += _vel * delta;
        if (_pos < 0) { _pos = 0; _vel = -_vel * 0.4; }
        if (_pos > 1) { _pos = 1; _vel = -_vel * 0.4; }
        if (System.Math.Abs(_pos - 0.5) <= QteTiming.BalanceZone(Mode)) _inside += delta;
        if (T >= QteTiming.BalanceSeconds) Finish(QteTiming.JudgeScore(_inside / QteTiming.BalanceSeconds, Mode), "Lost your balance");
    }

    public override void Draw()
    {
        var c = FitOnScreen(Center, new Vector2(Width / 2 + 10, 0));
        var bar = new Rect2(c.X - Width / 2, Center.Y + 46, Width, 30);
        Host.DrawRect(bar.Grow(5), new Color(0, 0, 0, 0.8f));
        Host.DrawRect(bar, Look.Rgb(60, 20, 18));
        float zone = (float)QteTiming.BalanceZone(Mode) * Width;
        bool inside = System.Math.Abs(_pos - 0.5) <= QteTiming.BalanceZone(Mode);
        Host.DrawRect(new Rect2(bar.GetCenter().X - zone, bar.Position.Y, zone * 2, bar.Size.Y), inside ? new Color(Look.HpGreen, 0.85f) : new Color(Look.HpGreen, 0.4f));
        Host.DrawRect(bar, Tint, false, 2);
        float x = bar.Position.X + (float)_pos * Width;
        Host.DrawRect(new Rect2(x - 5, bar.Position.Y - 14, 10, bar.Size.Y + 28), Colors.White);
        Host.DrawRect(new Rect2(x - 5, bar.Position.Y - 14, 10, bar.Size.Y + 28), Colors.Black, false, 2);
        Text(new Vector2(bar.Position.X - 22, bar.GetCenter().Y), "A", 22, _left ? Look.WowYellow : Look.TextDim);
        Text(new Vector2(bar.End.X + 22, bar.GetCenter().Y), "D", 22, _right ? Look.WowYellow : Look.TextDim);
        TimeBar(bar.Position + new Vector2(0, 40), Width, 1 - T / QteTiming.BalanceSeconds);
    }
}
