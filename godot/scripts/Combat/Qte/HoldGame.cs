using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Hold: hold Space (or the mouse button), a bar fills, let go on the gold mark.</summary>
public sealed class HoldGame : QteGame
{
    private const float BarWidth = 340f, BarHeight = 26f;
    private double _target, _fill;
    private bool _holding;

    public override float PromptOffsetY => 128;

    public override string Start()
    {
        _target = QteTiming.HoldTarget(Rng);
        return QteCatalog.Info(QtePrompt.Hold).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        if (PressDown(e) && !_holding) { _holding = true; return true; }
        if (PressUp(e) && _holding)
        {
            _holding = false;
            Finish(QteTiming.JudgeHold(_fill, _target, Mode, BigHit), _fill < _target ? "Let go too soon" : "Held too long");
            return true;
        }
        return IsButton(e);
    }

    public override void Tick(double delta)
    {
        if (_holding)
        {
            _fill += delta / QteTiming.HoldFillSeconds;
            if (_fill >= 1) { _fill = 1; Finish(ReactionResult.Miss, "Held too long"); }
        }
        else if (T > 2.5) Finish(ReactionResult.Miss, "No press");
    }

    public override void Draw()
    {
        var c = FitOnScreen(Center, new Vector2(BarWidth / 2 + 8, 0));
        var bar = new Rect2(c.X - BarWidth / 2, Center.Y + 72, BarWidth, BarHeight);
        Host.DrawRect(bar.Grow(4), new Color(0, 0, 0, 0.75f));
        // The Good zone (dim) and the Perfect zone (bright) around the mark, same windows as the ring.
        var (perfect, good) = QteTiming.Windows(Mode, BigHit);
        float pw = (float)(perfect / QteTiming.HoldFillSeconds) * BarWidth, gw = (float)(good / QteTiming.HoldFillSeconds) * BarWidth;
        float mark = bar.Position.X + (float)_target * BarWidth;
        Host.DrawRect(new Rect2(mark - gw, bar.Position.Y, gw * 2, BarHeight), new Color(Tint, 0.25f));
        Host.DrawRect(new Rect2(mark - pw, bar.Position.Y, pw * 2, BarHeight), new Color(Look.WowYellow, 0.55f));
        Host.DrawRect(new Rect2(bar.Position, new Vector2((float)_fill * BarWidth, BarHeight)), _holding ? Colors.White : new Color(1, 1, 1, 0.5f));
        Host.DrawLine(new Vector2(mark, bar.Position.Y - 8), new Vector2(mark, bar.End.Y + 8), Look.WowYellow, 3);
        Host.DrawRect(bar, Tint, false, 2);
        // A small pulse on the portrait so the eye knows where the prompt belongs.
        Ring(Center, 58, new Color(Tint, 0.6f), 4);
    }
}
