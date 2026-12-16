using System.Collections.Generic;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Combo: press the arrow keys shown (or WASD), in order, before the time runs out.</summary>
public sealed class ComboGame : QteGame
{
    public override bool NeedsRoom => true;
    private readonly List<int> _combo = new();
    private int _at;

    public override string Start()
    {
        for (int i = 0; i < QteTiming.ComboLength(Mode); i++) _combo.Add(Rng.Next(4));
        return QteCatalog.Info(QtePrompt.Combo).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        int arrow = ArrowOf(e);
        if (arrow < 0) return IsButton(e);
        if (arrow != _combo[_at]) { Finish(ReactionResult.Miss, "Wrong arrow"); return true; }
        _at++;
        Sound(SoundRole.ButtonHover);
        if (_at >= _combo.Count) Finish(QteTiming.JudgeCombo(true, T, Mode), "Too slow");
        return true;
    }

    public override void Tick(double delta)
    {
        if (T > QteTiming.ComboSeconds(Mode)) Finish(ReactionResult.Miss, "Too slow");
    }

    public override void Draw()
    {
        float box = 64, gap = 14;
        float total = _combo.Count * box + (_combo.Count - 1) * gap;
        var c = FitOnScreen(Center, new Vector2(total / 2 + 16, box));
        float x0 = c.X - total / 2, y = Center.Y - box / 2;
        Host.DrawRect(new Rect2(x0 - 16, y - 16, total + 32, box + 46), new Color(0, 0, 0, 0.7f));
        for (int i = 0; i < _combo.Count; i++)
        {
            var r = new Rect2(x0 + i * (box + gap), y, box, box);
            bool done = i < _at, current = i == _at;
            Host.DrawRect(r, done ? new Color(Look.HpGreen, 0.8f) : current ? new Color(Tint, 0.35f) : new Color(0.15f, 0.12f, 0.1f, 0.9f));
            Host.DrawRect(r, current ? Look.WowYellow : Tint.Darkened(0.3f), false, current ? 4 : 2);
            Arrow(r.GetCenter(), Dirs[_combo[i]], 22, done ? Colors.White : current ? Look.WowYellow : Look.Text);
        }
        TimeBar(new Vector2(x0, y + box + 12), total, 1 - T / QteTiming.ComboSeconds(Mode));
    }
}
