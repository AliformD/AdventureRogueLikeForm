using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Mash: press Space (or click) as fast as you can to fill the bar before time runs out.</summary>
public sealed class MashGame : QteGame
{
    public override bool NeedsRoom => true;
    private int _presses, _need;
    private double _limit, _bump;

    public override float PromptOffsetY => 132;

    public override string Start()
    {
        _need = QteTiming.MashPresses(Mode);
        _limit = QteTiming.MashSeconds(Mode);
        return QteCatalog.Info(QtePrompt.Mash).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        if (!PressDown(e)) return IsButton(e);
        _presses++;
        _bump = 1;
        Sound(SoundRole.ButtonHover);
        if (_presses >= _need) Finish(QteTiming.JudgeRace(true, T, _limit, Mode, 0.65), "Too slow");
        return true;
    }

    public override void Tick(double delta)
    {
        _bump = Mathf.Max(0, (float)(_bump - delta * 6));
        if (T > _limit) Finish(ReactionResult.Miss, $"Too slow ({_presses}/{_need})");
    }

    public override void Draw()
    {
        // A big button that squashes on every press, and a power bar.
        float s = 1f - 0.12f * (float)_bump;
        Host.DrawCircle(Center, 66 * s, new Color(0, 0, 0, 0.6f));
        Host.DrawCircle(Center, 56 * s, new Color(Tint, 0.85f));
        Ring(Center, 60 * s, Look.WowYellow, 4);
        Text(Center, "SPACE", (int)(24 * s), Colors.Black);
        var c = FitOnScreen(Center, new Vector2(170, 0));
        var bar = new Rect2(c.X - 160, Center.Y + 80, 320, 26);
        Host.DrawRect(bar.Grow(4), new Color(0, 0, 0, 0.75f));
        float k = Mathf.Clamp(_presses / (float)_need, 0, 1);
        Host.DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * k, bar.Size.Y)), k > 0.8f ? Look.WowYellow : Tint);
        Host.DrawRect(bar, Tint, false, 2);
        TimeBar(bar.Position + new Vector2(0, 34), bar.Size.X, 1 - T / _limit);
    }
}
