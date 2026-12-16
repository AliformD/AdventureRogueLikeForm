using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Type It: type the word shown, letter by letter, before time runs out. A wrong letter misses.</summary>
public sealed class TypeWordGame : QteGame
{
    public override bool NeedsRoom => true;
    private string _word = "";
    private int _at;
    private double _limit;

    public override float PromptOffsetY => 100;

    public override string Start()
    {
        _word = QteTiming.PickWord(Kind, Mode, Rng);
        _limit = QteTiming.TypeSeconds(_word, Mode);
        return QteCatalog.Info(QtePrompt.TypeWord).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        char letter = LetterOf(e);
        if (letter == '\0') return IsButton(e) || ArrowOf(e) >= 0;
        if (letter != _word[_at]) { Finish(ReactionResult.Miss, "Wrong letter"); return true; }
        _at++;
        Sound(SoundRole.ButtonHover);
        if (_at >= _word.Length) Finish(QteTiming.JudgeRace(true, T, _limit, Mode), "Too slow");
        return true;
    }

    public override void Tick(double delta)
    {
        if (T > _limit) Finish(ReactionResult.Miss, "Too slow");
    }

    public override void Draw()
    {
        const float box = 52, gap = 8;
        float total = _word.Length * box + (_word.Length - 1) * gap;
        var c = FitOnScreen(Center, new Vector2(total / 2 + 16, 0));
        float x0 = c.X - total / 2, y = Center.Y - box / 2;
        Panel(new Rect2(x0 - 14, y - 14, total + 28, box + 42));
        for (int i = 0; i < _word.Length; i++)
        {
            var r = new Rect2(x0 + i * (box + gap), y, box, box);
            bool done = i < _at, current = i == _at;
            Host.DrawRect(r, done ? new Color(Look.HpGreen, 0.85f) : current ? new Color(Tint, 0.35f) : Look.Panel2);
            Host.DrawRect(r, current ? Look.WowYellow : Tint.Darkened(0.3f), false, current ? 4 : 2);
            Text(r.GetCenter(), _word[i].ToString(), 34, done ? Colors.White : current ? Look.WowYellow : Look.Text);
        }
        TimeBar(new Vector2(x0, y + box + 10), total, 1 - T / _limit);
    }
}
