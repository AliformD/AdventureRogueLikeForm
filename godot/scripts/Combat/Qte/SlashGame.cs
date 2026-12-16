using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>
/// Slash: a line with an arrow crosses the target. Press the mouse near the start, swipe along the arrow
/// past the far end and let go, in one quick motion. Wrong direction or too short misses.
/// </summary>
public sealed class SlashGame : QteGame
{
    public override bool NeedsRoom => true;
    private const float HalfLength = 120;
    private Vector2 _from, _to, _pressAt;
    private double _pressT;
    private bool _down;

    public override float PromptOffsetY => 150;

    public override string Start()
    {
        var mid = FitOnScreen(Center, new Vector2(HalfLength + 20, HalfLength + 20));
        // One of eight directions.
        var dir = Vector2.Right.Rotated(Rng.Next(8) * Mathf.Pi / 4);
        _from = mid - dir * HalfLength;
        _to = mid + dir * HalfLength;
        return QteCatalog.Info(QtePrompt.Slash).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        if (ClickDown(e)) { _down = true; _pressAt = Mouse; _pressT = T; return true; }
        if (ClickUp(e) && _down)
        {
            _down = false;
            var swipe = Mouse - _pressAt;
            var line = _to - _from;
            if (swipe.Length() < 20) return true;   // just a click: let them try again
            double angleOff = Mathf.RadToDeg(Mathf.Abs(swipe.AngleTo(line)));
            Finish(QteTiming.JudgeSlash(angleOff, swipe.Length() / line.Length(), T - _pressT, Mode),
                angleOff > 35 ? "Wrong way" : swipe.Length() / line.Length() < 0.6 ? "Too short" : "Too slow");
            return true;
        }
        return IsButton(e) || e is InputEventMouseMotion && _down;
    }

    public override void Tick(double delta)
    {
        if (T > QteTiming.SlashSeconds(Mode) && !_down) Finish(ReactionResult.Miss, "No slash");
        if (T > QteTiming.SlashSeconds(Mode) + 1.0) Finish(ReactionResult.Miss, "Too slow");
    }

    public override void Draw()
    {
        var dir = (_to - _from).Normalized();
        // Dashed guide line from start to end.
        float len = _from.DistanceTo(_to);
        for (float d = 0; d < len - 30; d += 26) Host.DrawLine(_from + dir * d, _from + dir * Mathf.Min(d + 14, len), new Color(Tint, 0.9f), 6, true);
        Host.DrawCircle(_from, 20, new Color(Tint, 0.9f));
        Ring(_from, 20, Colors.White, 3);
        float pulse = 0.5f + 0.5f * Mathf.Sin((float)(T * 12));
        Arrow(_to - dir * 10, dir, 26 + pulse * 4, Look.WowYellow);
        if (_down) Host.DrawLine(_pressAt, Mouse, Colors.White, 7, true);
        TimeBar(Center + new Vector2(-70, HalfLength + 34), 140, 1 - T / QteTiming.SlashSeconds(Mode));
    }
}
