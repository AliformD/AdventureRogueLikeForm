using System.Collections.Generic;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>
/// Draw Rune: numbered dots make a shape (triangle, zigzag, square, star...). Hold the left mouse button,
/// start on dot 1 and draw through every dot in order before the time runs out. Letting go early misses.
/// </summary>
public sealed class RuneGame : QteGame
{
    public override bool NeedsRoom => true;
    private const float Size = 110, Hit = 30;

    // Shapes as points on a -1..1 grid, in drawing order.
    private static readonly (string name, Vector2[] pts)[] Shapes =
    {
        ("Triangle", new[] { new Vector2(0, -1), new Vector2(0.9f, 0.75f), new Vector2(-0.9f, 0.75f), new Vector2(0, -1) }),
        ("Zigzag", new[] { new Vector2(-1, -0.7f), new Vector2(-0.33f, 0.7f), new Vector2(0.33f, -0.7f), new Vector2(1, 0.7f) }),
        ("Square", new[] { new Vector2(-0.8f, -0.8f), new Vector2(0.8f, -0.8f), new Vector2(0.8f, 0.8f), new Vector2(-0.8f, 0.8f), new Vector2(-0.8f, -0.8f) }),
        ("Bolt", new[] { new Vector2(0.4f, -1), new Vector2(-0.5f, 0.05f), new Vector2(0.5f, -0.05f), new Vector2(-0.4f, 1) }),
        ("Star", new[] { new Vector2(0, -1), new Vector2(0.6f, 0.85f), new Vector2(-0.95f, -0.3f), new Vector2(0.95f, -0.3f), new Vector2(-0.6f, 0.85f) }),
        ("Hourglass", new[] { new Vector2(-0.8f, -0.8f), new Vector2(0.8f, -0.8f), new Vector2(-0.8f, 0.8f), new Vector2(0.8f, 0.8f) }),
        ("Arrow", new[] { new Vector2(-0.9f, 0.4f), new Vector2(0, -0.6f), new Vector2(0.9f, 0.4f) }),
    };

    private readonly List<Vector2> _dots = new();
    private readonly List<Vector2> _trail = new();
    private int _next;
    private bool _drawing;
    private double _limit;
    private Vector2 _middle;

    public override float PromptOffsetY => 150;

    public override string Start()
    {
        var shape = Shapes[Rng.Next(Shapes.Length)];
        // Hard skips the easy 3-dot shape.
        if (Mode == QteMode.Hard && shape.pts.Length < 4) shape = Shapes[0];
        bool flip = Rng.NextDouble() < 0.5;
        _middle = FitOnScreen(Center, new Vector2(Size + Hit + 10, Size + Hit + 10));
        foreach (var p in shape.pts) _dots.Add(_middle + new Vector2(flip ? -p.X : p.X, p.Y) * Size);
        _limit = QteTiming.RuneSeconds(_dots.Count, Mode);
        return $"Draw the {shape.name}: hold the mouse, start on 1";
    }

    public override bool Input(InputEvent e)
    {
        if (ClickDown(e))
        {
            if (Mouse.DistanceTo(_dots[0]) <= Hit) { _drawing = true; _next = 1; _trail.Clear(); _trail.Add(Mouse); Sound(SoundRole.ButtonHover); }
            return true;
        }
        if (e is InputEventMouseMotion && _drawing)
        {
            _trail.Add(Mouse);
            if (Mouse.DistanceTo(_dots[_next]) <= Hit)
            {
                _next++;
                Sound(SoundRole.ButtonHover);
                if (_next >= _dots.Count) Finish(QteTiming.JudgeRace(true, T, _limit, Mode), "Too slow");
            }
            return true;
        }
        if (ClickUp(e) && _drawing) { _drawing = false; Finish(ReactionResult.Miss, "Let go too soon"); return true; }
        return IsButton(e);
    }

    public override void Tick(double delta)
    {
        if (T > _limit) Finish(ReactionResult.Miss, "Too slow");
    }

    public override void Draw()
    {
        Host.DrawRect(new Rect2(_middle - new Vector2(Size + Hit + 8, Size + Hit + 8), new Vector2(Size + Hit + 8, Size + Hit + 8) * 2), new Color(0, 0, 0, 0.6f));
        // The shape's guide lines.
        for (int i = 1; i < _dots.Count; i++)
            Host.DrawLine(_dots[i - 1], _dots[i], i < _next && _drawing ? Look.WowYellow : new Color(Tint, 0.35f), i < _next && _drawing ? 6 : 3, true);
        // What the player has drawn.
        for (int i = 1; i < _trail.Count; i++) Host.DrawLine(_trail[i - 1], _trail[i], new Color(1, 1, 1, 0.85f), 4, true);
        // The dots, numbered. A dot that appears twice (closed shapes) shows only its first number.
        for (int i = _dots.Count - 1; i >= 0; i--)
        {
            bool done = _drawing && i < _next, current = (_drawing ? _next : 0) == i;
            Host.DrawCircle(_dots[i], 18, done ? Look.HpGreen : current ? Look.WowYellow : Look.Panel2);
            Ring(_dots[i], 18, current ? Colors.White : Tint, 3);
            Text(_dots[i], (i + 1).ToString(), 18, done || current ? Colors.Black : Look.Text);
        }
        TimeBar(_middle + new Vector2(-Size, Size + Hit + 14), Size * 2, 1 - T / _limit);
    }
}
