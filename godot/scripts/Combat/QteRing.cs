using System.Threading.Tasks;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat;

/// <summary>
/// The quick-time ring: a big ring shrinks onto a fixed circle over the target. Press Space (or click)
/// as it closes. Shows PERFECT / GOOD / MISS in words as well as colour, so it reads without colour too.
/// </summary>
public partial class QteRing : Control
{
    private const float StartRadius = 160f, TargetRadius = 58f;

    private Vector2 _center;
    private double _t, _ringSeconds, _lateLimit;
    private bool _active;
    private Color _color = Look.Gold;
    private TaskCompletionSource<double?>? _done;
    private readonly Label _prompt = Look.Label("", 30, Look.GoldLight, title: true, align: HorizontalAlignment.Center);
    private readonly Label _result = Look.Label("", 54, Look.GoldLight, title: true, align: HorizontalAlignment.Center);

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

    /// <summary>Shows the ring and waits. Returns press time minus close time (seconds), or null if never pressed.</summary>
    public Task<double?> Run(Vector2 center, string prompt, Color color, double ringSeconds, double lateLimit)
    {
        _center = center;
        _color = color;
        _ringSeconds = ringSeconds;
        _lateLimit = lateLimit;
        _t = 0;
        _active = true;
        _done = new TaskCompletionSource<double?>();
        _prompt.Text = prompt;
        _prompt.AddThemeColorOverride("font_color", color);
        _prompt.Position = OnScreen(center + new Vector2(-300, TargetRadius + 24));
        _prompt.Visible = true;
        _result.Visible = false;
        QueueRedraw();
        return _done.Task;
    }

    /// <summary>The player pressed. Ignored when no ring is showing.</summary>
    public void Press()
    {
        if (_active) Finish(_t - _ringSeconds);
    }

    /// <summary>Shows the verdict over the target for a moment.</summary>
    public async Task ShowResult(ReactionResult result, double? offset = null)
    {
        if (result == ReactionResult.None) return;
        _result.Text = result switch { ReactionResult.Perfect => "PERFECT!", ReactionResult.Good => "GOOD", _ => offset == null ? "No press" : offset < 0 ? "Too early" : "Too late" };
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
        await ToSignal(GetTree().CreateTimer(result == ReactionResult.Miss ? 0.3 : 0.45), SceneTreeTimer.SignalName.Timeout);
        if (IsInstanceValid(this)) _result.Visible = false;
    }

    /// <summary>Keeps a 600-wide label fully on screen (the hero portrait is near the left edge).</summary>
    private Vector2 OnScreen(Vector2 pos)
    {
        var size = GetViewportRect().Size;
        return new Vector2(Mathf.Clamp(pos.X, 8, size.X - 608), Mathf.Clamp(pos.Y, 8, size.Y - 80));
    }

    private void Finish(double? offset)
    {
        _active = false;
        _prompt.Visible = false;
        QueueRedraw();
        _done?.TrySetResult(offset);
    }

    public override void _Process(double delta)
    {
        if (!_active) return;
        _t += delta;
        if (_t > _ringSeconds + _lateLimit) Finish(null);
        QueueRedraw();
    }

    public override void _ExitTree() => _done?.TrySetResult(null);

    public override void _Draw()
    {
        if (!_active) return;
        // The fixed target circle, with a dark fill so it reads on any portrait.
        DrawCircle(_center, TargetRadius, new Color(0, 0, 0, 0.35f));
        DrawArc(_center, TargetRadius, 0, Mathf.Tau, 64, _color, 6, true);
        // The closing ring: from big to the target size at the close moment, then a little past it.
        float k = (float)(_t / _ringSeconds);
        float r = Mathf.Max(TargetRadius * 0.6f, Mathf.Lerp(StartRadius, TargetRadius, k));
        var ring = k >= 0.85f ? Look.WowYellow : Colors.White;
        DrawArc(_center, r, 0, Mathf.Tau, 72, ring, 5, true);
    }
}
