using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Quick Key: after a short wait a letter key flashes up. Press that exact key, fast. Any other key misses.</summary>
public sealed class QuickKeyGame : QteGame
{
    private double _flashAt;
    private char _key;
    private bool _shown;

    public override string Start()
    {
        var (min, max) = QteTiming.DodgeDelay(BigHit);
        _flashAt = min + Rng.NextDouble() * (max - min);
        _key = QteTiming.QuickKeys[Rng.Next(QteTiming.QuickKeys.Length)];
        return QteCatalog.Info(QtePrompt.QuickKey).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        char letter = LetterOf(e);
        bool anyKey = letter != '\0' || ArrowOf(e) >= 0;
        if (!anyKey) return IsButton(e);
        if (T < _flashAt) { Finish(ReactionResult.Miss, "Too early"); return true; }
        Finish(QteTiming.JudgeDodge(T - _flashAt, letter == _key, Mode, BigHit), letter == _key ? "Too slow" : "Wrong key");
        return true;
    }

    public override void Tick(double delta)
    {
        if (T > _flashAt + QteTiming.DodgeReaction(Mode, BigHit).good) Finish(ReactionResult.Miss, "Too slow");
        else if (T >= _flashAt && !_shown) { _shown = true; SetHowTo($"NOW!  Press {_key}"); }
    }

    public override void Draw()
    {
        var box = new Rect2(Center - new Vector2(56, 56), new Vector2(112, 112));
        if (T < _flashAt)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin((float)(T * 14));
            Host.DrawRect(box, new Color(0, 0, 0, 0.6f));
            Host.DrawRect(box, new Color(Tint, 0.4f + pulse * 0.5f), false, 4);
            Text(Center, "?", 64, new Color(Look.Text, 0.6f));
            return;
        }
        // A keyboard key cap.
        Host.DrawRect(box.Grow(6), new Color(0, 0, 0, 0.7f));
        Host.DrawRect(box, Look.Panel2);
        Host.DrawRect(new Rect2(box.Position + new Vector2(0, 96), new Vector2(112, 16)), Look.Panel);
        Host.DrawRect(box, Look.WowYellow, false, 5);
        Text(Center + new Vector2(0, -6), _key.ToString(), 72, Look.WowYellow);
    }
}
