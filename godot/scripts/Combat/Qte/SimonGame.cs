using System.Collections.Generic;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Memory: arrows flash one by one, then they hide and you repeat them with the arrow keys (or WASD).</summary>
public sealed class SimonGame : QteGame
{
    public override bool NeedsRoom => true;
    private readonly List<int> _seq = new();
    private int _at;
    private double _showEnd, _limit, _lit;
    private int _litDir = -1;
    private bool _yourTurn;

    public override float PromptOffsetY => 150;

    public override string Start()
    {
        for (int i = 0; i < QteTiming.SimonLength(Mode); i++)
        {
            int d;
            do d = Rng.Next(4); while (_seq.Count > 0 && d == _seq[^1]);   // no double flashes: they're hard to see
            _seq.Add(d);
        }
        _showEnd = _seq.Count * QteTiming.SimonFlashSeconds + 0.2;
        _limit = QteTiming.SimonSeconds(Mode);
        return QteCatalog.Info(QtePrompt.Simon).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        int arrow = ArrowOf(e);
        if (arrow < 0) return IsButton(e);
        if (!_yourTurn) { Finish(ReactionResult.Miss, "Wait for your turn"); return true; }
        _litDir = arrow; _lit = 0.18;
        if (arrow != _seq[_at]) { Finish(ReactionResult.Miss, "Wrong arrow"); return true; }
        _at++;
        Sound(SoundRole.ButtonHover);
        if (_at >= _seq.Count) Finish(QteTiming.JudgeRace(true, T - _showEnd, _limit, Mode), "Too slow");
        return true;
    }

    public override void Tick(double delta)
    {
        _lit -= delta;
        if (!_yourTurn)
        {
            int i = (int)(T / QteTiming.SimonFlashSeconds);
            double inFlash = T % QteTiming.SimonFlashSeconds;
            _litDir = i < _seq.Count && inFlash < QteTiming.SimonFlashSeconds * 0.7 ? _seq[i] : -1;
            if (T >= _showEnd) { _yourTurn = true; _litDir = -1; SetHowTo("Your turn! Repeat them"); }
            return;
        }
        if (T - _showEnd > _limit) Finish(ReactionResult.Miss, "Too slow");
    }

    public override void Draw()
    {
        // Four arrow pads in a cross, like a d-pad.
        Host.DrawCircle(Center, 128, new Color(0, 0, 0, 0.65f));
        bool showLit = _yourTurn ? _lit > 0 : true;
        for (int d = 0; d < 4; d++)
        {
            var c = Center + Dirs[d] * 78;
            bool lit = showLit && _litDir == d;
            Host.DrawCircle(c, 40, lit ? Look.WowYellow : new Color(Tint, 0.25f));
            Ring(c, 40, lit ? Colors.White : Tint, 3);
            Arrow(c, Dirs[d], 22, lit ? Colors.Black : Look.Text);
        }
        // Progress dots under the pad.
        for (int i = 0; i < _seq.Count; i++)
        {
            var p = Center + new Vector2((i - (_seq.Count - 1) / 2f) * 22, 140);
            Host.DrawCircle(p, 7, i < _at ? Look.HpGreen : new Color(Look.Text, 0.35f));
        }
        if (_yourTurn) TimeBar(Center + new Vector2(-90, 124), 180, 1 - (T - _showEnd) / _limit);
    }
}
