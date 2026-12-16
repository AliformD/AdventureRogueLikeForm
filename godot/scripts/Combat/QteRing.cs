using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat;

/// <summary>
/// The quick-time prompts, drawn over the target's portrait. Four kinds (QtePrompt):
/// Ring: a ring shrinks onto a circle, press Space (or click) as it closes.
/// Hold: hold Space (or the mouse button), a bar fills, let go on the gold mark.
/// Combo: press the arrow keys shown, in order, before the time runs out.
/// Dodge: wait for the arrow to flash, then press that arrow fast.
/// The verdict shows in words (PERFECT / GOOD / Too late...) as well as colour.
/// All the judging rules live in Core (QteTiming) so tests can check them.
/// </summary>
public partial class QteRing : Control
{
    private const float StartRadius = 160f, TargetRadius = 58f;
    private const float BarWidth = 340f, BarHeight = 26f;

    private static readonly Vector2[] Dirs = { Vector2.Up, Vector2.Right, Vector2.Down, Vector2.Left };

    private QtePrompt _type;
    private QteMode _mode;
    private bool _bigHit;
    private Vector2 _center;
    private double _t, _ringSeconds, _lateLimit;
    private bool _active;
    private Color _color = Look.Gold;
    private TaskCompletionSource<ReactionResult>? _done;
    private string _missReason = "";
    private readonly Label _prompt = Look.Label("", 30, Look.GoldLight, title: true, align: HorizontalAlignment.Center);
    private readonly Label _result = Look.Label("", 54, Look.GoldLight, title: true, align: HorizontalAlignment.Center);
    private readonly Random _rng = new();

    // Hold
    private double _holdTarget, _fill;
    private bool _holding;
    // Combo
    private readonly List<int> _combo = new();
    private int _comboAt;
    private double _wrongFlash;
    // Dodge
    private double _dodgeAt;
    private int _dodgeDir;

    public bool Active => _active;

    public QteRing()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 20;
        foreach (var l in new[] { _prompt, _result })
        {
            l.AddThemeColorOverride("font_outline_color", Colors.Black);
            l.AddThemeConstantOverride("outline_size", 10);
            l.CustomMinimumSize = new Vector2(600, 0);
            l.Visible = false;
            AddChild(l);
        }
    }

    /// <summary>Shows one prompt and waits for the verdict.</summary>
    public Task<ReactionResult> Run(QtePrompt type, ReactionKind kind, bool bigHit, QteMode mode, Vector2 center, string action, Color color)
    {
        _type = type;
        _mode = mode;
        _bigHit = bigHit;
        _center = center;
        _color = color;
        _t = 0;
        _active = true;
        _missReason = "";
        _done = new TaskCompletionSource<ReactionResult>();
        _ringSeconds = QteTiming.RingSeconds(kind, bigHit);
        _lateLimit = QteTiming.LateLimit(mode, bigHit);

        string how;
        switch (type)
        {
            case QtePrompt.Hold:
                _holdTarget = QteTiming.HoldTarget(_rng);
                _fill = 0;
                _holding = false;
                how = "Hold Space, let go on the mark";
                break;
            case QtePrompt.Combo:
                _combo.Clear();
                for (int i = 0; i < QteTiming.ComboLength(mode); i++) _combo.Add(_rng.Next(4));
                _comboAt = 0;
                _wrongFlash = 0;
                how = "Combo! Press the arrows";
                break;
            case QtePrompt.Dodge:
                var (min, max) = QteTiming.DodgeDelay(bigHit);
                _dodgeAt = min + _rng.NextDouble() * (max - min);
                _dodgeDir = _rng.Next(4);
                how = "Wait for the arrow...";
                break;
            default:
                how = "Press Space";
                break;
        }
        _prompt.Text = $"{action}  {how}";
        _prompt.AddThemeColorOverride("font_color", color);
        _prompt.Position = OnScreen(center + new Vector2(-300, TargetRadius + (type == QtePrompt.Hold ? 70 : 24)));
        _prompt.Visible = true;
        _result.Visible = false;
        QueueRedraw();
        return _done.Task;
    }

    /// <summary>
    /// Feeds input to the prompt. Returns true when the event was used (the screen then swallows it).
    /// Space / left mouse work for Ring and Hold; arrow keys or WASD for Combo and Dodge.
    /// </summary>
    public bool HandleInput(InputEvent e)
    {
        if (!_active) return false;
        bool spaceDown = e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space };
        bool spaceUp = e is InputEventKey { Pressed: false, Keycode: Key.Space };
        bool clickDown = e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left };
        bool clickUp = e is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left };
        int arrow = e is InputEventKey { Pressed: true, Echo: false } k ? ArrowOf(k.Keycode) : -1;

        switch (_type)
        {
            case QtePrompt.Ring:
                if (spaceDown || clickDown) { Finish(QteTiming.Judge(_t - _ringSeconds, _mode, _bigHit), _t < _ringSeconds ? "Too early" : "Too late"); return true; }
                return spaceUp || clickUp;
            case QtePrompt.Hold:
                if ((spaceDown || clickDown) && !_holding) { _holding = true; return true; }
                if ((spaceUp || clickUp) && _holding)
                {
                    _holding = false;
                    Finish(QteTiming.JudgeHold(_fill, _holdTarget, _mode, _bigHit), _fill < _holdTarget ? "Let go too soon" : "Held too long");
                    return true;
                }
                return spaceDown || clickDown || spaceUp || clickUp;
            case QtePrompt.Combo:
                if (arrow < 0) return spaceDown || spaceUp || clickDown || clickUp;
                if (arrow != _combo[_comboAt]) { _wrongFlash = 0.3; Finish(ReactionResult.Miss, "Wrong arrow"); return true; }
                _comboAt++;
                Platform.GameAudio.Instance?.Play(SoundRole.ButtonHover);
                if (_comboAt >= _combo.Count) Finish(QteTiming.JudgeCombo(true, _t, _mode), "Too slow");
                QueueRedraw();
                return true;
            case QtePrompt.Dodge:
                if (arrow < 0) return spaceDown || spaceUp || clickDown || clickUp;
                if (_t < _dodgeAt) { Finish(ReactionResult.Miss, "Too early"); return true; }
                Finish(QteTiming.JudgeDodge(_t - _dodgeAt, arrow == _dodgeDir, _mode, _bigHit), arrow == _dodgeDir ? "Too slow" : "Wrong way");
                return true;
        }
        return false;
    }

    private static int ArrowOf(Key key) => key switch
    {
        Key.Up or Key.W => 0,
        Key.Right or Key.D => 1,
        Key.Down or Key.S => 2,
        Key.Left or Key.A => 3,
        _ => -1,
    };

    /// <summary>Shows the verdict over the target for a moment.</summary>
    public async Task ShowResult(ReactionResult result)
    {
        if (result == ReactionResult.None) return;
        _result.Text = result switch { ReactionResult.Perfect => "PERFECT!", ReactionResult.Good => "GOOD", _ => _missReason.Length > 0 ? _missReason : "Missed" };
        _result.AddThemeColorOverride("font_color", result switch
        {
            ReactionResult.Perfect => Look.WowYellow,
            ReactionResult.Good => Look.Rgb(130, 200, 255),
            _ => Look.TextDim,
        });
        _result.AddThemeFontSizeOverride("font_size", result == ReactionResult.Miss ? 34 : 54);
        _result.Position = OnScreen(_center + new Vector2(-300, -40));
        _result.Visible = true;
        _prompt.Visible = false;
        await ToSignal(GetTree().CreateTimer(result == ReactionResult.Miss ? 0.35 : 0.45), SceneTreeTimer.SignalName.Timeout);
        if (IsInstanceValid(this)) _result.Visible = false;
    }

    /// <summary>Keeps a 600-wide label fully on screen (the hero portrait is near the left edge).</summary>
    private Vector2 OnScreen(Vector2 pos)
    {
        var size = GetViewportRect().Size;
        return new Vector2(Mathf.Clamp(pos.X, 8, size.X - 608), Mathf.Clamp(pos.Y, 8, size.Y - 80));
    }

    private void Finish(ReactionResult result, string missReason)
    {
        if (!_active) return;
        _active = false;
        _holding = false;
        _missReason = result == ReactionResult.Miss ? missReason : "";
        _prompt.Visible = false;
        QueueRedraw();
        _done?.TrySetResult(result);
    }

    public override void _Process(double delta)
    {
        if (!_active) return;
        _t += delta;
        switch (_type)
        {
            case QtePrompt.Ring:
                if (_t > _ringSeconds + _lateLimit) Finish(ReactionResult.Miss, "No press");
                break;
            case QtePrompt.Hold:
                if (_holding)
                {
                    _fill += delta / QteTiming.HoldFillSeconds;
                    if (_fill >= 1) { _fill = 1; Finish(ReactionResult.Miss, "Held too long"); }
                }
                else if (_t > 2.5) Finish(ReactionResult.Miss, "No press");
                break;
            case QtePrompt.Combo:
                if (_t > QteTiming.ComboSeconds(_mode)) Finish(ReactionResult.Miss, "Too slow");
                break;
            case QtePrompt.Dodge:
                if (_t > _dodgeAt + QteTiming.DodgeReaction(_mode, _bigHit).good) Finish(ReactionResult.Miss, "Too slow");
                else if (_t >= _dodgeAt && _prompt.Text.EndsWith("...")) _prompt.Text = "NOW!  Press that arrow";
                break;
        }
        QueueRedraw();
    }

    public override void _ExitTree() => _done?.TrySetResult(ReactionResult.None);

    public override void _Draw()
    {
        if (!_active) return;
        switch (_type)
        {
            case QtePrompt.Ring: DrawRing(); break;
            case QtePrompt.Hold: DrawHold(); break;
            case QtePrompt.Combo: DrawCombo(); break;
            case QtePrompt.Dodge: DrawDodge(); break;
        }
    }

    private void DrawRing()
    {
        // The fixed target circle, with a dark fill so it reads on any portrait.
        DrawCircle(_center, TargetRadius, new Color(0, 0, 0, 0.35f));
        DrawArc(_center, TargetRadius, 0, Mathf.Tau, 64, _color, 6, true);
        // The closing ring: from big to the target size at the close moment, then a little past it.
        float k = (float)(_t / _ringSeconds);
        float r = Mathf.Max(TargetRadius * 0.6f, Mathf.Lerp(StartRadius, TargetRadius, k));
        var ring = k >= 0.85f ? Look.WowYellow : Colors.White;
        DrawArc(_center, r, 0, Mathf.Tau, 72, ring, 5, true);
    }

    private void DrawHold()
    {
        var bar = new Rect2(ClampX(_center.X - BarWidth / 2, BarWidth), _center.Y + TargetRadius + 14, BarWidth, BarHeight);
        DrawRect(bar.Grow(4), new Color(0, 0, 0, 0.75f));
        // The Good zone (dim) and the Perfect zone (bright) around the mark, same windows as the ring.
        var (perfect, good) = QteTiming.Windows(_mode, _bigHit);
        float pw = (float)(perfect / QteTiming.HoldFillSeconds) * BarWidth, gw = (float)(good / QteTiming.HoldFillSeconds) * BarWidth;
        float mark = bar.Position.X + (float)_holdTarget * BarWidth;
        DrawRect(new Rect2(mark - gw, bar.Position.Y, gw * 2, BarHeight), new Color(_color, 0.25f));
        DrawRect(new Rect2(mark - pw, bar.Position.Y, pw * 2, BarHeight), new Color(Look.WowYellow, 0.55f));
        // The fill.
        DrawRect(new Rect2(bar.Position, new Vector2((float)_fill * BarWidth, BarHeight)), _holding ? Colors.White : new Color(1, 1, 1, 0.5f));
        DrawLine(new Vector2(mark, bar.Position.Y - 8), new Vector2(mark, bar.End.Y + 8), Look.WowYellow, 3);
        DrawRect(bar, _color, false, 2);
        // A small pulse on the portrait so the eye knows where the prompt belongs.
        DrawArc(_center, TargetRadius, 0, Mathf.Tau, 64, new Color(_color, 0.6f), 4, true);
    }

    private void DrawCombo()
    {
        float box = 64, gap = 14;
        float total = _combo.Count * box + (_combo.Count - 1) * gap;
        float x0 = ClampX(_center.X - total / 2, total), y = _center.Y - box / 2;
        DrawRect(new Rect2(x0 - 16, y - 16, total + 32, box + 46), new Color(0, 0, 0, 0.7f));
        for (int i = 0; i < _combo.Count; i++)
        {
            var r = new Rect2(x0 + i * (box + gap), y, box, box);
            bool done = i < _comboAt, current = i == _comboAt;
            var fill = done ? new Color(Look.HpGreen, 0.8f) : current ? new Color(_color, 0.35f) : new Color(0.15f, 0.12f, 0.1f, 0.9f);
            DrawRect(r, fill);
            DrawRect(r, current ? Look.WowYellow : _color.Darkened(0.3f), false, current ? 4 : 2);
            DrawArrow(r.GetCenter(), Dirs[_combo[i]], 22, done ? Colors.White : current ? Look.WowYellow : Look.Text);
        }
        // The time left.
        float left = 1f - Mathf.Clamp((float)(_t / QteTiming.ComboSeconds(_mode)), 0, 1);
        var timeBar = new Rect2(x0, y + box + 12, total, 10);
        DrawRect(timeBar, new Color(0.2f, 0.2f, 0.2f, 0.9f));
        DrawRect(new Rect2(timeBar.Position, new Vector2(total * left, 10)), left > 0.4f ? Look.WowYellow : Look.RedLight);
    }

    private void DrawDodge()
    {
        DrawCircle(_center, TargetRadius + 10, new Color(0, 0, 0, 0.55f));
        if (_t < _dodgeAt)
        {
            // Wind-up: a red ring that pulses faster and faster.
            float pulse = 0.5f + 0.5f * Mathf.Sin((float)(_t * (8 + _t * 10)));
            DrawArc(_center, TargetRadius + 4 + pulse * 10, 0, Mathf.Tau, 64, new Color(Look.RedLight, 0.5f + pulse * 0.5f), 5, true);
            return;
        }
        DrawArc(_center, TargetRadius + 6, 0, Mathf.Tau, 64, Look.WowYellow, 5, true);
        DrawArrow(_center, Dirs[_dodgeDir], 46, Look.WowYellow);
    }

    /// <summary>Keeps something <paramref name="width"/> wide on screen (the hero portrait is near the left edge).</summary>
    private float ClampX(float x, float width) => Mathf.Clamp(x, 24, GetViewportRect().Size.X - width - 24);

    /// <summary>A chunky arrow: a triangle head and a short stem.</summary>
    private void DrawArrow(Vector2 c, Vector2 dir, float size, Color color)
    {
        var side = new Vector2(-dir.Y, dir.X);
        var tip = c + dir * size;
        var baseC = c + dir * (size * 0.05f);
        DrawColoredPolygon(new[] { tip, baseC + side * size * 0.8f, baseC - side * size * 0.8f }, color);
        var stemA = c - dir * size * 0.85f;
        DrawLine(stemA, baseC, color, size * 0.5f);
        // Outline the head so it reads on light portraits too.
        DrawPolyline(new[] { tip, baseC + side * size * 0.8f, baseC - side * size * 0.8f, tip }, Colors.Black, 2, true);
    }
}
