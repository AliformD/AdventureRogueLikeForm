using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Whack: targets pop up one after another around the enemy. Click each one before it fades.</summary>
public sealed class WhackGame : QteGame
{
    public override bool NeedsRoom => true;
    private const float Radius = 30, Area = 150;
    private int _count, _index, _hits;
    private double _shownAt, _life;
    private Vector2 _spot;
    private Vector2 _area;
    private double _popFlash;
    private Vector2 _popAt;

    public override float PromptOffsetY => 175;

    public override string Start()
    {
        _count = QteTiming.WhackTargets(Mode);
        _life = QteTiming.WhackTargetSeconds(Mode);
        _area = FitOnScreen(Center, new Vector2(Area + Radius, Area * 0.75f + Radius + 40));   // +40: room for the score above
        NextTarget();
        return QteCatalog.Info(QtePrompt.Whack).HowTo;
    }

    private void NextTarget()
    {
        if (_index >= _count)
        {
            Finish(QteTiming.JudgeScore(_hits / (double)_count, Mode), $"Only {_hits} of {_count}");
            return;
        }
        Vector2 p;
        do p = _area + new Vector2((float)(Rng.NextDouble() * 2 - 1) * Area, (float)(Rng.NextDouble() * 2 - 1) * Area * 0.75f);
        while (_index > 0 && p.DistanceTo(_spot) < 110);   // far enough from the last one that you have to move
        _spot = p;
        _shownAt = T + 0.12;   // a tiny gap between targets
        _index++;
    }

    public override bool Input(InputEvent e)
    {
        if (!ClickDown(e)) return IsButton(e);
        if (T >= _shownAt && Mouse.DistanceTo(_spot) <= Radius + 8)
        {
            _hits++;
            _popFlash = 0.2; _popAt = _spot;
            Sound(SoundRole.ButtonHover);
            NextTarget();
        }
        return true;
    }

    public override void Tick(double delta)
    {
        _popFlash -= delta;
        if (T > _shownAt + _life) NextTarget();
    }

    public override void Draw()
    {
        Host.DrawRect(new Rect2(_area - new Vector2(Area + Radius + 10, Area * 0.75f + Radius + 10), new Vector2(Area + Radius + 10, Area * 0.75f + Radius + 10) * 2), new Color(0, 0, 0, 0.3f));
        if (_popFlash > 0) Ring(_popAt, Radius + (float)(0.2 - _popFlash) * 120, new Color(Look.WowYellow, (float)_popFlash * 5), 4);
        if (T >= _shownAt)
        {
            float left = 1f - (float)((T - _shownAt) / _life);
            Host.DrawCircle(_spot, Radius, Tint);
            Host.DrawArc(_spot, Radius + 6, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * left, 32, Look.WowYellow, 5, true);
            Host.DrawCircle(_spot, Radius * 0.45f, Colors.White);
        }
        Text(_area + new Vector2(0, -Area * 0.75f - Radius - 22), $"{_hits} / {_count}", 24, Look.WowYellow);
    }
}
